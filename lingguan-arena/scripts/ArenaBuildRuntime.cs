using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LingguanInk.NodeGame;

/// <summary>
/// Runtime Sword Manual execution: unified 3-event slot pipeline (Cast / Hit / End),
/// left-to-right Sword Order dispatch, slot placement / full-slot trade-off / pause rearrangement UI flow.
/// </summary>
public partial class ArenaGame
{
    private enum ChoicePhase
    {
        None = 0,
        StartSword = 1,
        PickUpgrade = 2,
        PickKeystone = 3,
        PickSlot = 4,
        ResolveFull = 5,
        UnlockSlotCap = 6,
        PauseManual = 7
    }

    private readonly SwordManual _manual = new();
    private readonly List<UpgradeOption> _savedChoiceOptions = new(5);
    private ChoicePhase _choicePhase;
    private ChoicePhase _savedChoicePhase;
    private string? _pendingJueId;
    private ActionSlot _pendingSlot;
    private bool _pendingUpgradeAfterExpand;
    private ActionSlot? _editSourceSlot;
    private bool _editFromBag;
    private bool _manualSlotPickMode;
    private string _levelUpBannerNote = "";
    private int _vortexSlotRank;

    private bool _choosingStart => _choicePhase == ChoicePhase.StartSword;
    private bool _choosingUpgrade => _choicePhase == ChoicePhase.PickUpgrade;
    private bool _choosingFusion => _choicePhase == ChoicePhase.PickKeystone;
    private bool IsChoosingBuild => _choicePhase is ChoicePhase.PickUpgrade
        or ChoicePhase.PickKeystone or ChoicePhase.PickSlot or ChoicePhase.ResolveFull or ChoicePhase.UnlockSlotCap;

    private void ResetBuildState(SwordStyle style)
    {
        _manual.Reset(style);
        _savedChoiceOptions.Clear();
        _choicePhase = ChoicePhase.None;
        _savedChoicePhase = ChoicePhase.None;
        _pendingJueId = null;
        _pendingSlot = ActionSlot.Primary;
        _pendingUpgradeAfterExpand = false;
        _editSourceSlot = null;
        _editFromBag = false;
        _manualSlotPickMode = false;
        _levelUpBannerNote = "";
        _vortexSlotRank = 0;
        SyncBuildBadges();
    }

    private int GetTagCount(BuildTag t) => _manual.GetTagCount(t);
    private bool HasKeystone(string id) => _manual.HasKeystone(id);

    private string FormatOwnedTags() => _manual.FormatCompactBar();

    /// <summary>Slot-scoped cooldown multiplier driven by Variants equipped in that exact slot.</summary>
    private float SlotCooldownMult(ActionSlot slot)
    {
        float mult = 1f;
        int detonate = _manual.SlotRank(slot, "detonate_chain");
        if (detonate > 0) mult *= MathF.Pow(0.78f, detonate);
        int vortex = _manual.SlotRank(slot, "skill_e_vortex");
        if (vortex > 0) mult *= MathF.Pow(0.75f, vortex);
        int riposte = _manual.SlotRank(slot, "graze_riposte");
        if (riposte > 0 && slot != ActionSlot.Dash) mult *= MathF.Pow(0.86f, riposte);
        return MathF.Max(0.32f, mult);
    }

    private void SyncBuildBadges()
    {
        var entries = new List<(string Id, Texture2D Icon, Color Accent, string Label)>(8);
        foreach (var inst in _manual.AllEquippedJues())
        {
            var spec = inst.Spec;
            string label = spec.Kind == JueKind.Keystone ? "★" : SwordManual.FormatRank(inst.Rank);
            entries.Add((inst.Id, GetCardIcon(inst.Id), spec.Accent, label));
        }
        _hud.SyncBuildBadges(entries);
    }

    // -------------------------------------------------------------------------
    // Unified 3-Event Slot Pipeline (Cast / Hit / End) with left-to-right Sword Order
    // -------------------------------------------------------------------------

    private void EmitSlotEvent(in SlotEventContext ctx)
    {
        if (ctx.ChainDepth > SwordManual.MaxChainDepth) return;

        if (ctx.Event == SlotEventKind.Cast)
        {
            _manual.LastCastSlot = ctx.Slot;
            _manual.LastCastTime = _elapsed;
        }

        var page = _manual.GetSlot(ctx.Slot);
        int consumed = ctx.ConsumedCount;
        int prevTriggered = 0;

        for (int i = 0; i < page.Variants.Count; i++)
        {
            var inst = page.Variants[i];
            var spec = inst.Spec;

            // Reserved Sword Order guards (live in Stage 1 skeleton, expanded in Stage 2).
            if (spec.OrderRule == OrderRule.Opener && i != 0) continue;
            if (spec.OrderRule == OrderRule.Finisher && (i != page.Variants.Count - 1 || prevTriggered < i)) continue;

            if (ExecuteVariantOnSlot(inst, ctx, ref consumed))
                prevTriggered++;
        }

        // Preserve Stage 1 keystone self-sufficiency when the player owns a Keystone without slotting its companion Variant.
        ExecuteKeystoneFloorFallbacks(ctx);
    }

