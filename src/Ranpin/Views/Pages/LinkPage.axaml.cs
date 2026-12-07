using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Ranpin.Core;

namespace Ranpin.Views.Pages;

public partial class LinkPage : UserControl
{
    private Ellipse _statusDot = null!;
    private TextBlock _statusTitle = null!;
    private TextBlock _statusDetail = null!;
    private TextBox _pluginPathBox = null!;
    private TextBlock _resultText = null!;
    private ToggleSwitch _breakLockToggle = null!;
    private CheckBox _breakRestrictCheck = null!;
    private CheckBox _unmarkedRestrictCheck = null!;
    private CheckBox _subjectRestrictCheck = null!;
    private Border _subjectSection = null!;
    private StackPanel _subjectListPanel = null!;
    private TextBlock _subjectHint = null!;
    private TextBlock _restrictionHint = null!;
    private ListBox _restrictedPeriodsList = null!;
    private TextBlock _scheduleStatusText = null!;
    private TextBlock _currentStatusText = null!;
    private bool _checking;
    private bool _loadingSettings;
    private bool _updatingSubjects;

    public LinkPage()
    {
        AvaloniaXamlLoader.Load(this);

        _statusDot = this.FindControl<Ellipse>("StatusDot")!;
        _statusTitle = this.FindControl<TextBlock>("StatusTitle")!;
        _statusDetail = this.FindControl<TextBlock>("StatusDetail")!;
        _pluginPathBox = this.FindControl<TextBox>("PluginPathBox")!;
        _resultText = this.FindControl<TextBlock>("ResultText")!;
        _breakLockToggle = this.FindControl<ToggleSwitch>("BreakLockToggle")!;
        _breakRestrictCheck = this.FindControl<CheckBox>("BreakRestrictCheck")!;
        _unmarkedRestrictCheck = this.FindControl<CheckBox>("UnmarkedRestrictCheck")!;
        _subjectRestrictCheck = this.FindControl<CheckBox>("SubjectRestrictCheck")!;
        _subjectSection = this.FindControl<Border>("SubjectSection")!;
        _subjectListPanel = this.FindControl<StackPanel>("SubjectListPanel")!;
        _subjectHint = this.FindControl<TextBlock>("SubjectHint")!;
        _restrictionHint = this.FindControl<TextBlock>("RestrictionHint")!;
        _restrictedPeriodsList = this.FindControl<ListBox>("RestrictedPeriodsList")!;
        _scheduleStatusText = this.FindControl<TextBlock>("ScheduleStatusText")!;
        _currentStatusText = this.FindControl<TextBlock>("CurrentStatusText")!;
        _pluginPathBox.Text = App.ClassIslandPluginFolder;

        _loadingSettings = true;
        var settings = App.State.Data.Settings;
        _breakLockToggle.IsChecked = settings.BreakLockEnabled;
        _breakRestrictCheck.IsChecked = settings.RestrictBreak;
        _unmarkedRestrictCheck.IsChecked = settings.RestrictUnmarked;
        _subjectRestrictCheck.IsChecked = settings.RestrictSubjects;
        _loadingSettings = false;

        ClassIslandMonitor.StatusChanged += RefreshRestrictions;
        RefreshRestrictions();
    }

    public async void RefreshStatus()
    {
        if (_checking)
        {
            return;
        }

        _checking = true;
        SetStatus("正在检测…", "正在连接 ClassIsland 插件。", "#94A3B8");
        try
        {
            var reply = await BridgeClient.PingAsync();
            if (reply.Ok)
            {
                SetStatus("已连接",
                    $"ClassIsland {reply.ClassIsland ?? "未知版本"} · Ranpin 插件 {reply.Version ?? "未知版本"}",
                    "#16A34A");
            }
            else
            {
                SetStatus("未连接", reply.Error ?? "无法连接 ClassIsland 插件。", "#DC2626");
            }
        }
        finally
        {
            _checking = false;
            RefreshRestrictions();
        }
    }

    private void BreakLock_Toggled(object? sender, RoutedEventArgs e)
    {
        if (_loadingSettings)
        {
            return;
        }

        App.State.Data.Settings.BreakLockEnabled = _breakLockToggle.IsChecked == true;
        App.State.Save();
        RefreshRestrictions();
    }

    private void Restriction_Changed(object? sender, RoutedEventArgs e)
    {
        if (_loadingSettings)
        {
            return;
        }

        var settings = App.State.Data.Settings;
        settings.RestrictBreak = _breakRestrictCheck.IsChecked == true;
        settings.RestrictUnmarked = _unmarkedRestrictCheck.IsChecked == true;
        settings.RestrictSubjects = _subjectRestrictCheck.IsChecked == true;
        App.State.Save();
        RefreshRestrictions();
    }

