using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ranpin.Core;

public sealed class BridgeReply
{
    public bool Ok { get; set; }
    public string? Error { get; set; }
    public string? Version { get; set; }
    public string? ClassIsland { get; set; }
    public ClassIslandStatus? Status { get; set; }
}

public sealed class BridgeRequest
{
    public string Cmd { get; set; } = "";
    public string? Content { get; set; }
    public int Duration { get; set; } = 5;
}

public static class BridgeClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly SemaphoreSlim SendGate = new(1, 1);

    public static string BridgeFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Ranpin", "bridge");

    public static Task<BridgeReply> PingAsync(int timeoutMs = 2200)
    {
        return SendAsync(new BridgeRequest { Cmd = "ping" }, timeoutMs);
    }

    public static Task<BridgeReply> StatusAsync(int timeoutMs = 2200)
    {
        return SendAsync(new BridgeRequest { Cmd = "status" }, timeoutMs);
    }

    public static Task<BridgeReply> NotifyAsync(string content, int durationSeconds = 5, int timeoutMs = 5000)
    {
        return SendAsync(new BridgeRequest
        {
            Cmd = "notify",
            Content = content,
            Duration = Math.Clamp(durationSeconds, 1, 30)
        }, timeoutMs);
    }

    private static async Task<BridgeReply> SendAsync(BridgeRequest request, int timeoutMs)
    {
        await SendGate.WaitAsync().ConfigureAwait(false);
        try
        {
            return await SendCoreAsync(request, timeoutMs).ConfigureAwait(false);
        }
        finally
        {
            SendGate.Release();
        }
    }

    private static async Task<BridgeReply> SendCoreAsync(BridgeRequest request, int timeoutMs)
    {
        var id = Guid.NewGuid().ToString("N");
        string? requestPath = null;
        var responsePath = Path.Combine(BridgeFolder, "res-" + id + ".json");

        try
        {
            Directory.CreateDirectory(BridgeFolder);
            requestPath = Path.Combine(BridgeFolder, "req-" + id + ".json");
            var json = JsonSerializer.Serialize(new
            {
                id,
                cmd = request.Cmd,
                content = request.Content,
                duration = request.Duration
            }, JsonOptions);

            var temp = requestPath + ".tmp";
            await File.WriteAllTextAsync(temp, json, new UTF8Encoding(false)).ConfigureAwait(false);
            File.Move(temp, requestPath, overwrite: true);

            var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                if (File.Exists(responsePath))
                {
                    var text = await File.ReadAllTextAsync(responsePath, Encoding.UTF8).ConfigureAwait(false);
                    return JsonSerializer.Deserialize<BridgeReply>(text, JsonOptions)
                           ?? new BridgeReply { Ok = false, Error = "插件返回了无法解析的内容" };
                }

                await Task.Delay(50).ConfigureAwait(false);
            }

            return new BridgeReply { Ok = false, Error = "ClassIsland 未运行，或 Ranpin 插件未加载" };
        }
        catch (Exception ex)
        {
            return new BridgeReply { Ok = false, Error = ex.Message };
        }
        finally
        {
            try
            {
                if (requestPath != null && File.Exists(requestPath))
                {
                    File.Delete(requestPath);
                }

                if (File.Exists(responsePath))
                {
                    File.Delete(responsePath);
                }
            }
            catch
            {
                // 清理失败不影响结果。
            }
        }
    }
}
