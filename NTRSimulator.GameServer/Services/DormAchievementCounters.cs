using NTRSimulator.Common.Proto;
using NTRSimulator.Common.Table;

namespace NTRSimulator.GameServer.Services;

internal static class DormAchievementCounters
{
    internal static void Append(
        SC_PlayerCounterSync snapshot,
        IEnumerable<DormFormationData> formations,
        IEnumerable<AchievementDetailData> achievements,
        IReadOnlyDictionary<uint, int> ownedLevels)
    {
        // Only achievements referenced by dorm actions, not every row in group 1.
        var levelAchievements = achievements
            .Where(row => row.Id != 0 && row.Group == 1 && row.ConditionNum is 20 or 40 or 60)
            .Select(row => row.Id)
            .ToHashSet();
        var usedCounterIds = snapshot.Counters.Select(counter => counter.Id).ToHashSet();
        var usedAchievements = snapshot.Counters
            .SelectMany(counter => counter.Watchers)
            .Where(watcher => watcher.SystemId == PlayerCounterSystem.CounterSystemAchievement)
            .Select(watcher => watcher.UniqueId)
            .ToHashSet();

        foreach (var rows in formations
            .Where(row => levelAchievements.Contains(row.UnlockType))
            .GroupBy(row => row.UnlockType)
            .OrderBy(group => group.Key))
        {
            // Several actions may share the same achievement. Skip ambiguous cross-gun mappings.
            var guns = rows.Select(row => row.ALGACOIICPI != 0 ? row.ALGACOIICPI : row.Id / 100)
                .Distinct().Take(2).ToArray();
            if (guns.Length != 1 || guns[0] == 0 || !ownedLevels.TryGetValue(guns[0], out var level)
                || !usedAchievements.Add(rows.Key))
                continue;

            ulong counterId = rows.Key;
            while (!usedCounterIds.Add(counterId))
                counterId++;

            snapshot.Counters.Add(new PlayerCounter
            {
                Id = counterId,
                Watchers =
                {
                    new PlayerCounter.Types.Watcher
                    {
                        SystemId = PlayerCounterSystem.CounterSystemAchievement,
                        UniqueId = rows.Key,
                        Focused = true,
                        GBBABCAJHBL = rows.Key
                    }
                },
                Counter = new PlayerCounter.Types.Counter
                {
                    Id = counterId,
                    DNGBLDDNGIN = (ulong)Math.Max(0, level)
                }
            });
        }
    }
}
