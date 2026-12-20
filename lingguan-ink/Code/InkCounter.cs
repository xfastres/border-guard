using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

// A visible sword shadow moves; the player keeps the actual dodge landing and remains in control.
// These points and times drive both the moving collision capsule and the ink drawn under the actors.
public sealed class CounterTrace
{
    public const float PerfectSeconds = .10f, Opportunity = .62f, Tail = .43f;
    public float ReadyUntil { get; internal set; } = -1;
    internal float WatchUntil = -1;
    internal Vector2 DodgeRoot;
    public float Age { get; internal set; } = -1;
    public readonly Vector2[] Points = new Vector2[4];
    internal readonly HashSet<long> Hits = new();
    internal readonly List<SwordSchool> Imprint = new(3);
    internal float DamageScale, BladeRadius;
    internal bool Automatic, SpentBolt;
    internal int StopMask, GhostMask;
    public int Earned { get; internal set; }
    public int Casts { get; internal set; }
    public bool Echo => Imprint.Contains(SwordSchool.ReturnEdge);
    public SwordSchool Tint => Imprint.Count > 0 ? Imprint[0] : SwordSchool.ReturnEdge;

    internal void Reset()
    {
        WatchUntil = ReadyUntil = Age = -1;
        Earned = Casts = 0;
        Hits.Clear(); Imprint.Clear();
    }

    public static float Progress(int stroke, float clock)
    {
        (float a, float b) = stroke switch {
            0 => (0f, .050f), 1 => (.050f, .117f), 2 => (.117f, .200f), _ => (.235f, .315f)
        };
        return Mathf.Clamp((clock - a) / (b - a), 0f, 1f);
    }
    public Vector2 From(int stroke) => Points[stroke == 3 ? 3 : stroke];
    public Vector2 To(int stroke) => Points[stroke == 3 ? 2 : stroke + 1];
    public Vector2 Tip(int stroke, float clock) => From(stroke).Lerp(To(stroke), Progress(stroke, clock));

    internal void Begin(Vector2 from, Vector2 aim, HeroState h, SwordManual book, bool automatic)
    {
        ReadyUntil = -1; Age = 0; Casts++; Hits.Clear(); Imprint.Clear();
        Automatic = automatic; StopMask = GhostMask = 0; SpentBolt = false;
        foreach (var school in book.GetAll(ActionSlot.Dash)) if (!Imprint.Contains(school)) Imprint.Add(school);
        DamageScale = h.DamageMult;
        float scale = Mathf.Clamp(h.RangeMult, .65f, 1.7f);
        var side = new Vector2(-aim.Y, aim.X);
        var near = from + aim * (34f * scale);
        var far = from + aim * (164f * scale);
        var wing = side * (69f * scale);
        Points[0] = near - wing; Points[1] = near + wing;
        Points[2] = far - wing; Points[3] = far + wing;
        BladeRadius = 9f * scale;
    }
}

public sealed partial class CombatSimulation
{
    private bool WatchingCounter => World.Counter.WatchUntil >= World.ElapsedTime &&
        World.Hero.InvulnTimer > 0f && !(Lab && Invincible) && World.Hero.UltActiveTimer <= 0f &&
        !World.GameOver && !World.Victory;

    // Called just BEFORE dash sets its own invulnerability. Old hurt or ultimate immunity cannot arm it.
    private void ArmCounterDodge()
    {
        var c = World.Counter;
        c.DodgeRoot = World.Hero.Pos;
        c.WatchUntil = World.Hero.InvulnTimer <= 0f && !(Lab && Invincible)
            ? World.ElapsedTime + CounterTrace.PerfectSeconds : -1f;
    }

