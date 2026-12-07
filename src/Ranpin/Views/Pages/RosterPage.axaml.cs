using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Ranpin.Core;

namespace Ranpin.Views.Pages;

public partial class RosterPage : UserControl
{
    private ComboBox _classCombo = null!;
    private ListBox _studentList = null!;
    private TextBox _addBox = null!;
    private TextBlock _countText = null!;
    private TextBlock _statusText = null!;
    private bool _loading;

    public RosterPage()
    {
        AvaloniaXamlLoader.Load(this);

        _classCombo = this.FindControl<ComboBox>("ClassCombo")!;
        _studentList = this.FindControl<ListBox>("StudentList")!;
        _addBox = this.FindControl<TextBox>("AddBox")!;
        _countText = this.FindControl<TextBlock>("CountText")!;
        _statusText = this.FindControl<TextBlock>("StatusText")!;

        App.State.Changed += OnStateChanged;
        App.State.ClassChanged += OnClassChanged;

        RefreshClasses();
        RefreshStudents();
    }

    private void OnStateChanged()
    {
        RefreshStudents();
    }

    private void OnClassChanged()
    {
        RefreshClasses();
        RefreshStudents();
    }

    private void RefreshClasses()
    {
        _loading = true;
        try
        {
            _classCombo.ItemsSource = null;
            _classCombo.ItemsSource = App.State.Data.Classes;
            _classCombo.SelectedItem = App.State.CurrentClass;
        }
        finally
        {
            _loading = false;
        }
    }

    private void RefreshStudents()
    {
        var group = App.State.CurrentClass;
        _studentList.ItemsSource = null;
        _studentList.ItemsSource = group.Students;
        var round = group.RoundNumber == 0 ? 1 : group.RoundNumber;
        var remaining = group.RoundNumber == 0 ? group.Students.Count : group.RoundRemaining.Count;
        _countText.Text = $"{group.Students.Count} 人 · 第 {round} 轮剩余 {remaining} 人";
    }

    private void ClassCombo_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_loading || _classCombo.SelectedItem is not ClassGroup group)
        {
            return;
        }

        if (group.Id != App.State.CurrentClass.Id)
        {
            App.State.SetClass(group.Id);
        }
    }

    private void Add_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var raw = _addBox.Text ?? "";
        var names = raw.Split(
            new[] { '\n', '\r', '，', ',', '、', ';', '；', '\t' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (names.Length == 0)
        {
            _statusText.Text = "请输入姓名。";
            return;
        }

        var before = App.State.CurrentClass.Students.Count;
        App.State.AddStudents(names);
        var added = App.State.CurrentClass.Students.Count - before;
        _addBox.Text = "";
        _statusText.Text = added > 0 ? $"已添加 {added} 人。" : "没有新增（可能重名或为空）。";
    }

    private async void ExportExcel_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null)
            {
                return;
            }

            var group = App.State.CurrentClass;
            var safeName = string.Concat(group.Name.Split(Path.GetInvalidFileNameChars()));
            if (string.IsNullOrWhiteSpace(safeName))
            {
                safeName = "名单";
            }

            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "导出名单为 Excel",
                SuggestedFileName = safeName + "-名单.xlsx",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("Excel 工作簿")
                    {
                        Patterns = new[] { "*.xlsx" }
                    }
                }
            });

            if (file == null)
            {
                return;
            }

            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek)
            {
                stream.SetLength(0);
            }

            RosterExcel.Export(stream, group, App.State.Data.Settings.WeightMode);
            _statusText.Text = $"已导出「{group.Name}」名单：姓名、抽取次数、权重。";
        }
        catch (Exception ex)
        {
            _statusText.Text = "导出失败：" + ex.Message;
        }
    }

    private async void Import_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null)
            {
                return;
            }

            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择 Excel 名单",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Excel 工作簿")
                    {
                        Patterns = new[] { "*.xlsx" }
                    }
                }
            });

            if (files.Count == 0)
            {
                return;
            }

            var path = files[0].TryGetLocalPath();
            if (string.IsNullOrEmpty(path))
            {
                _statusText.Text = "无法读取所选文件。";
                return;
            }

            var names = XlsxReader.ReadNames(path);
            var before = App.State.CurrentClass.Students.Count;
            App.State.AddStudents(names);
            var added = App.State.CurrentClass.Students.Count - before;
            _statusText.Text = $"已从 {Path.GetFileName(path)} 读取 {names.Count} 个姓名，新增 {added} 人。";
        }
        catch (Exception ex)
        {
            _statusText.Text = "导入失败：" + ex.Message;
        }
    }

    private async void DeleteSelected_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var selected = _studentList.SelectedItems?.OfType<Student>().ToList() ?? new List<Student>();
        if (selected.Count == 0)
        {
            _statusText.Text = "请先选择要删除的姓名。";
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        var ok = await PromptWindow.Confirm(owner, "删除名单", $"确定删除选中的 {selected.Count} 人吗？");
        if (!ok)
        {
            return;
        }

        App.State.RemoveStudents(selected.Select(s => s.Id));
        _statusText.Text = $"已删除 {selected.Count} 人。";
    }

    private async void Clear_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var group = App.State.CurrentClass;
        if (group.Students.Count == 0)
        {
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        var ok = await PromptWindow.Confirm(owner, "清空名单", $"确定清空“{group.Name}”的全部 {group.Students.Count} 人吗？");
        if (!ok)
        {
            return;
        }

        App.State.ClearStudents();
        _statusText.Text = "名单已清空。";
    }

    private async void NewClass_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;
        var name = await PromptWindow.Ask(owner, "新建班级", "班级名称", "新班级");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        App.State.AddClass(name);
        _statusText.Text = $"已创建班级“{name.Trim()}”。";
    }

    private async void RenameClass_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var group = App.State.CurrentClass;
        var owner = TopLevel.GetTopLevel(this) as Window;
        var name = await PromptWindow.Ask(owner, "重命名班级", "班级名称", group.Name);
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        App.State.RenameClass(group.Id, name);
        _statusText.Text = "班级已重命名。";
    }

    private async void DeleteClass_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (App.State.Data.Classes.Count <= 1)
        {
            _statusText.Text = "至少需要保留一个班级。";
            return;
        }

        var group = App.State.CurrentClass;
        var owner = TopLevel.GetTopLevel(this) as Window;
        var ok = await PromptWindow.Confirm(owner, "删除班级", $"确定删除“{group.Name}”及其名单吗？此操作不可撤销。");
        if (!ok)
        {
            return;
        }

        App.State.DeleteClass(group.Id);
        _statusText.Text = "班级已删除。";
    }
}
