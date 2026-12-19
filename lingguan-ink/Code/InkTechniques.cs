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
    public readonly bool Automatic;
    public float Age;
    public int Pulse;
    internal float EffectiveDamage;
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

    public Formation(Technique kind, Vector2 origin, Vector2 center, Vector2 aim, HeroState hero, bool automatic = true)
    {
        Kind = kind;
        Origin = origin;
        Center = center;
        Aim = aim;
        Automatic = automatic;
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
        if (m.CardsActive) return m.CardFormation(cycle);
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

public enum HitSource
{
    Light, Heavy, Step, Flying, Ult, Net, Garden, Fault, Chain,
    Echo, Burn, Ring, Lotus, Counter
}
public static class HitSources
{
    public const int Count = 14;
    public static readonly string[] Names =
    {
        "普攻", "重击", "闪避", "飞剑", "绝技", "九霄雷剑", "焚天剑阵", "天雷地火", "雷电传导",
        "普攻残影", "灼烧", "火圈", "火莲", "折影反击"
    };
}
// A double crescent or an eight-sword fan counts as one completed cast.
internal sealed class Volley
{
    private int _remaining;
    private bool _hit;
    public Volley(int count) => _remaining = count;
    public void Finish(bool hit, BattleMeter meter, HitSource source)
    {
        _hit |= hit;
        if (--_remaining != 0) return;
        meter.Finished[(int)source]++;
        if (!_hit) meter.Misses[(int)source]++;
    }
}

public sealed class BattleMeter
{
    public readonly int[] Casts = new int[HitSources.Count], Kills = new int[HitSources.Count];
    public readonly float[] Damage = new float[HitSources.Count], AutoDamage = new float[HitSources.Count];
    public float Taken, Total;
    internal readonly float[] SingleCastPeaks = new float[HitSources.Count];
    public int Spawned;
    public readonly int[] Automatic = new int[HitSources.Count], Finished = new int[HitSources.Count], Misses = new int[HitSources.Count];
    public int LightMisses, Peak, Alive;
    public float HeavyReady, FlyingReady, LastFormation = -1, Interval, ClearTime;
    public int FormationGaps;
    public float FormationGapSum, FirstFormation = -1;
    public readonly int[] History = new int[16];
    public int Samples;
    public int PackSize;
    private readonly float[] _frames = new float[240], _sorted = new float[240];
    private int _frameIndex, _frameCount;
    public void RecordFrame(float ms)
    {
        _frames[_frameIndex] = ms;
        _frameIndex = (_frameIndex + 1) % _frames.Length;
        _frameCount = Math.Min(_frameCount + 1, _frames.Length);
    }

    public string FrameStats()
    {
        if (_frameCount < 100) return $"帧间隔采样 {_frameCount}/100";
        Array.Copy(_frames, _sorted, _frameCount);
        Array.Sort(_sorted, 0, _frameCount);
        return $"P95 {_sorted[(_frameCount * 95 - 1) / 100]:F1}   P99 {_sorted[(_frameCount * 99 - 1) / 100]:F1} ms";
    }

    public string Trend()
    {
        const string levels = "▁▂▃▄▅▆▇█";
        var line = new System.Text.StringBuilder();
        for (int i = Math.Max(0, Samples - History.Length); i < Samples; ++i)
            line.Append(levels[History[i % History.Length] * 7 / Math.Max(1, Peak)]);
        return line.ToString();
    }

    public void Cast(HitSource source, bool automatic)
    {
        Casts[(int)source]++;
        if (automatic) Automatic[(int)source]++;
    }

    public void Sample(CombatWorld world)
    {
        Alive = 0;
        foreach (var enemy in world.Enemies)
            if (!enemy.Dead) Alive++;
        Peak = Math.Max(Peak, Alive);
        if (world.ElapsedTime >= Samples)
            History[Samples++ % History.Length] = Alive;
        if (PackSize > 0 && ClearTime == 0 && world.KillCount == PackSize && Alive == 0)
            ClearTime = world.ElapsedTime;
    }

    public void Hit(HitSource source, float hp, float damage, bool automatic = false)
    {
        float effective = Math.Clamp(damage, 0f, Math.Max(0f, hp));
        Damage[(int)source] += effective;
        if (automatic) AutoDamage[(int)source] += effective;
        Total += effective;
        if (hp > 0 && damage >= hp) Kills[(int)source]++;
    }

    public float ChannelSum()
    {
        float sum = 0f;
        foreach (float value in Damage) sum += value;
        return sum;
    }
}

public sealed partial class CombatSimulation
{
    public bool Lab { get; }
    public bool Invincible, Slow;
    public bool Reinforcements = true;
    public BattleMeter Meter { get; private set; } = new();
    private readonly bool[,] _learned = new bool[4, 3];
    public int Insight { get; private set; }
    private int _cycle;
    private int? _pack;
    private int _trialSeed = 20261217;
    private void RestartTrial()
    {
        bool open = World.ManualOpen;
        bool waves = Reinforcements;
        PracticePack(_pack ?? -1, _trialSeed);
        Reinforcements = waves;
        if (waves) Meter.PackSize = 0;
        World.ManualOpen = open;
    }
    private float _cooldown, _reserveTime;
    private Random _fx = new(71);
    public Technique? Next => Formation.Resolve(World.Manual, _cycle);
    public float TechniqueCooldown => _cooldown;
    public CombatSimulation(bool lab = false) => Lab = lab;

    private void ResetPractice()
    {
        _trialSeed = 20261217;
        _pack = null;
        _fx = new Random(71);
        World.Rng = new Random(20261217);
        World.NextEnemyId = 1;
        World.AudioEvents.Clear();
        World.Form = null;
        _reserveTime = _cooldown = 0;
        _cycle = 0;
        Insight = 0;
        ResetGrowth();
        World.LightBufferTimer = World.HeavyBufferTimer = World.DashBufferTimer =
            World.FlyingBufferTimer = World.UltBufferTimer = 0f;
        Array.Clear(_learned);
        for (int i = 0; i < 4; ++i)
            _learned[i, (int)World.Manual.Primary((ActionSlot)i)] = true;
        Meter = new BattleMeter();
        Meter.Spawned = World.Enemies.Count;
    }

    public bool Learned(ActionSlot slot, SwordSchool school) => (uint)slot < 4 && (Lab || _learned[(int)slot, (int)school]);
    public void Select(ActionSlot slot, SwordSchool school)
    {
        if (!World.ManualOpen || World.Manual.CardsActive || (uint)slot >= 4) return;
        if (!Learned(slot, school))
        {
            if (GrowthActive || Insight == 0) return;
            Insight--;
            _learned[(int)slot, (int)school] = true;
        }
        int before = World.Manual.GetAll(slot).Count;
        World.Manual.ToggleSchool(slot, school, GrowthActive);
        if (Lab && World.Manual.GetAll(slot).Count != before) RestartTrial();
        World.EmitAudio("chime");
    }

    public void Cultivate(int option)
    {
        if (!World.ManualOpen || Lab || GrowthActive || Insight <= 0) return;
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

    public void PracticePack(int count, int seed = 20261217)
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
        if (count < 0) return; // Reuse the standard starting ring for a live trial.
        _trialSeed = seed;
        World.Rng = new Random(seed);
        _pack = count;
        Meter.PackSize = count;
        Reinforcements = false;
        World.Enemies.Clear();
        Meter.Spawned = 0;
        for (int i = 0; i < count; ++i)
        {
            float angle = i * 2.399963f;
            var pos = Vector2.FromAngle(angle) * (300f + (i % 8) * 42f);
            World.Enemies.Add(CreateEnemy(i % 10 == 0 ? EnemyKind.Brute : EnemyKind.Wisp, pos));
        }
        Meter.Peak = Meter.Alive = Meter.Spawned = count;
        World.ManualOpen = true;
    }

    // Lab-only layouts. Enemy stats stay on CreateEnemy; this only places them.
    public void SpawnLab(int kind, int count, int seed)
    {
        if (!Lab) return;
        PracticePack(0, seed);
        World.ManualOpen = false;
        float turn = (seed % 997) * 0.006302f;
        for (int i = 0; i < count; i++)
        {
            float angle = i * 2.399963f + turn;
            float radius = kind switch
            {
                0 => 150f + (i % 5) * 18f,
                1 => 520f + (i % 12) * 70f,
                6 => 360f + (i % 3) * 36f,
                7 => 180f + i * 26f,
                8 => 500f,
                _ => 260f + (i % 8) * 34f
            };
            if (kind == 6) angle = turn + i * (Mathf.Tau / Math.Max(1, count));
            Vector2 pos = Vector2.FromAngle(angle) * radius;
            if (kind == 7)
            {
                Vector2 axis = Vector2.FromAngle(turn);
                Vector2 side = new(-axis.Y, axis.X);
                pos = axis * (180f + i * 46f) + side * (((i % 3) - 1) * 38f);
            }
            EnemyKind enemyKind = kind switch
            {
                2 => EnemyKind.Brute,
                3 => (EnemyKind)(i % 3),
                9 => i % 5 == 0 ? EnemyKind.Brute : EnemyKind.Wisp,
                _ => i % 8 == 0 ? EnemyKind.Brute : EnemyKind.Wisp
            };
            if (kind == 6 || kind == 7 || kind == 8) enemyKind = EnemyKind.Wisp;
            var enemy = CreateEnemy(enemyKind, pos);
            enemy.StandOff = kind == 8;
            World.Enemies.Add(enemy);
        }
        if (kind == 5) SummonBossNow();
        Reinforcements = kind == 4;
        Meter.Spawned = World.Enemies.Count;
        Meter.Peak = Meter.Alive = World.Enemies.Count;
        Meter.PackSize = kind == 4 || kind == 5 ? 0 : World.Enemies.Count;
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

    // A manual fourth stroke never snaps through the hero to a closer bait.
    // Preserve the existing automatic scan for fatigue-free runs and legacy trials.
    internal EnemyState? FindDirectedFormationTarget(Vector2 origin, Vector2 aim)
    {
        if (aim.LengthSquared() < .001f) return null;
        const float reach = 580f;
        Vector2 forward = aim.Normalized();
        var preferred = origin + forward * 245f;
        EnemyState? target = null;
        float best = float.PositiveInfinity;
        foreach (var e in World.Enemies)
        {
            if (e.Dead || e.Hp <= 0f) continue;
            Vector2 offset = e.Pos - origin;
            float n = offset.LengthSquared();
            if (n > reach * reach || n < .01f || offset.Dot(forward) < .64f * Mathf.Sqrt(n)) continue;
            float score = e.Pos.DistanceSquaredTo(preferred);
            if (score < best) { best = score; target = e; }
        }
        return target;
    }

    private bool FinishCombo(bool automatic, bool awaitFollow)
    {
        var h = World.Hero;
        bool directed = World.Manual.CardsActive && !automatic;
        var target = directed ? FindDirectedFormationTarget(h.Pos, h.AimDir) : FindTarget(580f);
        if (target == null) return false;
        if (Next is Technique kind && World.Form == null && _cooldown <= 0f)
        {
            if (World.Manual.CardsActive || World.Manual.GetAll(ActionSlot.Flying).Count == 3) _cycle = (_cycle + 1) % 3;
            Vector2 dir = directed ? h.AimDir.Normalized() : (target.Pos - h.Pos).Normalized();
            if (dir == Vector2.Zero) dir = h.AimDir;
            var center = kind == Technique.Fault ? h.Pos + dir * (180f * h.RangeMult) : target.Pos;
            World.Form = new Formation(kind, h.Pos, center, dir, h, !directed);
            OnInkFormation(World.Form);
            Meter.Cast((HitSource)((int)HitSource.Net + (int)kind), !directed);
            if (Meter.FirstFormation < 0) Meter.FirstFormation = World.ElapsedTime;
            if (Meter.LastFormation >= 0)
            {
                float gap = World.ElapsedTime - Meter.LastFormation;
                Meter.Interval = gap;
                Meter.FormationGapSum += gap;
                Meter.FormationGaps++;
            }
            Meter.LastFormation = World.ElapsedTime;
            _cooldown = 3.6f;
            _reserveTime = 0;
            World.EmitAudio("array");
            AddCallout(h.Pos + Vector2.Up * 94, Formation.Name(kind), new Color(1f,.9f,.63f), 1.1f);
        }
        if (AutoHeavy && !SwordWindAutoProtected && World.Form == null && h.HeavyCooldown <= 0f)
        {
            if (awaitFollow) return true;
            ExecuteHeavySlash(true);
        }
        return false;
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
        int source = (int)HitSource.Net + (int)f.Kind;
        float damageBefore = Meter.Damage[source];
        if (f.Kind == Technique.Net)
        {
            if (f.Pulse == 0) { f.Pulse++; World.EmitAudio("net"); }
            if (previous > 0f)
            {
                foreach (var e in World.Enemies)
                {
                    float d = e.Pos.DistanceTo(f.Center);
                    if (e.Dead || d > previous + e.Radius || d < f.NetRadius - e.Radius || !f.Caught.Add(e.Id)) continue;
                    DamageEnemy(e, 88f * f.Damage, (f.Center - e.Pos).Normalized() * 165f, 0, Pure, false, false, HitSource.Net, f.Automatic);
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
                        garden ? Flame : Pure, false, false, garden ? HitSource.Garden : HitSource.Fault, f.Automatic);
                }
                f.Pulse++;
            }
        }
        // The meter counts only health actually removed (after wards and overkill),
        // so an interrupted cast still records the part that connected.
        f.EffectiveDamage += Meter.Damage[source] - damageBefore;
        Meter.SingleCastPeaks[source] = MathF.Max(Meter.SingleCastPeaks[source], f.EffectiveDamage);
        if (f.Age >= f.End) World.Form = null;
    }
}