    private void EarnCounter()
    {
        if (!WatchingCounter) return;
        var c = World.Counter;
        c.WatchUntil = -1; // Several overlapping attacks buy only one opportunity.
        c.ReadyUntil = World.ElapsedTime + CounterTrace.Opportunity;
        c.Earned++;
        World.EmitAudio("chime");
        // A perfect dodge earns the same window even with every blade out, but
        // the V1.2 launch still needs a real sword in the rack.
        string cue=V12Enabled && V12Swords.Ready==0 ? "看破 · 空匣，留一剑反击" : "看破 · 普攻反击";
        AddCallout(World.Hero.Pos + Vector2.Up * 72f, cue, new Color(.81f,.99f,.88f), .72f);
        World.Callouts[^1].Duration = .32f;
    }

    // Never extend a damage volume or absorb a projectile that missed the real player. An actual
    // impact over the just-vacated footprint can reward a successful exit as well as an iframe.
    private bool CounterableCircle(Vector2 center, float radius)
    {
        float r2 = radius * radius;
        if (WatchingCounter && center.DistanceSquaredTo(World.Counter.DodgeRoot) <= r2) EarnCounter();
        return center.DistanceSquaredTo(World.Hero.Pos) <= r2;
    }

    private void UseCounterIfReady(bool automatic)
    {
        var h = World.Hero;
        if (World.Counter.ReadyUntil < World.ElapsedTime || World.GameOver || World.Victory) return;
        var aim = h.AimDir.LengthSquared() > .001f ? h.AimDir.Normalized() : Vector2.Right;
        World.Counter.Begin(h.Pos, aim, h, World.Manual, automatic);
        Meter.Cast(HitSource.Counter, automatic);
        World.EmitAudio("slash_edge");
    }

    private void UpdateCounter(float dt)
    {
        var c = World.Counter;
        if (c.Age < 0f) return;
        float before = c.Age;
        c.Age += dt;
        if (c.Age >= CounterTrace.Tail) { c.Age = -1; return; }
        int count = c.Echo ? 4 : 3;
        for (int stroke = 0; stroke < count; stroke++)
        {
            float t0 = CounterTrace.Progress(stroke, before), t1 = CounterTrace.Progress(stroke, c.Age);
            if (t1 <= t0) continue;
            Vector2 a = c.From(stroke).Lerp(c.To(stroke), t0), b = c.From(stroke).Lerp(c.To(stroke), t1);
            Vector2 line = b - a; float len2 = line.LengthSquared();
            if (len2 <= .0001f) continue;
            Vector2 dir = line / Mathf.Sqrt(len2);
            int bit = 1 << stroke;
            // One small silhouette per turn, never in the danger/foreground layer.
            if (!World.LowVfx && (c.GhostMask & bit) == 0 && t1 >= .5f)
            {
                c.GhostMask |= bit;
                World.Afterimages.Add(new DashAfterimage { Pos=b, Tint=SwordManual.SchoolCore(c.Tint), Duration=.11f });
            }
            bool touched = false;
            foreach (var e in World.Enemies)
            {
                if (e.Dead || e.Hp <= 0f) continue;
                float u = Mathf.Clamp((e.Pos - a).Dot(line) / len2, 0f, 1f);
                float r = e.Radius + c.BladeRadius;
                if (e.Pos.DistanceSquaredTo(a + u * line) > r*r ||
                    !c.Hits.Add(((long)stroke << 32) | (uint)e.Id)) continue;
                bool conduct = !c.SpentBolt && c.Imprint.Contains(SwordSchool.Thunder);
                c.SpentBolt |= conduct;
                float raw = stroke switch { 0 => 21f, 1 => 27f, 2 => 40f, _ => 18f };
                DamageEnemy(e, raw*c.DamageScale, dir*(stroke == 2 ? 315f : 150f), dir.Angle(),
                    c.Imprint, grantIntent:false, triggerChain:conduct, source:HitSource.Counter, automatic:c.Automatic);
                touched = true;
            }
            if (touched && (c.StopMask & bit) == 0)
            {
                c.StopMask |= bit; // A crowd must not stack hitstop per target.
                World.HitstopTimer = Mathf.Max(World.HitstopTimer, stroke == 2 ? .042f : .018f);
                World.EmitAudio(stroke == 2 ? "hit_heavy" : "hit");
            }
        }
    }
}
