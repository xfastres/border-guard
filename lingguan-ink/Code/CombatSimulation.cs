using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

public readonly struct InputFrame
{
    public Vector2 Move { get; init; }
    public Vector2 AimDir { get; init; }
    public bool LightHeld { get; init; }
    public bool LightPressed { get; init; }
    public bool HeavyPressed { get; init; }
    public bool DashPressed { get; init; }
    public bool FlyingPressed { get; init; }
    public bool UltPressed { get; init; }
    // V1.2 actions keep a position, not just a direction or latest mouse sample.
    public Vector2? AimWorld { get; init; }
    public bool RecallHeld { get; init; }
    public Vector2? FireAim { get; init; }
    public Vector2? RecallAim { get; init; }
    public Vector2? SteerAim { get; init; }
    public Vector2? DashAim { get; init; }
    public Vector2? BurstAim { get; init; }
    public Vector2? DashMove { get; init; }
    public float RecallHeldDuringHitstop { get; init; }
    public IReadOnlyList<V12SwordCommand>? SwordCommands { get; init; }
    public float? SwordRecallHeldSeconds { get; init; }
}

public sealed partial class CombatSimulation
{
    private Vector2 _dashMove;
    public bool AutoSlash = true;
    public CombatWorld World { get; } = new();

    private readonly List<Action> _delayedActions = new();
    private readonly List<(float delay, Action action)> _scheduled = new();
    private readonly List<SwordSchool> _waveSchools = new(3);
    private readonly List<SwordSchool> _flightSchools = new(3);
    private readonly Stack<InkParticle> _particlePool = new();
    private readonly Stack<DamageNumber> _numberPool = new();
    private bool _presentationCrit;
    private bool _presentationHeavyKill;
    private int _presentationKills;
    private static readonly SwordSchool[] ThunderOnly = { SwordSchool.Thunder };
    private static readonly SwordSchool[] LanternOnly = { SwordSchool.Lantern };
    private static readonly string[] PlainDamage = new string[480];
    private static readonly string[] CritDamage = new string[480];
    private double _simBacklog;
    private const double FixedStep = 1.0 / 60.0;
    public const int MaxCatchUpSteps = 8;
    public double PresentedTime { get; private set; }
    public double ScaledTime { get; private set; }
    public double DiscardedTime { get; private set; }
    public double HitstopTime { get; private set; }
    public double PausedTime { get; private set; }
    public double SettledTime { get; private set; }
    public int LogicTicks { get; private set; }
    public int CatchUpDrops { get; private set; }
    public int Rejoins { get; private set; }
    public int PendingTasks => _scheduled.Count;
    public Vector2 VisibleHalf { get; set; } = new(640f, 360f);
    public int PooledParticles => _particlePool.Count;
    public int PooledNumbers => _numberPool.Count;

    public int MaintainCrowd(int target)
    {
        if (!Lab || target <= 0) return 0;
        int alive = 0;
        for (int i = 0; i < World.Enemies.Count; i++)
            if (!World.Enemies[i].Dead) alive++;
        int added = 0;
        while (alive < target)
        {
            float angle = (alive + added) * 2.399963f;
            float radius = 180f + ((alive + added) % 9) * 36f;
            World.Enemies.Add(CreateEnemy(EnemyKind.Wisp, World.Hero.Pos + Vector2.FromAngle(angle) * radius));
            alive++;
            added++;
        }
        return added;
    }
    public double Backlog => _simBacklog;
    private bool _edgeLight, _edgeHeavy, _edgeDash, _edgeFlying, _edgeUlt;
    private bool _dashLocked;
    private Vector2 _levelMove, _levelAim, _lockedDash;
    private Vector2 _aimLight, _aimHeavy, _aimFlying, _aimUlt, _aimDash;
    private Vector2 _bufLight, _bufHeavy, _bufFlying, _bufUlt;
    private bool _levelLight;
    private IReadOnlyList<V12SwordCommand>? _v12FrameCommands;
    private float? _v12ClientRecallAge;
    public int SampledEdges { get; private set; }
    public int ConsumedEdges { get; private set; }
    public int LostEdges { get; private set; }
    public int PendingEdges => (_edgeLight ? 1 : 0) + (_edgeHeavy ? 1 : 0) + (_edgeDash ? 1 : 0) + (_edgeFlying ? 1 : 0) + (_edgeUlt ? 1 : 0);

    public void Reset()
    {
        _learnedAutoEDeadline = 0;
        World.Manual.EndCards();
        _castUltSchools = null;
        ResetSwordWind();
        _chargedUntil = 0;
        _ember = null;
        ClearJourney();
        World.Enemies.Clear();
        World.EnemyShots.Clear();
        World.Counter.Reset();
        ResetLanternSustain();
        World.Corpses.Clear();
        World.HitFlashes.Clear();
        World.DamageNumbers.Clear();
        World.XpOrbs.Clear();
        World.Slashes.Clear();
        World.Waves.Clear();
        World.FlyingSwords.Clear();
        World.ThunderMines.Clear();
        World.LightningBolts.Clear();
        World.FireRings.Clear();
        World.ShadowEchoes.Clear();
        World.Afterimages.Clear();
        World.UltDrops.Clear();
        World.Particles.Clear();
        World.Stains.Clear();
        World.ShockRings.Clear();
        World.Callouts.Clear();
        _scheduled.Clear();
        _delayedActions.Clear();

        var h = World.Hero;
        _dashMove = Vector2.Zero;
        h.LastSwingSign = 1;
        h.WalkPhase = h.BreathPhase = h.UltSpawnAccum = 0f;
        h.Pos = Vector2.Zero;
        h.Vel = Vector2.Zero;
        h.AimDir = Vector2.Right;
        h.FacingAngle = 0f;
        h.Hp = 120f;
        h.MaxHp = 120f;
        h.Intent = 55f;
        h.Level = 1;
        h.Xp = 0f;
        h.XpToNext = 26f;
        h.DamageMult = 1.0f;
        h.RangeMult = 1.0f;
        h.CooldownMult = 1.0f;
        h.MoveSpeedMult = 1.0f;
        h.CritChance = 0.16f;
        h.ComboStep = 0;
        h.ComboResetTimer = 0f;
        h.AttackCooldown = 0f;
        h.AttackAnimTimer = 0f;
        h.ActiveSwing = null;
        h.HeavyCooldown = 0f;
        h.DashCooldown = 0f;
        h.DashTimer = 0f;
        h.InvulnTimer = 0f;
        h.HurtFlashTimer = 0f;
        h.FlyingCooldown = 0f;
        h.UltActiveTimer = 0f;
        h.Squash = 1f;
        h.CrouchOffset = 0f;
        h.FootstepTimer = 0f;
        h.LungeTimer = 0f;
        h.RibbonA.Reset(Vector2.Zero);
        h.RibbonB.Reset(Vector2.Zero);
        h.Ponytail.Reset(Vector2.Zero);

        // Clean starter build: Light ReturnEdge, Heavy Lantern, Dash Thunder, Flying ReturnEdge
        World.Manual.SetSingle(ActionSlot.Light, SwordSchool.ReturnEdge);
        World.Manual.SetSingle(ActionSlot.Heavy, SwordSchool.Lantern);
        World.Manual.SetSingle(ActionSlot.Dash, SwordSchool.Thunder);
        World.Manual.SetSingle(ActionSlot.Flying, SwordSchool.ReturnEdge);

        World.ActiveBoss = null;
        World.BossSpawned = false;
        World.Victory = false;
        World.ElapsedTime = 0f;
        World.HitstopTimer = 0f;
        World.ShakeTrauma = 0f;
        World.ShakeDirBias = Vector2.Zero;
        World.ShakeOffset = Vector2.Zero;
        World.CameraPos = Vector2.Zero;
        World.KillCount = 0;
        World.ComboKills = 0;
        World.ComboKillTimer = 0f;
        World.SpawnTimer = 0.6f;
        World.SurgePhase = 0f;
        World.GameOver = false;
        World.ManualOpen = false;
        _simBacklog = 0;
        ClearCombatInput(false);
        SampledEdges = ConsumedEdges = LostEdges = 0;
        PresentedTime = ScaledTime = DiscardedTime = HitstopTime = PausedTime = SettledTime = 0;
        LogicTicks = CatchUpDrops = Rejoins = 0;

        ResetPractice();
        SpawnRingPack(14, 340f, 520f, includeCharger: false, includeBrute: false);
    }

    public void ApplyPreset(int presetIndex)
    {
        if (!Lab || presetIndex < 1 || presetIndex > 6) return;
        var m = World.Manual;
        SwordSchool first = presetIndex switch
        {
            2 or 6 => SwordSchool.Thunder, 3 => SwordSchool.Lantern, _ => SwordSchool.ReturnEdge
        };
        for (int s = 0; s < 4; s++) m.SetSingle((ActionSlot)s, first);
        if (presetIndex >= 4)
        {
            SwordSchool second = presetIndex == 4 ? SwordSchool.Thunder : SwordSchool.Lantern;
            m.SetSingle(ActionSlot.Dash, second);
            m.AddSchool(ActionSlot.Flying, second);
        }
        RestartTrial();
        World.EmitAudio("chime");
    }

    public void SummonBossNow()
    {
        if (!Lab || World.BossSpawned || World.GameOver || World.Victory) return;
        Meter.PackSize = 0;
        SpawnBoss();
    }

    // Edges survive a render frame that does not run a logic tick. The next tick consumes each edge once.
    public void CaptureEdge(InputFrame input) => Merge(input);

    public void ClearCombatInput(bool recordLoss = true)
    {
        if (recordLoss) LostEdges += PendingEdges;
        _v12RenderEdges = default;
        _v12FrameCommands = null;
        _v12ClientRecallAge = null;
        _edgeLight = _edgeHeavy = _edgeDash = _edgeFlying = _edgeUlt = false;
        _dashLocked = false;
        _levelLight = false;
        _dashMove = _lockedDash = _aimLight = _aimHeavy = _aimFlying = _aimUlt = _aimDash = Vector2.Zero;
        _bufLight = _bufHeavy = _bufFlying = _bufUlt = Vector2.Zero;
        World.LightBufferTimer = World.HeavyBufferTimer = World.DashBufferTimer =
            World.FlyingBufferTimer = World.UltBufferTimer = 0f;
    }

    public void Step(double rawDt, InputFrame input)
    {
        if (World.Victory || World.GameOver) World.ManualOpen = false;
        else if (NeedsStarter) World.ManualOpen = true;
        if (World.ManualOpen)
        {
            if (rawDt > 0) PausedTime += rawDt;
            if (_simBacklog > 0)
            {
                DiscardedTime += _simBacklog;
                _simBacklog = 0;
            }
            ClearCombatInput(true);
            return;
        }
        if (World.GameOver || World.Victory)
        {
            ClearCombatInput(true);
            RunSteps(rawDt, false);
            return;
        }
        Merge(input);
        RunSteps(rawDt, true);
    }

    private void RunSteps(double wallDt, bool useLatchedEdges)
    {
        if (wallDt <= 0) return;
        PresentedTime += wallDt;
        double scaled = Lab && Slow ? wallDt * 0.25 : wallDt;
        ScaledTime += scaled;
        _simBacklog += scaled;
        int steps = 0;
        while (_simBacklog >= FixedStep && steps < MaxCatchUpSteps)
        {
            _simBacklog -= FixedStep;
            var tick = useLatchedEdges && steps == 0 ? Consume() : Held();
            steps++;
            LogicTicks++;
            StepFixed((float)FixedStep, tick);
            if (World.ManualOpen || V12StopFixedTicks)
            {
                DiscardedTime += _simBacklog;
                _simBacklog = 0;
                ClearCombatInput(true);
                break;
            }
        }
        if (_simBacklog >= FixedStep)
        {
            double extra = Math.Floor(_simBacklog / FixedStep + 1e-9);
            if (extra >= 1)
            {
                DiscardedTime += extra * FixedStep;
                CatchUpDrops++;
                _simBacklog -= extra * FixedStep;
            }
        }
        if (Math.Abs(_simBacklog) < 1e-9) _simBacklog = 0;
    }

    private void Merge(InputFrame input)
    {
        _levelMove = input.Move;
        _levelAim = input.AimDir;
        _levelLight = input.LightHeld;
        if (V12Enabled)
        {
            _v12Pointer = input.AimWorld ?? (World.Hero.Pos + input.AimDir * 300f);
            _v12RecallHeld = input.RecallHeld;
            _v12FrameCommands = V12PlayerInput.Append(_v12FrameCommands,input.SwordCommands);
            _v12ClientRecallAge = input.SwordRecallHeldSeconds;
            // Preserve the first aim per command until a fixed step consumes the edge.
            _v12RenderEdges = _v12RenderEdges with
            {
                FireAim = !_edgeLight && input.LightPressed ? input.FireAim ?? _v12Pointer : _v12RenderEdges.FireAim,
                RecallAim = !_edgeHeavy && input.HeavyPressed ? input.RecallAim ?? _v12Pointer : _v12RenderEdges.RecallAim,
                SteerAim = !_edgeFlying && input.FlyingPressed ? input.SteerAim ?? _v12Pointer : _v12RenderEdges.SteerAim,
                DashAim = !_edgeDash && input.DashPressed ? input.DashAim ?? _v12Pointer : _v12RenderEdges.DashAim,
                DashMove = !_edgeDash && input.DashPressed ? input.DashMove ?? input.Move : _v12RenderEdges.DashMove,
                BurstAim = !_edgeUlt && input.UltPressed ? input.BurstAim ?? _v12Pointer : _v12RenderEdges.BurstAim
            };
        }
        Note(input.LightPressed, ref _edgeLight, input.AimDir, 0, input.Move);
        Note(input.HeavyPressed, ref _edgeHeavy, input.AimDir, 1, input.Move);
        Note(input.FlyingPressed, ref _edgeFlying, input.AimDir, 2, input.Move);
        Note(input.UltPressed, ref _edgeUlt, input.AimDir, 3, input.Move);
        Note(input.DashPressed, ref _edgeDash, input.AimDir, 4, input.Move);
    }

