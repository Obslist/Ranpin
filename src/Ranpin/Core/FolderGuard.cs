namespace Ranpin.Core;

public static class FolderGuard
{
    public static bool Check()
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe))
        {
            Native.ShowWarning("无法确定 ranpin.exe 的位置，请重新下载后运行。");
            return false;
        }

        var folder = Path.GetDirectoryName(exe);
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
        {
            Native.ShowWarning("无法确定 ranpin.exe 所在的文件夹，请重新下载后运行。");
            return false;
        }

        var exeName = Path.GetFileName(exe);
        var others = new List<string>();

        foreach (var entry in Directory.EnumerateFileSystemEntries(folder))
        {
            var name = Path.GetFileName(entry);
            if (string.Equals(name, exeName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (IsIgnoredSystemFile(entry, name))
            {
                continue;
            }

            others.Add(name);
        }

        if (others.Count == 0)
        {
            return true;
        }

        var sample = string.Join("、", others.Take(4));
        var more = others.Count > 4 ? $" 等 {others.Count} 项" : "";
        Native.ShowWarning(
            $"为了正常使用，请把 ranpin.exe 放进一个单独的文件夹。\n\n" +
            $"当前文件夹中还有：{sample}{more}。\n\n" +
            $"文件夹里只能有 ranpin.exe。",
            "Ranpin");
        return false;
    }

    private static bool IsIgnoredSystemFile(string path, string name)
    {
        if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        try
        {
            var attributes = File.GetAttributes(path);
            return attributes.HasFlag(FileAttributes.Hidden) || attributes.HasFlag(FileAttributes.System);
        }
        catch
        {
            return false;
        }
    }
}
