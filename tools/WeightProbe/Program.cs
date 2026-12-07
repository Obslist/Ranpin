using System.Text.Json;
using System.Text.Json.Serialization;
using Ranpin.Core;

var dataPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
    "Ranpin", "data.json");
var appData = JsonSerializer.Deserialize<AppData>(
    File.ReadAllText(dataPath),
    new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    });
var source = appData?.Classes.FirstOrDefault();
if (source == null || source.Students.Count == 0)
{
    Console.WriteLine("没有找到名单数据。");
    return;
}

var service = new DrawService();

// 1) 权重是否真的生效：两个学生，计数 0 与 5，动态权重分别为 1 和 1/6。
var trial = new ClassGroup { Name = "权重对照" };
var low = new Student { Name = "低次数" };
var high = new Student { Name = "高次数", Count = 5 };
trial.Students.Add(low);
trial.Students.Add(high);
var lowWins = 0;
const int ratioRuns = 20000;
for (var i = 0; i < ratioRuns; i++)
{
    low.Count = 0;
    high.Count = 5;
    var result = service.Draw(trial, DrawMode.Random, WeightMode.Dynamic, 1);
    if (ReferenceEquals(result.Students[0], low))
    {
        lowWins++;
    }
}
Console.WriteLine($"权重对照（实际 DrawService）：低次数 {lowWins}/{ratioRuns} = {lowWins * 100.0 / ratioRuns:F2}%");
Console.WriteLine("理论值：1/(1+1/6) = 85.71%");

// 2) 67 人动态权重长期是否趋于均衡。
var group = new ClassGroup { Name = source.Name };
foreach (var s in source.Students)
{
    group.Students.Add(new Student { Name = s.Name });
}
foreach (var s in group.Students)
{
    s.Count = 0;
    s.FixedWeight = null;
}

const int draws = 8000;
for (var i = 0; i < draws; i++)
{
    service.Draw(group, DrawMode.Random, WeightMode.Dynamic, 1);
}

var counts = group.Students.Select(s => s.Count).ToList();
Console.WriteLine($"67 人动态权重 {draws} 次：min={counts.Min()} max={counts.Max()} avg={counts.Average():F2}");
Console.WriteLine("分布（前 10）：" + string.Join(", ", counts.OrderBy(x => x).Take(10)));

var staticGroup = new ClassGroup { Name = source.Name };
foreach (var s in source.Students)
{
    staticGroup.Students.Add(new Student { Name = s.Name });
}
for (var i = 0; i < draws; i++)
{
    service.Draw(staticGroup, DrawMode.Random, WeightMode.Static, 1);
}
var staticCounts = staticGroup.Students.Select(s => s.Count).ToList();
Console.WriteLine($"67 人静态权重 {draws} 次：min={staticCounts.Min()} max={staticCounts.Max()} avg={staticCounts.Average():F2}");
