using System;
using System.Globalization;
using Godot;

namespace LingguanInk;

// Headless checks for input sampling. Not a playtest.
internal static class InkAudit
{
    private static readonly double[] Rates = { 15, 20, 30, 45, 60, 75, 90, 120, 144, 165, 240 };
    private static readonly string[] Actions = { "light", "heavy", "dash", "flying", "ult" };

    public static void RunInput()
    {
        int cases = 0, lost = 0, repeated = 0;
        foreach (double fps in Rates)
        {
            for (int phase = 0; phase < 4; phase++)
            {
                foreach (string action in Actions)
                {
                    var row = Tap(fps, phase, action, ready: true);
                    cases++;
                    lost += row.Lost;
                    repeated += row.Repeated;
                    if (row.Casts != 1 || row.Consumed != 1 || row.Lost != 0 || row.Pending != 0)
                        Fail($"{row} expected one consumed cast");
                }
            }
        }
        Check(BlockedHeavy(), "heavy on cooldown was lost or fired late");
        Check(HoldDiffersFromTap(), "hold and tap collapsed to the same cast count");
        Check(DirectionLocks(), "dash or cast direction followed a later frame");
        Check(EventBetweenPolls(), "edge delivered only through CaptureEdge was dropped");
        Check(QuarterSpeed(), "quarter speed dropped the tap");
        Check(UnstableAndHitch(), "unstable frames or a 100ms hitch repeated or dropped the tap");
        Check(HitstopKeepsDirection(), "hitstop dropped the dash or its direction");
        Check(PauseCancels(), "paused input fired after the manual closed");
        Check(DeathAndRestart(), "a dead session's input fired after restart");
        Check(SessionsStayApart(), "run and lab shared an edge");
        GD.Print($"INPUT AUDIT cases={cases} lost={lost} repeated={repeated} blocked=cooldown pause=cancelled hitstop=kept");
    }

    public static void RunHorde()
    {
        var straight = Measure("straight", 120, false, false, false);
        var circle = Measure("circle", 120, false, false, true);
        var zigzag = Measure("zigzag", 120, false, true, false);
        var sprint = Measure("sprint", 120, false, false, false, sprint: true);
        var flee = Measure("flee", 120, false, false, false);
        var slash = Measure("autoslash", 120, true, false, false);
        var boss = Measure("boss", 45, false, false, false, boss: true);
        Require("straight", straight, 15, 4);
        Require("sprint", sprint, 15, 3);
        Require("flee", flee, 15, 4);
        Require("autoslash", slash, 15, 3);
        Require("boss", boss, 15, 2);
        if (circle.Gap > 4 || circle.MeanNear < 30) Fail($"circle lost contact gap={circle.Gap:F2} near={circle.MeanNear:F1}");
        if (zigzag.Gap > 5 || zigzag.MeanNear < 30) Fail($"zigzag lost contact gap={zigzag.Gap:F2} near={zigzag.MeanNear:F1}");
        PreserveWounded();
        SettleSameFrame();
    }

    private static void SettleSameFrame()
    {
        var heroFirst = Duel(bossFirst: false);
        var bossFirst = Duel(bossFirst: true);
        if (!(heroFirst.GameOver && !heroFirst.Victory))
            Fail($"hero-first settled victory={heroFirst.Victory} over={heroFirst.GameOver} hp={heroFirst.Hero.Hp:F0}");
        if (!(bossFirst.Victory && !bossFirst.GameOver && bossFirst.Hero.Hp > 0f))
            Fail($"boss-first settled victory={bossFirst.Victory} over={bossFirst.GameOver} hp={bossFirst.Hero.Hp:F0}");
    }