    private void Note(bool pressed, ref bool slot, Vector2 aim, int kind, Vector2 move)
    {
        if (!pressed || slot) return;
        slot = true;
        SampledEdges++;
        if (aim.LengthSquared() > 0.01f)
        {
            if (kind == 0) _aimLight = aim;
            else if (kind == 1) _aimHeavy = aim;
            else if (kind == 2) _aimFlying = aim;
            else if (kind == 3) _aimUlt = aim;
            else _aimDash = aim;
        }
        if (kind != 4) return;
        _lockedDash = move.LengthSquared() > 0.01f ? move : aim;
        _dashLocked = true;
    }

    private InputFrame Consume()
    {
        ConsumedEdges += PendingEdges;
        var frame = new InputFrame
        {
            Move = _levelMove,
            AimDir = _levelAim,
            LightHeld = _levelLight,
            LightPressed = _edgeLight,
            HeavyPressed = _edgeHeavy,
            DashPressed = _edgeDash,
            FlyingPressed = _edgeFlying,
            UltPressed = _edgeUlt,
            AimWorld = V12Enabled ? _v12Pointer : null,
            RecallHeld = V12Enabled && _v12RecallHeld,
            FireAim = _v12RenderEdges.FireAim,
            RecallAim = _v12RenderEdges.RecallAim,
            SteerAim = _v12RenderEdges.SteerAim,
            DashAim = _v12RenderEdges.DashAim,
            DashMove = _v12RenderEdges.DashMove,
            BurstAim = _v12RenderEdges.BurstAim,
            SwordCommands = _v12FrameCommands,
            SwordRecallHeldSeconds = _v12ClientRecallAge
        };
        _v12RenderEdges = default;
        _v12FrameCommands = null;
        _edgeLight = _edgeHeavy = _edgeDash = _edgeFlying = _edgeUlt = false;
        return frame;
    }

    private InputFrame Held() => new()
    {
        Move = _levelMove,
        AimDir = _levelAim,
        LightHeld = _levelLight,
        AimWorld = V12Enabled ? _v12Pointer : null,
        RecallHeld = V12Enabled && _v12RecallHeld,
        SwordCommands = _v12FrameCommands == null ? null : Array.Empty<V12SwordCommand>(),
        SwordRecallHeldSeconds = _v12ClientRecallAge
    };

    private void StepFixed(float rawDt, InputFrame input)
    {
        float dt = rawDt;
        _presentationCrit = false;
        _presentationHeavyKill = false;
        _presentationKills = 0;
        UpdateShake(dt);

        if (World.GameOver || World.Victory)
        {
            SettledTime += rawDt;
            UpdateVfxOnly(dt * 0.65f);
            UpdateCamera(rawDt);
            return;
        }

        if (V12Enabled)
        {
            if (V12StopFixedTicks) return;
            V12ReadFixedInput(input, World.HitstopTimer > 0 ? rawDt : 0f);
        }
        // Legacy diagnostics retain the legacy input buffer. V1.2 has only one dispatcher.
        if (!V12Enabled && input.LightPressed) { World.LightBufferTimer = 0.16f; _bufLight = _aimLight; }
        if (!V12Enabled && input.HeavyPressed) { World.HeavyBufferTimer = 0.18f; _bufHeavy = _aimHeavy; }
        if (!V12Enabled && input.DashPressed)
        {
            World.DashBufferTimer = 0.18f;
            _dashMove = _dashLocked ? _lockedDash : input.Move;
            if (_dashMove.LengthSquared() <= .01f) _dashMove = _aimDash.LengthSquared() > .01f ? _aimDash : input.AimDir;
        }
        if (!V12Enabled && input.FlyingPressed) { World.FlyingBufferTimer = 0.18f; _bufFlying = _aimFlying; }
        if (!V12Enabled && input.UltPressed) { World.UltBufferTimer = 0.20f; _bufUlt = _aimUlt; }

        if (V12Enabled) V12Clock?.FixedCombatTick();
        else AdvanceJourneyClock();
        if (World.HitstopTimer > 0f)
        {
            World.HitstopTimer = Mathf.Max(0f, World.HitstopTimer - rawDt);
            HitstopTime += rawDt;
            UpdateCamera(rawDt);
            return;
        }

        World.ElapsedTime += dt;

        World.LightBufferTimer = Mathf.Max(0f, World.LightBufferTimer - dt);
        World.HeavyBufferTimer = Mathf.Max(0f, World.HeavyBufferTimer - dt);
        World.DashBufferTimer = Mathf.Max(0f, World.DashBufferTimer - dt);
        World.FlyingBufferTimer = Mathf.Max(0f, World.FlyingBufferTimer - dt);
        World.UltBufferTimer = Mathf.Max(0f, World.UltBufferTimer - dt);

        if (World.ComboKillTimer > 0f)
        {
            World.ComboKillTimer -= dt;
            if (World.ComboKillTimer <= 0f) World.ComboKills = 0;
        }

        UpdateScheduled(dt);
        UpdateHero(dt, input);
        UpdateCounter(dt);
        UpdateFormation(dt);
        UpdateUltimate(dt);
        if (V12Enabled) V12BeforeEnemies?.Invoke();
        else if (Journey != null) AdvanceJourneyWorld();
        else if (!Lab || Reinforcements) UpdateHordeDirector(dt);
        UpdateEnemies(dt);
        UpdateEnemyShots(dt);
        UpdateWaves(dt);
        UpdateFlyingSwords(dt);
        UpdateThunderMines(dt);
        UpdateFireRings(dt);
        UpdateShadowEchoes(dt);
        UpdateXpOrbs(dt);
        UpdateVfxOnly(dt);
        if (_presentationKills > 0)
            World.EmitAudio(_presentationHeavyKill || _presentationKills >= 4 ? "kill_heavy" : "kill");
        if (Lab && Reinforcements) Meter.PackSize = 0;
        Meter.Sample(World);
        UpdateCamera(rawDt);
        if (V12Enabled) V12FinishFixedTick();
    }

    private void UpdateShake(float dt)
    {
        if (World.ShakeTrauma > 0f)
        {
            World.ShakeTrauma = Mathf.Max(0f, World.ShakeTrauma - dt * 3.1f);
            float mag = World.ShakeTrauma * World.ShakeTrauma * 16f;
            float angle = (float)(_fx.NextDouble() * Math.PI * 2.0);
            Vector2 jitter = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (mag * 0.1f);
            Vector2 punch = World.ShakeDirBias * (mag * 1.15f * Mathf.Sin(World.ShakeTrauma * 18f));
            World.ShakeOffset = punch + jitter;
            World.ShakeDirBias = World.ShakeDirBias.Lerp(Vector2.Zero, 1f - Mathf.Exp(-10f * dt));
        }
        else
        {
            World.ShakeOffset = Vector2.Zero;
        }
    }

    private void AddDirectionalShake(Vector2 dir, float trauma)
    {
        if (World.ReduceShake) trauma *= 0.12f;
        float room = 1f - World.ShakeTrauma;
        World.ShakeTrauma = Mathf.Min(1f, World.ShakeTrauma + trauma * (0.42f + 0.58f * room));
        if (dir.LengthSquared() > 0.01f)
            World.ShakeDirBias = dir.Normalized();
    }

    private void UpdateCamera(float dt)
    {
        // Automatic targeting must not pull the camera from side to side.
        Vector2 lookAhead = World.Hero.AimDir * (AutoSlash ? 0f : 58f) + World.Hero.Vel * 0.12f;
        Vector2 target = World.Hero.Pos + lookAhead;
        float t = 1f - Mathf.Exp(-8.0f * dt);
        World.CameraPos = World.CameraPos.Lerp(target, t);
    }

    private void Schedule(float delay, Action action) => _scheduled.Add((delay, action));

    private void UpdateScheduled(float dt)
    {
        for (int i = _scheduled.Count - 1; i >= 0; i--)
        {
            var item = _scheduled[i];
            float rem = item.delay - dt;
            if (rem <= 0f)
            {
                _scheduled.RemoveAt(i);
                _delayedActions.Add(item.action);
            }
            else
            {
                _scheduled[i] = (rem, item.action);
            }
        }
        if (_delayedActions.Count > 0)
        {
            for (int i = 0; i < _delayedActions.Count; i++)
                _delayedActions[i]();
            _delayedActions.Clear();
        }
    }

    private void UpdateHero(float dt, InputFrame input)
    {
        var h = World.Hero;
        h.BreathPhase += dt * 3.1f;
        h.AttackCooldown = Mathf.Max(0f, h.AttackCooldown - dt);
        h.AttackAnimTimer = Mathf.Max(0f, h.AttackAnimTimer - dt);
        h.HeavyCooldown = Mathf.Max(0f, h.HeavyCooldown - dt);
        h.DashCooldown = Mathf.Max(0f, h.DashCooldown - dt);
        h.FlyingCooldown = Mathf.Max(0f, h.FlyingCooldown - dt);
        h.InvulnTimer = Mathf.Max(0f, h.InvulnTimer - dt);
        h.HurtFlashTimer = Mathf.Max(0f, h.HurtFlashTimer - dt);
        h.ComboResetTimer = Mathf.Max(0f, h.ComboResetTimer - dt);
        if (h.ComboResetTimer <= 0f) h.ComboStep = 0;

        bool manualAim = input.LightHeld || World.LightBufferTimer > 0 || World.HeavyBufferTimer > 0 ||
            World.FlyingBufferTimer > 0 || World.DashBufferTimer > 0;
        bool autoReady = AutoSlash && !manualAim && h.AttackCooldown <= 0 && h.DashTimer <= 0;
        var nearby = autoReady ? FindTarget(152f * h.RangeMult + 12f, true) : null;
        if (nearby != null && nearby.Pos.DistanceSquaredTo(h.Pos) > .01f)
            h.AimDir = (nearby.Pos - h.Pos).Normalized();
        else if ((!V12Enabled || h.AttackAnimTimer <= 0 && h.DashTimer <= 0) &&
            (manualAim || !AutoSlash) && input.AimDir.LengthSquared() > 0.01f)
            h.AimDir = input.AimDir.Normalized();
        else if (h.AttackAnimTimer <= 0 && (!V12Enabled || h.DashTimer <= 0) && input.Move.LengthSquared() > 0.01f)
            h.AimDir = input.Move.Normalized();

        if (!V12Enabled) h.FacingAngle = Mathf.LerpAngle(h.FacingAngle, h.AimDir.Angle(), 1f - Mathf.Exp(-20f * dt));
        h.Squash = Mathf.Lerp(h.Squash, 1f, 1f - Mathf.Exp(-15f * dt));

        if (V12Enabled)
        {
            V12DispatchActions?.Invoke(dt, _v12BufferedInput);
            _v12BufferedInput = default;
            if (h.DashTimer > 0) h.AimDir = h.DashDir;
            h.FacingAngle = h.DashTimer > 0 || h.AttackAnimTimer > 0
                ? h.AimDir.Angle() : Mathf.LerpAngle(h.FacingAngle,h.AimDir.Angle(),1f-Mathf.Exp(-20f*dt));
        }
        else if (!World.ManualOpen)
        {
            EvaluateAutoSkills(input.Move, manualAim);
            if (World.UltBufferTimer > 0f && h.Intent >= h.MaxIntent && h.UltActiveTimer <= 0f)
            {
                World.UltBufferTimer = 0f;
                if (_bufUlt.LengthSquared() > 0.01f) h.AimDir = _bufUlt;
                ExecuteUltimate();
            }
            if (World.DashBufferTimer > 0f && h.DashCooldown <= 0f && h.DashTimer <= 0f)
            {
                World.DashBufferTimer = 0f;
                ExecuteDash(_dashMove);
            }
            // Let the player see the formation before passive projectiles consume the entire pack.
            // Manual E always takes priority. The hold expires even if melee is out of reach.
            bool forming = Next != null && _cooldown <= 0 && _reserveTime < 2.6f;
            if (forming && FindTarget(510f) != null) _reserveTime += dt;
            if (h.FlyingCooldown <= 0f && (World.FlyingBufferTimer > 0f ||
                (AutoFlying && !forming && World.Form == null &&
                 (AutoSlash || input.LightHeld || input.LightPressed) && FindTarget(510f) != null && !HoldLearnedAutoE())))
            {
                bool automatic = World.FlyingBufferTimer <= 0f;
                if (!automatic && _bufFlying.LengthSquared() > 0.01f) h.AimDir = _bufFlying;
                World.FlyingBufferTimer = 0f;
                ExecuteFlyingSwords(automatic);
            }
            if (World.HeavyBufferTimer > 0f && h.HeavyCooldown <= 0f && h.DashTimer <= 0f)
            {
                World.HeavyBufferTimer = 0f;
                if (_bufHeavy.LengthSquared() > 0.01f) h.AimDir = _bufHeavy;
                ExecuteHeavySlash();
            }
            if ((World.LightBufferTimer > 0f || input.LightHeld || nearby != null) && h.AttackCooldown <= 0f && h.DashTimer <= 0f)
            {
                bool pressed = World.LightBufferTimer > 0f || input.LightPressed;
                if (pressed && _bufLight.LengthSquared() > 0.01f) h.AimDir = _bufLight;
                World.LightBufferTimer = 0f;
                ExecuteLightSlash(nearby != null);
            }
        }

        if (V12Enabled ? V12Swords.Roaming + V12Swords.Anchored > 0 : h.HeavyCooldown <= 0f) Meter.HeavyReady += dt;
        if (V12Enabled ? V12Swords.Roaming > 0 : h.FlyingCooldown <= 0f) Meter.FlyingReady += dt;
        // Movement + running crouch & rhythmic footsteps (Warm Snow 0.267s step cadence!)
        if (h.DashTimer > 0f)
        {
            h.DashTimer -= dt;
            h.Vel = h.DashDir * ((V12Enabled ? V12DashSpeed : 1140f) * h.MoveSpeedMult);
            h.Pos += h.Vel * dt;
            h.CrouchOffset = Mathf.Lerp(h.CrouchOffset, 7.5f, 1f - Mathf.Exp(-22f * dt));

            if (_fx.NextDouble() < dt * 36f)
            {
                var snap = new Vector2[h.RibbonA.Points.Length];
                Array.Copy(h.RibbonA.Points, snap, snap.Length);
                World.Afterimages.Add(new DashAfterimage
                {
                    Pos = h.Pos,
                    FacingAngle = h.FacingAngle,
                    Age = 0f,
                    Duration = 0.24f,
                    RibbonSnapshot = snap,
                    Tint = SwordManual.SchoolPrimary(World.Manual.Primary(ActionSlot.Dash))
                });
            }
        }
        else
        {
            float baseSpeed = (V12Enabled ? V12WalkSpeed : 385f) * h.MoveSpeedMult * (V13ProofArena?.WalkScale ?? 1f);
            // Subtle speed trim during active swing so footwork feels grounded, not skating
            if (h.AttackAnimTimer > 0.04f) baseSpeed *= 0.62f;

            Vector2 desiredVel = input.Move.LengthSquared() > 0.01f
                ? input.Move.Normalized() * baseSpeed
                : Vector2.Zero;

            if (h.LungeTimer > 0f)
            {
                h.LungeTimer -= dt;
                desiredVel += h.LungeVel;
                h.LungeVel = h.LungeVel.Lerp(Vector2.Zero, 1f - Mathf.Exp(-15f * dt));
            }

            float accel = desiredVel.LengthSquared() > 1f ? 19f : 15f;
            h.Vel = h.Vel.Lerp(desiredVel, V12Enabled ? V12MoveBlend(dt, desiredVel.LengthSquared() > 1f) : 1f - Mathf.Exp(-accel * dt));
            Vector2 step = h.Vel * dt;
            if (WardBodyContactTrial && TryWardBodySlide(h.Pos, step, out var slid, out var outward))
            {
                step = slid;
                h.Vel -= outward * Mathf.Min(0f, h.Vel.Dot(outward));
            }
            h.Pos += step;

            float spd = h.Vel.Length();
            bool running = spd > 55f && h.AttackAnimTimer <= 0.02f;
            float targetCrouch = h.AttackAnimTimer > 0f ? 6.5f : (running ? 4.2f : 0f);
            h.CrouchOffset = Mathf.Lerp(h.CrouchOffset, targetCrouch, 1f - Mathf.Exp(-16f * dt));

            // Foot travel continues through auto slashes; sound cadence stays independent.
            if (spd > 15f) h.WalkPhase += dt * spd * 0.047f;
            if (running)
            {
                h.FootstepTimer -= dt;
                if (h.FootstepTimer <= 0f)
                {
                    h.FootstepTimer = 0.265f; // Warm Snow run step cadence (~0.267s)
                    World.EmitAudio("step");
                }
            }
            else
            {
                h.FootstepTimer = Mathf.Min(h.FootstepTimer, 0.08f);
            }
        }

        // Twin iconic red hair ribbons + high ponytail Verlet physics
        Vector2 headAnchor = h.Pos + new Vector2(0f, -26f + h.CrouchOffset * 0.7f) - h.AimDir * 3f;
        float sway = Mathf.Sin(World.ElapsedTime * 5.2f) * 32f;
        float sway2 = Mathf.Cos(World.ElapsedTime * 6.4f + 1.1f) * 36f;
        Vector2 baseWind = new Vector2(-52f, 22f) - h.Vel * 0.42f;
        if (h.AttackAnimTimer > h.AttackAnimDuration * 0.62f)
            baseWind += -h.AimDir * 260f + new Vector2(0f, 48f);
        h.Ponytail.Update(headAnchor + new Vector2(0f, -3f), baseWind * 0.6f + new Vector2(0f, sway * 0.35f), dt);
        h.RibbonA.Update(headAnchor + new Vector2(-3f, -2f), baseWind + new Vector2(sway * 0.5f, sway), dt);
        h.RibbonB.Update(headAnchor + new Vector2(3f, -1f), baseWind * 1.12f + new Vector2(-sway2 * 0.4f, sway2), dt);
    }

