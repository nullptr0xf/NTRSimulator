namespace NTRSimulator.GameServer.Services;

internal static class LoveProgression
{
    internal static bool TryAdvance(uint level, long exp, ulong gained, uint maxLevel,
        IReadOnlyDictionary<uint, uint> thresholds, out uint nextLevel, out uint nextExp)
    {
        nextLevel = level;
        nextExp = 0;
        if (level == 0 || level >= maxLevel || exp < 0)
            return false;

        ulong current = (ulong)exp;
        ulong remaining = current + Math.Min(ulong.MaxValue - current, gained);
        while (nextLevel < maxLevel)
        {
            if (!thresholds.TryGetValue(nextLevel, out uint threshold) || threshold == 0)
                return false;

            if (remaining < threshold)
            {
                nextExp = (uint)remaining;
                return true;
            }

            remaining -= threshold;
            nextLevel++;
        }

        // Experience is progress within the current level. The cap has no next level.
        return true;
    }
}