    private static CombatWorld Duel(bool bossFirst)
    {
        var sim = new CombatSimulation(true) { Invincible = false, AutoSlash = false, Assist = false };
        sim.Reset();
        sim.PracticePack(0);
        sim.World.ManualOpen = false;
        sim.World.Enemies.Clear();
        sim.World.Hero.Hp = 8f;
        var wisp = new EnemyState { Id = 7, Kind = EnemyKind.Wisp, Pos = new Vector2(20f, 0f), Hp = 30f, MaxHp = 30f, Radius = 17f, Speed = 0f, AttackCooldown = 0f };
        var boss = new EnemyState { Id = 8, Kind = EnemyKind.Boss, Pos = new Vector2(80f, 0f), Hp = 1f, MaxHp = 1650f, Radius = 48f, Speed = 0f, AttackCooldown = 5f, BurnTimer = 1f, BurnTickTimer = 0f };
        // UpdateEnemies walks the list from the end, so the last entry is resolved first.
        if (bossFirst) { sim.World.Enemies.Add(wisp); sim.World.Enemies.Add(boss); }
        else { sim.World.Enemies.Add(boss); sim.World.Enemies.Add(wisp); }
        sim.World.ActiveBoss = boss;
        sim.Step(1f / 60f, default);
        return sim.World;
    }

    private static void Require(string name, HordeSample sample, double gap, double near)
    {
        if (sample.Gap > gap || sample.MeanNear < near || sample.LastFar >= sample.Alive)
            Fail($"{name} still abandoned gap={sample.Gap:F2}s near={sample.MeanNear:F1} far={sample.LastFar}/{sample.Alive}");
    }

    private static void PreserveWounded()
    {
        var sim = new CombatSimulation(true) { Invincible = true, AutoSlash = false, Assist = false };
        sim.Reset();
        sim.World.ManualOpen = false;
        var enemy = sim.World.Enemies[0];
        enemy.Hp = 7f;
        enemy.Pos = new Vector2(4000f, 0f);
        int id = enemy.Id;
        int kills = sim.World.KillCount;
        int orbs = sim.World.XpOrbs.Count;
        int spawned = sim.Meter.Spawned;
        sim.Step(1f / 60f, new InputFrame { Move = Vector2.Right, AimDir = Vector2.Right });
        int copies = CountId(sim, id, out EnemyState? placed);
        float placedDist = placed == null ? -1f : placed.Pos.DistanceTo(sim.World.Hero.Pos);
        bool placedOk = copies == 1 && placed != null && Math.Abs(placed.Hp - 7f) < 0.01f && placedDist >= 900f
            && sim.World.KillCount == kills && sim.World.XpOrbs.Count == orbs && sim.Meter.Spawned == spawned;
        for (int i = 0; i < 20; i++) sim.Step(1f / 60f, new InputFrame { Move = Vector2.Right, AimDir = Vector2.Right });
        copies = CountId(sim, id, out EnemyState? later);
        if (!placedOk || copies != 1 || later == null || Math.Abs(later.Hp - 7f) > 0.01f || sim.World.KillCount != kills)
            Fail($"rejoin copied or rewarded copies={copies} hp={(later == null ? -1 : later.Hp):F1} dist={placedDist:F0} kills={sim.World.KillCount} orbs={sim.World.XpOrbs.Count} spawned={sim.Meter.Spawned}");
    }

    private static int CountId(CombatSimulation sim, int id, out EnemyState? found)
    {
        found = null;
        int copies = 0;
        foreach (var candidate in sim.World.Enemies)
        {
            if (candidate.Id != id) continue;
            copies++;
            found = candidate;
        }
        return copies;
    }

    private readonly struct HordeSample
    {
        public readonly int Alive, LastFar;
        public readonly double MeanNear, Gap;
        public HordeSample(int alive, int lastFar, double meanNear, double gap)
        {
            Alive = alive; LastFar = lastFar; MeanNear = meanNear; Gap = gap;
        }
    }

