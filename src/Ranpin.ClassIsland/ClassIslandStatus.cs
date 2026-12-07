namespace Ranpin.ClassIsland;

public sealed class ClassIslandStatus
{
    public bool Ok { get; set; }
    public string? Error { get; set; }
    public bool IsBreaking { get; set; }
    public string State { get; set; } = "";
    public string Current { get; set; } = "";
    public string CurrentStart { get; set; } = "";
    public string CurrentEnd { get; set; } = "";
    public string NextClass { get; set; } = "";
    public string NextClassStart { get; set; } = "";
    public string BreakKey { get; set; } = "";
    public string PlanName { get; set; } = "";
    public bool TimerRunning { get; set; }
    public bool ClassPlanEnabled { get; set; }
    public List<string> Subjects { get; set; } = new();
    public List<ClassIslandScheduleItem> Schedule { get; set; } = new();
}

public sealed class ClassIslandScheduleItem
{
    public string Start { get; set; } = "";
    public string End { get; set; } = "";
    public string Type { get; set; } = "";
    public string Name { get; set; } = "";
    public string Subject { get; set; } = "";
}
