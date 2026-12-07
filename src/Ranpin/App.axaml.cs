using System.Diagnostics;
using Microsoft.Win32;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Ranpin.Core;
using Ranpin.Views;

namespace Ranpin;

public partial class App : Application
{
    public static bool IsDev { get; internal set; }
    public static bool IsExiting { get; private set; }
    public static bool IsSystemShuttingDown { get; private set; }
    public static AppState State { get; private set; } = null!;
    public static TrayIcon? Tray { get; private set; }
    public static MainWindow? Main { get; private set; }
    public static SettingsWindow? Settings { get; private set; }
    public static OverlayWindow? Overlay { get; private set; }

    private static TrayMenuWindow? _trayMenu;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            CrashGuard.InstallDispatcher();

            try
            {
                SystemEvents.SessionEnding += (_, _) => IsSystemShuttingDown = true;
            }
            catch
            {
                // 某些精简环境不支持 SessionEnding，忽略。
            }

            State = new AppState(IsDev);
            State.ResetAllRounds();
            ApplyTheme(State.Data.Settings.Theme, save: false);
            SetupTray();
            AutoStart.Ensure(State.Data.Settings.AutoStart);
            TimeSyncInstaller.TryRun();
            ClassIslandMonitor.Start();

            if (Program.Instance != null)
            {
                Program.Instance.ShowRequested += () => Dispatcher.UIThread.Post(ShowMain);
            }

            if (!Program.HasArg("--no-overlay"))
            {
                State.Data.Settings.OverlayCollapsed = false;
                ShowOverlay();
            }

            if (Program.HasArg("--show-main"))
            {
                ShowMain();
            }

            if (Program.HasArg("--show-settings"))
            {
                ShowSettings();
            }

            if (Program.HasArg("--show-menu"))
            {
                Dispatcher.UIThread.Post(() => ShowTrayMenu());
            }

            if (Program.HasArg("--crash-test"))
            {
                Dispatcher.UIThread.Post(() => throw new InvalidOperationException("crash test"));
            }