    private static HordeSample Measure(string name, int seconds, bool slash, bool zigzag, bool circle, bool sprint = false, bool boss = false)
    {
        var sim = new CombatSimulation(true) { Invincible = true, AutoSlash = slash, Assist = slash };
        sim.Reset();
        sim.World.ManualOpen = false;
        if (boss) sim.SummonBossNow();
        int farPeak = 0, nearSum = 0, samples = 0, gap = 0, worst = 0, spawned = sim.Meter.Spawned;
        int lastNear = 0, lastFar = 0, lastAlive = 0;
        for (int frame = 0; frame < seconds * 60; frame++)
        {
            float time = frame / 60f;
            Vector2 move = Vector2.Right;
            if (circle) move = Vector2.FromAngle(time * 1.7f);
            else if (zigzag) move = ((int)(time / 1.5f) & 1) == 0 ? Vector2.Right : Vector2.Left;
            var input = new InputFrame { Move = move, AimDir = move, DashPressed = sprint && frame % 70 == 0 };
            sim.Step(1f / 60f, input);
            int near = 0, far = 0;
            bool contact = false;
            foreach (var enemy in sim.World.Enemies)
            {
                if (enemy.Dead || enemy.Kind == EnemyKind.Boss) continue;
                float d = enemy.Pos.DistanceTo(sim.World.Hero.Pos);
                if (d < 520f) { near++; if (d < 180f) contact = true; }
                if (d > 1500f) far++;
            }
            lastNear = near; lastFar = far; lastAlive = sim.World.Enemies.Count;
            if (far > farPeak) farPeak = far;
            if (frame > 8 * 60) { nearSum += near; samples++; }
            if (contact) gap = 0;
            else if (++gap > worst) worst = gap;
        }
        double mean = samples == 0 ? 0 : nearSum / (double)samples;
        double gapSeconds = worst / 60.0;
        GD.Print($"HORDE {name} alive={lastAlive} farPeak={farPeak} lastFar={lastFar} lastNear={lastNear} meanNear={mean:F1} gap={gapSeconds:F2}s spawned={sim.Meter.Spawned - spawned} kills={sim.World.KillCount} rejoins={sim.Rejoins}");
        return new HordeSample(lastAlive, lastFar, mean, gapSeconds);
    }

    public static void RunClock()
    {
        const double step = 1.0 / 60.0;
        var reference = Move(60, 10, false);
        foreach (double fps in Rates)
        {
            var ten = Move(fps, 10, false);
            var minute = Move(fps, 60, false);
            ExpectKept(fps, 10, ten, reference);
            ExpectKept(fps, 60, minute, null);
        }
        GD.Print($"CLOCK MOVE 60fps ticks={reference.Ticks} x={reference.X:F2} elapsed={reference.Elapsed:F3}");
        var quarter = Move(60, 10, true);
        if (quarter.Drops != 0 || Math.Abs(quarter.Scaled - 2.5) > 0.02 || Math.Abs(quarter.Elapsed - 2.5) > 0.05)
            Fail($"quarter scaled={quarter.Scaled:F3} elapsed={quarter.Elapsed:F3} ticks={quarter.Ticks} dropped={quarter.Discarded:F3}");
        var span = Move(144, 180, false);
        ExpectKept(144, 180, span, null);
        ExpectHitch();
        ExpectUnstable();
        ExpectHitstopAndPause();
        ExpectCombatParity();
        GD.Print($"CLOCK AUDIT 15fps10s ticks={Move(15, 10, false).Ticks} elapsed={Move(15, 10, false).Elapsed:F3} " +
                 $"hitch500 dropped={Hitch(0.5).Discarded:F3} quarterTicks={quarter.Ticks} longTicks={span.Ticks} longDrift={span.Ticks * step - span.Scaled:F6}");
    }

    private readonly struct ClockSample
    {
        public readonly int Ticks, Drops, Casts, Kills;
        public readonly double Presented, Scaled, Elapsed, Discarded, Backlog, Hitstop, Paused;
        public readonly float X, Damage;
        public ClockSample(CombatSimulation sim, int casts, int kills, float damage)
        {
            Ticks = sim.LogicTicks; Drops = sim.CatchUpDrops; Casts = casts; Kills = kills;
            Presented = sim.PresentedTime; Scaled = sim.ScaledTime; Elapsed = sim.World.ElapsedTime;
            Discarded = sim.DiscardedTime; Backlog = sim.Backlog; Hitstop = sim.HitstopTime; Paused = sim.PausedTime;
            X = sim.World.Hero.Pos.X; Damage = damage;
        }
    }

    private static ClockSample Move(double fps, double seconds, bool slow)
    {
        var sim = new CombatSimulation(true) { Invincible = true, AutoSlash = false, Assist = false, Slow = slow };
        sim.Reset();
        sim.PracticePack(0);
        sim.World.ManualOpen = false;
        int frames = (int)Math.Round(seconds * fps);
        double dt = 1.0 / fps;
        var held = new InputFrame { Move = Vector2.Right, AimDir = Vector2.Right };
        for (int i = 0; i < frames; i++) sim.Step(dt, held);
        return new ClockSample(sim, sim.Meter.Casts[2], 0, 0);
    }

