using System;
using Godot;

namespace LingguanInk.NodeGame;

public enum EnemyAttackKind
{
    BladeSlash = 0,
    MageSpread = 1,
    BomberDetonate = 2,
    EliteSlash = 3,
    EliteFan = 4,
    BossSlam = 5,
    BossSpiral = 6,
    BossRush = 7,
    BossEncircle = 8
}

public partial class EnemyActor : Node2D
{
    private readonly record struct Stats(string Anim, float Scale, float Radius, float Hp, float Speed, float Poise, float FirstAttack);

    // The recovered v13 frames are 160px tall, except for the 320px boss.
    private float FeetOffset => Archetype == EnemyArchetype.Boss ? 144f : 72f;
    private const float SpawnDuration = 0.55f;

    private static readonly Stats[] Table =
    [
        new("blade", 0.40f, 18f, 38f, 168f, 0f, 0.5f),
        new("mage", 0.41f, 18f, 34f, 128f, 0f, 1.2f),
        new("charger", 0.50f, 26f, 110f, 150f, 2f, 1.2f),
        new("bomber", 0.36f, 19f, 30f, 176f, 0f, 0.4f),
        new("elite", 0.62f, 34f, 620f, 135f, 4f, 1.4f),
        new("boss", 0.92f, 54f, 19000f, 140f, 99f, 1.8f),
    ];

    public int EnemyId { get; private set; }
    public EnemyArchetype Archetype { get; private set; }
    public bool Active { get; private set; }
    public float Hp { get; private set; }
    public float MaxHp { get; private set; }
    public float Radius { get; private set; } = 22f;
    public float MoveSpeed { get; private set; } = 148f;
    public float Poise { get; private set; }

    public float BurnTimer { get; set; }
    public float BurnTick { get; set; }
    public float ThunderTimer { get; set; }
    public float Chill { get; set; }
    public float FreezeTimer { get; set; }
    /// <summary>Opened up by the player's E: takes more damage while it lasts.</summary>
    public const float ExposureBonus = 0.30f;
    public const float ExposureDuration = 2.5f;
    public float ExposedTimer { get; set; }
    public float StaggerTimer { get; set; }
    public Vector2 KnockVel { get; set; }

    // Move -> Windup (telegraph) -> Active/Charge -> Recovery (vulnerable)
    public float ActionCd { get; set; }
    public float TelegraphTimer { get; set; }
    public float TelegraphDuration { get; set; }
    public float AttackAnimTimer { get; set; }
    public float RecoveryTimer { get; set; }
    public float ChargeTimer { get; set; }
    public int ChargeThreatId { get; set; }
    public Vector2 ActionDir { get; set; } = Vector2.Right;
    public Vector2 SlamPos { get; set; }
    public float SlamRadius { get; set; }
    /// <summary>Set for soldiers that walk in as a closing ring instead of flanking on their own.</summary>
    public bool Marching { get; set; }
    /// <summary>Windups get shorter at higher difficulty tiers.</summary>
    public static float WindupScale { get; set; } = 1f;

    private int _patternStep;
    private int _rushesLeft;
    private float _spawnTimer;
    private EnemyAttackKind _pendingAttack;
    private Vector2 _pos;

    public bool IsSpawning => _spawnTimer > 0f;
    public bool IsTelegraphing => TelegraphTimer > 0f;
    public bool IsCharging => ChargeTimer > 0f;
    public bool IsMinion => Archetype != EnemyArchetype.Elite && Archetype != EnemyArchetype.Boss;
    public bool IsVulnerable => RecoveryTimer > 0f && (Archetype is EnemyArchetype.IronCharger or EnemyArchetype.Boss or EnemyArchetype.Elite);
    public EnemyAttackKind PendingAttack => _pendingAttack;
    /// <summary>1 above 70% health, 2 above 35%, then 3.</summary>
    public int BossPhase => Hp > MaxHp * 0.70f ? 1 : Hp > MaxHp * 0.35f ? 2 : 3;

