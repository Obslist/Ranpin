using System.Runtime.InteropServices;

namespace Ranpin.Core;

public static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    public static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    public const uint MB_OK = 0x00000000;
    public const uint MB_ICONWARNING = 0x00000030;
    public const uint MB_ICONINFORMATION = 0x00000040;

    public static void ShowWarning(string text, string caption = "Ranpin")
    {
        MessageBoxW(IntPtr.Zero, text, caption, MB_OK | MB_ICONWARNING);
    }
}
