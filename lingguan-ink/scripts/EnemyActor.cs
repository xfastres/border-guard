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
    BossRush = 7
}

public partial class EnemyActor : CharacterBody2D
{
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
    public float StaggerTimer { get; set; }
    public Vector2 KnockVel { get; set; }

    // Combat AI state machine: Move -> Windup (Telegraph) -> Active/Charge -> Recovery (Vulnerable)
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
    private int _patternStep;
    private EnemyAttackKind _pendingAttack;

    public bool IsTelegraphing => TelegraphTimer > 0f;
    public bool IsCharging => ChargeTimer > 0f;
    public bool IsVulnerable => RecoveryTimer > 0f && (Archetype == EnemyArchetype.IronCharger || Archetype == EnemyArchetype.Boss || Archetype == EnemyArchetype.Elite);

    private AnimatedSprite2D _body = null!;
    private Sprite2D _shadow = null!;
    private Sprite2D _iceShell = null!;
    private Sprite2D _telegraphRing = null!;
    private Sprite2D _telegraphLine = null!;
    private Sprite2D _telegraphSector = null!;
    private ProgressBar _hpBar = null!;
    private CpuParticles2D _hitParticles = null!;
    private ShaderMaterial _mat = null!;

    private float _hitFlash;
    private float _scaleBase = 0.54f;
    private float _bodyOffsetY = -36f;
    private string _animPrefix = "blade";
    private bool _lastFrozen, _lastBurn, _lastThunder;

    public override void _Ready()
    {
        _body = GetNode<AnimatedSprite2D>("Body");
        _shadow = GetNode<Sprite2D>("Shadow");
        _iceShell = GetNode<Sprite2D>("IceShell");
        _telegraphRing = GetNode<Sprite2D>("TelegraphRing");
        _telegraphLine = GetNode<Sprite2D>("TelegraphLine");
        _telegraphSector = GetNode<Sprite2D>("TelegraphSector");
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
        Velocity = Vector2.Zero;
        KnockVel = Vector2.Zero;
        BurnTimer = BurnTick = ThunderTimer = Chill = FreezeTimer = StaggerTimer = 0f;
        TelegraphTimer = TelegraphDuration = AttackAnimTimer = RecoveryTimer = ChargeTimer = 0f;
        _patternStep = 0;
        _hitFlash = 0f;
        _lastFrozen = _lastBurn = _lastThunder = false;
        HideTelegraphs();

        switch (kind)
        {
            case EnemyArchetype.BladeSoldier:
                _animPrefix = "blade";
                _body.Modulate = Colors.White;
                _scaleBase = 0.54f;
                _bodyOffsetY = -36f;
                Radius = 18f;
                MaxHp = 38f * hpMult;
                MoveSpeed = 142f;
                Poise = 0f;
                ActionCd = 0.9f;
                _hpBar.Visible = false;
                break;
            case EnemyArchetype.TalismanMage:
                _animPrefix = "mage";
                _body.Modulate = Colors.White;
                _scaleBase = 0.56f;
                _bodyOffsetY = -38f;
                Radius = 18f;
                MaxHp = 34f * hpMult;
                MoveSpeed = 118f;
                Poise = 0f;
                ActionCd = 1.4f;
                _hpBar.Visible = false;
                break;
            case EnemyArchetype.IronCharger:
                _animPrefix = "charger";
                _body.Modulate = Colors.White;
                _scaleBase = 0.64f;
                _bodyOffsetY = -42f;
                Radius = 24f;
                MaxHp = 84f * hpMult;
                MoveSpeed = 152f;
                Poise = 2.0f; // Light poise: Cleave or Frost stops charge cleanly!
                ActionCd = 1.6f;
                _hpBar.Visible = false;
                break;
            case EnemyArchetype.LanternBomber:
                _animPrefix = "bomber";
                _body.Modulate = Colors.White;
                _scaleBase = 0.52f;
                _bodyOffsetY = -34f;
                Radius = 19f;
                MaxHp = 30f * hpMult;
                MoveSpeed = 166f;
                Poise = 0f;
                ActionCd = 0.4f;
                _hpBar.Visible = false;
                break;
            case EnemyArchetype.Elite:
                _animPrefix = "elite";
                _body.Modulate = Colors.White;
                _scaleBase = 0.84f;
                _bodyOffsetY = -56f;
                Radius = 34f;
                MaxHp = 360f * hpMult;
                MoveSpeed = 130f;
                Poise = 4.0f;
                ActionCd = 1.6f;
                _hpBar.Visible = true;
                break;
            case EnemyArchetype.Boss:
                _animPrefix = "boss";
                _body.Modulate = new Color(1.06f, .92f, .92f);
                _scaleBase = 0.78f;
                _bodyOffsetY = -64f;
                Radius = 56f;
                MaxHp = 2700f * hpMult;
                MoveSpeed = 136f;
                Poise = 99f;
                ActionCd = 2.2f;
                _hpBar.Visible = false;
                break;
        }

        Hp = MaxHp;
        _body.Scale = Vector2.One * _scaleBase;
        _body.Position = new Vector2(0f, _bodyOffsetY);
        _body.Rotation = 0f;
        _body.Play($"{_animPrefix}_walk");
        _shadow.Scale = new Vector2(Radius / 34f, Radius / 52f);
        _iceShell.Visible = false;
        _iceShell.Scale = Vector2.One * (Radius / 50f);
        _hpBar.MaxValue = MaxHp;
        _hpBar.Value = Hp;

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
        _iceShell.Visible = false;
        HideTelegraphs();
        GlobalPosition = new Vector2(-99999f, -99999f);
    }

