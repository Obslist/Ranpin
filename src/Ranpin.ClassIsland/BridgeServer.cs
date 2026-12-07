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
