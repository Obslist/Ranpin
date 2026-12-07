using Ranpin.Core;

var group = new ClassGroup { Name = "测试班" };
group.Students.Add(new Student { Name = "全荃", Count = 3 });
group.Students.Add(new Student { Name = "张三 & <李四>", Count = 0, FixedWeight = 0.01 });
group.Students.Add(new Student { Name = "王五", Count = 12 });

var path = @"C:\Obslist\test-roster.xlsx";
using (var stream = File.Create(path))
{
    RosterExcel.Export(stream, group, WeightMode.Dynamic);
}

Console.WriteLine(path + " " + new FileInfo(path).Length);
