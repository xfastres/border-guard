using System;
using Godot;

namespace LingguanInk.NodeGame;

public enum HeroActionKind
{
    Primary = 0,
    RightClick = 1,
    SkillE = 2,
    Ultimate = 3
}

public partial class PlayerController : CharacterBody2D
{
    [Export] public float MoveSpeed = 335f;
    [Export] public float DashSpeed = 980f;
    [Export] public float DashDuration = 0.16f;
    [Export] public float MaxHp = 180f;

    public AnimatedSprite2D BodySprite { get; private set; } = null!;
    public Sprite2D ShadowSprite { get; private set; } = null!;
    public Sprite2D AuraRing { get; private set; } = null!;
    public CpuParticles2D DashParticles { get; private set; } = null!;
    public CpuParticles2D FootstepDust { get; private set; } = null!;

    public float Hp { get; set; }
    public float InvulnTimer { get; set; }
    public float DashTimer { get; private set; }
    public float GrazeTimer { get; private set; }
    public bool IsGrazeActive => GrazeTimer > 0f;
    /// <summary>False when something is already in reach: swinging must never drag her into an enemy's body.</summary>
    public bool CanStepIn { get; set; } = true;
    public Vector2 AimDir { get; private set; } = Vector2.Down;
    public Vector2 DashDir { get; private set; } = Vector2.Down;

    private ShaderMaterial? _statusMat;
    private readonly Sprite2D[] _ghosts = new Sprite2D[5];
    private readonly float[] _ghostAge = new float[5];
    private readonly float[] _ghostDur = new float[5];
    private readonly Color[] _ghostCol = new Color[5];
    private int _ghostCursor;
    private float _ghostSpawnCd;

    private float _hitFlash;
    private float _swingPulse;
    private float _attackAnimTimer;
    private float _attackTotalDur = 0.22f;
    private HeroActionKind _actionKind;
    private int _actionComboStep;
    private Vector2 _lungeVel;
    private float _lungeTimer;
    private float _auraPulse;
    private float _idleBreath;
    private int _lastStepFrame = -1;

    // 8-direction hysteresis to prevent diagonal jitter
    private int _facingSector = 2; // 0=E, 1=SE, 2=S, 3=SW, 4=W, 5=NW, 6=N, 7=NE
    private float _dirHoldTimer;
    private string _facingSuffix = "s";
    private bool _facingFlipH;
    private string _attackSuffix = "e";
    private bool _attackFlipH;

    private Vector2 _baseBodyScale = Vector2.One;
    private Vector2 _baseBodyPos = new(0f, -51f);
    private Vector2 _baseShadowScale = new(0.64f, 0.36f);
    private Color _styleTint = new(.42f, .94f, .84f);

    public override void _Ready()
    {
        BodySprite = GetNode<AnimatedSprite2D>("Body");
        ShadowSprite = GetNode<Sprite2D>("Shadow");
        AuraRing = GetNode<Sprite2D>("AuraRing");
        DashParticles = GetNode<CpuParticles2D>("DashParticles");
        FootstepDust = GetNode<CpuParticles2D>("FootstepDust");
        for (int i = 0; i < _ghosts.Length; i++)
        {
            _ghosts[i] = GetNode<Sprite2D>($"Ghosts/G{i}");
            _ghosts[i].Visible = false;
        }
        _baseBodyScale = BodySprite.Scale;
        _baseBodyPos = BodySprite.Position;
        _baseShadowScale = ShadowSprite.Scale;
        _statusMat = BodySprite.Material as ShaderMaterial;
        Hp = MaxHp;
    }

    public void ResetState()
    {
        GlobalPosition = Vector2.Zero;
        Velocity = Vector2.Zero;
        Hp = MaxHp;
        CanStepIn = true;
        InvulnTimer = 0f;
        DashTimer = 0f;
        GrazeTimer = 0f;
        _hitFlash = 0f;
        _swingPulse = 0f;
        _attackAnimTimer = 0f;
        _lungeTimer = 0f;
        _lungeVel = Vector2.Zero;
        _auraPulse = 0f;
        _idleBreath = 0f;
        _dirHoldTimer = 0f;
        _lastStepFrame = -1;
        AimDir = Vector2.Down;
        _facingSector = 2;
        _facingSuffix = "s";
        _facingFlipH = false;
        BodySprite.FlipH = false;
        BodySprite.Scale = _baseBodyScale;
        BodySprite.Position = _baseBodyPos;
        BodySprite.Rotation = 0f;
        BodySprite.SpeedScale = 1f;
        BodySprite.Play("idle_s");
        ShadowSprite.Scale = _baseShadowScale;
        for (int i = 0; i < _ghosts.Length; i++) { _ghosts[i].Visible = false; _ghostDur[i] = 0f; }
        _statusMat?.SetShaderParameter("hit_flash", 0f);
        ResetPhysicsInterpolation();
    }

