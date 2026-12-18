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