    private static void ExpectKept(double fps, double seconds, ClockSample sample, ClockSample? reference)
    {
        double debt = sample.Ticks * (1.0 / 60.0) + sample.Discarded + sample.Backlog - sample.Scaled;
        if (sample.Drops != 0 || sample.Discarded > 1e-6 || Math.Abs(debt) > 1e-4)
            Fail($"fps={fps} t={seconds} ticks={sample.Ticks} discarded={sample.Discarded:F4} backlog={sample.Backlog:F5} debt={debt:F5} drops={sample.Drops}");
        if (Math.Abs(sample.Elapsed - sample.Scaled) > 0.05)
            Fail($"fps={fps} t={seconds} elapsed={sample.Elapsed:F3} scaled={sample.Scaled:F3} ticks={sample.Ticks}");
        if (seconds == 10)
            GD.Print($"CLOCK RATE fps={fps} ticks={sample.Ticks} elapsed={sample.Elapsed:F3} x={sample.X:F2} dropped={sample.Discarded:F4} backlog={sample.Backlog:F5}");
        if (reference is ClockSample other)
        {
            if (Math.Abs(sample.Ticks - other.Ticks) > 1)
                Fail($"fps={fps} ticks={sample.Ticks} vs 60fps {other.Ticks}");
            if (sample.Ticks == other.Ticks && Math.Abs(sample.X - other.X) > 0.5f)
                Fail($"fps={fps} moved {sample.X:F2} vs 60fps {other.X:F2}");
        }
    }

    private static ClockSample Hitch(double dt)
    {
        var sim = new CombatSimulation(true) { Invincible = true, AutoSlash = false };
        sim.Reset();
        sim.PracticePack(0);
        sim.World.ManualOpen = false;
        sim.Step(dt, new InputFrame { Move = Vector2.Right });
        return new ClockSample(sim, 0, 0, 0);
    }

    private static void ExpectHitch()
    {
        var burst = Hitch(0.5);
        if (burst.Ticks != CombatSimulation.MaxCatchUpSteps || burst.Drops != 1 || burst.Discarded < 0.3)
            Fail($"500ms hitch ticks={burst.Ticks} drops={burst.Drops} discarded={burst.Discarded:F3}");
        var sim = new CombatSimulation(true) { Invincible = true, AutoSlash = false };
        sim.Reset();
        sim.PracticePack(0);
        sim.World.ManualOpen = false;
        for (int i = 0; i < 5; i++) sim.Step(0.1, new InputFrame { Move = Vector2.Right, DashPressed = i == 0 });
        if (sim.CatchUpDrops != 0 || sim.World.ElapsedTime < 0.45 || sim.Meter.Casts[2] != 1)
            Fail($"5x100ms elapsed={sim.World.ElapsedTime:F3} drops={sim.CatchUpDrops} dash={sim.Meter.Casts[2]} ticks={sim.LogicTicks}");
    }

    private static void ExpectUnstable()
    {
        double[] pattern = { 0.012, 0.018, 0.022, 0.009, 0.031, 0.014, 0.027 };
        var sim = new CombatSimulation(true) { Invincible = true, AutoSlash = false };
        sim.Reset();
        sim.PracticePack(0);
        sim.World.ManualOpen = false;
        double t = 0;
        int n = 0;
        while (t < 10.0)
        {
            double dt = pattern[n++ % pattern.Length];
            sim.Step(dt, new InputFrame { Move = Vector2.Right });
            t += dt;
        }
        if (sim.CatchUpDrops != 0 || Math.Abs(sim.World.ElapsedTime - sim.PresentedTime) > 0.05)
            Fail($"unstable elapsed={sim.World.ElapsedTime:F3} presented={sim.PresentedTime:F3} dropped={sim.DiscardedTime:F3}");
    }

