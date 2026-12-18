using System;

namespace LingguanInk;

// Combat XP comes only from actual orbs. No elapsed-time grants, no level cap,
// no dependence on build strength, kills/second, the chosen school or seed.
internal static class InkGrowthCurve
{
    // Price paid at level L to unlock L+1. L1->L2 stays at 26 XP.
    // 25 / 30 / 35 level-ups should cost roughly 6.4k / 9.4k / 13.3k XP.
    // Legacy/non-growth sessions keep their own thresholds in CombatSimulation.
    public static int CostToNext(int currentLevel)
    {
        long n = Math.Max(0L, (long)currentLevel - 1);
        return (int)Math.Min(int.MaxValue, 26L + 15L * n + n * n / 4L);
    }
}