    // Positions are read thousands of times per frame; keep them on the C# side.
    public new Vector2 GlobalPosition
    {
        get => _pos;
        set { _pos = value; base.GlobalPosition = value; }
    }

    private AnimatedSprite2D _body = null!;
    private Sprite2D _shadow = null!;
    private Sprite2D _dangerRing = null!, _dangerLine = null!, _dangerSector = null!;
    private ProgressBar _hpBar = null!;
    private CpuParticles2D _hitParticles = null!;
    private ShaderMaterial _mat = null!;

    private Stats _stats = Table[0];
    private float _hitFlash;
    private float _stride;
    private bool _lastFrozen, _lastBurn, _lastThunder;

    public override void _Ready()
    {
        _body = GetNode<AnimatedSprite2D>("Body");
        _shadow = GetNode<Sprite2D>("Shadow");
        _dangerRing = GetNode<Sprite2D>("DangerRing");
        _dangerLine = GetNode<Sprite2D>("DangerLine");
        _dangerSector = GetNode<Sprite2D>("DangerSector");
        _hpBar = GetNode<ProgressBar>("HpBar");
        _hitParticles = GetNode<CpuParticles2D>("HitParticles");

        _mat = (ShaderMaterial)_body.Material.Duplicate();
        _body.Material = _mat;
        Deactivate();
    }

    public void Activate(int id, EnemyArchetype kind, Vector2 pos, float hpMult)
    {
        EnemyId = id;
        Archetype = kind;
        Active = true;
        Visible = true;
        GlobalPosition = pos;
        KnockVel = Vector2.Zero;
        BurnTimer = BurnTick = ThunderTimer = Chill = FreezeTimer = StaggerTimer = ExposedTimer = 0f;
        TelegraphTimer = TelegraphDuration = AttackAnimTimer = RecoveryTimer = ChargeTimer = 0f;
        _patternStep = 0;
        _rushesLeft = 0;
        _hitFlash = 0f;
        _stride = id * 0.7f;
        _spawnTimer = SpawnDuration;
        _lastFrozen = _lastBurn = _lastThunder = false;
        Marching = false;
        HideTelegraphs();

        _stats = Table[(int)kind];
        Radius = _stats.Radius;
        MaxHp = Hp = _stats.Hp * hpMult;
        MoveSpeed = _stats.Speed;
        Poise = _stats.Poise;
        ActionCd = _stats.FirstAttack;

        _body.Scale = Vector2.One * _stats.Scale;
        _body.Position = new Vector2(0f, 5f - FeetOffset * _stats.Scale);
        _body.Rotation = 0f;
        _body.Modulate = new Color(1f, 1f, 1f, 0f);
        _body.SpeedScale = 1f;
        _body.Play($"{_stats.Anim}_walk");
        _shadow.Scale = new Vector2(Radius / 26f, Radius / 44f);
        _hpBar.Visible = kind == EnemyArchetype.Elite;
        _hpBar.MaxValue = MaxHp;
        _hpBar.Value = Hp;
        _hpBar.Position = new Vector2(-_hpBar.Size.X * 0.5f, -155f * _stats.Scale);

        _mat.SetShaderParameter("hit_flash", 0f);
        _mat.SetShaderParameter("freeze_amount", 0f);
        _mat.SetShaderParameter("burn_amount", 0f);
        _mat.SetShaderParameter("thunder_amount", 0f);
        ResetPhysicsInterpolation();
    }

    public void Deactivate()
    {
        Active = false;
        Visible = false;
        HideTelegraphs();
        GlobalPosition = new Vector2(-99999f, -99999f);
    }

    public void HideTelegraphs()
    {
        _dangerRing.Visible = _dangerLine.Visible = _dangerSector.Visible = false;
    }

