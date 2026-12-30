using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Ranpin.Core;

namespace Ranpin.Views;

public partial class MainWindow : Window
{
    private TextBlock _classNameText = null!;
    private TextBlock _remainingText = null!;
    private TextBlock _emptyText = null!;
    private TextBlock _statusText = null!;
    private TextBlock _hintText = null!;
    private TextBlock _singleResult = null!;
    private ItemsControl _resultList = null!;
    private ScrollViewer _multiScroll = null!;
    private ProgressBar _progress = null!;
    private NumericUpDown _countBox = null!;
    private Button _startButton = null!;
    private Button _resetButton = null!;

    private bool _drawing;
    private bool _updating;
    private bool _hasResult;

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);

        _classNameText = this.FindControl<TextBlock>("ClassNameText")!;
        _remainingText = this.FindControl<TextBlock>("RemainingText")!;
        _emptyText = this.FindControl<TextBlock>("EmptyText")!;
        _statusText = this.FindControl<TextBlock>("StatusText")!;
        _hintText = this.FindControl<TextBlock>("HintText")!;
        _singleResult = this.FindControl<TextBlock>("SingleResult")!;
        _resultList = this.FindControl<ItemsControl>("ResultList")!;
        _multiScroll = this.FindControl<ScrollViewer>("MultiScroll")!;
        _progress = this.FindControl<ProgressBar>("Progress")!;
        _countBox = this.FindControl<NumericUpDown>("CountBox")!;
        _startButton = this.FindControl<Button>("StartButton")!;
        _resetButton = this.FindControl<Button>("ResetButton")!;

        WindowTheme.Attach(this);
        WindowMotion.Attach(this);
        WindowChrome.Attach(
            this,
            this.FindControl<Border>("DragBar")!,
            this.FindControl<Button>("TitleMinButton")!,
            this.FindControl<Button>("TitleMaxButton")!,
            this.FindControl<Button>("TitleCloseButton")!);
        App.State.Changed += OnStateChanged;
        App.State.ClassChanged += OnClassChanged;
        App.State.DrawCompleted += OnDrawCompleted;

        Closing += OnClosing;
        Opened += (_, _) => UpdateUi();
        Closed += (_, _) =>
        {
            App.State.Changed -= OnStateChanged;
            App.State.ClassChanged -= OnClassChanged;
            App.State.DrawCompleted -= OnDrawCompleted;
        };

        UpdateUi();
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (!App.IsExiting)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void OnStateChanged()
    {
        UpdateUi();
    }

    private void OnClassChanged()
    {
        _hasResult = false;
        ShowEmpty();
        UpdateUi();
    }

    private void OnDrawCompleted(DrawResult result)
    {
        if (IsVisible)
        {
            ShowResult(result);
        }
    }

    private void UpdateUi()
    {
        if (_updating)
        {
            return;
        }

        _updating = true;
        try
        {
            var group = App.State.CurrentClass;
            var count = group.Students.Count(s => !string.IsNullOrWhiteSpace(s.Name));

            _classNameText.Text = group.Name;
            _countBox.Maximum = Math.Max(1, count);
            var drawCount = Math.Clamp(App.State.Data.Settings.DrawCount, 1, Math.Max(1, count));
            _countBox.Value = drawCount;
            _startButton.IsEnabled = count > 0 && !_drawing;
            _resetButton.IsEnabled = count > 0 && !_drawing;

            if (App.State.Data.Settings.DrawMode == DrawMode.NoRepeat)
            {
                var round = group.RoundNumber == 0 ? 1 : group.RoundNumber;
                var remaining = group.RoundNumber == 0 ? count : group.RoundRemaining.Count;
                _remainingText.Text = $"第 {round} 轮 · 剩余 {remaining} 人";
            }
            else
            {
                _remainingText.Text = $"共 {count} 人";
            }

            if (count == 0)
            {
                _hintText.Text = "请先在 设置 → 名单管理 添加名单";
                if (!_hasResult)
                {
                    _emptyText.Text = "还没有名单";
                }
            }
            else
            {
                _hintText.Text = drawCount > count ? $"本次最多抽 {count} 人" : $"本次抽取 {drawCount} 人";
                if (!_hasResult)
                {
                    _emptyText.Text = "准备就绪";
                }
            }

            if (!_hasResult)
            {
                ShowEmpty();
            }
        }
        finally
        {
            _updating = false;
        }
    }

    private void ShowEmpty()
    {
        _singleResult.IsVisible = false;
        _multiScroll.IsVisible = false;
        _emptyText.IsVisible = true;
    }

    private void ShowResult(DrawResult result)
    {
        var names = result.Students.Select(s => s.Name).ToList();
        if (names.Count == 0)
        {
            _hasResult = false;
            ShowEmpty();
            return;
        }

        _hasResult = true;
        _emptyText.IsVisible = false;

        if (names.Count == 1)
        {
            _singleResult.Text = names[0];
            _singleResult.IsVisible = true;
            _multiScroll.IsVisible = false;
            _resultList.ItemsSource = null;
        }
        else
        {
            _singleResult.IsVisible = false;
            _multiScroll.IsVisible = true;
            _resultList.ItemsSource = names;
        }
    }

    private async void StartButton_Click(object? sender, RoutedEventArgs e)
    {
        if (_drawing)
        {
            return;
        }

        var group = App.State.CurrentClass;
        if (group.Students.Count == 0)
        {
            return;
        }

        if (!await BreakGuard.ConfirmDrawAsync(this))
        {
            return;
        }

        var requested = (int)(_countBox.Value ?? 1);
        _drawing = true;
        _startButton.IsEnabled = false;
        _statusText.Text = "正在抽取";
        _progress.Value = 0;
        _emptyText.IsVisible = false;
        _singleResult.IsVisible = false;
        _multiScroll.IsVisible = false;

        try
        {
            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.ElapsedMilliseconds < 1000)
            {
                _progress.Value = Math.Min(100, stopwatch.ElapsedMilliseconds / 10.0);
                await Task.Delay(16);
            }

            _progress.Value = 100;
            var result = App.State.Draw(requested, "主界面点名");
            ShowResult(result);
            _statusText.Text = result.Capped
                ? $"本轮仅剩 {result.Actual} 人，已全部抽出"
                : "抽取完成";
        }
        catch (Exception ex)
        {
            _progress.Value = 0;
            _statusText.Text = "抽取失败：" + ex.Message;
        }
        finally
        {
            _drawing = false;
            UpdateUi();
        }
    }

    private void CountBox_ValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_updating || _countBox.Value is null)
        {
            return;
        }

        var value = Math.Clamp((int)_countBox.Value.Value, 1, Math.Max(1, App.State.CurrentClass.Students.Count));
        App.State.Data.Settings.DrawCount = value;
        App.State.Save();
    }

    private void ResetButton_Click(object? sender, RoutedEventArgs e)
    {
        if (_drawing)
        {
            return;
        }

        App.State.ResetRound();
        _hasResult = false;
        _progress.Value = 0;
        ShowEmpty();
        _statusText.Text = "已重置，本轮重新开始";
        UpdateUi();
    }

    private void Settings_Click(object? sender, RoutedEventArgs e)
    {
        App.ShowSettings();
    }
}
