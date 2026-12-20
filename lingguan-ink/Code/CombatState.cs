using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

public enum SwordSchool
{
    ReturnEdge, // 回锋：剑影、追击、残影复刻
    Thunder,    // 鸣雷：连锁传导、雷印引爆、沿路布雷
    Lantern     // 燃灯：业火焚烧、火莲扩散、回血续航
}

public enum ActionSlot
{
    Light = 0,  // 普攻 (左键 / J)
    Heavy = 1,  // 重击 (右键 / K)
    Dash = 2,   // 闪避 (Space)
    Flying = 3, // 飞剑 (E)
    Ultimate = 4 // 绝技 (Q)
}

public enum EnemyKind
{
    Wisp,       // 墨煞小妖：快步聚群，1-2刀割草
    Charger,    // 血锋妖卒：红线预警后突刺
    Brute,      // 镇关魔傀：红圈预警重锤，高血精英
    Boss        // 关底首领 · 墨渊镇关将：多阶段红线/扇形/大环预警
}

public sealed partial class SwordManual
{
    // Each action slot can now stack MULTIPLE sword schools simultaneously!
    private readonly List<SwordSchool>[] _slots =
    {
        new() { SwordSchool.ReturnEdge }, // Light
        new() { SwordSchool.Lantern },    // Heavy
        new() { SwordSchool.Thunder },    // Dash
        new() { SwordSchool.ReturnEdge }, // Flying
        new() // Ultimate
    };

    public IReadOnlyList<SwordSchool> GetAll(ActionSlot slot) => _slots[(int)slot];

    public SwordSchool Primary(ActionSlot slot)
    {
        var list = _slots[(int)slot];
        return list.Count > 0 ? list[0] : SwordSchool.ReturnEdge;
    }

    public bool Has(ActionSlot slot, SwordSchool school) => _slots[(int)slot].Contains(school);

    internal void ClearSlot(ActionSlot slot) => _slots[(int)slot].Clear();

    public void SetSingle(ActionSlot slot, SwordSchool school)
    {
        if (CardsActive) return;
        var list = _slots[(int)slot];
        list.Clear();
        list.Add(school);
    }

    public bool AddSchool(ActionSlot slot, SwordSchool school)
    {
        if (CardsActive) return false;
        var list = _slots[(int)slot];
        if (list.Contains(school)) return false;
        list.Add(school);
        return true;
    }

    public void ToggleSchool(ActionSlot slot, SwordSchool school, bool allowEmpty = false)
    {
        if (CardsActive) return;
        var list = _slots[(int)slot];
        if (list.Contains(school))
        {
            if (allowEmpty || list.Count > 1) list.Remove(school);
        }
        else
        {
            list.Add(school);
        }
    }

    public string FormatSlotSchools(ActionSlot slot)
    {
        var list = _slots[(int)slot];
        if (list.Count == 0) return "素剑";
        string s = SchoolName(list[0]);
        for (int i = 1; i < list.Count; i++)
            s += "·" + SchoolName(list[i]);
        return s;
    }

    public static Color SchoolPrimary(SwordSchool s) => s switch
    {
        SwordSchool.ReturnEdge => new Color(0.55f, 0.95f, 0.92f, 1f), // 霜青玉色
        SwordSchool.Thunder => new Color(0.68f, 0.52f, 1.00f, 1f),    // 紫金鸣雷
        SwordSchool.Lantern => new Color(1.00f, 0.44f, 0.18f, 1f),    // 焚莲赤焰
        _ => Colors.White
    };

    public static Color SchoolCore(SwordSchool s) => s switch
    {
        SwordSchool.ReturnEdge => new Color(0.92f, 1.00f, 0.99f, 1f),
        SwordSchool.Thunder => new Color(0.96f, 0.90f, 1.00f, 1f),
        SwordSchool.Lantern => new Color(1.00f, 0.91f, 0.65f, 1f),
        _ => Colors.White
    };

