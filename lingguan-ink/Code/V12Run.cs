using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

namespace LingguanInk;

internal sealed record V12HeroSave(float X, float Y, float AimX, float AimY, float Hp, float MaxHp, float Intent,
    int Level, float Xp, float Damage, float Range, float Recovery, float Speed);

internal sealed record V12SafeSave(int Version, int CombatTicks, int RestTicks, float WorldSeconds,
    V12HeroSave Hero, V12BuildSnapshot Book, V12GrowthState Growth, V12TideSnapshot Tide, bool? InscriptionApplied = null, V12LanternSave? Lantern = null,
    bool? ManualReturnProved = null, bool? ManualSteerProved = null);

/// <summary>The one interactive run authority. UI and review drivers use the same transitions.</summary>
internal sealed class V12Run
{
    private readonly V12MetaStore? _store;
    private readonly Guid _id;
    private readonly bool _practice;
    private readonly Guid _trialId;
    private V12MetaTrial? _trialResult;
    private int _saveRevision;
    private bool _terminalWritten;
    private bool _terminalLogged, _inscriptionApplied;
    private int _hits, _returns, _steers, _chains, _bosses, _issued, _swordKills;
    private double _restFraction;
    private readonly HashSet<string> _learned = new(StringComparer.Ordinal);
    private readonly HashSet<string> _rules = new(StringComparer.Ordinal);
    private readonly HashSet<string> _seenWitnesses = new(StringComparer.Ordinal);
    private readonly Dictionary<string,string> _witnessBuilds = new(StringComparer.Ordinal);
    private readonly Dictionary<string,V12BuildSnapshot> _witnessBooks = new(StringComparer.Ordinal);
    private readonly V12MetaSupportPulse _supportPulse = new();
    internal V12SessionClock Clock { get; }
    internal V12GrowthRun Growth { get; }
    internal CombatSimulation Sim { get; }
    internal SwordSchool Starter { get; }
    internal bool VoltStarter { get; }
    internal string Error { get; private set; } = "";
    internal bool Practice => _practice;
    internal bool HasSaveConflict => _store != null && (_store.Active is not { } current ||
        current.Id != _id || current.Revision != _saveRevision);
    internal V12MetaTrial TrialResult => _trialResult is { } result && result.Issued == _issued &&
        result.PaidReturnHits == _returns && result.PaidSteerHits == _steers && result.PaidChainHits == _chains
        ? result : _trialResult = new(_issued, _returns, _steers, _chains, _trialId);
    internal V12MetaRecapCopy? MetaRecapCopy => _store?.RecapCopy(_id);
    internal string[] Discoveries => _store == null ? _rules.Order(StringComparer.Ordinal).ToArray() :
        _store.Profile.History.FirstOrDefault(h => h.Id == _id)?.NewDiscoveries ??
        (_store.Active?.Id == _id ? _store.Active.NewDiscoveries : []);

    internal V12MetaEvidence Facts => new(Sim.World.KillCount, _hits, _returns, _steers, _chains,
        _bosses, Clock.CombatTicks / V12SessionClock.Hz, _learned.Order(StringComparer.Ordinal).ToArray(), _rules.Order(StringComparer.Ordinal).ToArray(), _swordKills);

    internal static V12Run Begin(CombatSimulation sim, int seed, SwordSchool school, V12MetaStore? store, bool voltStarter=false)
    {
        Guid id = Guid.Empty;
        if (store != null && !store.Reload(ValidateCheckpoint)) throw new InvalidOperationException(store.LastError);
        if (store != null && !store.BeginRun(seed, school, out id,voltStarter)) throw new InvalidOperationException(store.LastError);
        return new V12Run(sim, seed, school, store, id, false,voltStarter:voltStarter);
    }

    internal static V12Run BeginPractice(CombatSimulation sim, int seed, SwordSchool school) => new(sim, seed, school, null, Guid.Empty, true);

    internal static V12Run Resume(CombatSimulation sim, V12MetaStore store)
    {
        if (!store.Reload(ValidateCheckpoint)) throw new InvalidOperationException(store.LastError);
        var at = store.Active ?? throw new InvalidOperationException("没有待恢复的安全点");
        if (at.Wave == 0) return new V12Run(sim, at.Seed, at.Starter, store, at.Id, false,voltStarter:at.VoltStarter);
        var saved = JsonSerializer.Deserialize<V12SafeSave>(at.StateJson)!;
        return new V12Run(sim, at.Seed, at.Starter, store, at.Id, false, saved, at.Facts, at.Revision,at.VoltStarter);
    }

