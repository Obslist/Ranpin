using System.Diagnostics;
using System.Text;
using Avalonia.Threading;

namespace Ranpin.Core;

public static class CrashGuard
{
    private static int _handling;

    public static void Install()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Handle(e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            e.SetObserved();
            Log(e.Exception);
        };
    }

    public static void InstallDispatcher()
    {
        // 必须在 Avalonia 平台初始化完成后再订阅，否则会提前初始化 Dispatcher，
        // 导致 MainLoop 抛出 PlatformNotSupportedException。
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            e.Handled = true;
            Handle(e.Exception);
        };
    }

    private static void Handle(Exception? exception)
    {
        if (Interlocked.Exchange(ref _handling, 1) != 0)
        {
            return;
        }

        if (App.IsExiting)
        {
            Environment.Exit(0);
            return;
        }

        Log(exception);

        var action = CrashAction.Restart;
        try
        {
            action = App.State?.Data.Settings.CrashAction ?? CrashAction.Restart;
        }
        catch
        {
            // 配置尚未加载时按默认值处理。
        }

        if (action == CrashAction.Restart)
        {
            try
            {
                var target = AppPaths.StartTarget;
                var args = Program.BuildRestartArguments();
                if (AppPaths.HasLauncher)
                {
                    args = "--launcher " + args;
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = target,
                    Arguments = args,
                    WorkingDirectory = AppPaths.BaseDirectory,
                    UseShellExecute = false
                });
                LogText("restart launched: " + target + " " + args);
            }
            catch (Exception ex)
            {
                LogText("restart failed: " + ex);
            }
        }

        Environment.Exit(1);
    }

    private static void Log(Exception? exception)
    {
        LogText(exception?.ToString() ?? "unknown exception");
    }

    private static void LogText(string message)
    {
        try
        {
            var folder = App.State?.Store.Folder
                         ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Ranpin");
            Directory.CreateDirectory(folder);
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
            File.AppendAllText(Path.Combine(folder, "crash.log"), line, new UTF8Encoding(false));
        }
        catch
        {
            // 崩溃日志失败不应影响后续处理。
        }
    }
}
