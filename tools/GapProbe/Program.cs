using Ranpin.Core;

var group = new ClassGroup();
for (var i = 0; i < 5; i++)
{
    group.Students.Add(new Student { Name = ((char)('A' + i)).ToString(), Count = i < 2 ? 2 : 0 });
}

var service = new DrawService();
Console.WriteLine("initial: A=2 B=2 C=0 D=0 E=0, gap=3");
for (var i = 1; i <= 8; i++)
{
    var result = service.Draw(group, DrawMode.Random, WeightMode.Static, 1, false, 0, true, 3);
    var name = result.Students[0].Name;
    var counts = group.Students.Select(s => $"{s.Name}={s.Count}").ToArray();
    Console.WriteLine($"pick{i}={name} gap={group.Students.Max(s => s.Count) - group.Students.Min(s => s.Count)} {string.Join(" ", counts)}");
}

// Fixed 0.01: observe whether it is really low priority in a weighted no-repeat round.
var fixedGroup = new ClassGroup();
for (var i = 0; i < 8; i++)
{
    fixedGroup.Students.Add(new Student { Name = ((char)('A' + i)).ToString() });
}
fixedGroup.Students[0].FixedWeight = 0.01;
for (var i = 0; i < 8; i++)
{
    var result = service.Draw(fixedGroup, DrawMode.NoRepeat, WeightMode.Static, 1);
    Console.Write(result.Students[0].Name + " ");
}
Console.WriteLine();
