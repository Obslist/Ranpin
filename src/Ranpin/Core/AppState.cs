namespace Ranpin.Core;

public sealed class AppState
{
    public static AppState Current { get; private set; } = null!;

    private readonly DrawService _drawService = new();

    public DataStore Store { get; }
    public AppData Data { get; private set; }

    public event Action? Changed;
    public event Action? ClassChanged;
    public event Action<DrawResult>? DrawCompleted;

    public AppState(bool dev)
    {
        Store = new DataStore(dev ? "Ranpin-Dev" : "Ranpin");
        Data = Store.Load();
        Normalize();
        Current = this;
    }

    public ClassGroup CurrentClass
    {
        get
        {
            var selected = Data.Classes.FirstOrDefault(c => c.Id == Data.Settings.SelectedClassId);
            if (selected != null)
            {
                return selected;
            }

            selected = Data.Classes[0];
            Data.Settings.SelectedClassId = selected.Id;
            return selected;
        }
    }

    public void Save()
    {
        try
        {
            Store.Save(Data);
        }
        catch
        {
            // 磁盘写入失败时不弹窗打断课堂使用。
        }

        Changed?.Invoke();
    }

    public DrawResult Draw(int requested, string source = "点名")
    {
        var group = CurrentClass;
        var result = _drawService.Draw(
            group,
            Data.Settings.DrawMode,
            Data.Settings.WeightMode,
            requested,
            Data.Settings.ShieldEnabled,
            Data.Settings.ShieldCount,
            Data.Settings.MaxGapEnabled,
            Data.Settings.MaxGap);
        DrawHistory.Append(group, Data.Settings.DrawMode, Data.Settings.WeightMode, source, result);
        Save();
        DrawCompleted?.Invoke(result);
        return result;
    }

    public void ResetRound()
    {
        var group = CurrentClass;
        group.RoundRemaining.Clear();
        group.RoundNumber = 0;
        // 屏蔽按“接下来 N 个被抽到的人”计算，重置轮次不能绕过屏蔽。
        Save();
    }

    public void ResetAllRounds()
    {
        foreach (var group in Data.Classes)
        {
            group.RoundRemaining.Clear();
            group.RoundNumber = 0;
            // 启动/重置轮次只重置轮次，不清除屏蔽冷却。
        }

        Save();
    }

    public void ClearHistory()
    {
        var group = CurrentClass;
        foreach (var student in group.Students)
        {
            // 清空历史只清零次数；固定权重本身保持不变。
            student.Count = 0;
        }

        Save();
    }

    public void ClearShieldCooldowns()
    {
        ClearShieldCooldowns(CurrentClass);
        Save();
    }

    private static void ClearShieldCooldowns(ClassGroup group)
    {
        foreach (var student in group.Students)
        {
            student.ShieldCooldown = 0;
        }
    }

    public double GetWeight(Student student) => WeightCalculator.GetWeight(student, Data.Settings.WeightMode);

    public void SetClass(string classId)
    {
        if (Data.Classes.All(c => c.Id != classId))
        {
            return;
        }

        Data.Settings.SelectedClassId = classId;
        Save();
        ClassChanged?.Invoke();
    }

