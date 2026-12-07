namespace Ranpin.Core;

public sealed class DrawService
{
    public DrawResult Draw(
        ClassGroup group,
        DrawMode drawMode,
        WeightMode weightMode,
        int requested,
        bool shieldEnabled = false,
        int shieldCount = 0,
        bool maxGapEnabled = false,
        int maxGap = 3)
    {
        var students = group.Students
            .Where(s => !string.IsNullOrWhiteSpace(s.Name))
            .ToList();

        if (students.Count == 0)
        {
            return new DrawResult(Array.Empty<Student>(), requested, 0, group.RoundNumber, true, false);
        }

        requested = Math.Clamp(requested, 1, students.Count);
        var byId = students.ToDictionary(s => s.Id, StringComparer.Ordinal);

        List<Student> pool;
        bool capped = false;

        if (drawMode == DrawMode.NoRepeat)
        {
            group.RoundRemaining.RemoveAll(id => !byId.ContainsKey(id));
            if (group.RoundRemaining.Count == 0)
            {
                group.RoundNumber++;
                // 轮次只维护“本轮还剩谁”的集合；权重在每次抽取前按最新次数重算。
                group.RoundRemaining = students.Select(s => s.Id).ToList();
            }

            pool = group.RoundRemaining.Select(id => byId[id]).ToList();
            if (requested > pool.Count)
            {
                requested = pool.Count;
                capped = true;
            }
        }
        else
        {
            pool = students.ToList();
        }

        maxGap = Math.Clamp(maxGap, 1, 5);
        var tempCounts = students.ToDictionary(s => s.Id, s => s.Count, StringComparer.Ordinal);

        List<Student> BuildEligible(List<Student> available)
        {
            IEnumerable<Student> candidates = available;

            if (shieldEnabled)
            {
                var shieldEligible = available.Where(s => s.ShieldCooldown <= 0).ToList();
                if (shieldEligible.Count > 0)
                {
                    candidates = shieldEligible;
                }
            }

            if (maxGapEnabled)
            {
                var counts = students.Select(s => tempCounts[s.Id]).ToArray();
                var min = counts.Min();
                var max = counts.Max();
                var gapEligible = max - min >= maxGap
                    ? candidates.Where(s => tempCounts[s.Id] == min).ToList()
                    : candidates.Where(s => tempCounts[s.Id] + 1 - min <= maxGap).ToList();

                if (gapEligible.Count > 0)
                {
                    candidates = gapEligible;
                }
            }

            return candidates.ToList();
        }

        var picked = new List<Student>(requested);
        var available = pool.ToList();
        for (var i = 0; i < requested; i++)
        {
            var eligible = BuildEligible(available);
            if (eligible.Count == 0)
            {
                eligible = available;
            }

            // 每抽一个人都使用当前（含本次抽取中已临时 +1 的次数）权重。
            var student = PickWeighted(eligible, weightMode, tempCounts);

            picked.Add(student);
            available.Remove(student);
            tempCounts[student.Id]++;
            ApplyShield(group, student, shieldEnabled, shieldCount);
        }

        foreach (var student in picked)
        {
            student.Count++;
        }

        var remaining = 0;
        if (drawMode == DrawMode.NoRepeat)
        {
            var pickedIds = picked.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
            group.RoundRemaining.RemoveAll(pickedIds.Contains);
            remaining = group.RoundRemaining.Count;
        }

        return new DrawResult(
            picked,
            requested,
            picked.Count,
            group.RoundNumber,
            drawMode == DrawMode.NoRepeat && remaining == 0,
            capped);
    }

    private static void ApplyShield(ClassGroup group, Student picked, bool enabled, int count)
    {
        if (!enabled || count <= 0)
        {
            return;
        }

        // 每抽到一个人，其他人的屏蔽倒计时减少 1；刚抽到的人重新开始倒计时。
        foreach (var student in group.Students)
        {
            if (student.ShieldCooldown > 0)
            {
                student.ShieldCooldown--;
            }
        }

        picked.ShieldCooldown = count;
    }

    private static Student PickWeighted(
        List<Student> available,
        WeightMode mode,
        IReadOnlyDictionary<string, int> effectiveCounts)
    {
        var total = 0.0;
        foreach (var student in available)
        {
            total += WeightCalculator.GetWeight(student, mode, effectiveCounts[student.Id]);
        }

        if (total <= 0)
        {
            return available[SecureRandom.NextInt(available.Count)];
        }

        var roll = SecureRandom.NextDouble() * total;
        foreach (var student in available)
        {
            roll -= WeightCalculator.GetWeight(student, mode, effectiveCounts[student.Id]);
            if (roll <= 0)
            {
                return student;
            }
        }

        return available[^1];
    }
}
