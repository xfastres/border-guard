using System;
using Godot;

namespace LingguanInk;

// One live formation per simulation. The renderer reads these same timings and distances.
public enum Technique { Net, Garden, Fault }
public sealed class Formation
{
    public readonly Technique Kind;
    public readonly Vector2 Origin, Center, Aim;
    public readonly float Radius, Damage;
    public float Age;
    public int Pulse;
    public readonly System.Collections.Generic.HashSet<int> Caught = new();
    public const float Cast = .38f;
    public const float Collapse = .64f;
    public const float Beat = .24f;
    public const float Ember = .48f;
    public const int Pillars = 4;
    public const int Burns = 5;
    public float End => Cast + .38f + (Kind switch
    {
        Technique.Net => Collapse,
        Technique.Garden => (Burns - 1) * Ember,
        _ => (Pillars - 1) * Beat
    });

    public Formation(Technique kind, Vector2 origin, Vector2 center, Vector2 aim, HeroState hero)
    {
        Kind = kind;
        Origin = origin;
        Center = center;
        Aim = aim;
        Radius = hero.RangeMult * (kind == Technique.Fault ? 88f : kind == Technique.Net ? 208f : 164f);
        Damage = hero.DamageMult;
    }

    public float NetRadius => Radius * (1f - Mathf.Clamp((Age - Cast) / Collapse, 0f, 1f));
    public Vector2 Pillar(int i) => Center + Aim * ((i - 1) * Radius * 1.55f);
    public static string Name(Technique k) => k switch
    {
        Technique.Net => "九霄雷剑",
        Technique.Garden => "焚天剑阵",
        _ => "天雷地火"
    };
    public static Technique? Resolve(SwordManual m, int cycle)
    {
        bool sword = m.Has(ActionSlot.Flying, SwordSchool.ReturnEdge);
        bool bolt = m.Has(ActionSlot.Flying, SwordSchool.Thunder);
        bool fire = m.Has(ActionSlot.Flying, SwordSchool.Lantern);
        if (sword && bolt && fire) return (Technique)(cycle % 3);
        if (sword && bolt) return Technique.Net;
        if (sword && fire) return Technique.Garden;
        if (bolt && fire) return Technique.Fault;
        return null;
    }
}

public enum HitSource { Light, Heavy, Step, Flying, Ult, Net, Garden, Fault, Chain }
public sealed class BattleMeter
{
    public readonly int[] Casts = new int[9], Kills = new int[9];
    public readonly float[] Damage = new float[9];
    public float Taken, Total;
    public int Spawned;
    public void Hit(HitSource source, float hp, float damage)
    {
        float effective = Math.Clamp(damage, 0f, Math.Max(0f, hp));
        Damage[(int)source] += effective;
        Total += effective;
        if (hp > 0 && damage >= hp) Kills[(int)source]++;
    }
}

public sealed partial class CombatSimulation
{
    public bool Lab { get; }
    public bool Assist = true, Invincible, Slow;
    public bool Reinforcements = true;
    public BattleMeter Meter { get; private set; } = new();
    private readonly bool[,] _learned = new bool[4, 3];
    public int Insight { get; private set; }
    private int _cycle;
    private float _cooldown, _reserveTime;
    private Random _fx = new(71);
    public Technique? Next => Formation.Resolve(World.Manual, _cycle);
    public float TechniqueCooldown => _cooldown;
    public CombatSimulation(bool lab = false) => Lab = lab;

    private void ResetPractice()
    {
        _fx = new Random(71);
        World.Rng = new Random(20261217);
        World.NextEnemyId = 1;
        World.AudioEvents.Clear();
        World.Form = null;
        _reserveTime = _cooldown = 0;
        _cycle = 0;
        Insight = 0;
        World.LightBufferTimer = World.HeavyBufferTimer = World.DashBufferTimer =
            World.FlyingBufferTimer = World.UltBufferTimer = 0f;
        Array.Clear(_learned);
        for (int i = 0; i < 4; ++i)
            _learned[i, (int)World.Manual.Primary((ActionSlot)i)] = true;
        Meter = new BattleMeter();
        Meter.Spawned = World.Enemies.Count;
    }

    public bool Learned(ActionSlot slot, SwordSchool school) => Lab || _learned[(int)slot, (int)school];
    public void Select(ActionSlot slot, SwordSchool school)
    {
        if (!World.ManualOpen) return;
        if (!Learned(slot, school))
        {
            if (Insight == 0) return;
            Insight--;
            _learned[(int)slot, (int)school] = true;
        }
        World.Manual.ToggleSchool(slot, school);
        World.EmitAudio("chime");
    }

    public void Cultivate(int option)
    {
        if (!World.ManualOpen || Lab || Insight <= 0) return;
        var h = World.Hero;
        switch (option)
        {
            case 0: h.DamageMult += .18f; break;
            case 1 when h.RangeMult < 1.6f: h.RangeMult = Mathf.Min(1.6f, h.RangeMult + .12f); break;
            case 2: h.MaxHp += 15; h.Hp = Mathf.Min(h.MaxHp, h.Hp + 40); break;
            default: return;
        }
        Insight--;
        World.EmitAudio("chime");
    }

