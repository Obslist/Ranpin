using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Ranpin.Core;

namespace Ranpin.Views;

public partial class PromptWindow : Window
{
    private TextBlock _messageText = null!;
    private StackPanel _inputPanel = null!;
    private TextBlock _inputLabel = null!;
    private TextBox _inputBox = null!;

    public string InputText => _inputBox.Text?.Trim() ?? "";

    public PromptWindow()
    {
        AvaloniaXamlLoader.Load(this);
        _messageText = this.FindControl<TextBlock>("MessageText")!;
        _inputPanel = this.FindControl<StackPanel>("InputPanel")!;
        _inputLabel = this.FindControl<TextBlock>("InputLabel")!;
        _inputBox = this.FindControl<TextBox>("InputBox")!;

        WindowTheme.Attach(this);
        KeyDown += OnKeyDown;
        Opened += (_, _) => _inputBox.Focus();
    }

    public static async Task<string?> Ask(Window? owner, string title, string label, string initial)
    {
        if (owner == null)
        {
            return null;
        }

        var window = new PromptWindow
        {
            Title = title
        };
        window._messageText.Text = label;
        window._inputLabel.Text = label;
        window._inputPanel.IsVisible = true;
        window._inputBox.Text = initial;
        window._inputBox.SelectAll();

        var ok = await window.ShowDialog<bool>(owner);
        return ok ? window.InputText : null;
    }

    public static async Task<bool> Confirm(Window? owner, string title, string message)
    {
        if (owner == null)
        {
            return false;
        }

        var window = new PromptWindow
        {
            Title = title
        };
        window._messageText.Text = message;
        window._inputPanel.IsVisible = false;
        window._inputLabel.IsVisible = false;
        window._inputBox.IsVisible = false;
        window._inputBox.Text = "";

        return await window.ShowDialog<bool>(owner);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close(false);
        }
        else if (e.Key == Key.Enter)
        {
            Close(true);
        }
    }

    private void Ok_Click(object? sender, RoutedEventArgs e)
    {
        Close(true);
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }
}