    private void ExecuteLightSlash(bool automatic)
    {
        Meter.Cast(HitSource.Light, automatic);
        UseCounterIfReady(automatic);
        var h = World.Hero;
        var schools = World.Manual.GetAll(ActionSlot.Light);
        var primary = World.Manual.Primary(ActionSlot.Light);

        int step = h.ComboStep;
        bool isFinisher = step == 3;
        h.ComboStep = (step + 1) % 4;
        h.ComboResetTimer = 0.92f;

        ReadOnlySpan<float> cdTable = [0.20f, 0.24f, 0.19f, 0.36f];
        ReadOnlySpan<float> animTable = [0.18f, 0.22f, 0.17f, 0.34f];
        h.AttackCooldown = cdTable[step];
        h.AttackAnimDuration = animTable[step];
        h.AttackAnimTimer = animTable[step];
        h.LastSwingSign = (step & 1) == 0 ? 1 : -1;
        h.SwingKind = step;
        h.Squash = isFinisher ? 1.18f : (step == 2 ? 1.08f : 1.04f);

        // Crisp body lunge forward into the swing
        if (!automatic)
        {
            h.LungeTimer = isFinisher ? 0.11f : 0.075f;
            h.LungeVel = h.AimDir * (isFinisher ? 390f : (step == 2 ? 270f : 210f));
        }

        float centerAngle = h.AimDir.Angle();
        float baseRadius = step switch { 0 => 144f, 1 => 154f, 2 => 162f, _ => 196f };
        float radius = baseRadius * h.RangeMult;
        float arcSpan = step switch { 0 => Mathf.DegToRad(148f), 1 => Mathf.DegToRad(160f), 2 => Mathf.DegToRad(175f), _ => Mathf.DegToRad(330f) };
        float baseDamage = step switch { 0 => 24f, 1 => 28f, 2 => 32f, _ => 54f };
        float damage = baseDamage * h.DamageMult;

        Vector2 slashPos = h.Pos + h.AimDir * (isFinisher ? 12f : 22f);
        Vector2 swingDir = h.AimDir;

        // Primary slash + subtle layered secondary arc if multi-school socketed!
        World.Slashes.Add(new SlashArcVfx
        {
            IsBasicSlash = true,
            Pos = slashPos,
            CenterAngle = centerAngle,
            ArcSpan = arcSpan,
            Radius = radius,
            Thickness = isFinisher ? 46f : 32f,
            SwingSign = h.LastSwingSign,
            School = primary,
            Age = 0f,
            Duration = isFinisher ? 0.30f : 0.20f,
            IsHeavy = isFinisher
        });
        h.ActiveSwing = World.Slashes[^1];
        for (int sIdx = 1; sIdx < schools.Count; sIdx++)
        {
            World.Slashes.Add(new SlashArcVfx
            {
                IsBasicSlash = true,
                Pos = slashPos,
                CenterAngle = centerAngle,
                ArcSpan = arcSpan * 0.92f,
                Radius = radius * (1.03f + sIdx * 0.04f),
                Thickness = 18f,
                SwingSign = h.LastSwingSign,
                School = schools[sIdx],
                Age = 0f,
                Duration = 0.21f,
                IsShadow = true
            });
        }

        World.EmitAudio(isFinisher ? "slash_heavy" : primary switch
        {
            SwordSchool.Thunder => "slash_thunder",
            SwordSchool.Lantern => "slash_lantern",
            _ => "slash_edge"
        });

        // Formations still resolve before the hit. A ready automatic fourth
        // only waits in this tick if the direct hit could earn manual Wind.
        bool awaitFollow = isFinisher && FinishCombo(automatic, CanAwaitSwordWindFourth(automatic));
        float lightBefore = Meter.Damage[(int)HitSource.Light];
        int hits = ApplyArcDamage(
            h.Pos + h.AimDir * 14f,
            centerAngle,
            arcSpan,
            radius + 14f,
            damage,
            isFinisher ? 440f : (automatic ? 115f : 185f),
            schools,
            out int kills,
            automatic: automatic);

        bool paidLight = Meter.Damage[(int)HitSource.Light] > lightBefore;
        if (paidLight && HasSecondVerse(SwordSchool.Thunder)) _chargedUntil = World.ElapsedTime + 3f;
        ObserveSwordWindLight(automatic, paidLight);
        if (awaitFollow && AutoHeavy && !SwordWindAutoProtected && !World.GameOver && !World.Victory &&
            h.Hp > 0f && World.Form == null && h.HeavyCooldown <= 0f)
            ExecuteHeavySlash(true);
        if (hits > 0) OnInkCast(ActionSlot.Light, swingDir, automatic);
        if (hits == 0) Meter.LightMisses++;
        if (hits > 0)
        {
            AddDirectionalShake(swingDir, isFinisher ? 0.2f : 0.07f);
            if (isFinisher || kills >= 3)
                World.HitstopTimer = Mathf.Max(World.HitstopTimer, isFinisher ? 0.052f : 0.030f);
            if (!_presentationCrit)
                World.EmitAudio(isFinisher ? "hit_heavy" : "hit");
        }

        if (isFinisher)
        {
            World.ShockRings.Add(new ShockRingVfx
            {
                Pos = h.Pos,
                StartRadius = 24f,
                EndRadius = radius * 1.05f,
                Age = 0f,
                Duration = 0.26f,
                Color = SwordManual.SchoolPrimary(primary),
                Width = 3.2f,
                ArcCenter = centerAngle,
                ArcSpan = arcSpan * 0.72f
            });
        }

        // ReturnEdge multi-slot synergy: echoing jade shadow-slash!
        if (World.Manual.Has(ActionSlot.Light, SwordSchool.ReturnEdge))
        {
            Vector2 echoPos = h.Pos + h.AimDir * 30f;
            int echoSign = -h.LastSwingSign;
            var echoList = new List<SwordSchool>(schools);
            Schedule(0.11f, () =>
            {
                World.Slashes.Add(new SlashArcVfx
                {
                    IsBasicSlash = true,
                    Pos = echoPos,
                    CenterAngle = centerAngle,
                    ArcSpan = arcSpan * 0.92f,
                    Radius = radius * 1.06f,
                    Thickness = 22f,
                    SwingSign = echoSign,
                    School = SwordSchool.ReturnEdge,
                    Age = 0f,
                    Duration = 0.20f,
                    IsShadow = true
                });
                ApplyArcDamage(echoPos, centerAngle, arcSpan, radius * 1.08f, damage * 0.56f, 150f, echoList, out _, triggerChain: false, source: HitSource.Echo, automatic: automatic);
            });
        }
    }

    private void ExecuteHeavySlash(bool followThrough = false, bool independent = false)
    {
        bool automatic = followThrough || independent;
        Meter.Cast(HitSource.Heavy, automatic);
        var h = World.Hero;
        // Sample the paid pair before this cast spends the original shared charge.
        bool outgoingWind = !automatic && SwordWindReady;
        var primary = World.Manual.Primary(ActionSlot.Heavy);
        bool hasReturn = World.Manual.Has(ActionSlot.Heavy, SwordSchool.ReturnEdge);
        bool hasThunder = World.Manual.Has(ActionSlot.Heavy, SwordSchool.Thunder);
        bool hasLantern = World.Manual.Has(ActionSlot.Heavy, SwordSchool.Lantern);

        h.HeavyCooldown = h.HeavyMaxCooldown * h.CooldownMult;
        ClearSwordWindCharge();
        if (!followThrough)
        {
            h.AttackCooldown = 0.24f;
            h.AttackAnimDuration = 0.28f;
            h.AttackAnimTimer = 0.28f;
            h.LastSwingSign = -h.LastSwingSign;
            h.SwingKind = 4;
            h.Squash = 1.16f;
            if (!independent) { h.LungeTimer = outgoingWind ? 0f : 0.11f; h.LungeVel = h.AimDir * 360f; }
        }

        float angle = h.AimDir.Angle();
        World.Slashes.Add(new SlashArcVfx
        {
            Pos = h.Pos + h.AimDir * 24f,
            CenterAngle = angle,
            ArcSpan = Mathf.DegToRad(175f),
            Radius = 185f * h.RangeMult,
            Thickness = 46f,
            SwingSign = h.LastSwingSign,
            School = primary,
            Age = 0f,
            Duration = 0.30f,
            IsHeavy = true
        });

        if (!followThrough) h.ActiveSwing = World.Slashes[^1];

        World.ShockRings.Add(new ShockRingVfx
        {
            Pos = h.Pos + h.AimDir * 26f,
            StartRadius = 24f,
            EndRadius = 165f * h.RangeMult,
            Age = 0f,
            Duration = 0.24f,
            Color = SwordManual.SchoolPrimary(primary),
            Width = 3.4f,
            ArcCenter = angle,
            ArcSpan = Mathf.DegToRad(150f)
        });

        float dmg = 72f * h.DamageMult;
        float rad = (hasLantern ? 142f : 128f) * h.RangeMult;

        bool recall = RecallReady;
        var volley = new Volley((hasReturn ? 2 : 1) + (recall ? 1 : 0));
        if (hasReturn)
        {
            SpawnCrescentWave(volley, h.Pos + h.AimDir * 28f, h.AimDir.Rotated(-0.14f), primary, hasThunder, hasLantern, dmg * 0.78f, rad * 0.92f, automatic);
            SpawnCrescentWave(volley, h.Pos + h.AimDir * 28f, h.AimDir.Rotated(0.14f), primary, hasThunder, hasLantern, dmg * 0.78f, rad * 0.92f, automatic);
        }
        else
        {
            SpawnCrescentWave(volley, h.Pos + h.AimDir * 28f, h.AimDir, primary, hasThunder, hasLantern, dmg, rad, automatic);
        }

        if (outgoingWind) TagSwordWind(volley);
        ReleaseSecondVerse(volley, recall, automatic);
        AddDirectionalShake(h.AimDir, 0.36f);
        World.EmitAudio("heavy");
        OnInkCast(ActionSlot.Heavy, h.AimDir, automatic);
    }

