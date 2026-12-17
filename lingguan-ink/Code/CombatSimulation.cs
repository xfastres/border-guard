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
}

public sealed class CombatSimulation
{
    public CombatWorld World { get; } = new();

    private readonly List<Action> _delayedActions = new();
    private readonly List<(float delay, Action action)> _scheduled = new();

    public void Reset()
    {
        World.Enemies.Clear();
        World.EnemyShots.Clear();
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
        World.PendingUpgrades.Clear();
        _scheduled.Clear();

        var h = World.Hero;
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

        SpawnRingPack(14, 340f, 520f, includeCharger: false, includeBrute: false);
    }

    public void ApplyPreset(int presetIndex)
    {
        var m = World.Manual;
        switch (presetIndex)
        {
            case 1:
                m.SetSingle(ActionSlot.Light, SwordSchool.ReturnEdge);
                m.SetSingle(ActionSlot.Heavy, SwordSchool.ReturnEdge);
                m.SetSingle(ActionSlot.Dash, SwordSchool.ReturnEdge);
                m.SetSingle(ActionSlot.Flying, SwordSchool.ReturnEdge);
                AddCallout(World.Hero.Pos + new Vector2(0, -68), "换谱 · 回锋剑影", SwordManual.SchoolPrimary(SwordSchool.ReturnEdge), 1.15f);
                break;
            case 2:
                m.SetSingle(ActionSlot.Light, SwordSchool.Thunder);
                m.SetSingle(ActionSlot.Heavy, SwordSchool.Thunder);
                m.SetSingle(ActionSlot.Dash, SwordSchool.Thunder);
                m.SetSingle(ActionSlot.Flying, SwordSchool.Thunder);
                AddCallout(World.Hero.Pos + new Vector2(0, -68), "换谱 · 鸣雷贯电", SwordManual.SchoolPrimary(SwordSchool.Thunder), 1.15f);
                break;
            case 3:
                m.SetSingle(ActionSlot.Light, SwordSchool.Lantern);
                m.SetSingle(ActionSlot.Heavy, SwordSchool.Lantern);
                m.SetSingle(ActionSlot.Dash, SwordSchool.Lantern);
                m.SetSingle(ActionSlot.Flying, SwordSchool.Lantern);
                AddCallout(World.Hero.Pos + new Vector2(0, -68), "换谱 · 燃灯焚莲", SwordManual.SchoolPrimary(SwordSchool.Lantern), 1.15f);
                break;
            default: // Showcase multi-art-per-slot cross-school combo!
                m.SetSingle(ActionSlot.Light, SwordSchool.ReturnEdge);
                m.AddSchool(ActionSlot.Light, SwordSchool.Thunder);
                m.SetSingle(ActionSlot.Heavy, SwordSchool.Lantern);
                m.SetSingle(ActionSlot.Dash, SwordSchool.Thunder);
                m.AddSchool(ActionSlot.Dash, SwordSchool.ReturnEdge); // 闪避同时布雷 + 残影重走雷路！
                m.SetSingle(ActionSlot.Flying, SwordSchool.Thunder);
                AddCallout(World.Hero.Pos + new Vector2(0, -68), "换谱 · 雷影双诀连锁", new Color(1f, 0.86f, 0.45f), 1.25f);
                break;
        }
        World.EmitAudio("chime");
    }

    public void SummonBossNow()
    {
        if (World.BossSpawned || World.GameOver || World.Victory) return;
        SpawnBoss();
    }

    public void ChooseUpgrade(int index)
    {
        if (index < 0 || index >= World.PendingUpgrades.Count) return;
        var opt = World.PendingUpgrades[index];
        var h = World.Hero;

        if (opt.TargetSlot.HasValue && opt.TargetSchool.HasValue)
        {
            World.Manual.AddSchool(opt.TargetSlot.Value, opt.TargetSchool.Value);
        }
        else
        {
            switch (opt.StatKey)
            {
                case "dmg":
                    h.DamageMult += 0.24f;
                    h.CritChance = Mathf.Min(0.65f, h.CritChance + 0.06f);
                    break;
                case "range":
                    h.RangeMult += 0.18f;
                    break;
                case "cd":
                    h.CooldownMult = Mathf.Max(0.55f, h.CooldownMult * 0.84f);
                    break;
                case "hp":
                    h.MaxHp += 30f;
                    h.Hp = Mathf.Min(h.MaxHp, h.Hp + 55f);
                    break;
                case "speed":
                    h.MoveSpeedMult += 0.12f;
                    h.DamageMult += 0.12f;
                    break;
            }
        }

        AddCallout(h.Pos + new Vector2(0, -76), $"习得 · {opt.Title}", opt.Accent, 1.25f);
        World.ShockRings.Add(new ShockRingVfx
        {
            Pos = h.Pos,
            StartRadius = 18f,
            EndRadius = 180f,
            Age = 0f,
            Duration = 0.34f,
            Color = opt.Accent,
            Width = 5f
        });
        World.PendingUpgrades.Clear();
        World.EmitAudio("levelup");
    }

