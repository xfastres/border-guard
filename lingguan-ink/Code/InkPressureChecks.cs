using System;
using Godot;

namespace LingguanInk;

// Real starter, draft and director. Route pairs differ only in movement input.
// No invulnerability, injected XP, fixture spawns or clock jumps.
internal static class InkPressureChecks
{
    public static void Run()
    {
        foreach (SwordSchool school in Enum.GetValues<SwordSchool>())
        foreach (int seed in new[] { 20261217, 20261218, 97, 531 })
        foreach (string route in new[] { "idle", "orbit", "assist", "mobile", "cast" })
        {
            var sim = new CombatSimulation();
            sim.BeginGrowthRun(seed);
            if (!sim.ChooseGrowthStarter(school)) throw new InvalidOperationException("pressure starter");
            bool move = route is "orbit" or "mobile" or "cast";
            if (route is "assist" or "mobile") sim.Assist = sim.AutoUltimate = sim.AutoDash = true;
            var w = sim.World;
            var h = w.Hero;
            var j = sim.Journey!;
            int first = -1, peakNear = 0, ebbNear = 0;
            int firstChoice = -1;
            for (int frame = 0; frame < 180 * 60 && !w.GameOver; frame++)
            {
                if (w.ManualOpen)
                {
                    if (firstChoice < 0)
                    {
                        firstChoice = j.Seconds;
                        if (sim.GrowthOffer!.Rows[0] != InkCards.Starter(school))
                            throw new InvalidOperationException("starter follow-up missing from first offer");
                    }
                    while (sim.GrowthPending > 0)
                        if (!sim.AcceptGrowth(sim.GrowthOffer!.Rows[0])) throw new InvalidOperationException("pressure reward");
                    w.ManualOpen = false;
                }
                // A small orbit keeps us fighting near the opening pack.
                var direction = move ? Vector2.FromAngle(frame * .025f) : Vector2.Zero;
                Vector2 aim = Vector2.Right;
                int near = 0;
                float best = 520 * 520;
                if (route == "cast")
                {
                    foreach (var e in w.Enemies)
                    {
                        if (e.Dead) continue;
                        var offset = e.Pos - h.Pos;
                        float d = offset.LengthSquared();
                        if (d < 300 * 300) near++;
                        if (d < best) { best = d; aim = offset.Normalized(); }
                    }
                }
                sim.Step(1.0 / 60, new InputFrame {
                    Move = direction, AimDir = aim,
                    HeavyPressed = near >= 3 && h.HeavyCooldown <= 0,
                    FlyingPressed = near >= 2 && h.FlyingCooldown <= 0,
                    UltPressed = near >= 7 && h.Intent >= h.MaxIntent
                });
                if (first < 0 && sim.Meter.Taken > 0) first = j.Seconds;
                if (j.Ticks % 15 == 0 && j.Seconds >= 48 && j.Seconds < 96)
                {
                    int close = 0;
                    foreach (var e in w.Enemies)
                        if (!e.Dead && e.Pos.DistanceSquaredTo(h.Pos) <= 240 * 240) close++;
                    if (j.Phase == JourneyPhase.Crest) peakNear = Math.Max(peakNear, close);
                    if (j.Phase == JourneyPhase.Breath) ebbNear = Math.Max(ebbNear, close);
                }
                w.AudioEvents.Clear();
            }
            GD.Print($"INK PRESSURE {school} {seed} {route} seconds={j.Seconds} dead={w.GameOver} first={first} taken={sim.Meter.Taken:F0} hp={h.Hp:F0} lanes={sim.JourneyLaneHits} kills={w.KillCount} level={h.Level} draft={firstChoice} crest={peakNear} breath={ebbNear}");
        }
    }
}