    internal static bool ValidateCheckpoint(V12MetaCheckpoint at)
    {
        if (at.Wave == 0) return at.Revision == 0 && at.Facts.Kills == 0;
        try
        {
            var saved = JsonSerializer.Deserialize<V12SafeSave>(at.StateJson);
            if (saved is not { Hero: not null, Growth: not null, Tide: not null, Book: not null } ||
                saved.Version != 1 || !float.IsFinite(saved.WorldSeconds) || saved.WorldSeconds < 0 ||
                saved.WorldSeconds > saved.CombatTicks / (float)V12SessionClock.Hz + 2 ||
                saved.Tide.Seed != at.Seed || saved.Tide.ClearedWave != at.Wave ||
                saved.Hero.Level != saved.Growth.LevelsGained + 1 || saved.Tide.TotalKills != at.Facts.Kills ||
                !ValidHero(saved.Hero) || saved.Lantern?.ValidAt(saved.WorldSeconds) == false ||
                (saved.ManualReturnProved == true && at.Facts.ReturnHits == 0) ||
                (saved.ManualSteerProved == true && at.Facts.SteerHits == 0) ||
                saved.Growth.VigilAccess!=(at.RunUnlocks?.VigilReward??false)) return false;
            _ = V12SessionClock.Restore(at.Wave, saved.CombatTicks, saved.RestTicks);
            var growth = V12GrowthRun.Restore(saved.Growth);
            // Validate only synthetic state; this simulator never touches a save path.
            var scratch = new CombatSimulation();
            if (!scratch.World.Manual.V12RestoreBuild(saved.Book) ||
                (saved.Growth.Offer?.Rows.Contains(InkMetaRewardPool.VigilReward)==true &&
                !V12GrowthService.CanOfferVigil(growth,scratch.World.Manual))) return false;
            scratch.V12TideRestore(saved.Tide);
            return true;
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException or OverflowException or NullReferenceException or System.IO.InvalidDataException)
        {
            return false;
        }
    }

    private V12Run(CombatSimulation sim, int seed, SwordSchool starter, V12MetaStore? store, Guid id,
        bool practice, V12SafeSave? saved = null, V12MetaEvidence? evidence = null, int revision = 0, bool voltStarter=false)
    {
        _store = store; _id = id; _practice = practice; Sim = sim; Starter = starter;
        _saveRevision = revision;
        VoltStarter=voltStarter;
        _trialId = practice ? Guid.NewGuid() : Guid.Empty;
        Clock = saved == null ? new() : V12SessionClock.Restore(saved.Tide.ClearedWave, saved.CombatTicks, saved.RestTicks);
        Growth = saved == null ? new(seed,!practice&&store?.Unlocks.VigilReward==true) : V12GrowthRun.Restore(saved.Growth);
        if (evidence != null)
        {
            _hits = evidence.PaidHits; _returns = evidence.ReturnHits; _steers = evidence.SteerHits;
            _chains = evidence.ChainHits; _bosses = evidence.BossKills; _swordKills = evidence.PaidSwordKills;
            _learned.UnionWith(evidence.Learned); _rules.UnionWith(evidence.Rules);
            _seenWitnesses.UnionWith(V12MetaStore.QualifiedDiscoveries(evidence));
        }

        sim.V12Configure(Clock, seed);
        if (practice)
        {
            sim.PracticePack(16, seed);
            sim.World.ManualOpen = false; // V1.2 practice has no legacy Tab modal.
            sim.Invincible = true;
        }
        if(VoltStarter) sim.World.Manual.BeginVoltStyle();
        else sim.World.Manual.BeginCards(starter);
        sim.V12SwordReset();
        sim.V12ResetBuildRuntime();
        if (store?.Preparation() is { } prep)
            sim.World.Hero.DamageMult *= 1 + Math.Min(4, prep.RevisitBonus) * .20f;
        sim.V12SwordAccepted = Accepted;
        sim.V12SwordPaidDetailed = Paid;
        sim.V12BuildWitness = Witness;
        sim.V12SwordWantsAnchor = sim.V12BuildWantsAnchor;
        sim.V12DispatchActions = Dispatch;
        sim.V12BeforeEnemies = practice ? null : sim.V12TideBeforeStep;
        sim.V12JudgeDamage = practice ? null : sim.V12TideJudge;
        sim.V12WaveCleared = practice ? null : sim.V12TideAfterStep;
        sim.V12IsFinalWave = () => sim.V12TideWave == CombatSimulation.V12TideWaves;
        sim.V12LevelCost = level => V12GrowthRun.CostToNext(level);
        sim.V12LevelReached = level =>
        {
            if (Growth.RecordLevel(level) == V12GrowthAdvance.Natural)
                V12GrowthService.Natural(sim.World.Hero);
        };
        sim.V12Transition = OnTransition;
        if (saved == null)
        {
            if (!practice) sim.V12TideBegin(seed, region: store?.Preparation().Region ?? 0);
            Clock.Begin();
        }
        else
        {
            RestoreHero(saved.Hero);
            // Earlier receipts counted manual and automatic contacts together. An
            // absent tutorial flag cannot be inferred from those lifetime totals.
            sim.V12RestoreManualProof(saved.ManualReturnProved == true,saved.ManualSteerProved == true);
            // Old checkpoints did not log this effect: do not grant a duplicate on a later safe point.
            _inscriptionApplied = saved.InscriptionApplied ?? (Clock.CompletedWaves >= 2 ||
                store?.Profile.Facilities["forge"] >= 2);
            if (!sim.World.Manual.V12RestoreBuild(saved.Book))
                throw new InvalidOperationException("保存的剑谱含无效的槽位或阶数");
            sim.World.ElapsedTime = saved.WorldSeconds;
            sim.V12RestoreLanternSustain(saved.Lantern);
            sim.V12TideRestore(saved.Tide);
            Growth.SetSafe(true);
            sim.V12Swords.SetCapacity(Capacity());
        }
    }

