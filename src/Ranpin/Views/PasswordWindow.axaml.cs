using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Ranpin.Core;

namespace Ranpin.Views;

public partial class PasswordWindow : Window
{
    private readonly bool _setup;
    private bool _dialog;
    private bool _result;

    private TextBlock _titleText = null!;
    private TextBlock _messageText = null!;
    private TextBox _passwordBox = null!;
    private StackPanel _confirmPanel = null!;
    private TextBox _confirmBox = null!;
    private TextBlock _errorText = null!;

    public PasswordWindow() : this(false)
    {
    }

    public PasswordWindow(bool setup)
    {
        _setup = setup;
        AvaloniaXamlLoader.Load(this);

        _titleText = this.FindControl<TextBlock>("TitleText")!;
        _messageText = this.FindControl<TextBlock>("MessageText")!;
        _passwordBox = this.FindControl<TextBox>("PasswordBox")!;
        _confirmPanel = this.FindControl<StackPanel>("ConfirmPanel")!;
        _confirmBox = this.FindControl<TextBox>("ConfirmBox")!;
        _errorText = this.FindControl<TextBlock>("ErrorText")!;

        if (setup)
        {
            Title = "设置密码 - Ranpin";
            _titleText.Text = "设置密码";
            _messageText.Text = "首次进入设置需要设置一个密码。密码只保存哈希，不保存明文。";
            _confirmPanel.IsVisible = true;
        }
        else
        {
            Title = "验证密码 - Ranpin";
            _titleText.Text = "验证密码";
            _messageText.Text = "请输入密码以进入设置。";
            _confirmPanel.IsVisible = false;
        }

        WindowTheme.Attach(this);
        KeyDown += OnKeyDown;
        Opened += (_, _) => _passwordBox.Focus();
    }

    public static async Task<bool> ShowAsync(Window? owner, bool setup)
    {
        var window = new PasswordWindow(setup);
        if (owner != null && owner.IsVisible)
        {
            window._dialog = true;
            return await window.ShowDialog<bool>(owner);
        }

        var completion = new TaskCompletionSource<bool>();
        window.Closed += (_, _) => completion.TrySetResult(window._result);
        window.Show();
        window.Activate();
        return await completion.Task;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Finish(false);
        }
        else if (e.Key == Key.Enter)
        {
            Submit();
        }
    }

    private void Ok_Click(object? sender, RoutedEventArgs e)
    {
        Submit();
    }

    private void Cancel_Click(object? sender, RoutedEventArgs e)
    {
        Finish(false);
    }

    private void Submit()
    {
        var password = _passwordBox.Text ?? "";
        if (_setup)
        {
            if (password.Length < 4)
            {
                _errorText.Text = "密码至少需要 4 个字符。";
                return;
            }

            if (!string.Equals(password, _confirmBox.Text, StringComparison.Ordinal))
            {
                _errorText.Text = "两次输入的密码不一致。";
                return;
            }

            if (!PasswordStore.Set(password))
            {
                _errorText.Text = "保存密码失败，请检查数据目录是否可写。";
                return;
            }

            Finish(true);
            return;
        }

        if (!PasswordStore.Verify(password))
        {
            _errorText.Text = "密码不正确。";
            _passwordBox.SelectAll();
            _passwordBox.Focus();
            return;
        }

        Finish(true);
    }

    private void Finish(bool result)
    {
        _result = result;
        if (_dialog)
        {
            Close(result);
        }
        else
        {
            Close();
        }
    }
}