    private static void ExpectHitstopAndPause()
    {
        var sim = new CombatSimulation(true) { Invincible = true, AutoSlash = false };
        sim.Reset();
        sim.PracticePack(0);
        sim.World.ManualOpen = false;
        sim.World.HitstopTimer = 0.2f;
        for (int i = 0; i < 60; i++) sim.Step(1.0 / 60.0, default);
        if (sim.HitstopTime < 0.18 || sim.HitstopTime > 0.22 || sim.World.ElapsedTime < 0.75 || sim.World.ElapsedTime > 0.85)
            Fail($"hitstop accounted {sim.HitstopTime:F3} elapsed={sim.World.ElapsedTime:F3}");
        float clock = sim.World.ElapsedTime;
        sim.World.ManualOpen = true;
        sim.Step(2.0, Press("dash", true));
        sim.World.ManualOpen = false;
        sim.Step(1.0 / 60.0, default);
        if (sim.PausedTime < 1.99 || Math.Abs(sim.World.ElapsedTime - clock) > 0.02 || sim.Meter.Casts[2] != 0)
            Fail($"pause paused={sim.PausedTime:F3} elapsed={sim.World.ElapsedTime:F3} dash={sim.Meter.Casts[2]}");
    }

    private static void ExpectCombatParity()
    {
        ClockSample? baseline = null;
        foreach (double fps in new[] { 60.0, 30, 15, 144, 240 })
        {
            var sim = new CombatSimulation(true) { Invincible = true, Assist = true };
            sim.Reset();
            sim.ApplyPreset(2);
            sim.PracticePack(40, 20261218);
            sim.World.ManualOpen = false;
            double dt = 1.0 / fps;
            for (double t = 0; t < 3.0 - 1e-9; t += dt) sim.Step(dt, default);
            var sample = new ClockSample(sim, sim.Meter.Casts[0], sim.World.KillCount, sim.Meter.Total);
            if (sim.CatchUpDrops != 0)
                Fail($"combat fps={fps} dropped time {sim.DiscardedTime:F3}");
            GD.Print($"CLOCK COMBAT fps={fps} ticks={sample.Ticks} kills={sample.Kills} damage={sample.Damage:F1} light={sample.Casts} dropped={sim.DiscardedTime:F3}");
            if (baseline is ClockSample first)
            {
                if (sample.Kills != first.Kills || Math.Abs(sample.Damage - first.Damage) > 0.05f || sample.Casts != first.Casts)
                    Fail($"combat fps={fps} kills={sample.Kills} damage={sample.Damage:F1} casts={sample.Casts} ticks={sample.Ticks} vs 60fps kills={first.Kills} damage={first.Damage:F1} casts={first.Casts} ticks={first.Ticks}");
            }
            else baseline = sample;
        }
    }

    private readonly struct Row
    {
        public readonly double Fps;
        public readonly int Phase;
        public readonly string Action;
        public readonly int Issued, Consumed, Lost, Pending, Casts, Repeated;
        public Row(double fps, int phase, string action, int issued, int consumed, int lost, int pending, int casts)
        {
            Fps = fps; Phase = phase; Action = action; Issued = issued; Consumed = consumed; Lost = lost; Pending = pending; Casts = casts;
            Repeated = Math.Max(0, casts - 1);
        }
        public override string ToString() =>
            string.Create(CultureInfo.InvariantCulture, $"INPUT fps={Fps:F0} phase={Phase} action={Action} issued={Issued} consumed={Consumed} repeated={Repeated} lost={Lost} pending={Pending} casts={Casts}");
    }

    private static Row Tap(double fps, int phase, string action, bool ready)
    {
        var sim = Fresh(action == "ult");
        if (!ready) sim.World.Hero.HeavyCooldown = 2f;
        double dt = 1.0 / fps;
        if (phase > 0) sim.Step(dt * phase / 4.0, default);
        sim.Step(dt, Press(action, true));
        sim.Step(1.0 / 20.0, Press(action, false));
        int casts = Casts(sim, action);
        return new Row(fps, phase, action, 1, sim.ConsumedEdges, sim.LostEdges, sim.PendingEdges, casts);
    }

    private static bool BlockedHeavy()
    {
        var sim = Fresh(false);
        sim.World.Hero.HeavyCooldown = 2f;
        sim.Step(1.0 / 120.0, Press("heavy", true));
        sim.Step(1.0 / 120.0, Press("heavy", false));
        for (int i = 0; i < 180; i++) sim.Step(1.0 / 60.0, default);
        return sim.ConsumedEdges == 1 && sim.LostEdges == 0 && sim.Meter.Casts[1] == 0 && sim.PendingEdges == 0;
    }