            desktop.Exit += (_, _) =>
            {
                IsExiting = true;
                try
                {
                    Tray?.Dispose();
                    Program.Instance?.Dispose();
                }
                catch
                {
                    // 退出阶段忽略清理异常。
                }
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    public static void ApplyTheme(string theme, bool save = true)
    {
        Current!.RequestedThemeVariant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;

        foreach (var window in new Window?[] { Main, Settings, Overlay, _trayMenu })
        {
            if (window != null)
            {
                WindowTheme.Apply(window);
            }
        }

        if (save && State != null)
        {
            State.Data.Settings.Theme = theme;
            State.Save();
        }
    }

    private static void SetupTray()
    {
        var icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Ranpin.App/Assets/ranpin.ico")));
        Tray = new TrayIcon
        {
            Icon = icon,
            ToolTipText = "Ranpin 随机点名",
            IsVisible = true
        };
        Tray.Clicked += (_, _) => ShowTrayMenu();

        // 左键继续使用自绘菜单；右键使用系统原生菜单，提供同样的操作。
        var nativeMenu = new NativeMenu();
        var showMain = new NativeMenuItem("显示主界面");
        showMain.Click += (_, _) => ShowMain();
        nativeMenu.Items.Add(showMain);

        var toggleOverlay = new NativeMenuItem("显示/隐藏悬浮窗");
        toggleOverlay.Click += (_, _) => ToggleOverlay();
        nativeMenu.Items.Add(toggleOverlay);

        var settings = new NativeMenuItem("设置");
        settings.Click += (_, _) => ShowSettings();
        nativeMenu.Items.Add(settings);

        nativeMenu.Items.Add(new NativeMenuItemSeparator());

        var restart = new NativeMenuItem("重启应用");
        restart.Click += (_, _) => RestartApp();
        nativeMenu.Items.Add(restart);

        var exit = new NativeMenuItem("退出应用");
        exit.Click += (_, _) => ExitApp();
        nativeMenu.Items.Add(exit);

        // 右键消息会先经过 TrayRightClickHook，改为打开同一个自绘菜单；
        // 原生菜单保留作为消息钩子不可用时的兜底。
        Tray.Menu = nativeMenu;
        TrayRightClickHook.Install();
    }

    public static void ShowTrayMenu(bool toggle = true)
    {
        if (_trayMenu is { IsVisible: true })
        {
            if (toggle)
            {
                _trayMenu.Close();
            }

            return;
        }

        _trayMenu = new TrayMenuWindow();
        _trayMenu.Closed += (_, _) => _trayMenu = null;
        _trayMenu.Show();
        _trayMenu.Activate();
    }

    public static void ShowMain()
    {
        if (Main == null)
        {
            Main = new MainWindow();
            Main.Closed += (_, _) => Main = null;
        }

        if (!Main.IsVisible)
        {
            Main.Show();
        }

        if (Main.WindowState == WindowState.Minimized)
        {
            Main.WindowState = WindowState.Normal;
        }

        Main.Activate();
    }

    public static async void ShowSettings()
    {
        if (Settings is { IsVisible: true })
        {
            Settings.Activate();
            return;
        }

        if (!await PasswordGate.VerifyForSettingsAsync())
        {
            return;
        }

        if (Settings == null)
        {
            Settings = new SettingsWindow();
            Settings.Closed += (_, _) => Settings = null;
        }

        if (!Settings.IsVisible)
        {
            Settings.Show();
        }

        Settings.Activate();
    }

    public static void ShowOverlay()
    {
        if (Overlay == null)
        {
            Overlay = new OverlayWindow();
            Overlay.Closed += (_, _) =>
            {
                Overlay = null;
                State.Data.Settings.OverlayVisible = false;
                State.Save();
            };
        }

        if (!Overlay.IsVisible)
        {
            Overlay.Show();
        }

        State.Data.Settings.OverlayVisible = true;
        State.Save();
    }

    public static void HideOverlay()
    {
        Overlay?.Hide();
        State.Data.Settings.OverlayVisible = false;
        State.Save();
    }

    public static void ToggleOverlay()
    {
        if (Overlay is { IsVisible: true })
        {
            HideOverlay();
        }
        else
        {
            ShowOverlay();
        }
    }

    public static void OpenDataFolder()
    {
        try
        {
            Directory.CreateDirectory(State.Store.Folder);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{State.Store.Folder}\"",
                UseShellExecute = true
            });
        }
        catch
        {
            // 忽略。
        }
    }

    public static string ClassIslandPluginFolder
    {
        get
        {
            var candidates = new[]
            {
                @"C:\Obslist\ClassIsland\data\Plugins",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClassIsland", "Plugins"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClassIsland", "Plugins")
            };

            return candidates.FirstOrDefault(Directory.Exists) ?? candidates[0];
        }
    }

    public static void ExitApp()
    {
        if (IsExiting)
        {
            return;
        }

        IsExiting = true;
        try
        {
            State.Save();
        }
        catch
        {
            // 忽略。
        }

        Tray?.Dispose();
        Tray = null;
        (Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }

    public static void RestartApp()
    {
        if (IsExiting)
        {
            return;
        }

        try
        {
            State.Save();
            var target = AppPaths.StartTarget;
            var arguments = Program.BuildRestartArguments();
            if (AppPaths.HasLauncher)
            {
                arguments = "--launcher " + arguments;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = target,
                Arguments = arguments,
                WorkingDirectory = AppPaths.BaseDirectory,
                UseShellExecute = false
            });
        }
        catch
        {
            Native.ShowWarning("重启失败，请手动关闭并重新打开 Ranpin。");
            return;
        }

        IsExiting = true;
        Tray?.Dispose();
        Tray = null;
        (Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }

    public static void ShowAbout()
    {
        Native.MessageBoxW(IntPtr.Zero,
            "Ranpin 随机点名\n\n轻量课堂点名 / 闪抽工具\n与 ClassIsland 联动显示抽取结果。",
            "关于 Ranpin",
            Native.MB_OK | Native.MB_ICONINFORMATION);
    }
}