    private void Dispatch(float dt, InputFrame frame)
    {
        var sim = Sim;
        if (!Practice && Clock.Phase==V12Phase.Fighting) V12GrowthService.TryIgniteVigil(Growth,sim);
        bool manual = frame.LightPressed || frame.LightHeld || frame.HeavyPressed || frame.RecallHeld ||
                      frame.FlyingPressed || frame.DashPressed || frame.UltPressed || frame.SwordCommands is { Count: >0 };
        var rack = sim.V12Swords;
        var suggestion = sim.V12BuildSuggest(Clock.CombatTicks, manual, rack.Ready, rack.Roaming, rack.Anchored,
            sim.World.Hero.Intent >= sim.World.Hero.MaxIntent, requestedMove: frame.Move);
        V12SwordIntent? auto = suggestion is { } command ? new(command.Slot, command.Target, command.RecallAll) : null;
        sim.V12SwordTick(dt, new(frame.AimWorld ?? (sim.World.Hero.Pos + frame.AimDir * 300),
            frame.Move, frame.LightPressed, frame.LightHeld, frame.HeavyPressed, frame.RecallHeld,
            frame.FlyingPressed, frame.DashPressed, frame.UltPressed,
            FireAim: frame.FireAim, RecallAim: frame.RecallAim, SteerAim: frame.SteerAim,
            DashAim: frame.DashAim, BurstAim: frame.BurstAim,
            RecallHeldDuringHitstop: frame.RecallHeldDuringHitstop, DashMove: frame.DashMove,
            Commands: frame.SwordCommands, RecallHeldSeconds: frame.SwordRecallHeldSeconds), auto);
    }

    private void Accepted(ActionSlot slot, Vector2 aim, bool automatic, long id)
    {
        if (slot == ActionSlot.Light) _issued++;
        Sim.V12BuildOnCommand(id, slot, aim, automatic);
    }

    private void Paid(long id, ActionSlot slot, EnemyState enemy, Vector2 contact, bool automatic, bool catchCut)
    {
        _hits++;
        if (slot == ActionSlot.Heavy && !catchCut) { _returns++; Growth.Witness("return-thread"); }
        if (slot == ActionSlot.Flying) { _steers++; Growth.Witness("steer-weave"); }
        if (enemy.Dead) _swordKills++;
        if (!catchCut && _store?.Profile.Support is {} support &&
            _supportPulse.TryApply(support,Clock.CompletedWaves,Sim.V12TideWave,slot,Sim.World.Hero,enemy,contact))
            Sim.V12SupportCue(support,contact);
        Sim.V12BuildOnHit(id, slot, enemy, contact, automatic);
    }

    private void Witness(string rule)
    {
        _chains++;
        _rules.Add(rule);
        Growth.Witness(rule);
    }

    internal void Step(double dt, InputFrame frame)
    {
        if (Clock.CanSave)
        {
            if (Growth.Paused || !string.IsNullOrEmpty(Error)) return;
            _restFraction += Math.Min(dt, 8d / V12SessionClock.Hz);
            while (_restFraction >= 1d / V12SessionClock.Hz && Clock.CanSave)
            {
                _restFraction -= 1d / V12SessionClock.Hz;
                Clock.FixedRestTick(false);
                Sim.V12StepRest(1f / V12SessionClock.Hz, frame.Move);
                if (Clock.RestExpired) Advance(false);
            }
            return;
        }
        Sim.Step(dt, frame);
    }

