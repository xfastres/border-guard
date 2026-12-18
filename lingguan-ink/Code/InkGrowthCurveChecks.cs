using System;

namespace LingguanInk;

internal static class InkGrowthCurveChecks
{
    static int Levels(int experience)
    {
        int levels = 0;
        for (int cost = InkGrowthCurve.CostToNext(1); experience >= cost; cost = InkGrowthCurve.CostToNext(levels + 1))
        {
            experience -= cost;
            levels++;
        }
        return levels;
    }

    internal static void Run()
    {
        static void Need(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("INK GROWTH CURVE: " + message);
        }
        InkOpeningRhythmChecks.Run();
        Need(InkGrowthCurve.CostToNext(1) == 26, "first price");
        Need(Levels(25) == 0 && Levels(26) == 1 && Levels(175) == 1 && Levels(176) == 2 && Levels(385) == 2 && Levels(386) == 3, "orb boundaries");
        Need(Levels(2666) == 9 && Levels(2667) == 10, "opening must rejoin old cumulative budget");
        for (int l = 1; l <= 100; l++)
            Need(InkGrowthCurve.CostToNext(l + 1) > InkGrowthCurve.CostToNext(l), "prices must grow");
        Need(InkGrowthCurve.CostToNext(int.MaxValue) == int.MaxValue, "extreme save/import value overflow");

        // Controlled estimates, NOT a playthrough: roughly 70% of a 20-min drop
        // budget, a typical collected 24-min budget, and a near-perfect 26-min harvest.
        Need(Levels(21000) == 25 && Levels(31000) == 30 && Levels(44500) == 35, "target bands");
        Need(Levels(0) == 0 && Levels(3000) < 25 && Levels(47000) > 35,
            "no guaranteed levels, no artificial ceiling");
    }
}
