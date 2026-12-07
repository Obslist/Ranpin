using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Ranpin.Core;

namespace Ranpin.Views;

public partial class ToastWindow : Window
{
    private static ToastWindow? _current;
    private static DispatcherTimer? _hideTimer;

    private TextBlock _labelText = null!;
    private TextBlock _nameText = null!;

    public ToastWindow()
    {
        AvaloniaXamlLoader.Load(this);
        _labelText = this.FindControl<TextBlock>("LabelText")!;
        _nameText = this.FindControl<TextBlock>("NameText")!;

        WindowTheme.Attach(this);
        Opened += (_, _) => PlaceAtBottomCenter();
        Closed += (_, _) =>
        {
            if (ReferenceEquals(_current, this))
            {
                _current = null;
            }
        };
    }

    public static void Show(string text, string label = "本次闪抽")
    {
        // 复用一个隐藏窗口，避免每次提示都新建/销毁 Topmost 透明窗口。
        // 旧实现连续点击时会反复触发窗口创建和 DWM 合成，在旧电脑上明显卡顿。
        var window = _current;
        if (window == null)
        {
            window = new ToastWindow();
            _current = window;
        }

        window._labelText.Text = label;
        window._nameText.Text = text;

        if (!window.IsVisible)
        {
            window.Show();
        }

        window.PlaceAtBottomCenter();
        _hideTimer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _hideTimer.Stop();
        _hideTimer.Tick -= OnHideTimerTick;
        _hideTimer.Tick += OnHideTimerTick;
        _hideTimer.Start();
    }

    private static void OnHideTimerTick(object? sender, EventArgs e)
    {
        _hideTimer?.Stop();
        _current?.Hide();
    }

    private void PlaceAtBottomCenter()
    {
        var screen = Screens.Primary;
        if (screen == null)
        {
            return;
        }

        var scale = screen.Scaling <= 0 ? 1 : screen.Scaling;
        var width = (int)Math.Ceiling(Bounds.Width * scale);
        var height = (int)Math.Ceiling(Bounds.Height * scale);
        var area = screen.WorkingArea;

        var x = area.X + (area.Width - width) / 2;
        var y = area.Bottom - height - (int)(54 * scale);
        Position = new PixelPoint(x, Math.Max(area.Y, y));
    }
}