    public static string SchoolName(SwordSchool s) => s switch
    {
        SwordSchool.ReturnEdge => "回锋",
        SwordSchool.Thunder => "鸣雷",
        SwordSchool.Lantern => "燃灯",
        _ => ""
    };

    public static string SlotName(ActionSlot slot) => slot switch
    {
        ActionSlot.Light => "普攻",
        ActionSlot.Heavy => "重击",
        ActionSlot.Dash => "闪避",
        ActionSlot.Flying => "飞剑",
        ActionSlot.Ultimate => "绝技",
        _ => ""
    };

    public static string EffectHint(ActionSlot slot, SwordSchool s) => (slot, s) switch
    {
        (ActionSlot.Light, SwordSchool.ReturnEdge) => "每斩召出霜青剑影延迟追劈",
        (ActionSlot.Light, SwordSchool.Thunder) => "命中向附近妖群弹射紫雷弧",
        (ActionSlot.Light, SwordSchool.Lantern) => "灼杀绽放火莲，换位贴莲回气血",
        (ActionSlot.Heavy, SwordSchool.ReturnEdge) => "劈出双道交叉回锋月牙剑气",
        (ActionSlot.Heavy, SwordSchool.Thunder) => "剑波沿途降下落雷并引爆雷印",
        (ActionSlot.Heavy, SwordSchool.Lantern) => "重劈烈焰巨弧，留下灼烧火径",
        (ActionSlot.Dash, SwordSchool.ReturnEdge) => "留白衣残影延迟挥斩（可引爆雷印！）",
        (ActionSlot.Dash, SwordSchool.Thunder) => "闪步沿途布下三枚鸣雷雷印",
        (ActionSlot.Dash, SwordSchool.Lantern) => "破围留赤焰火圈，焚敌并缓回气血",
        (ActionSlot.Flying, SwordSchool.ReturnEdge) => "八道青虹穿刺",
        (ActionSlot.Flying, SwordSchool.Thunder) => "飞剑命中触发链式落雷传导",
        (ActionSlot.Flying, SwordSchool.Lantern) => "飞剑爆裂为赤焰火莲范围清怪",
        _ => ""
    };
}

public sealed class RibbonChain
{
    public Vector2[] Points;
    public float SegmentLength;

    public RibbonChain(int count, float segLen, Vector2 origin)
    {
        Points = new Vector2[count];
        SegmentLength = segLen;
        for (int i = 0; i < count; i++)
            Points[i] = origin - new Vector2(i * segLen, 0);
    }

    public void Reset(Vector2 origin)
    {
        for (int i = 0; i < Points.Length; i++)
            Points[i] = origin - new Vector2(i * SegmentLength, 0);
    }

    public void Update(Vector2 anchor, Vector2 wind, float dt)
    {
        Points[0] = anchor;
        for (int i = 1; i < Points.Length; i++)
        {
            Vector2 p = Points[i] + wind * dt;
            Vector2 delta = p - Points[i - 1];
            float dist = delta.Length();
            if (dist > 0.001f)
                p = Points[i - 1] + delta * (SegmentLength / dist);
            else
                p = Points[i - 1] + new Vector2(-SegmentLength, 0);
            Points[i] = p;
        }
    }
}

public sealed class HeroState
{
    public Vector2 Pos = Vector2.Zero;
    public Vector2 Vel = Vector2.Zero;
    public Vector2 AimDir = Vector2.Right;
    public float FacingAngle = 0f;
    public float Hp = 120f;
    public float MaxHp = 120f;
    public float Intent = 55f;
    public float MaxIntent = 100f;

    // Roguelite run progression stats
    public int Level = 1;
    public float Xp = 0f;
    public float XpToNext = 28f;
    public float DamageMult = 1.0f;
    public float RangeMult = 1.0f;
    public float CooldownMult = 1.0f;
    public float MoveSpeedMult = 1.0f;
    public float CritChance = 0.16f;

    // 4-hit Warm-Snow-inspired golden cadence (0, 1, 2, 3)
    public int ComboStep = 0;
    public float ComboResetTimer = 0f;
    public float AttackCooldown = 0f;
    public float AttackAnimTimer = 0f;
    public float AttackAnimDuration = 0.23f;
    public int LastSwingSign = 1;
    public float CrouchOffset = 0f; // Running/swinging center-of-gravity drop

