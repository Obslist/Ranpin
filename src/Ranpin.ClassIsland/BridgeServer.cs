using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ranpin.ClassIsland;

internal sealed class BridgeServer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly RanpinNotificationProvider _provider;
    private CancellationTokenSource? _cts;

    public BridgeServer(RanpinNotificationProvider provider)
    {
        _provider = provider;
    }

    public static string BridgeFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Ranpin", "bridge");

    private const string PushFileName = "push-status.json";

    public void Start()
    {
        if (_cts != null)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        PluginLog.Write("file bridge starting: " + BridgeFolder);
        _ = Task.Run(() => LoopAsync(_cts.Token));
    }

    private async Task LoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            Directory.CreateDirectory(BridgeFolder);
        }
        catch (Exception ex)
        {
            PluginLog.Write("bridge folder failed: " + ex.Message);
            return;
        }

        // ClassIsland 启动时主动向 Ranpin 本体推送一次当日课表。
        // 无论成功失败都只尝试这一次；失败只写日志，不再重试。
        // 放到独立任务里，避免推送前的等待阻塞正常的请求应答。
        _ = PushSnapshotOnceAsync(cancellationToken);

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                foreach (var requestPath in Directory.GetFiles(BridgeFolder, "req-*.json"))
                {
                    await HandleRequestAsync(requestPath).ConfigureAwait(false);
                }

                foreach (var stale in Directory.GetFiles(BridgeFolder, "res-*.json"))
                {
                    try
                    {
                        if (File.GetLastWriteTimeUtc(stale) < DateTime.UtcNow.AddMinutes(-2))
                        {
                            File.Delete(stale);
                        }
                    }
                    catch
                    {
                        // 忽略单个文件清理失败。
                    }
                }
            }
            catch (Exception ex)
            {
                PluginLog.Write("bridge loop: " + ex.Message);
            }

            try
            {
                await Task.Delay(100, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task PushSnapshotOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            // 插件在 ClassIsland 启动早期被创建，等界面线程短暂稳定后再读取课表，
            // 仍然是“只做一次”，只是让这唯一一次更容易成功。
            await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken).ConfigureAwait(false);

            var status = _provider.GetStatus();
            if (status == null || !status.Ok)
            {
                PluginLog.Write("startup push skipped: " + (status?.Error ?? "状态不可用"));
                return;
            }

            if (status.Schedule.Count == 0)
            {
                PluginLog.Write("startup push skipped: 课表为空");
                return;
            }

            var payload = new PushPayload
            {
                SavedAt = DateTime.Now,
                Status = status
            };

            var path = Path.Combine(BridgeFolder, PushFileName);
            var temp = path + ".tmp";
            await File.WriteAllTextAsync(
                temp,
                JsonSerializer.Serialize(payload, JsonOptions),
                new UTF8Encoding(false)).ConfigureAwait(false);
            File.Move(temp, path, overwrite: true);
            PluginLog.Write($"startup push ok: {status.Schedule.Count} 个时间点");
        }
        catch (OperationCanceledException)
        {
            // ClassIsland 正在退出，忽略。
        }
        catch (Exception ex)
        {
            PluginLog.Write("startup push failed: " + ex);
        }
    }

    private async Task HandleRequestAsync(string requestPath)
    {
        try
        {
            var json = await File.ReadAllTextAsync(requestPath, Encoding.UTF8).ConfigureAwait(false);
            var request = JsonSerializer.Deserialize<BridgeRequest>(json, JsonOptions);
            if (request == null)
            {
                return;
            }

            var id = string.IsNullOrWhiteSpace(request.Id)
                ? Path.GetFileNameWithoutExtension(requestPath).Substring(4)
                : request.Id;
            var response = new BridgeResponse();

            if (string.Equals(request.Cmd, "ping", StringComparison.OrdinalIgnoreCase))
            {
                response.Ok = true;
                response.Version = typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "1.0.0";
                response.ClassIsland = typeof(global::ClassIsland.Core.AppBase).Assembly.GetName().Version?.ToString() ?? "unknown";
            }
            else if (string.Equals(request.Cmd, "status", StringComparison.OrdinalIgnoreCase))
            {
                var status = _provider.GetStatus();
                response.Ok = status.Ok;
                response.Status = status;
                response.Error = status.Ok ? null : status.Error;
                response.Version = typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "1.0.0";
            }
            else if (string.Equals(request.Cmd, "notify", StringComparison.OrdinalIgnoreCase))
            {
                var content = request.Content?.Trim() ?? "";
                if (content.Length == 0)
                {
                    response.Ok = false;
                    response.Error = "通知内容为空";
                }
                else
                {
                    response.Ok = await _provider.ShowContentAndWaitAsync(
                        content,
                        request.Duration <= 0 ? 5 : request.Duration).ConfigureAwait(false);
                    response.Error = response.Ok ? null : "ClassIsland 没有开始播放提醒";
                    response.Version = typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "1.0.0";
                }
            }
            else
            {
                response.Ok = false;
                response.Error = "未知命令";
            }

            var responsePath = Path.Combine(BridgeFolder, "res-" + id + ".json");
            var temp = responsePath + ".tmp";
            await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(response, JsonOptions), new UTF8Encoding(false)).ConfigureAwait(false);
            File.Move(temp, responsePath, overwrite: true);
        }
        catch (Exception ex)
        {
            PluginLog.Write("request failed: " + ex);
        }
        finally
        {
            try
            {
                File.Delete(requestPath);
            }
            catch
            {
                // 忽略。
            }
        }
    }
}

internal sealed class BridgeRequest
{
    public string? Id { get; set; }
    public string Cmd { get; set; } = "";
    public string? Content { get; set; }
    public int Duration { get; set; } = 5;
}

internal sealed class BridgeResponse
{
    public bool Ok { get; set; }
    public string? Error { get; set; }
    public string? Version { get; set; }
    public string? ClassIsland { get; set; }
    public ClassIslandStatus? Status { get; set; }
}

internal sealed class PushPayload
{
    public DateTime SavedAt { get; set; }
    public ClassIslandStatus? Status { get; set; }
}
