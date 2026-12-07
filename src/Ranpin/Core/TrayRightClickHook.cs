using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace Ranpin.Core;

/// <summary>
/// Avalonia 的 TrayIcon 只公开左键 Clicked 事件；右键会被内部转成原生菜单。
/// 这里把 Win32 平台消息窗口的 WndProc 串起来，在右键托盘消息到达时改为
/// 打开与左键相同的自绘菜单。
/// </summary>
public static class TrayRightClickHook
{
    private const int GwlWndProc = -4;
    private const uint WmContextMenu = 0x007B;
    private const uint WmTrayIcon = 0x8400;
    private const long WmRButtonDown = 0x0204;
    private const long WmRButtonUp = 0x0205;

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private static WndProcDelegate? _hook;
    private static IntPtr _original;
    private static IntPtr _window;

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);

    [DllImport("user32.dll", EntryPoint = "CallWindowProcW")]
    private static extern IntPtr CallWindowProc(IntPtr previous, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    public static void Install()
    {
        if (_window != IntPtr.Zero)
        {
            return;
        }

        try
        {
            var platformType = Type.GetType("Avalonia.Win32.Win32Platform, Avalonia.Win32");
            if (platformType == null)
            {
                return;
            }

            var instanceField = platformType.GetField("s_instance",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            var instance = instanceField?.GetValue(null);
            if (instance == null)
            {
                return;
            }

            var handleProperty = platformType.GetProperty("Handle",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (handleProperty?.GetValue(instance) is not IntPtr handle || handle == IntPtr.Zero)
            {
                return;
            }

            _window = handle;
            _hook = Hook;
            _original = SetWindowLongPtr(handle, GwlWndProc,
                Marshal.GetFunctionPointerForDelegate(_hook));
            if (_original == IntPtr.Zero)
            {
                _window = IntPtr.Zero;
                _hook = null;
            }
        }
        catch
        {
            _window = IntPtr.Zero;
            _hook = null;
        }
    }

    private static IntPtr Hook(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            var value = lParam.ToInt64();
            if (msg == WmContextMenu ||
                (msg == WmTrayIcon && (value == WmRButtonDown || value == WmRButtonUp)))
            {
                Dispatcher.UIThread.Post(() => App.ShowTrayMenu());
                return IntPtr.Zero;
            }
        }
        catch
        {
            // 消息处理失败时交回 Avalonia。
        }

        return CallWindowProc(_original, hWnd, msg, wParam, lParam);
    }
}
