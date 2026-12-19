using System;
using Godot;

namespace LingguanInk;

internal static class InkSwordWindChecks
{
    private const float Dt = 1f / 60f;
    private const int J = (int)HitSource.Light, K = (int)HitSource.Heavy;
    private static void Need(bool value, string why)
    {
        if (!value) throw new InvalidOperationException("INK WIND: " + why);
    }

    private static WaveProjectile MainWave(CombatSimulation sim) => sim.World.Waves[^1];
    private static bool Traveling(WaveProjectile wave) => wave.Speed == 630f && wave.Duration == .56f;
    private static void SpendOnce(CombatSimulation sim, Vector2 aim, bool wind)
    {
        int before = sim.Meter.Casts[K];
        sim.Step(Dt, new InputFrame { HeavyPressed = true, AimDir = aim });
        for (int i = 0; i < 12 && sim.Meter.Casts[K] == before; i++) sim.Step(Dt, default);
        Need(sim.Meter.Casts[K] == before + 1 && sim.Meter.Automatic[K] == 0, "original manual K buffer did not cast exactly once");
        Need(sim.World.Waves.Count == 1 && MainWave(sim).Dir.Dot(aim) > .995f, "wave count or original K aim changed");
        Need(Traveling(MainWave(sim)) == wind, wind ? "fresh pair did not launch directed traveling Wind" : "unearned Wind");
        Need(Mathf.Abs(sim.World.Hero.HeavyCooldown - sim.World.Hero.HeavyMaxCooldown * sim.World.Hero.CooldownMult) < .001f,
            "Wind changed shared K cost/cooldown");
        for (int i = 0; i < 14; i++) sim.Step(Dt, default);
        Need(sim.Meter.Casts[K] == before + 1, "one physical K spent twice");
    }

    private static void CloseEarnedDraft(CombatSimulation sim)
    {
        if (!sim.World.ManualOpen) return;
        while (sim.GrowthPending > 0)
        {
            var cards = sim.GrowthOffer!.Rows;
            Need(cards.Count > 0 ? sim.AcceptGrowth(cards[0]) : sim.SkipGrowth(), "could not resolve actual earned draft");
        }
        sim.World.ManualOpen = false;
    }

    private static (int, int) DrivePaidPair(CombatSimulation sim)
    {
        int previous = 0;
        for (int i = 0; i < 320; i++)
        {
            CloseEarnedDraft(sim);
            var world = sim.World;
            var hero = world.Hero;
            Vector2 toward = Vector2.Right;
            float best = float.MaxValue;
            foreach (var enemy in world.Enemies)
            {
                var offset = enemy.Pos - hero.Pos;
                if (enemy.Dead || (enemy.Pos - world.CameraPos).Abs().X > sim.VisibleHalf.X ||
                    (enemy.Pos - world.CameraPos).Abs().Y > sim.VisibleHalf.Y || offset.LengthSquared() >= best) continue;
                toward = offset.Normalized();
                best = offset.LengthSquared();
            }
            var tangent = toward.Orthogonal() * -1f;
            var move = best > 132f * 132f ? toward : best < 78f * 78f ? (-toward + tangent * .7f).Normalized() : tangent;
            int casts = sim.Meter.Casts[J];
            float paid = sim.Meter.Damage[J];
            sim.Step(Dt, new InputFrame { Move = move, AimDir = toward, LightHeld = best < 172f * 172f });
            if (sim.Meter.Casts[J] == casts) continue;
            if (sim.Meter.Damage[J] <= paid) { previous = 0; continue; }
            int tick = sim.Journey!.Ticks;
            if (previous > 0 && sim.SwordWindReady) return (previous, tick);
            previous = tick;
        }
        throw new InvalidOperationException("INK WIND: opening failed to reach two real paid directed Js");
    }

    private static (int, int, int, int) Natural(bool low)
    {
        var sim = new CombatSimulation { VisibleHalf = new Vector2(800, 450) };
        sim.BeginGrowthRun(20261217);
        Need(sim.ChooseGrowthStarter(SwordSchool.Thunder), "starter");
        sim.AutoSlash = sim.Assist = false;
        sim.World.LowVfx = low;
        sim.World.ShowNumbers = !low;
        var first = DrivePaidPair(sim);
        float until = sim.World.ElapsedTime + .96f;
        for (int i = 0; i < 120 && sim.World.ElapsedTime < until; i++)
        {
            CloseEarnedDraft(sim);
            sim.Step(Dt, default);
        }
        Need(sim.World.ElapsedTime >= until && sim.Meter.Casts[K] == 0, "old paid pair did not expire naturally unspent");
        var fresh = DrivePaidPair(sim);
        CloseEarnedDraft(sim);
        GD.Print($"INK WIND NATURAL {(low ? "low" : "full")} {first.Item1}/{first.Item2} expired without a cast, renewed by {fresh.Item1}/{fresh.Item2}");
        SpendOnce(sim, Vector2.Right, wind:true);
        return (first.Item1, first.Item2, fresh.Item1, fresh.Item2);
    }

