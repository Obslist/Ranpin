using Ranpin.Core;

var group = new ClassGroup();
for (var i = 1; i <= 10; i++)
{
    group.Students.Add(new Student { Name = "S" + i });
}

var service = new DrawService();
var first = service.Draw(group, DrawMode.Random, WeightMode.Static, 1, true, 5).Students[0];
Console.WriteLine("first=" + first.Name + " cooldown=" + first.ShieldCooldown);
for (var i = 1; i <= 6; i++)
{
    var next = service.Draw(group, DrawMode.Random, WeightMode.Static, 1, true, 5).Students[0];
    Console.WriteLine($"next{i}={next.Name} firstCooldown={first.ShieldCooldown} hitFirst={ReferenceEquals(next, first)}");
}
