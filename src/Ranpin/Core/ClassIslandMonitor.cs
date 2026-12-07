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

    private static bool _started;
    private static bool _refreshing;
    private static int _retryCount;
    private static DispatcherTimer? _retryTimer;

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
                if (reply.Status.Schedule.Count > 0)
                {
                    Status = reply.Status;
                    SaveCache(reply.Status);
                }
                else if (Status == null)
                {
                    Status = reply.Status;
                }

                StatusChanged?.Invoke();
                StopRetry();
                return;
            }
        }
        finally
        {
            _refreshing = false;
        }

        ScheduleRetry();
    }

    // ClassIsland 往往比 Ranpin 启动慢。首次失败后做有限次重试，
    // 成功后立即停止，不做长期后台轮询。
    private static void ScheduleRetry()
    {
        if (_retryCount >= 20)
        {
            return;
        }

        _retryCount++;
        if (_retryTimer != null)
        {
            return;
        }

        _retryTimer = new DispatcherTimer(TimeSpan.FromSeconds(5), DispatcherPriority.Background, (_, _) =>
        {
            StopRetry();
            _ = RefreshAsync();
        });
        _retryTimer.Start();
    }

    private static void StopRetry()
    {
        _retryTimer?.Stop();
        _retryTimer = null;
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
}
