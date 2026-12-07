using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Ranpin.Core;

namespace Ranpin.Views.Pages;

public sealed class WeightRow
{
    public Student Student { get; }
    public double Weight { get; }

    public WeightRow(Student student, double weight)
    {
        Student = student;
        Weight = weight;
    }

    public string Name => Student.Name;
    public string CountText => Student.Count.ToString();
    public string WeightText => WeightCalculator.Format(Weight);
    public bool IsFixed => Student.FixedWeight.HasValue;
}

public enum WeightSort
{
    Name,
    Count,
    Weight
}

public partial class WeightPage : UserControl
{
    private RadioButton _noRepeatRadio = null!;
    private RadioButton _randomRadio = null!;
    private RadioButton _staticRadio = null!;
    private RadioButton _dynamicRadio = null!;
    private TextBlock _modeHint = null!;
    private TextBlock _nameHeaderText = null!;
    private TextBlock _countHeaderText = null!;
    private TextBlock _weightHeaderText = null!;
    private ListBox _studentList = null!;
    private Button _clearHistoryButton = null!;
    private ToggleSwitch _shieldToggle = null!;
    private NumericUpDown _shieldCountBox = null!;
    private ToggleSwitch _maxGapToggle = null!;
    private NumericUpDown _maxGapBox = null!;

    private bool _loading;
    private WeightSort _sort = WeightSort.Name;
    private bool _ascending = true;

    public WeightPage()
    {
        AvaloniaXamlLoader.Load(this);

        _noRepeatRadio = this.FindControl<RadioButton>("NoRepeatRadio")!;
        _randomRadio = this.FindControl<RadioButton>("RandomRadio")!;
        _staticRadio = this.FindControl<RadioButton>("StaticRadio")!;
        _dynamicRadio = this.FindControl<RadioButton>("DynamicRadio")!;
        _modeHint = this.FindControl<TextBlock>("ModeHint")!;
        _nameHeaderText = this.FindControl<TextBlock>("NameHeaderText")!;
        _countHeaderText = this.FindControl<TextBlock>("CountHeaderText")!;
        _weightHeaderText = this.FindControl<TextBlock>("WeightHeaderText")!;
        _studentList = this.FindControl<ListBox>("StudentList")!;
        _clearHistoryButton = this.FindControl<Button>("ClearHistoryButton")!;
        _shieldToggle = this.FindControl<ToggleSwitch>("ShieldToggle")!;
        _shieldCountBox = this.FindControl<NumericUpDown>("ShieldCountBox")!;
        _maxGapToggle = this.FindControl<ToggleSwitch>("MaxGapToggle")!;
        _maxGapBox = this.FindControl<NumericUpDown>("MaxGapBox")!;

        _loading = true;
        _noRepeatRadio.IsChecked = App.State.Data.Settings.DrawMode == DrawMode.NoRepeat;
        _randomRadio.IsChecked = App.State.Data.Settings.DrawMode == DrawMode.Random;
        _staticRadio.IsChecked = App.State.Data.Settings.WeightMode == WeightMode.Static;
        _dynamicRadio.IsChecked = App.State.Data.Settings.WeightMode == WeightMode.Dynamic;
        _loading = false;

        App.State.Changed += Refresh;
        Refresh();
    }

