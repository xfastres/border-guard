using System;
using Godot;

namespace LingguanInk;

// A real, repeated first gallery strike. Warm-up charges Q through ordinary
// kills; only unrelated bodies are dropped once isolating the authored lane.
internal static class InkUltimateDashChecks
{
    private const double Tick = 1.0 / 60.0;
    private enum Presses { Wait, Q, DashAlong, DashOut, SameQFirst, SameDashFirst, QThenDash, DashThenQ, HurtThenDash }
    private readonly record struct Witness(float Taken, bool Inside, float LaunchImmune, float BeforeImpact, float AfterDash, int Q, int Dash);

    private static void Need(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException("INK Q DASH " + message);
    }

    private static void Direction(Key key, bool down)
    {
        using var level = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down };
        Input.ParseInputEvent(level);
        Input.FlushBufferedEvents();
        Need(Input.IsKeyPressed(key) == down, $"movement level was not sampled: {key}/{down}");
    }

    private static void Tap(InkGame game, Key key)
    {
        using var edge = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true };
        game._Input(edge);
    }

    private static Witness RunCase(InkGame game, Presses presses)
    {
        var s = game.Sim;
        s.AutoSlash = s.Assist = true;
        s.AutoDash = s.AutoUltimate = false;
        s.BeginGrowthRun(256); // first gallery axis is +X for this seed
        Need(s.ChooseGrowthStarter(SwordSchool.ReturnEdge), "starter");
        var w = s.World;
        var h = w.Hero;
        void ResolveDraft()
        {
            while (s.GrowthPending > 0) Need(s.SkipGrowth(), "ordinary draft could not be skipped");
            w.ManualOpen = false; // the story recorder closes the book after resolving its real drafts
        }

        // No profile, given intent, forced position, or changed health.
        for (int f = 0; f < 12 * 60 && h.Intent < h.MaxIntent && !w.GameOver; f++)
        {
            ResolveDraft();
            EnemyState? closest = null;
            float near = float.PositiveInfinity;
            foreach (var e in w.Enemies)
            {
                if (e.Dead) continue;
                float d = e.Pos.DistanceSquaredTo(h.Pos);
                if (d < near) { closest = e; near = d; }
            }
            Vector2 aim = closest == null ? Vector2.Right : h.Pos.DirectionTo(closest.Pos);
            s.Step(Tick, new InputFrame { Move = near > 122f * 122f ? aim : aim.Orthogonal(), AimDir = aim });
        }
        Need(h.Intent == h.MaxIntent && w.KillCount > 0 && !w.GameOver &&
            s.Meter.Casts[(int)HitSource.Ult] == 0, "ordinary opening failed to earn full intent");
        int warmKills = w.KillCount, chargedOn = s.Journey!.Ticks;

        void IsolatedStep()
        {
            ResolveDraft();
            w.Enemies.Clear(); // separate the same authored hazard from unrelated packs
            int t = s.Journey!.Ticks;
            s.Step(Tick, default);
            Need(s.Journey!.Ticks == t + 1, "test clock paused unexpectedly");
        }
        while (s.Journey!.Ticks < 1200) IsolatedStep();
        Need(s.JourneyDanger.Count == 1, "missing authored gallery at tick 1200");
        var lane = s.JourneyDanger[0];
        Need(lane is { Shape: JourneyStrikeShape.Lane, Start: 1200, Impact: 1283, Damage: 12 }
            && lane.Axis.Dot(Vector2.Right) > .99f, "unexpected gallery footprint or timing");
        while (s.Journey!.Ticks < lane.Impact - 36) IsolatedStep();
        float startHp = h.Hp, startIntent = h.Intent, priorTaken = s.Meter.Taken;
        long priorEdges = s.ConsumedEdges;
        Need(lane.Contains(h.Pos) && h.InvulnTimer == 0f && h.DashCooldown == 0f && startIntent == 100f, "not a comparable start");

        void Q() => Tap(game, Key.Q);
        void Dash(Key dir)
        {
            Direction(dir, true);
            try { Tap(game, Key.Space); }
            finally { Direction(dir, false); }
        }

        switch (presses)
        {
            case Presses.Q: case Presses.QThenDash: Q(); break;
            case Presses.DashAlong: case Presses.DashThenQ: Dash(Key.D); break;
            case Presses.DashOut: Dash(Key.W); break;
            case Presses.SameQFirst: Q(); Dash(Key.D); break;
            case Presses.SameDashFirst: Dash(Key.D); Q(); break;
        }
        IsolatedStep();
        float launchImmune = h.InvulnTimer, launchDashCd = h.DashCooldown, launchUlt = h.UltActiveTimer;
        if (presses == Presses.QThenDash) Dash(Key.D);
        if (presses == Presses.DashThenQ) Q();
        while (s.Journey!.Ticks < lane.Impact - 1) IsolatedStep();
        float remaining = h.InvulnTimer, cd = h.DashCooldown, ultimate = h.UltActiveTimer;
        Vector2 offset = h.Pos - lane.Center;
        bool inside = lane.Contains(h.Pos);
        IsolatedStep(); // same actual simulation pays the hazard against current feet and i-frames
        float taken = s.Meter.Taken - priorTaken, afterImpactHp = h.Hp;
        Need(lane.ImpactVisible && lane.Spent == inside && Math.Abs(afterImpactHp - startHp + taken) < .01f,
            "gallery impact did not correspond to actual footprint/health");

        float afterDash = -1f;
        if (presses == Presses.HurtThenDash)
        {
            Need(taken == 12f && Math.Abs(h.InvulnTimer - .40f) < .001f, "hurt timer was not earned by the lane");
            Dash(Key.D);
            IsolatedStep();
            afterDash = h.InvulnTimer;
        }

        int q = s.Meter.Casts[(int)HitSource.Ult], dash = s.Meter.Casts[(int)HitSource.Step];
        Need(s.ConsumedEdges - priorEdges == q + dash && q <= 1 && dash <= 1, "real key edges were lost, replayed, or repeated");
        Need(h.Intent == (q == 1 ? 0f : startIntent) && (dash == 1) == (h.DashCooldown > 0f) && w.Counter.Earned == 0,
            "intent, cooldown, or Z changed in the compared input");
        GD.Print(FormattableString.Invariant(
            $"INK Q DASH case={presses} warmKills={warmKills} chargeTick={chargedOn} q={q} dash={dash} edges={s.ConsumedEdges-priorEdges} hp={startHp:0.0}->{afterImpactHp:0.0} taken={taken:0.0} intent={startIntent:0}->{h.Intent:0} inside={inside} pos=({offset.X:F1},{offset.Y:F1}) iframe={launchImmune:F3}/{remaining:F3}/{afterDash:F3} dashCd={launchDashCd:F3}/{cd:F3} ult={launchUlt:F3}/{ultimate:F3} Z={w.Counter.Earned}"));
        return new(taken, inside, launchImmune, remaining, afterDash, q, dash);
    }

    public static void Run(InkGame game)
    {
        var wait = RunCase(game, Presses.Wait);
        var q = RunCase(game, Presses.Q);
        var dash = RunCase(game, Presses.DashAlong);
        var outDash = RunCase(game, Presses.DashOut);
        var qFirst = RunCase(game, Presses.SameQFirst);
        var dashFirst = RunCase(game, Presses.SameDashFirst);
        var qThen = RunCase(game, Presses.QThenDash);
        var dashThen = RunCase(game, Presses.DashThenQ);
        var hurt = RunCase(game, Presses.HurtThenDash);
        Need(wait is { Taken: 12, Inside: true, Q: 0, Dash: 0 } &&
            dash is { Taken: 12, Inside: true, Q: 0, Dash: 1 } &&
            outDash is { Taken: 0, Inside: false, Q: 0, Dash: 1 } &&
            q is { Taken: 0, Inside: true, Q: 1, Dash: 0 }, "controls did not distinguish position and immunity");
        bool Near(float a, float b) => Math.Abs(a - b) < .002f;
        Need(Near(q.LaunchImmune, 1.1f) && Near(dash.LaunchImmune, .32f) && Near(outDash.LaunchImmune, .32f),
            "the original standalone durations changed");
        bool Protected(Witness x, float expected) => x is { Taken: 0, Inside: true, Q: 1, Dash: 1 }
            && Near(x.BeforeImpact, expected);
        Need(Protected(qFirst, q.BeforeImpact) && Protected(dashFirst, q.BeforeImpact) &&
            Protected(qThen, q.BeforeImpact) && Protected(dashThen, q.BeforeImpact + (float)Tick),
            "dash shortened active ultimate immunity before the same inside-lane impact");
        Need(Math.Abs(hurt.AfterDash - (.40f - (float)Tick)) < .002f, "dash shortened an existing hurt immunity");
        GD.Print("INK Q DASH PASS earned intent; real keys both orders; lane/exit; never shortens Q or hurt immunity");
    }
}
