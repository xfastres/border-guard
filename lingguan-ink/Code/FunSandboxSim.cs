using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

internal sealed partial class FunSandboxSim
{
    internal static readonly FunStyleInfo[] Styles =
    [
        new(FunStyle.Torrent, "回锋 · 万剑洪流", "36剑方向洪流",
            new Color(.42f, .92f, .84f), new Color(.74f, 1f, .96f),
            "指哪喷哪 · 青玉剑群自动折返穿杀",
            "万剑回身 · 全屏飞剑极速贯回+护身爆环",
            "扇影剑雨 · 180° 穿透剑幕横扫",
            "万剑归宗 · 满屏天降剑雨+终焉巨剑"),
        new(FunStyle.Thunder, "鸣雷 · 暴走电链", "满屏疯狂跳电",
            new Color(.75f, .54f, 1f), new Color(.92f, .82f, 1f),
            "紫电刀光 · 劈中立刻在怪堆疯狂跳电链",
            "天雷引爆 · 全屏带雷敌同落九霄雷柱+二次电链",
            "雷极脉冲 · 麻痹震飞周身并挂满雷印",
            "紫霄灭世 · 连续狂劈数十道索敌天雷"),
        new(FunStyle.Inferno, "燃灯 · 燎原核爆", "铺满火海一键炸屏",
            new Color(1f, .44f, .21f), new Color(1f, .80f, .44f),
            "烈焰剑浪 · 泼洒叠加燃烧的焦土火海",
            "焚天核爆 · 全屏火海与着火怪连环大爆炸+回血",
            "聚焰红莲 · 强力聚怪成团并瞬间点燃",
            "业火燎原 · 八朵巨型火莲烧穿视野"),
        new(FunStyle.Frost, "玄冰 · 冻雕全碎", "冰封多米诺核爆",
            new Color(.46f, .86f, 1f), new Color(.84f, .97f, 1f),
            "寒霜剑波 · 瞬间将妖群冻成晶莹冰雕",
            "碎玉一斩 · 打碎任意冰雕触发全屏连锁冰爆",
            "霜环封域 · 一键冰封周围整圈妖潮",
            "绝对零度 · 全屏冻结后轰然齐碎"),
        new(FunStyle.Cleaver, "断岳 · 霸体大剑气", "不减速半屏巨刃",
            new Color(1f, .81f, .34f), new Color(1f, .95f, .72f),
            "满速霸体 · 巨幅金色大剑气横扫半屏",
            "一剑开天 · 贯穿全屏的超粗金色月牙波",
            "震岳跃斩 · 霸体突进砸地+震起金浪",
            "开天辟地 · 四向 360° 毁天灭地巨型剑轮"),
    ];

    internal readonly Random Rng = new(20261220);
    internal Action<string>? PlaySfx;

    // Hero state (synced for InkActorArt rendering)
    internal Vector2 HeroPos;
    internal Vector2 HeroVel;
    internal Vector2 AimDir = Vector2.Right;
    internal float FacingAngle;
    internal float HeroHp = 180f;
    internal float HeroMaxHp = 180f;
    internal float Intent; // 0..100
    internal float WalkPhase;
    internal float BreathPhase;
    internal float InvulnTimer;
    internal float HurtFlash;
    internal float DashTimer;
    internal Vector2 DashDir;
    internal float AttackAnimTimer;
    internal float AttackAnimDur = .22f;
    internal int SwingSign = 1;
    internal int SwingStep;
    internal int SwingKind;
    internal float SlashAngle;
    internal readonly Vector2[] HairTrail = new Vector2[6];
    internal readonly Vector2[] RibbonA = new Vector2[7];
    internal readonly Vector2[] RibbonB = new Vector2[7];

    // Cooldowns & timers
    internal float LmbCd;
    internal float RmbCd;
    internal float RmbMaxCd = 2.4f;
    internal float DashCd;
    internal float DashMaxCd = 1.05f;
    internal float ECd;
    internal float EMaxCd = 4.2f;
    internal float QCd;
    internal float QMaxCd = 1.2f;

    // Active style & power-up stacks (every stack produces obvious visual + gameplay change!)
    internal FunStyle Style = FunStyle.Torrent;
    internal bool AutoAttack;
    internal int Level = 1;
    internal float Xp;
    internal float XpToNext = 60f;
    internal int Kills;
    internal int Combo;
    internal int BestCombo;
    internal float ComboTimer;
    internal float Elapsed;
    internal float SpawnTimer;
    internal float EliteTimer = 18f;
    internal bool GameOver;

    // Cross-school & power stacks
    internal int ExtraSwordsLevel;   // +10 returning jade swords per attack!
    internal int ChainBoltLevel;     // All hits spark wild lightning chains!
    internal int InfernoTrailLevel;  // All hits spawn stacking fire pools & RMB detonates!
    internal int FrostShatterLevel;  // All hits freeze enemies & trigger domino ice shatter!
    internal int GiantBladeLevel;    // +50% slash size + giant golden crescent wave!
    internal int FrenzyLevel;        // +35% attack speed + +22% crit chance + crimson crits!
    internal int MagnetLevel;        // Giant orb pickup + faster speed + heal on kill waves!
    internal int NovaRmbLevel;       // -35% RMB CD + bursts 4 crescent waves on RMB!
    internal readonly List<string> PickedHistory = new();

    // Juice!
    internal float Hitstop;
    internal float Shake;
    internal Vector2 ShakeOffset;
    internal float FlashAlpha;
    internal Color FlashColor = Colors.White;
    internal string BannerText = "";
    internal float BannerTimer;
    internal Color BannerColor = new(1f, .90f, .62f);

    // Delayed ult events
    private float _thunderStormTimer;
    private float _thunderStormTick;
    private float _absoluteZeroTimer;
    private float _cleaverWheelTimer;
    private int _cleaverWheelLeft;

    // World entities
    internal readonly List<FunEnemy> Enemies = new(256);
    internal readonly List<FunSword> Swords = new(160);
    internal readonly List<FunCrescentWave> Waves = new(64);
    internal readonly List<FunFirePool> FirePools = new(48);
    internal readonly List<FunSkySword> SkySwords = new(48);
    internal readonly List<FunSlashVfx> Slashes = new(32);
    internal readonly List<FunBoltVfx> Bolts = new(96);
    internal readonly List<FunRingVfx> Rings = new(48);
    internal readonly List<FunPillarVfx> Pillars = new(32);
    internal readonly List<FunParticle> Particles = new(384);
    internal readonly List<FunCorpse> Corpses = new(64);
    internal readonly List<FunOrb> Orbs = new(192);
    internal readonly List<FunFloatText> Texts = new(96);
    internal readonly List<FunAfterimage> Afterimages = new(24);
    private readonly List<FunEnemy> _shatterQueue = new(32);
    private int _nextEnemyId = 1;

    // Pending level-up choices
    internal bool UpgradeOpen;
    internal readonly List<FunUpgradeCard> CurrentChoices = new(3);

    internal FunStyleInfo StyleInfo => Styles[(int)Style];
    internal float AttackSpeedMult => 1f + FrenzyLevel * .34f;
    internal float SizeMult => 1f + GiantBladeLevel * .36f;
    internal float CritChance => Mathf.Min(.85f, .16f + FrenzyLevel * .22f);

    internal void Reset(FunStyle startStyle = FunStyle.Torrent)
    {
        Style = startStyle;
        HeroPos = Vector2.Zero;
        HeroVel = Vector2.Zero;
        AimDir = Vector2.Right;
        FacingAngle = 0f;
        HeroMaxHp = 180f;
        HeroHp = HeroMaxHp;
        Intent = 35f;
        WalkPhase = BreathPhase = 0f;
        InvulnTimer = HurtFlash = DashTimer = AttackAnimTimer = 0f;
        LmbCd = RmbCd = DashCd = ECd = QCd = 0f;
        Level = 1;
        Xp = 0f;
        XpToNext = 55f;
        Kills = Combo = BestCombo = 0;
        ComboTimer = Elapsed = SpawnTimer = 0f;
        EliteTimer = 16f;
        GameOver = false;
        UpgradeOpen = false;
        CurrentChoices.Clear();
        ExtraSwordsLevel = ChainBoltLevel = InfernoTrailLevel = FrostShatterLevel = 0;
        GiantBladeLevel = FrenzyLevel = MagnetLevel = NovaRmbLevel = 0;
        PickedHistory.Clear();
        Hitstop = Shake = FlashAlpha = BannerTimer = 0f;
        _thunderStormTimer = _thunderStormTick = _absoluteZeroTimer = _cleaverWheelTimer = 0f;
        _cleaverWheelLeft = 0;
        _nextEnemyId = 1;

        Enemies.Clear(); Swords.Clear(); Waves.Clear(); FirePools.Clear();
        SkySwords.Clear(); Slashes.Clear(); Bolts.Clear(); Rings.Clear();
        Pillars.Clear(); Particles.Clear(); Corpses.Clear(); Orbs.Clear();
        Texts.Clear(); Afterimages.Clear();

        for (int i = 0; i < HairTrail.Length; i++) HairTrail[i] = HeroPos + new Vector2(-i * 4f, -34f);
        for (int i = 0; i < RibbonA.Length; i++) RibbonA[i] = HeroPos + new Vector2(-i * 5f, -30f);
        for (int i = 0; i < RibbonB.Length; i++) RibbonB[i] = HeroPos + new Vector2(-i * 5f, -26f);

        // Immediate dense pack so slicing begins within 2 seconds!
        SpawnPack(24, 340f, 520f, false);
        ShowBanner($"{StyleInfo.Name} · {StyleInfo.Tag}", StyleInfo.Primary, 2.2f);
    }