    private static bool HoldDiffersFromTap()
    {
        var tap = Fresh(false);
        tap.Step(1.0 / 120.0, Press("light", true));
        for (int i = 0; i < 90; i++) tap.Step(1.0 / 120.0, Press("light", false));
        var hold = Fresh(false);
        hold.Step(1.0 / 120.0, Press("light", true));
        for (int i = 0; i < 90; i++) hold.Step(1.0 / 120.0, new InputFrame { LightHeld = true, AimDir = Vector2.Left, Move = Vector2.Left });
        if (tap.Meter.Casts[0] != 1 || hold.Meter.Casts[0] < 3 || hold.SampledEdges != 1)
            Fail($"tap casts={tap.Meter.Casts[0]} hold casts={hold.Meter.Casts[0]} hold edges={hold.SampledEdges}");
        return true;
    }

    private static bool DirectionLocks()
    {
        var dash = Fresh(false);
        dash.Step(1.0 / 120.0, new InputFrame { DashPressed = true, Move = Vector2.Left, AimDir = Vector2.Left });
        dash.Step(1.0 / 120.0, new InputFrame { Move = Vector2.Right, AimDir = Vector2.Right });
        dash.Step(1.0 / 20.0, new InputFrame { Move = Vector2.Right, AimDir = Vector2.Right });
        var heavy = Fresh(false);
        heavy.Step(1.0 / 120.0, new InputFrame { HeavyPressed = true, AimDir = Vector2.Left, Move = Vector2.Left });
        heavy.Step(1.0 / 120.0, new InputFrame { AimDir = Vector2.Right, Move = Vector2.Right });
        heavy.Step(1.0 / 20.0, new InputFrame { AimDir = Vector2.Right, Move = Vector2.Right });
        bool waveLeft = heavy.World.Waves.Count > 0 && heavy.World.Waves[0].Dir.X < 0f;
        if (dash.Meter.Casts[2] != 1 || dash.World.Hero.DashDir.X >= 0f || heavy.Meter.Casts[1] != 1 || !waveLeft)
            Fail($"dash={dash.Meter.Casts[2]} dir={dash.World.Hero.DashDir.X:F2} heavy={heavy.Meter.Casts[1]} waves={heavy.World.Waves.Count} wave={(heavy.World.Waves.Count > 0 ? heavy.World.Waves[0].Dir.X : 0f):F2}");
        return true;
    }

    private static bool EventBetweenPolls()
    {
        var sim = Fresh(false);
        sim.CaptureEdge(new InputFrame { DashPressed = true, Move = Vector2.Left, AimDir = Vector2.Left });
        sim.Step(1.0 / 240.0, new InputFrame { Move = Vector2.Right, AimDir = Vector2.Right });
        sim.Step(1.0 / 240.0, new InputFrame { Move = Vector2.Right, AimDir = Vector2.Right });
        sim.Step(1.0 / 20.0, new InputFrame { Move = Vector2.Right, AimDir = Vector2.Right });
        return sim.SampledEdges == 1 && sim.ConsumedEdges == 1 && sim.Meter.Casts[2] == 1 && sim.World.Hero.DashDir.X < 0f;
    }

    private static bool QuarterSpeed()
    {
        var sim = Fresh(false);
        sim.Slow = true;
        for (int frame = 0; frame < 8; frame++)
            sim.Step(1.0 / 60.0, frame == 1 ? Press("flying", true) : Press("flying", false));
        for (int i = 0; i < 30; i++) sim.Step(1.0 / 60.0, default);
        return sim.ConsumedEdges == 1 && sim.LostEdges == 0 && sim.Meter.Casts[3] == 1;
    }

    private static bool UnstableAndHitch()
    {
        double[] frames = { 0.004, 0.021, 0.003, 0.011, 0.008, 0.019, 0.002 };
        var sim = Fresh(false);
        for (int i = 0; i < frames.Length; i++)
            sim.Step(frames[i], i == 4 ? Press("dash", true) : default);
        sim.Step(0.1, default);
        var burst = Fresh(true);
        burst.Step(0.1, Press("ult", true));
        if (sim.Meter.Casts[2] != 1 || sim.ConsumedEdges != 1 || burst.Meter.Casts[4] != 1 || burst.ConsumedEdges != 1)
            Fail($"dash casts={sim.Meter.Casts[2]} consumed={sim.ConsumedEdges} ult casts={burst.Meter.Casts[4]} ultConsumed={burst.ConsumedEdges}");
        return true;
    }