    internal bool Advance(bool early)
    {
        if (!Clock.CanSave || Growth.Paused || (early && !Sim.V12TideCanChallenge)) return false;
        if (!Save()) return false;
        if (!Sim.V12TideAdvance(early) || !Clock.Continue(false)) return false;
        Growth.SetSafe(false);
        Sim.V12CanonicalSafeMotion();
        ClearInput();
        _restFraction = 0;
        return true;
    }

    internal void ClearInput()
    {
        Sim.V12ClearInput();
        Sim.V12SwordClearInput();
    }

    private void OnTransition(V12Phase phase)
    {
        Sim.V12SwordSafePoint();
        Sim.V12ResetBuildRuntime();
        ClearInput();
        if (phase == V12Phase.Resting)
        {
            Sim.V12CollectRemainingXp();
            Sim.V12CanonicalSafeMotion();
            CaptureWitnessBuilds();
            Growth.SetSafe(true);
            Sim.V12Swords.SetCapacity(Capacity());
            var prep = _store?.Preparation();
            if (!_inscriptionApplied && _store?.AwakenedInscription(Clock.CompletedWaves) is { } awake)
            {
                Sim.World.Hero.Intent = Math.Min(100, Sim.World.Hero.Intent + (awake == Starter ? 18 : 10));
                _inscriptionApplied = true;
            }
            if (prep?.ResearchedRule is {} rule && Clock.CompletedWaves == 2)
            {
                // Reawaken a modest lesson only: this never grants the previous run's cards.
                if (rule == "return-thread") Sim.World.Hero.RangeMult += .08f;
                else if (rule == "steer-weave") Sim.World.Hero.CooldownMult *= .96f;
                else Sim.World.Hero.Intent = Math.Min(100, Sim.World.Hero.Intent + 12);
            }
            Save();
        }
        else
        {
            Growth.SetSafe(false);
            if (!_terminalLogged) { if (phase == V12Phase.Victory) _bosses++; _terminalLogged = true; }
            Finish();
        }
    }

    private int Capacity() => Math.Min(V12SwordRack.MaxCapacity,
        (_store?.AwakenedCapacity(Clock.CompletedWaves) ?? 1) + Growth.Breakthroughs);

    // The HUD only publishes the result after this synchronous edit reaches the durable safety point.
    // Pending rewards, RNG, the equipped book, and all side effects of the grant roll back together.
    internal bool CommitGrowth(Func<bool> mutate)
    {
        if (!Clock.CanSave || !Growth.Safe || !Sim.V12TideSafe || HasSaveConflict) return false;
        var before = Growth.Capture();
        var page = Growth.Page;
        var manual = Sim.World.Manual;
        var book = manual.V12CaptureBuild();
        var h = Sim.World.Hero;
        float hp=h.Hp,intent=h.Intent;
        var learned=_learned.ToArray();
        bool committed=false;
        try
        {
            committed=mutate() && Save();
            return committed;
        }
        finally
        {
            if (!committed)
            {
                Growth.RestoreTransaction(before,page);
                if (!manual.V12RestoreBuild(book)) throw new InvalidOperationException("无法回滚剑谱");
                h.Hp=hp; h.Intent=intent;
                _learned.Clear(); _learned.UnionWith(learned);
            }
        }
    }

    internal bool Save()
    {
        if (!Clock.CanSave || !Sim.V12TideSafe) return false;
        ObserveBook();
        if (_store == null) { Sim.V12Swords.SetCapacity(Capacity()); Error = ""; return true; }
        var checkpoint = new V12SafeSave(1, Clock.CombatTicks, Clock.RestTicks, Sim.World.ElapsedTime, SaveHero(),
            Sim.World.Manual.V12CaptureBuild(), Growth.Capture(), Sim.V12TideCapture(), _inscriptionApplied, Sim.V12CaptureLanternSustain(),
            Sim.V12ManualReturnProved,Sim.V12ManualSteerProved);
        // The revision belongs to this simulation, not the mutable store view. A rejected
        // write can refresh that view but can never grant ownership to this stale run.
        bool ok = _store.SaveSafe(_id, Clock.CompletedWaves, _saveRevision, JsonSerializer.Serialize(checkpoint), Facts, _witnessBuilds, practiceBooks:_witnessBooks);
        if (ok)
        {
            _saveRevision++;
            Sim.V12Swords.SetCapacity(Capacity());
        }
        Error = ok ? "" : _store.LastError;
        if (!ok && Error.Length == 0) Error = "没有可保存的历练";
        return ok;
    }