    public void HideTelegraphs()
    {
        _telegraphRing.Visible = false;
        _telegraphLine.Visible = false;
        _telegraphSector.Visible = false;
    }

    public bool TryInterrupt(float poiseDmg)
    {
        if (!Active || TelegraphTimer <= 0f) return false;
        if (poiseDmg < Poise) return false;
        TelegraphTimer = 0f;
        HideTelegraphs();
        StaggerTimer = MathF.Max(StaggerTimer, 0.35f);
        RecoveryTimer = MathF.Max(RecoveryTimer, Archetype == EnemyArchetype.IronCharger ? 0.65f : 0.30f);
        return true;
    }

    public bool ApplyHit(float dmg, Vector2 dir, float knock, Color fxCol, float poiseDmg = 1.0f)
    {
        if (!Active) return false;
        float finalDmg = IsVulnerable ? dmg * 1.25f : dmg;
        Hp -= finalDmg;
        _hitFlash = 1f;
        _mat.SetShaderParameter("hit_flash", 1f);

        // Light hits interrupt BladeSoldier/Mage telegraphs; heavy/Cleave hits interrupt IronCharger!
        if (TelegraphTimer > 0f && Archetype != EnemyArchetype.LanternBomber && Archetype != EnemyArchetype.Boss)
            TryInterrupt(poiseDmg);

        float knockResist = Archetype switch
        {
            EnemyArchetype.Boss => 0.06f,
            EnemyArchetype.Elite => 0.25f,
            EnemyArchetype.IronCharger => ChargeTimer > 0f ? 0.15f : 0.45f,
            _ => 1f
        };
        if (dir.LengthSquared() > .001f)
            KnockVel += dir.Normalized() * (knock * knockResist);
        StaggerTimer = MathF.Max(StaggerTimer, Archetype == EnemyArchetype.Boss ? 0f : Archetype == EnemyArchetype.Elite ? 0.04f : 0.09f);

        if (_hpBar.Visible) _hpBar.Value = MathF.Max(0f, Hp);
        _hitParticles.Color = fxCol;
        _hitParticles.Restart();
        _hitParticles.Emitting = true;

        return Hp <= 0f;
    }

    public bool ApplyFrost(float amount)
    {
        if (!Active) return false;
        Chill += Archetype == EnemyArchetype.Boss ? amount * 0.35f : amount;
        if (Chill >= 1f)
        {
            Chill = 1f;
            FreezeTimer = MathF.Max(FreezeTimer, Archetype == EnemyArchetype.Boss ? 1.4f : 3.4f);
            // Freezing immediately stops IronCharger rush cleanly!
            if (Archetype == EnemyArchetype.IronCharger) { ChargeTimer = 0f; TelegraphTimer = 0f; HideTelegraphs(); }
            return true;
        }
        return false;
    }

