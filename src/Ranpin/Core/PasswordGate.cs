using Ranpin.Views;

namespace Ranpin.Core;

public static class PasswordGate
{
    public static async Task<bool> VerifyForSettingsAsync()
    {
        var owner = App.Main is { IsVisible: true } ? App.Main : null;
        return await PasswordWindow.ShowAsync(owner, setup: !PasswordStore.HasPassword);
    }

    public static async Task<bool> UnlockBreakAsync()
    {
        var owner = App.Main is { IsVisible: true } ? App.Main : null;
        return await PasswordWindow.ShowAsync(owner, setup: !PasswordStore.HasPassword);
    }
}
