using System.Globalization;

namespace Ranpin.Core;

public enum DrawMode
{
    NoRepeat,
    Random
}

public enum WeightMode
{
    Static,
    Dynamic
}

public enum CrashAction
{
    Restart,
    Exit
}

public enum BreakLockMode
{
    BreakOnly,
    ClassOnly
}

public sealed class Student
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public int Count { get; set; }
    public double? FixedWeight { get; set; }
    public int ShieldCooldown { get; set; }
}

public sealed class ClassGroup
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "默认班级";
    public List<Student> Students { get; set; } = new();
    public List<string> RoundRemaining { get; set; } = new();
    public int RoundNumber { get; set; }
}

public sealed class AppSettings
{
    public string Theme { get; set; } = "Dark";
    public bool AutoStart { get; set; }
    public DrawMode DrawMode { get; set; } = DrawMode.NoRepeat;
    public WeightMode WeightMode { get; set; } = WeightMode.Static;
    public int DrawCount { get; set; } = 1;
    public bool OverlayVisible { get; set; }
    public double? OverlayX { get; set; }
    public double? OverlayY { get; set; }
    public bool OverlayCollapsed { get; set; }
    public CrashAction CrashAction { get; set; } = CrashAction.Restart;
    public bool BreakLockEnabled { get; set; } = true;
    // 兼容旧版本；新版界面使用下面三个独立复选条件。
    public BreakLockMode BreakLockMode { get; set; } = BreakLockMode.BreakOnly;
    public bool RestrictBreak { get; set; } = true;
    public bool RestrictUnmarked { get; set; }
    public bool RestrictSubjects { get; set; }
    public List<string> RestrictedSubjects { get; set; } = new();
    public bool ShieldEnabled { get; set; }
    public int ShieldCount { get; set; } = 5;
    public bool MaxGapEnabled { get; set; }
    public int MaxGap { get; set; } = 3;
    public bool TimeSyncEnabled { get; set; }
    public string? SelectedClassId { get; set; }
}

public sealed class AppData
{
    public int Version { get; set; } = 1;
    public AppSettings Settings { get; set; } = new();
    public List<ClassGroup> Classes { get; set; } = new();
}

public sealed record DrawResult(
    IReadOnlyList<Student> Students,
    int Requested,
    int Actual,
    int RoundNumber,
    bool RoundCompleted,
    bool Capped);

public static class WeightCalculator
{
    public static double GetWeight(Student student, WeightMode mode, int? effectiveCount = null)
    {
        if (student.FixedWeight is { } fixedWeight)
        {
            return Math.Max(0.01, fixedWeight);
        }

        var count = effectiveCount ?? student.Count;
        return mode == WeightMode.Dynamic
            ? 1.0 / (count + 1.0)
            : 1.0;
    }

    public static string Format(double weight) => weight.ToString("0.00", CultureInfo.InvariantCulture);

    public static readonly StringComparer NameComparer =
        StringComparer.Create(CultureInfo.GetCultureInfo("zh-CN"), ignoreCase: false);
}
