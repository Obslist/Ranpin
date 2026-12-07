namespace Ranpin.Core;

public static class AppPaths
{
    public static string BaseDirectory => AppContext.BaseDirectory;

    public static string LauncherPath => Path.Combine(BaseDirectory, "ranpin.exe");

    public static string AppPath =>
        Environment.ProcessPath ?? Path.Combine(BaseDirectory, "Ranpin.App.exe");

    public static bool HasLauncher =>
        Program.LaunchedByLauncher
        && File.Exists(LauncherPath)
        && !string.Equals(LauncherPath, AppPath, StringComparison.OrdinalIgnoreCase);

    public static string StartTarget => HasLauncher ? LauncherPath : AppPath;

    public static string StartArgsPrefix => HasLauncher ? "--launcher " : "";
}
