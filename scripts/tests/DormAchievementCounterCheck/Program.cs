using Google.Protobuf;
using NTRSimulator.Common.Proto;
using NTRSimulator.Common.Table;
using NTRSimulator.GameServer.Services;

static DormFormationData Slot(uint id, uint achievement, uint gunId = 0) =>
    new() { Id = id, UnlockType = achievement, ALGACOIICPI = gunId };

static AchievementDetailData Achievement(uint id, uint threshold, uint group = 1) =>
    new() { Id = id, Group = group, ConditionNum = threshold };

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    Console.WriteLine($"PASS: {name}");
}

var snapshot = new SC_PlayerCounterSync();
var legacy = new PlayerCounter { Id = 410741, Counter = new PlayerCounter.Types.Counter { Id = 410741 } };
legacy.Watchers.Add(new PlayerCounter.Types.Watcher
{
    SystemId = PlayerCounterSystem.CounterSystemAchievement, UniqueId = 72001
});
snapshot.Counters.Add(legacy);
var formations = new[]
{
    Slot(107401, 0), Slot(107403, 410741, 1074), Slot(107404, 410741), Slot(107405, 410742),
    Slot(101703, 410171), Slot(101705, 410172), Slot(100103, 410011),
    Slot(107406, 72001), Slot(107409, 90001), Slot(107410, 90002), Slot(107411, 90003),
    Slot(101711, 90003), Slot(107412, 90004)
};
var achievements = new[]
{
    Achievement(410741, 20), Achievement(410742, 40), Achievement(410171, 20),
    Achievement(410172, 40), Achievement(410011, 20), Achievement(72001, 20),
    Achievement(90001, 40, 2), Achievement(90002, 5), Achievement(90003, 40),
    Achievement(90005, 60)
};
var levels = new Dictionary<uint, int> { [1074] = 60, [1017] = 1 };
DormAchievementCounters.Append(snapshot, formations, achievements, levels);
Check(ReferenceEquals(snapshot.Counters[0], legacy), "legacy row preserved");
Check(snapshot.Counters.Count == 5, "only four unique owned dorm achievements appended");
Check(snapshot.Counters.Select(c => c.Id).Distinct().Count() == 5, "counter ID collisions avoided");
Check(snapshot.Counters.All(c => c.Counter.Id == c.Id), "inner and outer IDs agree");

var roundTrip = SC_PlayerCounterSync.Parser.ParseFrom(snapshot.ToByteArray());
var byAchievement = roundTrip.Counters.Skip(1).ToDictionary(c => c.Watchers.Single().UniqueId);
Check(byAchievement[410741].Counter.DNGBLDDNGIN == 60 &&
      byAchievement[410742].Counter.DNGBLDDNGIN == 60, "level 60 survives protobuf round-trip");
Check(byAchievement[410171].Counter.DNGBLDDNGIN == 1 &&
      byAchievement[410172].Counter.DNGBLDDNGIN == 1, "level 1 is not auto-unlocked");
Check(roundTrip.Counters.Skip(1).All(c =>
    c.Watchers.Single().SystemId == PlayerCounterSystem.CounterSystemAchievement &&
    c.Watchers.Single().Focused &&
    c.Watchers.Single().GBBABCAJHBL == c.Watchers.Single().UniqueId), "watcher metadata preserved");
DormAchievementCounters.Append(snapshot, formations, achievements, levels);
Check(snapshot.Counters.Count == 5, "repeated append does not duplicate watchers");
