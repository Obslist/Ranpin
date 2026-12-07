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
        try
        {
            if (!File.Exists(FilePath))
            {
                return new AppData();
            }

            var json = File.ReadAllText(FilePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<AppData>(json, Options) ?? new AppData();
        }
        catch
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    File.Copy(FilePath, BackupPath, overwrite: true);
                }
            }
            catch
            {
                // 备份失败也不影响启动，使用空数据。
            }

            return new AppData();
        }
    }

    public void Save(AppData data)
    {
        Directory.CreateDirectory(Folder);
        var temp = FilePath + ".tmp";
        var json = JsonSerializer.Serialize(data, Options);
        File.WriteAllText(temp, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(temp, FilePath, overwrite: true);
    }
}
