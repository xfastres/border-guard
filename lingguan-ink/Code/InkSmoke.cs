using System;
using Godot;

namespace LingguanInk;

// Invoked only with -- --ink-smoke. No input devices, files or window required.
internal static class InkSmoke
{
    private const float Dt = 1f / 60;
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static EnemyState Dummy(CombatSimulation sim)
    {
        var enemy = new EnemyState { Id = 912, Kind = EnemyKind.Boss, Hp = 50000, MaxHp = 50000,
            Pos = Vector2.Left * 72, Radius = 26, AttackCooldown = 999 };
        sim.World.Enemies.Clear();
        sim.World.Enemies.Add(enemy);
        return enemy;
    }

    private static void Simulate(CombatSimulation sim, int frames)
    {
        for (int i = 0; i < frames; i++) sim.Step(Dt, default);
    }

    public static void Run()
    {
        var run = new CombatSimulation();
        run.Reset();
        var w = run.World;
        w.Enemies.Clear();
        Simulate(run, 25);
        Check(run.Meter.Casts[0] == 0 && run.Meter.Casts[3] == 0, "attacked empty ground");
        w.XpOrbs.Add(new XpOrb { Value = 80 });
        run.Step(Dt, default);
        Check(run.Insight == 2 && !w.ManualOpen && w.Hero.Level == 3 && w.Hero.Xp == 6, "XP spill");
        run.ApplyPreset(6);
        run.SummonBossNow();
        Check(!w.BossSpawned && run.Next == null, "lab controls reached run");
        w.ManualOpen = true;
        run.Select(ActionSlot.Flying, SwordSchool.Thunder);
        run.Select(ActionSlot.Flying, SwordSchool.Thunder);
        run.Select(ActionSlot.Flying, SwordSchool.Thunder);
        Check(run.Insight == 1 && run.Next == Technique.Net, "paid twice to re-equip");
        float clock = w.ElapsedTime;
        Simulate(run, 120);
        Check(w.ElapsedTime == clock, "manual did not pause");
        run.Reset();
        Check(run.Insight == 0 && run.Next == null && !run.Learned(ActionSlot.Flying, SwordSchool.Thunder), "reset leaked");
        run.Assist = false;
        run.AutoSlash = false;
        var target = Dummy(run);
        Simulate(run, 6);
        Check(target.Hp == target.MaxHp, "manual mode attacked");
        run.AutoSlash = true;
        run.Step(Dt, default);
        Check(target.Hp < target.MaxHp && w.Hero.AimDir.X < 0 && w.Hero.Pos == Vector2.Zero, "auto target or lunge");
        run.Reset();
        Dummy(run);
        run.Step(Dt, new InputFrame { LightHeld = true, AimDir = Vector2.Right });
        Check(w.Hero.AimDir.X > 0, "auto overrode manual aim");

        for (int index = 0; index < 3; index++)
        {
            var lab = new CombatSimulation(true) { Assist = false, Reinforcements = false };
            lab.Reset();
            lab.ApplyPreset(index + 4);
            var kind = (Technique)index;
            Check(lab.Next == kind, "wrong preset");
            Dummy(lab);
            Simulate(lab, 210);
            Check(lab.Meter.Casts[5 + index] == 1 && lab.Meter.Damage[5 + index] > 0, "missed " + kind);
            Check(lab.Meter.Casts[1] == 0 && lab.Meter.Casts[3] == 0, "assist off");
            lab.PracticePack(200);
            Check(lab.Next == kind && lab.World.Enemies.Count == 200 && lab.Meter.Total == 0, "practice reset");
        }

        // Real packs matter: a stationary dummy cannot detect a volley pre-empting its own formation.
        for (int i = 0; i < 3; i++)
        {
            var crowd = new CombatSimulation(true) { Invincible = true };
            crowd.Reset();
            crowd.ApplyPreset(i + 4);
            crowd.PracticePack(100);
            crowd.World.ManualOpen = false;
            Simulate(crowd, 300);
            GD.Print($"PACK {i} casts={crowd.Meter.Casts[5+i]} damage={crowd.Meter.Damage[5+i]} kills={crowd.World.KillCount}");
            Check(crowd.Meter.Casts[5+i] > 0 && crowd.Meter.Damage[5+i] > 0, "formation pre-empted " + i);
        }

        var regular = new CombatSimulation(true) { Invincible = true };
        var reduced = new CombatSimulation(true) { Invincible = true };
        reduced.World.LowVfx = true;
        foreach (var sim in new[] { regular, reduced })
        {
            sim.Reset();
            sim.ApplyPreset(4);
            sim.PracticePack(100);
            sim.World.ManualOpen = false;
            Simulate(sim, 600);
            Check(sim.Meter.Casts[3] > 0 && sim.Meter.Total > 0, "assist idle");
            int sum = 0;
            foreach (int kills in sim.Meter.Kills) sum += kills;
            Check(sum == sim.World.KillCount, "kill attribution");
        }
        Check(regular.Meter.Total == reduced.Meter.Total && regular.World.KillCount == reduced.World.KillCount,
            "low VFX changed combat");
        GD.Print("INK SMOKE PASS");
    }
}
