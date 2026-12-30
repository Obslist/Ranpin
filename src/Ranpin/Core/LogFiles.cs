namespace Ranpin.Core;

public static class LogFiles
{
    public static IReadOnlyList<string> Paths
    {
        get
        {
            var data = AppState.Current.Store.Folder;
            var local = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Ranpin");
            return
            [
                Path.Combine(data, "crash.log"),
                Path.Combine(data, "time-sync.log"),
                Path.Combine(data, "classisland.log"),
                Path.Combine(data, "data.log"),
                Path.Combine(local, "plugin.log")
            ];
        }
    }

    public static int Clear()
    {
        var removed = 0;
        foreach (var path in Paths)
        {
            try
            {
                if (!File.Exists(path))
                {
                    continue;
                }

                File.Delete(path);
                removed++;
            }
            catch
            {
                // 日志被占用时跳过，不影响其他日志清理。
            }
        }

        return removed;
    }
}
