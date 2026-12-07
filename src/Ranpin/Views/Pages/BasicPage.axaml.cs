using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Ranpin.Core;
using Ranpin.Views;

namespace Ranpin.Views.Pages;

public partial class BasicPage : UserControl
{
    private ToggleSwitch _autoStartToggle = null!;
    private RadioButton _lightRadio = null!;
    private RadioButton _darkRadio = null!;
    private TextBlock _dataPathText = null!;
    private TextBlock _pluginPathText = null!;
    private RadioButton _crashRestartRadio = null!;
    private RadioButton _crashExitRadio = null!;
    private TextBlock _historyPathText = null!;
    private TextBlock _historyStatusText = null!;
    private ToggleSwitch _timeSyncToggle = null!;
    private Button _changePasswordButton = null!;
    private Button _clearLogsButton = null!;
    private TextBlock _securityStatusText = null!;
    private bool _loading;

    public BasicPage()
    {
        AvaloniaXamlLoader.Load(this);

        _autoStartToggle = this.FindControl<ToggleSwitch>("AutoStartToggle")!;
        _lightRadio = this.FindControl<RadioButton>("LightRadio")!;
        _darkRadio = this.FindControl<RadioButton>("DarkRadio")!;
        _dataPathText = this.FindControl<TextBlock>("DataPathText")!;
        _pluginPathText = this.FindControl<TextBlock>("PluginPathText")!;
        _crashRestartRadio = this.FindControl<RadioButton>("CrashRestartRadio")!;
        _crashExitRadio = this.FindControl<RadioButton>("CrashExitRadio")!;
        _historyPathText = this.FindControl<TextBlock>("HistoryPathText")!;
        _historyStatusText = this.FindControl<TextBlock>("HistoryStatusText")!;
        _timeSyncToggle = this.FindControl<ToggleSwitch>("TimeSyncToggle")!;
        _changePasswordButton = this.FindControl<Button>("ChangePasswordButton")!;
        _clearLogsButton = this.FindControl<Button>("ClearLogsButton")!;
        _securityStatusText = this.FindControl<TextBlock>("SecurityStatusText")!;
        _autoStartToggle.IsCheckedChanged += AutoStart_Toggled;
        _timeSyncToggle.IsCheckedChanged += TimeSync_Toggled;
        _changePasswordButton.Content = PasswordStore.HasPassword ? "修改密码" : "设置密码";

        _loading = true;
        _autoStartToggle.IsChecked = App.State.Data.Settings.AutoStart;
        _lightRadio.IsChecked = App.State.Data.Settings.Theme != "Dark";
        _darkRadio.IsChecked = App.State.Data.Settings.Theme == "Dark";
        _crashRestartRadio.IsChecked = App.State.Data.Settings.CrashAction == CrashAction.Restart;
        _crashExitRadio.IsChecked = App.State.Data.Settings.CrashAction == CrashAction.Exit;
        _timeSyncToggle.IsChecked = App.State.Data.Settings.TimeSyncEnabled;
        _dataPathText.Text = App.State.Store.Folder;
        _pluginPathText.Text = App.ClassIslandPluginFolder;
        _historyPathText.Text = DrawHistory.FilePath;
        _loading = false;
    }

    private void AutoStart_Toggled(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        var enabled = _autoStartToggle.IsChecked == true;
        if (!AutoStart.SetEnabled(enabled))
        {
            _loading = true;
            _autoStartToggle.IsChecked = !enabled;
            _loading = false;
            Native.ShowWarning("创建开机自启动快捷方式失败。请检查启动文件夹是否可写。");
            return;
        }

        App.State.Data.Settings.AutoStart = enabled;
        App.State.Save();
    }

    private async void TimeSync_Toggled(object? sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        if (_timeSyncToggle.IsChecked != true)
        {
            App.State.Data.Settings.TimeSyncEnabled = false;
            App.State.Save();
            return;
        }

        _timeSyncToggle.IsEnabled = false;
        _loading = true;
        try
        {
            if (!await TimeSyncInstaller.EnsureTaskAsync())
            {
                _timeSyncToggle.IsChecked = false;
                Native.ShowWarning("创建自动对时计划任务失败。请确认已允许 UAC 提权，或系统任务计划服务可用。");
                return;
            }

            App.State.Data.Settings.TimeSyncEnabled = true;
            App.State.Save();
            TimeSyncInstaller.TryRun();
        }
        finally
        {
            _loading = false;
            _timeSyncToggle.IsEnabled = true;
        }
    }

    private void Theme_Checked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        // 不能读取另一个 RadioButton 的 IsChecked：Avalonia 触发新选项的
        // Checked 事件时，旧选项可能还没取消选中，会一直读到旧主题。
        var theme = ReferenceEquals(sender, _darkRadio) ? "Dark" : "Light";
        if (App.State.Data.Settings.Theme == theme)
        {
            return;
        }

        App.ApplyTheme(theme);
    }

    private async void ChangePassword_Click(object? sender, RoutedEventArgs e)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner == null)
        {
            return;
        }

        if (PasswordStore.HasPassword)
        {
            if (!await PasswordWindow.ShowAsync(owner, setup: false))
            {
                _securityStatusText.Text = "未修改密码。";
                return;
            }
        }

        if (await PasswordWindow.ShowAsync(owner, setup: true))
        {
            _changePasswordButton.Content = "修改密码";
            _securityStatusText.Text = "设置密码已更新。";
        }
        else
        {
            _securityStatusText.Text = "已取消设置密码。";
        }
    }

    private async void ClearLogs_Click(object? sender, RoutedEventArgs e)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        var ok = await PromptWindow.Confirm(
            owner,
            "清除日志",
            "确定删除崩溃日志、对时日志和插件日志吗？名单、密码和抽取记录不会受到影响。");
        if (!ok)
        {
            return;
        }

        var removed = LogFiles.Clear();
        _securityStatusText.Text = removed > 0
            ? $"已清除 {removed} 个日志文件。"
            : "没有可清除的日志文件。";
    }

    private void OpenHistory_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            DrawHistory.EnsureFile();
            Process.Start(new ProcessStartInfo
            {
                FileName = DrawHistory.FilePath,
                UseShellExecute = true
            });
            _historyStatusText.Text = "已用默认程序打开抽取记录。";
        }
        catch (Exception ex)
        {
            _historyStatusText.Text = "打开失败：" + ex.Message;
        }
    }

    private async void ClearHistory_Click(object? sender, RoutedEventArgs e)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        var ok = await PromptWindow.Confirm(owner, "清空抽取记录", "确定清空所有抽取历史记录吗？此操作不可撤销。");
        if (!ok)
        {
            return;
        }

        _historyStatusText.Text = DrawHistory.Clear()
            ? "抽取记录已清空。"
            : "清空失败，请检查记录文件是否正被其他程序打开。";
    }

    private void Crash_Checked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        var action = _crashExitRadio.IsChecked == true ? CrashAction.Exit : CrashAction.Restart;
        if (App.State.Data.Settings.CrashAction == action)
        {
            return;
        }

        App.State.Data.Settings.CrashAction = action;
        App.State.Save();
    }
}
