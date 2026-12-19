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
        foreach (int seed in new[] { 20261217, 20261218 })
        foreach (bool move in new[] { false, true })
        {
            var sim = new CombatSimulation();
            sim.BeginGrowthRun(seed);
            if (!sim.ChooseGrowthStarter(school)) throw new InvalidOperationException("pressure starter");
            var w = sim.World;
            var h = w.Hero;
            var j = sim.Journey!;
            int first = -1;
            for (int frame = 0; frame < 180 * 60 && !w.GameOver; frame++)
            {
                if (w.ManualOpen)
                {
                    while (sim.GrowthPending > 0)
                        if (!sim.AcceptGrowth(sim.GrowthOffer!.Rows[0])) throw new InvalidOperationException("pressure reward");
                    w.ManualOpen = false;
                }
                // A small orbit keeps us fighting near the opening pack.
                var direction = move ? Vector2.FromAngle(frame * .025f) : Vector2.Zero;
                sim.Step(1.0 / 60, new InputFrame { Move = direction, AimDir = Vector2.Right });
                if (first < 0 && sim.Meter.Taken > 0) first = j.Seconds;
                w.AudioEvents.Clear();
            }
            GD.Print($"INK PRESSURE {school} {seed} move={move} seconds={j.Seconds} dead={w.GameOver} first={first} taken={sim.Meter.Taken:F0} hp={h.Hp:F0} lanes={sim.JourneyLaneHits} kills={w.KillCount} level={h.Level}");
        }
    }
}