    public void AddStudents(IEnumerable<string> names)
    {
        var group = CurrentClass;
        var existing = group.Students
            .Select(s => s.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var roundInProgress = Data.Settings.DrawMode == DrawMode.NoRepeat && group.RoundNumber > 0;
        var added = 0;

        foreach (var raw in names)
        {
            var name = (raw ?? "").Trim();
            if (name.Length == 0 || name.Length > 60 || !existing.Add(name))
            {
                continue;
            }

            var student = new Student { Name = name };
            group.Students.Add(student);
            added++;
            if (roundInProgress)
            {
                group.RoundRemaining.Add(student.Id);
            }
        }

        if (added > 0)
        {
            Data.Settings.DrawCount = Math.Clamp(Data.Settings.DrawCount, 1, Math.Max(1, group.Students.Count));
            Save();
        }
    }

    public void RemoveStudents(IEnumerable<string> studentIds)
    {
        var group = CurrentClass;
        var ids = studentIds.ToHashSet(StringComparer.Ordinal);
        group.Students.RemoveAll(s => ids.Contains(s.Id));
        group.RoundRemaining.RemoveAll(ids.Contains);
        Data.Settings.DrawCount = Math.Clamp(Data.Settings.DrawCount, 1, Math.Max(1, group.Students.Count));
        Save();
    }

    public void ClearStudents()
    {
        var group = CurrentClass;
        group.Students.Clear();
        group.RoundRemaining.Clear();
        group.RoundNumber = 0;
        Data.Settings.DrawCount = 1;
        Save();
    }

    public void AddClass(string name)
    {
        name = name.Trim();
        if (name.Length == 0)
        {
            return;
        }

        var group = new ClassGroup { Name = name };
        Data.Classes.Add(group);
        Data.Settings.SelectedClassId = group.Id;
        Save();
        ClassChanged?.Invoke();
    }

    public void RenameClass(string classId, string name)
    {
        name = name.Trim();
        var group = Data.Classes.FirstOrDefault(c => c.Id == classId);
        if (group == null || name.Length == 0)
        {
            return;
        }

        group.Name = name;
        Save();
        ClassChanged?.Invoke();
    }

    public void DeleteClass(string classId)
    {
        var group = Data.Classes.FirstOrDefault(c => c.Id == classId);
        if (group == null || Data.Classes.Count <= 1)
        {
            return;
        }

        Data.Classes.Remove(group);
        if (Data.Settings.SelectedClassId == classId)
        {
            Data.Settings.SelectedClassId = Data.Classes[0].Id;
        }

        Save();
        ClassChanged?.Invoke();
    }

    public void SetFixedWeight(string studentId, double? weight)
    {
        var student = CurrentClass.Students.FirstOrDefault(s => s.Id == studentId);
        if (student == null)
        {
            return;
        }

        student.FixedWeight = weight is null ? null : Math.Clamp(weight.Value, 0.01, 99.99);
        Save();
    }

    public void ResetFixedWeights()
    {
        foreach (var student in CurrentClass.Students)
        {
            student.FixedWeight = null;
        }

        Save();
    }

    private void Normalize()
    {
        Data.Settings ??= new AppSettings();
        Data.Classes ??= new List<ClassGroup>();

        foreach (var group in Data.Classes)
        {
            group.Id = string.IsNullOrWhiteSpace(group.Id) ? Guid.NewGuid().ToString("N") : group.Id;
            group.Name = string.IsNullOrWhiteSpace(group.Name) ? "未命名班级" : group.Name.Trim();
            group.Students ??= new List<Student>();
            group.RoundRemaining ??= new List<string>();

            foreach (var student in group.Students)
            {
                student.Id = string.IsNullOrWhiteSpace(student.Id) ? Guid.NewGuid().ToString("N") : student.Id;
                student.Name = (student.Name ?? "").Trim();
                student.Count = Math.Max(0, student.Count);
                student.ShieldCooldown = Math.Max(0, student.ShieldCooldown);
            }

            group.Students.RemoveAll(s => s.Name.Length == 0);
            var ids = group.Students.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
            group.RoundRemaining.RemoveAll(id => !ids.Contains(id));
            group.RoundNumber = Math.Max(0, group.RoundNumber);
        }

        if (Data.Classes.Count == 0)
        {
            Data.Classes.Add(new ClassGroup());
        }

        if (Data.Classes.All(c => c.Id != Data.Settings.SelectedClassId))
        {
            Data.Settings.SelectedClassId = Data.Classes[0].Id;
        }

        Data.Settings.DrawCount = Math.Clamp(Data.Settings.DrawCount, 1, 200);
        Data.Settings.ShieldCount = Math.Clamp(Data.Settings.ShieldCount, 1, 200);
        Data.Settings.MaxGap = Math.Clamp(Data.Settings.MaxGap, 1, 5);
        if (Data.Settings.BreakLockMode is not (BreakLockMode.BreakOnly or BreakLockMode.ClassOnly))
        {
            Data.Settings.BreakLockMode = BreakLockMode.BreakOnly;
        }

        Data.Settings.RestrictedSubjects ??= new List<string>();
        Data.Settings.RestrictedSubjects = Data.Settings.RestrictedSubjects
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (Data.Settings.Theme is not ("Light" or "Dark"))
        {
            Data.Settings.Theme = "Light";
        }

        if (Data.Settings.CrashAction is not (CrashAction.Restart or CrashAction.Exit))
        {
            Data.Settings.CrashAction = CrashAction.Restart;
        }
    }
}
