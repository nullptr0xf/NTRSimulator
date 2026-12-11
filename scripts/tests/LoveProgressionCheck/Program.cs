using NTRSimulator.GameServer.Services;

IReadOnlyDictionary<uint, uint> thresholds = new Dictionary<uint, uint>
{
    [1] = 840, [2] = 2800, [3] = 6720, [4] = 12600,
    [5] = 13300, [6] = 14700, [7] = 17500, [8] = 41500,
};
int passed = 0;
Check("one gift", 1, 0, 100, true, 1, 100);
Check("one before threshold", 1, 0, 839, true, 1, 839);
Check("exact threshold", 1, 800, 40, true, 2, 0);
Check("carry remainder", 1, 800, 100, true, 2, 60);
Check("multiple levels", 1, 0, 3700, true, 3, 60);
Check("cap clamps excess", 8, 41450, 100, true, 9, 0);
Check("already capped", 9, 0, 100, false, 9, 0);
Check("missing threshold", 1, 0, 100, false, 1, 0, new Dictionary<uint, uint>());
Check("invalid persisted state", 0, 0, 100, false, 0, 0);
Check("negative persisted experience", 1, -1, 100, false, 1, 0);
Check("oversized credit doesn't wrap", 1, 50, ulong.MaxValue, true, 9, 0);
Console.WriteLine($"LoveProgression: {passed} checks passed.");

void Check(string name, uint level, long exp, ulong gain, bool expectedOk, uint expectedLevel, uint expectedExp,
    IReadOnlyDictionary<uint, uint>? data = null)
{
    bool ok = LoveProgression.TryAdvance(level, exp, gain, 9, data ?? thresholds, out uint nextLevel, out uint nextExp);
    if ((ok, nextLevel, nextExp) != (expectedOk, expectedLevel, expectedExp))
        throw new InvalidOperationException($"{name}: got ({ok}, {nextLevel}, {nextExp})");
    passed++;
}
