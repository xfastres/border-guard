using System;
using System.Linq;
using Godot;

namespace LingguanInk;

internal static class InkGrowthChecks
{
    public static void Run()
    {
        static void Need(bool ok, string why)
        {
            if (!ok) throw new InvalidOperationException("INK GROWTH " + why);
        }
        InkGrowthCurveChecks.Run();
        var s = new CombatSimulation();
        s.BeginGrowthRun(97);
        var w = s.World;
        Need(s.NeedsStarter && w.ManualOpen, "starter not paused");
        w.ManualOpen = false;
        s.Step(1.0/60.0, default);
        Need(w.ElapsedTime == 0 && s.NeedsStarter, "starter pause bypass");
        Need(s.ChooseGrowthStarter(SwordSchool.Thunder), "select");
        Need(!s.ChooseGrowthStarter(SwordSchool.Lantern), "select twice");
        Need(w.Manual.GetAll(ActionSlot.Light).SequenceEqual([SwordSchool.Thunder])
            && w.Manual.GetAll(ActionSlot.Heavy).Count == 0
            && w.Manual.GetAll(ActionSlot.Dash).Count == 0
            && w.Manual.GetAll(ActionSlot.Flying).Count == 0, "non-light starter card");
        w.Enemies.Clear();
        var left = new EnemyState { Id = 991, Hp = 100, Pos = new(-70, 0) };
        var right = new EnemyState { Id = 992, Hp = 100, Pos = new(400, 40) };
        w.Enemies.Add(left); w.Enemies.Add(right);
        Need(s.FindDirectedFormationTarget(Vector2.Zero, Vector2.Right) == right, "right pack lost to nearer left bait");
        Need(s.FindDirectedFormationTarget(Vector2.Zero, Vector2.Left) == left, "left aim not respected");
        w.Enemies.Remove(right);
        Need(s.FindDirectedFormationTarget(Vector2.Zero, Vector2.Right) == null, "aim snapped behind");
        w.Enemies.Clear();
        // One real pickup spanning two current thresholds must still queue both choices.
        w.XpOrbs.Add(new XpOrb { Value = InkGrowthCurve.CostToNext(1) + InkGrowthCurve.CostToNext(2) + 13 });
        s.Step(1.0/60.0, default);
        Need(w.ManualOpen && s.GrowthPending == 2 && w.Hero.Level == 3 && w.Hero.Xp == 13, "multi-level paused queue");
        float before = w.ElapsedTime;
        s.Step(1f, default);
        Need(w.ElapsedTime == before, "not paused");
        var initial = s.GrowthOffer!;
        w.ManualOpen = false;
        w.ManualOpen = true;
        Need(ReferenceEquals(initial, s.GrowthOffer), "bank rerolled");
        Need(s.RefreshGrowth() && !s.RefreshGrowth(), "free refresh count");
        s.Select(ActionSlot.Flying, SwordSchool.ReturnEdge);
        Need(!s.Learned(ActionSlot.Flying, SwordSchool.ReturnEdge), "old menu bypass");
        int pick = s.GrowthOffer!.Rows.First();
        Need(s.AcceptGrowth(pick), "accept current reward");
        Need(s.GrowthPending == 1 && w.ManualOpen, "queue not advanced");
        Need(s.SkipGrowth() && s.GrowthPending == 0 && s.GrowthShards == 1, "skip resource");
        s.BeginGrowthRun(97);
        Need(s.GrowthPending == 0 && s.GrowthShards == 0 && s.NeedsStarter, "reset leaked");
        Need(s.ChooseGrowthStarter(SwordSchool.Lantern), "reserve starter");
        w.Enemies.Clear();
        for (int i = 0; i < 35; ++i)
        {
            w.ManualOpen = false;
            w.XpOrbs.Add(new XpOrb { Pos = w.Hero.Pos, Value = w.Hero.XpToNext });
            s.Step(1.0/60.0, default);
            var picks = s.GrowthOffer!.Rows;
            Need(picks.Count == 3 && picks.Distinct().Count() == 3, $"exhausted offer at {i}");
            Need(s.AcceptGrowth(picks[0]), "reserve resolution");
        }
        w.XpOrbs.Add(new XpOrb { Pos = w.Hero.Pos, Value = w.Hero.XpToNext });
        w.ManualOpen = false;
        s.Step(1.0/60.0, default);
        var terminalPick = s.GrowthOffer!.Rows.First();
        w.Victory = true;
        Need(!s.AcceptGrowth(terminalPick) && !s.RefreshGrowth() && !s.SkipGrowth(), "terminal draft remained actionable");
        s.Step(1.0/60.0, default);
        Need(!w.ManualOpen, "terminal overlay hid result");
        GD.Print("INK GROWTH PASS offers=35");
    }
}