    internal void Step(float dt, Vector2 moveInput, Vector2 aimDir, bool lmbHeld, bool rmbPressed, bool dashPressed, bool ePressed, bool qPressed)
    {
        if (GameOver || UpgradeOpen) return;

        // Visual shake & banner tick even during hitstop
        if (BannerTimer > 0f) BannerTimer = Mathf.Max(0f, BannerTimer - dt);
        if (FlashAlpha > 0f) FlashAlpha = Mathf.Max(0f, FlashAlpha - dt * 3.4f);
        if (Shake > 0f)
        {
            Shake = Mathf.Max(0f, Shake - dt * 32f);
            float ang = (float)(Rng.NextDouble() * Math.Tau);
            ShakeOffset = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Shake;
        }
        else ShakeOffset = Vector2.Zero;

        if (Hitstop > 0f)
        {
            Hitstop = Mathf.Max(0f, Hitstop - dt);
            return;
        }

        Elapsed += dt;
        BreathPhase += dt * 3.2f;
        if (ComboTimer > 0f)
        {
            ComboTimer -= dt;
            if (ComboTimer <= 0f) Combo = 0;
        }

        if (aimDir.LengthSquared() > .001f)
        {
            AimDir = aimDir.Normalized();
            FacingAngle = Mathf.LerpAngle(FacingAngle, AimDir.Angle(), Mathf.Min(1f, dt * 18f));
        }

        // Cooldowns
        LmbCd = Mathf.Max(0f, LmbCd - dt);
        RmbCd = Mathf.Max(0f, RmbCd - dt);
        DashCd = Mathf.Max(0f, DashCd - dt);
        ECd = Mathf.Max(0f, ECd - dt);
        QCd = Mathf.Max(0f, QCd - dt);
        InvulnTimer = Mathf.Max(0f, InvulnTimer - dt);
        HurtFlash = Mathf.Max(0f, HurtFlash - dt);
        AttackAnimTimer = Mathf.Max(0f, AttackAnimTimer - dt);

        // Passive gentle intent trickle + movement
        Intent = Mathf.Min(100f, Intent + dt * 1.8f);

        // Dash
        if (dashPressed && DashCd <= 0f)
            DoDash(moveInput.LengthSquared() > .01f ? moveInput.Normalized() : AimDir);

        // Movement: NEVER slow the player down while attacking!
        float moveSpeed = 340f + MagnetLevel * 28f;
        if (DashTimer > 0f)
        {
            DashTimer -= dt;
            HeroVel = DashDir * 980f;
            if ((int)(Elapsed * 60f) % 2 == 0)
                Afterimages.Add(new FunAfterimage { Pos = HeroPos, Duration = .22f, Tint = StyleInfo.Primary });
        }
        else
        {
            Vector2 desired = moveInput.LengthSquared() > .01f ? moveInput.Normalized() * moveSpeed : Vector2.Zero;
            HeroVel = HeroVel.Lerp(desired, Mathf.Min(1f, dt * 16f));
        }
        HeroPos += HeroVel * dt;
        if (HeroVel.LengthSquared() > 400f)
            WalkPhase += dt * Mathf.Clamp(HeroVel.Length() / 32f, 4f, 12f);

        UpdateTrails(dt);

        // Combat actions
        if (qPressed && Intent >= 100f && QCd <= 0f)
            DoUltimate();
        if (rmbPressed && RmbCd <= 0f)
            DoRightClick();
        if (ePressed && ECd <= 0f)
            DoSkillE();
        if ((lmbHeld || AutoAttack) && LmbCd <= 0f)
            DoPrimaryAttack();

        // Update delayed ultimates
        UpdateUltEffects(dt);

        // Update projectiles, pools, sky swords
        UpdateSwords(dt);
        UpdateWaves(dt);
        UpdateFirePools(dt);
        UpdateSkySwords(dt);

        // Update enemies & spawning
        UpdateSpawning(dt);
        UpdateEnemies(dt);

        // Update XP orbs & VFX
        UpdateOrbs(dt);
        UpdateVfx(dt);
    }

    private void DoPrimaryAttack()
    {
        Vector2 dir = AimDir;
        if (AutoAttack)
        {
            var near = FindNearestEnemy(HeroPos, 700f);
            if (near != null) dir = (near.Pos - HeroPos).Normalized();
        }
        AimDir = dir;
        FacingAngle = dir.Angle();
        SwingSign = -SwingSign;
        SwingStep = (SwingStep + 1) % 3;
        AttackAnimDur = Mathf.Max(.11f, .21f / AttackSpeedMult);
        AttackAnimTimer = AttackAnimDur;
        SlashAngle = dir.Angle();
        SwingKind = SwingStep == 2 ? 3 : SwingStep;

        switch (Style)
        {
            case FunStyle.Torrent:
                PrimaryTorrent(dir);
                break;
            case FunStyle.Thunder:
                PrimaryThunder(dir);
                break;
            case FunStyle.Inferno:
                PrimaryInferno(dir);
                break;
            case FunStyle.Frost:
                PrimaryFrost(dir);
                break;
            case FunStyle.Cleaver:
                PrimaryCleaver(dir);
                break;
        }

        // Cross-school multiplicative upgrades trigger on EVERY primary attack!
        if (ExtraSwordsLevel > 0 && Style != FunStyle.Torrent)
            SpawnTorrentVolley(dir, 5 + ExtraSwordsLevel * 5, 360f, 34f, Styles[0].Primary);

        if (GiantBladeLevel > 0 && Style != FunStyle.Cleaver)
        {
            SpawnCrescentWave(HeroPos + dir * 24f, dir, 760f, 76f * SizeMult, 1.05f, 38f + GiantBladeLevel * 16f, .44f, Styles[4].Primary);
        }
    }

    // 1. 36剑方向洪流
    private void PrimaryTorrent(Vector2 dir)
    {
        int count = Math.Min(36, 9 + ExtraSwordsLevel * 9 + (Level >= 4 ? 6 : 0) + (Level >= 7 ? 6 : 0));
        SpawnTorrentVolley(dir, count, 430f * SizeMult, 34f + Level * 3f, StyleInfo.Primary);
        // Quick close melee crescent so point-blank enemies also get chopped cleanly
        Slashes.Add(new FunSlashVfx { Pos = HeroPos, Angle = dir.Angle(), Radius = 115f * SizeMult, Span = 2.0f, Thickness = 14f, Duration = .15f, Color = StyleInfo.Primary, Core = StyleInfo.Glow, Sign = SwingSign });
        HitArc(HeroPos, dir, 120f * SizeMult, 1.1f, 30f + Level * 3f, StyleInfo.Primary, 160f, true);
        LmbCd = .25f / AttackSpeedMult;
        PlaySfx?.Invoke("flying");
    }

