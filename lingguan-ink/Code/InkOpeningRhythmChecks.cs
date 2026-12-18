using System;
using Godot;

namespace LingguanInk;

internal static class InkOpeningRhythmChecks
{
    // Fixed 30-second runs. Only send ordinary inputs; leave spawns, XP,
    // normal hitstop, and the actual starter / draft paths untouched.
    internal static void Run()
    {
        int routes = 0;
        foreach (SwordSchool school in Enum.GetValues<SwordSchool>())
        foreach (int seed in new[] { 20261217, 20261218 })
        {
            var sim = new CombatSimulation();
            sim.BeginGrowthRun(seed);
            if (!sim.ChooseGrowthStarter(school)) throw new InvalidOperationException("opening starter");
            var w = sim.World;
            var h = w.Hero;
            int panels = 0, first = -1;
            for (int frame = 0; frame <= 30 * 60; frame++)
            {
                if (w.ManualOpen)
                {
                    panels++;
                    if (first < 0) first = sim.Journey!.Ticks;
                    while (sim.GrowthPending > 0)
                    {
                        var offer = sim.GrowthOffer!;
                        if (!sim.AcceptGrowth(offer.Rows[0])) throw new InvalidOperationException("opening unpaid choice");
                    }
                    w.ManualOpen = false;
                }
                EnemyState? nearest = null;
                float dsq = float.MaxValue;
                foreach (var e in w.Enemies)
                {
                    if (e.Dead || MathF.Abs(e.Pos.X - w.CameraPos.X) > 640 || MathF.Abs(e.Pos.Y - w.CameraPos.Y) > 360) continue;
                    float d = h.Pos.DistanceSquaredTo(e.Pos);
                    if (d < dsq) { nearest = e; dsq = d; }
                }
                var aim = nearest == null ? h.AimDir : (nearest.Pos - h.Pos).Normalized();
                var move = nearest == null ? Vector2.Zero : dsq > 132 * 132 ? aim : aim.Orthogonal();
                sim.Step(1.0 / 60, new InputFrame { Move = move, AimDir = aim,
                    LightHeld = dsq < 172 * 172, HeavyPressed = h.HeavyCooldown <= 0 && dsq < 240 * 240,
                    FlyingPressed = h.FlyingCooldown <= 0 && dsq < 520 * 520 });
                w.AudioEvents.Clear();
            }
            if (first < 1 || first > 12 * 60 || panels != 2 || h.Level < 3 || w.GameOver)
                throw new InvalidOperationException($"INK OPENING: school={school} seed={seed} firstTick={first} panels={panels} level={h.Level}");
            routes++;
        }
        GD.Print($"INK OPENING RHYTHM PASS routes={routes} first30s=2 earned choices");
    }
}