    public void SetStyleTint(Color col, bool qReady)
    {
        _styleTint = col;
        float pulse = _auraPulse > 0f ? 1f + _auraPulse * 0.45f : 1f;
        if (_attackAnimTimer > 0f && _actionKind == HeroActionKind.RightClick && _attackTotalDur - _attackAnimTimer < 0.08f)
            pulse = 0.62f; // Dramatic inward gather before RMB detonation!

        AuraRing.Modulate = qReady
            ? new Color(1f, .88f, .42f, .88f)
            : new Color(col.R, col.G, col.B, _auraPulse > 0f ? .82f : .38f);
        AuraRing.Scale = (qReady ? new Vector2(.27f, .155f) : new Vector2(.21f, .115f)) * pulse;
        DashParticles.Color = col;
    }

    public void TriggerActionAnim(HeroActionKind kind, int comboStep, Vector2 dir, Color tint, float duration = 0.22f)
    {
        if (dir.LengthSquared() > .001f) AimDir = dir.Normalized();
        _facingSector = AngleToSector8(AimDir, _facingSector, useHysteresis: false);
        (_attackSuffix, _attackFlipH) = SectorToAnim(_facingSector);
        _facingSuffix = _attackSuffix;
        _facingFlipH = _attackFlipH;

        _actionKind = kind;
        _actionComboStep = comboStep;
        _attackTotalDur = MathF.Max(0.14f, duration);
        _attackAnimTimer = _attackTotalDur;
        _swingPulse = 1f;
        _styleTint = tint;

        // Coordinated forward micro-step impulse so feet plant into the slash instead of ice-skating!
        float stepSpeed = kind switch
        {
            HeroActionKind.Primary => comboStep == 2 ? 270f : comboStep == 1 ? 205f : 175f,
            HeroActionKind.RightClick => 210f,
            HeroActionKind.SkillE => 340f,
            HeroActionKind.Ultimate => 160f,
            _ => 180f
        };
        _lungeVel = CanStepIn || kind == HeroActionKind.SkillE ? AimDir * stepSpeed : Vector2.Zero;
        _lungeTimer = kind == HeroActionKind.SkillE ? 0.10f : 0.06f;

        if (kind == HeroActionKind.Primary && comboStep == 2)
        {
            _auraPulse = 1f;
            SpawnAfterimage(tint, 0.20f);
        }
        else if (kind == HeroActionKind.RightClick)
        {
            _auraPulse = 1f;
            SpawnAfterimage(tint, 0.22f);
        }
        else if (kind == HeroActionKind.SkillE)
        {
            _auraPulse = 0.8f;
            SpawnAfterimage(tint, 0.22f);
        }
        else if (kind == HeroActionKind.Ultimate)
        {
            _auraPulse = 1.4f;
            SpawnAfterimage(new Color(1f, .90f, .48f), 0.28f);
        }

        // Drive frame choreography explicitly in StepHero so Combo 1/2/3 & RMB/E/Q look genuinely distinct!
        BodySprite.Stop();
        BodySprite.FlipH = _attackFlipH;
        BodySprite.Animation = $"attack_{_attackSuffix}";
        BodySprite.Frame = (kind == HeroActionKind.Primary && comboStep == 1) ? 2 : 0;
    }

    public void StartDash(Vector2 dir)
    {
        DashDir = dir.LengthSquared() > .01f ? dir.Normalized() : AimDir;
        _facingSector = AngleToSector8(DashDir, _facingSector, useHysteresis: false);
        (_facingSuffix, _facingFlipH) = SectorToAnim(_facingSector);
        DashTimer = DashDuration;
        GrazeTimer = 0.22f; // 0.22s graze window synced with Dash!
        InvulnTimer = MathF.Max(InvulnTimer, 0.30f);
        // Dash instantly cancels attack recovery!
        _attackAnimTimer = 0f;
        _lungeTimer = 0f;
        _ghostSpawnCd = 0f;

        BodySprite.FlipH = _facingFlipH;
        BodySprite.SpeedScale = 1f;
        BodySprite.Play($"dash_{_facingSuffix}");
        SpawnAfterimage(_styleTint, 0.20f);
        DashParticles.Restart();
        DashParticles.Emitting = true;
    }