    public float HeavyCooldown = 0f;
    public float HeavyMaxCooldown = 2.2f;
    public float DashCooldown = 0f;
    public float DashMaxCooldown = 0.92f;
    public float DashTimer = 0f;
    public Vector2 DashDir = Vector2.Right;
    public float InvulnTimer = 0f;
    public float HurtFlashTimer = 0f;

    public float FlyingCooldown = 0f;
    public float FlyingMaxCooldown = 2.9f;

    public float UltActiveTimer = 0f;
    public float UltSpawnAccum = 0f;

    public float WalkPhase = 0f;
    public float FootstepTimer = 0f;
    public float Squash = 1f;
    public float BreathPhase = 0f;
    public float LungeTimer = 0f;
    public Vector2 LungeVel = Vector2.Zero;
    // 0–3 light cadence, 4 heavy. Read by the actor pose only.
    public int SwingKind;
    public SlashArcVfx? ActiveSwing;

    public RibbonChain RibbonA;
    public RibbonChain RibbonB;
    public RibbonChain Ponytail;

    public HeroState()
    {
        RibbonA = new RibbonChain(8, 8.5f, Vector2.Zero);
        RibbonB = new RibbonChain(7, 7.5f, Vector2.Zero);
        Ponytail = new RibbonChain(5, 6.2f, Vector2.Zero);
    }
}

public sealed class EnemyState
{
    public int Id;
    public EnemyKind Kind;
    public Vector2 Pos;
    public Vector2 Vel;
    public Vector2 KnockbackVel;
    public float Hp;
    public float MaxHp;
    public float Radius;
    public float Speed;
    public float HitFlashTimer;
    public float StaggerTimer;
    public float BurnTimer;
    public bool V12BurnAutomatic; // Provenance of the currently applied burn.
    public float BurnTickTimer;
    public bool ThunderMarked;
    public float WalkPhase;
    public float Squash = 1f;
    public float FacingX = 1f;
    // Presentation only. Never copied into Pos, so collision stays on the body.
    public float HitReact;
    public Vector2 HitDir = Vector2.Right;
    public float HitCut;
    public Vector2 HitOffset;

    // Presentation of the authored Boss guard. Collision uses the committed JourneyStrike.
    public Vector2 SealAim;
    public float SealLoad, SealRelease;

    // Attack telegraph & execution
    public float AttackCooldown;
    public float TelegraphTimer;
    public float TelegraphDuration;
    public Vector2 TelegraphTarget;
    public int BossPattern; // 0 = Charge, 1 = Slam Ring, 2 = Triple Fan Waves
    public int V12VolleyCount; // Previewed lane count for this committed windup.
    public float ChargeTimer;
    public Vector2 ChargeDir;
    public float RejoinHold;
    public bool Dead;
    // Lab fixture only. Official spawns leave this false.
    public bool StandOff;
}

internal enum V12Hazard { Unclassified, CrowdContact, Charge, GroundSlam, Volley, Archer }

public sealed class EnemyWaveShot
{
    internal V12Hazard Hazard;
    public Vector2 Pos;
    public Vector2 Dir;
    public float Speed;
    public float Radius;
    public float Age;
    public float Duration;
    public float Damage;
}

public sealed class DissolvingCorpse
{
    public EnemyKind Kind;
    public Vector2 Pos;
    public float Radius;
    public float FacingX;
    public float Age;
    public float Duration;
    public Vector2 KnockDir;
    public bool Burned;
    public Color RimColor;
}

public sealed class HitFlashVfx
{
    public bool AutoFlight;
    public Vector2 Pos;
    public float Angle;
    public float Size;
    public float Age;
    public float Duration;
    public Color Tint;
    public bool IsCrit;
}

