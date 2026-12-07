using System.Text.Json;
using System.Text.Json.Serialization;
using Ranpin.Core;

var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Ranpin", "data.json");
var data = JsonSerializer.Deserialize<AppData>(File.ReadAllText(path), new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    Converters = { new JsonStringEnumConverter() }
});
var source = data!.Classes[0];
var service = new DrawService();

var group = new ClassGroup { Name = source.Name };
foreach (var s in source.Students)
{
    group.Students.Add(new Student { Name = s.Name, Count = s.Count });
}

var firstCounts = group.Students.ToDictionary(s => s.Name, _ => 0);
const int rounds = 2000;
for (var r = 0; r < rounds; r++)
{
    group.RoundRemaining.Clear();
    group.RoundNumber = 0;
    var seen = new HashSet<string>();
    for (var i = 0; i < group.Students.Count; i++)
    {
        var result = service.Draw(group, DrawMode.NoRepeat, WeightMode.Dynamic, 1);
        var name = result.Students[0].Name;
        if (i == 0) firstCounts[name]++;
        if (!seen.Add(name))
        {
            Console.WriteLine("DUPLICATE IN ROUND: " + name);
            return;
        }
    }
}

Console.WriteLine("rounds=" + rounds + " no duplicates");
foreach (var name in new[] { "周彦均", "唐欣怡", "魏宇航", "张琛", "罗皓尹", "吕若涵" })
{
    Console.WriteLine(name + " first=" + firstCounts[name] + " expected=" + (rounds / 67.0).ToString("F1"));
}
Console.WriteLine("top first positions:");
foreach (var pair in firstCounts.OrderByDescending(p => p.Value).Take(10))
{
    Console.WriteLine(pair.Key + " " + pair.Value);
}