    public void TriggerGrazeFeedback(Color tint)
    {
        _auraPulse = 1.35f;
        SpawnAfterimage(tint, 0.26f);
        DashParticles.Color = tint;
        DashParticles.Restart();
        DashParticles.Emitting = true;
    }

    public void SpawnAfterimage(Color tint, float dur = 0.18f)
    {
        var tex = BodySprite.SpriteFrames?.GetFrameTexture(BodySprite.Animation, BodySprite.Frame);
        if (tex == null) return;
        int idx = _ghostCursor++ % _ghosts.Length;
        var g = _ghosts[idx];
        g.Texture = tex;
        g.FlipH = BodySprite.FlipH;
        g.Scale = BodySprite.Scale;
        g.GlobalPosition = BodySprite.GlobalPosition;
        g.Rotation = BodySprite.Rotation;
        g.Visible = true;
        _ghostAge[idx] = 0f;
        _ghostDur[idx] = dur;
        _ghostCol[idx] = tint;
        g.Modulate = new Color(tint.R, tint.G, tint.B, 0.62f);
    }

    public bool TakeDamage(float dmg)
    {
        if (InvulnTimer > 0f || Hp <= 0f) return false;
        Hp = MathF.Max(0f, Hp - dmg);
        InvulnTimer = 0.55f;
        _hitFlash = 1f;
        return true;
    }