public sealed class DamageNumber
{
    public Vector2 Pos;
    public Vector2 Vel;
    public string Text = "";
    public Color Color;
    public float Age;
    public float Duration;
    public float Scale;
    public bool IsCrit;
    public bool Meaty;
    public bool Mergeable;
    public int EnemyId;
    public int Amount;
    public HitSource Source;
}

public sealed class XpOrb
{
    public Vector2 Pos;
    public Vector2 Vel;
    public float Value;
    public float Age;
    public bool Magnetized;
}

public sealed class SlashArcVfx
{
    public Vector2 Pos;
    public float CenterAngle;
    public float ArcSpan;
    public float Radius;
    public float Thickness;
    public int SwingSign;
    public SwordSchool School;
    public float Age;
    public float Duration;
    public bool IsHeavy;
    public bool IsShadow;
    public bool IsBasicSlash;
    public bool IsSwordCatch;

    // Hold the contact pose for the creation tick, including hitstop.
    public float HeadProgress => Mathf.Lerp(0.5f, 1f,
        Mathf.Clamp((Age - 1f / 60f) / Duration * 2.6f, 0f, 1f));
    public float HeadOffset => (HeadProgress - 0.5f) * ArcSpan * SwingSign;
}

public sealed class WaveProjectile
{
    internal Volley Volley = null!;
    public Vector2 Pos;
    public Vector2 Dir;
    public float Speed;
    public float Radius;
    public float Damage;
    public float Age;
    public float Duration;
    public SwordSchool School;
    public bool HasThunder;
    public bool HasLantern;
    public bool Automatic;
    public float TrailSpawnTimer;
    public HashSet<int> HitIds = new();
}

public sealed class FlyingSwordState
{
    internal Volley Volley = null!;
    internal bool AimLocked;
    public Vector2 Pos;
    public Vector2 Vel;
    public float Angle;
    public float Age;
    public float Duration;
    public float Damage;
    public int PiercesLeft;
    public SwordSchool School;
    public bool HasThunder;
    public bool HasLantern;
    public bool Automatic;
    public Vector2[] Trail = new Vector2[7];
    public HashSet<int> HitIds = new();
}

public sealed class ThunderMineState
{
    public bool Automatic;
    public Vector2 Pos;
    public float Age;
    public float Duration;
    public float Radius;
    public float Damage;
    public bool Detonated;
}

public sealed class LightningBoltVfx
{
    public Vector2[] Points = Array.Empty<Vector2>();
    public float Age;
    public float Duration;
    public float Width;
    public Color Tint;
}

public sealed class FireRingState
{
    public bool Automatic;
    public Vector2 Pos;
    public float Radius;
    public float Age;
    public float Duration;
    public float TickTimer;
    public float DamagePerTick;
    public bool HealHeroInside;
}

public sealed class ShadowEchoState
{
    public bool Automatic;
    public Vector2 Pos;
    public float FacingAngle;
    public float Age;
    public float TriggerTime;
    public float Duration;
    public bool Triggered;
    public bool HasThunder;
    public bool HasLantern;
}

public sealed class DashAfterimage
{
    public Vector2 Pos;
    public float FacingAngle;
    public float Age;
    public float Duration;
    public Vector2[] RibbonSnapshot = Array.Empty<Vector2>();
    public Color Tint;
}

public sealed class UltSwordDrop
{
    public bool Automatic;
    public Vector2 TargetPos;
    public float Age;
    public float FallTime;
    public float LingerTime;
    public bool Impacted;
    public float Tilt;
    public SwordSchool School;
    public IReadOnlyList<SwordSchool>? AppliedSchools;
}

public sealed class InkParticle
{
    public Vector2 Pos;
    public Vector2 Vel;
    public float Size;
    public float Age;
    public float Duration;
    public Color Color;
    public bool Additive;
    public bool Elongated;
}

public sealed class InkStain
{
    public Vector2 Pos;
    public float Radius;
    public float Angle;
    public float Age;
    public float MaxAge;
    public Color Color;
    public int Seed;
}

public sealed class ShockRingVfx
{
    public bool Lotus;
    public Vector2 Pos;
    public float StartRadius;
    public float EndRadius;
    public float Age;
    public float Duration;
    public Color Color;
    public float Width;
    public float ArcCenter;
    public float ArcSpan;
}