    public void StepEnemy(
        float dt,
        Vector2 heroPos,
        Random rng,
        Func<int> nextThreatId,
        Action<EnemyActor, EnemyAttackKind, Vector2, Vector2, float> onAttack)
    {
        if (!Active) return;

        if (_hitFlash > 0f)
        {
            _hitFlash = MathF.Max(0f, _hitFlash - dt * 9f);
            _mat.SetShaderParameter("hit_flash", _hitFlash);
        }

        if (ThunderTimer > 0f) ThunderTimer = MathF.Max(0f, ThunderTimer - dt);
        if (StaggerTimer > 0f) StaggerTimer = MathF.Max(0f, StaggerTimer - dt);

        bool frozen = FreezeTimer > 0f;
        bool burning = BurnTimer > 0f;
        bool thunder = ThunderTimer > 0f;
        if (frozen != _lastFrozen) { _lastFrozen = frozen; _mat.SetShaderParameter("freeze_amount", frozen ? 1f : 0f); _iceShell.Visible = frozen; }
        if (burning != _lastBurn) { _lastBurn = burning; _mat.SetShaderParameter("burn_amount", burning ? 1f : 0f); }
        if (thunder != _lastThunder) { _lastThunder = thunder; _mat.SetShaderParameter("thunder_amount", thunder ? 1f : 0f); }

        if (KnockVel.LengthSquared() > 12f)
        {
            GlobalPosition += KnockVel * dt;
            KnockVel = KnockVel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 11f));
        }

        // Frost freeze pauses Bomber detonation & all enemy actions!
        if (frozen)
        {
            FreezeTimer = MathF.Max(0f, FreezeTimer - dt);
            _body.Pause();
            return;
        }

        Vector2 toHero = heroPos - GlobalPosition;
        float dist = toHero.Length();
        Vector2 dir = dist > .1f ? toHero / dist : Vector2.Right;

        // Recycle far-away regular minions closer to hero
        if (Archetype != EnemyArchetype.Elite && Archetype != EnemyArchetype.Boss && dist > 1180f)
        {
            float a = (float)(rng.NextDouble() * Math.Tau);
            GlobalPosition = heroPos + Vector2.FromAngle(a) * 620f;
            HideTelegraphs();
            TelegraphTimer = ChargeTimer = 0f;
            ResetPhysicsInterpolation();
            return;
        }

        if (AttackAnimTimer > 0f)
        {
            AttackAnimTimer = MathF.Max(0f, AttackAnimTimer - dt);
            SetAnim($"{_animPrefix}_atk");
            return;
        }

        if (RecoveryTimer > 0f)
        {
            RecoveryTimer = MathF.Max(0f, RecoveryTimer - dt);
            // Vulnerable stumble visual cue!
            _body.Modulate = IsVulnerable ? new Color(1.25f, .92f, .62f) : Colors.White;
            _body.Pause();
            return;
        }
        else if (Archetype != EnemyArchetype.Boss)
        {
            _body.Modulate = Colors.White;
        }

        // Active charge dash (IronCharger / BossRush)
        if (ChargeTimer > 0f)
        {
            ChargeTimer -= dt;
            float spd = Archetype == EnemyArchetype.Boss ? 560f : 470f;
            GlobalPosition += ActionDir * (spd * dt);
            SetAnim($"{_animPrefix}_atk");
            _body.FlipH = ActionDir.X < 0f;
            if (ChargeTimer <= 0f)
                RecoveryTimer = Archetype == EnemyArchetype.Boss ? 0.60f : 0.65f; // Crisp vulnerable punish window!
            return;
        }

        // Active windup telegraph -> fires real attack on expiry!
        if (TelegraphTimer > 0f)
        {
            TelegraphTimer -= dt;
            SetAnim($"{_animPrefix}_windup");
            float u = 1f - MathF.Max(0f, TelegraphTimer) / MathF.Max(.01f, TelegraphDuration);
            UpdateTelegraphVisuals(u);
            if (TelegraphTimer <= 0f)
            {
                HideTelegraphs();
                ExecutePendingAttack(nextThreatId, onAttack);
            }
            return;
        }

        if (MathF.Abs(dir.X) > .1f) _body.FlipH = dir.X < 0f;
        ActionCd -= dt;

        // Archetype-specific AI decision & grounded movement
        switch (Archetype)
        {
            case EnemyArchetype.BladeSoldier:
                if (ActionCd <= 0f && dist <= 92f)
                {
                    StartTelegraph(EnemyAttackKind.BladeSlash, 0.45f, dir, GlobalPosition, 94f);
                    ActionCd = 1.65f;
                    return;
                }
                WalkGrounded(dt, dir, 1f);
                break;

            case EnemyArchetype.TalismanMage:
                if (ActionCd <= 0f && dist <= 380f)
                {
                    StartTelegraph(EnemyAttackKind.MageSpread, 0.65f, dir, GlobalPosition, 65f);
                    ActionCd = 2.6f;
                    return;
                }
                // Kite: hold 240..320px range, retreat if player rushes in!
                if (dist < 190f) WalkGrounded(dt, -dir, 0.88f);
                else if (dist > 310f) WalkGrounded(dt, dir, 1f);
                else WalkGrounded(dt, dir.Orthogonal() * (EnemyId % 2 == 0 ? 1f : -1f), 0.55f);
                break;

            case EnemyArchetype.IronCharger:
                if (ActionCd <= 0f && dist <= 320f)
                {
                    StartTelegraph(EnemyAttackKind.BossRush, 0.58f, dir, GlobalPosition, 260f);
                    ActionCd = 3.1f;
                    return;
                }
                WalkGrounded(dt, dir, 1f);
                break;

            case EnemyArchetype.LanternBomber:
                if (dist <= 115f)
                {
                    StartTelegraph(EnemyAttackKind.BomberDetonate, 0.75f, dir, GlobalPosition, 118f);
                    return;
                }
                WalkGrounded(dt, dir, 1f);
                break;

            case EnemyArchetype.Elite:
                if (ActionCd <= 0f && dist <= 360f)
                {
                    bool slash = dist < 155f || (_patternStep++ % 2 == 0 && dist < 210f);
                    if (slash) StartTelegraph(EnemyAttackKind.EliteSlash, 0.52f, dir, GlobalPosition, 138f);
                    else StartTelegraph(EnemyAttackKind.EliteFan, 0.65f, dir, GlobalPosition, 80f);
                    ActionCd = 2.2f;
                    return;
                }
                WalkGrounded(dt, dir, 1f);
                break;

            case EnemyArchetype.Boss:
                bool enraged = Hp < MaxHp * 0.5f;
                if (ActionCd <= 0f && dist <= 520f)
                {
                    int p = _patternStep++ % 3;
                    float spdMul = enraged ? 0.82f : 1f;
                    if (p == 0) StartTelegraph(EnemyAttackKind.BossSlam, 0.98f * spdMul, dir, heroPos, 178f);
                    else if (p == 1) StartTelegraph(EnemyAttackKind.BossSpiral, 0.68f * spdMul, dir, GlobalPosition, 110f);
                    else StartTelegraph(EnemyAttackKind.BossRush, 0.64f * spdMul, dir, GlobalPosition, 340f);
                    ActionCd = enraged ? 2.5f : 3.2f;
                    return;
                }
                WalkGrounded(dt, dir, enraged ? 1.15f : 1f);
                break;
        }
    }

    private void WalkGrounded(float dt, Vector2 moveDir, float mult)
    {
        if (StaggerTimer > 0f) return;
        float spd = MoveSpeed * mult * (Chill > .15f ? 0.65f : 1f);
        GlobalPosition += moveDir * (spd * dt);
        SetAnim($"{_animPrefix}_walk");
        _body.SpeedScale = Mathf.Clamp(spd / 145f, 0.7f, 1.35f);
        // Subtle grounded shadow pulse synced to animated stride frames (zero floating bob!)
        bool wide = _body.Frame == 0 || _body.Frame == 2;
        float sMul = wide ? 1.08f : 0.92f;
        _shadow.Scale = new Vector2((Radius / 34f) * sMul, Radius / 52f);
        _body.Position = new Vector2(0f, _bodyOffsetY);
    }

    private void StartTelegraph(EnemyAttackKind kind, float dur, Vector2 dir, Vector2 targetPos, float radius)
    {
        _pendingAttack = kind;
        TelegraphTimer = TelegraphDuration = dur;
        ActionDir = dir.LengthSquared() > .001f ? dir.Normalized() : Vector2.Right;
        SlamPos = targetPos;
        SlamRadius = radius;
        _body.FlipH = ActionDir.X < 0f;
        UpdateTelegraphVisuals(0f);
    }

    private void UpdateTelegraphVisuals(float u)
    {
        HideTelegraphs();
        if (_pendingAttack == EnemyAttackKind.BladeSlash || _pendingAttack == EnemyAttackKind.EliteSlash)
        {
            _telegraphSector.Visible = true;
            _telegraphSector.Rotation = ActionDir.Angle();
            float s = (SlamRadius / 116f) * (0.72f + u * 0.30f);
            _telegraphSector.Scale = Vector2.One * s;
            _telegraphSector.Modulate = new Color(1f, .35f, .30f, 0.45f + u * 0.45f);
        }
        else if (_pendingAttack == EnemyAttackKind.BossRush)
        {
            _telegraphLine.Visible = true;
            _telegraphLine.Rotation = ActionDir.Angle();
            _telegraphLine.Scale = new Vector2(SlamRadius / 245f, 0.85f + u * 0.25f);
            _telegraphLine.Modulate = new Color(1f, .32f, .24f, 0.50f + u * 0.48f);
        }
        else if (_pendingAttack == EnemyAttackKind.BomberDetonate || _pendingAttack == EnemyAttackKind.BossSlam || _pendingAttack == EnemyAttackKind.BossSpiral || _pendingAttack == EnemyAttackKind.MageSpread || _pendingAttack == EnemyAttackKind.EliteFan)
        {
            _telegraphRing.Visible = true;
            _telegraphRing.GlobalPosition = _pendingAttack == EnemyAttackKind.BossSlam ? SlamPos : GlobalPosition;
            float s = (SlamRadius / 118f) * (0.55f + u * 0.48f);
            _telegraphRing.Scale = Vector2.One * s;
            Color c = _pendingAttack == EnemyAttackKind.BomberDetonate
                ? new Color(.48f, 1f, .52f, 0.55f + u * 0.42f)
                : _pendingAttack == EnemyAttackKind.MageSpread || _pendingAttack == EnemyAttackKind.EliteFan
                    ? new Color(.84f, .44f, 1f, 0.45f + u * 0.45f)
                    : new Color(1f, .34f, .28f, 0.52f + u * 0.46f);
            _telegraphRing.Modulate = c;
        }
    }

    private void ExecutePendingAttack(Func<int> nextThreatId, Action<EnemyActor, EnemyAttackKind, Vector2, Vector2, float> onAttack)
    {
        if (_pendingAttack == EnemyAttackKind.BossRush)
        {
            ChargeThreatId = nextThreatId();
            ChargeTimer = Archetype == EnemyArchetype.Boss ? 0.44f : 0.38f;
            return;
        }

        if (_pendingAttack == EnemyAttackKind.BossSlam)
            GlobalPosition = GlobalPosition.Lerp(SlamPos, 0.65f);

        AttackAnimTimer = 0.22f;
        RecoveryTimer = _pendingAttack switch
        {
            EnemyAttackKind.BladeSlash => 0.35f,
            EnemyAttackKind.BossSlam or EnemyAttackKind.BossSpiral => 0.60f,
            EnemyAttackKind.EliteSlash or EnemyAttackKind.EliteFan => 0.45f,
            _ => 0.25f
        };
        onAttack(this, _pendingAttack, ActionDir, SlamPos, SlamRadius);
    }

    private void SetAnim(string name)
    {
        if (_body.Animation != name || !_body.IsPlaying()) _body.Play(name);
    }
}