    public void StepHero(float dt, Vector2 moveInput, Vector2 aimDir, float speedBonus)
    {
        if (aimDir.LengthSquared() > .001f)
            AimDir = aimDir.Normalized();

        if (InvulnTimer > 0f) InvulnTimer = MathF.Max(0f, InvulnTimer - dt);
        if (GrazeTimer > 0f) GrazeTimer = MathF.Max(0f, GrazeTimer - dt);
        if (_auraPulse > 0f) _auraPulse = MathF.Max(0f, _auraPulse - dt * 4.5f);
        if (_dirHoldTimer > 0f) _dirHoldTimer = MathF.Max(0f, _dirHoldTimer - dt);

        StepAfterimages(dt);

        if (DashTimer > 0f)
        {
            DashTimer -= dt;
            Velocity = DashDir * DashSpeed;
            _ghostSpawnCd -= dt;
            if (_ghostSpawnCd <= 0f)
            {
                _ghostSpawnCd = 0.045f;
                SpawnAfterimage(_styleTint, 0.16f);
            }
        }
        else if (_lungeTimer > 0f)
        {
            _lungeTimer = MathF.Max(0f, _lungeTimer - dt);
            Velocity = _lungeVel;
        }
        else
        {
            // During attack follow-through, damp manual slide to 0.38x so legs stay planted instead of ice-skating!
            float attackMoveMul = _attackAnimTimer > 0f ? 0.38f : 1f;
            float effSpeed = MathF.Max(180f, MoveSpeed * (1f + speedBonus)) * attackMoveMul;
            Vector2 target = moveInput.LengthSquared() > .01f
                ? moveInput.Normalized() * effSpeed
                : Vector2.Zero;
            Velocity = Velocity.Lerp(target, MathF.Min(1f, dt * 18f));
        }

        GlobalPosition += Velocity * dt;
        GlobalPosition = new Vector2(
            Mathf.Clamp(GlobalPosition.X, -ArenaCourt.HalfSize, ArenaCourt.HalfSize),
            Mathf.Clamp(GlobalPosition.Y, -ArenaCourt.HalfSize, ArenaCourt.HalfSize));

        float speed = Velocity.Length();
        bool moving = speed > 26f;

        if (_attackAnimTimer > 0f)
            _attackAnimTimer = MathF.Max(0f, _attackAnimTimer - dt);

        // Full 8-directional state machine: Dash > Attack Choreography > Unified 8-Dir Run > 8-Dir Idle
        if (DashTimer > 0f)
        {
            string dashAnim = $"dash_{_facingSuffix}";
            BodySprite.FlipH = _facingFlipH;
            if (BodySprite.Animation != dashAnim) BodySprite.Play(dashAnim);
            BodySprite.SpeedScale = 1f;
            _lastStepFrame = -1;
        }
        else if (_attackAnimTimer > 0f)
        {
            StepAttackChoreography(dt);
            _lastStepFrame = -1;
        }
        else if (moving)
        {
            int nextSector = AngleToSector8(Velocity, _facingSector, useHysteresis: true);
            if (nextSector != _facingSector && _dirHoldTimer <= 0f)
            {
                _facingSector = nextSector;
                _dirHoldTimer = 0.07f;
            }
            (_facingSuffix, _facingFlipH) = SectorToAnim(_facingSector);
            string runAnim = $"run_{_facingSuffix}";
            BodySprite.FlipH = _facingFlipH;
            if (BodySprite.Animation != runAnim || !BodySprite.IsPlaying()) BodySprite.Play(runAnim);

            // Compensate vertical stride vs horizontal stride so ALL 8 directions feel like the exact same athletic run!
            float dirCadence = (_facingSuffix == "s" || _facingSuffix == "n") ? 1.18f : 0.94f;
            BodySprite.SpeedScale = Mathf.Clamp(speed / MoveSpeed, 0.78f, 1.42f) * dirCadence;

            int frame = BodySprite.Frame;
            if ((frame == 0 || frame == 2) && frame != _lastStepFrame)
            {
                _lastStepFrame = frame;
                FootstepDust.Direction = (-Velocity.Normalized() + new Vector2(0f, -0.35f)).Normalized();
                FootstepDust.Restart();
                FootstepDust.Emitting = true;
            }
            else if (frame == 1 || frame == 3)
            {
                _lastStepFrame = -1;
            }
        }
        else
        {
            int nextSector = AngleToSector8(AimDir, _facingSector, useHysteresis: true);
            if (nextSector != _facingSector && _dirHoldTimer <= 0f)
            {
                _facingSector = nextSector;
                _dirHoldTimer = 0.06f;
            }
            (_facingSuffix, _facingFlipH) = SectorToAnim(_facingSector);
            string idleAnim = $"idle_{_facingSuffix}";
            BodySprite.FlipH = _facingFlipH;
            if (BodySprite.Animation != idleAnim) BodySprite.Play(idleAnim);
            BodySprite.SpeedScale = 1f;
            _lastStepFrame = -1;
        }

        // Grounded animation polish: crisp lean matching stride/action, zero floaty hover
        _idleBreath += dt * 3.0f;
        _swingPulse = MathF.Max(0f, _swingPulse - dt * 7.2f);
        float idleScaleY = (moving || _attackAnimTimer > 0f) ? 1f : 1f + MathF.Sin(_idleBreath) * 0.015f;
        float stretchX = 1f + (DashTimer > 0f ? .14f : 0f) + (_actionKind == HeroActionKind.Primary && _actionComboStep == 2 && _attackAnimTimer > 0f ? _swingPulse * .10f : 0f);
        float stretchY = idleScaleY - (DashTimer > 0f ? .08f : 0f);

        float strideLean = moving && _attackAnimTimer <= 0f && DashTimer <= 0f
            ? Mathf.Clamp(Velocity.X / MoveSpeed, -1f, 1f) * 0.045f
            : 0f;
        BodySprite.Position = _baseBodyPos;
        BodySprite.Scale = new Vector2(_baseBodyScale.X * stretchX, _baseBodyScale.Y * stretchY);
        BodySprite.Rotation = strideLean;

        bool widePose = _attackAnimTimer > 0f || (moving && (BodySprite.Frame == 0 || BodySprite.Frame == 2));
        float shadowMul = DashTimer > 0f ? 1.18f : (widePose ? 1.08f : 0.94f);
        ShadowSprite.Scale = new Vector2(_baseShadowScale.X * shadowMul, _baseShadowScale.Y);

        if (_hitFlash > 0f)
        {
            _hitFlash = MathF.Max(0f, _hitFlash - dt * 5.2f);
            _statusMat?.SetShaderParameter("hit_flash", _hitFlash);
        }
    }