    private void SpawnCrescentWave(Volley volley, Vector2 pos, Vector2 dir, SwordSchool school, bool hasThunder, bool hasLantern, float damage, float radius, bool automatic)
    {
        World.Waves.Add(new WaveProjectile
        {
            Volley = volley,
            Pos = pos,
            Dir = dir.Normalized(),
            Speed = 880f,
            Radius = radius,
            Damage = damage,
            Age = 0f,
            Duration = 0.74f,
            School = school,
            HasThunder = hasThunder,
            HasLantern = hasLantern,
            Automatic = automatic,
            TrailSpawnTimer = 0.05f
        });
    }

    private void ExecuteDash(Vector2 moveInput, bool automatic = false)
    {
        Meter.Cast(HitSource.Step, automatic);
        var h = World.Hero;
        var primary = World.Manual.Primary(ActionSlot.Dash);
        bool hasReturn = World.Manual.Has(ActionSlot.Dash, SwordSchool.ReturnEdge);
        bool hasThunder = World.Manual.Has(ActionSlot.Dash, SwordSchool.Thunder);
        bool hasLantern = World.Manual.Has(ActionSlot.Dash, SwordSchool.Lantern);

        ArmCounterDodge();
        h.DashCooldown = h.DashMaxCooldown * h.CooldownMult;
        h.DashTimer = 0.16f;
        h.InvulnTimer = Mathf.Max(h.InvulnTimer, 0.32f);
        h.DashDir = moveInput.LengthSquared() > 0.01f ? moveInput.Normalized() : h.AimDir;
        h.Squash = 0.76f;

        Vector2 startPos = h.Pos;
        Vector2 dashDir = h.DashDir;

        World.EmitAudio("dash");
        SpawnBurstParticles(startPos, SwordManual.SchoolPrimary(primary), 10, 220f, additive: true);

        OnInkCast(ActionSlot.Dash, dashDir, automatic);
        PlantEmber(startPos, automatic);
        if (hasThunder)
        {
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Schedule(idx * 0.055f, () =>
                {
                    World.ThunderMines.Add(new ThunderMineState
                    {
                        Pos = World.Hero.Pos,
                        Age = 0f,
                        Duration = 5.2f,
                        Radius = 120f * World.Hero.RangeMult,
                        Automatic = automatic,
                        Damage = 52f * World.Hero.DamageMult
                    });
                    World.ShockRings.Add(new ShockRingVfx
                    {
                        Pos = World.Hero.Pos,
                        StartRadius = 8f,
                        EndRadius = 42f,
                        Age = 0f,
                        Duration = 0.22f,
                        Color = SwordManual.SchoolPrimary(SwordSchool.Thunder),
                        Width = 3f
                    });
                });
            }
        }

        if (hasReturn)
        {
            // Shadow clone retraces & slashes — if Dash ALSO has Thunder, the clone detonates the thunder trail!
            World.ShadowEchoes.Add(new ShadowEchoState
            {
                Pos = startPos + dashDir * 38f,
                FacingAngle = dashDir.Angle(),
                Age = 0f,
                TriggerTime = 0.22f,
                Duration = 0.56f,
                HasThunder = hasThunder,
                HasLantern = hasLantern,
                Automatic = automatic
            });
        }

