using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Ranpin.Core;
using Ranpin.Views.Pages;

namespace Ranpin.Views;

public partial class SettingsWindow : Window
{
    private ListBox _nav = null!;
    private ContentControl _pageHost = null!;
    private TextBlock _pageTitle = null!;
    private TextBlock _versionText = null!;

    private readonly BasicPage _basicPage = new();
    private readonly RosterPage _rosterPage = new();
    private readonly WeightPage _weightPage = new();
    private readonly LinkPage _linkPage = new();

    public SettingsWindow()
    {
        AvaloniaXamlLoader.Load(this);

        _nav = this.FindControl<ListBox>("Nav")!;
        _pageHost = this.FindControl<ContentControl>("PageHost")!;
        _pageTitle = this.FindControl<TextBlock>("PageTitle")!;
        _versionText = this.FindControl<TextBlock>("VersionText")!;

        _versionText.Text = "Ranpin v1.0";
        WindowTheme.Attach(this);
        WindowMotion.Attach(this);
        WindowChrome.Attach(
            this,
            this.FindControl<Border>("DragBar")!,
            this.FindControl<Button>("TitleMinButton")!,
            this.FindControl<Button>("TitleMaxButton")!,
            this.FindControl<Button>("TitleCloseButton")!);
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        Closing += (_, e) =>
        {
            if (!App.IsExiting)
            {
                e.Cancel = true;
                Hide();
            }
        };

        _nav.SelectedIndex = 0;
    }

    private void Nav_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_pageHost == null)
        {
            return;
        }

        var index = Math.Max(0, _nav.SelectedIndex);
        _pageHost.Content = index switch
        {
            1 => _rosterPage,
            2 => _weightPage,
            3 => _linkPage,
            _ => _basicPage
        };

        _pageTitle.Text = index switch
        {
            1 => "名单管理",
            2 => "权重调整",
            3 => "联动管理",
            _ => "基本设置"
        };

        if (index == 3)
        {
            _linkPage.RefreshStatus();
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_nav.SelectedIndex == 2 &&
            e.Key == Key.C &&
            e.KeyModifiers.HasFlag(KeyModifiers.Control) &&
            e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            e.Handled = true;
            _weightPage.OpenEditor();
        }
    }

    private void OpenData_Click(object? sender, RoutedEventArgs e)
    {
        App.OpenDataFolder();
    }
}