    public void PracticePack(int count)
    {
        if (!Lab) return;
        // Keep the loadout but reset projectiles, timers, enemies, seed, and counters together.
        var slots = new SwordSchool[4][];
        for (int i = 0; i < 4; i++)
            slots[i] = System.Linq.Enumerable.ToArray(World.Manual.GetAll((ActionSlot)i));
        Reset();
        for (int i = 0; i < 4; ++i)
        {
            World.Manual.SetSingle((ActionSlot)i, slots[i][0]);
            for (int j = 1; j < slots[i].Length; j++) World.Manual.AddSchool((ActionSlot)i, slots[i][j]);
        }
        Reinforcements = false;
        World.Enemies.Clear();
        Meter.Spawned = 0;
        for (int i = 0; i < count; ++i)
        {
            float angle = i * 2.399963f;
            var pos = Vector2.FromAngle(angle) * (300f + (i % 8) * 42f);
            World.Enemies.Add(CreateEnemy(i % 10 == 0 ? EnemyKind.Brute : EnemyKind.Wisp, pos));
        }
        Meter.Spawned = count;
        World.ManualOpen = true;
    }

    private EnemyState? FindTarget(float reach, bool closest = false)
    {
        var h = World.Hero;
        EnemyState? best = null;
        float cost = float.MaxValue;
        foreach (var e in World.Enemies)
        {
            Vector2 offset = e.Pos - h.Pos;
            if (e.Dead || offset.LengthSquared() > reach * reach) continue;
            float score = closest ? offset.LengthSquared() : (offset - h.AimDir * 245f).LengthSquared();
            if (score < cost) { best = e; cost = score; }
        }
        return best;
    }

    private void FinishCombo()
    {
        var h = World.Hero;
        var target = FindTarget(580f);
        if (target == null) return;
        if (Next is Technique kind && World.Form == null && _cooldown <= 0f)
        {
            if (World.Manual.GetAll(ActionSlot.Flying).Count == 3) _cycle = (_cycle + 1) % 3;
            Vector2 dir = (target.Pos - h.Pos).Normalized();
            if (dir == Vector2.Zero) dir = h.AimDir;
            var center = kind == Technique.Fault ? h.Pos + dir * (180f * h.RangeMult) : target.Pos;
            World.Form = new Formation(kind, h.Pos, center, dir, h);
            Meter.Casts[(int)HitSource.Net + (int)kind]++;
            _cooldown = 3.6f;
            _reserveTime = 0;
            World.EmitAudio("array");
            AddCallout(h.Pos + Vector2.Up * 94, Formation.Name(kind), new Color(1f,.9f,.63f), 1.1f);
        }
        if (Assist && World.Form == null && h.HeavyCooldown <= 0) ExecuteHeavySlash(true);
    }

    private static readonly SwordSchool[] Pure = Array.Empty<SwordSchool>();
    private static readonly SwordSchool[] Flame = { SwordSchool.Lantern };

    private void UpdateFormation(float dt)
    {
        _cooldown = Mathf.Max(0f, _cooldown - dt);
        var f = World.Form;
        if (f == null) return;
        float previous = f.NetRadius;
        f.Age += dt;
        if (f.Age < Formation.Cast) return;
        float t = f.Age - Formation.Cast;
        if (f.Kind == Technique.Net)
        {
            if (f.Pulse == 0) { f.Pulse++; World.EmitAudio("net"); }
            if (previous > 0f)
            {
                foreach (var e in World.Enemies)
                {
                    float d = e.Pos.DistanceTo(f.Center);
                    if (e.Dead || d > previous + e.Radius || d < f.NetRadius - e.Radius || !f.Caught.Add(e.Id)) continue;
                    DamageEnemy(e, 88f * f.Damage, (f.Center - e.Pos).Normalized() * 165f, 0, Pure, false, false, HitSource.Net);
                }
            }
        }
        else
        {
            bool garden = f.Kind == Technique.Garden;
            if (f.Pulse < (garden ? Formation.Burns : Formation.Pillars) &&
                t >= f.Pulse * (garden ? Formation.Ember : Formation.Beat))
            {
                Vector2 center = garden ? f.Center : f.Pillar(f.Pulse);
                if (!garden || f.Pulse == 0) World.EmitAudio(garden ? "garden" : "fault");
                foreach (var e in World.Enemies)
                {
                    if (e.Dead || e.Pos.DistanceTo(center) > f.Radius + e.Radius) continue;
                    DamageEnemy(e, (garden ? 23f : 86f) * f.Damage, Vector2.Zero, 0,
                        garden ? Flame : Pure, false, false, garden ? HitSource.Garden : HitSource.Fault);
                }
                f.Pulse++;
            }
        }
        if (f.Age >= f.End) World.Form = null;
    }
}