    public void Step(float rawDt, InputFrame input)
    {
        float dt = Mathf.Min(rawDt, 0.05f);
        UpdateShake(dt);

        if (World.GameOver || World.Victory || World.LevelUpOpen)
        {
            UpdateVfxOnly(dt * (World.LevelUpOpen ? 0.15f : 0.65f));
            UpdateCamera(rawDt);
            return;
        }

        if (World.ManualOpen)
            dt *= 0.06f;

        if (World.HitstopTimer > 0f)
        {
            World.HitstopTimer = Mathf.Max(0f, World.HitstopTimer - rawDt);
            UpdateCamera(rawDt);
            return;
        }

        World.ElapsedTime += dt;

        // Input buffers
        if (input.LightPressed) World.LightBufferTimer = 0.16f;
        if (input.HeavyPressed) World.HeavyBufferTimer = 0.18f;
        if (input.DashPressed) World.DashBufferTimer = 0.18f;
        if (input.FlyingPressed) World.FlyingBufferTimer = 0.18f;
        if (input.UltPressed) World.UltBufferTimer = 0.20f;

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
        UpdateUltimate(dt);
        UpdateHordeDirector(dt);
        UpdateEnemies(dt);
        UpdateEnemyShots(dt);
        UpdateWaves(dt);
        UpdateFlyingSwords(dt);
        UpdateThunderMines(dt);
        UpdateFireRings(dt);
        UpdateShadowEchoes(dt);
        UpdateXpOrbs(dt);
        UpdateVfxOnly(dt);
        UpdateCamera(rawDt);
    }

