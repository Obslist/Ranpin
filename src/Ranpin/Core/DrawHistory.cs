using System.Text;

namespace Ranpin.Core;

public static class DrawHistory
{
    private static readonly object Gate = new();

    public static string FilePath => Path.Combine(AppState.Current.Store.Folder, "draw-history.csv");

    public static void Append(ClassGroup group, DrawMode drawMode, WeightMode weightMode, string source, DrawResult result)
    {
        if (result.Students.Count == 0)
        {
            return;
        }

        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                var exists = File.Exists(FilePath) && new FileInfo(FilePath).Length > 0;

                using var writer = new StreamWriter(FilePath, append: true, new UTF8Encoding(true));
                if (!exists)
                {
                    writer.WriteLine(string.Join(",", new[]
                    {
                        "时间", "班级", "来源", "抽取方式", "权重模式", "轮次",
                        "请求人数", "实际人数", "姓名", "本轮剩余", "备注"
                    }.Select(Csv)));
                }

                var names = string.Join("、", result.Students.Select(s => s.Name));
                var remaining = drawMode == DrawMode.NoRepeat ? group.RoundRemaining.Count.ToString() : "—";
                var round = drawMode == DrawMode.NoRepeat
                    ? (result.RoundNumber == 0 ? 1 : result.RoundNumber).ToString()
                    : "—";
                var note = result.Capped
                    ? "本轮人数不足"
                    : result.RoundCompleted ? "本轮完成" : "";

                writer.WriteLine(string.Join(",", new[]
                {
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                    group.Name,
                    source,
                    drawMode == DrawMode.NoRepeat ? "不重复抽取" : "随机抽取",
                    weightMode == WeightMode.Dynamic ? "动态权重" : "静态权重",
                    round,
                    result.Requested.ToString(),
                    result.Actual.ToString(),
                    names,
                    remaining,
                    note
                }.Select(Csv)));
            }
        }
        catch
        {
            // 日志写入失败不打断点名。
        }
    }

    public static void EnsureFile()
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 0)
                {
                    return;
                }

                using var writer = new StreamWriter(FilePath, append: false, new UTF8Encoding(true));
                writer.WriteLine(string.Join(",", new[]
                {
                    "时间", "班级", "来源", "抽取方式", "权重模式", "轮次",
                    "请求人数", "实际人数", "姓名", "本轮剩余", "备注"
                }.Select(Csv)));
            }
        }
        catch
        {
            // 忽略。
        }
    }

    public static bool Clear()
    {
        try
        {
            lock (Gate)
            {
                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                }

                return true;
            }
        }
        catch
        {
            return false;
        }
    }

    private static string Csv(string value) =>
        "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
}
