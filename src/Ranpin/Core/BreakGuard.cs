using Avalonia.Controls;
using Ranpin.Views;

namespace Ranpin.Core;

public static class BreakGuard
{
    private static string? _breakKey;
    private static string? _unlockedKey;
    private static int _attempts;
    private static bool _unlocking;

    public static bool Enabled => App.State.Data.Settings.BreakLockEnabled;

    public static async Task<bool> ConfirmDrawAsync(Window? owner = null)
    {
        if (!Enabled)
        {
            Reset();
            return true;
        }

        var restriction = ClassIslandMonitor.GetCurrentRestriction();
        if (restriction == null)
        {
            Reset();
            return true;
        }

        var key = restriction.Key;

        if (!string.Equals(key, _breakKey, StringComparison.Ordinal))
        {
            _breakKey = key;
            _unlockedKey = null;
            _attempts = 0;
        }

        if (string.Equals(key, _unlockedKey, StringComparison.Ordinal))
        {
            return true;
        }

        _attempts++;
        if (_attempts < 4)
        {
            var message = restriction.Name.Contains("科目", StringComparison.Ordinal)
                ? "该科目已禁用"
                : restriction.Name.Contains("课间", StringComparison.Ordinal)
                    ? "课间禁用中"
                    : "当前时段禁用中";
            ToastWindow.Show(message, "提示");
            return false;
        }

        if (_unlocking)
        {
            return false;
        }

        _unlocking = true;
        try
        {
            if (await PasswordGate.UnlockBreakAsync())
            {
                _unlockedKey = key;
                return true;
            }

            return false;
        }
        finally
        {
            _unlocking = false;
        }
    }

    private static void Reset()
    {
        _breakKey = null;
        _unlockedKey = null;
        _attempts = 0;
    }
}
