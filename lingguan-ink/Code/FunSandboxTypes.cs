using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

public enum FunStyle
{
    Torrent = 0, // 36剑方向洪流
    Thunder = 1, // 暴走连锁雷
    Inferno = 2, // 燎原火海+引爆
    Frost = 3,   // 玄冰冻雕+一刀全碎
    Cleaver = 4  // 断岳霸体大剑气
}

internal readonly record struct FunStyleInfo(
    FunStyle Style,
    string Name,
    string Tag,
    Color Primary,
    Color Glow,
    string LmbDesc,
    string RmbDesc,
    string EDesc,
    string QDesc);

internal readonly record struct FunUpgradeCard(
    string Id,
    string Title,
    string Badge,
    string Desc,
    Color Accent,
    FunStyle? SwitchTo = null);

internal sealed class FunEnemy
{
    public int Id;
    public EnemyKind Kind;
    public Vector2 Pos;
    public Vector2 Vel;
    public Vector2 KnockVel;
    public float Radius;
    public float Hp;
    public float MaxHp;
    public float Speed;
    public float FacingX = 1f;
    public float WalkPhase;
    public float HitFlash;
    public float HitReact;
    public Vector2 HitDir = Vector2.Right;
    public float BurnTimer;
    public float BurnTick;
    public float ThunderTimer;
    public float Chill;        // 0..1 -> >=1 freezes!
    public float FreezeTimer;  // >0 => ice statue!
    public float Stagger;
    public float Telegraph;
    public float TelegraphDur;
    public float ChargeTimer;
    public Vector2 ChargeDir;
    public bool Dead;
    public bool Elite;
}

internal sealed class FunSword
{
    public Vector2 Pos;
    public Vector2 PrevPos;
    public Vector2 Dir;
    public float Speed;
    public float DistLeft;
    public float Power;
    public float Scale;
    public bool Returning;
    public bool Recalled;
    public Color Tint;
    public float Life;
    public readonly HashSet<int> HitIds = new();
}

internal sealed class FunCrescentWave
{
    public Vector2 Pos;
    public Vector2 Dir;
    public float Speed;
    public float Radius;
    public float HalfSpan;
    public float Power;
    public float Life;
    public float MaxLife;
    public Color Tint;
    public bool IsIceShard;
    public readonly HashSet<int> HitIds = new();
}

internal sealed class FunFirePool
{
    public Vector2 Pos;
    public float Radius;
    public float Life;
    public float MaxLife;
    public float TickTimer;
    public float Power;
    public bool PullsEnemies;
}

internal sealed class FunSlashVfx
{
    public Vector2 Pos;
    public float Angle;
    public float Radius;
    public float Span;
    public float Thickness;
    public float Age;
    public float Duration;
    public Color Color;
    public Color Core;
    public int Sign;
}

internal sealed class FunBoltVfx
{
    public Vector2 From;
    public Vector2 To;
    public float Age;
    public float Duration;
    public float Width;
    public Color Color;
    public int Seed;
}

internal sealed class FunRingVfx
{
    public Vector2 Pos;
    public float StartR;
    public float MaxR;
    public float Age;
    public float Duration;
    public float Width;
    public Color Color;
    public bool Filled;
}

internal sealed class FunPillarVfx
{
    public Vector2 Pos;
    public float Width;
    public float Height;
    public float Age;
    public float Duration;
    public Color Color;
}

internal sealed class FunParticle
{
    public Vector2 Pos;
    public Vector2 Vel;
    public float Size;
    public float Age;
    public float Duration;
    public Color Color;
    public bool Glow;
    public bool Shard;
    public float Angle;
}

internal sealed class FunCorpse
{
    public EnemyKind Kind;
    public Vector2 Pos;
    public float Radius;
    public Vector2 KnockDir;
    public bool Burned;
    public float Age;
    public float Duration;
    public Color RimColor;
}

internal sealed class FunOrb
{
    public Vector2 Pos;
    public Vector2 Vel;
    public float Value;
    public bool Big;
    public bool Heal;
    public bool Magnetized;
    public float Age;
}

internal sealed class FunFloatText
{
    public Vector2 Pos;
    public Vector2 Vel;
    public string Text = "";
    public Color Color;
    public float Age;
    public float Duration;
    public float Scale;
    public bool Big;
}

internal sealed class FunAfterimage
{
    public Vector2 Pos;
    public float Age;
    public float Duration;
    public Color Tint;
}

internal sealed class FunSkySword
{
    public Vector2 Target;
    public float Delay;
    public float Fall;
    public float Duration;
    public float Radius;
    public float Power;
    public float Scale;
    public bool Finale;
    public bool Impacted;
    public Color Color;
}