    internal bool Finish()
    {
        if (_terminalWritten) return true;
        if (Clock.Phase is not (V12Phase.Victory or V12Phase.Defeat)) return false;
        ObserveBook();
        if (_store == null) { _terminalWritten = true; return true; }
        CaptureWitnessBuilds();
        _terminalWritten = _store.FinishRun(_id, Clock.Phase == V12Phase.Victory, Facts,
            DescribeBook(), EvolutionHint(), expectedRevision: _saveRevision, completedWaves: Clock.CompletedWaves, discoveryBuilds: _witnessBuilds, practiceBooks:_witnessBooks);
        Error = _terminalWritten ? "" : _store.LastError;
        return _terminalWritten;
    }

    private void CaptureWitnessBuilds()
    {
        if (_store == null) return;
        // Players can change their book only after the wave. Capture before opening that
        // edit window, and never relabel a resumed older discovery with a later book.
        string? book=null;
        V12BuildSnapshot? layout=null;
        foreach (string id in V12MetaStore.QualifiedDiscoveries(Facts))
        {
            if (!_seenWitnesses.Add(id)) continue;
            book ??= DescribeBook();
            _witnessBuilds.TryAdd(id,book.Length==0?"未装剑诀":book);
            layout ??= Sim.World.Manual.V12CaptureBuild();
            _witnessBooks.TryAdd(id,layout);
        }
    }

    private void ObserveBook()
    {
        var manual = Sim.World.Manual;
        for (int id = 0; id < InkCards.RewardCount; id++)
            if (manual.RankOf(id) > 0) _learned.Add("card-" + id);
    }

    internal string DescribeBook()
    {
        var manual = Sim.World.Manual;
        return string.Join(" · ", Enumerable.Range(0, InkCards.SlotCount).Select(i =>
            (ActionSlot)i).Select(slot => (slot, text: string.Join(" → ", manual.EquippedCards(slot)
                .Select(id => InkCards.Name(id) + " " + manual.RankOf(id)))))
            .Where(x => x.text.Length > 0).Select(x => V12GrowthService.SlotName(x.slot) + "：" + x.text));
    }

    internal string EvolutionHint()
    {
        return V12MetaStore.PendingEvolutions(Sim.World.Manual);
    }

    private V12HeroSave SaveHero()
    {
        var h = Sim.World.Hero;
        return new(h.Pos.X, h.Pos.Y, h.AimDir.X, h.AimDir.Y, h.Hp, h.MaxHp, h.Intent, h.Level, h.Xp, h.DamageMult, h.RangeMult, h.CooldownMult, h.MoveSpeedMult);
    }

    private static bool ValidHero(V12HeroSave saved) =>
        new[] {saved.X,saved.Y,saved.AimX,saved.AimY,saved.Hp,saved.MaxHp,saved.Intent,saved.Xp,saved.Damage,saved.Range,saved.Recovery,saved.Speed}.All(float.IsFinite) &&
        saved.Level >= 1 && saved.Hp > 0 && saved.Hp <= saved.MaxHp && saved.MaxHp <= 10000 &&
        saved.Intent >= 0 && saved.Intent <= 100 && saved.Xp >= 0 &&
        saved.Xp < V12GrowthRun.CostToNext(saved.Level) && saved.Damage > 0 && saved.Range > 0 &&
        saved.Recovery > 0 && saved.Speed > 0;

    private void RestoreHero(V12HeroSave saved)
    {
        if (!ValidHero(saved)) throw new InvalidOperationException("保存的角色数据越界");
        var h = Sim.World.Hero;
        h.Pos = Sim.World.CameraPos = new Vector2(saved.X, saved.Y);
        h.AimDir = new Vector2(saved.AimX, saved.AimY).Normalized();
        if (h.AimDir == Vector2.Zero) h.AimDir = Vector2.Right;
        h.FacingAngle = h.AimDir.Angle();
        h.Hp = saved.Hp; h.MaxHp = saved.MaxHp; h.Intent = saved.Intent; h.Level = saved.Level;
        h.Xp = saved.Xp; h.XpToNext = V12GrowthRun.CostToNext(saved.Level); h.DamageMult = saved.Damage;
        h.RangeMult = saved.Range; h.CooldownMult = saved.Recovery; h.MoveSpeedMult = saved.Speed;
        h.RibbonA.Reset(h.Pos); h.RibbonB.Reset(h.Pos); h.Ponytail.Reset(h.Pos);
    }
}
