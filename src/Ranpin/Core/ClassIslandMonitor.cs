using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Threading;

namespace Ranpin.Core;

public sealed record BreakWindow(string Key, string Name, TimeSpan Start, TimeSpan End);

public sealed record RestrictionPeriod(TimeSpan Start, TimeSpan End, string Name);

public static class ClassIslandMonitor
{
    public static event Action? StatusChanged;

    private static readonly JsonSerializerOptions CacheJson = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private const string PushFileName = "push-status.json";
    private static readonly TimeSpan PeriodicRefreshInterval = TimeSpan.FromMinutes(10);

    private static bool _started;
    private static bool _refreshing;
    private static DispatcherTimer? _pollTimer;
    private static DispatcherTimer? _pushTimer;
    private static DateTime _lastPushWriteUtc = DateTime.MinValue;
    private static string? _lastRefreshError;

    public static ClassIslandStatus? Status { get; private set; }

    public static string CachePath => Path.Combine(
        App.State.Store.Folder, "classisland-status.json");

    public static void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        LoadCache();
        _ = RefreshAsync();
        StartPeriodicRefresh();
        StartPushWatcher();
    }

    public static BreakWindow? GetCurrentBreak(DateTime? at = null) =>
        GetCurrentRestriction(BreakLockMode.BreakOnly, at);

    public static BreakWindow? GetCurrentRestriction(BreakLockMode mode, DateTime? at = null)
    {
        var now = at ?? DateTime.Now;
        var time = now.TimeOfDay;
        foreach (var period in GetRestrictedPeriods(mode))
        {
            if (time >= period.Start && time < period.End)
            {
                return new BreakWindow(
                    $"{now:yyyyMMdd}-{(int)period.Start.TotalSeconds}-{(int)period.End.TotalSeconds}",
                    period.Name,
                    period.Start,
                    period.End);
            }
        }

        return null;
    }

    public static BreakWindow? GetCurrentRestriction(DateTime? at = null)
    {
        var now = at ?? DateTime.Now;
        if (!App.State.Data.Settings.BreakLockEnabled)
        {
            return null;
        }

        var time = now.TimeOfDay;
        foreach (var period in GetRestrictedPeriods())
        {
            if (time >= period.Start && time < period.End)
            {
                return new BreakWindow(
                    $"{now:yyyyMMdd}-{(int)period.Start.TotalSeconds}-{(int)period.End.TotalSeconds}",
                    period.Name,
                    period.Start,
                    period.End);
            }
        }

        // 课表里没有完整科目映射时，至少按 ClassIsland 当前科目判断。
        var status = Status;
        var settings = App.State.Data.Settings;
        if (status == null || status.IsBreaking || string.IsNullOrWhiteSpace(status.Current))
        {
            return null;
        }

        if (settings.RestrictSubjects &&
            settings.RestrictedSubjects.Contains(status.Current.Trim(), StringComparer.OrdinalIgnoreCase) &&
            TryParseTime(status.CurrentStart, out var currentStart) &&
            TryParseTime(status.CurrentEnd, out var currentEnd) &&
            currentEnd > currentStart &&
            time >= currentStart && time < currentEnd)
        {
            return new BreakWindow(
                $"{now:yyyyMMdd}-subject-{(int)currentStart.TotalSeconds}-{(int)currentEnd.TotalSeconds}",
                "科目 · " + status.Current,
                currentStart,
                currentEnd);
        }

        return null;
    }

    public static List<RestrictionPeriod> GetRestrictedPeriods()
    {
        var settings = App.State.Data.Settings;
        var result = new List<RestrictionPeriod>();
        var status = Status;
        if (!settings.BreakLockEnabled || status == null || status.Schedule.Count == 0)
        {
            return result;
        }

        var items = new List<(TimeSpan Start, TimeSpan End, string Type, string Name, string Subject)>();
        foreach (var item in status.Schedule)
        {
            if (!TryParseTime(item.Start, out var start) ||
                !TryParseTime(item.End, out var end) ||
                end <= start)
            {
                continue;
            }

            items.Add((start, end, item.Type, item.Name, item.Subject));
        }

        items.Sort((a, b) => a.Start.CompareTo(b.Start));

        var selectedSubjects = settings.RestrictedSubjects
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (settings.RestrictBreak)
        {
            foreach (var item in items.Where(item => IsBreakType(item.Type)))
            {
                result.Add(new RestrictionPeriod(
                    item.Start,
                    item.End,
                    string.IsNullOrWhiteSpace(item.Name) ? "课间休息" : item.Name));
            }
        }

        if (settings.RestrictUnmarked)
        {
            var cursor = TimeSpan.Zero;
            foreach (var item in items)
            {
                if (item.Start > cursor)
                {
                    result.Add(new RestrictionPeriod(cursor, item.Start, "非标记时段"));
                }

                if (!IsClassType(item.Type) && !IsBreakType(item.Type))
                {
                    result.Add(new RestrictionPeriod(
                        item.Start,
                        item.End,
                        ItemName(item.Type, item.Name)));
                }

                if (item.End > cursor)
                {
                    cursor = item.End;
                }
            }

            if (cursor < TimeSpan.FromDays(1))
            {
                result.Add(new RestrictionPeriod(cursor, TimeSpan.FromDays(1), "非标记时段"));
            }
        }

        if (settings.RestrictSubjects && selectedSubjects.Count > 0)
        {
            foreach (var item in items.Where(item => IsClassType(item.Type)))
            {
                if (!string.IsNullOrWhiteSpace(item.Subject) &&
                    selectedSubjects.Contains(item.Subject.Trim()))
                {
                    result.Add(new RestrictionPeriod(
                        item.Start,
                        item.End,
                        "科目 · " + item.Subject.Trim()));
                }
            }
        }

        return result;
    }

    public static List<RestrictionPeriod> GetRestrictedPeriods(BreakLockMode mode)
    {
        var result = new List<RestrictionPeriod>();
        var status = Status;
        if (status == null || status.Schedule.Count == 0)
        {
            return result;
        }

        var items = new List<(TimeSpan Start, TimeSpan End, string Type, string Name)>();
        foreach (var item in status.Schedule)
        {
            if (!TryParseTime(item.Start, out var start) ||
                !TryParseTime(item.End, out var end) ||
                end <= start)
            {
                continue;
            }

            items.Add((start, end, item.Type, item.Name));
        }

        items.Sort((a, b) => a.Start.CompareTo(b.Start));

        if (mode == BreakLockMode.BreakOnly)
        {
            foreach (var item in items)
            {
                if (IsBreakType(item.Type))
                {
                    result.Add(new RestrictionPeriod(item.Start, item.End,
                        string.IsNullOrWhiteSpace(item.Name) ? "课间休息" : item.Name));
                }
            }

            return result;
        }

        var cursor = TimeSpan.Zero;
        foreach (var item in items)
        {
            if (item.Start > cursor)
            {
                result.Add(new RestrictionPeriod(cursor, item.Start, "未标记时段"));
            }

            if (!IsClassType(item.Type))
            {
                result.Add(new RestrictionPeriod(item.Start, item.End, ItemName(item.Type, item.Name)));
            }

            if (item.End > cursor)
            {
                cursor = item.End;
            }
        }

        if (cursor < TimeSpan.FromDays(1))
        {
            result.Add(new RestrictionPeriod(cursor, TimeSpan.FromDays(1), "未标记时段"));
        }

        return result;
    }

    private static async Task RefreshAsync()
    {
        if (_refreshing)
        {
            return;
        }

        _refreshing = true;
        try
        {
            var reply = await BridgeClient.StatusAsync(1500);
            if (reply.Ok && reply.Status is { Ok: true })
            {
                _lastRefreshError = null;
                if (reply.Status.Schedule.Count > 0)
                {
                    ApplyStatus(reply.Status, fromSnapshot: false);
                }
                else if (Status == null)
                {
                    Status = reply.Status;
                    StatusChanged?.Invoke();
                }

                return;
            }

            LogRefreshFailure(reply.Error ?? reply.Status?.Error ?? "ClassIsland 未响应");
        }
        catch (Exception ex)
        {
            LogRefreshFailure(ex.Message);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private static void ApplyStatus(ClassIslandStatus status, bool fromSnapshot)
    {
        if (fromSnapshot)
        {
            // 推送/缓存里的 IsBreaking 只是快照，按课表和当前时间重新计算。
            status.IsBreaking = false;
        }

        Status = status;
        SaveCache(status);
        StatusChanged?.Invoke();
    }

    // 与 ClassIsland 连接正常时，每 10 分钟重新获取一次当日课表。
    private static void StartPeriodicRefresh()
    {
        if (_pollTimer != null)
        {
            return;
        }

        _pollTimer = new DispatcherTimer(
            PeriodicRefreshInterval,
            DispatcherPriority.Background,
            (_, _) => _ = RefreshAsync());
        _pollTimer.Start();
    }

    // ClassIsland 启动时插件会主动推送一次当日课表；这里轮询接收该推送。
    private static void StartPushWatcher()
    {
        if (_pushTimer != null)
        {
            return;
        }

        _pushTimer = new DispatcherTimer(
            TimeSpan.FromSeconds(5),
            DispatcherPriority.Background,
            (_, _) => CheckPushedStatus());
        _pushTimer.Start();
    }

    private static void CheckPushedStatus()
    {
        try
        {
            var path = Path.Combine(BridgeClient.BridgeFolder, PushFileName);
            var info = new FileInfo(path);
            if (!info.Exists || info.LastWriteTimeUtc <= _lastPushWriteUtc)
            {
                return;
            }

            _lastPushWriteUtc = info.LastWriteTimeUtc;
            var payload = JsonSerializer.Deserialize<PushPayload>(
                File.ReadAllText(path), CacheJson);

            if (payload?.Status is not { Ok: true })
            {
                LogError("插件推送无效：" + (payload?.Status?.Error ?? "无法解析"));
                DeletePushFile(path);
                return;
            }

            // 只接受较新的推送，避免把很久以前遗留的文件当成最新课表。
            if (payload.SavedAt < DateTime.Now.AddHours(-12))
            {
                LogError("忽略过期插件推送：" + payload.SavedAt.ToString("yyyy-MM-dd HH:mm:ss"));
                DeletePushFile(path);
                return;
            }

            if (payload.Status.Schedule.Count == 0)
            {
                LogError("插件推送的课表为空，已忽略");
                DeletePushFile(path);
                return;
            }

            ApplyStatus(payload.Status, fromSnapshot: true);
            DeletePushFile(path);
            LogError("已接收插件推送：" + payload.Status.Schedule.Count + " 个时间点");
        }
        catch (Exception ex)
        {
            LogError("接收插件推送失败：" + ex.Message);
        }
    }

    private static void DeletePushFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch
        {
            // 删除失败时由写入时间避免重复处理。
        }
    }

    // 每 10 分钟一次的刷新失败往往是 ClassIsland 未运行，属正常状态；
    // 只在错误内容变化时记录，避免日志被重复内容刷屏。
    private static void LogRefreshFailure(string message)
    {
        if (string.Equals(message, _lastRefreshError, StringComparison.Ordinal))
        {
            return;
        }

        _lastRefreshError = message;
        LogError("刷新课表失败：" + message);
    }

    private static void LogError(string message)
    {
        try
        {
            var folder = App.State?.Store.Folder;
            if (string.IsNullOrEmpty(folder))
            {
                return;
            }

            Directory.CreateDirectory(folder);
            File.AppendAllText(
                Path.Combine(folder, "classisland.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}",
                new System.Text.UTF8Encoding(false));
        }
        catch
        {
            // 日志失败不影响联动。
        }
    }

    private static void LoadCache()
    {
        try
        {
            if (!File.Exists(CachePath))
            {
                return;
            }

            var cached = JsonSerializer.Deserialize<StatusCache>(File.ReadAllText(CachePath), CacheJson);
            if (cached?.Status is { Schedule.Count: > 0 })
            {
                // 缓存里的 IsBreaking 是上次运行时的快照，不能直接沿用；
                // 课间判断仍由缓存课表 + 当前本地时间重新计算。
                cached.Status.IsBreaking = false;
                Status = cached.Status;
                StatusChanged?.Invoke();
            }
        }
        catch
        {
            // 缓存损坏时等待 ClassIsland 重新提供。
        }
    }

    private static void SaveCache(ClassIslandStatus status)
    {
        try
        {
            var cached = new StatusCache
            {
                SavedAt = DateTime.Now,
                Status = status
            };
            var json = JsonSerializer.Serialize(cached, CacheJson);
            var path = CachePath;
            var temp = path + ".tmp";
            File.WriteAllText(temp, json, new System.Text.UTF8Encoding(false));
            File.Move(temp, path, overwrite: true);
        }
        catch
        {
            // 缓存失败不影响内存中的课表。
        }
    }

    private static bool IsBreakType(string type) =>
        type is "课间" or "课间休息" or "Breaking" or "Break";

    private static bool IsClassType(string type) =>
        type is "上课" or "Class";

    private static string ItemName(string type, string name) => type switch
    {
        "课间" or "课间休息" or "Breaking" or "Break" =>
            string.IsNullOrWhiteSpace(name) ? "课间休息" : name,
        "分割线" => "分割线",
        "行动" => "行动",
        _ => string.IsNullOrWhiteSpace(name) ? "未标记时段" : name
    };

    private static bool TryParseTime(string value, out TimeSpan time) =>
        TimeSpan.TryParseExact(value, @"hh\:mm", CultureInfo.InvariantCulture, out time) ||
        TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out time);

    private sealed class StatusCache
    {
        public DateTime SavedAt { get; set; }
        public ClassIslandStatus? Status { get; set; }
    }

    private sealed class PushPayload
    {
        public DateTime SavedAt { get; set; }
        public ClassIslandStatus? Status { get; set; }
    }
}