public sealed class FloatingCallout
{
    public Vector2 Pos;
    public Vector2 Vel;
    public string Text = "";
    public Color Color;
    public float Age;
    public float Duration;
    public float Scale = 1f;
}

public sealed class CombatWorld
{
    public HeroState Hero { get; } = new();
    public SwordManual Manual { get; } = new();

    public List<EnemyState> Enemies { get; } = new(256);
    public List<EnemyWaveShot> EnemyShots { get; } = new(32);
    public List<DissolvingCorpse> Corpses { get; } = new(64);
    public List<HitFlashVfx> HitFlashes { get; } = new(96);
    public List<DamageNumber> DamageNumbers { get; } = new(128);
    public List<XpOrb> XpOrbs { get; } = new(160);
    public List<SlashArcVfx> Slashes { get; } = new(64);
    public List<WaveProjectile> Waves { get; } = new(32);
    public List<FlyingSwordState> FlyingSwords { get; } = new(64);
    public List<ThunderMineState> ThunderMines { get; } = new(32);
    public List<LightningBoltVfx> LightningBolts { get; } = new(64);
    public List<FireRingState> FireRings { get; } = new(32);
    public List<ShadowEchoState> ShadowEchoes { get; } = new(16);
    public List<DashAfterimage> Afterimages { get; } = new(32);
    public List<UltSwordDrop> UltDrops { get; } = new(64);
    public List<InkParticle> Particles { get; } = new(512);
    public List<InkStain> Stains { get; } = new(160);
    public List<ShockRingVfx> ShockRings { get; } = new(48);
    public List<FloatingCallout> Callouts { get; } = new(64);

    public Formation? Form;
    public CounterTrace Counter { get; } = new();

    // Boss tracking
    public EnemyState? ActiveBoss;
    public bool BossSpawned;
    public bool Victory;
    public int KillsToBoss = 60;

    public float ElapsedTime;
    public float HitstopTimer;
    public float ShakeTrauma;
    public Vector2 ShakeDirBias;
    public Vector2 ShakeOffset;
    public Vector2 CameraPos;
    public int KillCount;
    public int ComboKills;
    public float ComboKillTimer;
    public float SpawnTimer;
    public float SurgePhase;
    public int NextEnemyId = 1;
    public bool ManualOpen;
    public bool LowVfx;
    public bool ShowNumbers = true;
    public bool DetailedNumbers;
    public void CycleNumbers()
    {
        if (!ShowNumbers) ShowNumbers = true;
        else if (!DetailedNumbers) DetailedNumbers = true;
        else { ShowNumbers = false; DetailedNumbers = false; }
    }
    public bool ReduceShake;
    public bool GameOver;
    public Random Rng { get; internal set; } = new(20261217);

    // Input buffer flags
    public float LightBufferTimer;
    public float HeavyBufferTimer;
    public float DashBufferTimer;
    public float FlyingBufferTimer;
    public float UltBufferTimer;

    public Queue<string> AudioEvents { get; } = new();

    public void EmitAudio(string cue)
    {
        const int capacity = 28;
        if (AudioEvents.Count < capacity) { AudioEvents.Enqueue(cue); return; }
        if (cue != "kill_heavy" || AudioEvents.Contains(cue)) return;

        // Preserve one crowd-finisher beat. Only a duplicate thunder/XP cue already
        // in this drain may yield; keep the first sound and all other cues in order.
        int seen = 0, replace = -1, index = 0;
        foreach (string queued in AudioEvents)
        {
            int bit = queued == "thunder" ? 1 : queued == "xp" ? 2 : 0;
            if ((seen & bit) != 0) replace = index;
            seen |= bit;
            index++;
        }
        if (replace < 0) return;
        for (int i = 0; i < capacity; i++)
        {
            string queued = AudioEvents.Dequeue();
            if (i != replace) AudioEvents.Enqueue(queued);
        }
        AudioEvents.Enqueue(cue);
    }
}