    private static bool HitstopKeepsDirection()
    {
        var sim = Fresh(false);
        sim.World.HitstopTimer = 0.12f;
        sim.Step(1.0 / 165.0, new InputFrame { DashPressed = true, Move = Vector2.Left, AimDir = Vector2.Left });
        for (int i = 0; i < 24; i++) sim.Step(1.0 / 60.0, new InputFrame { Move = Vector2.Right, AimDir = Vector2.Right });
        if (sim.Meter.Casts[2] != 1 || sim.World.Hero.DashDir.X >= 0f || sim.ConsumedEdges != 1)
            Fail($"hitstop casts={sim.Meter.Casts[2]} dir={sim.World.Hero.DashDir.X:F2} consumed={sim.ConsumedEdges} buffer={sim.World.DashBufferTimer:F3}");
        return true;
    }

    private static bool PauseCancels()
    {
        var sim = Fresh(false);
        sim.World.Hero.DashCooldown = 0.05f;
        sim.Step(1.0 / 60.0, Press("dash", true));
        if (sim.Meter.Casts[2] != 0) return false;
        sim.World.ManualOpen = true;
        sim.Step(1.0, default);
        sim.World.ManualOpen = false;
        for (int i = 0; i < 90; i++) sim.Step(1.0 / 60.0, default);
        return sim.Meter.Casts[2] == 0 && sim.World.DashBufferTimer == 0f;
    }

    private static bool DeathAndRestart()
    {
        var sim = Fresh(false);
        sim.World.GameOver = true;
        sim.Step(1.0 / 60.0, Press("dash", true));
        if (sim.Meter.Casts[2] != 0 || sim.World.ElapsedTime != 0f) return false;
        sim.Reset();
        sim.PracticePack(0);
        sim.World.ManualOpen = false;
        sim.Step(1.0 / 60.0, default);
        return sim.Meter.Casts[2] == 0 && sim.PendingEdges == 0;
    }

    private static bool SessionsStayApart()
    {
        var run = new CombatSimulation { AutoSlash = false };
        var lab = Fresh(false);
        run.Reset();
        run.World.ManualOpen = false;
        run.CaptureEdge(Press("flying", true));
        lab.Step(1.0 / 60.0, default);
        bool labClean = lab.Meter.Casts[3] == 0 && lab.PendingEdges == 0;
        run.ClearCombatInput();
        run.Step(1.0 / 60.0, default);
        return labClean && run.Meter.Casts[3] == 0 && run.PendingEdges == 0;
    }

    private static InputFrame Press(string action, bool down) => action switch
    {
        "light" => new InputFrame { LightPressed = down, LightHeld = down, AimDir = Vector2.Left, Move = Vector2.Left },
        "heavy" => new InputFrame { HeavyPressed = down, AimDir = Vector2.Left, Move = Vector2.Left },
        "dash" => new InputFrame { DashPressed = down, AimDir = Vector2.Left, Move = Vector2.Left },
        "flying" => new InputFrame { FlyingPressed = down, AimDir = Vector2.Left, Move = Vector2.Left },
        _ => new InputFrame { UltPressed = down, AimDir = Vector2.Left, Move = Vector2.Left }
    };

    private static int Casts(CombatSimulation sim, string action) => action switch
    {
        "light" => sim.Meter.Casts[0],
        "heavy" => sim.Meter.Casts[1],
        "dash" => sim.Meter.Casts[2],
        "flying" => sim.Meter.Casts[3],
        _ => sim.Meter.Casts[4]
    };

    private static CombatSimulation Fresh(bool ultimate)
    {
        var sim = new CombatSimulation(true) { AutoSlash = false, Assist = false, Invincible = true };
        sim.Reset();
        sim.PracticePack(0);
        sim.World.ManualOpen = false;
        if (ultimate) sim.World.Hero.Intent = sim.World.Hero.MaxIntent;
        return sim;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) Fail(message);
    }

    private static void Fail(string message) => throw new InvalidOperationException(message);
}
