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

    private static void CheckPoses()
    {
        var hero = new HeroState { FacingAngle = 0, AttackAnimDuration = .2f, AttackAnimTimer = .2f,
            ActiveSwing = new SlashArcVfx { CenterAngle = Mathf.Pi, Duration = .2f,
                Age = Dt, SwingSign = 1, ArcSpan = 2f, School = SwordSchool.Thunder } };
        var pose = ActorPoses.Hero(hero, SwordSchool.ReturnEdge);
        Check(pose.Hand.X < pose.Shoulder.X && pose.School == SwordSchool.Thunder, "reverse strike pose");
        Check(hero.FacingAngle == 0 && pose == ActorPoses.Hero(hero, SwordSchool.ReturnEdge), "pose changed between draws");
        hero.AttackAnimTimer = 0;
        Check(ActorPoses.Hero(hero, SwordSchool.ReturnEdge).Swing == -1, "stale attack");

        var e = new EnemyState { Kind = EnemyKind.Charger, Vel = Vector2.Right*100, WalkPhase = 1,
            TelegraphTarget = Vector2.Up*80, TelegraphTimer = .15f, TelegraphDuration = .6f };
        var windup = ActorPoses.Enemy(e, 0);
        Check(windup.Windup > .5f && windup.Step == Vector2.Zero && windup.AttackDir == Vector2.Up, "windup direction");
        e.TelegraphTimer = 0;
        e.ChargeTimer = .2f;
        e.ChargeDir = Vector2.Left;
        Check(ActorPoses.Enemy(e, 0).AttackDir == Vector2.Left, "lost charge direction");
        e.ChargeTimer = 0;
        e.HitReact = 1;
        e.HitDir = Vector2.Left;
        var hit = ActorPoses.Enemy(e, 0);
        e.Kind = EnemyKind.Boss;
        Check(hit.Lean < ActorPoses.Enemy(e, 0).Lean && e.Pos == Vector2.Zero, "hit weight or collision drift");
        e.Kind = EnemyKind.Brute;
        e.Squash = 1.38f;
        Check(ActorPoses.Enemy(e, 0).Slam > .99f, "slam recovery");
        var ash = ActorPoses.Death(new DissolvingCorpse { Burned = true, Age = .1f, Duration = .2f }, false);
        Check(ash.Burned && ash.Progress == .5f, "death progress");
        GD.Print("ACTOR POSES PASS");
    }

    public static void Run()
    {
        foreach (SwordSchool school in Enum.GetValues<SwordSchool>())
            CheckOpeningFlying(20261217, school, learned: true);
        CheckOpeningFlying(20261217, SwordSchool.Thunder, learned: false);
        CheckOpeningFlying(97, SwordSchool.Thunder, learned: false);
        InkDraftChecks.Run();
        InkGrowthChecks.Run();
        InkCardChecks.Run();
        InkCounterChecks.Run();
        InkAutoChecks.Run();
        InkSwordWindChecks.Run();
        InkCrowdCueChecks.Run();
        InkMetaChecks.Run();
        InkJournalChecks.Run();
        InkMetaUnlockChecks.Run();
        InkMetaVigilChecks.Run();
        InkLanternSustainChecks.Run();
        InkLanternTrialChecks.Run();
        InkJourneySmoke.Run();
        InkPressureChecks.Run();
        InkSecondVerseChecks.Run();
        CheckPoses();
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

        var regular = new CombatSimulation(true) { Invincible = true, Assist = true };
        var reduced = new CombatSimulation(true) { Invincible = true, Assist = true };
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
        VerifyBoundaries();
        VerifyTrials();
        CompareBuilds();
        InkAudit.RunInput();
        InkAudit.RunClock();
        InkAudit.RunHorde();
        GD.Print("INK SMOKE PASS");
    }

    // Normal growth world and starter, not F4 practice or fixture enemies. Put the
    // already-learned starter in E to exercise its existing fan in the same encounter.
    private static void CheckOpeningFlying(int seed, SwordSchool school, bool learned)
    {
        var sim = new CombatSimulation { VisibleHalf = new Vector2(800f, 450f) };
        sim.BeginGrowthRun(seed);
        Check(sim.ChooseGrowthStarter(school), "flying opening starter");
        var w = sim.World;
        var h = w.Hero;
        Check(w.Enemies.Count == 14 && w.Enemies.All(x => x.Kind == EnemyKind.Wisp), "flying opening roster");
        if (learned)
        {
            w.ManualOpen = true;
            Check(sim.MoveInkCard(InkCards.Starter(school), ActionSlot.Flying), "flying learned card");
            w.ManualOpen = false;
            sim.AutoSlash = sim.Assist = false; // isolate the learned E and its own chain/lotus
        }
        else sim.AutoFlying = true;
        Check(w.Manual.CardsActive && w.Manual.EquippedCards(ActionSlot.Flying).Count == (learned ? 1 : 0), "flying opening slot");

        const int E = (int)HitSource.Flying, J = (int)HitSource.Light;
        var original = w.Enemies.Select(x => x.Id).ToHashSet();
        var paidIds = new System.Collections.Generic.HashSet<int>();
        int peak = 0, firstJ = 0, enemiesBeforeJ = 0;
        float cd = 0f;
        for (int frame = 1; frame <= (learned ? 180 : 120); ++frame)
        {
            while (sim.GrowthPending > 0) Check(sim.SkipGrowth(), "flying audit draft");
            EnemyState? target = null;
            float nearest = float.MaxValue;
            int alive = 0;
            foreach (var foe in w.Enemies)
            {
                if (foe.Dead) continue;
                if (original.Contains(foe.Id)) alive++;
                Vector2 offset = (foe.Pos - w.CameraPos).Abs();
                if (offset.X > 800f || offset.Y > 450f) continue;
                float d = h.Pos.DistanceSquaredTo(foe.Pos);
                if (d < nearest) { nearest = d; target = foe; }
            }
            Vector2 aim = target == null ? h.AimDir : h.Pos.DirectionTo(target.Pos);
            Vector2 move = nearest > 132f * 132f ? aim : nearest < 78f * 78f
                ? (-aim + aim.Orthogonal() * .7f).Normalized() : aim.Orthogonal();
            sim.Step(1.0 / 60.0, new InputFrame { AimDir = aim, Move = move,
                LightHeld = !learned && nearest < 172f * 172f, FlyingPressed = learned && frame == 1 });
            if (frame == 1) cd = h.FlyingCooldown;
            foreach (var n in w.DamageNumbers)
                if (n.Source == HitSource.Flying) paidIds.Add(n.EnemyId); // emitted after HP is actually deducted
            peak = Math.Max(peak, w.FlyingSwords.Count);
            if (firstJ == 0 && sim.Meter.Damage[J] > 0f) { firstJ = frame; enemiesBeforeJ = alive; }
            w.AudioEvents.Clear();
        }
        var m = sim.Meter;
        float chain = m.Damage[(int)HitSource.Chain], lotus = m.Damage[(int)HitSource.Lotus];
        GD.Print(FormattableString.Invariant($"INK FLYING OPEN seed={seed} learned={learned} school={school} blades={peak} contacts={paidIds.Count} e={m.Damage[E]:F3} chain={chain:F3} lotus={lotus:F3} cast={m.Casts[E]} finished={m.Finished[E]} tail={w.FlyingSwords.Count} miss={m.Misses[E]} auto={m.Automatic[E]} cd={cd:F3} j={firstJ}/{enemiesBeforeJ} rng={w.Rng.Next()}"));
        Check(m.Casts[E] == 1 && m.Misses[E] == 0 && Math.Abs(cd - 2.9f) < .001f && m.Damage[E] > 0f,
            "flying opening must cast and pay once at the existing readiness/cooldown");
        if (learned)
            Check(m.Automatic[E] == 0 && peak == (school == SwordSchool.ReturnEdge ? 8 : 5) && paidIds.Count > 2 &&
                (school != SwordSchool.Thunder || chain > 0f) && (school != SwordSchool.Lantern || lotus > 0f),
                "learned E lost its original fan / school propagation");
        else
            Check(m.Automatic[E] == 1 && peak == 1 && paidIds.Count is >= 1 and <= 2 &&
                firstJ > 0 && enemiesBeforeJ >= 10 && !w.GameOver,
                $"bare E must leave a live opening for J: seed={seed} blades={peak} direct={paidIds.Count} j={firstJ}/{enemiesBeforeJ}");
    }

    private static bool HasEnemy(CombatSimulation sim, int id)
    {
        foreach (var enemy in sim.World.Enemies)
            if (enemy.Id == id) return true;
        return false;
    }

    private static void VerifyBoundaries()
    {
        var far = new CombatSimulation { AutoSlash = false };
        far.Reset();
        var foe = far.World.Enemies[0];
        foe.Pos = new Vector2(2000f, 0f);
        int id = foe.Id;
        int kills = far.World.KillCount;
        far.Step(Dt, default);
        Check(HasEnemy(far, id) && far.World.KillCount == kills, "distant foe removed without a kill");

        var dead = new CombatSimulation { AutoSlash = false };
        dead.Reset();
        dead.World.GameOver = true;
        int casts = dead.Meter.Casts[0];
        dead.Step(Dt, new InputFrame { LightHeld = true, HeavyPressed = true, FlyingPressed = true });
        Check(dead.Meter.Casts[0] == casts && dead.Meter.Casts[1] == 0 && dead.World.ElapsedTime == 0,
            "dead hero kept fighting");

        var sixty = new CombatSimulation(true) { Invincible = true, Assist = true };
        var thirty = new CombatSimulation(true) { Invincible = true, Assist = true };
        sixty.Reset();
        thirty.Reset();
        sixty.ApplyPreset(2);
        thirty.ApplyPreset(2);
        sixty.PracticePack(80, 20261218);
        thirty.PracticePack(80, 20261218);
        sixty.World.ManualOpen = false;
        thirty.World.ManualOpen = false;
        for (int i = 0; i < 180; i++)
        {
            sixty.Step(Dt, default);
            if ((i & 1) == 1) thirty.Step(Dt * 2f, default);
        }
        Check(Math.Abs(sixty.Meter.Total - thirty.Meter.Total) < 0.01f
            && sixty.World.KillCount == thirty.World.KillCount
            && sixty.World.Hero.Pos.DistanceSquaredTo(thirty.World.Hero.Pos) < 0.01f,
            $"frame rate diverged sixty={sixty.Meter.Total:F1}/{sixty.World.KillCount} thirty={thirty.Meter.Total:F1}/{thirty.World.KillCount} pos={sixty.World.Hero.Pos.DistanceTo(thirty.World.Hero.Pos):F2}");
    }

    private static void VerifyTrials()
    {
        var lab = new CombatSimulation(true) { Assist = false, AutoSlash = false };
        lab.Reset();
        lab.PracticePack(0);
        var w = lab.World;
        w.ManualOpen = false;
        w.HitstopTimer = .05f;
        lab.Step(Dt, new InputFrame { DashPressed = true, Move = Vector2.Left });
        Check(w.ElapsedTime == 0 && lab.Meter.Casts[2] == 0, "hitstop advanced");
        Simulate(lab, 8);
        Check(lab.Meter.Casts[2] == 1 && w.Hero.DashDir.X < 0, "lost dash or direction");
        Simulate(lab, 70);
        Check(lab.Meter.Casts[2] == 1, "dash repeated");
        w.HitstopTimer = .05f;
        lab.Step(Dt, new InputFrame { HeavyPressed = true, FlyingPressed = true });
        Simulate(lab, 90);
        foreach (int i in new[] { 1, 3 })
            Check(lab.Meter.Finished[i] == 1 && lab.Meter.Misses[i] == 1 &&
                  lab.Meter.Automatic[i] == 0, "manual volley accounting");
        lab.PracticePack(50);
        w.ManualOpen = false;
        lab.Step(Dt, new InputFrame { FlyingPressed = true });
        Check(w.FlyingSwords.Count > 0, "test needs a projectile");
        lab.ApplyPreset(6);
        Check(!w.ManualOpen && !lab.Reinforcements && w.Enemies.Count == 50 &&
              w.FlyingSwords.Count == 0 && w.ElapsedTime == 0 && lab.Meter.Casts[3] == 0 &&
              lab.Next == Technique.Fault, "preset leaked state");
        w.ManualOpen = true;
        lab.Select(ActionSlot.Light, SwordSchool.Lantern);
        Check(w.ManualOpen && w.Manual.Has(ActionSlot.Light, SwordSchool.Lantern) &&
              w.Enemies.Count == 50, "lab edit lost pack or selection");
        var sustained = new CombatSimulation(true) { Reinforcements = false, Invincible = true, Assist = true };
        sustained.Reset();
        sustained.ApplyPreset(1);
        Dummy(sustained);
        Simulate(sustained, 210);
        Check(sustained.Meter.Automatic[1] > 0 && sustained.Meter.Automatic[3] > 0, "assist inactive");

        var other = new CombatSimulation(true) { AutoSlash = false, Assist = false };
        other.Reset();
        other.PracticePack(50);
        other.World.ManualOpen = w.ManualOpen = false;
        w.ShakeTrauma = 1;
        Simulate(lab, 5);
        Simulate(other, 5);
        Check(w.Rng.Next() == other.World.Rng.Next(), "shake used gameplay random");
    }

    private static void CompareBuilds()
    {
        // Same 100 enemies and seed. No movement, upgrades, dash or ultimate.
        for (int seed = 20261217; seed <= 20261221; seed++)
        for (int preset = 1; preset <= 6; preset++)
        {
            for (int mode = 0; mode < 3; mode++)
            {
                var sim = new CombatSimulation(true) { Assist = mode == 1, Invincible = true };
                sim.Reset();
                sim.ApplyPreset(preset);
                sim.PracticePack(100, seed);
                var w = sim.World;
                w.ManualOpen = false;
                int frame = 0;
                for (; frame < 1200 && sim.Meter.ClearTime == 0; frame++)
                {
                    bool manual = mode == 2 && w.HitstopTimer <= 0 && w.Enemies.Count > 0;
                    sim.Step(Dt, new InputFrame {
                        AimDir = w.Hero.AimDir,
                        HeavyPressed = manual && w.Hero.HeavyCooldown <= 0,
                        FlyingPressed = manual && w.Hero.FlyingCooldown <= 0
                    });
                    w.AudioEvents.Clear();
                }
                var m = sim.Meter;
                Check(m.Spawned == 100 && m.Total > 0 && m.Alive + w.KillCount == 100,
                    $"trial accounting {preset}/{mode}");
                if (mode == 0) Check(m.Casts[1] + m.Casts[3] == 0, "assists leaked");
                if (mode == 1) Check(m.Automatic[1] == m.Casts[1] && m.Automatic[3] == m.Casts[3], "phantom manual casts");
                if (mode == 2) Check(m.Casts[1] > 0 && m.Casts[3] > 0 &&
                    m.Automatic[1] + m.Automatic[3] == 0, "scripted input mislabeled");
                GD.Print($"INK TRIAL seed={seed} ticks={frame} preset={preset} mode={mode} kills={w.KillCount} seconds={w.ElapsedTime:F2} clear={m.ClearTime:F2} damage={m.Total:F0} light={m.Damage[0]:F0} heavy={m.Casts[1]} flying={m.Casts[3]}");
            }
        }
    }
}
