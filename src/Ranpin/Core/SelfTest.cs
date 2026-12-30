using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ranpin.Core;

public static class SelfTest
{
    public static int Run()
    {
        var log = new List<string>();
        try
        {
            TestNoRepeat(log);
            TestRandom(log);
            TestWeights(log);
            TestJson(log);
            TestDataStoreBackup(log);
            TestXlsx(log);
            log.Add("PASS");
            Write(log);
            return 0;
        }
        catch (Exception ex)
        {
            log.Add("FAIL: " + ex);
            Write(log);
            return 1;
        }
    }

    private static void TestNoRepeat(List<string> log)
    {
        var group = MakeGroup("A", "B", "C");
        var service = new DrawService();

        var first = service.Draw(group, DrawMode.NoRepeat, WeightMode.Static, 2);
        Assert(first.Actual == 2 && first.RoundNumber == 1, "第一轮应抽 2 人");
        var second = service.Draw(group, DrawMode.NoRepeat, WeightMode.Static, 2);
        Assert(second.Actual == 1 && second.Capped, "剩余 1 人时应只抽 1 人");
        Assert(first.Students.Concat(second.Students).Select(s => s.Id).Distinct().Count() == 3, "一轮内不能重复");
        var third = service.Draw(group, DrawMode.NoRepeat, WeightMode.Static, 2);
        Assert(third.RoundNumber == 2, "抽完一轮后应进入下一轮");
        log.Add($"no-repeat: r1={first.Actual}, r2={second.Actual}, round3={third.RoundNumber}");
    }

    private static void TestRandom(List<string> log)
    {
        var group = MakeGroup("A", "B", "C");
        var service = new DrawService();
        var result = service.Draw(group, DrawMode.Random, WeightMode.Static, 3);
        Assert(result.Actual == 3, "随机模式应抽满 3 人");
        Assert(result.Students.Select(s => s.Id).Distinct().Count() == 3, "同一次抽取内不能重复");
        var capped = service.Draw(group, DrawMode.Random, WeightMode.Static, 10);
        Assert(capped.Actual == 3, "抽取人数不能超过总人数");
        log.Add($"random: {result.Actual}, capped={capped.Capped}");
    }

    private static void TestWeights(List<string> log)
    {
        var student = new Student { Name = "A", Count = 2 };
        var weight = WeightCalculator.GetWeight(student, WeightMode.Dynamic);
        Assert(Math.Abs(weight - 1.0 / 3.0) < 0.0001, "动态权重公式应为 1/(n+1)");
        student.FixedWeight = 2.5;
        Assert(Math.Abs(WeightCalculator.GetWeight(student, WeightMode.Dynamic) - 2.5) < 0.0001, "固定权重应覆盖动态权重");
        log.Add($"weights: dynamic={weight:0.000}, fixed={WeightCalculator.GetWeight(student, WeightMode.Dynamic):0.00}");
    }

    private static void TestJson(List<string> log)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };
        var data = new AppData();
        data.Classes.Add(MakeGroup("A", "B"));
        data.Settings.DrawMode = DrawMode.Random;
        var json = JsonSerializer.Serialize(data, options);
        var back = JsonSerializer.Deserialize<AppData>(json, options);
        Assert(back != null && back.Classes.Count == 1 && back.Classes[0].Students.Count == 2, "JSON 往返失败");
        Assert(back!.Settings.DrawMode == DrawMode.Random, "枚举 JSON 往返失败");
        log.Add("json: ok");
    }

    private static void TestDataStoreBackup(List<string> log)
    {
        var appName = "Ranpin-SelfTest-" + Guid.NewGuid().ToString("N");
        var store = new DataStore(appName);
        try
        {
            var data = new AppData();
            data.Classes.Add(MakeGroup("A", "B"));
            store.Save(data);
            Assert(File.Exists(store.FilePath), "主数据文件未写入");
            Assert(File.Exists(store.BackupPath), "备份文件未写入");

            // 模拟断电把主文件清零（大小不变、内容全 0）。
            var len = new FileInfo(store.FilePath).Length;
            File.WriteAllBytes(store.FilePath, new byte[len]);

            var recovered = store.Load();
            Assert(recovered.Classes.Count == 1 && recovered.Classes[0].Students.Count == 2,
                "主文件损坏时应从备份恢复名单");
            Assert(Directory.GetFiles(store.Folder, "data.json.corrupt-*").Length > 0,
                "损坏文件应被保留");
            Assert(File.Exists(store.BackupPath), "恢复时不应破坏备份");
            log.Add("datastore: backup recovery ok");
        }
        finally
        {
            try
            {
                if (Directory.Exists(store.Folder))
                {
                    Directory.Delete(store.Folder, recursive: true);
                }
            }
            catch
            {
                // 清理失败忽略。
            }
        }
    }

    private static void TestXlsx(List<string> log)
    {
        const string path = @"C:\Obslist\2408_学生名单-SecRandom.xlsx";
        if (!File.Exists(path))
        {
            log.Add("xlsx: skipped");
            return;
        }

        var names = XlsxReader.ReadNames(path);
        Assert(names.Count > 0, "Excel 名单为空");
        log.Add($"xlsx: {names.Count} names, first={names[0]}");
    }

    private static ClassGroup MakeGroup(params string[] names)
    {
        return new ClassGroup
        {
            Students = names.Select(n => new Student { Name = n }).ToList()
        };
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Write(List<string> log)
    {
        try
        {
            var path = Path.Combine(Path.GetTempPath(), "ranpin-selftest.txt");
            File.WriteAllText(path, string.Join(Environment.NewLine, log), new UTF8Encoding(false));
        }
        catch
        {
            // 忽略。
        }
    }
}
