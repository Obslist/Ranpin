using System.ComponentModel;
using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Ranpin.Core;
using Ranpin.Views.Pages;

namespace Ranpin.Views;

public sealed class WeightEditRow : INotifyPropertyChanged
{
    private string _weightText;
    private bool _isFixed;

    public Student Student { get; }

    public WeightEditRow(Student student, string weightText)
    {
        Student = student;
        _weightText = weightText;
        _isFixed = student.FixedWeight.HasValue;
    }

    public string Name => Student.Name;
    public string CountText => Student.Count.ToString();

    public string WeightText
    {
        get => _weightText;
        set
        {
            if (_weightText == value)
            {
                return;
            }

            _weightText = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(WeightText)));
        }
    }

    public bool IsFixed
    {
        get => _isFixed;
        set
        {
            if (_isFixed == value)
            {
                return;
            }

            _isFixed = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsFixed)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class WeightEditWindow : Window
{
    private ListBox _studentList = null!;
    private TextBlock _nameHeaderText = null!;
    private TextBlock _countHeaderText = null!;
    private TextBlock _weightHeaderText = null!;
    private TextBlock _statusText = null!;
    private WeightSort _sort = WeightSort.Name;
    private bool _ascending = true;

    public WeightEditWindow()
    {
        AvaloniaXamlLoader.Load(this);

        _studentList = this.FindControl<ListBox>("StudentList")!;
        _nameHeaderText = this.FindControl<TextBlock>("NameHeaderText")!;
        _countHeaderText = this.FindControl<TextBlock>("CountHeaderText")!;
        _weightHeaderText = this.FindControl<TextBlock>("WeightHeaderText")!;
        _statusText = this.FindControl<TextBlock>("StatusText")!;

        WindowTheme.Attach(this);
        Refresh();
    }

    private void Refresh()
    {
        var rows = App.State.CurrentClass.Students
            .Select(s => new WeightEditRow(s, WeightCalculator.Format(App.State.GetWeight(s))))
            .ToList();

        Comparison<WeightEditRow> comparison = _sort switch
        {
            WeightSort.Count => (a, b) => a.Student.Count.CompareTo(b.Student.Count),
            WeightSort.Weight => (a, b) => App.State.GetWeight(a.Student).CompareTo(App.State.GetWeight(b.Student)),
            _ => (a, b) => WeightCalculator.NameComparer.Compare(a.Name, b.Name)
        };

        rows.Sort(comparison);
        if (!_ascending)
        {
            rows.Reverse();
        }

        _studentList.ItemsSource = null;
        _studentList.ItemsSource = rows;

        _nameHeaderText.Text = "姓名" + (_sort == WeightSort.Name ? (_ascending ? " ↑" : " ↓") : "");
        _countHeaderText.Text = "抽取次数" + (_sort == WeightSort.Count ? (_ascending ? " ↑" : " ↓") : "");
        _weightHeaderText.Text = "权重" + (_sort == WeightSort.Weight ? (_ascending ? " ↑" : " ↓") : "");
    }

    private void WeightBox_GotFocus(object? sender, GotFocusEventArgs e)
    {
        if (sender is TextBox box)
        {
            box.Tag = box.Text;
            box.SelectAll();
        }
    }

    private void WeightBox_LostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is not TextBox box)
        {
            return;
        }

        // 只是点进来看一眼、没有改动时，不应该把权重固定住。
        if (string.Equals(box.Tag as string, box.Text, StringComparison.Ordinal))
        {
            return;
        }

        Commit(box);
    }

    private void WeightBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox box)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            Commit(box);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (box.DataContext is WeightEditRow row)
            {
                box.Text = row.WeightText;
                box.Tag = row.WeightText;
            }

            e.Handled = true;
        }
    }

    private void Commit(TextBox? box)
    {
        if (box?.DataContext is not WeightEditRow row)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(box.Text))
        {
            App.State.SetFixedWeight(row.Student.Id, null);
            row.IsFixed = false;
            row.WeightText = WeightCalculator.Format(App.State.GetWeight(row.Student));
            box.Text = row.WeightText;
            box.Tag = row.WeightText;
            _statusText.Text = $"{row.Name} 已恢复默认权重。";
            return;
        }

        if (!TryParseWeight(box.Text, out var weight))
        {
            box.Text = row.WeightText;
            box.Tag = row.WeightText;
            _statusText.Text = "权重需要是 0.01 到 99.99 之间的数字。";
            return;
        }

        App.State.SetFixedWeight(row.Student.Id, weight);
        row.IsFixed = true;
        row.WeightText = WeightCalculator.Format(weight);
        box.Text = row.WeightText;
        box.Tag = row.WeightText;
        _statusText.Text = $"{row.Name} 的权重已固定为 {row.WeightText}。";
    }

    private static bool TryParseWeight(string text, out double weight)
    {
        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out weight) &&
            !double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out weight))
        {
            return false;
        }

        return weight is >= 0.01 and <= 99.99;
    }

    private void ClearRow_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.DataContext is not WeightEditRow row)
        {
            return;
        }

        App.State.SetFixedWeight(row.Student.Id, null);
        row.IsFixed = false;
        row.WeightText = WeightCalculator.Format(App.State.GetWeight(row.Student));
        _statusText.Text = $"{row.Name} 已恢复默认权重。";
    }

    private void ResetAll_Click(object? sender, RoutedEventArgs e)
    {
        App.State.ResetFixedWeights();
        Refresh();
        _statusText.Text = "所有人的权重都已恢复默认。";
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

    private void Close_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
