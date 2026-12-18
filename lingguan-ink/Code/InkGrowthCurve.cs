using System;

namespace LingguanInk;

// Combat XP comes only from actual orbs. No elapsed-time grants, no level cap,
// no dependence on build strength, kills/second, the chosen school or seed.
internal static class InkGrowthCurve
{
    // Price paid at level L to unlock L+1. L1->L2 stays at 26 XP.
    // 25 / 30 / 35 level-ups should cost roughly 20.1k / 30.1k / 42.5k XP.
    // Legacy/non-growth sessions keep their own thresholds in CombatSimulation.
    public static int CostToNext(int currentLevel)
    {
        long n = Math.Max(0L, (long)currentLevel - 1);
        long price = 26L + 15L * n + n * n / 4L;
        // Keep the first two discoveries fast; from the eighth price on, the denser
        // multi-lane campaign yields about three times the former one-lane budget.
        // The last 8.3% comes from measured v3 routes; no threshold depends on a player's performance.
        long ramp = Math.Clamp(n - 1L, 0L, 6L);
        if (price >= int.MaxValue) return int.MaxValue;
        return (int)Math.Min(int.MaxValue, price + price * 3L * ramp / 8L);
    }
}