    private void UpdateShake(float dt)
    {
        if (World.ShakeTrauma > 0f)
        {
            World.ShakeTrauma = Mathf.Max(0f, World.ShakeTrauma - dt * 3.1f);
            float mag = World.ShakeTrauma * World.ShakeTrauma * 24f;
            float angle = (float)(World.Rng.NextDouble() * Math.PI * 2.0);
            Vector2 jitter = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (mag * 0.45f);
            // Warm-Snow-inspired directional camera punch + subtle perpendicular snap
            Vector2 punch = World.ShakeDirBias * (mag * 0.85f * Mathf.Sin(World.ShakeTrauma * 22f));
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
        World.ShakeTrauma = Mathf.Min(1f, World.ShakeTrauma + trauma);
        if (dir.LengthSquared() > 0.01f)
            World.ShakeDirBias = dir.Normalized();
    }

    private void UpdateCamera(float dt)
    {
        Vector2 lookAhead = World.Hero.AimDir * 58f + World.Hero.Vel * 0.12f;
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

        if (input.AimDir.LengthSquared() > 0.01f)
            h.AimDir = input.AimDir.Normalized();
        else if (input.Move.LengthSquared() > 0.01f)
            h.AimDir = input.Move.Normalized();

        h.FacingAngle = Mathf.LerpAngle(h.FacingAngle, h.AimDir.Angle(), 1f - Mathf.Exp(-20f * dt));
        h.Squash = Mathf.Lerp(h.Squash, 1f, 1f - Mathf.Exp(-15f * dt));

        if (!World.ManualOpen)
        {
            if (World.UltBufferTimer > 0f && h.Intent >= h.MaxIntent && h.UltActiveTimer <= 0f)
            {
                World.UltBufferTimer = 0f;
                ExecuteUltimate();
            }
            if (World.DashBufferTimer > 0f && h.DashCooldown <= 0f && h.DashTimer <= 0f)
            {
                World.DashBufferTimer = 0f;
                ExecuteDash(input.Move);
            }
            if (World.FlyingBufferTimer > 0f && h.FlyingCooldown <= 0f)
            {
                World.FlyingBufferTimer = 0f;
                ExecuteFlyingSwords();
            }
            if (World.HeavyBufferTimer > 0f && h.HeavyCooldown <= 0f && h.DashTimer <= 0f)
            {
                World.HeavyBufferTimer = 0f;
                ExecuteHeavySlash();
            }
            if ((World.LightBufferTimer > 0f || input.LightHeld) && h.AttackCooldown <= 0f && h.DashTimer <= 0f)
            {
                World.LightBufferTimer = 0f;
                ExecuteLightSlash();
            }
        }

        // Movement + running crouch & rhythmic footsteps (Warm Snow 0.267s step cadence!)
        if (h.DashTimer > 0f)
        {
            h.DashTimer -= dt;
            h.Vel = h.DashDir * (1140f * h.MoveSpeedMult);
            h.Pos += h.Vel * dt;
            h.CrouchOffset = Mathf.Lerp(h.CrouchOffset, 7.5f, 1f - Mathf.Exp(-22f * dt));

            if (World.Rng.NextDouble() < dt * 36f)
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
            float baseSpeed = 385f * h.MoveSpeedMult;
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
            h.Vel = h.Vel.Lerp(desiredVel, 1f - Mathf.Exp(-accel * dt));
            h.Pos += h.Vel * dt;

            float spd = h.Vel.Length();
            bool running = spd > 55f && h.AttackAnimTimer <= 0.02f;
            float targetCrouch = h.AttackAnimTimer > 0f ? 6.5f : (running ? 4.2f : 0f);
            h.CrouchOffset = Mathf.Lerp(h.CrouchOffset, targetCrouch, 1f - Mathf.Exp(-16f * dt));

            if (running)
            {
                h.WalkPhase += dt * (spd * 0.036f);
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
        h.Ponytail.Update(headAnchor + new Vector2(0f, -3f), baseWind * 0.6f + new Vector2(0f, sway * 0.35f), dt);
        h.RibbonA.Update(headAnchor + new Vector2(-3f, -2f), baseWind + new Vector2(sway * 0.5f, sway), dt);
        h.RibbonB.Update(headAnchor + new Vector2(3f, -1f), baseWind * 1.12f + new Vector2(-sway2 * 0.4f, sway2), dt);
    }

    private void ExecuteLightSlash()
    {
        var h = World.Hero;
        var schools = World.Manual.GetAll(ActionSlot.Light);
        var primary = World.Manual.Primary(ActionSlot.Light);

        // Warm-Snow-inspired 4-hit golden cadence: 0.21s -> 0.25s -> 0.20s (snappy!) -> 0.42s (big finisher!)
        int step = h.ComboStep;
        bool isFinisher = step == 3;
        h.ComboStep = (step + 1) % 4;
        h.ComboResetTimer = 0.92f;

        float[] cdTable = { 0.20f, 0.24f, 0.19f, 0.36f };
        float[] animTable = { 0.18f, 0.22f, 0.17f, 0.34f };
        h.AttackCooldown = cdTable[step];
        h.AttackAnimDuration = animTable[step];
        h.AttackAnimTimer = animTable[step];
        h.LastSwingSign = (step & 1) == 0 ? 1 : -1;
        h.Squash = isFinisher ? 1.30f : (step == 2 ? 1.18f : 1.12f);

        // Crisp body lunge forward into the swing
        h.LungeTimer = isFinisher ? 0.11f : 0.075f;
        h.LungeVel = h.AimDir * (isFinisher ? 390f : (step == 2 ? 270f : 210f));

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
        for (int sIdx = 1; sIdx < schools.Count; sIdx++)
        {
            World.Slashes.Add(new SlashArcVfx
            {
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

        World.EmitAudio(isFinisher ? "slash_heavy" : "slash");

        int hits = ApplyArcDamage(
            h.Pos + h.AimDir * 14f,
            centerAngle,
            arcSpan,
            radius + 14f,
            damage,
            isFinisher ? 460f : 240f,
            schools,
            out int kills);

        if (hits > 0)
        {
            AddDirectionalShake(swingDir, isFinisher ? 0.34f : 0.14f);
            if (isFinisher || kills >= 3)
                World.HitstopTimer = Mathf.Max(World.HitstopTimer, isFinisher ? 0.052f : 0.030f);
            World.EmitAudio("hit");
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
                Width = 4.5f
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
                ApplyArcDamage(echoPos, centerAngle, arcSpan, radius * 1.08f, damage * 0.56f, 150f, echoList, out _, triggerChain: false);
            });
        }
    }

    private void ExecuteHeavySlash()
    {
        var h = World.Hero;
        var primary = World.Manual.Primary(ActionSlot.Heavy);
        bool hasReturn = World.Manual.Has(ActionSlot.Heavy, SwordSchool.ReturnEdge);
        bool hasThunder = World.Manual.Has(ActionSlot.Heavy, SwordSchool.Thunder);
        bool hasLantern = World.Manual.Has(ActionSlot.Heavy, SwordSchool.Lantern);

        h.HeavyCooldown = h.HeavyMaxCooldown * h.CooldownMult;
        h.AttackCooldown = 0.24f;
        h.AttackAnimDuration = 0.28f;
        h.AttackAnimTimer = 0.28f;
        h.LastSwingSign = -h.LastSwingSign;
        h.Squash = 1.30f;
        h.LungeTimer = 0.11f;
        h.LungeVel = h.AimDir * 360f;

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

        World.ShockRings.Add(new ShockRingVfx
        {
            Pos = h.Pos + h.AimDir * 26f,
            StartRadius = 24f,
            EndRadius = 165f * h.RangeMult,
            Age = 0f,
            Duration = 0.24f,
            Color = SwordManual.SchoolPrimary(primary),
            Width = 5f
        });

        float dmg = 72f * h.DamageMult;
        float rad = (hasLantern ? 142f : 128f) * h.RangeMult;

        if (hasReturn)
        {
            SpawnCrescentWave(h.Pos + h.AimDir * 28f, h.AimDir.Rotated(-0.14f), primary, hasThunder, hasLantern, dmg * 0.78f, rad * 0.92f);
            SpawnCrescentWave(h.Pos + h.AimDir * 28f, h.AimDir.Rotated(0.14f), primary, hasThunder, hasLantern, dmg * 0.78f, rad * 0.92f);
        }
        else
        {
            SpawnCrescentWave(h.Pos + h.AimDir * 28f, h.AimDir, primary, hasThunder, hasLantern, dmg, rad);
        }

        AddDirectionalShake(h.AimDir, 0.36f);
        World.EmitAudio("heavy");
    }

    private void SpawnCrescentWave(Vector2 pos, Vector2 dir, SwordSchool school, bool hasThunder, bool hasLantern, float damage, float radius)
    {
        World.Waves.Add(new WaveProjectile
        {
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
            TrailSpawnTimer = 0.05f
        });
    }

    private void ExecuteDash(Vector2 moveInput)
    {
        var h = World.Hero;
        var primary = World.Manual.Primary(ActionSlot.Dash);
        bool hasReturn = World.Manual.Has(ActionSlot.Dash, SwordSchool.ReturnEdge);
        bool hasThunder = World.Manual.Has(ActionSlot.Dash, SwordSchool.Thunder);
        bool hasLantern = World.Manual.Has(ActionSlot.Dash, SwordSchool.Lantern);

        h.DashCooldown = h.DashMaxCooldown * h.CooldownMult;
        h.DashTimer = 0.16f;
        h.InvulnTimer = 0.32f;
        h.DashDir = moveInput.LengthSquared() > 0.01f ? moveInput.Normalized() : h.AimDir;
        h.Squash = 0.76f;

        Vector2 startPos = h.Pos;
        Vector2 dashDir = h.DashDir;

        World.EmitAudio("dash");
        SpawnBurstParticles(startPos, SwordManual.SchoolPrimary(primary), 10, 220f, additive: true);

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
                HasLantern = hasLantern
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
                HealHeroInside = true
            });
        }
    }

    private void ExecuteFlyingSwords()
    {
        var h = World.Hero;
        var primary = World.Manual.Primary(ActionSlot.Flying);
        bool hasReturn = World.Manual.Has(ActionSlot.Flying, SwordSchool.ReturnEdge);
        bool hasThunder = World.Manual.Has(ActionSlot.Flying, SwordSchool.Thunder);
        bool hasLantern = World.Manual.Has(ActionSlot.Flying, SwordSchool.Lantern);

        h.FlyingCooldown = h.FlyingMaxCooldown * h.CooldownMult;
        int count = hasReturn ? 8 : 5;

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

        for (int i = 0; i < count; i++)
        {
            float spread = (i - (count - 1) * 0.5f) * 0.34f;
            Vector2 dir = h.AimDir.Rotated(spread);
            var sw = new FlyingSwordState
            {
                Pos = h.Pos + dir * 32f,
                Vel = dir * 840f,
                Angle = dir.Angle(),
                Age = 0f,
                Duration = 1.2f,
                Damage = (hasReturn ? 28f : 36f) * h.DamageMult,
                PiercesLeft = hasReturn ? 4 : 3,
                School = primary,
                HasThunder = hasThunder,
                HasLantern = hasLantern
            };
            for (int t = 0; t < sw.Trail.Length; t++) sw.Trail[t] = sw.Pos;
            World.FlyingSwords.Add(sw);
        }
    }

    private void ExecuteUltimate()
    {
        var h = World.Hero;
        h.Intent = 0f;
        h.UltActiveTimer = 2.05f;
        h.UltSpawnAccum = 0f;
        h.InvulnTimer = Mathf.Max(h.InvulnTimer, 1.1f);
        h.Squash = 1.35f;

        var school = World.Manual.Primary(ActionSlot.Light);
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
            var school = World.Manual.Primary(ActionSlot.Light);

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
                    Tilt = (float)(World.Rng.NextDouble() * 0.24 - 0.12),
                    School = school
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

                var singleSchool = new[] { drop.School };
                for (int eIdx = 0; eIdx < World.Enemies.Count; eIdx++)
                {
                    var e = World.Enemies[eIdx];
                    if (e.Dead) continue;
                    if (e.Pos.DistanceSquaredTo(drop.TargetPos) <= (120f + e.Radius) * (120f + e.Radius))
                    {
                        Vector2 push = (e.Pos - drop.TargetPos).Normalized();
                        DamageEnemy(e, 68f * h.DamageMult, push * 320f, Mathf.Pi * 0.5f, singleSchool, grantIntent: false, triggerChain: true);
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
        bool triggerChain = true)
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
            bool killed = DamageEnemy(e, damage, kbDir * knockback, centerAngle, schools, grantIntent: true, triggerChain: triggerChain);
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
        bool triggerChain)
    {
        if (e.Dead) return false;

        bool isCrit = World.Rng.NextDouble() < World.Hero.CritChance;
        float finalDmg = isCrit ? damage * 1.55f : damage;
        SwordSchool primary = schools.Count > 0 ? schools[0] : SwordSchool.ReturnEdge;

        e.Hp -= finalDmg;
        e.HitFlashTimer = 0.095f;
        e.Squash = 0.70f;
        float kbResist = e.Kind == EnemyKind.Boss ? 0.08f : (e.Kind == EnemyKind.Brute ? 0.28f : 1.0f);
        e.KnockbackVel += knockback * kbResist;
        e.StaggerTimer = Mathf.Max(e.StaggerTimer, e.Kind == EnemyKind.Boss ? 0.0f : (e.Kind == EnemyKind.Brute ? 0.05f : 0.14f));

        // Warm-Snow-inspired directional impact slash-flash right on the target!
        if (World.HitFlashes.Count < 90)
        {
            World.HitFlashes.Add(new HitFlashVfx
            {
                Pos = e.Pos + new Vector2(0, -10f),
                Angle = impactAngle + (float)(World.Rng.NextDouble() * 0.5 - 0.25),
                Size = isCrit ? 48f : 34f,
                Age = 0f,
                Duration = isCrit ? 0.14f : 0.10f,
                Tint = isCrit ? new Color(1f, 0.90f, 0.45f) : SwordManual.SchoolPrimary(primary),
                IsCrit = isCrit
            });
        }

        // Bouncing damage number!
        SpawnDamageNumber(e.Pos + new Vector2((float)(World.Rng.NextDouble() * 24 - 12), -24f), Mathf.RoundToInt(finalDmg), primary, isCrit);

        SpawnBurstParticles(e.Pos, new Color(0.08f, 0.07f, 0.12f, 0.9f), 4, 210f, additive: false);
        SpawnBurstParticles(e.Pos, SwordManual.SchoolPrimary(primary), isCrit ? 6 : 3, 260f, additive: true);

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

        if (hasLantern)
        {
            e.BurnTimer = 3.2f;
            if (e.BurnTickTimer <= 0f) e.BurnTickTimer = 0.35f;
        }
        if (hasThunder && triggerChain)
        {
            e.ThunderMarked = true;
            TriggerChainLightning(e, 2, finalDmg * 0.48f);
        }

        if (e.Hp <= 0f)
        {
            KillEnemy(e, primary, knockback);
            return true;
        }
        return false;
    }

    private void SpawnDamageNumber(Vector2 pos, int dmg, SwordSchool school, bool isCrit)
    {
        if (World.DamageNumbers.Count > 110) World.DamageNumbers.RemoveAt(0);
        Color col = isCrit ? new Color(1.0f, 0.86f, 0.36f) : SwordManual.SchoolCore(school);
        World.DamageNumbers.Add(new DamageNumber
        {
            Pos = pos,
            Vel = new Vector2((float)(World.Rng.NextDouble() * 68 - 34), isCrit ? -135f : -98f),
            Text = isCrit ? $"{dmg}!" : dmg.ToString(),
            Color = col,
            Age = 0f,
            Duration = isCrit ? 0.72f : 0.56f,
            Scale = isCrit ? 1.32f : 0.95f,
            IsCrit = isCrit
        });
    }

    private void KillEnemy(EnemyState e, SwordSchool killerSchool, Vector2 knockDir)
    {
        if (e.Dead) return;
        e.Dead = true;
        World.KillCount++;
        World.ComboKills++;
        World.ComboKillTimer = 2.6f;

        float intentGain = e.Kind == EnemyKind.Boss ? 40f : (e.Kind == EnemyKind.Brute ? 12f : (e.Kind == EnemyKind.Charger ? 5.5f : 3.2f));
        World.Hero.Intent = Mathf.Min(World.Hero.MaxIntent, World.Hero.Intent + intentGain);

        // Ink-dissolve death silhouette (Warm Snow BloodDissolve inspired!)
        if (World.Corpses.Count > 55) World.Corpses.RemoveAt(0);
        World.Corpses.Add(new DissolvingCorpse
        {
            Kind = e.Kind,
            Pos = e.Pos,
            Radius = e.Radius,
            FacingX = e.FacingX,
            Age = 0f,
            Duration = e.Kind == EnemyKind.Boss ? 0.90f : 0.30f,
            KnockDir = knockDir.LengthSquared() > 1f ? knockDir.Normalized() : Vector2.Right,
            RimColor = SwordManual.SchoolPrimary(killerSchool)
        });

        // Drop magnetized Spirit XP Orbs!
        int orbCount = e.Kind == EnemyKind.Boss ? 14 : (e.Kind == EnemyKind.Brute ? 5 : (e.Kind == EnemyKind.Charger ? 2 : 1));
        float orbVal = e.Kind == EnemyKind.Brute ? 6.5f : 4.2f;
        for (int o = 0; o < orbCount; o++)
        {
            if (World.XpOrbs.Count > 150) break;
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
            Angle = (float)(World.Rng.NextDouble() * Math.PI * 2.0),
            Age = 0f,
            MaxAge = 16f,
            Color = new Color(0.04f, 0.03f, 0.06f, 0.72f),
            Seed = World.Rng.Next(1, 9999)
        });

        SpawnBurstParticles(e.Pos, new Color(0.06f, 0.05f, 0.09f, 0.95f), e.Kind == EnemyKind.Brute ? 16 : 9, 280f, additive: false);
        SpawnBurstParticles(e.Pos, SwordManual.SchoolPrimary(killerSchool), e.Kind == EnemyKind.Brute ? 14 : 6, 330f, additive: true);

        if (e.Kind == EnemyKind.Boss)
        {
            World.ActiveBoss = null;
            World.Victory = true;
            World.HitstopTimer = 0.14f;
            AddDirectionalShake(Vector2.Down, 0.9f);
            World.EmitAudio("ult");
            AddCallout(e.Pos + new Vector2(0, -64), "镇关妖将伏诛 · 破关！", new Color(1f, 0.88f, 0.42f), 1.6f);
        }
        else if (e.Kind == EnemyKind.Brute)
        {
            World.HitstopTimer = Mathf.Max(World.HitstopTimer, 0.065f);
            AddDirectionalShake(knockDir, 0.45f);
            AddCallout(e.Pos + new Vector2(0, -36), "斩魔傀", new Color(1f, 0.85f, 0.45f), 1.25f);
        }

        if (e.BurnTimer > 0f)
        {
            World.Hero.Hp = Mathf.Min(World.Hero.MaxHp, World.Hero.Hp + 2.5f);
            TriggerLotusExplosion(e.Pos, 114f * World.Hero.RangeMult, 36f * World.Hero.DamageMult);
        }
        if (e.ThunderMarked)
        {
            TriggerChainLightning(e, 2, 26f * World.Hero.DamageMult);
        }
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
                h.Xp += orb.Value;
                World.XpOrbs.RemoveAt(i);
                World.EmitAudio("xp");
                if (h.Xp >= h.XpToNext && !World.LevelUpOpen)
                {
                    h.Xp -= h.XpToNext;
                    h.Level++;
                    h.XpToNext = Mathf.Round(h.XpToNext * 1.32f + 14f);
                    GenerateUpgradeChoices();
                    World.EmitAudio("levelup");
                }
            }
        }
    }

    private void GenerateUpgradeChoices()
    {
        World.PendingUpgrades.Clear();
        var pool = new List<UpgradeOption>();

        // Gather all un-socketed (slot, school) cross-school combinations first!
        SwordSchool[] schools = { SwordSchool.ReturnEdge, SwordSchool.Thunder, SwordSchool.Lantern };
        for (int s = 0; s < 4; s++)
        {
            var slot = (ActionSlot)s;
            for (int k = 0; k < 3; k++)
            {
                var sc = schools[k];
                if (!World.Manual.Has(slot, sc))
                {
                    pool.Add(new UpgradeOption
                    {
                        Title = $"{SwordManual.SlotName(slot)}叠诀 · {SwordManual.SchoolName(sc)}",
                        Subtitle = $"叠装到【{SwordManual.SlotName(slot)}】槽（不覆盖原有剑诀）",
                        Description = SwordManual.EffectHint(slot, sc),
                        Accent = SwordManual.SchoolPrimary(sc),
                        TargetSlot = slot,
                        TargetSchool = sc
                    });
                }
            }
        }

        // Always include strong qualitative stat/feel relics in the pool
        pool.Add(new UpgradeOption
        {
            Title = "剑魄淬锋",
            Subtitle = "剑气强化",
            Description = "全部剑招伤害 +24%，暴击率 +6%",
            Accent = new Color(1.0f, 0.84f, 0.36f),
            StatKey = "dmg"
        });
        pool.Add(new UpgradeOption
        {
            Title = "长风展弧",
            Subtitle = "割草范围",
            Description = "挥剑弧宽、剑波、火莲与雷印范围 +18%",
            Accent = new Color(0.55f, 0.95f, 0.92f),
            StatKey = "range"
        });
        pool.Add(new UpgradeOption
        {
            Title = "行云流水",
            Subtitle = "流转提速",
            Description = "重击、闪步与飞剑冷却缩短 16%",
            Accent = new Color(0.72f, 0.62f, 1.0f),
            StatKey = "cd"
        });
        pool.Add(new UpgradeOption
        {
            Title = "青莲养元",
            Subtitle = "气血续航",
            Description = "最大气血 +30，立即恢复 55 点气血",
            Accent = new Color(1.0f, 0.45f, 0.32f),
            StatKey = "hp"
        });

        // Pick 3 distinct options, prioritizing at least 2 multi-school socket cards when available
        var slotCards = pool.FindAll(o => o.TargetSlot.HasValue);
        var statCards = pool.FindAll(o => !o.TargetSlot.HasValue);
        Shuffle(slotCards);
        Shuffle(statCards);

        for (int i = 0; i < slotCards.Count && World.PendingUpgrades.Count < 2; i++)
            World.PendingUpgrades.Add(slotCards[i]);
        for (int i = 0; i < statCards.Count && World.PendingUpgrades.Count < 3; i++)
            World.PendingUpgrades.Add(statCards[i]);
        for (int i = 2; i < slotCards.Count && World.PendingUpgrades.Count < 3; i++)
            World.PendingUpgrades.Add(slotCards[i]);
    }

    private void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = World.Rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void TriggerChainLightning(EnemyState source, int jumps, float dmg)
    {
        var visited = new HashSet<int> { source.Id };
        Vector2 from = source.Pos;
        var thunderOnly = new[] { SwordSchool.Thunder };

        for (int j = 0; j < jumps; j++)
        {
            EnemyState? best = null;
            float bestDistSq = 265f * 265f;
            for (int i = 0; i < World.Enemies.Count; i++)
            {
                var cand = World.Enemies[i];
                if (cand.Dead || visited.Contains(cand.Id)) continue;
                float dSq = cand.Pos.DistanceSquaredTo(from);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = cand;
                }
            }
            if (best == null) break;
            visited.Add(best.Id);
            SpawnLightningBolt(from, best.Pos, 4.2f, SwordManual.SchoolPrimary(SwordSchool.Thunder));
            DamageEnemy(best, dmg, (best.Pos - from).Normalized() * 120f, (best.Pos - from).Angle(), thunderOnly, grantIntent: false, triggerChain: false);
            from = best.Pos;
        }
        World.EmitAudio("thunder");
    }

    private void TriggerLotusExplosion(Vector2 center, float radius, float dmg)
    {
        World.ShockRings.Add(new ShockRingVfx
        {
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

        var lanternOnly = new[] { SwordSchool.Lantern };
        for (int i = 0; i < World.Enemies.Count; i++)
        {
            var e = World.Enemies[i];
            if (e.Dead) continue;
            if (e.Pos.DistanceSquaredTo(center) <= (radius + e.Radius) * (radius + e.Radius))
            {
                Vector2 dir = (e.Pos - center).Normalized();
                DamageEnemy(e, dmg, dir * 210f, dir.Angle(), lanternOnly, grantIntent: false, triggerChain: false);
            }
        }
    }

    private void DetonateThunderMine(ThunderMineState mine)
    {
        if (mine.Detonated) return;
        mine.Detonated = true;
        World.EmitAudio("thunder");
        AddDirectionalShake(Vector2.Down, 0.24f);

        SpawnLightningBolt(mine.Pos + new Vector2((float)(World.Rng.NextDouble() * 40 - 20), -260f), mine.Pos, 6.0f, SwordManual.SchoolCore(SwordSchool.Thunder));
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

        var thunderOnly = new[] { SwordSchool.Thunder };
        for (int i = 0; i < World.Enemies.Count; i++)
        {
            var e = World.Enemies[i];
            if (e.Dead) continue;
            if (e.Pos.DistanceSquaredTo(mine.Pos) <= (mine.Radius + e.Radius) * (mine.Radius + e.Radius))
            {
                Vector2 dir = (e.Pos - mine.Pos).Normalized();
                DamageEnemy(e, mine.Damage, dir * 280f, dir.Angle(), thunderOnly, grantIntent: true, triggerChain: false);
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
            float offset = (float)(World.Rng.NextDouble() * 2.0 - 1.0) * jag;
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

            var list = new List<SwordSchool> { w.School };
            if (w.HasThunder && !list.Contains(SwordSchool.Thunder)) list.Add(SwordSchool.Thunder);
            if (w.HasLantern && !list.Contains(SwordSchool.Lantern)) list.Add(SwordSchool.Lantern);

            for (int eIdx = 0; eIdx < World.Enemies.Count; eIdx++)
            {
                var e = World.Enemies[eIdx];
                if (e.Dead || w.HitIds.Contains(e.Id)) continue;
                if (e.Pos.DistanceSquaredTo(w.Pos) <= (w.Radius * 0.72f + e.Radius) * (w.Radius * 0.72f + e.Radius))
                {
                    w.HitIds.Add(e.Id);
                    DamageEnemy(e, w.Damage, w.Dir * 390f, w.Dir.Angle(), list, grantIntent: true, triggerChain: true);
                }
            }

            if (w.Age >= w.Duration) World.Waves.RemoveAt(i);
        }
    }

    private void UpdateFlyingSwords(float dt)
    {
        for (int i = World.FlyingSwords.Count - 1; i >= 0; i--)
        {
            var sw = World.FlyingSwords[i];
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

            var list = new List<SwordSchool> { sw.School };
            if (sw.HasThunder && !list.Contains(SwordSchool.Thunder)) list.Add(SwordSchool.Thunder);
            if (sw.HasLantern && !list.Contains(SwordSchool.Lantern)) list.Add(SwordSchool.Lantern);

            for (int eIdx = 0; eIdx < World.Enemies.Count; eIdx++)
            {
                var e = World.Enemies[eIdx];
                if (e.Dead || sw.HitIds.Contains(e.Id)) continue;
                if (e.Pos.DistanceSquaredTo(sw.Pos) <= (24f + e.Radius) * (24f + e.Radius))
                {
                    sw.HitIds.Add(e.Id);
                    sw.PiercesLeft--;
                    DamageEnemy(e, sw.Damage, sw.Vel.Normalized() * 170f, sw.Angle, list, grantIntent: true, triggerChain: sw.HasThunder);
                    if (sw.HasLantern)
                        TriggerLotusExplosion(e.Pos, 88f * World.Hero.RangeMult, 24f * World.Hero.DamageMult);
                    World.EmitAudio("hit");
                    if (sw.PiercesLeft <= 0) break;
                }
            }

            if (sw.Age >= sw.Duration || sw.PiercesLeft <= 0)
                World.FlyingSwords.RemoveAt(i);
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
        var lanternOnly = new[] { SwordSchool.Lantern };
        for (int i = World.FireRings.Count - 1; i >= 0; i--)
        {
            var ring = World.FireRings[i];
            ring.Age += dt;
            ring.TickTimer -= dt;
            if (ring.TickTimer <= 0f)
            {
                ring.TickTimer = 0.36f;
                if (ring.HealHeroInside && World.Hero.Pos.DistanceTo(ring.Pos) <= ring.Radius)
                    World.Hero.Hp = Mathf.Min(World.Hero.MaxHp, World.Hero.Hp + 2.5f);

                for (int eIdx = 0; eIdx < World.Enemies.Count; eIdx++)
                {
                    var e = World.Enemies[eIdx];
                    if (e.Dead) continue;
                    if (e.Pos.DistanceSquaredTo(ring.Pos) <= (ring.Radius + e.Radius) * (ring.Radius + e.Radius))
                        DamageEnemy(e, ring.DamagePerTick, Vector2.Zero, 0f, lanternOnly, grantIntent: false, triggerChain: false);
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
                ApplyArcDamage(echo.Pos, echo.FacingAngle, Mathf.DegToRad(280f), rad + 12f, 44f * World.Hero.DamageMult, 240f, list, out _, triggerChain: echo.HasThunder);
            }
            if (echo.Age >= echo.Duration) World.ShadowEchoes.RemoveAt(i);
        }
    }

    private void UpdateHordeDirector(float dt)
    {
        // Trigger Boss at KillsToBoss!
        if (!World.BossSpawned && World.KillCount >= World.KillsToBoss)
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

    private void SpawnBoss()
    {
        World.BossSpawned = true;
        Vector2 spawnPos = World.Hero.Pos + World.Hero.AimDir * 460f;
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

            World.Enemies.Add(CreateEnemy(kind, pos));
        }
    }

    private EnemyState CreateEnemy(EnemyKind kind, Vector2 pos)
    {
        return kind switch
        {
            EnemyKind.Charger => new EnemyState
            {
                Id = World.NextEnemyId++,
                Kind = EnemyKind.Charger,
                Pos = pos,
                Hp = 68f,
                MaxHp = 68f,
                Radius = 21f,
                Speed = 195f,
                AttackCooldown = 1.4f,
                WalkPhase = (float)(World.Rng.NextDouble() * 6.28)
            },
            EnemyKind.Brute => new EnemyState
            {
                Id = World.NextEnemyId++,
                Kind = EnemyKind.Brute,
                Pos = pos,
                Hp = 240f,
                MaxHp = 240f,
                Radius = 35f,
                Speed = 112f,
                AttackCooldown = 1.8f,
                WalkPhase = (float)(World.Rng.NextDouble() * 6.28)
            },
            _ => new EnemyState
            {
                Id = World.NextEnemyId++,
                Kind = EnemyKind.Wisp,
                Pos = pos,
                Hp = 38f,
                MaxHp = 38f,
                Radius = 17f,
                Speed = 152f + (float)(World.Rng.NextDouble() * 34.0),
                AttackCooldown = 0.8f,
                WalkPhase = (float)(World.Rng.NextDouble() * 6.28)
            }
        };
    }

    private void UpdateEnemies(float dt)
    {
        var hero = World.Hero;
        var lanternOnly = new[] { SwordSchool.Lantern };

        for (int i = World.Enemies.Count - 1; i >= 0; i--)
        {
            var e = World.Enemies[i];
            if (e.Dead)
            {
                World.Enemies.RemoveAt(i);
                continue;
            }

            if (e.Kind != EnemyKind.Boss && e.Pos.DistanceSquaredTo(hero.Pos) > 1650f * 1650f)
            {
                World.Enemies.RemoveAt(i);
                continue;
            }

            e.HitFlashTimer = Mathf.Max(0f, e.HitFlashTimer - dt);
            e.StaggerTimer = Mathf.Max(0f, e.StaggerTimer - dt);
            e.AttackCooldown = Mathf.Max(0f, e.AttackCooldown - dt);
            e.Squash = Mathf.Lerp(e.Squash, 1f, 1f - Mathf.Exp(-12f * dt));

            if (e.BurnTimer > 0f)
            {
                e.BurnTimer -= dt;
                e.BurnTickTimer -= dt;
                if (e.BurnTickTimer <= 0f)
                {
                    e.BurnTickTimer = 0.42f;
                    DamageEnemy(e, 11f * hero.DamageMult, Vector2.Zero, 0f, lanternOnly, grantIntent: false, triggerChain: false);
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
                    ExecuteEnemyTelegraphedAttack(e, hero);
                }
            }
            else if (e.ChargeTimer > 0f)
            {
                e.ChargeTimer -= dt;
                float spd = e.Kind == EnemyKind.Boss ? 820f : 680f;
                e.Vel = e.ChargeDir * spd;
                if (dist <= e.Radius + 22f)
                    DamageHero(e.Kind == EnemyKind.Boss ? 22f : 14f, e.ChargeDir * 300f);
            }
            else if (e.StaggerTimer <= 0f)
            {
                if (e.Kind == EnemyKind.Boss && e.AttackCooldown <= 0f)
                {
                    bool enraged = e.Hp < e.MaxHp * 0.5f;
                    int pat = dist < 175f ? 1 : (World.Rng.Next(3));
                    e.BossPattern = pat;
                    e.TelegraphDuration = enraged ? 0.62f : 0.78f;
                    e.TelegraphTimer = e.TelegraphDuration;
                    e.TelegraphTarget = pat == 1 ? e.Pos : hero.Pos + dir * 100f;
                }
                else if (e.Kind == EnemyKind.Charger && e.AttackCooldown <= 0f && dist < 340f && dist > 110f)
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
                    e.WalkPhase += dt * (e.Kind == EnemyKind.Brute || e.Kind == EnemyKind.Boss ? 5.2f : 9.5f);

                    if (e.Kind == EnemyKind.Wisp && dist <= e.Radius + 18f && e.AttackCooldown <= 0f)
                    {
                        e.AttackCooldown = 0.95f;
                        DamageHero(8f, dir * 180f);
                    }
                }
            }
            else
            {
                e.Vel = Vector2.Zero;
            }

            e.KnockbackVel = e.KnockbackVel.Lerp(Vector2.Zero, 1f - Mathf.Exp(-10f * dt));
            e.Pos += (e.Vel + e.KnockbackVel) * dt;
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
            if (hero.Pos.DistanceTo(e.Pos) <= 128f)
                DamageHero(20f, (hero.Pos - e.Pos).Normalized() * 340f);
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
                if (hero.Pos.DistanceTo(e.Pos) <= 195f)
                    DamageHero(24f, (hero.Pos - e.Pos).Normalized() * 420f);
            }
            else
            {
                // Triple / Five-way crimson blade fan
                Vector2 aim = (e.TelegraphTarget - e.Pos).Normalized();
                int count = enraged ? 5 : 3;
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
                        Damage = 16f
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
            s.Age += dt;
            s.Pos += s.Dir * s.Speed * dt;
            if (s.Pos.DistanceTo(hero.Pos) <= s.Radius + 16f)
            {
                DamageHero(s.Damage, s.Dir * 240f);
                World.EnemyShots.RemoveAt(i);
                continue;
            }
            if (s.Age >= s.Duration) World.EnemyShots.RemoveAt(i);
        }
    }

    private void DamageHero(float amount, Vector2 push)
    {
        var h = World.Hero;
        if (h.InvulnTimer > 0f || World.GameOver || World.Victory) return;

        h.Hp = Mathf.Max(0f, h.Hp - amount);
        h.InvulnTimer = 0.55f;
        h.HurtFlashTimer = 0.20f;
        h.LungeTimer = 0.08f;
        h.LungeVel = push;
        AddDirectionalShake(push, 0.40f);
        World.EmitAudio("hurt");

        if (h.Hp <= 0f)
        {
            World.GameOver = true;
            AddCallout(h.Pos + new Vector2(0, -60), "剑断身陨 · 按 R 重战", new Color(1f, 0.35f, 0.35f), 1.4f);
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
            World.Corpses[i].Age += dt;
            World.Corpses[i].Pos += World.Corpses[i].KnockDir * (65f * dt * (1f - World.Corpses[i].Age / World.Corpses[i].Duration));
            if (World.Corpses[i].Age >= World.Corpses[i].Duration) World.Corpses.RemoveAt(i);
        }
        for (int i = World.DamageNumbers.Count - 1; i >= 0; i--)
        {
            var dn = World.DamageNumbers[i];
            dn.Age += dt;
            dn.Pos += dn.Vel * dt;
            dn.Vel.Y += 290f * dt; // Crisp gravity bounce!
            if (dn.Age >= dn.Duration) World.DamageNumbers.RemoveAt(i);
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
            if (p.Age >= p.Duration) World.Particles.RemoveAt(i);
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

    private void SpawnBurstParticles(Vector2 pos, Color color, int count, float speed, bool additive)
    {
        if (World.LowVfx) count = Math.Max(1, count / 3);
        if (World.Particles.Count > 480) return;

        for (int i = 0; i < count; i++)
        {
            float a = (float)(World.Rng.NextDouble() * Math.PI * 2.0);
            float spd = speed * (0.4f + (float)World.Rng.NextDouble() * 0.85f);
            World.Particles.Add(new InkParticle
            {
                Pos = pos,
                Vel = Vector2.FromAngle(a) * spd,
                Size = additive ? (3.5f + (float)World.Rng.NextDouble() * 4.5f) : (4.5f + (float)World.Rng.NextDouble() * 6.5f),
                Age = 0f,
                Duration = 0.22f + (float)World.Rng.NextDouble() * 0.24f,
                Color = color,
                Additive = additive,
                Elongated = additive
            });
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