    public bool TryInterrupt(float poiseDmg)
    {
        if (!Active || TelegraphTimer <= 0f || poiseDmg < Poise) return false;
        TelegraphTimer = 0f;
        HideTelegraphs();
        StaggerTimer = MathF.Max(StaggerTimer, 0.35f);
        RecoveryTimer = MathF.Max(RecoveryTimer, Archetype == EnemyArchetype.IronCharger ? 0.9f : 0.30f);
        return true;
    }

    /// <returns>True when the hit killed.</returns>
    public bool ApplyHit(float dmg, Vector2 dir, float knock, Color fxCol, float poiseDmg, out bool interrupted)
    {
        interrupted = false;
        if (!Active) return false;
        Hp -= dmg * (IsVulnerable ? 1.35f : 1f) * (ExposedTimer > 0f ? 1f + ExposureBonus : 1f);
        _hitFlash = 1f;
        _mat.SetShaderParameter("hit_flash", 1f);

        if (TelegraphTimer > 0f && Archetype != EnemyArchetype.LanternBomber && Archetype != EnemyArchetype.Boss)
            interrupted = TryInterrupt(poiseDmg);

        float knockTaken = Archetype switch
        {
            EnemyArchetype.Boss => 0f,
            EnemyArchetype.Elite => 0.12f,
            EnemyArchetype.IronCharger => ChargeTimer > 0f ? 0f : 0.35f,
            _ => Marching ? 0.55f : 0.8f
        };
        if (dir.LengthSquared() > .001f) KnockVel = (KnockVel + dir.Normalized() * (knock * knockTaken)).LimitLength(520f);
        if (Archetype != EnemyArchetype.Boss)
            StaggerTimer = MathF.Max(StaggerTimer, Archetype == EnemyArchetype.Elite ? 0.03f : 0.09f);

        if (_hpBar.Visible) _hpBar.Value = MathF.Max(0f, Hp);
        _hitParticles.Color = fxCol;
        _hitParticles.Restart();
        return Hp <= 0f;
    }

    // Set once per run by ArenaGame. Every frost source uses the same rule,
    // and pooled enemies cannot retain a modifier from the previous run.
    public static float FreezeDurationMult = 1f;

    public bool ApplyFrost(float amount)
    {
        if (!Active) return false;
        // Freezing the boss would skip its whole fight, so frost only slows it.
        if (Archetype == EnemyArchetype.Boss) { Chill = MathF.Min(0.9f, Chill + amount * 0.2f); return false; }
        Chill += amount;
        if (Chill < 1f) return false;
        Chill = 1f;
        float duration = (Archetype == EnemyArchetype.Elite ? 1.2f : 3.0f) * FreezeDurationMult;
        FreezeTimer = MathF.Max(FreezeTimer, duration);
        if (Archetype == EnemyArchetype.IronCharger) { ChargeTimer = TelegraphTimer = 0f; HideTelegraphs(); }
        return true;
    }