    private void SpawnTorrentVolley(Vector2 dir, int count, float dist, float power, Color tint)
    {
        float fan = Mathf.Min(1.15f, .24f + count * .026f);
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0f : (i / (float)(count - 1) - .5f);
            float jitter = ((float)Rng.NextDouble() - .5f) * .06f;
            Vector2 d = dir.Rotated(t * fan + jitter);
            float sideOff = t * 34f;
            Vector2 start = HeroPos + d * 18f + d.Orthogonal() * sideOff;
            Swords.Add(new FunSword
            {
                Pos = start,
                PrevPos = start,
                Dir = d,
                Speed = 860f + (float)Rng.NextDouble() * 180f,
                DistLeft = dist * (.82f + (float)Rng.NextDouble() * .34f),
                Power = power,
                Scale = count >= 24 ? 1.05f : 1.18f,
                Tint = tint,
                Life = 3.2f
            });
        }
    }

    // 2. 暴走连锁雷
    private void PrimaryThunder(Vector2 dir)
    {
        float radius = 165f * SizeMult;
        float span = 2.45f;
        Slashes.Add(new FunSlashVfx { Pos = HeroPos, Angle = dir.Angle(), Radius = radius, Span = span, Thickness = 22f, Duration = .19f, Color = StyleInfo.Primary, Core = StyleInfo.Glow, Sign = SwingSign });
        int hits = HitArc(HeroPos, dir, radius, span * .54f, 44f + Level * 4f, StyleInfo.Primary, 190f, true, onHit: e =>
        {
            e.ThunderTimer = 6f;
        });
        // Even if nobody in melee arc, shoot a long lightning lance forward so it feels snappy!
        var seedTarget = FindNearestEnemyInCone(HeroPos, dir, 480f, .85f) ?? FindNearestEnemy(HeroPos + dir * 180f, 260f);
        if (seedTarget != null)
        {
            Bolts.Add(new FunBoltVfx { From = HeroPos + new Vector2(0, -18), To = seedTarget.Pos + new Vector2(0, -12), Duration = .22f, Width = 4.6f, Color = StyleInfo.Glow, Seed = Rng.Next() });
            int jumps = 6 + ChainBoltLevel * 5 + (SwingStep == 2 ? 4 : 0);
            TriggerChainLightning(seedTarget, jumps, 36f + Level * 4f + ChainBoltLevel * 12f, 275f);
        }
        else if (hits == 0)
        {
            Bolts.Add(new FunBoltVfx { From = HeroPos + new Vector2(0, -18), To = HeroPos + dir * 240f, Duration = .16f, Width = 3.4f, Color = StyleInfo.Primary, Seed = Rng.Next() });
        }
        LmbCd = .27f / AttackSpeedMult;
        PlaySfx?.Invoke("thunder");
    }

    // 3. 燎原火海 + 引爆
    private void PrimaryInferno(Vector2 dir)
    {
        float radius = 175f * SizeMult;
        float span = 2.55f;
        Slashes.Add(new FunSlashVfx { Pos = HeroPos, Angle = dir.Angle(), Radius = radius, Span = span, Thickness = 26f, Duration = .22f, Color = StyleInfo.Primary, Core = StyleInfo.Glow, Sign = SwingSign });
        HitArc(HeroPos, dir, radius, span * .56f, 42f + Level * 4f, StyleInfo.Primary, 175f, true, onHit: e =>
        {
            e.BurnTimer = 5.5f;
        });
        // Splash 2 stacking fire pools right ahead!
        for (int i = 0; i < 2; i++)
        {
            float dist = (110f + i * 95f) * SizeMult;
            Vector2 p = HeroPos + dir.Rotated((i == 0 ? -.14f : .14f) * SwingSign) * dist;
            SpawnFirePool(p, 74f * SizeMult, 5.2f, 22f + Level * 3f + InfernoTrailLevel * 10f);
        }
        LmbCd = .28f / AttackSpeedMult;
        PlaySfx?.Invoke("fire");
    }

    // 4. 玄冰冻雕 + 一刀全碎
    private void PrimaryFrost(Vector2 dir)
    {
        float radius = 180f * SizeMult;
        float span = 2.35f;
        Slashes.Add(new FunSlashVfx { Pos = HeroPos, Angle = dir.Angle(), Radius = radius, Span = span, Thickness = 22f, Duration = .20f, Color = StyleInfo.Primary, Core = StyleInfo.Glow, Sign = SwingSign });
        HitArc(HeroPos, dir, radius, span * .55f, 38f + Level * 3.5f, StyleInfo.Primary, 130f, true, onHit: e =>
        {
            ApplyFrost(e, .68f + FrostShatterLevel * .25f);
        });
        // Launch piercing frost wave forward that freezes enemies in a line!
        SpawnCrescentWave(HeroPos + dir * 24f, dir, 760f, 82f * SizeMult, 1.15f, 36f + Level * 3.5f, .52f, StyleInfo.Primary, isIce: true);
        LmbCd = .28f / AttackSpeedMult;
        PlaySfx?.Invoke("slash_edge");
    }

    // 5. 断岳霸体大剑气 (ZERO slow-down! Full-speed giant golden crescents!)
    private void PrimaryCleaver(Vector2 dir)
    {
        bool finisher = SwingStep == 2;
        float radius = (finisher ? 265f : 215f) * SizeMult;
        float span = finisher ? 3.25f : 2.65f;
        float dmg = (finisher ? 92f : 62f) + Level * 6f + GiantBladeLevel * 18f;
        Slashes.Add(new FunSlashVfx { Pos = HeroPos, Angle = dir.Angle(), Radius = radius, Span = span, Thickness = finisher ? 42f : 30f, Duration = finisher ? .27f : .21f, Color = StyleInfo.Primary, Core = StyleInfo.Glow, Sign = SwingSign });
        HitArc(HeroPos, dir, radius, span * .55f, dmg, StyleInfo.Primary, finisher ? 360f : 250f, true);
        // Every swing also throws a wide sweeping golden crescent wave!
        SpawnCrescentWave(HeroPos + dir * 28f, dir, 860f, (finisher ? 145f : 108f) * SizeMult, 1.35f, dmg * .78f, finisher ? .60f : .42f, StyleInfo.Primary);
        if (finisher) AddJuice(.030f, 7.5f);
        LmbCd = (finisher ? .34f : .26f) / AttackSpeedMult;
        PlaySfx?.Invoke(finisher ? "slash_heavy" : "heavy");
    }

    private void DoRightClick()
    {
        float cdScale = MathF.Pow(.68f, NovaRmbLevel);
        AttackAnimDur = .26f;
        AttackAnimTimer = .26f;
        SwingKind = 4;
        SlashAngle = AimDir.Angle();

        switch (Style)
        {
            case FunStyle.Torrent:
            {
                // 万剑回身：瞬间召回满屏飞剑（若场上太少先补一圈剑立刻收），到达身旁炸出大环！
                if (Swords.Count < 14)
                {
                    int add = 18;
                    for (int i = 0; i < add; i++)
                    {
                        float a = i * Mathf.Tau / add;
                        Vector2 p = HeroPos + Vector2.FromAngle(a) * 320f;
                        Swords.Add(new FunSword { Pos = p, PrevPos = p, Dir = -Vector2.FromAngle(a), Speed = 1380f, DistLeft = 0f, Power = 62f + Level * 5f, Scale = 1.32f, Returning = true, Recalled = true, Tint = StyleInfo.Glow, Life = 2.2f });
                    }
                }
                foreach (var s in Swords)
                {
                    s.Returning = true;
                    s.Recalled = true;
                    s.Speed = MathF.Max(s.Speed, 1420f);
                    s.Power *= 1.55f;
                    s.HitIds.Clear();
                }
                Rings.Add(new FunRingVfx { Pos = HeroPos, StartR = 26f, MaxR = 220f * SizeMult, Duration = .34f, Width = 8f, Color = StyleInfo.Primary, Filled = true });
                HitCircle(HeroPos, 210f * SizeMult, 72f + Level * 6f, StyleInfo.Glow, 340f, true);
                AddJuice(.042f, 10f);
                SpawnText(HeroPos + new Vector2(0, -52), "万剑回身!", StyleInfo.Glow, 1.35f, true);
                PlaySfx?.Invoke("array");
                RmbMaxCd = 2.3f * cdScale;
                break;
            }
            case FunStyle.Thunder:
            {
                // 天雷引爆：所有带雷印或视野内敌人同时降下九霄雷柱 + 引发二次闪电链！
                int struck = 0;
                for (int i = Enemies.Count - 1; i >= 0; i--)
                {
                    var e = Enemies[i];
                    if (e.Dead) continue;
                    if (e.ThunderTimer > 0f || e.Pos.DistanceSquaredTo(HeroPos) < 520f * 520f)
                    {
                        StrikeSkyThunder(e.Pos, 118f * SizeMult, 105f + Level * 9f);
                        if (struck < 8) TriggerChainLightning(e, 5 + ChainBoltLevel * 3, 45f + Level * 4f, 260f);
                        e.ThunderTimer = 0f;
                        struck++;
                        if (struck >= 16) break;
                    }
                }
                if (struck == 0) StrikeSkyThunder(HeroPos + AimDir * 240f, 160f * SizeMult, 120f + Level * 9f);
                AddJuice(.048f, 12.5f);
                Flash(StyleInfo.Primary, .22f);
                SpawnText(HeroPos + new Vector2(0, -52), "九霄雷殛!", StyleInfo.Glow, 1.4f, true);
                PlaySfx?.Invoke("net");
                RmbMaxCd = 2.6f * cdScale;
                break;
            }
            case FunStyle.Inferno:
            {
                // 焚天核爆：把全屏火海 + 所有着火怪瞬间连环引爆成冲天火莲！
                DetonateAllFire();
                RmbMaxCd = 2.5f * cdScale;
                break;
            }
            case FunStyle.Frost:
            {
                // 碎玉一斩：大范围横斩，打中冰雕引发多米诺全屏连锁碎冰爆！
                float r = 270f * SizeMult;
                Slashes.Add(new FunSlashVfx { Pos = HeroPos, Angle = AimDir.Angle(), Radius = r, Span = 3.5f, Thickness = 38f, Duration = .28f, Color = StyleInfo.Primary, Core = Colors.White, Sign = SwingSign });
                Rings.Add(new FunRingVfx { Pos = HeroPos, StartR = 20f, MaxR = r, Duration = .32f, Width = 8f, Color = StyleInfo.Glow });
                int shattered = 0;
                for (int i = Enemies.Count - 1; i >= 0; i--)
                {
                    var e = Enemies[i];
                    if (e.Dead) continue;
                    if (e.Pos.DistanceTo(HeroPos) <= r + e.Radius)
                    {
                        if (e.FreezeTimer > 0f)
                        {
                            QueueShatter(e);
                            shattered++;
                        }
                        else
                        {
                            DamageEnemy(e, 84f + Level * 7f, (e.Pos - HeroPos).Normalized(), 260f, StyleInfo.Glow, true, true);
                            ApplyFrost(e, 1.1f);
                        }
                    }
                }
                // Even distant frozen statues feel the shockwave if any statue was hit!
                if (shattered > 0)
                {
                    foreach (var e in Enemies)
                        if (!e.Dead && e.FreezeTimer > 0f && e.Pos.DistanceSquaredTo(HeroPos) < 620f * 620f)
                            QueueShatter(e);
                    FlushShatters();
                }
                AddJuice(.048f, 12f);
                SpawnText(HeroPos + new Vector2(0, -52), shattered > 0 ? $"碎玉连爆 ×{shattered}!" : "玄冰破!", StyleInfo.Glow, 1.4f, true);
                PlaySfx?.Invoke("hit_crit");
                RmbMaxCd = 2.4f * cdScale;
                break;
            }
            case FunStyle.Cleaver:
            {
                // 一剑开天：贯穿整张屏幕的超粗金色巨型月牙剑气波！
                float dmg = 165f + Level * 14f + GiantBladeLevel * 38f;
                Slashes.Add(new FunSlashVfx { Pos = HeroPos, Angle = AimDir.Angle(), Radius = 290f * SizeMult, Span = 3.2f, Thickness = 50f, Duration = .30f, Color = StyleInfo.Primary, Core = Colors.White, Sign = SwingSign });
                SpawnCrescentWave(HeroPos + AimDir * 30f, AimDir, 1080f, 210f * SizeMult, 1.65f, dmg, 1.05f, StyleInfo.Primary);
                HitArc(HeroPos, AimDir, 280f * SizeMult, 1.55f, dmg * .85f, StyleInfo.Glow, 440f, true);
                AddJuice(.055f, 14f);
                Flash(StyleInfo.Primary, .22f);
                SpawnText(HeroPos + new Vector2(0, -52), "一剑开天!", StyleInfo.Glow, 1.45f, true);
                PlaySfx?.Invoke("slash_heavy");
                RmbMaxCd = 2.4f * cdScale;
                break;
            }
        }

        // Cross-school bonuses on RMB!
        if (InfernoTrailLevel > 0 && Style != FunStyle.Inferno && FirePools.Count > 0)
            DetonateAllFire();

        if (NovaRmbLevel > 0)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = AimDir.Rotated(i * Mathf.Pi * .5f);
                SpawnCrescentWave(HeroPos + d * 24f, d, 840f, 110f * SizeMult, 1.25f, 65f + Level * 6f, .55f, StyleInfo.Primary);
            }
        }
        RmbCd = RmbMaxCd;
    }

    private void DoSkillE()
    {
        ECd = EMaxCd;
        AttackAnimDur = .22f;
        AttackAnimTimer = .22f;
        switch (Style)
        {
            case FunStyle.Torrent:
                // 扇影剑雨：180° 泼洒 24 把高速穿透青玉剑
                SpawnTorrentVolley(AimDir, 24 + ExtraSwordsLevel * 6, 560f, 52f + Level * 5f, StyleInfo.Glow);
                SpawnText(HeroPos + new Vector2(0, -48), "扇影剑雨!", StyleInfo.Primary, 1.2f, true);
                PlaySfx?.Invoke("flying");
                break;
            case FunStyle.Thunder:
                // 雷极脉冲：周身紫电震荡波，全部挂雷印并麻痹弹飞
                Rings.Add(new FunRingVfx { Pos = HeroPos, StartR = 24f, MaxR = 320f * SizeMult, Duration = .36f, Width = 10f, Color = StyleInfo.Primary, Filled = true });
                HitCircle(HeroPos, 320f * SizeMult, 65f + Level * 6f, StyleInfo.Glow, 340f, true, onHit: e =>
                {
                    e.ThunderTimer = 7f;
                    e.Stagger = .45f;
                    Bolts.Add(new FunBoltVfx { From = HeroPos, To = e.Pos, Duration = .22f, Width = 3.5f, Color = StyleInfo.Glow, Seed = Rng.Next() });
                });
                AddJuice(.036f, 9f);
                SpawnText(HeroPos + new Vector2(0, -48), "雷极脉冲!", StyleInfo.Glow, 1.2f, true);
                PlaySfx?.Invoke("thunder");
                break;
            case FunStyle.Inferno:
                // 聚焰红莲：扔出一盏强力吸怪火灯
                Vector2 lamp = HeroPos + AimDir * 190f;
                FirePools.Add(new FunFirePool { Pos = lamp, Radius = 145f * SizeMult, Life = 4.5f, MaxLife = 4.5f, Power = 36f + Level * 4f, PullsEnemies = true });
                Rings.Add(new FunRingVfx { Pos = lamp, StartR = 160f, MaxR = 20f, Duration = .42f, Width = 6f, Color = StyleInfo.Glow });
                SpawnText(lamp + new Vector2(0, -40), "聚焰红莲!", StyleInfo.Glow, 1.2f, true);
                PlaySfx?.Invoke("garden");
                break;
            case FunStyle.Frost:
                // 霜环封域：瞬间冰封周身 340px 所有妖潮，完美衔接右键全碎！
                Rings.Add(new FunRingVfx { Pos = HeroPos, StartR = 20f, MaxR = 340f * SizeMult, Duration = .38f, Width = 12f, Color = StyleInfo.Primary, Filled = true });
                HitCircle(HeroPos, 340f * SizeMult, 48f + Level * 4f, StyleInfo.Glow, 80f, true, onHit: e => ApplyFrost(e, 1.5f));
                AddJuice(.036f, 8.5f);
                SpawnText(HeroPos + new Vector2(0, -48), "霜环封域!", StyleInfo.Glow, 1.25f, true);
                PlaySfx?.Invoke("array");
                break;
            case FunStyle.Cleaver:
                // 霸体震岳跃斩：向前突进 240px 砸地震飞四周
                Vector2 land = HeroPos + AimDir * 220f;
                for (int i = 0; i < 4; i++)
                    Afterimages.Add(new FunAfterimage { Pos = HeroPos.Lerp(land, i / 4f), Duration = .25f, Tint = StyleInfo.Primary });
                HeroPos = land;
                InvulnTimer = MathF.Max(InvulnTimer, .45f);
                Rings.Add(new FunRingVfx { Pos = HeroPos, StartR = 20f, MaxR = 280f * SizeMult, Duration = .36f, Width = 14f, Color = StyleInfo.Primary, Filled = true });
                HitCircle(HeroPos, 280f * SizeMult, 120f + Level * 10f, StyleInfo.Glow, 460f, true);
                AddJuice(.045f, 12f);
                SpawnText(HeroPos + new Vector2(0, -50), "震岳崩山!", StyleInfo.Glow, 1.3f, true);
                PlaySfx?.Invoke("heavy");
                break;
        }
    }

    private void DoUltimate()
    {
        Intent = 0f;
        QCd = QMaxCd;
        InvulnTimer = MathF.Max(InvulnTimer, 1.15f);
        Flash(StyleInfo.Primary, .34f);
        AddJuice(.065f, 16f);
        PlaySfx?.Invoke("ult");

        switch (Style)
        {
            case FunStyle.Torrent:
                ShowBanner("万 剑 归 宗 ！", StyleInfo.Glow, 1.6f);
                for (int i = 0; i < 28; i++)
                {
                    Vector2 target = i < Enemies.Count && !Enemies[i].Dead
                        ? Enemies[i].Pos + new Vector2((float)(Rng.NextDouble() - .5) * 60f, (float)(Rng.NextDouble() - .5) * 60f)
                        : HeroPos + Vector2.FromAngle((float)(Rng.NextDouble() * Math.Tau)) * (80f + (float)Rng.NextDouble() * 440f);
                    SkySwords.Add(new FunSkySword
                    {
                        Target = target,
                        Delay = .06f + i * .038f,
                        Duration = .20f,
                        Radius = 92f * SizeMult,
                        Power = 115f + Level * 11f,
                        Scale = 1.25f,
                        Color = StyleInfo.Primary
                    });
                }
                // Colossal finale sword!
                SkySwords.Add(new FunSkySword
                {
                    Target = HeroPos + AimDir * 150f,
                    Delay = 1.15f,
                    Duration = .26f,
                    Radius = 290f * SizeMult,
                    Power = 320f + Level * 26f,
                    Scale = 2.75f,
                    Finale = true,
                    Color = new Color(1f, .92f, .54f)
                });
                break;

            case FunStyle.Thunder:
                ShowBanner("紫 霄 灭 世 劫 ！", StyleInfo.Glow, 1.6f);
                _thunderStormTimer = 2.8f;
                _thunderStormTick = 0f;
                break;

            case FunStyle.Inferno:
                ShowBanner("业 火 燎 原 ！", StyleInfo.Glow, 1.6f);
                for (int i = 0; i < 8; i++)
                {
                    Vector2 p = HeroPos + Vector2.FromAngle(i * Mathf.Tau / 8f) * 210f;
                    SpawnFirePool(p, 140f * SizeMult, 6.5f, 44f + Level * 5f);
                    Rings.Add(new FunRingVfx { Pos = p, StartR = 16f, MaxR = 170f * SizeMult, Duration = .36f, Width = 10f, Color = StyleInfo.Primary, Filled = true });
                    HitCircle(p, 160f * SizeMult, 125f + Level * 10f, StyleInfo.Glow, 300f, true, onHit: e => e.BurnTimer = 6.5f);
                }
                break;

            case FunStyle.Frost:
                ShowBanner("绝 对 零 度 ！", StyleInfo.Glow, 1.6f);
                Rings.Add(new FunRingVfx { Pos = HeroPos, StartR = 20f, MaxR = 760f, Duration = .55f, Width = 16f, Color = StyleInfo.Primary, Filled = true });
                foreach (var e in Enemies)
                    if (!e.Dead && e.Pos.DistanceTo(HeroPos) < 760f)
                        ApplyFrost(e, 3f);
                _absoluteZeroTimer = .85f;
                break;

            case FunStyle.Cleaver:
                ShowBanner("开 天 辟 地 ！", StyleInfo.Glow, 1.6f);
                _cleaverWheelLeft = 4;
                _cleaverWheelTimer = 0f;
                break;
        }
    }

    private void DoDash(Vector2 dir)
    {
        DashDir = dir.Normalized();
        DashTimer = .16f;
        DashCd = DashMaxCd;
        InvulnTimer = MathF.Max(InvulnTimer, .30f);
        PlaySfx?.Invoke("dash");

        // Every style drops a signature flair on dash!
        switch (Style)
        {
            case FunStyle.Torrent:
                SpawnTorrentVolley(-DashDir, 8, 320f, 34f + Level * 3f, StyleInfo.Primary);
                break;
            case FunStyle.Thunder:
                StrikeSkyThunder(HeroPos, 110f * SizeMult, 62f + Level * 5f);
                break;
            case FunStyle.Inferno:
                SpawnFirePool(HeroPos, 92f * SizeMult, 5f, 28f + Level * 3f);
                break;
            case FunStyle.Frost:
                Rings.Add(new FunRingVfx { Pos = HeroPos, StartR = 14f, MaxR = 165f, Duration = .28f, Width = 7f, Color = StyleInfo.Glow });
                HitCircle(HeroPos, 165f, 36f + Level * 3f, StyleInfo.Glow, 100f, false, onHit: e => ApplyFrost(e, 1.2f));
                break;
            case FunStyle.Cleaver:
                Rings.Add(new FunRingVfx { Pos = HeroPos, StartR = 14f, MaxR = 175f, Duration = .26f, Width = 9f, Color = StyleInfo.Primary });
                HitCircle(HeroPos, 175f, 58f + Level * 5f, StyleInfo.Glow, 340f, false);
                break;
        }
    }

    private void UpdateUltEffects(float dt)
    {
        if (_thunderStormTimer > 0f)
        {
            _thunderStormTimer -= dt;
            _thunderStormTick -= dt;
            if (_thunderStormTick <= 0f)
            {
                _thunderStormTick = .11f;
                var target = FindRandomNearEnemy(HeroPos, 640f);
                Vector2 pos = target != null ? target.Pos : HeroPos + Vector2.FromAngle((float)(Rng.NextDouble() * Math.Tau)) * (120f + (float)Rng.NextDouble() * 380f);
                StrikeSkyThunder(pos, 130f * SizeMult, 115f + Level * 10f);
                if (target != null) TriggerChainLightning(target, 4, 48f + Level * 4f, 250f);
            }
        }

        if (_absoluteZeroTimer > 0f)
        {
            _absoluteZeroTimer -= dt;
            if (_absoluteZeroTimer <= 0f)
            {
                foreach (var e in Enemies)
                    if (!e.Dead && e.FreezeTimer > 0f) QueueShatter(e);
                FlushShatters();
                Flash(Colors.White, .36f);
                AddJuice(.06f, 15f);
                PlaySfx?.Invoke("kill_heavy");
            }
        }

        if (_cleaverWheelLeft > 0)
        {
            _cleaverWheelTimer -= dt;
            if (_cleaverWheelTimer <= 0f)
            {
                _cleaverWheelLeft--;
                _cleaverWheelTimer = .18f;
                float r = (360f + (3 - _cleaverWheelLeft) * 35f) * SizeMult;
                Slashes.Add(new FunSlashVfx { Pos = HeroPos, Angle = _cleaverWheelLeft * 1.4f, Radius = r, Span = Mathf.Tau * .95f, Thickness = 46f, Duration = .28f, Color = StyleInfo.Primary, Core = Colors.White, Sign = _cleaverWheelLeft % 2 == 0 ? 1 : -1 });
                HitCircle(HeroPos, r, 155f + Level * 12f, StyleInfo.Glow, 460f, true);
                AddJuice(.036f, 11f);
                PlaySfx?.Invoke("slash_heavy");
            }
        }
    }

    private void DetonateAllFire()
    {
        int booms = 0;
        for (int i = FirePools.Count - 1; i >= 0; i--)
        {
            var pool = FirePools[i];
            float boomR = pool.Radius * 1.85f;
            Rings.Add(new FunRingVfx { Pos = pool.Pos, StartR = 14f, MaxR = boomR, Duration = .36f, Width = 12f, Color = new Color(1f, .52f, .18f), Filled = true });
            Pillars.Add(new FunPillarVfx { Pos = pool.Pos, Width = boomR * .65f, Height = 260f, Duration = .28f, Color = new Color(1f, .74f, .32f) });
            HitCircle(pool.Pos, boomR, 128f + Level * 11f, new Color(1f, .72f, .30f), 380f, true);
            SpawnParticles(pool.Pos, new Color(1f, .62f, .20f), 14, 340f, true);
            booms++;
        }
        FirePools.Clear();

        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            var e = Enemies[i];
            if (e.Dead || e.BurnTimer <= 0f) continue;
            e.BurnTimer = 0f;
            float r = 135f * SizeMult;
            Rings.Add(new FunRingVfx { Pos = e.Pos, StartR = 12f, MaxR = r, Duration = .30f, Width = 8f, Color = new Color(1f, .44f, .18f), Filled = true });
            HitCircle(e.Pos, r, 95f + Level * 9f, new Color(1f, .68f, .28f), 280f, true);
            booms++;
        }

        if (booms == 0)
        {
            // Even with no active pools, throw an immediate fiery lotus detonation ahead!
            Vector2 p = HeroPos + AimDir * 180f;
            Rings.Add(new FunRingVfx { Pos = p, StartR = 16f, MaxR = 185f * SizeMult, Duration = .34f, Width = 12f, Color = new Color(1f, .48f, .20f), Filled = true });
            HitCircle(p, 185f * SizeMult, 120f + Level * 10f, new Color(1f, .72f, .30f), 340f, true);
            booms = 1;
        }
        float heal = MathF.Min(HeroMaxHp - HeroHp, 8f + booms * 2.5f);
        if (heal > 0f) HeroHp += heal;
        AddJuice(.052f, MathF.Min(16f, 8f + booms * 1.1f));
        Flash(new Color(1f, .48f, .16f), .26f);
        SpawnText(HeroPos + new Vector2(0, -52), $"焚天核爆 ×{booms}!", new Color(1f, .86f, .42f), 1.42f, true);
        PlaySfx?.Invoke("kill_heavy");
    }

    private void StrikeSkyThunder(Vector2 pos, float radius, float dmg)
    {
        Pillars.Add(new FunPillarVfx { Pos = pos, Width = 44f, Height = 560f, Duration = .25f, Color = new Color(.84f, .70f, 1f) });
        Rings.Add(new FunRingVfx { Pos = pos, StartR = 14f, MaxR = radius, Duration = .28f, Width = 8f, Color = new Color(.78f, .58f, 1f), Filled = true });
        SpawnParticles(pos, new Color(.88f, .76f, 1f), 12, 320f, true);
        HitCircle(pos, radius, dmg, new Color(.92f, .82f, 1f), 260f, true);
        PlaySfx?.Invoke("thunder");
    }

    private void TriggerChainLightning(FunEnemy first, int jumps, float dmg, float range)
    {
        var visited = new HashSet<int> { first.Id };
        var cur = first;
        DamageEnemy(cur, dmg, Vector2.Zero, 80f, new Color(.88f, .76f, 1f), false, false);
        cur.ThunderTimer = 6f;

        for (int j = 0; j < jumps; j++)
        {
            FunEnemy? next = null;
            float bestD2 = range * range;
            foreach (var e in Enemies)
            {
                if (e.Dead || visited.Contains(e.Id)) continue;
                float d2 = e.Pos.DistanceSquaredTo(cur.Pos);
                if (d2 < bestD2) { bestD2 = d2; next = e; }
            }
            if (next == null) break;
            visited.Add(next.Id);
            Bolts.Add(new FunBoltVfx { From = cur.Pos + new Vector2(0, -12), To = next.Pos + new Vector2(0, -12), Duration = .22f, Width = 3.8f, Color = new Color(.86f, .74f, 1f), Seed = Rng.Next() });
            next.ThunderTimer = 6f;
            DamageEnemy(next, dmg * .94f, (next.Pos - cur.Pos).Normalized(), 90f, new Color(.88f, .76f, 1f), false, false);
            cur = next;
        }
    }

    private void ApplyFrost(FunEnemy e, float amount)
    {
        if (e.Dead) return;
        e.Chill += amount;
        if (e.Chill >= 1f)
        {
            e.Chill = 1f;
            e.FreezeTimer = MathF.Max(e.FreezeTimer, 3.8f);
            SpawnParticles(e.Pos, new Color(.78f, .96f, 1f), 6, 150f, true, shard: true);
        }
    }

    private void QueueShatter(FunEnemy e)
    {
        if (!_shatterQueue.Contains(e)) _shatterQueue.Add(e);
    }

    private void FlushShatters()
    {
        int guard = 0;
        while (_shatterQueue.Count > 0 && guard++ < 48)
        {
            var e = _shatterQueue[0];
            _shatterQueue.RemoveAt(0);
            if (e.Dead) continue;
            e.FreezeTimer = 0f;
            e.Chill = 0f;
            Vector2 center = e.Pos;
            float boomR = 148f * SizeMult;
            Rings.Add(new FunRingVfx { Pos = center, StartR = 14f, MaxR = boomR, Duration = .32f, Width = 9f, Color = new Color(.68f, .94f, 1f), Filled = true });
            SpawnParticles(center, new Color(.84f, .98f, 1f), 16, 390f, true, shard: true);
            DamageEnemy(e, 145f + Level * 12f, Vector2.Zero, 260f, new Color(.86f, .98f, 1f), true, true);

            // Burst 6 piercing ice shards outward!
            for (int k = 0; k < 6; k++)
            {
                Vector2 d = Vector2.FromAngle(k * Mathf.Tau / 6f + (float)Rng.NextDouble() * .3f);
                SpawnCrescentWave(center + d * 12f, d, 780f, 34f, .8f, 55f + Level * 5f, .34f, new Color(.78f, .96f, 1f), isIce: true, isShard: true);
            }
            // Domino chain to nearby enemies & frozen statues!
            for (int i = Enemies.Count - 1; i >= 0; i--)
            {
                var other = Enemies[i];
                if (other.Dead || other.Id == e.Id) continue;
                if (other.Pos.DistanceSquaredTo(center) <= boomR * boomR)
                {
                    if (other.FreezeTimer > 0f) QueueShatter(other);
                    else
                    {
                        DamageEnemy(other, 88f + Level * 8f, (other.Pos - center).Normalized(), 280f, new Color(.76f, .95f, 1f), false, true);
                        ApplyFrost(other, .75f);
                    }
                }
            }
        }
        _shatterQueue.Clear();
    }

    private void SpawnFirePool(Vector2 pos, float radius, float life, float power)
    {
        if (FirePools.Count >= 28) FirePools.RemoveAt(0);
        FirePools.Add(new FunFirePool { Pos = pos, Radius = radius, Life = life, MaxLife = life, Power = power });
    }

    private void SpawnCrescentWave(Vector2 pos, Vector2 dir, float speed, float radius, float halfSpan, float power, float life, Color tint, bool isIce = false, bool isShard = false)
    {
        Waves.Add(new FunCrescentWave
        {
            Pos = pos,
            Dir = dir.Normalized(),
            Speed = speed,
            Radius = radius,
            HalfSpan = halfSpan,
            Power = power,
            Life = life,
            MaxLife = life,
            Tint = tint,
            IsIceShard = isIce || isShard
        });
    }

    private void UpdateSwords(float dt)
    {
        for (int i = Swords.Count - 1; i >= 0; i--)
        {
            var s = Swords[i];
            s.Life -= dt;
            s.PrevPos = s.Pos;
            if (!s.Returning)
            {
                float step = MathF.Min(s.DistLeft, s.Speed * dt);
                s.Pos += s.Dir * step;
                s.DistLeft -= step;
                if (s.DistLeft <= 0f)
                {
                    s.Returning = true;
                    s.HitIds.Clear();
                }
            }
            else
            {
                Vector2 toHero = HeroPos - s.Pos;
                float dist = toHero.Length();
                if (dist < 26f || s.Life <= 0f)
                {
                    Swords.RemoveAt(i);
                    continue;
                }
                s.Dir = toHero / dist;
                s.Pos += s.Dir * (MathF.Max(s.Speed * 1.18f, 1080f) * dt);
            }

            float hitR = 24f * s.Scale;
            for (int j = Enemies.Count - 1; j >= 0; j--)
            {
                var e = Enemies[j];
                if (e.Dead || s.HitIds.Contains(e.Id)) continue;
                if (SegmentDistSq(s.PrevPos, s.Pos, e.Pos) <= (hitR + e.Radius) * (hitR + e.Radius))
                {
                    s.HitIds.Add(e.Id);
                    DamageEnemy(e, s.Power, s.Dir, s.Recalled ? 240f : 120f, s.Tint, s.Recalled, true);
                }
            }
        }
    }

    private void UpdateWaves(float dt)
    {
        for (int i = Waves.Count - 1; i >= 0; i--)
        {
            var w = Waves[i];
            w.Life -= dt;
            if (w.Life <= 0f) { Waves.RemoveAt(i); continue; }
            w.Pos += w.Dir * (w.Speed * dt);
            float hitR = w.Radius;
            for (int j = Enemies.Count - 1; j >= 0; j--)
            {
                var e = Enemies[j];
                if (e.Dead || w.HitIds.Contains(e.Id)) continue;
                if (e.Pos.DistanceSquaredTo(w.Pos) <= (hitR + e.Radius) * (hitR + e.Radius))
                {
                    w.HitIds.Add(e.Id);
                    DamageEnemy(e, w.Power, w.Dir, 240f, w.Tint, false, true);
                    if (w.IsIceShard) ApplyFrost(e, .82f);
                }
            }
        }
    }

    private void UpdateFirePools(float dt)
    {
        for (int i = FirePools.Count - 1; i >= 0; i--)
        {
            var f = FirePools[i];
            f.Life -= dt;
            if (f.Life <= 0f) { FirePools.RemoveAt(i); continue; }
            f.TickTimer -= dt;
            bool tick = f.TickTimer <= 0f;
            if (tick) f.TickTimer = .26f;

            for (int j = Enemies.Count - 1; j >= 0; j--)
            {
                var e = Enemies[j];
                if (e.Dead) continue;
                Vector2 toPool = f.Pos - e.Pos;
                float d = toPool.Length();
                if (f.PullsEnemies && d > 18f && d < f.Radius * 2.1f)
                    e.Pos += (toPool / d) * (240f * dt);
                if (tick && d <= f.Radius + e.Radius)
                {
                    e.BurnTimer = MathF.Max(e.BurnTimer, 3.5f);
                    // Stacking pools ALL deal damage! No anti-stack throttle!
                    DamageEnemy(e, f.Power, Vector2.Zero, 20f, new Color(1f, .58f, .24f), false, false);
                }
            }
        }
    }

    private void UpdateSkySwords(float dt)
    {
        for (int i = SkySwords.Count - 1; i >= 0; i--)
        {
            var sk = SkySwords[i];
            if (sk.Delay > 0f) { sk.Delay -= dt; continue; }
            sk.Fall += dt;
            if (!sk.Impacted && sk.Fall >= sk.Duration * .42f)
            {
                sk.Impacted = true;
                Rings.Add(new FunRingVfx { Pos = sk.Target, StartR = 14f, MaxR = sk.Radius, Duration = sk.Finale ? .48f : .26f, Width = sk.Finale ? 16f : 7f, Color = sk.Color, Filled = true });
                Pillars.Add(new FunPillarVfx { Pos = sk.Target, Width = sk.Finale ? 90f : 26f, Height = sk.Finale ? 720f : 420f, Duration = sk.Finale ? .38f : .20f, Color = sk.Color });
                SpawnParticles(sk.Target, sk.Color, sk.Finale ? 28 : 10, sk.Finale ? 520f : 260f, true);
                HitCircle(sk.Target, sk.Radius, sk.Power, sk.Color, sk.Finale ? 520f : 220f, sk.Finale);
                AddJuice(sk.Finale ? .07f : .012f, sk.Finale ? 18f : 4.5f);
                if (sk.Finale) Flash(new Color(1f, .92f, .58f), .38f);
                PlaySfx?.Invoke(sk.Finale ? "kill_heavy" : "hit_heavy");
            }
            if (sk.Fall >= sk.Duration + .28f) SkySwords.RemoveAt(i);
        }
    }

    private int HitArc(Vector2 origin, Vector2 dir, float radius, float halfAngle, float dmg, Color col, float knock, bool allowProcs, Action<FunEnemy>? onHit = null)
    {
        int count = 0;
        float cosLim = Mathf.Cos(halfAngle);
        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            var e = Enemies[i];
            if (e.Dead) continue;
            Vector2 delta = e.Pos - origin;
            float dist = delta.Length();
            if (dist > radius + e.Radius) continue;
            if (dist > 28f && delta.Normalized().Dot(dir) < cosLim) continue;
            DamageEnemy(e, dmg, dist > .1f ? delta / dist : dir, knock, col, false, allowProcs);
            onHit?.Invoke(e);
            count++;
        }
        return count;
    }

    private int HitCircle(Vector2 center, float radius, float dmg, Color col, float knock, bool meaty, Action<FunEnemy>? onHit = null)
    {
        int count = 0;
        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            var e = Enemies[i];
            if (e.Dead) continue;
            Vector2 delta = e.Pos - center;
            float dist = delta.Length();
            if (dist > radius + e.Radius) continue;
            DamageEnemy(e, dmg, dist > .1f ? delta / dist : Vector2.Right, knock, col, meaty, false);
            onHit?.Invoke(e);
            count++;
        }
        return count;
    }

    private void DamageEnemy(FunEnemy e, float baseDmg, Vector2 dir, float knock, Color col, bool meaty, bool allowProcs)
    {
        if (e.Dead) return;
        bool crit = Rng.NextDouble() < CritChance;
        float dmg = baseDmg * (crit ? 1.85f : 1f);
        e.Hp -= dmg;
        e.HitFlash = .11f;
        e.HitReact = 1f;
        e.HitDir = dir.LengthSquared() > .01f ? dir.Normalized() : Vector2.Right;
        e.KnockVel += e.HitDir * (knock * (e.Elite ? .28f : 1f));
        e.Stagger = MathF.Max(e.Stagger, e.Elite ? .04f : .11f);
        Intent = MathF.Min(100f, Intent + (meaty ? 1.2f : .55f));

        // Cross-school on-hit procs!
        if (allowProcs)
        {
            if (ChainBoltLevel > 0 && Style != FunStyle.Thunder && Rng.NextDouble() < .42)
                TriggerChainLightning(e, 4 + ChainBoltLevel * 3, 28f + Level * 3f + ChainBoltLevel * 10f, 240f);
            if (InfernoTrailLevel > 0 && Style != FunStyle.Inferno && Rng.NextDouble() < .35)
                SpawnFirePool(e.Pos, 66f * SizeMult, 4.2f, 20f + InfernoTrailLevel * 10f);
            if (FrostShatterLevel > 0 && Style != FunStyle.Frost)
                ApplyFrost(e, .55f + FrostShatterLevel * .22f);
        }

        if (Texts.Count < 80)
        {
            Color numCol = crit ? new Color(1f, .90f, .38f) : col.Lerp(Colors.White, .45f);
            SpawnText(e.Pos + new Vector2(((float)Rng.NextDouble() - .5f) * 26f, -e.Radius - 10f),
                crit ? $"{(int)dmg}!" : $"{(int)dmg}", numCol, crit ? 1.32f : meaty ? 1.12f : .92f, crit || meaty);
        }

        if (crit || meaty)
        {
            AddJuice(crit ? .018f : .012f, crit ? 5.2f : 3.2f);
            SpawnParticles(e.Pos, crit ? new Color(1f, .86f, .42f) : col, crit ? 7 : 4, 240f, true);
        }

        if (e.Hp <= 0f)
            KillEnemy(e, e.HitDir, col);
        else
            PlaySfx?.Invoke(crit ? "hit_crit" : meaty ? "hit_heavy" : "hit");
    }

    private void KillEnemy(FunEnemy e, Vector2 dir, Color rimCol)
    {
        e.Dead = true;
        Kills++;
        Combo++;
        if (Combo > BestCombo) BestCombo = Combo;
        ComboTimer = 3.6f;
        Intent = MathF.Min(100f, Intent + (e.Elite ? 22f : 2.8f));

        bool wasFrozen = e.FreezeTimer > 0f;
        Corpses.Add(new FunCorpse
        {
            Kind = e.Kind,
            Pos = e.Pos,
            Radius = e.Radius,
            KnockDir = dir,
            Burned = e.BurnTimer > 0f,
            Duration = .45f,
            RimColor = rimCol
        });
        SpawnParticles(e.Pos, rimCol, e.Elite ? 22 : 9, e.Elite ? 420f : 260f, true);

        // Drop juicy magnetized XP orbs!
        int orbs = e.Elite ? 7 : 1;
        for (int i = 0; i < orbs; i++)
        {
            Vector2 v = Vector2.FromAngle((float)(Rng.NextDouble() * Math.Tau)) * (80f + (float)Rng.NextDouble() * 140f);
            Orbs.Add(new FunOrb { Pos = e.Pos, Vel = v, Value = e.Elite ? 18f : 7f, Big = e.Elite });
        }
        if (e.Elite || Rng.NextDouble() < .04)
            Orbs.Add(new FunOrb { Pos = e.Pos, Vel = new Vector2(0, -90f), Value = 26f, Heal = true });

        if (e.Elite)
        {
            AddJuice(.055f, 13f);
            SpawnText(e.Pos + new Vector2(0, -40), "斩杀首领!", new Color(1f, .88f, .42f), 1.4f, true);
            PlaySfx?.Invoke("kill_heavy");
        }
        else PlaySfx?.Invoke("kill");

        // Dying while frozen triggers free domino shatter!
        if (wasFrozen && (Style == FunStyle.Frost || FrostShatterLevel > 0))
        {
            e.FreezeTimer = 0f;
            float boomR = 128f * SizeMult;
            Rings.Add(new FunRingVfx { Pos = e.Pos, StartR = 10f, MaxR = boomR, Duration = .28f, Width = 7f, Color = new Color(.72f, .95f, 1f), Filled = true });
            SpawnParticles(e.Pos, new Color(.84f, .98f, 1f), 12, 340f, true, shard: true);
            HitCircle(e.Pos, boomR, 72f + Level * 6f, new Color(.80f, .97f, 1f), 220f, false, onHit: other => ApplyFrost(other, .7f));
        }
    }

    private void UpdateSpawning(float dt)
    {
        SpawnTimer -= dt;
        EliteTimer -= dt;
        int cap = Math.Min(135, 36 + Level * 10);
        if (SpawnTimer <= 0f && Enemies.Count < cap)
        {
            int pack = Math.Min(22, 8 + Level * 2);
            SpawnPack(pack, 440f, 640f, false);
            SpawnTimer = MathF.Max(1.05f, 2.35f - Level * .12f);
        }
        if (EliteTimer <= 0f)
        {
            SpawnPack(1, 480f, 560f, true);
            EliteTimer = MathF.Max(14f, 24f - Level * .8f);
        }
    }

    internal void SpawnPack(int count, float minDist, float maxDist, bool elite)
    {
        float baseAng = (float)(Rng.NextDouble() * Math.Tau);
        for (int i = 0; i < count; i++)
        {
            float a = baseAng + ((float)Rng.NextDouble() - .5f) * (count > 8 ? Mathf.Tau : 1.4f);
            float d = minDist + (float)Rng.NextDouble() * (maxDist - minDist);
            Vector2 p = HeroPos + Vector2.FromAngle(a) * d;
            EnemyKind kind = elite ? EnemyKind.Brute : (Rng.NextDouble() < .18 ? EnemyKind.Charger : EnemyKind.Wisp);
            float hpScale = 1f + (Level - 1) * .22f;
            float hp = (kind == EnemyKind.Brute ? 320f : kind == EnemyKind.Charger ? 76f : 38f) * hpScale;
            Enemies.Add(new FunEnemy
            {
                Id = _nextEnemyId++,
                Kind = kind,
                Pos = p,
                Radius = kind == EnemyKind.Brute ? 26f : kind == EnemyKind.Charger ? 17f : 14f,
                Hp = hp,
                MaxHp = hp,
                Speed = kind == EnemyKind.Brute ? 132f : kind == EnemyKind.Charger ? 185f : 152f + (float)Rng.NextDouble() * 34f,
                Elite = elite
            });
        }
    }

    private void UpdateEnemies(float dt)
    {
        for (int i = Enemies.Count - 1; i >= 0; i--)
        {
            var e = Enemies[i];
            if (e.Dead) { Enemies.RemoveAt(i); continue; }

            if (e.HitFlash > 0f) e.HitFlash -= dt;
            if (e.HitReact > 0f) e.HitReact = MathF.Max(0f, e.HitReact - dt * 5f);
            if (e.ThunderTimer > 0f) e.ThunderTimer -= dt;
            if (e.Stagger > 0f) e.Stagger -= dt;

            // Burn DoT
            if (e.BurnTimer > 0f)
            {
                e.BurnTimer -= dt;
                e.BurnTick -= dt;
                if (e.BurnTick <= 0f)
                {
                    e.BurnTick = .40f;
                    DamageEnemy(e, 14f + Level * 2f, Vector2.Zero, 0f, new Color(1f, .54f, .22f), false, false);
                    if (e.Dead) { Enemies.RemoveAt(i); continue; }
                }
            }

            // Knockback decay
            if (e.KnockVel.LengthSquared() > 16f)
            {
                e.Pos += e.KnockVel * dt;
                e.KnockVel = e.KnockVel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 11f));
            }

            // Frozen statue cannot move!
            if (e.FreezeTimer > 0f)
            {
                e.FreezeTimer -= dt;
                e.Vel = Vector2.Zero;
                continue;
            }

            Vector2 toHero = HeroPos - e.Pos;
            float dist = toHero.Length();
            if (dist > 1150f)
            {
                // Recycle far-away stragglers in front of hero
                float a = AimDir.Angle() + ((float)Rng.NextDouble() - .5f) * 1.8f;
                e.Pos = HeroPos + Vector2.FromAngle(a) * 580f;
                continue;
            }

            Vector2 dir = dist > .1f ? toHero / dist : Vector2.Right;
            if (MathF.Abs(dir.X) > .08f) e.FacingX = MathF.Sign(dir.X);

            if (e.Stagger <= 0f)
            {
                float speed = e.Speed * (e.Chill > .1f ? .62f : 1f);
                if (e.Kind == EnemyKind.Charger)
                {
                    if (e.ChargeTimer > 0f)
                    {
                        e.ChargeTimer -= dt;
                        e.Vel = e.ChargeDir * 440f;
                    }
                    else if (e.Telegraph > 0f)
                    {
                        e.Telegraph -= dt;
                        e.Vel = Vector2.Zero;
                        if (e.Telegraph <= 0f) e.ChargeTimer = .38f;
                    }
                    else if (dist < 260f && Rng.NextDouble() < dt * .7f)
                    {
                        e.Telegraph = e.TelegraphDur = .50f;
                        e.ChargeDir = dir;
                    }
                    else e.Vel = dir * speed;
                }
                else e.Vel = dir * speed;

                e.Pos += e.Vel * dt;
                e.WalkPhase += dt * 9f;
            }

            // Soft separation from neighbors (fast local check)
            if ((i & 1) == ((int)(Elapsed * 60f) & 1))
            {
                for (int j = Math.Max(0, i - 14); j < i; j++)
                {
                    var o = Enemies[j];
                    if (o.Dead) continue;
                    Vector2 sep = e.Pos - o.Pos;
                    float minD = (e.Radius + o.Radius) * .85f;
                    float d2 = sep.LengthSquared();
                    if (d2 > .01f && d2 < minD * minD)
                    {
                        float d = MathF.Sqrt(d2);
                        Vector2 push = (sep / d) * ((minD - d) * .45f);
                        e.Pos += push;
                        o.Pos -= push;
                    }
                }
            }

            // Contact damage to hero
            if (dist < e.Radius + 16f && InvulnTimer <= 0f)
            {
                float dmg = e.Elite ? 22f : e.Kind == EnemyKind.Charger ? 14f : 9f;
                HeroHp = MathF.Max(0f, HeroHp - dmg);
                InvulnTimer = .55f;
                HurtFlash = .25f;
                AddJuice(.035f, 9f);
                Flash(new Color(.95f, .16f, .16f), .24f);
                PlaySfx?.Invoke("hurt");
                if (HeroHp <= 0f)
                {
                    GameOver = true;
                    ShowBanner("力竭倒下 · 按 R 立刻再割一局", new Color(1f, .46f, .40f), 99f);
                }
            }
        }
    }

    private void UpdateOrbs(float dt)
    {
        float pickupR = 175f + MagnetLevel * 120f;
        for (int i = Orbs.Count - 1; i >= 0; i--)
        {
            var o = Orbs[i];
            o.Age += dt;
            Vector2 toHero = HeroPos - o.Pos;
            float dist = toHero.Length();
            if (dist < pickupR) o.Magnetized = true;
            if (o.Magnetized)
            {
                float pullSpeed = 760f + o.Age * 260f;
                o.Pos += (dist > .1f ? toHero / dist : Vector2.Zero) * (pullSpeed * dt);
            }
            else
            {
                o.Pos += o.Vel * dt;
                o.Vel = o.Vel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 6f));
            }
            if (dist < 28f)
            {
                Orbs.RemoveAt(i);
                if (o.Heal)
                {
                    HeroHp = MathF.Min(HeroMaxHp, HeroHp + o.Value);
                    SpawnText(HeroPos + new Vector2(0, -40), $"+{(int)o.Value} 气血", new Color(.52f, 1f, .64f), 1.05f, false);
                    PlaySfx?.Invoke("chime");
                }
                else
                {
                    Xp += o.Value;
                    PlaySfx?.Invoke("xp");
                    if (Xp >= XpToNext && !UpgradeOpen)
                    {
                        Xp -= XpToNext;
                        Level++;
                        XpToNext = MathF.Round(XpToNext * 1.28f + 22f);
                        OpenUpgradeChoices();
                    }
                }
            }
        }
    }

    private void UpdateVfx(float dt)
    {
        for (int i = Slashes.Count - 1; i >= 0; i--) { Slashes[i].Age += dt; if (Slashes[i].Age >= Slashes[i].Duration) Slashes.RemoveAt(i); }
        for (int i = Bolts.Count - 1; i >= 0; i--) { Bolts[i].Age += dt; if (Bolts[i].Age >= Bolts[i].Duration) Bolts.RemoveAt(i); }
        for (int i = Rings.Count - 1; i >= 0; i--) { Rings[i].Age += dt; if (Rings[i].Age >= Rings[i].Duration) Rings.RemoveAt(i); }
        for (int i = Pillars.Count - 1; i >= 0; i--) { Pillars[i].Age += dt; if (Pillars[i].Age >= Pillars[i].Duration) Pillars.RemoveAt(i); }
        for (int i = Afterimages.Count - 1; i >= 0; i--) { Afterimages[i].Age += dt; if (Afterimages[i].Age >= Afterimages[i].Duration) Afterimages.RemoveAt(i); }
        for (int i = Corpses.Count - 1; i >= 0; i--) { Corpses[i].Age += dt; if (Corpses[i].Age >= Corpses[i].Duration) Corpses.RemoveAt(i); }
        for (int i = Texts.Count - 1; i >= 0; i--)
        {
            var t = Texts[i];
            t.Age += dt;
            t.Pos += t.Vel * dt;
            t.Vel = t.Vel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 5f));
            if (t.Age >= t.Duration) Texts.RemoveAt(i);
        }
        for (int i = Particles.Count - 1; i >= 0; i--)
        {
            var p = Particles[i];
            p.Age += dt;
            p.Pos += p.Vel * dt;
            p.Vel = p.Vel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 5.5f));
            if (p.Age >= p.Duration) Particles.RemoveAt(i);
        }
    }

    private void UpdateTrails(float dt)
    {
        Vector2 head = HeroPos + new Vector2(0, -46f);
        Vector2 wind = new Vector2(-FacingAngle < 0 ? -18f : 18f, 6f) - HeroVel * .12f;
        StepTrail(HairTrail, head, 6.5f, wind, dt);
        StepTrail(RibbonA, head + new Vector2(-3f, 2f), 7.5f, wind + new Vector2(0, Mathf.Sin(Elapsed * 8f) * 18f), dt);
        StepTrail(RibbonB, head + new Vector2(3f, 3f), 7.0f, wind + new Vector2(0, Mathf.Cos(Elapsed * 7f) * 18f), dt);
    }

    private static void StepTrail(Vector2[] pts, Vector2 anchor, float segLen, Vector2 wind, float dt)
    {
        pts[0] = anchor;
        for (int i = 1; i < pts.Length; i++)
        {
            pts[i] += wind * dt;
            Vector2 d = pts[i] - pts[i - 1];
            float len = d.Length();
            if (len > segLen) pts[i] = pts[i - 1] + d / len * segLen;
        }
    }

    internal void AddJuice(float hitstop, float shake)
    {
        Hitstop = MathF.Max(Hitstop, hitstop);
        Shake = MathF.Max(Shake, shake);
    }

    internal void Flash(Color col, float alpha)
    {
        FlashColor = col;
        FlashAlpha = MathF.Max(FlashAlpha, alpha);
    }

    internal void ShowBanner(string text, Color col, float dur)
    {
        BannerText = text;
        BannerColor = col;
        BannerTimer = dur;
    }

    internal void SpawnText(Vector2 pos, string text, Color col, float scale, bool big)
    {
        Texts.Add(new FunFloatText { Pos = pos, Vel = new Vector2(0, big ? -76f : -52f), Text = text, Color = col, Scale = scale, Big = big, Duration = big ? .72f : .52f });
    }

    internal void SpawnParticles(Vector2 pos, Color col, int count, float speed, bool glow, bool shard = false)
    {
        for (int i = 0; i < count; i++)
        {
            if (Particles.Count >= 360) break;
            float a = (float)(Rng.NextDouble() * Math.Tau);
            float sp = speed * (.35f + (float)Rng.NextDouble() * .85f);
            Particles.Add(new FunParticle
            {
                Pos = pos,
                Vel = Vector2.FromAngle(a) * sp,
                Size = shard ? 5f + (float)Rng.NextDouble() * 5f : 3.5f + (float)Rng.NextDouble() * 4.5f,
                Duration = .24f + (float)Rng.NextDouble() * .26f,
                Color = col,
                Glow = glow,
                Shard = shard,
                Angle = a
            });
        }
    }

    private FunEnemy? FindNearestEnemy(Vector2 pos, float maxDist)
    {
        FunEnemy? best = null;
        float bestD2 = maxDist * maxDist;
        foreach (var e in Enemies)
        {
            if (e.Dead) continue;
            float d2 = e.Pos.DistanceSquaredTo(pos);
            if (d2 < bestD2) { bestD2 = d2; best = e; }
        }
        return best;
    }

    private FunEnemy? FindNearestEnemyInCone(Vector2 pos, Vector2 dir, float maxDist, float minDot)
    {
        FunEnemy? best = null;
        float bestD2 = maxDist * maxDist;
        foreach (var e in Enemies)
        {
            if (e.Dead) continue;
            Vector2 d = e.Pos - pos;
            float d2 = d.LengthSquared();
            if (d2 > bestD2 || d2 < 1f) continue;
            if ((d / MathF.Sqrt(d2)).Dot(dir) < minDot) continue;
            bestD2 = d2;
            best = e;
        }
        return best;
    }

    private FunEnemy? FindRandomNearEnemy(Vector2 pos, float maxDist)
    {
        float lim2 = maxDist * maxDist;
        int tries = 10;
        while (tries-- > 0 && Enemies.Count > 0)
        {
            var e = Enemies[Rng.Next(Enemies.Count)];
            if (!e.Dead && e.Pos.DistanceSquaredTo(pos) <= lim2) return e;
        }
        return FindNearestEnemy(pos, maxDist);
    }

    private static float SegmentDistSq(Vector2 a, Vector2 b, Vector2 p)
    {
        Vector2 ab = b - a;
        float len2 = ab.LengthSquared();
        float t = len2 > .001f ? Mathf.Clamp((p - a).Dot(ab) / len2, 0f, 1f) : 0f;
        return p.DistanceSquaredTo(a + ab * t);
    }
}