    public async void OpenEditor()
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner == null)
        {
            return;
        }

        var editor = new WeightEditWindow();
        await editor.ShowDialog(owner);
        Refresh();
    }

    private void Mode_Checked(object? sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        // 用 sender 判断当前被选中的单选项。Avalonia 的 GroupName 取消旧选项
        // 与触发新选项 Checked 的先后顺序并不固定，直接读另一个 RadioButton
        // 的 IsChecked 可能会读到旧的选中状态，导致“不重复抽取”被写成“随机抽取”。
        if (ReferenceEquals(sender, _noRepeatRadio) || ReferenceEquals(sender, _randomRadio))
        {
            App.State.Data.Settings.DrawMode = ReferenceEquals(sender, _randomRadio)
                ? DrawMode.Random
                : DrawMode.NoRepeat;
        }

        if (ReferenceEquals(sender, _staticRadio) || ReferenceEquals(sender, _dynamicRadio))
        {
            App.State.Data.Settings.WeightMode = ReferenceEquals(sender, _dynamicRadio)
                ? WeightMode.Dynamic
                : WeightMode.Static;
        }

        App.State.Save();
        Refresh();
    }

    private void Refresh()
    {
        var group = App.State.CurrentClass;
        var rows = group.Students
            .Select(s => new WeightRow(s, App.State.GetWeight(s)))
            .ToList();

        Comparison<WeightRow> comparison = _sort switch
        {
            WeightSort.Count => (a, b) => a.Student.Count.CompareTo(b.Student.Count),
            WeightSort.Weight => (a, b) => a.Weight.CompareTo(b.Weight),
            _ => (a, b) => WeightCalculator.NameComparer.Compare(a.Name, b.Name)
        };

        rows.Sort(comparison);
        if (!_ascending)
        {
            rows.Reverse();
        }

        _studentList.ItemsSource = null;
        _studentList.ItemsSource = rows;
        _clearHistoryButton.IsEnabled = group.Students.Count > 0;

        var maxShield = Math.Max(1, group.Students.Count);
        _loading = true;
        _shieldToggle.IsChecked = App.State.Data.Settings.ShieldEnabled;
        _shieldCountBox.Maximum = maxShield;
        _shieldCountBox.Value = Math.Clamp(App.State.Data.Settings.ShieldCount, 1, maxShield);
        _shieldCountBox.IsEnabled = App.State.Data.Settings.ShieldEnabled;
        _maxGapToggle.IsChecked = App.State.Data.Settings.MaxGapEnabled;
        _maxGapBox.Value = Math.Clamp(App.State.Data.Settings.MaxGap, 1, 5);
        _maxGapBox.IsEnabled = App.State.Data.Settings.MaxGapEnabled;
        _loading = false;

        _nameHeaderText.Text = "姓名" + (_sort == WeightSort.Name ? (_ascending ? " ↑" : " ↓") : "");
        _countHeaderText.Text = "抽取次数" + (_sort == WeightSort.Count ? (_ascending ? " ↑" : " ↓") : "");
        _weightHeaderText.Text = "权重" + (_sort == WeightSort.Weight ? (_ascending ? " ↑" : " ↓") : "");

        _modeHint.Text = App.State.Data.Settings.WeightMode == WeightMode.Dynamic
            ? "动态权重：权重 = 1 / (抽取次数 + 1)；每抽一次立即按最新次数重算，不重复模式下轮内仍然不重复。"
            : "静态权重：默认权重 1.00；每抽一次计算一次，不重复模式下轮内仍然不重复。";
    }

    private void Shield_Toggled(object? sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        var enabled = _shieldToggle.IsChecked == true;
        App.State.Data.Settings.ShieldEnabled = enabled;
        if (!enabled)
        {
            App.State.ClearShieldCooldowns();
        }

        App.State.Save();
        Refresh();
    }

    private void ShieldCount_ValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        var max = Math.Max(1, App.State.CurrentClass.Students.Count);
        App.State.Data.Settings.ShieldCount = Math.Clamp((int)(_shieldCountBox.Value ?? 1), 1, max);
        App.State.Save();
    }

    private void MaxGap_Toggled(object? sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        App.State.Data.Settings.MaxGapEnabled = _maxGapToggle.IsChecked == true;
        App.State.Save();
        Refresh();
    }

    private void MaxGap_ValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        App.State.Data.Settings.MaxGap = Math.Clamp((int)(_maxGapBox.Value ?? 3), 1, 5);
        App.State.Save();
    }

    private async void ClearHistory_Click(object? sender, RoutedEventArgs e)
    {
        var group = App.State.CurrentClass;
        if (group.Students.Count == 0)
        {
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        var ok = await PromptWindow.Confirm(
            owner,
            "清空历史记录",
            $"确定清空“{group.Name}”所有同学的抽取次数吗？\n固定权重本身会保留，但固定权重同学的抽取次数也会一起清零。");
        if (!ok)
        {
            return;
        }

        App.State.ClearHistory();
        Refresh();
        _modeHint.Text = "所有同学的抽取次数已清零；固定权重保持不变。";
    }

    private void SortName_Click(object? sender, RoutedEventArgs e) => SetSort(WeightSort.Name);

    private void SortCount_Click(object? sender, RoutedEventArgs e) => SetSort(WeightSort.Count);

    private void SortWeight_Click(object? sender, RoutedEventArgs e) => SetSort(WeightSort.Weight);

    private void SetSort(WeightSort sort)
    {
        if (_sort == sort)
        {
            _ascending = !_ascending;
        }
        else
        {
            _sort = sort;
            _ascending = true;
        }

        Refresh();
    }
}