    public void StepEnemy(float dt, Vector2 heroPos, Vector2 heroVel, Func<int> nextThreatId,
        Func<EnemyActor, bool> mayAttack, Action<EnemyActor, EnemyAttackKind, Vector2, Vector2, float> onAttack)
    {
        if (!Active) return;

        if (_spawnTimer > 0f)
        {
            // Rises out of a pool of ink: cannot hurt or act yet, so nothing ever pops in on top of the player.
            _spawnTimer = MathF.Max(0f, _spawnTimer - dt);
            float u = 1f - _spawnTimer / SpawnDuration;
            _body.Modulate = new Color(u, u, u, MathF.Min(1f, u * 1.4f));
            _shadow.Scale = new Vector2(Radius / 26f, Radius / 44f) * (2.2f - 1.2f * u);
            return;
        }

        if (_hitFlash > 0f)
        {
            _hitFlash = MathF.Max(0f, _hitFlash - dt * 9f);
            _mat.SetShaderParameter("hit_flash", _hitFlash);
        }
        if (ExposedTimer > 0f) ExposedTimer = MathF.Max(0f, ExposedTimer - dt);
        if (ThunderTimer > 0f) ThunderTimer = MathF.Max(0f, ThunderTimer - dt);
        if (StaggerTimer > 0f) StaggerTimer = MathF.Max(0f, StaggerTimer - dt);
        if (Archetype == EnemyArchetype.Boss && Chill > 0f) Chill = MathF.Max(0f, Chill - dt * 0.4f);
        UpdateStatusLook();

        if (KnockVel.LengthSquared() > 12f)
        {
            GlobalPosition += KnockVel * dt;
            KnockVel = KnockVel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 11f));
        }

        if (FreezeTimer > 0f)
        {
            FreezeTimer = MathF.Max(0f, FreezeTimer - dt);
            if (FreezeTimer <= 0f) Chill = 0f;
            _body.Pause();
            return;
        }

        Vector2 toHero = heroPos - _pos;
        float dist = toHero.Length();
        Vector2 dir = dist > .1f ? toHero / dist : Vector2.Right;

        if (AttackAnimTimer > 0f)
        {
            AttackAnimTimer = MathF.Max(0f, AttackAnimTimer - dt);
            SetAnim("atk");
            return;
        }
        if (RecoveryTimer > 0f)
        {
            RecoveryTimer = MathF.Max(0f, RecoveryTimer - dt);
            _body.Modulate = IsVulnerable ? new Color(1.35f, 1.12f, .70f) : Colors.White;
            _body.Pause();
            return;
        }
        _body.Modulate = ExposedTimer > 0f ? new Color(1.30f, 1.06f, .72f) : Colors.White;

        if (ChargeTimer > 0f)
        {
            ChargeTimer -= dt;
            GlobalPosition += ActionDir * ((Archetype == EnemyArchetype.Boss ? 680f : 540f) * dt);
            SetAnim("atk");
            _body.FlipH = ActionDir.X < 0f;
            if (ChargeTimer <= 0f)
            {
                if (_rushesLeft-- > 0) StartTelegraph(EnemyAttackKind.BossRush, 0.42f, dir, _pos, 400f);
                else RecoveryTimer = Archetype == EnemyArchetype.Boss ? 1.1f : 0.95f;
            }
            return;
        }

        if (TelegraphTimer > 0f)
        {
            TelegraphTimer -= dt;
            SetAnim("windup");
            UpdateTelegraphVisuals(1f - MathF.Max(0f, TelegraphTimer) / MathF.Max(.01f, TelegraphDuration));
            if (TelegraphTimer <= 0f)
            {
                HideTelegraphs();
                ExecutePendingAttack(nextThreatId, onAttack);
            }
            return;
        }

        if (MathF.Abs(dir.X) > .1f) _body.FlipH = dir.X < 0f;
        ActionCd -= dt;
        bool ready = ActionCd <= 0f;

        switch (Archetype)
        {
            case EnemyArchetype.BladeSoldier:
                if (ready && dist <= 88f && mayAttack(this))
                {
                    StartTelegraph(EnemyAttackKind.BladeSlash, 0.48f, dir, _pos, 104f);
                    ActionCd = 1.7f;
                    return;
                }
                if (Marching) { if (dist < 120f) Marching = false; Walk(dt, dir, 0.62f); }
                else if (dist > 62f) Walk(dt, (FlankPoint(heroPos, heroVel, dist) - _pos).Normalized(), 1f);
                else Walk(dt, dir, 0.25f);
                break;

            case EnemyArchetype.TalismanMage:
                if (ready && dist <= 460f && mayAttack(this))
                {
                    StartTelegraph(EnemyAttackKind.MageSpread, 0.7f, dir, _pos, 46f);
                    ActionCd = 3.2f;
                    return;
                }
                if (dist < 210f) Walk(dt, -dir, 0.88f);
                else if (dist > 360f) Walk(dt, dir, 1f);
                else Walk(dt, dir.Orthogonal() * (EnemyId % 2 == 0 ? 1f : -1f), 0.55f);
                break;

            case EnemyArchetype.IronCharger:
                if (ready && dist <= 330f && mayAttack(this))
                {
                    StartTelegraph(EnemyAttackKind.BossRush, 0.72f, dir, _pos, 320f);
                    ActionCd = 3.6f;
                    return;
                }
                Walk(dt, dir, 1f);
                break;

            case EnemyArchetype.LanternBomber:
                if (dist <= 100f)
                {
                    StartTelegraph(EnemyAttackKind.BomberDetonate, 0.8f, dir, _pos, 124f);
                    return;
                }
                Walk(dt, dir, 1f);
                break;

            case EnemyArchetype.Elite:
                if (ready && dist <= 400f)
                {
                    bool slash = dist < 155f || (_patternStep++ % 2 == 0 && dist < 210f);
                    if (slash) StartTelegraph(EnemyAttackKind.EliteSlash, 0.58f, dir, _pos, 160f);
                    else StartTelegraph(EnemyAttackKind.EliteFan, 0.65f, dir, _pos, 70f);
                    ActionCd = 1.9f;
                    return;
                }
                Walk(dt, dir, 1f);
                break;

            case EnemyArchetype.Boss:
                if (ready && dist <= 620f) { StartBossMove(dir, heroPos); return; }
                Walk(dt, dir, BossPhase == 3 ? 1.35f : BossPhase == 2 ? 1.15f : 1f);
                break;
        }
    }

    private void StartBossMove(Vector2 dir, Vector2 heroPos)
    {
        int phase = BossPhase;
        float quick = phase == 3 ? 0.80f : phase == 2 ? 0.90f : 1f;
        int step = _patternStep++ % (phase == 1 ? 3 : 4);
        switch (step)
        {
            case 0: StartTelegraph(EnemyAttackKind.BossSlam, 0.95f * quick, dir, heroPos, 178f); break;
            case 1: StartTelegraph(EnemyAttackKind.BossSpiral, 0.75f * quick, dir, _pos, 110f); break;
            case 2:
                _rushesLeft = phase - 1;
                StartTelegraph(EnemyAttackKind.BossRush, 0.68f * quick, dir, _pos, 400f);
                break;
            default: StartTelegraph(EnemyAttackKind.BossEncircle, 0.7f, dir, _pos, 130f); break;
        }
        ActionCd = phase == 3 ? 1.0f : phase == 2 ? 1.4f : 1.9f;
    }

    /// <summary>Soldiers spread around the player and lead her movement, so running in a straight line gets cut off.</summary>
    private Vector2 FlankPoint(Vector2 heroPos, Vector2 heroVel, float dist)
    {
        Vector2 target = heroPos + heroVel * ((EnemyId % 3) * 0.28f);
        float bearing = (_pos - target).Angle();
        float spread = (EnemyId % 5 - 2) * 0.62f * Mathf.Clamp(dist / 260f, 0.25f, 1f);
        return target + Vector2.FromAngle(bearing + spread) * 52f;
    }

    private void UpdateStatusLook()
    {
        bool frozen = FreezeTimer > 0f, burning = BurnTimer > 0f, thunder = ThunderTimer > 0f;
        if (frozen != _lastFrozen) { _lastFrozen = frozen; _mat.SetShaderParameter("freeze_amount", frozen ? 1f : 0f); }
        if (burning != _lastBurn) { _lastBurn = burning; _mat.SetShaderParameter("burn_amount", burning ? 1f : 0f); }
        if (thunder != _lastThunder) { _lastThunder = thunder; _mat.SetShaderParameter("thunder_amount", thunder ? 1f : 0f); }
    }

    private void Walk(float dt, Vector2 moveDir, float mult)
    {
        if (StaggerTimer > 0f) return;
        float spd = MoveSpeed * mult * (Chill > .15f ? 0.65f : 1f);
        GlobalPosition += moveDir * (spd * dt);
        SetAnim("walk");
        // Two painted walk poses carry the step; a small roll keeps the gait from looking like sliding.
        _stride += dt * (spd / 15f);
        _body.Rotation = MathF.Sin(_stride) * (Archetype == EnemyArchetype.Boss ? 0.02f : 0.045f);
        _body.Position = new Vector2(0f, 5f - FeetOffset * _stats.Scale - MathF.Abs(MathF.Cos(_stride)) * 3f);
        _shadow.Scale = new Vector2(Radius / 26f, Radius / 44f);
    }

    private void StartTelegraph(EnemyAttackKind kind, float dur, Vector2 dir, Vector2 targetPos, float radius)
    {
        _pendingAttack = kind;
        TelegraphTimer = TelegraphDuration = dur * WindupScale;
        ActionDir = dir.LengthSquared() > .001f ? dir.Normalized() : Vector2.Right;
        SlamPos = targetPos;
        SlamRadius = radius;
        _body.Rotation = 0f;
        _body.FlipH = ActionDir.X < 0f;
        UpdateTelegraphVisuals(0f);
    }

    // The painted zone is the real hit area from the first frame; only its strength builds up.
    private void UpdateTelegraphVisuals(float u)
    {
        HideTelegraphs();
        float a = 0.42f + u * u * 0.58f;
        switch (_pendingAttack)
        {
            case EnemyAttackKind.BladeSlash or EnemyAttackKind.EliteSlash:
                _dangerSector.Visible = true;
                _dangerSector.Rotation = ActionDir.Angle();
                _dangerSector.Scale = Vector2.One * (SlamRadius / 116f);
                _dangerSector.Modulate = new Color(1f, .30f, .22f, a);
                break;
            case EnemyAttackKind.BossRush:
                _dangerLine.Visible = true;
                _dangerLine.Rotation = ActionDir.Angle();
                _dangerLine.Scale = new Vector2(SlamRadius / 246f, (Radius + 15f) / 26f);
                _dangerLine.Modulate = new Color(1f, .30f, .20f, a);
                break;
            default:
                _dangerRing.Visible = true;
                _dangerRing.GlobalPosition = _pendingAttack == EnemyAttackKind.BossSlam ? SlamPos : _pos;
                _dangerRing.Scale = Vector2.One * (SlamRadius / 116f);
                _dangerRing.Modulate = _pendingAttack switch
                {
                    EnemyAttackKind.BomberDetonate => new Color(.40f, 1f, .56f, a),
                    EnemyAttackKind.MageSpread or EnemyAttackKind.EliteFan => new Color(.84f, .50f, 1f, a * 0.8f),
                    _ => new Color(1f, .30f, .22f, a)
                };
                break;
        }
    }

    private void ExecutePendingAttack(Func<int> nextThreatId, Action<EnemyActor, EnemyAttackKind, Vector2, Vector2, float> onAttack)
    {
        if (_pendingAttack == EnemyAttackKind.BossRush)
        {
            ChargeThreatId = nextThreatId();
            ChargeTimer = SlamRadius / (Archetype == EnemyArchetype.Boss ? 680f : 540f);
            return;
        }
        if (_pendingAttack == EnemyAttackKind.BossSlam)
            GlobalPosition = _pos.Lerp(SlamPos, 0.65f);

        AttackAnimTimer = 0.22f;
        RecoveryTimer = _pendingAttack switch
        {
            EnemyAttackKind.BladeSlash => 0.35f,
            EnemyAttackKind.BossSlam => 0.9f,
            EnemyAttackKind.BossSpiral or EnemyAttackKind.BossEncircle => 0.5f,
            EnemyAttackKind.EliteSlash or EnemyAttackKind.EliteFan => 0.55f,
            _ => 0.25f
        };
        onAttack(this, _pendingAttack, ActionDir, SlamPos, SlamRadius);
    }

    private void SetAnim(string pose)
    {
        string name = $"{_stats.Anim}_{pose}";
        if (_body.Animation != name || !_body.IsPlaying()) _body.Play(name);
    }
}
