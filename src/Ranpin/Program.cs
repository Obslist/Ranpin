using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia;
using Ranpin.Core;

[assembly: SupportedOSPlatform("windows")]

namespace Ranpin;

internal static class Program
{
    public static string[] StartupArgs { get; private set; } = Array.Empty<string>();
    public static SingleInstance? Instance { get; private set; }
    public static bool LaunchedByLauncher { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        StartupArgs = args;

        if (HasArg("--install-time-sync"))
        {
            Environment.Exit(TimeSyncInstaller.Install() ? 0 : 1);
            return;
        }

        if (HasArg("--selftest"))
        {
            Environment.Exit(SelfTest.Run());
            return;
        }

        var dev = HasArg("--dev");
        App.IsDev = dev;
        LaunchedByLauncher = HasArg("--launcher");
        CrashGuard.Install();

        WaitForRestartTarget();

        Instance = new SingleInstance(dev ? "Ranpin.Dev" : "Ranpin");
        if (!Instance.IsFirst)
        {
            return;
        }

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            Instance.Dispose();
            Instance = null;
        }
    }

    public static bool HasArg(string arg) =>
        StartupArgs.Any(a => string.Equals(a, arg, StringComparison.OrdinalIgnoreCase));

    public static string BuildRestartArguments()
    {
        var result = new List<string>();
        for (var i = 0; i < StartupArgs.Length; i++)
        {
            var arg = StartupArgs[i];
            if (string.Equals(arg, "--launcher", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(arg, "--crash-test", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(arg, "--restart", StringComparison.OrdinalIgnoreCase))
            {
                i++;
                continue;
            }

            result.Add(arg);
        }

        result.Add("--restart");
        result.Add(Environment.ProcessId.ToString());
        return string.Join(" ", result);
    }

    private static void WaitForRestartTarget()
    {
        var index = Array.FindIndex(StartupArgs, a => string.Equals(a, "--restart", StringComparison.OrdinalIgnoreCase));
        if (index < 0 || index + 1 >= StartupArgs.Length || !int.TryParse(StartupArgs[index + 1], out var pid))
        {
            return;
        }

        try
        {
            using var process = Process.GetProcessById(pid);
            process.WaitForExit(8000);
        }
        catch
        {
            // 旧进程已经退出。
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