    private void StepAttackChoreography(float dt)
    {
        float u = 1f - (_attackAnimTimer / MathF.Max(0.01f, _attackTotalDur));
        BodySprite.FlipH = _attackFlipH;

        if (_actionKind == HeroActionKind.SkillE)
        {
            // E skill: fast dash-lunge silhouette + afterimage trail -> finishing slash pose!
            if (u < 0.48f)
            {
                BodySprite.Animation = $"dash_{_attackSuffix}";
                BodySprite.Frame = 0;
                _ghostSpawnCd -= dt;
                if (_ghostSpawnCd <= 0f) { _ghostSpawnCd = 0.04f; SpawnAfterimage(_styleTint, 0.16f); }
            }
            else
            {
                BodySprite.Animation = $"attack_{_attackSuffix}";
                BodySprite.Frame = u < 0.76f ? 2 : 3;
            }
            return;
        }

        BodySprite.Animation = $"attack_{_attackSuffix}";

        if (_actionKind == HeroActionKind.Primary)
        {
            if (_actionComboStep == 0)
            {
                // Hit 1 (轻挑): crisp forward 0 -> 1 -> 2 -> 3
                BodySprite.Frame = u < 0.18f ? 0 : u < 0.52f ? 1 : u < 0.78f ? 2 : 3;
            }
            else if (_actionComboStep == 1)
            {
                // Hit 2 (反撩): reverse backhand sweep 2 -> 1 -> 0 -> 3!
                BodySprite.Frame = u < 0.20f ? 2 : u < 0.56f ? 1 : u < 0.82f ? 0 : 3;
            }
            else
            {
                // Hit 3 (破空收招): coiled anticipation on 0 -> explosive sweep 1 -> 2 + second ghost -> 3!
                int f = u < 0.24f ? 0 : u < 0.54f ? 1 : u < 0.82f ? 2 : 3;
                if (f == 2 && BodySprite.Frame != 2) SpawnAfterimage(_styleTint, 0.22f);
                BodySprite.Frame = f;
            }
        }
        else if (_actionKind == HeroActionKind.RightClick)
        {
            // RMB ([引爆]): brief gather on 0 -> explosive burst 2 -> 3
            int f = u < 0.30f ? 0 : u < 0.72f ? 2 : 3;
            if (f == 2 && BodySprite.Frame != 2) SpawnAfterimage(_styleTint, 0.22f);
            BodySprite.Frame = f;
        }
        else
        {
            // Q Ultimate: dramatic gather -> sweeping burst -> radiant follow-through
            int f = u < 0.28f ? 0 : u < 0.58f ? 1 : u < 0.84f ? 2 : 3;
            if (f == 1 && BodySprite.Frame != 1) SpawnAfterimage(new Color(1f, .92f, .52f), 0.28f);
            BodySprite.Frame = f;
        }
    }

    private void StepAfterimages(float dt)
    {
        for (int i = 0; i < _ghosts.Length; i++)
        {
            if (!_ghosts[i].Visible) continue;
            _ghostAge[i] += dt;
            if (_ghostAge[i] >= _ghostDur[i]) { _ghosts[i].Visible = false; continue; }
            float t = _ghostAge[i] / MathF.Max(0.01f, _ghostDur[i]);
            var c = _ghostCol[i];
            _ghosts[i].Modulate = new Color(c.R, c.G, c.B, (1f - t) * 0.58f);
        }
    }

    // 8 compass sectors with ±8° hysteresis to prevent diagonal twitching
    private static int AngleToSector8(Vector2 dir, int currentSector, bool useHysteresis)
    {
        if (dir.LengthSquared() < 0.0001f) return currentSector;
        float deg = Mathf.RadToDeg(MathF.Atan2(dir.Y, dir.X)); // -180..180 (0=E, 90=S, -90=N)
        if (deg < 0f) deg += 360f; // 0..360 (0=E, 45=SE, 90=S, 135=SW, 180=W, 225=NW, 270=N, 315=NE)

        if (useHysteresis)
        {
            float center = currentSector * 45f;
            float diff = MathF.Abs(((deg - center + 540f) % 360f) - 180f);
            if (diff <= 30.5f) return currentSector; // 22.5° half-sector + 8° hysteresis margin
        }
        return ((int)MathF.Floor((deg + 22.5f) / 45f)) & 7;
    }

    private static (string suffix, bool flipH) SectorToAnim(int sector) => sector switch
    {
        0 => ("e", false),
        1 => ("se", false),
        2 => ("s", false),
        3 => ("se", true),
        4 => ("e", true),
        5 => ("ne", true),
        6 => ("n", false),
        _ => ("ne", false)
    };
}
