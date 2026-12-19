using System;

namespace LingguanInk;

// Combat XP comes only from actual orbs. No elapsed-time grants, no level cap,
// no dependence on build strength, kills/second, the chosen school or seed.
internal static class InkGrowthCurve
{
    // The first harvest buys a choice immediately. Give that choice room to
    // play before the next pair of drafts. This is a redistribution, not an
    // XP/time/drop gate: these ten prices still add up to exactly 2,667 XP.
    private static ReadOnlySpan<int> OpeningPrices => [26, 150, 210, 226, 246, 265, 296, 338, 405, 505];

    // Price paid at level L to unlock L+1. L1->L2 stays at 26 XP.
    // 25 / 30 / 35 level-ups should cost roughly 20.1k / 30.1k / 42.5k XP.
    // Legacy/non-growth sessions keep their own thresholds in CombatSimulation.
    public static int CostToNext(int currentLevel)
    {
        if (currentLevel <= OpeningPrices.Length) return OpeningPrices[Math.Max(1, currentLevel) - 1];
        long n = (long)currentLevel - 1;
        long price = 26L + 15L * n + n * n / 4L;
        // Unchanged late campaign prices. At this point the original six-step ramp is full.
        if (price >= int.MaxValue) return int.MaxValue;
        return (int)Math.Min(int.MaxValue, price + price * 18L / 8L);
    }
}
