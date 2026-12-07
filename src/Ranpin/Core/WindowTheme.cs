using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Ranpin.Core;

public static class WindowTheme
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeLegacy = 19;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void Attach(Window window)
    {
        window.Opened += (_, _) =>
        {
            Apply(window);
            // DWM 有时会在窗口完成显示后重新应用标题栏样式，再补一次。
            DispatcherTimer.RunOnce(() => Apply(window), TimeSpan.FromMilliseconds(250));
        };
    }

    public static void Apply(Window window)
    {
        try
        {
            var handle = window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            if (handle == IntPtr.Zero)
            {
                return;
            }

            var dark = Application.Current?.RequestedThemeVariant == ThemeVariant.Dark;
            var value = dark ? 1 : 0;
            DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref value, sizeof(int));
            DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkModeLegacy, ref value, sizeof(int));
        }
        catch
        {
            // 旧系统不支持深色标题栏时忽略。
        }
    }
}