        if (hasLantern)
        {
            World.FireRings.Add(new FireRingState
            {
                Pos = startPos,
                Radius = 140f * h.RangeMult,
                Age = 0f,
                Duration = 3.2f,
                TickTimer = 0.1f,
                DamagePerTick = 20f * h.DamageMult,
                Automatic = automatic,
                HealHeroInside = true
            });
        }
    }

    private void ExecuteFlyingSwords(bool automatic)
    {
        _learnedAutoEDeadline = 0;
        Meter.Cast(HitSource.Flying, automatic);
        var h = World.Hero;
        var primary = World.Manual.Primary(ActionSlot.Flying);
        bool hasReturn = World.Manual.Has(ActionSlot.Flying, SwordSchool.ReturnEdge);
        bool hasThunder = World.Manual.Has(ActionSlot.Flying, SwordSchool.Thunder);
        bool hasLantern = World.Manual.Has(ActionSlot.Flying, SwordSchool.Lantern);

        h.FlyingCooldown = h.FlyingMaxCooldown * h.CooldownMult;
        // An empty E slot is a directional opener. A real socketed card keeps its original fan.
        bool bare = World.Manual.CardsActive && World.Manual.EquippedCards(ActionSlot.Flying).Count == 0;
        int count = bare ? 1 : hasReturn ? 8 : 5;
        OnInkCast(ActionSlot.Flying, h.AimDir, automatic);

        World.EmitAudio("flying");
        World.ShockRings.Add(new ShockRingVfx
        {
            Pos = h.Pos,
            StartRadius = 20f,
            EndRadius = 96f,
            Age = 0f,
            Duration = 0.22f,
            Color = SwordManual.SchoolPrimary(primary),
            Width = 3.5f
        });

        var volley = new Volley(count);
        for (int i = 0; i < count; i++)
        {
            float spread = (i - (count - 1) * 0.5f) * 0.34f;
            Vector2 dir = h.AimDir.Rotated(spread);
            var sw = new FlyingSwordState
            {
                Volley = volley,
                AimLocked = bare,
                Pos = h.Pos + dir * 32f,
                Vel = dir * 840f,
                Angle = dir.Angle(),
                Age = 0f,
                Duration = 1.2f,
                Damage = (hasReturn ? 28f : 36f) * h.DamageMult,
                PiercesLeft = bare ? BareFlightPaidBudget : hasReturn ? 4 : 3,
                School = primary,
                HasThunder = hasThunder,
                HasLantern = hasLantern,
                Automatic = automatic
            };
            for (int t = 0; t < sw.Trail.Length; t++) sw.Trail[t] = sw.Pos;
            World.FlyingSwords.Add(sw);
        }
    }

    private void ExecuteUltimate(bool automatic = false)
    {
        Meter.Cast(HitSource.Ult, automatic);
        _ultWasAutomatic = automatic;
        var h = World.Hero;
        h.Intent = 0f;
        h.UltActiveTimer = 2.05f;
        h.UltSpawnAccum = 0f;
        h.InvulnTimer = Mathf.Max(h.InvulnTimer, 1.1f);
        h.Squash = 1.35f;

        SealInkUltimate();
        var school = InkUltimatePalette();
        OnInkCast(ActionSlot.Ultimate, h.AimDir, automatic);
        World.HitstopTimer = 0.075f;
        AddDirectionalShake(Vector2.Down, 0.70f);
        World.EmitAudio("ult");

        World.ShockRings.Add(new ShockRingVfx
        {
            Pos = h.Pos,
            StartRadius = 28f,
            EndRadius = 480f,
            Age = 0f,
            Duration = 0.52f,
            Color = SwordManual.SchoolPrimary(school),
            Width = 8f
        });
        AddCallout(h.Pos + new Vector2(0, -76), "万剑归宗", SwordManual.SchoolCore(school), 1.55f);
    }

    private void UpdateUltimate(float dt)
    {
        var h = World.Hero;
        if (h.UltActiveTimer > 0f)
        {
            h.UltActiveTimer -= dt;
            h.UltSpawnAccum += dt;
            var school = InkUltimatePalette();

            while (h.UltSpawnAccum >= 0.068f)
            {
                h.UltSpawnAccum -= 0.068f;
                Vector2 target;
                if (World.Enemies.Count > 0 && World.Rng.NextDouble() < 0.72)
                {
                    var e = World.Enemies[World.Rng.Next(World.Enemies.Count)];
                    target = e.Pos + RandomInsideCircle(48f);
                }
                else
                {
                    target = h.Pos + RandomInsideCircle(390f);
                }

                World.UltDrops.Add(new UltSwordDrop
                {
                    TargetPos = target,
                    Age = 0f,
                    FallTime = 0.16f,
                    LingerTime = 0.42f,
                    Tilt = (float)(_fx.NextDouble() * 0.24 - 0.12),
                    School = school,
                    Automatic = _ultWasAutomatic,
                    AppliedSchools = _castUltSchools
                });
            }
        }

        for (int i = World.UltDrops.Count - 1; i >= 0; i--)
        {
            var drop = World.UltDrops[i];
            drop.Age += dt;
            if (!drop.Impacted && drop.Age >= drop.FallTime)
            {
                drop.Impacted = true;
                World.EmitAudio("slash");
                AddDirectionalShake(Vector2.Down, 0.16f);
                World.ShockRings.Add(new ShockRingVfx
                {
                    Pos = drop.TargetPos,
                    StartRadius = 12f,
                    EndRadius = 120f,
                    Age = 0f,
                    Duration = 0.26f,
                    Color = SwordManual.SchoolPrimary(drop.School),
                    Width = 4f
                });
                SpawnBurstParticles(drop.TargetPos, SwordManual.SchoolCore(drop.School), 8, 280f, additive: true);

                var singleSchool = drop.AppliedSchools ?? new[] { drop.School };
                for (int eIdx = 0; eIdx < World.Enemies.Count; eIdx++)
                {
                    var e = World.Enemies[eIdx];
                    if (e.Dead) continue;
                    if (e.Pos.DistanceSquaredTo(drop.TargetPos) <= (120f + e.Radius) * (120f + e.Radius))
                    {
                        Vector2 push = (e.Pos - drop.TargetPos).Normalized();
                        DamageEnemy(e, 68f * h.DamageMult, push * 320f, Mathf.Pi * 0.5f, singleSchool, grantIntent: false, triggerChain: true, source: HitSource.Ult, automatic: drop.Automatic);
                    }
                }
            }

            if (drop.Age >= drop.FallTime + drop.LingerTime)
                World.UltDrops.RemoveAt(i);
        }
    }

    private int ApplyArcDamage(
        Vector2 origin,
        float centerAngle,
        float arcSpan,
        float radius,
        float damage,
        float knockback,
        IReadOnlyList<SwordSchool> schools,
        out int kills,
        bool triggerChain = true, HitSource source = HitSource.Light, bool automatic = false)
    {
        int hits = 0;
        kills = 0;
        float halfArc = arcSpan * 0.5f;

        for (int m = 0; m < World.ThunderMines.Count; m++)
        {
            var mine = World.ThunderMines[m];
            if (!mine.Detonated && mine.Pos.DistanceTo(origin) <= radius + 28f)
                DetonateThunderMine(mine);
        }

        for (int i = 0; i < World.Enemies.Count; i++)
        {
            var e = World.Enemies[i];
            if (e.Dead) continue;

            Vector2 toEnemy = e.Pos - origin;
            float dist = toEnemy.Length();
            if (dist > radius + e.Radius) continue;

            float angleDiff = Mathf.Abs(Mathf.Wrap(toEnemy.Angle() - centerAngle, -Mathf.Pi, Mathf.Pi));
            if (dist > 36f && angleDiff > halfArc) continue;

            Vector2 kbDir = dist > 0.01f ? toEnemy / dist : Vector2.FromAngle(centerAngle);
            bool killed = DamageEnemy(e, damage, kbDir * knockback, centerAngle, schools, grantIntent: true, triggerChain: triggerChain, source: source, automatic: automatic);
            hits++;
            if (killed) kills++;
        }

        return hits;
    }

    private bool DamageEnemy(
        EnemyState e,
        float damage,
        Vector2 knockback,
        float impactAngle,
        IReadOnlyList<SwordSchool> schools,
        bool grantIntent,
        bool triggerChain, HitSource source = HitSource.Chain, bool automatic = false, WaveProjectile? windCause = null)
    {
        if (e.Dead || e.Hp <= 0f) return false;

        bool isCrit = World.Rng.NextDouble() < World.Hero.CritChance;
        float finalDmg = isCrit ? damage * 1.55f : damage;
        SwordSchool primary = schools.Count > 0 ? schools[0] : SwordSchool.ReturnEdge;

        finalDmg = V12Enabled
            ? (V12JudgeDamage?.Invoke(e, finalDmg) ?? finalDmg)
            : JudgeJourneyBlow(e, finalDmg, source);
        if(finalDmg<=0f)return false;
        Meter.Hit(source, e.Hp, finalDmg, automatic);
        bool fellFromWind = source == HitSource.Heavy && windCause != null && IsSwordWind(windCause)
            && finalDmg >= e.Hp && e.Kind == EnemyKind.Wisp && e.TelegraphTimer <= 0f && e.ChargeTimer <= 0f;
        e.Hp -= finalDmg;
        bool tick = source == HitSource.Burn || source == HitSource.Ring;
        Vector2 dir = knockback.LengthSquared() > 1f ? knockback.Normalized() : Vector2.FromAngle(impactAngle);
        bool meaty = !tick && (isCrit || source == HitSource.Heavy || knockback.Length() >= 360f);
        float kbResist = e.Kind == EnemyKind.Boss ? 0.08f : (e.Kind == EnemyKind.Brute ? 0.28f : 1.0f);
        e.KnockbackVel += knockback * kbResist;
        e.StaggerTimer = Mathf.Max(e.StaggerTimer, e.Kind == EnemyKind.Boss ? 0.0f : (e.Kind == EnemyKind.Brute ? 0.04f : 0.09f));

        if (!tick)
        {
            float weight = e.Kind switch
            {
                EnemyKind.Boss => 0.2f,
                EnemyKind.Brute => 0.4f,
                EnemyKind.Charger => 0.75f,
                _ => 1f
            };
            if (e.TelegraphTimer > 0f || e.ChargeTimer > 0f) weight *= 0.3f;
            e.HitFlashTimer = isCrit ? 0.05f : 0.034f;
            e.HitDir = dir;
            e.HitCut = impactAngle;
            e.HitReact = 1f;
            float kick = (isCrit ? 9f : meaty ? 7f : 4.5f) * weight;
            float cap = e.Kind == EnemyKind.Boss ? 3.2f : e.Kind == EnemyKind.Brute ? 5.5f : 10f;
            e.HitOffset = (e.HitOffset * 0.4f + dir * kick).LimitLength(cap);
            e.Squash = Mathf.Max(0.92f, 1f - 0.06f * weight);
            if (isCrit && !_presentationCrit)
            {
                _presentationCrit = true;
                World.EmitAudio("hit_crit");
            }
        }

        Vector2 contact = e.Pos - dir * (e.Radius * 0.58f) + new Vector2(0f, -7f);
        if (!tick && World.HitFlashes.Count < 90)
        {
            _ = _fx.NextDouble();
            World.HitFlashes.Add(new HitFlashVfx
            {
                Pos = contact,
                AutoFlight = source == HitSource.Flying && automatic,
                Angle = impactAngle,
                Size = isCrit ? 28f : meaty ? 22f : 16f,
                Age = 0f,
                Duration = isCrit ? 0.11f : 0.07f,
                Tint = isCrit ? new Color(1f, 0.92f, 0.62f) : SwordManual.SchoolPrimary(primary),
                IsCrit = isCrit
            });
        }

        SpawnDamageNumber(e.Pos + new Vector2((float)(_fx.NextDouble() * 16 - 8), -22f), Mathf.RoundToInt(finalDmg), primary, isCrit, e.Id, source, meaty);

        if (!tick)
        {
            int drops = World.LowVfx ? 2 : isCrit ? 5 : 3;
            SpawnBurstParticles(contact, new Color(0.05f, 0.04f, 0.07f, 0.9f), drops, 240f, additive: false, dir);
            SpawnBurstParticles(contact, isCrit ? new Color(1f, 0.9f, 0.55f) : SwordManual.SchoolPrimary(primary), isCrit ? drops : Math.Max(2, drops - 1), 280f, additive: true, dir);
        }

        if (grantIntent)
            World.Hero.Intent = Mathf.Min(World.Hero.MaxIntent, World.Hero.Intent + (e.Kind == EnemyKind.Boss ? 2.2f : 1.4f));

        // Apply ALL socketed school effects!
        bool hasLantern = false;
        bool hasThunder = false;
        for (int s = 0; s < schools.Count; s++)
        {
            if (schools[s] == SwordSchool.Lantern) hasLantern = true;
            if (schools[s] == SwordSchool.Thunder) hasThunder = true;
        }

        if (hasLantern && (!V12Enabled || source != HitSource.Burn))
        {
            e.BurnTimer = 3.2f;
            if (V12Enabled) e.V12BurnAutomatic = automatic;
            if (e.BurnTickTimer <= 0f) e.BurnTickTimer = 0.35f;
        }
        if (hasThunder && triggerChain)
        {
            e.ThunderMarked = true;
            TriggerChainLightning(e, 2, finalDmg * 0.48f);
        }

        if (e.Hp <= 0f)
        {
            KillEnemy(e, primary, tick ? Vector2.Zero : dir, tick, fellFromWind, automatic);
            return true;
        }
        return false;
    }

    private static string DamageText(int dmg, bool isCrit)
    {
        if ((uint)dmg < 480)
        {
            var table = isCrit ? CritDamage : PlainDamage;
            return table[dmg] ??= isCrit ? dmg + "!" : dmg.ToString();
        }
        return isCrit ? dmg + "!" : dmg.ToString();
    }

    private void SpawnDamageNumber(Vector2 pos, int dmg, SwordSchool school, bool isCrit, int enemyId, HitSource source, bool meaty)
    {
        if (!World.ShowNumbers) return;
        bool mergeable = source is HitSource.Burn or HitSource.Ring or HitSource.Chain or HitSource.Lotus;
        if (mergeable)
        {
            for (int i = World.DamageNumbers.Count - 1; i >= 0 && i >= World.DamageNumbers.Count - 16; i--)
            {
                var existing = World.DamageNumbers[i];
                if (existing.EnemyId == enemyId && existing.Mergeable && existing.Source == source && existing.Age < 0.28f)
                {
                    existing.Amount += dmg;
                    existing.Text = DamageText(existing.Amount, false);
                    existing.Age = 0f;
                    existing.Pos = pos;
                    return;
                }
            }
        }

        int cap = World.LowVfx ? 16 : 32;
        while (World.DamageNumbers.Count >= cap)
        {
            int drop = 0;
            for (int i = 0; i < World.DamageNumbers.Count; i++)
            {
                if (!World.DamageNumbers[i].IsCrit) { drop = i; break; }
            }
            _numberPool.Push(World.DamageNumbers[drop]);
            World.DamageNumbers.RemoveAt(drop);
        }

        Vector2 away = pos - World.Hero.Pos;
        if (away.LengthSquared() < 36f * 36f && away.LengthSquared() > 1f)
            pos += away.Normalized() * 26f;

        var number = _numberPool.Count > 0 ? _numberPool.Pop() : new DamageNumber();
        number.Pos = pos;
        number.Vel = new Vector2((float)(_fx.NextDouble() * 28 - 14), isCrit ? -92f : -64f);
        number.Text = DamageText(dmg, isCrit);
        number.Color = isCrit ? new Color(1.0f, 0.86f, 0.36f) : mergeable ? new Color(1f, 0.62f, 0.32f, 0.8f) : SwordManual.SchoolCore(school);
        number.Age = 0f;
        number.Duration = isCrit ? 0.5f : mergeable ? 0.3f : 0.36f;
        number.Scale = isCrit ? 1.15f : meaty ? 1.0f : 0.78f;
        number.IsCrit = isCrit;
        number.Meaty = meaty;
        number.Mergeable = mergeable;
        number.EnemyId = enemyId;
        number.Amount = dmg;
        number.Source = source;
        World.DamageNumbers.Add(number);
    }

    private void KillEnemy(EnemyState e, SwordSchool killerSchool, Vector2 knockDir, bool burned, bool fellFromWind = false, bool automatic = false)
    {
        if (e.Dead) return;
        e.Dead = true;
        _windActorDrifts.Remove(e.Id);
        World.KillCount++;
        OnJourneyKill(e);
        World.ComboKills++;
        World.ComboKillTimer = 2.6f;

        float intentGain = e.Kind == EnemyKind.Boss ? 40f : (e.Kind == EnemyKind.Brute ? 12f : (e.Kind == EnemyKind.Charger ? 5.5f : 3.2f));
        World.Hero.Intent = Mathf.Min(World.Hero.MaxIntent, World.Hero.Intent + intentGain);

        // Ink-dissolve death silhouette (Warm Snow BloodDissolve inspired!)
        if (World.Corpses.Count > 55)
        {
            _windCorpseDrifts.Remove(World.Corpses[0]);
            World.Corpses.RemoveAt(0);
        }
        World.Corpses.Add(new DissolvingCorpse
        {
            Kind = e.Kind,
            Pos = e.Pos,
            Radius = e.Radius,
            FacingX = e.FacingX,
            Age = 0f,
            Duration = e.Kind == EnemyKind.Boss ? 0.90f : e.Kind == EnemyKind.Brute ? 0.46f : 0.26f,
            KnockDir = knockDir,
            Burned = burned,
            RimColor = SwordManual.SchoolPrimary(killerSchool)
        });
        if (fellFromWind) _windCorpseDrifts[World.Corpses[^1]] = knockDir;
        if (e.Kind == EnemyKind.Brute) _presentationHeavyKill = true;
        if (e.Kind != EnemyKind.Boss) _presentationKills++;

        // Drop magnetized Spirit XP Orbs!
        int orbCount = e.Kind == EnemyKind.Boss ? 14 : (e.Kind == EnemyKind.Brute ? 5 : (e.Kind == EnemyKind.Charger ? 2 : 1));
        float orbVal = e.Kind == EnemyKind.Brute ? 4.8f : 2.6f;
        for (int o = 0; V13ProofArena == null && o < orbCount; o++)
        {
            if (World.XpOrbs.Count > 150)
            {
                // The visual orb cap is not a reward cap. Bank overflow for the wave's safe point.
                if (V12Enabled) _v12DeferredXp += (orbCount - o) * orbVal;
                break;
            }
            float a = (float)(World.Rng.NextDouble() * Math.PI * 2.0);
            World.XpOrbs.Add(new XpOrb
            {
                Pos = e.Pos,
                Vel = Vector2.FromAngle(a) * (95f + (float)World.Rng.NextDouble() * 110f),
                Value = orbVal
            });
        }

        if (World.Stains.Count > 130) World.Stains.RemoveAt(0);
        World.Stains.Add(new InkStain
        {
            Pos = e.Pos,
            Radius = e.Radius * (e.Kind == EnemyKind.Brute || e.Kind == EnemyKind.Boss ? 2.2f : 1.65f),
            Angle = !burned ? knockDir.Angle() : (float)(_fx.NextDouble() * Math.PI * 2.0),
            Age = 0f,
            MaxAge = 16f,
            Color = new Color(0.04f, 0.03f, 0.06f, 0.72f),
            Seed = _fx.Next(1, 9999)
        });

        int crowd = World.Corpses.Count;
        int inkCount = crowd > 28 ? 3 : e.Kind == EnemyKind.Brute ? 10 : 5;
        int sparkCount = crowd > 28 ? 2 : e.Kind == EnemyKind.Brute ? 8 : 4;
        Vector2 spray = burned ? Vector2.Up : knockDir;
        SpawnBurstParticles(e.Pos, new Color(0.06f, 0.05f, 0.09f, 0.95f), inkCount, 260f, additive: false, spray);
        SpawnBurstParticles(e.Pos, SwordManual.SchoolPrimary(killerSchool), sparkCount, 300f, additive: true, spray);

        if (e.Kind == EnemyKind.Boss)
        {
            World.ActiveBoss = null;
            if (!World.GameOver && !V12Enabled) World.Victory = true;
            World.HitstopTimer = 0.14f;
            AddDirectionalShake(Vector2.Down, 0.9f);
            if (V12Enabled) _v12BossFallPosition = e.Pos;
            else
            {
                World.EmitAudio("ult");
                AddCallout(e.Pos + new Vector2(0, -64), "镇关妖将伏诛 · 破关！", new Color(1f, 0.88f, 0.42f), 1.6f);
            }
        }
        else if (e.Kind == EnemyKind.Brute)
        {
            World.HitstopTimer = Mathf.Max(World.HitstopTimer, 0.065f);
            AddDirectionalShake(knockDir, 0.45f);
            // The split silhouette and heavy kill cue already identify the kill.
            // Reserve floating text for abilities, progression and encounter changes.
        }

        // A paid strike can detonate a marked enemy, but a death proc cannot start
        // another death proc. Physical blade hits are not capped by visual effects.
        if (V12Enabled && _v12DeathProcDepth > 0) return;
        if (V12Enabled) _v12DeathProcDepth++;
        try
        {
            if (e.BurnTimer > 0f && !World.GameOver)
            {
                float radius = 114f * World.Hero.RangeMult;
                ClaimLanternBloom(e.Pos, radius);
                TriggerLotusExplosion(e.Pos, radius, 36f * World.Hero.DamageMult, V12Enabled && automatic);
            }
            if (e.ThunderMarked)
                TriggerChainLightning(e, 2, 26f * World.Hero.DamageMult);
        }
        finally { if (V12Enabled) _v12DeathProcDepth--; }
    }

    private void UpdateXpOrbs(float dt)
    {
        var h = World.Hero;
        float magnetDistSq = 215f * 215f;

        for (int i = World.XpOrbs.Count - 1; i >= 0; i--)
        {
            var orb = World.XpOrbs[i];
            orb.Age += dt;

            Vector2 toHero = h.Pos - orb.Pos;
            float dSq = toHero.LengthSquared();
            if (dSq < magnetDistSq || orb.Age > 6.5f)
                orb.Magnetized = true;

            if (orb.Magnetized)
            {
                float dist = Mathf.Sqrt(Mathf.Max(0.01f, dSq));
                orb.Vel = orb.Vel.Lerp((toHero / dist) * 760f, 1f - Mathf.Exp(-11f * dt));
            }
            else
            {
                orb.Vel = orb.Vel.Lerp(Vector2.Zero, 1f - Mathf.Exp(-6.5f * dt));
            }

            orb.Pos += orb.Vel * dt;

            if (dSq <= 28f * 28f)
            {
                World.XpOrbs.RemoveAt(i);
                World.EmitAudio("xp");
                AwardOrbXp(orb.Value);
            }
        }
    }

    private void AwardOrbXp(float value)
    {
        var h = World.Hero;
        h.Xp += value;
        while (h.Xp >= h.XpToNext)
        {
            h.Xp -= h.XpToNext;
            h.Level++;
            h.XpToNext = V12Enabled && V12LevelCost != null
                ? V12LevelCost(h.Level)
                : GrowthActive ? InkGrowthCurve.CostToNext(h.Level) : Mathf.Round(h.XpToNext * 1.32f + 14f);
            if (V12Enabled) V12LevelReached?.Invoke(h.Level);
            else if (!Lab)
            {
                if (GrowthActive) QueueGrowth(h.Level);
                else
                {
                    Insight++;
                    World.EmitAudio("levelup");
                    AddCallout(h.Pos + Vector2.Up * 64, "悟道 +1   ·   Tab 参悟", new Color(.6f, 1f, .8f));
                }
            }
        }
    }

    internal void V12CollectRemainingXp()
    {
        if (!V12Enabled) return;
        // Keep accumulation order identical to UpdateXpOrbs.
        for (int i = World.XpOrbs.Count - 1; i >= 0; i--)
            AwardOrbXp(World.XpOrbs[i].Value);
        World.XpOrbs.Clear();
        if (_v12DeferredXp > 0) { AwardOrbXp(_v12DeferredXp); _v12DeferredXp = 0; }
    }

    private void TriggerChainLightning(EnemyState source, int jumps, float dmg)
    {
        Span<int> visited = stackalloc int[jumps + 1];
        int visitedCount = 1;
        visited[0] = source.Id;
        Vector2 from = source.Pos;
        for (int j = 0; j < jumps; j++)
        {
            EnemyState? best = null;
            float bestDistSq = 265f * 265f;
            for (int i = 0; i < World.Enemies.Count; i++)
            {
                var cand = World.Enemies[i];
                if (cand.Dead) continue;
                bool seen = false;
                for (int v = 0; v < visitedCount; v++)
                    if (visited[v] == cand.Id) { seen = true; break; }
                if (seen) continue;
                float dSq = cand.Pos.DistanceSquaredTo(from);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = cand;
                }
            }
            if (best == null) break;
            visited[visitedCount++] = best.Id;
            SpawnLightningBolt(from, best.Pos, 4.2f, SwordManual.SchoolPrimary(SwordSchool.Thunder));
            DamageEnemy(best, dmg, (best.Pos - from).Normalized() * 120f, (best.Pos - from).Angle(), ThunderOnly, grantIntent: false, triggerChain: false, source: HitSource.Chain);
            from = best.Pos;
        }
        World.EmitAudio("thunder");
    }

    private void TriggerLotusExplosion(Vector2 center, float radius, float dmg, bool automatic = false)
    {
        World.ShockRings.Add(new ShockRingVfx
        {
            Lotus = true,
            Pos = center,
            StartRadius = 10f,
            EndRadius = radius,
            Age = 0f,
            Duration = 0.25f,
            Color = SwordManual.SchoolPrimary(SwordSchool.Lantern),
            Width = 5f
        });
        SpawnBurstParticles(center, SwordManual.SchoolCore(SwordSchool.Lantern), 10, 290f, additive: true);
        World.EmitAudio("fire");

        // Splash may detonate enemies already burning, but cannot prime a new chain by itself.
        for (int i = 0; i < World.Enemies.Count; i++)
        {
            var e = World.Enemies[i];
            if (e.Dead) continue;
            if (e.Pos.DistanceSquaredTo(center) <= (radius + e.Radius) * (radius + e.Radius))
            {
                Vector2 dir = (e.Pos - center).Normalized();
                DamageEnemy(e, dmg, dir * 210f, dir.Angle(), Pure, grantIntent: false, triggerChain: false, source: HitSource.Lotus, automatic: automatic);
            }
        }
    }

    private void DetonateThunderMine(ThunderMineState mine)
    {
        if (mine.Detonated) return;
        mine.Detonated = true;
        World.EmitAudio("thunder");
        AddDirectionalShake(Vector2.Down, 0.24f);

        SpawnLightningBolt(mine.Pos + new Vector2((float)(_fx.NextDouble() * 40 - 20), -260f), mine.Pos, 6.0f, SwordManual.SchoolCore(SwordSchool.Thunder));
        World.ShockRings.Add(new ShockRingVfx
        {
            Pos = mine.Pos,
            StartRadius = 14f,
            EndRadius = mine.Radius * 1.15f,
            Age = 0f,
            Duration = 0.26f,
            Color = SwordManual.SchoolPrimary(SwordSchool.Thunder),
            Width = 5f
        });
        SpawnBurstParticles(mine.Pos, SwordManual.SchoolPrimary(SwordSchool.Thunder), 12, 320f, additive: true);

        for (int i = 0; i < World.Enemies.Count; i++)
        {
            var e = World.Enemies[i];
            if (e.Dead) continue;
            if (e.Pos.DistanceSquaredTo(mine.Pos) <= (mine.Radius + e.Radius) * (mine.Radius + e.Radius))
            {
                Vector2 dir = (e.Pos - mine.Pos).Normalized();
                DamageEnemy(e, mine.Damage, dir * 280f, dir.Angle(), ThunderOnly, grantIntent: true, triggerChain: false, source: HitSource.Step, automatic: mine.Automatic);
            }
        }

        for (int m = 0; m < World.ThunderMines.Count; m++)
        {
            var other = World.ThunderMines[m];
            if (!other.Detonated && other.Pos.DistanceTo(mine.Pos) <= 195f)
            {
                var targetMine = other;
                SpawnLightningBolt(mine.Pos, targetMine.Pos, 4.5f, SwordManual.SchoolPrimary(SwordSchool.Thunder));
                Schedule(0.07f, () => DetonateThunderMine(targetMine));
            }
        }
    }

    private void SpawnLightningBolt(Vector2 a, Vector2 b, float width, Color tint)
    {
        const int segs = 6;
        var pts = new Vector2[segs + 1];
        Vector2 delta = b - a;
        Vector2 perp = new Vector2(-delta.Y, delta.X).Normalized();
        float jag = Mathf.Min(34f, delta.Length() * 0.16f);

        pts[0] = a;
        pts[segs] = b;
        for (int i = 1; i < segs; i++)
        {
            float t = (float)i / segs;
            float offset = (float)(_fx.NextDouble() * 2.0 - 1.0) * jag;
            pts[i] = a.Lerp(b, t) + perp * offset;
        }

        World.LightningBolts.Add(new LightningBoltVfx
        {
            Points = pts,
            Age = 0f,
            Duration = 0.18f,
            Width = width,
            Tint = tint
        });
    }

    private void UpdateWaves(float dt)
    {
        for (int i = World.Waves.Count - 1; i >= 0; i--)
        {
            var w = World.Waves[i];
            w.Age += dt;
            w.Pos += w.Dir * w.Speed * dt;
            GrowSwordWind(w);
            w.TrailSpawnTimer -= dt;

            if (w.TrailSpawnTimer <= 0f)
            {
                w.TrailSpawnTimer = 0.08f;
                SpawnBurstParticles(w.Pos, SwordManual.SchoolPrimary(w.School), 2, 110f, additive: true);
                if (w.HasLantern)
                {
                    World.FireRings.Add(new FireRingState
                    {
                        Pos = w.Pos,
                        Radius = 74f * World.Hero.RangeMult,
                        Age = 0f,
                        Duration = 1.6f,
                        TickTimer = 0.05f,
                        DamagePerTick = 16f * World.Hero.DamageMult,
                        HealHeroInside = false
                    });
                }
                if (w.HasThunder)
                {
                    SpawnLightningBolt(w.Pos + new Vector2(0, -180f), w.Pos, 4.5f, SwordManual.SchoolPrimary(SwordSchool.Thunder));
                }
            }

            for (int m = 0; m < World.ThunderMines.Count; m++)
            {
                var mine = World.ThunderMines[m];
                if (!mine.Detonated && mine.Pos.DistanceTo(w.Pos) <= w.Radius * 0.85f)
                    DetonateThunderMine(mine);
            }

            _waveSchools.Clear();
            _waveSchools.Add(w.School);
            if (w.HasThunder && !_waveSchools.Contains(SwordSchool.Thunder)) _waveSchools.Add(SwordSchool.Thunder);
            if (w.HasLantern && !_waveSchools.Contains(SwordSchool.Lantern)) _waveSchools.Add(SwordSchool.Lantern);

            for (int eIdx = 0; eIdx < World.Enemies.Count; eIdx++)
            {
                var e = World.Enemies[eIdx];
                if (e.Dead || w.HitIds.Contains(e.Id)) continue;
                if (e.Pos.DistanceSquaredTo(w.Pos) <= (w.Radius * 0.72f + e.Radius) * (w.Radius * 0.72f + e.Radius))
                {
                    int seen = w.HitIds.Count;
                    w.HitIds.Add(e.Id);
                    if (IsSwordWind(w))
                    {
                        float before = e.Hp;
                        Vector2 push = SwordWindPush(w, e);
                        DamageEnemy(e, w.Damage, push * 390f, push.Angle(), _waveSchools, grantIntent: true, triggerChain: true, source: HitSource.Heavy, automatic: w.Automatic, windCause: w);
                        TrackSwordWindHit(e, before, push);
                    }
                    else
                        DamageEnemy(e, w.Damage, w.Dir * 390f, w.Dir.Angle(), _waveSchools, grantIntent: true, triggerChain: true, source: HitSource.Heavy, automatic: w.Automatic);
                    if (seen == 0 && !_presentationCrit) World.EmitAudio("hit_heavy");
                }
            }

            if (w.Age >= w.Duration)
            {
                w.Volley.Finish(w.HitIds.Count > 0, Meter, HitSource.Heavy);
                _windRadii.Remove(w);
                World.Waves.RemoveAt(i);
            }
        }
    }

    private void UpdateFlyingSwords(float dt)
    {
        for (int i = World.FlyingSwords.Count - 1; i >= 0; i--)
        {
            var sw = World.FlyingSwords[i];
            if (sw.AimLocked)
            {
                if (StepBareFlight(sw, dt)) World.FlyingSwords.RemoveAt(i);
                continue;
            }
            sw.Age += dt;

            EnemyState? target = null;
            float bestDistSq = 580f * 580f;
            for (int eIdx = 0; eIdx < World.Enemies.Count; eIdx++)
            {
                var e = World.Enemies[eIdx];
                if (e.Dead || sw.HitIds.Contains(e.Id)) continue;
                float dSq = e.Pos.DistanceSquaredTo(sw.Pos);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    target = e;
                }
            }

            if (target != null)
            {
                Vector2 desiredDir = (target.Pos - sw.Pos).Normalized();
                Vector2 steered = sw.Vel.Normalized().Lerp(desiredDir, 1f - Mathf.Exp(-9.5f * dt)).Normalized();
                sw.Vel = steered * 980f;
            }

            sw.Pos += sw.Vel * dt;
            sw.Angle = sw.Vel.Angle();

            for (int t = sw.Trail.Length - 1; t >= 1; t--) sw.Trail[t] = sw.Trail[t - 1];
            sw.Trail[0] = sw.Pos;

            // DamageEnemy reads schools synchronously. Reuse the per-simulation scratch list.
            var list = _flightSchools;
            list.Clear();
            list.Add(sw.School);
            if (sw.HasThunder && !list.Contains(SwordSchool.Thunder)) list.Add(SwordSchool.Thunder);
            if (sw.HasLantern && !list.Contains(SwordSchool.Lantern)) list.Add(SwordSchool.Lantern);

            for (int eIdx = 0; eIdx < World.Enemies.Count; eIdx++)
            {
                var e = World.Enemies[eIdx];
                if (e.Dead || sw.HitIds.Contains(e.Id)) continue;
                if (e.Pos.DistanceSquaredTo(sw.Pos) <= (24f + e.Radius) * (24f + e.Radius))
                {
                    int seen = sw.HitIds.Count;
                    sw.HitIds.Add(e.Id);
                    sw.PiercesLeft--;
                    DamageEnemy(e, sw.Damage, sw.Vel.Normalized() * 170f, sw.Angle, list, grantIntent: true, triggerChain: sw.HasThunder, source: HitSource.Flying, automatic: sw.Automatic);
                    if (sw.HasLantern)
                        TriggerLotusExplosion(e.Pos, 88f * World.Hero.RangeMult, 24f * World.Hero.DamageMult);
                    if (seen == 0 && !_presentationCrit) World.EmitAudio("hit");
                    if (sw.PiercesLeft <= 0) break;
                }
            }

            if (sw.Age >= sw.Duration || sw.PiercesLeft <= 0)
            {
                sw.Volley.Finish(sw.HitIds.Count > 0, Meter, HitSource.Flying);
                World.FlyingSwords.RemoveAt(i);
            }
        }
    }

    private void UpdateThunderMines(float dt)
    {
        for (int i = World.ThunderMines.Count - 1; i >= 0; i--)
        {
            var mine = World.ThunderMines[i];
            mine.Age += dt;
            if (!mine.Detonated && mine.Age > 0.16f)
            {
                for (int eIdx = 0; eIdx < World.Enemies.Count; eIdx++)
                {
                    var e = World.Enemies[eIdx];
                    if (e.Dead) continue;
                    if (e.Pos.DistanceSquaredTo(mine.Pos) <= (62f + e.Radius) * (62f + e.Radius))
                    {
                        DetonateThunderMine(mine);
                        break;
                    }
                }
            }
            if (mine.Detonated || mine.Age >= mine.Duration)
                World.ThunderMines.RemoveAt(i);
        }
    }

    private void UpdateFireRings(float dt)
    {
        for (int i = World.FireRings.Count - 1; i >= 0; i--)
        {
            var ring = World.FireRings[i];
            ring.Age += dt;
            ring.TickTimer -= dt;
            if (ring.TickTimer <= 0f)
            {
                ring.TickTimer = 0.36f;
                BreatheInsideLamp(ring);

                for (int eIdx = 0; eIdx < World.Enemies.Count; eIdx++)
                {
                    var e = World.Enemies[eIdx];
                    if (e.Dead) continue;
                    if (e.Pos.DistanceSquaredTo(ring.Pos) <= (ring.Radius + e.Radius) * (ring.Radius + e.Radius))
                        DamageEnemy(e, ring.DamagePerTick, Vector2.Zero, 0f, LanternOnly, grantIntent: false, triggerChain: false, source: HitSource.Ring, automatic: ring.Automatic);
                }
            }
            if (ring.Age >= ring.Duration) World.FireRings.RemoveAt(i);
        }
    }

    private void UpdateShadowEchoes(float dt)
    {
        for (int i = World.ShadowEchoes.Count - 1; i >= 0; i--)
        {
            var echo = World.ShadowEchoes[i];
            echo.Age += dt;
            if (!echo.Triggered && echo.Age >= echo.TriggerTime)
            {
                echo.Triggered = true;
                float rad = 166f * World.Hero.RangeMult;
                World.Slashes.Add(new SlashArcVfx
                {
                    Pos = echo.Pos,
                    CenterAngle = echo.FacingAngle,
                    ArcSpan = Mathf.DegToRad(275f),
                    Radius = rad,
                    Thickness = 32f,
                    SwingSign = 1,
                    School = SwordSchool.ReturnEdge,
                    Age = 0f,
                    Duration = 0.25f,
                    IsShadow = true
                });
                World.EmitAudio("slash");
                var list = new List<SwordSchool> { SwordSchool.ReturnEdge };
                if (echo.HasThunder) list.Add(SwordSchool.Thunder);
                if (echo.HasLantern) list.Add(SwordSchool.Lantern);
                ApplyArcDamage(echo.Pos, echo.FacingAngle, Mathf.DegToRad(280f), rad + 12f, 44f * World.Hero.DamageMult, 240f, list, out _, triggerChain: echo.HasThunder, source: HitSource.Step, automatic: echo.Automatic);
            }
            if (echo.Age >= echo.Duration) World.ShadowEchoes.RemoveAt(i);
        }
    }

    private void UpdateHordeDirector(float dt)
    {
        RejoinAbandoned();
        // Trigger Boss at KillsToBoss!
        if (!Lab && !World.BossSpawned && World.KillCount >= World.KillsToBoss)
            SpawnBoss();

        World.SurgePhase += dt;
        World.SpawnTimer -= dt;

        float waveWave = Mathf.Sin(World.SurgePhase * 0.28f);
        // During Boss fight, keep a lighter stream of fodder so kill-based builds (Lantern/Thunder) still shine (L1!)
        int targetCap = World.ActiveBoss != null ? 18 : (waveWave > -0.35f ? 52 : 24);
        if (World.ElapsedTime > 30f && World.ActiveBoss == null) targetCap += 14;

        if (World.SpawnTimer <= 0f && World.Enemies.Count < targetCap)
        {
            bool surge = waveWave > 0.25f && World.ActiveBoss == null;
            int packSize = World.ActiveBoss != null ? 5 : (surge ? 9 : 5);
            bool allowCharger = World.ElapsedTime > 8f;
            bool allowBrute = World.ElapsedTime > 16f && World.ActiveBoss == null && CountBrutes() < 2;
            SpawnRingPack(packSize, 620f, 820f, allowCharger, allowBrute);
            World.SpawnTimer = World.ActiveBoss != null ? 3.2f : (surge ? 1.55f : 2.35f);
        }
    }

    // Abandoned enemies keep their id, health and status effects, and walk back in from outside the view.
    private void RejoinAbandoned()
    {
        var hero = World.Hero;
        Vector2 half = VisibleHalf.X > 1f ? VisibleHalf : new Vector2(640f, 360f);
        float viewRadius = half.Length() + 220f;
        float leashFloor = 1500f;
        Vector2 forward = hero.Vel.LengthSquared() > 1600f ? hero.Vel.Normalized()
            : (hero.AimDir.LengthSquared() > 0.01f ? hero.AimDir : Vector2.Right);
        var used = _rejoinScratch;
        used.Clear();
        for (int i = 0; i < World.Enemies.Count; i++)
        {
            var enemy = World.Enemies[i];
            if (enemy.Dead || enemy.Kind == EnemyKind.Boss || ReferenceEquals(enemy, World.ActiveBoss)) continue;
            if (enemy.TelegraphTimer > 0f || enemy.ChargeTimer > 0f || enemy.RejoinHold > 0f) continue;
            float leash = Mathf.Max(enemy.Kind == EnemyKind.Brute ? 2200f : leashFloor, viewRadius + 80f);
            if (enemy.Pos.DistanceSquaredTo(hero.Pos) <= leash * leash) continue;
            float spread = ((enemy.Id * 17) % 11 - 5) * 0.14f;
            float radius = viewRadius + 140f + (enemy.Id % 5) * 28f;
            Vector2 pos = hero.Pos + forward.Rotated(spread) * radius;
            for (int n = 0; n < used.Count; n++)
            {
                if (pos.DistanceSquaredTo(used[n]) < 42f * 42f)
                    pos += forward.Rotated(spread + 1.2f) * 48f;
            }
            if (pos.DistanceSquaredTo(hero.Pos) < (viewRadius + 80f) * (viewRadius + 80f))
                pos = hero.Pos + forward * (viewRadius + 160f);
            enemy.Pos = pos;
            enemy.Vel = Vector2.Zero;
            enemy.KnockbackVel = Vector2.Zero;
            enemy.RejoinHold = 2.4f;
            used.Add(pos);
            Rejoins++;
        }
    }

    private void SpawnBoss(Vector2? seam = null)
    {
        World.BossSpawned = true;
        Vector2 spawnPos = seam ?? (World.Hero.Pos + World.Hero.AimDir * 460f);
        var boss = new EnemyState
        {
            Id = World.NextEnemyId++,
            Kind = EnemyKind.Boss,
            Pos = spawnPos,
            Hp = 1650f,
            MaxHp = 1650f,
            Radius = 48f,
            Speed = 142f,
            AttackCooldown = 1.6f
        };
        Meter.Spawned++;
        World.Enemies.Add(boss);
        World.ActiveBoss = boss;
        World.ShockRings.Add(new ShockRingVfx
        {
            Pos = spawnPos,
            StartRadius = 30f,
            EndRadius = 360f,
            Age = 0f,
            Duration = 0.55f,
            Color = new Color(0.95f, 0.22f, 0.28f),
            Width = 8f
        });
        AddDirectionalShake(Vector2.Down, 0.55f);
        World.EmitAudio("boss");
        AddCallout(spawnPos + new Vector2(0, -82), "关底首领 · 墨渊镇关将 现身！", new Color(1.0f, 0.38f, 0.34f), 1.5f);
    }

    private int CountBrutes()
    {
        int c = 0;
        for (int i = 0; i < World.Enemies.Count; i++)
            if (!World.Enemies[i].Dead && World.Enemies[i].Kind == EnemyKind.Brute) c++;
        return c;
    }

    private void SpawnRingPack(int count, float minDist, float maxDist, bool includeCharger, bool includeBrute)
    {
        float clusterAngle = (float)(World.Rng.NextDouble() * Math.PI * 2.0);
        for (int i = 0; i < count; i++)
        {
            float a = clusterAngle + (float)(World.Rng.NextDouble() * 1.4 - 0.7);
            float r = Mathf.Lerp(minDist, maxDist, (float)World.Rng.NextDouble());
            Vector2 pos = World.Hero.Pos + Vector2.FromAngle(a) * r;

            EnemyKind kind = EnemyKind.Wisp;
            if (includeBrute && i == 0) kind = EnemyKind.Brute;
            else if (includeCharger && i % 4 == 1) kind = EnemyKind.Charger;

            Meter.Spawned++;
            World.Enemies.Add(CreateEnemy(kind, pos));
        }
    }

    private EnemyState CreateEnemy(EnemyKind kind, Vector2 pos)
    {
        int tier = Journey?.Tier ?? 0;
        float hpScale = 1f + tier * 0.45f;
        float spdScale = 1f + tier * 0.08f;
        float cdScale = Mathf.Max(0.72f, 1f - tier * 0.08f);
        return kind switch
        {
            EnemyKind.Charger => new EnemyState
            {
                Id = World.NextEnemyId++,
                Kind = EnemyKind.Charger,
                Pos = pos,
                Hp = 78f * hpScale,
                MaxHp = 78f * hpScale,
                Radius = 21f,
                Speed = 215f * spdScale,
                AttackCooldown = 1.15f * cdScale,
                WalkPhase = (float)(_fx.NextDouble() * 6.28)
            },
            EnemyKind.Brute => new EnemyState
            {
                Id = World.NextEnemyId++,
                Kind = EnemyKind.Brute,
                Pos = pos,
                Hp = 280f * hpScale,
                MaxHp = 280f * hpScale,
                Radius = 35f,
                Speed = 124f * spdScale,
                AttackCooldown = 1.45f * cdScale,
                WalkPhase = (float)(_fx.NextDouble() * 6.28)
            },
            _ => new EnemyState
            {
                Id = World.NextEnemyId++,
                Kind = EnemyKind.Wisp,
                Pos = pos,
                Hp = 42f * hpScale,
                MaxHp = 42f * hpScale,
                Radius = 17f,
                Speed = (168f + (float)(World.Rng.NextDouble() * 36.0)) * spdScale,
                AttackCooldown = 0.70f * cdScale,
                WalkPhase = (float)(_fx.NextDouble() * 6.28)
            }
        };
    }

    private void UpdateEnemies(float dt)
    {
        var hero = World.Hero;

        for (int i = World.Enemies.Count - 1; i >= 0; i--)
        {
            var e = World.Enemies[i];
            if (e.Dead)
            {
                World.Enemies.RemoveAt(i);
                continue;
            }

            e.RejoinHold = Mathf.Max(0f, e.RejoinHold - dt);
            e.HitFlashTimer = Mathf.Max(0f, e.HitFlashTimer - dt);
            e.HitReact = Mathf.Max(0f, e.HitReact - dt * 6.5f);
            e.HitOffset = e.HitOffset.Lerp(Vector2.Zero, 1f - Mathf.Exp(-16f * dt));
            e.StaggerTimer = Mathf.Max(0f, e.StaggerTimer - dt);
            e.AttackCooldown = Mathf.Max(0f, e.AttackCooldown - dt);
            e.Squash = Mathf.Lerp(e.Squash, 1f, 1f - Mathf.Exp(-14f * dt));

            if (e.BurnTimer > 0f)
            {
                e.BurnTimer -= dt;
                e.BurnTickTimer -= dt;
                if (e.BurnTickTimer <= 0f)
                {
                    e.BurnTickTimer = 0.42f;
                    DamageEnemy(e, 11f * hero.DamageMult, Vector2.Zero, 0f, LanternOnly, grantIntent: false, triggerChain: false, source: HitSource.Burn, automatic: V12Enabled && e.V12BurnAutomatic);
                    if (e.Dead) { World.Enemies.RemoveAt(i); continue; }
                }
            }

            Vector2 toHero = hero.Pos - e.Pos;
            float dist = toHero.Length();
            Vector2 dir = dist > 0.01f ? toHero / dist : Vector2.Right;
            if (Mathf.Abs(dir.X) > 0.08f) e.FacingX = dir.X > 0f ? 1f : -1f;

            if (e.TelegraphTimer > 0f)
            {
                e.TelegraphTimer -= dt;
                e.Vel = e.Vel.Lerp(Vector2.Zero, 1f - Mathf.Exp(-12f * dt));
                if (e.TelegraphTimer <= 0f)
                {
                    if (V12Enabled) e.Vel = e.KnockbackVel = Vector2.Zero;
                    ExecuteEnemyTelegraphedAttack(e, hero);
                }
            }
            else if (e.ChargeTimer > 0f)
            {
                float live = Math.Min(dt, e.ChargeTimer);
                e.ChargeTimer -= dt;
                float spd = e.Kind == EnemyKind.Boss ? 820f : 680f;
                if (V12Enabled)
                {
                    var traveled = e.ChargeDir * (spd * live);
                    e.Vel = traveled / dt;
                    e.KnockbackVel = Vector2.Zero;
                    if (V12CounterableCapsule(e.Pos, e.Pos + traveled, e.Radius + 22f))
                        DamageHero(e.Kind == EnemyKind.Boss ? 30f : 24f, e.ChargeDir * 300f, V12Hazard.Charge);
                }
                else
                {
                    e.Vel = e.ChargeDir * spd;
                    if (CounterableCircle(e.Pos, e.Radius + 22f))
                        DamageHero(e.Kind == EnemyKind.Boss ? 30f : 24f, e.ChargeDir * 300f, V12Hazard.Charge);
                }
            }
            else if (e.StaggerTimer <= 0f && e.StandOff)
            {
                if (e.AttackCooldown <= 0f && dist < 760f)
                {
                    e.AttackCooldown = 1.4f;
                    World.EnemyShots.Add(new EnemyWaveShot
                    {
                        Pos = e.Pos + dir * 28f,
                        Dir = dir,
                        Speed = 340f,
                        Radius = 16f,
                        Age = 0f,
                        Duration = 1.35f,
                        Damage = 9f, Hazard=V12Hazard.Archer
                    });
                }
                e.Vel = dist < 280f ? -dir * e.Speed : (dist > 640f ? dir * (e.Speed * 0.45f) : Vector2.Zero);
            }
            else if (e.StaggerTimer <= 0f)
            {
                if (e.Kind == EnemyKind.Boss && e.AttackCooldown <= 0f && (!V12Enabled || dist <= 860f))
                {
                    bool enraged = e.Hp < e.MaxHp * 0.5f;
                    int pat;
                    if (!V12Enabled) pat = dist < 175f ? 1 : World.Rng.Next(3);
                    else if (dist < 175f) pat = 1;
                    else if (dist <= 195f) pat = World.Rng.Next(3);
                    else if (dist <= 820f * .36f + e.Radius + 22f) pat = World.Rng.Next(2) == 0 ? 0 : 2;
                    else pat = 2;
                    e.BossPattern = pat;
                    if (V12Enabled) e.V12VolleyCount = enraged ? 5 : 3;
                    e.TelegraphDuration = enraged ? 0.62f : 0.78f;
                    e.TelegraphTimer = e.TelegraphDuration;
                    e.TelegraphTarget = pat == 1 ? e.Pos : hero.Pos + dir * 100f;
                }
                else if (e.Kind == EnemyKind.Charger && e.AttackCooldown <= 0f && dist < (V12TideActive ? V12TideChargeReach(e) : 340f) && dist > 110f)
                {
                    e.TelegraphDuration = 0.52f;
                    e.TelegraphTimer = e.TelegraphDuration;
                    e.TelegraphTarget = hero.Pos + dir * 80f;
                }
                else if (e.Kind == EnemyKind.Brute && e.AttackCooldown <= 0f && dist < 130f)
                {
                    e.TelegraphDuration = 0.68f;
                    e.TelegraphTimer = e.TelegraphDuration;
                    e.TelegraphTarget = e.Pos;
                }
                else
                {
                    Vector2 sep = Vector2.Zero;
                    int checks = 0;
                    for (int j = Math.Max(0, i - 14); j < Math.Min(World.Enemies.Count, i + 14); j++)
                    {
                        if (i == j) continue;
                        var other = World.Enemies[j];
                        if (other.Dead) continue;
                        Vector2 diff = e.Pos - other.Pos;
                        float minD = e.Radius + other.Radius + 4f;
                        float dSq = diff.LengthSquared();
                        if (dSq > 0.01f && dSq < minD * minD)
                        {
                            sep += diff.Normalized() * ((minD - Mathf.Sqrt(dSq)) * 4.5f);
                            checks++;
                            if (checks >= 5) break;
                        }
                    }

                    e.Vel = dir * e.Speed + sep;
                    if (V12TideActive) e.Vel = V12TideApproach(e, dir, dist, sep);
                    e.WalkPhase += dt * (e.Kind == EnemyKind.Brute || e.Kind == EnemyKind.Boss ? 5.2f : 9.5f);

                    if (e.Kind == EnemyKind.Wisp && dist <= e.Radius + 18f && e.AttackCooldown <= 0f)
                    {
                        e.AttackCooldown = 0.78f;
                        DamageHero(13f, dir * 180f, V12Hazard.CrowdContact);
                    }
                }
            }
            else
            {
                e.Vel = Vector2.Zero;
            }

            if (V12Enabled && e.TelegraphTimer > 0f)
                e.Vel = e.KnockbackVel = Vector2.Zero; // The shown windup origin is the actual origin.
            e.KnockbackVel = e.KnockbackVel.Lerp(Vector2.Zero, 1f - Mathf.Exp(-10f * dt));
            var from = e.Pos;
            e.Pos += (e.Vel + e.KnockbackVel) * dt;
            ReportWindActorStep(e, from);
        }
    }

    private void ExecuteEnemyTelegraphedAttack(EnemyState e, HeroState hero)
    {
        if (e.Kind == EnemyKind.Charger)
        {
            e.ChargeDir = (e.TelegraphTarget - e.Pos).Normalized();
            e.ChargeTimer = 0.28f;
            e.AttackCooldown = 2.4f;
            World.EmitAudio("dash");
        }
        else if (e.Kind == EnemyKind.Brute)
        {
            e.AttackCooldown = 2.8f;
            e.Squash = 1.38f;
            AddDirectionalShake(Vector2.Down, 0.28f);
            World.EmitAudio("heavy");
            World.ShockRings.Add(new ShockRingVfx
            {
                Pos = e.Pos,
                StartRadius = 18f,
                EndRadius = 128f,
                Age = 0f,
                Duration = 0.25f,
                Color = new Color(0.95f, 0.22f, 0.28f),
                Width = 6f
            });
            if (CounterableCircle(e.Pos, 128f))
                DamageHero(34f, (hero.Pos - e.Pos).Normalized() * 340f, V12Hazard.GroundSlam);
        }
        else if (e.Kind == EnemyKind.Boss)
        {
            bool enraged = e.Hp < e.MaxHp * 0.5f;
            e.AttackCooldown = enraged ? 1.55f : 2.05f;

            if (e.BossPattern == 0)
            {
                // Long crimson spear charge
                e.ChargeDir = (e.TelegraphTarget - e.Pos).Normalized();
                e.ChargeTimer = 0.36f;
                World.EmitAudio("heavy");
            }
            else if (e.BossPattern == 1)
            {
                // Grand arena slam ring
                e.Squash = 1.45f;
                AddDirectionalShake(Vector2.Down, 0.45f);
                World.EmitAudio("heavy");
                World.ShockRings.Add(new ShockRingVfx
                {
                    Pos = e.Pos,
                    StartRadius = 24f,
                    EndRadius = 195f,
                    Age = 0f,
                    Duration = 0.32f,
                    Color = new Color(1f, 0.20f, 0.28f),
                    Width = 8f
                });
                if (CounterableCircle(e.Pos, 195f))
                    DamageHero(34f, (hero.Pos - e.Pos).Normalized() * 420f, V12Hazard.GroundSlam);
            }
            else
            {
                // Triple / Five-way crimson blade fan
                Vector2 aim = (e.TelegraphTarget - e.Pos).Normalized();
                int count = V12Enabled && e.V12VolleyCount > 0 ? e.V12VolleyCount : enraged ? 5 : 3;
                for (int k = 0; k < count; k++)
                {
                    float offset = (k - (count - 1) * 0.5f) * 0.28f;
                    World.EnemyShots.Add(new EnemyWaveShot
                    {
                        Pos = e.Pos + aim.Rotated(offset) * 34f,
                        Dir = aim.Rotated(offset),
                        Speed = 490f,
                        Radius = 26f,
                        Age = 0f,
                        Duration = 1.6f,
                        Damage = 16f, Hazard=V12Hazard.Volley
                    });
                }
                World.EmitAudio("slash_heavy");
            }
        }
    }

    private void UpdateEnemyShots(float dt)
    {
        var hero = World.Hero;
        for (int i = World.EnemyShots.Count - 1; i >= 0; i--)
        {
            var s = World.EnemyShots[i];
            var from = s.Pos;
            float live = V12Enabled ? Math.Min(dt, Math.Max(0f, s.Duration - s.Age)) : dt;
            s.Age += live;
            s.Pos += s.Dir * s.Speed * live;
            if (V12Enabled ? V12CounterableCapsule(from, s.Pos, s.Radius + 16f)
                : CounterableCircle(s.Pos, s.Radius + 16f))
            {
                DamageHero(s.Damage, s.Dir * 240f, s.Hazard);
                World.EnemyShots.RemoveAt(i);
                continue;
            }
            if (V12Enabled ? s.Age >= s.Duration - .000001f : s.Age >= s.Duration) World.EnemyShots.RemoveAt(i);
        }
    }

    internal Action<V12Hazard,float>? V12DamageSample;
    internal V12Hazard V12DefeatHazard {get; private set;}

    private void DamageHero(float amount, Vector2 push, V12Hazard hazard=V12Hazard.Unclassified)
    {
        var h = World.Hero;
        if (World.GameOver || World.Victory) return;
        if (h.InvulnTimer > 0f) { EarnCounter(); return; }

        if (Lab && Invincible) return;
        if (V13ProofArena?.TryBlock(hazard,push,amount)==true) return;
        World.Counter.ReadyUntil = -1;
        float actual = Mathf.Min(h.Hp, amount);
        Meter.Taken += actual;
        if (actual>0) V12DamageSample?.Invoke(hazard,actual);
        h.Hp = Mathf.Max(0f, h.Hp - amount);
        h.InvulnTimer = 0.40f;
        h.HurtFlashTimer = 0.20f;
        h.LungeTimer = 0.08f;
        h.LungeVel = push;
        AddDirectionalShake(push, 0.40f);
        World.EmitAudio("hurt");

        if (h.Hp <= 0f)
        {
            if (V12Enabled) V12DefeatHazard=hazard;
            World.GameOver = true;
            AddCallout(h.Pos + new Vector2(0, -60), V12Enabled ? "剑断身陨 · 结算后归府" : "剑断身陨 · 按 R 重战", new Color(1f, 0.35f, 0.35f), 1.4f);
        }
    }

    private void UpdateVfxOnly(float dt)
    {
        for (int i = World.Slashes.Count - 1; i >= 0; i--)
        {
            World.Slashes[i].Age += dt;
            if (World.Slashes[i].Age >= World.Slashes[i].Duration) World.Slashes.RemoveAt(i);
        }
        for (int i = World.HitFlashes.Count - 1; i >= 0; i--)
        {
            World.HitFlashes[i].Age += dt;
            if (World.HitFlashes[i].Age >= World.HitFlashes[i].Duration) World.HitFlashes.RemoveAt(i);
        }
        for (int i = World.Corpses.Count - 1; i >= 0; i--)
        {
            var corpse = World.Corpses[i];
            var from = corpse.Pos;
            corpse.Age += dt;
            corpse.Pos += corpse.KnockDir * (65f * dt * (1f - corpse.Age / corpse.Duration));
            MoveWindCorpse(corpse, from, dt);
            if (corpse.Age >= corpse.Duration)
            {
                _windCorpseDrifts.Remove(corpse);
                World.Corpses.RemoveAt(i);
            }
        }
        for (int i = World.DamageNumbers.Count - 1; i >= 0; i--)
        {
            var dn = World.DamageNumbers[i];
            dn.Age += dt;
            dn.Pos += dn.Vel * dt;
            dn.Vel.Y += 290f * dt; // Crisp gravity bounce!
            if (dn.Age >= dn.Duration)
            {
                int last = World.DamageNumbers.Count - 1;
                World.DamageNumbers[i] = World.DamageNumbers[last];
                World.DamageNumbers.RemoveAt(last);
                _numberPool.Push(dn);
            }
        }
        for (int i = World.LightningBolts.Count - 1; i >= 0; i--)
        {
            World.LightningBolts[i].Age += dt;
            if (World.LightningBolts[i].Age >= World.LightningBolts[i].Duration) World.LightningBolts.RemoveAt(i);
        }
        for (int i = World.Afterimages.Count - 1; i >= 0; i--)
        {
            World.Afterimages[i].Age += dt;
            if (World.Afterimages[i].Age >= World.Afterimages[i].Duration) World.Afterimages.RemoveAt(i);
        }
        for (int i = World.ShockRings.Count - 1; i >= 0; i--)
        {
            World.ShockRings[i].Age += dt;
            if (World.ShockRings[i].Age >= World.ShockRings[i].Duration) World.ShockRings.RemoveAt(i);
        }
        for (int i = World.Particles.Count - 1; i >= 0; i--)
        {
            var p = World.Particles[i];
            p.Age += dt;
            p.Pos += p.Vel * dt;
            p.Vel = p.Vel.Lerp(Vector2.Zero, 1f - Mathf.Exp(-6.5f * dt));
            if (p.Age >= p.Duration)
            {
                int last = World.Particles.Count - 1;
                World.Particles[i] = World.Particles[last];
                World.Particles.RemoveAt(last);
                _particlePool.Push(p);
            }
        }
        for (int i = World.Stains.Count - 1; i >= 0; i--)
        {
            World.Stains[i].Age += dt;
            if (World.Stains[i].Age >= World.Stains[i].MaxAge) World.Stains.RemoveAt(i);
        }
        for (int i = World.Callouts.Count - 1; i >= 0; i--)
        {
            var c = World.Callouts[i];
            c.Age += dt;
            c.Pos += c.Vel * dt;
            if (c.Age >= c.Duration) World.Callouts.RemoveAt(i);
        }
    }

    private void SpawnBurstParticles(Vector2 pos, Color color, int count, float speed, bool additive, Vector2 spray = default)
    {
        if (World.LowVfx) count = Math.Max(1, count / 3);
        if (World.Particles.Count > 420) return;

        bool aimed = spray.LengthSquared() > 0.25f;
        Vector2 sprayDir = aimed ? spray.Normalized() : Vector2.Zero;
        for (int i = 0; i < count; i++)
        {
            float a = (float)(_fx.NextDouble() * Math.PI * 2.0);
            float spd = speed * (0.4f + (float)_fx.NextDouble() * 0.85f);
            var particle = _particlePool.Count > 0 ? _particlePool.Pop() : new InkParticle();
            particle.Pos = pos;
            Vector2 vel = Vector2.FromAngle(a) * spd;
            if (aimed) vel = vel * 0.28f + sprayDir * spd * 0.9f;
            particle.Vel = vel;
            particle.Size = additive ? (3.5f + (float)_fx.NextDouble() * 4.5f) : (4.5f + (float)_fx.NextDouble() * 6.5f);
            particle.Age = 0f;
            particle.Duration = 0.22f + (float)_fx.NextDouble() * 0.24f;
            particle.Color = color;
            particle.Additive = additive;
            particle.Elongated = additive;
            World.Particles.Add(particle);
        }
    }

    private void AddCallout(Vector2 pos, string text, Color color, float scale = 1f)
    {
        World.Callouts.Add(new FloatingCallout
        {
            Pos = pos,
            Vel = new Vector2(0f, -44f),
            Text = text,
            Color = color,
            Age = 0f,
            Duration = 1.15f,
            Scale = scale
        });
    }

    private Vector2 RandomInsideCircle(float radius)
    {
        float a = (float)(World.Rng.NextDouble() * Math.PI * 2.0);
        float r = Mathf.Sqrt((float)World.Rng.NextDouble()) * radius;
        return Vector2.FromAngle(a) * r;
    }
}
