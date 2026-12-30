using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ranpin.Core;

public sealed class DataStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string Folder { get; }
    public string FilePath { get; }
    public string BackupPath => FilePath + ".bak";

    public DataStore(string appName)
    {
        Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), appName);
        FilePath = Path.Combine(Folder, "data.json");
    }

    public AppData Load()
    {
        if (TryLoad(FilePath, out var data))
        {
            return data;
        }

        if (File.Exists(FilePath))
        {
            // 主文件损坏时先保留现场，绝不能用损坏内容覆盖有效备份。
            PreserveCorruptFile();
        }

        if (TryLoad(BackupPath, out var backup))
        {
            Log("data.json 损坏或缺失，已从有效备份恢复");
            return backup;
        }

        Log("data.json 与备份均不可用，使用空数据");
        return new AppData();
    }

    public void Save(AppData data)
    {
        Directory.CreateDirectory(Folder);
        var json = JsonSerializer.Serialize(data, Options);

        // 主文件：写临时文件、刷盘后再原子替换，避免断电留下半截/全 0 文件。
        WriteAtomic(FilePath, json);

        // 备份：同样原子写入。即使这一步断电，上一份完整备份仍然保留。
        TryWriteAtomic(BackupPath, json);
    }

    private static bool TryLoad(string path, out AppData data)
    {
        data = null!;
        try
        {
            if (!File.Exists(path))
            {
                return false;
            }

            var json = File.ReadAllText(path, Encoding.UTF8);
            var parsed = JsonSerializer.Deserialize<AppData>(json, Options);
            if (parsed == null)
            {
                return false;
            }

            data = parsed;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void WriteAtomic(string path, string json)
    {
        var temp = path + ".tmp";
        using (var stream = new FileStream(
                   temp,
                   FileMode.Create,
                   FileAccess.Write,
                   FileShare.None,
                   4096,
                   FileOptions.WriteThrough))
        using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
        {
            writer.Write(json);
            writer.Flush();
            stream.Flush(flushToDisk: true);
        }

        File.Move(temp, path, overwrite: true);
    }

    private void TryWriteAtomic(string path, string json)
    {
        try
        {
            WriteAtomic(path, json);
        }
        catch
        {
            // 备份写入失败不影响主数据。
        }
    }

    private void PreserveCorruptFile()
    {
        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            File.Copy(FilePath, Path.Combine(Folder, "data.json.corrupt-" + stamp), overwrite: true);
        }
        catch
        {
            // 保留损坏文件失败时忽略。
        }
    }

    private void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.AppendAllText(
                Path.Combine(Folder, "data.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}",
                new UTF8Encoding(false));
        }
        catch
        {
            // 日志失败不影响读写。
        }
    }
}
