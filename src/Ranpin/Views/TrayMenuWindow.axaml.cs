using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Ranpin.Core;

namespace Ranpin.Views;

public partial class TrayMenuWindow : Window
{
    private TextBlock? _overlayText;
    private bool _closing;

    public TrayMenuWindow()
    {
        AvaloniaXamlLoader.Load(this);
        _overlayText = this.FindControl<TextBlock>("OverlayText");
        if (_overlayText != null)
        {
            _overlayText.Text = App.Overlay is { IsVisible: true } ? "隐藏悬浮窗" : "显示悬浮窗";
        }

        WindowTheme.Attach(this);
        Opened += (_, _) => PositionAtCursor();
        Deactivated += (_, _) => CloseMenu();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                CloseMenu();
            }
        };
    }

    private void PositionAtCursor()
    {
        if (!Native.GetCursorPos(out var cursor))
        {
            return;
        }

        var point = new PixelPoint(cursor.X, cursor.Y);
        var screen = Screens.ScreenFromPoint(point) ?? Screens.Primary;
        if (screen == null)
        {
            return;
        }

        var scale = screen.Scaling <= 0 ? 1 : screen.Scaling;
        var width = (int)Math.Ceiling(Bounds.Width * scale);
        var height = (int)Math.Ceiling(Bounds.Height * scale);
        var area = screen.WorkingArea;

        var x = cursor.X - width + 10;
        var y = cursor.Y - height - 10;
        if (y < area.Y + 6)
        {
            y = cursor.Y + 12;
        }

        x = Math.Clamp(x, area.X + 6, Math.Max(area.X + 6, area.Right - width - 6));
        y = Math.Clamp(y, area.Y + 6, Math.Max(area.Y + 6, area.Bottom - height - 6));
        Position = new PixelPoint(x, y);
    }

    private void CloseMenu()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        Close();
    }

    private void ShowMain_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        CloseMenu();
        App.ShowMain();
    }

    private void ShowOverlay_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        CloseMenu();
        App.ToggleOverlay();
    }

    private void Settings_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        CloseMenu();
        App.ShowSettings();
    }

    private void Restart_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        CloseMenu();
        App.RestartApp();
    }

    private void Exit_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        CloseMenu();
        App.ExitApp();
    }
}
