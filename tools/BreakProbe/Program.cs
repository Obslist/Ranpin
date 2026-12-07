using Ranpin.Core;

ClassIslandMonitor.Start();
await Task.Delay(2000);
Console.WriteLine("status=" + (ClassIslandMonitor.Status?.State ?? "null") + " schedule=" + (ClassIslandMonitor.Status?.Schedule.Count ?? 0));
foreach (var time in new[] { "15:59", "16:01", "16:07", "16:08", "16:49", "16:51", "17:01" })
{
    var parsed = TimeSpan.Parse(time);
    var at = DateTime.Today + parsed;
    var current = ClassIslandMonitor.GetCurrentBreak(at);
    Console.WriteLine($"{time}: {(current == null ? "not break" : $"{current.Name} {current.Start:hh\\:mm}-{current.End:hh\\:mm}")}");
}