    private void Subject_Changed(object? sender, RoutedEventArgs e)
    {
        if (_loadingSettings || _updatingSubjects ||
            sender is not CheckBox checkBox || checkBox.Tag is not string subject)
        {
            return;
        }

        var settings = App.State.Data.Settings;
        var names = new List<string>(settings.RestrictedSubjects);
        if (checkBox.IsChecked == true)
        {
            if (!names.Contains(subject, StringComparer.OrdinalIgnoreCase))
            {
                names.Add(subject);
            }
        }
        else
        {
            names.RemoveAll(name => string.Equals(name, subject, StringComparison.OrdinalIgnoreCase));
        }

        settings.RestrictedSubjects = names
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        App.State.Save();
        RefreshRestrictions();
    }

    private void RefreshRestrictions()
    {
        if (_restrictedPeriodsList == null)
        {
            return;
        }

        var settings = App.State.Data.Settings;
        var status = ClassIslandMonitor.Status;

        _restrictionHint.Text = "选中哪些条件，就在哪些条件下禁用抽取；三个条件可以同时选中。";

        _loadingSettings = true;
        _breakRestrictCheck.IsChecked = settings.RestrictBreak;
        _unmarkedRestrictCheck.IsChecked = settings.RestrictUnmarked;
        _subjectRestrictCheck.IsChecked = settings.RestrictSubjects;
        _loadingSettings = false;

        _subjectSection.IsVisible = settings.RestrictSubjects;
        RefreshSubjectList(status, settings);

        if (status == null || status.Schedule.Count == 0)
        {
            _restrictedPeriodsList.ItemsSource = null;
            _scheduleStatusText.Text = "等待 ClassIsland 课表；ClassIsland 启动较慢时会沿用上次缓存。";
            _currentStatusText.Text = "当前课表状态未知，暂不限制。";
            return;
        }

        if (!settings.BreakLockEnabled)
        {
            _restrictedPeriodsList.ItemsSource = null;
            _scheduleStatusText.Text = $"课表已加载：{status.Schedule.Count} 个时间点。";
            _currentStatusText.Text = "时段限制当前未启用。";
            return;
        }

        var periods = ClassIslandMonitor.GetRestrictedPeriods();
        var rows = periods.Select(period =>
            $"{period.Start:hh\\:mm}–{period.End:hh\\:mm}  {period.Name}").ToList();
        _restrictedPeriodsList.ItemsSource = rows;
        _scheduleStatusText.Text = $"课表已加载：{status.Schedule.Count} 个时间点。";

        var current = ClassIslandMonitor.GetCurrentRestriction();
        _currentStatusText.Text = current != null
            ? $"当前：{current.Name}（禁用）"
            : "当前：可以抽取。";
    }

    private void RefreshSubjectList(ClassIslandStatus? status, AppSettings settings)
    {
        _updatingSubjects = true;
        try
        {
            _subjectListPanel.Children.Clear();
            var names = (status?.Subjects ?? new List<string>())
                .Concat(settings.RestrictedSubjects)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name, StringComparer.CurrentCulture)
                .ToList();

            if (names.Count == 0)
            {
                _subjectHint.Text = "尚未从 ClassIsland 读取到科目名称，请确认插件已加载。";
                return;
            }

            foreach (var name in names)
            {
                var checkBox = new CheckBox
                {
                    Content = name,
                    Tag = name,
                    IsChecked = settings.RestrictedSubjects
                        .Contains(name, StringComparer.OrdinalIgnoreCase)
                };
                checkBox.IsCheckedChanged += Subject_Changed;
                _subjectListPanel.Children.Add(checkBox);
            }

            _subjectHint.Text = $"已读取 {names.Count} 个科目。";
        }
        finally
        {
            _updatingSubjects = false;
        }
    }

    private void SetStatus(string title, string detail, string color)
    {
        _statusTitle.Text = title;
        _statusDetail.Text = detail;
        try
        {
            _statusDot.Fill = new SolidColorBrush(Color.Parse(color));
        }
        catch
        {
            // 忽略颜色解析错误。
        }
    }

    private async void Check_Click(object? sender, RoutedEventArgs e)
    {
        await Task.Yield();
        RefreshStatus();
    }

    private async void Test_Click(object? sender, RoutedEventArgs e)
    {
        _resultText.Text = "正在发送…";
        var reply = await BridgeClient.NotifyAsync("测试通知", 3);
        _resultText.Text = reply.Ok
            ? "测试通知已发送，请查看 ClassIsland 屏幕。"
            : "发送失败：" + (reply.Error ?? "未知错误");
    }

    private void OpenPluginFolder_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            var path = App.ClassIslandPluginFolder;
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{path}\"",
                UseShellExecute = true
            });
        }
        catch
        {
            _resultText.Text = "无法打开插件目录。";
        }
    }
}