    private bool ExecuteVariantOnSlot(JueInstance inst, in SlotEventContext ctx, ref int consumed)
    {
        int rank = inst.Rank;
        bool rank3 = rank >= 3;
        float slotScale = ctx.Slot switch
        {
            ActionSlot.Primary => 1.0f,
            ActionSlot.Dash => 0.85f,
            ActionSlot.Response => 1.15f,
            ActionSlot.SkillE => 1.25f,
            ActionSlot.Ultimate => 1.55f,
            _ => 1.0f
        };

        switch (inst.Id)
        {
            case "finisher_burst":
                if (ctx.Event != SlotEventKind.End) return false;
                if (ctx.Slot == ActionSlot.Primary && !ctx.IsFinisher) return false;
                if (ctx.Slot == ActionSlot.Dash && ctx.IsGraze) return false;
                {
                    Vector2 at = ctx.Slot == ActionSlot.Primary ? ctx.Origin + ctx.Dir * 48f : ctx.TargetPos;
                    float ringR = (165f + rank * 30f) * SizeMult * MathF.Min(1.3f, slotScale);
                    OnBuildProc("finisher_burst", at, "fx_finisher", ringR, "破空三段", new Color(.92f, .78f, .44f), isMajor: true, angle: ctx.Dir.Angle());
                    HitCircle(at, ringR, (42f + _level * 4f + rank * 22f) * slotScale, new Color(1f, .92f, .52f), rank3 ? 340f : 280f, true, poiseDmg: rank3 ? 4.4f : 3.5f);
                    if (rank3)
                    {
                        SpawnRing(at, ringR * 0.35f, ringR * 1.15f, 0.24f, new Color(1f, .92f, .58f));
                        HitCircle(at, ringR * 1.1f, (26f + _level * 2.5f) * slotScale, new Color(1f, .90f, .54f), 260f, false, poiseDmg: 2.2f);
                    }
                    return true;
                }

            case "detonate_chain":
                if (ctx.Event != SlotEventKind.End) return false;
                if (ctx.Slot == ActionSlot.Primary && !ctx.IsFinisher) return false;
                if (ctx.Slot == ActionSlot.Dash && ctx.IsGraze) return false;
                {
                    int localBooms = 0;
                    if (ctx.Slot != ActionSlot.Response || _style != SwordStyle.Inferno)
                        localBooms += DetonateExistingFires(0.95f + rank * 0.20f);
                    if (ctx.Slot != ActionSlot.Response || _style != SwordStyle.Torrent)
                    {
                        foreach (var s in _swords)
                            if (s.Active && !s.Recalled) { s.RecallNow(); localBooms++; }
                    }
                    consumed += localBooms;
                    if (consumed <= 0) return false;

                    _intent = MathF.Min(100f, _intent + MathF.Min(6f, consumed) * rank + (rank3 ? 4f : 0f));
                    Vector2 at = ctx.Slot == ActionSlot.Response ? ctx.Origin : ctx.TargetPos;
                    OnBuildProc("detonate_chain", at, "fx_detonate", 210f * SizeMult, $"归墟×{consumed}", new Color(.92f, .54f, .24f), isMajor: true);
                    HitCircle(at, 205f * SizeMult, (36f + consumed * 14f) * rank, new Color(1f, .82f, .44f), 260f, true, poiseDmg: 3.0f);
                    if (rank3) RefundSlotCooldown(ctx.Slot, 0.25f);
                    return true;
                }

            case "graze_riposte":
                if (ctx.Slot == ActionSlot.Dash)
                {
                    if (ctx.Event != SlotEventKind.End || !ctx.IsGraze) return false;
                    TriggerGrazeRiposteEffect(rank, ctx.TargetPos);
                    return true;
                }
                else
                {
                    bool trigger = ctx.Slot == ActionSlot.Primary
                        ? (ctx.Event == SlotEventKind.End && ctx.IsFinisher)
                        : ctx.Event == SlotEventKind.Cast;
                    if (!trigger) return false;
                    int count = 2 + rank * 2;
                    LaunchSwordVolley(ctx.Dir, count, 420f, (28f + _level * 3f) * slotScale, new Color(.55f, .86f, .84f));
                    if (rank3)
                    {
                        var near = FindNearestEnemy(ctx.TargetPos, 380f);
                        if (near != null) StrikeSkyLightning(near.GlobalPosition, 88f * SizeMult, 46f + _level * 4f);
                    }
                    OnBuildProc("graze_riposte", ctx.Origin, "fx_graze", 110f, "瞬影反击", new Color(.55f, .92f, .88f), isMajor: false);
                    return true;
                }

            case "skill_e_vortex":
                if (ctx.Event != SlotEventKind.End) return false;
                if (ctx.Slot == ActionSlot.Primary && !ctx.IsFinisher) return false;
                if (ctx.Slot == ActionSlot.Dash && ctx.IsGraze) return false;
                {
                    Vector2 center = ctx.Slot == ActionSlot.Primary ? ctx.Origin + ctx.Dir * 115f : ctx.TargetPos;
                    float vr = (210f + rank * 35f + (rank3 ? 35f : 0f)) * SizeMult * (ctx.Slot == ActionSlot.Primary ? 0.78f : 1f);
                    OnBuildProc("skill_e_vortex", center, "fx_vortex", vr, "聚煞剑涡", new Color(.55f, .86f, .84f), isMajor: true);
                    _vortexPos = center;
                    _vortexTimer = 2.2f;
                    _vortexSlotRank = rank;
                    bool applyThunder = _style == SwordStyle.Thunder || _manual.EffectiveRank("eng_thunder_arc") > 0;
                    bool applyFire = _style == SwordStyle.Inferno || _manual.EffectiveRank("eng_fire_sea") > 0;
                    bool applyFrost = _style == SwordStyle.Frost || _manual.EffectiveRank("eng_frost_shatter") > 0;
                    foreach (var e in _enemies)
                    {
                        if (!e.Active) continue;
                        if (e.GlobalPosition.DistanceTo(center) > vr) continue;
                        if (e.IsMinion)
                        {
                            e.GlobalPosition = e.GlobalPosition.Lerp(center, 0.55f);
                            if (applyThunder) e.ThunderTimer = 7f;
                            if (applyFire) e.BurnTimer = 5f;
                            if (applyFrost) e.ApplyFrost(0.95f);
                        }
                        else if (rank3)
                        {
                            e.ExposedTimer = MathF.Max(e.ExposedTimer, EnemyActor.ExposureDuration + 1.0f);
                        }
                    }
                    if (applyFire && ctx.Slot == ActionSlot.SkillE)
                        SpawnFirePool(center, 120f * SizeMult, 4.5f, 28f + _level * 3f, pulls: true);
                    return true;
                }

            case "execute_bloom":
                if (ctx.Event != SlotEventKind.End) return false;
                if (ctx.Slot == ActionSlot.Primary && !ctx.IsFinisher) return false;
                if (ctx.Slot == ActionSlot.Dash && ctx.IsGraze) return false;
                {
                    // Global kill effect lives in KillEnemy via EffectiveRank; slotting also adds exposed-target burst on this slot!
                    EnemyActor? exposed = null;
                    float searchR = ctx.Slot == ActionSlot.Ultimate ? 520f : 260f;
                    foreach (var e in _enemies)
                    {
                        if (!e.Active) continue;
                        if (e.GlobalPosition.DistanceTo(ctx.TargetPos) > searchR) continue;
                        if (e.ExposedTimer > 0f || e.IsVulnerable || !e.IsMinion) { exposed = e; break; }
                    }
                    if (exposed == null && ctx.Slot != ActionSlot.Ultimate) return false;
                    Vector2 at = exposed != null ? exposed.GlobalPosition : ctx.Origin;
                    float r = (155f + rank * 24f) * SizeMult * (ctx.Slot == ActionSlot.Ultimate ? 1.45f : 1f);
                    OnBuildProc("execute_bloom", at, "fx_execute", r, "斩妖破阵", new Color(.84f, .28f, .24f), isMajor: true);
                    HitCircle(at, r, (64f + _level * 5f + rank * 18f) * slotScale, new Color(1f, .56f, .42f), 280f, true, poiseDmg: 3.2f);
                    if (rank3) _intent = MathF.Min(100f, _intent + 6f);
                    return true;
                }

            case "eng_sword_orbit":
                if (ctx.Slot == ActionSlot.Dash && ctx.Event == SlotEventKind.Cast)
                {
                    LaunchSwordVolley(-ctx.Dir, 3 + rank * 2 + (rank3 ? 2 : 0), 360f, 24f + _level * 2.5f, new Color(.55f, .86f, .84f));
                    return true;
                }
                if (ctx.Slot == ActionSlot.Response && ctx.Event == SlotEventKind.End)
                {
                    int called = 0;
                    foreach (var s in _swords)
                        if (s.Active && !s.Recalled) { s.RecallNow(); called++; }
                    consumed += called;
                    LaunchSwordVolley(ctx.Dir, 4 + rank * 3 + (rank3 ? 2 : 0), 460f, 30f + _level * 3f, new Color(.55f, .86f, .84f));
                    OnBuildProc("eng_sword_orbit", ctx.Origin + ctx.Dir * 32f, "fx_sword_bloom", 125f * SizeMult, "青玉伴剑", new Color(.55f, .86f, .84f), isMajor: false, angle: ctx.Dir.Angle());
                    return true;
                }
                if (ctx.Slot == ActionSlot.Ultimate && ctx.Event == SlotEventKind.Cast)
                {
                    int n = 10 + rank * 4 + (rank3 ? 4 : 0);
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 d = Vector2.FromAngle(k * Mathf.Tau / n);
                        SpawnSingleSword(ctx.Origin + d * 22f, d, 920f, 520f, 44f + _level * 4f, 1.05f, new Color(.55f, .86f, .84f));
                    }
                    OnBuildProc("eng_sword_orbit", ctx.Origin, "fx_sword_bloom", 180f * SizeMult, "青玉伴剑", new Color(.55f, .86f, .84f), isMajor: false);
                    return true;
                }
                if ((ctx.Slot == ActionSlot.Primary && ctx.Event == SlotEventKind.End && ctx.IsFinisher)
                    || (ctx.Slot == ActionSlot.SkillE && ctx.Event == SlotEventKind.End))
                {
                    int count = (ctx.Slot == ActionSlot.SkillE ? 6 : 4) + rank * 3 + (rank3 ? 2 : 0);
                    LaunchSwordVolley(ctx.Dir, count, 440f * slotScale, (28f + _level * 3f) * slotScale, new Color(.55f, .86f, .84f));
                    OnBuildProc("eng_sword_orbit", ctx.Origin + ctx.Dir * 32f, "fx_sword_bloom", 120f * SizeMult, "青玉伴剑", new Color(.55f, .86f, .84f), isMajor: false, angle: ctx.Dir.Angle());
                    return true;
                }
                return false;

            case "eng_thunder_arc":
                if (ctx.Event == SlotEventKind.Hit && ctx.Target != null)
                {
                    if (_procChainThrottle > 0f) return false;
                    if (ctx.Slot == ActionSlot.Primary && !ctx.IsCrit && _rng.NextDouble() >= 0.35) return false;
                    _procChainThrottle = 0.06f;
                    TriggerChainLightning(ctx.Target, 3 + rank * 3 + (rank3 ? 3 : 0), 24f + _level * 3f, 230f);
                    return true;
                }
                if (ctx.Slot == ActionSlot.Dash && ctx.Event == SlotEventKind.Cast)
                {
                    var t = FindNearestEnemy(ctx.Origin, 360f);
                    if (t == null) return false;
                    TriggerChainLightning(t, 3 + rank * 2 + (rank3 ? 3 : 0), 28f + _level * 3f, 250f);
                    OnBuildProc("eng_thunder_arc", t.GlobalPosition, "fx_thunder_pillar", 105f * SizeMult, "紫霄导印", new Color(.65f, .52f, .92f), isMajor: false);
                    return true;
                }
                if (ctx.Slot == ActionSlot.Response && ctx.Event == SlotEventKind.End)
                {
                    int strikes = 0;
                    foreach (var e in _enemies)
                    {
                        if (!e.Active || e.ThunderTimer <= 0f || strikes >= 3 + rank * 2) continue;
                        StrikeSkyLightning(e.GlobalPosition, 96f * SizeMult, 60f + _level * 5f + rank * 10f);
                        if (!rank3) e.ThunderTimer = 0f;
                        strikes++;
                    }
                    consumed += strikes;
                    if (strikes == 0)
                    {
                        var t = FindNearestEnemyInCone(ctx.Origin, ctx.Dir, 480f, 0.5f) ?? FindNearestEnemy(ctx.Origin, 360f);
                        if (t != null)
                        {
                            TriggerChainLightning(t, 4 + rank * 3 + (rank3 ? 3 : 0), 34f + _level * 3.5f, 260f);
                            strikes = 1;
                        }
                    }
                    if (strikes > 0) OnBuildProc("eng_thunder_arc", ctx.TargetPos, "fx_thunder_pillar", 115f * SizeMult, "紫霄导印", new Color(.65f, .52f, .92f), isMajor: false);
                    return strikes > 0;
                }
                if ((ctx.Slot == ActionSlot.Primary && ctx.Event == SlotEventKind.End && ctx.IsFinisher)
                    || (ctx.Slot is ActionSlot.SkillE or ActionSlot.Ultimate && ctx.Event == SlotEventKind.End))
                {
                    var t = FindNearestEnemyInCone(ctx.Origin, ctx.Dir, 480f, 0.55f) ?? FindNearestEnemy(ctx.TargetPos, 380f);
                    if (t == null) return false;
                    int jumps = (ctx.Slot == ActionSlot.Ultimate ? 8 : 4) + rank * 3 + (rank3 ? 3 : 0);
                    TriggerChainLightning(t, jumps, (30f + _level * 3.5f) * slotScale, 260f);
                    OnBuildProc("eng_thunder_arc", t.GlobalPosition, "fx_thunder_pillar", 110f * SizeMult, "紫霄导印", new Color(.65f, .52f, .92f), isMajor: false);
                    return true;
                }
                return false;

            case "eng_fire_sea":
                if (ctx.Event == SlotEventKind.Hit && ctx.Target != null)
                {
                    if (_procChainThrottle > 0f || _rng.NextDouble() >= 0.25) return false;
                    SpawnFirePool(ctx.Target.GlobalPosition, (66f + (rank3 ? 16f : 0f)) * SizeMult, 4.0f, 18f + rank * 8f, pulls: rank3);
                    return true;
                }
                if (ctx.Slot == ActionSlot.Dash && ctx.Event == SlotEventKind.Cast)
                {
                    SpawnFirePool(ctx.Origin, (84f + rank * 12f + (rank3 ? 16f : 0f)) * SizeMult, 4.4f, 20f + _level * 2.5f + rank * 6f, pulls: rank3);
                    OnBuildProc("eng_fire_sea", ctx.Origin, "fx_fire_burst", 92f * SizeMult, "燎原业火", new Color(.86f, .44f, .18f), isMajor: false);
                    return true;
                }
                if (ctx.Slot == ActionSlot.Response && ctx.Event == SlotEventKind.End)
                {
                    int booms = _style != SwordStyle.Inferno ? DetonateExistingFires(1.0f + rank * 0.25f) : 0;
                    consumed += booms;
                    Vector2 fp = ctx.Origin + ctx.Dir * 145f;
                    SpawnFirePool(fp, (96f + rank * 16f + (rank3 ? 20f : 0f)) * SizeMult, 4.8f, 24f + _level * 3f + rank * 8f, pulls: true);
                    OnBuildProc("eng_fire_sea", fp, "fx_fire_burst", 115f * SizeMult, "燎原业火", new Color(.86f, .44f, .18f), isMajor: false);
                    return true;
                }
                if (ctx.Slot == ActionSlot.Ultimate && ctx.Event == SlotEventKind.End)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float a = k * Mathf.Pi * 0.5f + 0.4f;
                        SpawnFirePool(ctx.Origin + Vector2.FromAngle(a) * 165f, (112f + rank * 14f) * SizeMult, 5.2f, 30f + _level * 3.5f + rank * 8f, pulls: true);
                    }
                    OnBuildProc("eng_fire_sea", ctx.Origin, "fx_fire_burst", 150f * SizeMult, "燎原业火", new Color(.86f, .44f, .18f), isMajor: false);
                    return true;
                }
                if ((ctx.Slot == ActionSlot.Primary && ctx.Event == SlotEventKind.End && ctx.IsFinisher)
                    || (ctx.Slot == ActionSlot.SkillE && ctx.Event == SlotEventKind.End))
                {
                    Vector2 fp = ctx.Slot == ActionSlot.Primary ? ctx.Origin + ctx.Dir * 135f : ctx.TargetPos;
                    SpawnFirePool(fp, (92f + rank * 16f + (rank3 ? 22f : 0f)) * SizeMult, 4.8f, (22f + _level * 3f + rank * 8f) * slotScale, pulls: true);
                    OnBuildProc("eng_fire_sea", fp, "fx_fire_burst", 105f * SizeMult, "燎原业火", new Color(.86f, .44f, .18f), isMajor: false);
                    return true;
                }
                return false;

            case "eng_frost_shatter":
                if (ctx.Event == SlotEventKind.Hit && ctx.Target != null)
                {
                    ctx.Target.ApplyFrost(0.50f + rank * 0.22f);
                    return true;
                }
                if (ctx.Slot == ActionSlot.Dash && ctx.Event == SlotEventKind.Cast)
                {
                    float fr = (135f + rank * 18f + (rank3 ? 24f : 0f)) * SizeMult;
                    SpawnRing(ctx.Origin, 16f, fr, 0.26f, new Color(.56f, .92f, 1f));
                    HitCircle(ctx.Origin, fr, 32f + _level * 3f + rank * 8f, new Color(.78f, .97f, 1f), 110f, false, onHit: e =>
                    {
                        if (e.FreezeTimer > 0f) QueueShatter(e);
                        else e.ApplyFrost(0.85f + rank * 0.20f);
                    });
                    FlushShatters();
                    return true;
                }
                if ((ctx.Slot == ActionSlot.Primary && ctx.Event == SlotEventKind.End && ctx.IsFinisher)
                    || (ctx.Slot is ActionSlot.Response or ActionSlot.SkillE or ActionSlot.Ultimate && ctx.Event == SlotEventKind.End))
                {
                    Vector2 center = ctx.Slot == ActionSlot.Primary ? ctx.Origin + ctx.Dir * 70f : ctx.TargetPos;
                    float fr = (145f + rank * 22f + (rank3 ? 32f : 0f)) * SizeMult * MathF.Min(1.5f, slotScale);
                    OnBuildProc("eng_frost_shatter", center, "fx_frost_burst", fr, "玄冰寒刃", new Color(.45f, .75f, .88f), isMajor: false);
                    HitCircle(center, fr, (34f + _level * 3.5f) * slotScale, new Color(.78f, .97f, 1f), 140f, false, poiseDmg: 2.5f, onHit: e =>
                    {
                        if (e.FreezeTimer > 0f) QueueShatter(e);
                        else e.ApplyFrost(0.85f + rank * 0.25f);
                    });
                    FlushShatters();
                    return true;
                }
                return false;

            case "eng_cleave_wave":
                if ((ctx.Slot == ActionSlot.Primary && ctx.Event == SlotEventKind.End && ctx.IsFinisher)
                    || (ctx.Slot == ActionSlot.Dash && ctx.Event == SlotEventKind.Cast)
                    || (ctx.Slot is ActionSlot.Response or ActionSlot.SkillE or ActionSlot.Ultimate && ctx.Event == SlotEventKind.End))
                {
                    int waves = ctx.Slot == ActionSlot.Ultimate ? 4 : (rank3 || ctx.Slot == ActionSlot.SkillE ? 2 : 1);
                    for (int w = 0; w < waves; w++)
                    {
                        float spread = waves == 4 ? w * Mathf.Pi * 0.5f : (w - (waves - 1) * 0.5f) * 0.26f;
                        Vector2 d = ctx.Dir.Rotated(spread);
                        Vector2 start = ctx.Slot == ActionSlot.SkillE ? ctx.TargetPos : ctx.Origin + d * 32f;
                        SpawnSlash(start, d.Angle(), 165f * SizeMult, 0.44f, new Color(.88f, .76f, .42f), w % 2 == 0 ? 1 : -1, d * 600f, aspectX: 1.45f);
                        HitArc(start + d * 95f, d, 165f * SizeMult, 1.0f, (46f + _level * 4.5f + rank * 18f) * slotScale, new Color(1f, .90f, .48f), 320f, null, poiseDmg: 3.6f);
                    }
                    OnBuildProc("eng_cleave_wave", ctx.Origin + ctx.Dir * 90f, "fx_cleave_slam", 145f * SizeMult, "巨刃开山", new Color(.83f, .69f, .40f), isMajor: false, angle: ctx.Dir.Angle());
                    return true;
                }
                return false;
        }
        return false;
    }

    private void TriggerGrazeRiposteEffect(int rank, Vector2 threatPos)
    {
        _rmbCd *= MathF.Max(0.15f, 1f - 0.40f * rank);
        _dashCd *= MathF.Max(0.25f, 1f - 0.35f * rank);
        Vector2 toThreat = (threatPos - _player.GlobalPosition).LengthSquared() > 4f
            ? (threatPos - _player.GlobalPosition).Normalized()
            : _player.AimDir;
        LaunchSwordVolley(toThreat, 3 + rank * 2, 460f, 36f + _level * 4f, new Color(.55f, .86f, .84f));
        var near = FindNearestEnemy(threatPos, 420f);
        if (near != null) StrikeSkyLightning(near.GlobalPosition, 92f * SizeMult, 54f + _level * 5f + (rank >= 3 ? 28f : 0f));
        OnBuildProc("graze_riposte", _player.GlobalPosition, "fx_graze", 118f, "瞬影擦弹", new Color(.55f, .92f, .88f), isMajor: true);
    }

    private void ExecuteKeystoneFloorFallbacks(in SlotEventContext ctx)
    {
        // When a Keystone grants an implicit engine floor (rank 1) and the player hasn't slotted that Variant anywhere,
        // still fire its signature Primary/Dash baseline so picking a Keystone never feels dead.
        if (ctx.Slot == ActionSlot.Primary && ctx.Event == SlotEventKind.End && ctx.IsFinisher)
        {
            if (_manual.EquippedRank("eng_sword_orbit") == 0 && _manual.KeystoneFloor("eng_sword_orbit") > 0)
                LaunchSwordVolley(ctx.Dir, 6, 440f, 28f + _level * 3f, new Color(.55f, .86f, .84f));
            if (_manual.EquippedRank("eng_thunder_arc") == 0 && _manual.KeystoneFloor("eng_thunder_arc") > 0)
            {
                var t = FindNearestEnemyInCone(ctx.Origin, ctx.Dir, 480f, 0.55f) ?? FindNearestEnemy(ctx.Origin, 360f);
                if (t != null) TriggerChainLightning(t, 6, 30f + _level * 3.5f, 260f);
            }
            if (_manual.EquippedRank("eng_fire_sea") == 0 && _manual.KeystoneFloor("eng_fire_sea") > 0)
                SpawnFirePool(ctx.Origin + ctx.Dir * 135f, 108f * SizeMult, 4.8f, 30f + _level * 3f, pulls: true);
            if (_manual.EquippedRank("eng_frost_shatter") == 0 && _manual.KeystoneFloor("eng_frost_shatter") > 0)
            {
                HitCircle(ctx.Origin + ctx.Dir * 70f, 165f * SizeMult, 34f + _level * 3.5f, new Color(.78f, .97f, 1f), 140f, false, poiseDmg: 2.5f, onHit: e =>
                {
                    if (e.FreezeTimer > 0f) QueueShatter(e);
                    else e.ApplyFrost(1.0f);
                });
                FlushShatters();
            }
        }
        else if (ctx.Slot == ActionSlot.Dash && ctx.Event == SlotEventKind.End && ctx.IsGraze)
        {
            if (_manual.SlotRank(ActionSlot.Dash, "graze_riposte") == 0 && _manual.KeystoneFloor("graze_riposte") > 0)
                TriggerGrazeRiposteEffect(1, ctx.TargetPos);
        }
    }

    private void RefundSlotCooldown(ActionSlot slot, float frac)
    {
        switch (slot)
        {
            case ActionSlot.Response: _rmbCd *= MathF.Max(0f, 1f - frac); break;
            case ActionSlot.Dash: _dashCd *= MathF.Max(0f, 1f - frac); break;
            case ActionSlot.SkillE: _eCd *= MathF.Max(0f, 1f - frac); break;
        }
    }

    // -------------------------------------------------------------------------
    // Choice Flow: Upgrade -> PickSlot -> ResolveFull / UnlockSlotCap / PauseManual
    // -------------------------------------------------------------------------

    private UpgradeOption AnnotateResonanceHint(UpgradeOption card)
    {
        if (card.IsFusion)
        {
            foreach (var r in RunCatalog.Recipes)
            {
                if (r.KeystoneId != card.Id) continue;
                bool hasA = GetTagCount(r.TagA) > 0, hasB = GetTagCount(r.TagB) > 0;
                string hint = hasA && hasB ? $"已凑齐「{r.Name}」的两种流派"
                    : hasA || hasB ? $"再补一种流派即可发挥「{r.Name}」"
                    : $"搭配 [{RunCatalog.TagName(r.TagA)}] + [{RunCatalog.TagName(r.TagB)}] 更强";
                return card with { ResonanceHint = hint };
            }
            return card;
        }

        string resonance = "";
        if (card.Tags is { Length: > 0 })
        {
            foreach (var r in RunCatalog.Recipes)
            {
                if (HasKeystone(r.KeystoneId)) continue;
                bool hasA = GetTagCount(r.TagA) > 0;
                bool hasB = GetTagCount(r.TagB) > 0;
                bool cardAddsA = card.Tags.Contains(r.TagA);
                bool cardAddsB = card.Tags.Contains(r.TagB);
                if ((hasA && cardAddsB && !hasB) || (hasB && cardAddsA && !hasA))
                { resonance = $"凑齐基石「{r.Name}」前置"; break; }
            }
        }

        if (!RunCatalog.TryGetJue(card.Id, out var spec))
            return string.IsNullOrEmpty(resonance) ? card : card with { ResonanceHint = resonance };

        if (spec.Kind == JueKind.BaseForm)
        {
            return card with
            {
                Badge = "强化本命剑",
                Title = $"{Spec.ShortName} · 第 {_manual.BaseFormRank + 1} 阶",
                Desc = RunCatalog.StyleAscendDesc(_style),
                ResonanceHint = string.IsNullOrEmpty(resonance) ? "直接增强，不占按键格" : $"不占按键格 · {resonance}"
            };
        }

        if (spec.Kind == JueKind.Variant)
        {
            if (_manual.TryFindOwned(card.Id, out var ownedSlot, out _, out bool inBag, out var inst) && inst != null)
            {
                string whereKey = inBag ? "行囊" : ownedSlot is { } s ? SwordManual.SlotKeyName(s) : "剑谱";
                int nextRank = inst.Rank + 1;
                return card with
                {
                    Badge = $"升级【{whereKey}】",
                    Title = $"{spec.Name} {SwordManual.FormatRank(inst.Rank)}→{SwordManual.FormatRank(nextRank)}",
                    Desc = RunCatalog.UpgradeRankDesc(card.Id, nextRank, whereKey),
                    ResonanceHint = string.IsNullOrEmpty(resonance) ? "选后直接升级，不占新格" : resonance
                };
            }

            var rec = _manual.RecommendSlot(card.Id);
            string keyName = SwordManual.SlotKeyName(rec);
            bool full = _manual.GetSlot(rec).IsFull;
            string note = full
                ? "五个按键都已装满 · 选后可替换或存行囊"
                : string.IsNullOrEmpty(resonance) ? "选后立刻装上生效" : resonance;
            return card with
            {
                Badge = full ? $"【{keyName}】已满" : $"装到【{keyName}】",
                Desc = RunCatalog.SlotEffectPreview(card.Id, rec),
                ResonanceHint = note
            };
        }

        return string.IsNullOrEmpty(resonance) ? card : card with { ResonanceHint = resonance };
    }

    private void OpenLevelUpFlow()
    {
        // Keep level-up to ONE crisp choice: auto-expand Left Click at Lv4 and Right Click at Lv7 (no extra quiz modal!).
        _levelUpBannerNote = "";
        if (_level == 4 && _manual.ExpandSlot(ActionSlot.Primary))
            _levelUpBannerNote = "左键已开第 2 格（可并排装两招）　·　";
        else if (_level == 7 && _manual.ExpandSlot(ActionSlot.Response))
            _levelUpBannerNote = "右键已开第 2 格（可并排装两招）　·　";
        OpenRegularUpgrade();
    }

    private void ToggleManualSlotPickMode()
    {
        if (_choicePhase != ChoicePhase.PickUpgrade) return;
        _manualSlotPickMode = !_manualSlotPickMode;
        UpdateUpgradeSubtitle();
        _modal.ShowOptions(_choiceTitle, _choiceSub, _currentOptions, _choiceTags);
        PlaySfx("chime");
    }

    private void UpdateUpgradeSubtitle()
    {
        _choiceSub = _manualSlotPickMode
            ? "【自选按键模式】选卡后再挑装到哪个键　·　再按 Tab 恢复一键直装"
            : $"{_levelUpBannerNote}选一张立刻装到卡上写的按键（按 Tab 可自选按键 · Esc → 整谱可随时调换）";
    }

    private void OpenSlotUnlock()
    {
        if (_finished) return;
        _choicePhase = ChoicePhase.UnlockSlotCap;
        _currentOptions.Clear();
        foreach (ActionSlot s in Enum.GetValues<ActionSlot>())
        {
            if (!_manual.CanExpandSlot(s)) continue;
            var page = _manual.GetSlot(s);
            string cur = page.Variants.Count == 0
                ? "当前：空"
                : "当前：" + string.Join(" → ", page.Variants.Select(v => $"{v.Spec.Name}{SwordManual.FormatRank(v.Rank)}"));
            string iconId = page.Variants.Count > 0 ? page.Variants[0].Id : "";
            _currentOptions.Add(new UpgradeOption(
                $"expand_{(int)s}",
                $"{SwordManual.SlotName(s)}（{SwordManual.SlotKeyName(s)}）",
                $"开第 {page.Capacity + 1} 格",
                $"该槽可并排装入两张变诀，按从左到右剑序先后结算。\n{cur}",
                Spec.Primary, CardTier.Engine, [],
                ResonanceHint: "破境开格后立刻领悟本级剑诀",
                IconId: iconId));
        }
        PlaySfx("levelup");
        _choiceTitle = $"境界 {_level} · 破境开格";
        _choiceSub = "选一槽开启第 2 个变诀格（可组合两诀剑序）";
        _choiceTags = FormatOwnedTags();
        _modal.ShowOptions(_choiceTitle, _choiceSub, _currentOptions, _choiceTags);
    }

    private void OpenRegularUpgrade()
    {
        if (_finished) return;
        _choicePhase = ChoicePhase.PickUpgrade;
        _pendingJueId = null;
        _currentOptions.Clear();
        var pool = RunCatalog.RegularCards
            .Where(c => CardUnlocked(c.Id) && !_manual.IsMaxed(c.Id))
            .ToList();

        var triggers = pool.Where(c => c.Tier == CardTier.Trigger).ToList();
        var engines = pool.Where(c => c.Tier == CardTier.Engine).ToList();

        if (triggers.Count > 0)
        {
            var t = triggers[_rng.Next(triggers.Count)];
            _currentOptions.Add(AnnotateResonanceHint(t));
            pool.Remove(t);
        }
        while (_currentOptions.Count < 3 && engines.Count > 0)
        {
            int idx = _rng.Next(engines.Count);
            var pick = engines[idx];
            engines.RemoveAt(idx);
            _currentOptions.Add(AnnotateResonanceHint(pick));
        }
        while (_currentOptions.Count < 3 && triggers.Count > 0)
        {
            var rem = triggers.Where(t => _currentOptions.All(o => o.Id != t.Id)).ToList();
            if (rem.Count == 0) break;
            var pick = rem[_rng.Next(rem.Count)];
            _currentOptions.Add(AnnotateResonanceHint(pick));
        }

        PlaySfx("levelup");
        _choiceTitle = $"境界 {_level} · 领悟一招";
        UpdateUpgradeSubtitle();
        _choiceTags = FormatOwnedTags();
        _modal.ShowOptions(_choiceTitle, _choiceSub, _currentOptions, _choiceTags);
    }

    private void OpenKeystoneChest(bool guaranteeSynergy)
    {
        if (_finished) return;
        _choicePhase = ChoicePhase.PickKeystone;
        _pendingJueId = null;
        _currentOptions.Clear();
        var avail = RunCatalog.KeystoneCards.Where(k => !HasKeystone(k.Id)).ToList();
        if (avail.Count == 0) { _choicePhase = ChoicePhase.None; OpenRegularUpgrade(); return; }

        var scored = avail
            .Select(k =>
            {
                int match = (k.Tags ?? []).Count(t => GetTagCount(t) > 0);
                return (card: k, score: match * 10 + _rng.Next(4));
            })
            .OrderByDescending(x => x.score)
            .ToList();

        foreach (var item in scored.Take(3))
        {
            string hint = item.score >= 20 ? "与你的剑相合" : "";
            var annotated = AnnotateResonanceHint(item.card);
            _currentOptions.Add(string.IsNullOrEmpty(hint) ? annotated : annotated with { Badge = hint });
        }
        _currentOptions.Add(new UpgradeOption("keystone_decline", "不取基石", "换个领悟",
            "放弃本次基石，改为普通三选一；不会获得任何代价。",
            new Color(.68f, .74f, .72f), CardTier.Trigger, []));

        PlaySfx("levelup");
        _choiceTitle = guaranteeSynergy ? "再得基石" : "得基石";
        _choiceSub = "基石改写打法，也各有代价；也可放弃并改为普通领悟";
        _choiceTags = FormatOwnedTags();
        _modal.ShowOptions(_choiceTitle, _choiceSub, _currentOptions, _choiceTags);
    }

    private void OpenPickSlot(string jueId)
    {
        _choicePhase = ChoicePhase.PickSlot;
        _pendingJueId = jueId;
        _currentOptions.Clear();
        var spec = RunCatalog.Jue(jueId);
        var recommended = _manual.RecommendSlot(jueId);

        for (int i = 0; i < SwordManual.SlotCount; i++)
        {
            var slot = (ActionSlot)i;
            var page = _manual.GetSlot(slot);
            bool isRec = slot == recommended;
            string badge = (isRec ? "推荐 · " : "") + $"{page.UsedGrids}/{page.Capacity} 格";
            string cur = page.Variants.Count == 0
                ? "当前：空"
                : "当前：" + string.Join(" → ", page.Variants.Select(v => $"{v.Spec.Name}{SwordManual.FormatRank(v.Rank)}"));
            string stateNote = page.IsFull ? $"{cur}\n已满：点选进入替换/行囊/放弃" : $"{cur}\n点选直接装入";
            _currentOptions.Add(new UpgradeOption(
                $"slot_{i}",
                RunCatalog.SlotActionTitle(Spec, slot),
                badge,
                RunCatalog.SlotEffectPreview(jueId, slot),
                isRec ? spec.Accent : new Color(.68f, .76f, .78f),
                isRec ? CardTier.Keystone : CardTier.Engine,
                [],
                ResonanceHint: stateNote,
                IconId: jueId));
        }

        _choiceTitle = $"选按键装入 · {spec.Name}";
        _choiceSub = $"按 1～5 选装到哪个键　·　Enter 快速装入推荐键【{SwordManual.SlotKeyName(recommended)}】";
        _choiceTags = FormatOwnedTags();
        _modal.ShowOptions(_choiceTitle, _choiceSub, _currentOptions, _choiceTags);
    }

    private void OpenResolveFull(ActionSlot slot)
    {
        if (_pendingJueId == null) { _choicePhase = ChoicePhase.None; _modal.HideModal(); return; }
        _choicePhase = ChoicePhase.ResolveFull;
        _pendingSlot = slot;
        _currentOptions.Clear();
        var page = _manual.GetSlot(slot);
        var incoming = RunCatalog.Jue(_pendingJueId);

        for (int i = 0; i < page.Variants.Count; i++)
        {
            var old = page.Variants[i];
            string bagNote = _manual.Bag == null ? "旧诀移入行囊保留" : "行囊已有诀，旧诀将被弃置";
            _currentOptions.Add(new UpgradeOption(
                $"replace_{i}",
                $"替换「{old.Spec.Name}{SwordManual.FormatRank(old.Rank)}」",
                $"第 {i + 1} 格",
                $"以「{incoming.Name}Ⅰ」顶替此格。\n{RunCatalog.SlotEffectPreview(_pendingJueId, slot)}",
                incoming.Accent, CardTier.Engine, [],
                ResonanceHint: bagNote,
                IconId: old.Id));
        }

        string bagDesc = _manual.Bag == null
            ? $"暂存「{incoming.Name}Ⅰ」于行囊（暂不生效，暂停按 B 可换位）。"
            : $"与行囊中的「{_manual.Bag.Spec.Name}{SwordManual.FormatRank(_manual.Bag.Rank)}」互换（旧行囊诀弃置）。";
        _currentOptions.Add(new UpgradeOption(
            "store_bag", "收入行囊", "暂存",
            bagDesc, new Color(.62f, .82f, .86f), CardTier.Trigger, [],
            ResonanceHint: "暂停按 B 整谱时可装入任意槽",
            IconId: _pendingJueId));

        _currentOptions.Add(new UpgradeOption(
            "abandon_intent", "放弃换剑意", "精简",
            $"不收「{incoming.Name}」，改为立刻回复 35 剑意。",
            new Color(.90f, .78f, .44f), CardTier.Trigger, [],
            ResonanceHint: "保留现有剑谱结构"));

        _currentOptions.Add(new UpgradeOption(
            "back_to_slot", "改选他槽", "返回",
            "返回五槽选择界面，看看其他槽位。",
            new Color(.62f, .66f, .70f), CardTier.Trigger, []));

        _choiceTitle = $"【{SwordManual.SlotKeyName(slot)}】已装满 · 取舍";
        _choiceSub = $"正在装入「{incoming.Name}」　·　选择替换、存行囊或放弃换剑意";
        _choiceTags = FormatOwnedTags();
        _modal.ShowOptions(_choiceTitle, _choiceSub, _currentOptions, _choiceTags);
    }

    private void OpenPauseManual()
    {
        if (!_paused || !_runActive || _finished) return;
        _choicePhase = ChoicePhase.PauseManual;
        RefreshPauseManualView();
    }

    private void RefreshPauseManualView()
    {
        _currentOptions.Clear();
        for (int i = 0; i < SwordManual.SlotCount; i++)
        {
            var slot = (ActionSlot)i;
            var page = _manual.GetSlot(slot);
            bool selected = _editSourceSlot == slot;
            string badge = selected ? "已选中" : $"{page.UsedGrids}/{page.Capacity} 格";
            string desc = page.Variants.Count == 0
                ? "空槽（点此移入已选招式）"
                : string.Join("\n", page.Variants.Select((v, idx) => $"{idx + 1}. {v.Spec.Name}{SwordManual.FormatRank(v.Rank)}：{RunCatalog.SlotEffectPreview(v.Id, slot)}"));
            string hint = selected
                ? (page.Variants.Count >= 2 ? "再按此键互换先后顺序；按他键移入；按空格存行囊" : "按他键移入或互换；按空格存行囊")
                : (page.Variants.Count > 0 ? "点选抓起招式换位（双格连按调顺序）" : "空");
            string iconId = page.Variants.Count > 0 ? page.Variants[^1].Id : "";
            _currentOptions.Add(new UpgradeOption(
                $"edit_{i}",
                RunCatalog.SlotActionTitle(Spec, slot),
                badge, desc,
                selected ? new Color(1f, .88f, .44f) : Spec.Primary,
                selected ? CardTier.Keystone : CardTier.Engine,
                [], ResonanceHint: hint, IconId: iconId));
        }

        string bagStr = _manual.Bag == null
            ? "行囊：空"
            : $"行囊：{(_editFromBag ? "【已选中】" : "")}{_manual.Bag.Spec.Name}{SwordManual.FormatRank(_manual.Bag.Rank)}";
        string sub = _editFromBag
            ? "已选中行囊中的招式 · 按 1～5 装到对应按键 · Esc 取消"
            : _editSourceSlot is { } src
                ? $"已选中【{SwordManual.SlotKeyName(src)}】 · 按 1～5 挪到别的键/调顺序 · 空格或 B 存行囊 · Esc 取消"
                : "整谱：按 1～5 挪动已装招式或调先后顺序 · 空格/B 选行囊 · Esc 返回暂停";
        _modal.ShowOptions("整理剑谱", sub, _currentOptions, bagStr);
    }

    private void ClosePauseManual()
    {
        _editSourceSlot = null;
        _editFromBag = false;
        _choicePhase = _choicePaused ? _savedChoicePhase : ChoicePhase.None;
        ShowPauseMenu();
    }

    private void HandlePauseManualPick(int index)
    {
        if (index < 0 || index >= SwordManual.SlotCount) return;
        var slot = (ActionSlot)index;
        if (_editFromBag)
        {
            if (_manual.EquipBagToSlot(slot)) { PlaySfx("chime"); SyncBuildBadges(); }
            _editFromBag = false;
            RefreshPauseManualView();
            return;
        }
        if (_editSourceSlot is { } src)
        {
            var srcPage = _manual.GetSlot(src);
            if (src == slot)
            {
                if (srcPage.Variants.Count >= 2 && _manual.SwapOrderInSlot(slot))
                {
                    PlaySfx("chime");
                    SyncBuildBadges();
                }
            }
            else if (srcPage.Variants.Count > 0)
            {
                if (_manual.MoveOrSwapBetweenSlots(src, srcPage.Variants.Count - 1, slot))
                {
                    PlaySfx("chime");
                    SyncBuildBadges();
                }
            }
            _editSourceSlot = null;
            RefreshPauseManualView();
            return;
        }

        if (_manual.GetSlot(slot).Variants.Count > 0)
        {
            _editSourceSlot = slot;
            PlaySfx("chime");
            RefreshPauseManualView();
        }
    }

    private void HandlePauseManualBagToggle()
    {
        if (_editSourceSlot is { } src)
        {
            var srcPage = _manual.GetSlot(src);
            if (srcPage.Variants.Count > 0 && _manual.SwapSlotWithBag(src, srcPage.Variants.Count - 1))
            {
                PlaySfx("chime");
                SyncBuildBadges();
            }
            _editSourceSlot = null;
            RefreshPauseManualView();
            return;
        }
        if (_manual.Bag != null)
        {
            _editFromBag = !_editFromBag;
            PlaySfx("chime");
            RefreshPauseManualView();
        }
    }

    private void OnModalOptionPicked(int index)
    {
        if (index < 0 || index >= _currentOptions.Count) return;
        var opt = _currentOptions[index];

        if (_choicePhase == ChoicePhase.StartSword && opt.StartStyle is { } startStyle)
        {
            StartRun(startStyle);
            return;
        }
        if (_choicePhase == ChoicePhase.PauseManual)
        {
            HandlePauseManualPick(index);
            return;
        }
        if (_choicePhase == ChoicePhase.UnlockSlotCap)
        {
            if (opt.Id.StartsWith("expand_", StringComparison.Ordinal)
                && int.TryParse(opt.Id[7..], out int slotIdx))
            {
                var slot = (ActionSlot)slotIdx;
                _manual.ExpandSlot(slot);
                ShowBanner($"{SwordManual.SlotName(slot)}开第 {_manual.GetSlot(slot).Capacity} 格", Spec.Primary, 1.5f);
            }
            bool openUpgrade = _pendingUpgradeAfterExpand;
            _pendingUpgradeAfterExpand = false;
            _choicePhase = ChoicePhase.None;
            if (openUpgrade) OpenRegularUpgrade();
            else _modal.HideModal();
            return;
        }
        if (_choicePhase == ChoicePhase.PickSlot)
        {
            if (_pendingJueId != null && opt.Id.StartsWith("slot_", StringComparison.Ordinal)
                && int.TryParse(opt.Id[5..], out int slotIdx))
            {
                var slot = (ActionSlot)slotIdx;
                if (_manual.GetSlot(slot).IsFull)
                {
                    OpenResolveFull(slot);
                    return;
                }
                string jueId = _pendingJueId;
                _manual.EquipVariant(jueId, slot);
                _pendingJueId = null;
                _choicePhase = ChoicePhase.None;
                _modal.HideModal();
                var spec = RunCatalog.Jue(jueId);
                CompleteBuildAcquisition(jueId, $"已装到【{SwordManual.SlotKeyName(slot)}】· {spec.Name}Ⅰ", spec.Accent, isKeystone: false);
            }
            return;
        }
        if (_choicePhase == ChoicePhase.ResolveFull)
        {
            if (opt.Id == "back_to_slot")
            {
                if (_pendingJueId != null) OpenPickSlot(_pendingJueId);
                return;
            }
            string? jueId = _pendingJueId;
            _pendingJueId = null;
            _choicePhase = ChoicePhase.None;
            _modal.HideModal();
            if (jueId == null) return;
            var spec = RunCatalog.Jue(jueId);

            if (opt.Id.StartsWith("replace_", StringComparison.Ordinal)
                && int.TryParse(opt.Id[8..], out int repIdx))
            {
                _manual.ReplaceVariant(jueId, _pendingSlot, repIdx, moveEvictedToBag: true);
                CompleteBuildAcquisition(jueId, $"已装到【{SwordManual.SlotKeyName(_pendingSlot)}】· {spec.Name}Ⅰ", spec.Accent, isKeystone: false);
            }
            else if (opt.Id == "store_bag")
            {
                _manual.StoreInBag(jueId);
                CompleteBuildAcquisition(jueId, $"收入行囊 · {spec.Name}Ⅰ", spec.Accent, isKeystone: false);
            }
            else if (opt.Id == "abandon_intent")
            {
                _intent = MathF.Min(100f, _intent + 35f);
                CompleteBuildAcquisition(null, "弃诀化意 +35", new Color(.90f, .78f, .44f), isKeystone: false);
            }
            return;
        }
        if (_choicePhase is not (ChoicePhase.PickUpgrade or ChoicePhase.PickKeystone)) return;

        bool wasFusion = _choicePhase == ChoicePhase.PickKeystone;
        if (wasFusion && opt.Id == "keystone_decline")
        {
            _choicePhase = ChoicePhase.None;
            OpenRegularUpgrade();
            return;
        }

        if (!RunCatalog.TryGetJue(opt.Id, out var chosenSpec)) return;

        if (chosenSpec.Kind == JueKind.BaseForm)
        {
            _manual.UpgradeBaseForm();
            _choicePhase = ChoicePhase.None;
            _modal.HideModal();
            CompleteBuildAcquisition(opt.Id, $"{Spec.ShortName} · 第 {_manual.BaseFormRank} 阶", opt.Accent, isKeystone: false);
            return;
        }

        if (chosenSpec.Kind == JueKind.Keystone)
        {
            _manual.EquipKeystone(opt.Id);
            ApplyKeystoneOneTimeMutation(opt.Id);
            _choicePhase = ChoicePhase.None;
            _modal.HideModal();
            CompleteBuildAcquisition(opt.Id, $"习得 · {opt.Title}", opt.Accent, isKeystone: true);
            return;
        }

        // Duplicate owned Variant upgrades in place (Ⅰ → Ⅱ → Ⅲ, Charter #11 & #14).
        if (_manual.TryUpgradeOwned(opt.Id, out int newRank, out string loc))
        {
            _choicePhase = ChoicePhase.None;
            _modal.HideModal();
            CompleteBuildAcquisition(opt.Id, $"{chosenSpec.Name} {SwordManual.FormatRank(newRank)}（{loc}）", opt.Accent, isKeystone: false);
            return;
        }

        // Default (09.07): install immediately into the advertised slot when free!
        // Open PickSlot only if the player toggled manual slot-pick mode (Tab), or ResolveFull if all slots are full.
        var recSlot = _manual.RecommendSlot(opt.Id);
        if (!_manualSlotPickMode && !_manual.GetSlot(recSlot).IsFull)
        {
            _manual.EquipVariant(opt.Id, recSlot);
            _choicePhase = ChoicePhase.None;
            _modal.HideModal();
            CompleteBuildAcquisition(opt.Id, $"已装到【{SwordManual.SlotKeyName(recSlot)}】· {chosenSpec.Name}Ⅰ", chosenSpec.Accent, isKeystone: false);
            return;
        }
        if (!_manualSlotPickMode && _manual.GetSlot(recSlot).IsFull)
        {
            _pendingJueId = opt.Id;
            OpenResolveFull(recSlot);
            return;
        }
        OpenPickSlot(opt.Id);
    }

    private void ApplyKeystoneOneTimeMutation(string id)
    {
        if (id == "ks_steam_lotus")
            EnemyActor.FreezeDurationMult = 0.5f;
        else if (id == "ks_deadly_graze")
        {
            _player.MaxHp = MathF.Round(_player.MaxHp * 0.75f);
            _player.Hp = MathF.Min(_player.Hp, _player.MaxHp);
        }
    }

    private void CompleteBuildAcquisition(string? jueId, string banner, Color accent, bool isKeystone)
    {
        if (jueId != null)
            _picked.Add(RunCatalog.Jue(jueId).Name.Replace("基石 · ", ""));
        SyncBuildBadges();

        // Gratifying shockwave & instant RMB reset so player feels new build mutation immediately!
        _player.InvulnTimer = MathF.Max(_player.InvulnTimer, 0.85f);
        _rmbCd = 0f;
        SpawnRing(_player.GlobalPosition, 20f, 260f, 0.36f, accent);
        HitCircle(_player.GlobalPosition, 240f, 45f + _level * 6f, accent, 380f, false, poiseDmg: 3f);
        CancelBulletsInCircle(_player.GlobalPosition, 260f);
        Flash(accent, isKeystone ? 0.30f : 0.18f);
        AddJuice(0.03f, 9f);
        PlaySfx(isKeystone ? "ult" : "levelup");
        ShowBanner(banner, accent, 1.8f);
    }
}