    private static CombatSimulation Room()
    {
        var sim = new CombatSimulation(true) { Assist = false, AutoSlash = false, Reinforcements = false };
        sim.PracticePack(0, 114);
        sim.World.ManualOpen = false;
        sim.World.Enemies.Add(new EnemyState {
            Id = ++sim.World.NextEnemyId, Kind = EnemyKind.Wisp, Hp = 50000, MaxHp = 50000, Radius = 14,
            Pos = Vector2.Right * 92f, AttackCooldown = 90f, StaggerTimer = 90f
        });
        return sim;
    }

    private static void Light(CombatSimulation sim, Vector2 aim, bool pay, float cooling = 0f)
    {
        for (int i = 0; i < 48 && sim.World.Hero.AttackCooldown > Dt; i++) sim.Step(Dt, default);
        float paid = sim.Meter.Damage[J];
        int count = sim.Meter.Casts[J];
        if (cooling > 0f) sim.World.Hero.HeavyCooldown = cooling;
        sim.Step(Dt, new InputFrame { LightPressed = true, AimDir = aim });
        Need(sim.Meter.Casts[J] == count + 1 && (sim.Meter.Damage[J] > paid) == pay, "J control did not actually " + (pay ? "hit" : "whiff"));
    }

    public static void Run()
    {
        Need(Natural(false) == Natural(true), "low effects changed actual paid-pair ticks");
        var tail = Room();
        Need(InkHud.HeavySlotStatus(tail) == "就绪", "idle K mislabeled as wind");
        Light(tail, Vector2.Right, pay:true);
        Need(InkHud.HeavySlotStatus(tail) == "就绪", "one paid J mislabeled as wind");
        Light(tail, Vector2.Right, pay:true, cooling:.10f);
        Need(tail.World.Hero.HeavyCooldown > 0f, "second J did not actually land while K was cooling");
        Need(InkHud.HeavySlotStatus(tail).EndsWith("s", StringComparison.Ordinal), "cooling pair hid cooldown");
        SpendOnce(tail, Vector2.Left, wind:true);
        Need(InkHud.HeavySlotStatus(tail).EndsWith("s", StringComparison.Ordinal), "spent K retained wind cue");

        var whiff = Room();
        Light(whiff, Vector2.Right, pay:true);
        Light(whiff, Vector2.Right, pay:true);
        Need(InkHud.HeavySlotStatus(whiff) == "风卷", "real paid pair was not shown on K");
        Light(whiff, Vector2.Left, pay:false);
        Need(InkHud.HeavySlotStatus(whiff) == "就绪", "whiff retained wind cue");
        SpendOnce(whiff, Vector2.Left, wind:false);

        var lease = Room();
        Light(lease, Vector2.Right, pay:true);
        Light(lease, Vector2.Right, pay:true);
        Need(InkHud.HeavySlotStatus(lease) == "风卷", "lease fixture did not initially show wind");
        lease.AutoHeavy = false;
        float waitUntil = lease.World.ElapsedTime + 1f;
        for (int i = 0; i < 125 && lease.World.ElapsedTime < waitUntil; i++) lease.Step(Dt, default);
        Need(lease.World.ElapsedTime >= waitUntil && InkHud.HeavySlotStatus(lease) == "就绪", "unspent expiry retained wind cue");
        // A fresh fixture keeps the existing once-only auto-ownership check independent.
        lease = Room();
        Light(lease, Vector2.Right, pay:true);
        Light(lease, Vector2.Right, pay:true);
        lease.AutoHeavy = true;
        float paidAt = lease.World.ElapsedTime;
        for (int i = 0; i < 125 && lease.Meter.Casts[K] == 0; i++) lease.Step(Dt, default);
        Need(lease.World.ElapsedTime - paidAt >= .90f && lease.Meter.Automatic[K] == 1 &&
            lease.World.Waves.Count == 1 && !Traveling(MainWave(lease)), "once-only lease starved auto K or allowed it before expiry");
        GD.Print("INK WIND PASS fresh paid pairs, cooling-tail buffer, stale whiff, finite same-charge lease, lowFX parity");
    }
}
