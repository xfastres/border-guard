using System;
using System.Linq;
using Godot;

namespace LingguanInk.NodeGame;

public partial class ArenaGame
{
    // Called only by --arena-smoke, using scratch records and the real scene pools.
    private void CheckArenaRegressions()
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        var vignette = _hud.GetNode<TextureRect>("Vignette").Texture;
        Check(vignette is GradientTexture2D gradient && gradient.Gradient.Sample(0f).A < 0.01f,
            "The HUD must leave the centre of the battlefield transparent");

        StartPilotRun(SwordStyle.Cleaver, 0, 0);
        ClearAllPools();
        var origin = new Vector2(400, 0);
        var lantern = SpawnSingleEnemy(origin, EnemyArchetype.LanternBomber)!;
        var soldier = SpawnSingleEnemy(origin + Vector2.Right * 60f, EnemyArchetype.BladeSoldier)!;
        HandleEnemyAttack(lantern, EnemyAttackKind.BomberDetonate, Vector2.Left, origin, 124f);
        Check(!soldier.Active && _record.Insights.Contains("lantern"), "Lantern exploded outside the court");

        ClearAllPools();
        for (int i = 0; i < OrbPoolSize; i++) SpawnOrb(origin, Vector2.Zero, 1f, false, i == 0);
        _orbs[0].Age = 50f;
        _orbs[1].Age = 40f;
        _orbs[1].Magnetized = true;
        _orbs[2].Age = 30f;
        SpawnOrb(Vector2.Zero, Vector2.Zero, 5f, false, false);
        Check(_orbs[0].IsHeal && _orbs[1].Magnetized && _orbs[2].Value == 6f, "Drop pool evicted or failed to merge XP");
        _orbs[2].GlobalPosition = Vector2.Zero; // Walk onto the merged drop without moving every other test orb.
        UpdateOrbs(1f / 60);
        Check(_xp == 6f, "Merged XP could not be picked up from a full pool");

        StartPilotRun(SwordStyle.Cleaver, 3, 0);
        ClearAllPools();
        SpawnElites();
        var elites = _enemies.Where(e => e.Active && !e.IsMinion).ToArray();
        Check(elites.Length == 2, "Missing second elite");
        KillEnemy(elites[0], false, false, Colors.White);
        Check(!_choosingFusion, "Awarded a keystone before defeating both elites");
        KillEnemy(elites[1], false, false, Colors.White);
        Check(_choosingFusion && _orbs.Where(o => o.Active && !o.IsHeal).Sum(o => o.Value) == 80f,
            "Twin elite reward changed");
        int runs = _record.Runs;
        FinishRun(false);
        FinishRun(true);
        OpenRegularUpgrade();
        Check(_record.Runs == runs + 1 && !_victory && _modal.IsSummaryMode && !_choosingUpgrade && !_choosingFusion,
            "A second terminal event or upgrade overwrote the result");

        StartPilotRun(SwordStyle.Cleaver, 0, 0);
        Check(_enemies[0].EnemyId == 1 && !_finished && !_modal.Visible, "Restart retained the previous run");
        var boss = SpawnSingleEnemy(Vector2.Down * 165f, EnemyArchetype.Boss)!;
        DoSkillE();
        float hp = boss.Hp;
        boss.ApplyHit(100f, Vector2.Zero, 0f, Colors.White, 0f, out _);
        Check(boss.ExposedTimer == 2.5f && Mathf.IsEqualApprox(hp - boss.Hp, 130f), "E exposure changed");

        // Fresh-profile agency: the first two chests must offer real alternatives and an opt-out.
        _record = ArenaRecord.Fresh();
        StartRun(SwordStyle.Cleaver);
        OpenKeystoneChest(false);
        Check(_currentOptions.Count(o => o.Id != "keystone_decline") >= 3 &&
              _currentOptions.Any(o => o.Id == "keystone_decline"),
            "Fresh profile did not receive a meaningful keystone choice");
        string first = _currentOptions.First(o => o.Id != "keystone_decline").Id;
        OnModalOptionPicked(_currentOptions.FindIndex(o => o.Id == first));
        OpenKeystoneChest(true);
        Check(_currentOptions.Count(o => o.Id != "keystone_decline") >= 3 &&
              _currentOptions.All(o => o.Id != first),
            "Second fresh-profile chest forced the remaining keystone");
        float hpBeforeSkip = _player.MaxHp;
        string buildBeforeSkip = _manual.KeystonesSignature();
        OnModalOptionPicked(_currentOptions.FindIndex(o => o.Id == "keystone_decline"));
        Check(_choosingUpgrade && !_choosingFusion && _player.MaxHp == hpBeforeSkip &&
              buildBeforeSkip == _manual.KeystonesSignature(),
            "Declining a keystone applied a trade-off or consumed the reward");

        // Freeze duration is a per-run rule, not a per-hit multiplier leaked by pooled actors.
        StartRun(SwordStyle.Frost);
        _currentOptions.Clear();
        _currentOptions.Add(RunCatalog.KeystoneCards.First(o => o.Id == "ks_steam_lotus"));
        _choicePhase = ChoicePhase.PickKeystone;
        _modal.ShowOptions("test", "test", _currentOptions);
        OnModalOptionPicked(0);
        var frozen = SpawnSingleEnemy(origin, EnemyArchetype.BladeSoldier)!;
        frozen.ApplyFrost(1f);
        Check(Mathf.IsEqualApprox(frozen.FreezeTimer, 1.5f), "Steam Lotus freeze duration is not one half");
        frozen.ApplyFrost(1f);
        Check(Mathf.IsEqualApprox(frozen.FreezeTimer, 1.5f), "Repeated frost compounded the freeze penalty");
        StartRun(SwordStyle.Frost);
        Check(EnemyActor.FreezeDurationMult == 1f, "Freeze modifier leaked into the next run");
        frozen = SpawnSingleEnemy(origin, EnemyArchetype.BladeSoldier)!;
        frozen.ApplyFrost(1f);
        Check(Mathf.IsEqualApprox(frozen.FreezeTimer, 3f), "Normal freeze duration changed");

        // PickKind is a query; spawning belongs to SpawnGroup alone.
        ClearAllPools();
        _tier = 2;
        _elapsed = 30f;
        int activeBeforePick = _enemies.Count(e => e.Active);
        for (int i = 0; i < 500; i++) PickKind();
        Check(_enemies.Count(e => e.Active) == activeBeforePick, "PickKind spawned a hidden extra charger");

        // Boss entrance conversion must not delete progression already earned on the field.
        ClearAllPools();
        _tier = 0;
        _elapsed = BossTime;
        _elite1Spawned = _elite2Spawned = _bloodMoonAnnounced = true;
        _encircleNext = Encirclements.Length;
        var displaced = SpawnSingleEnemy(new Vector2(700, 0), EnemyArchetype.BladeSoldier)!;
        int displacedId = displaced.EnemyId;
        UpdateTimelineSpawning(1f / 60f);
        Check(_enemies.All(e => !e.Active || e.EnemyId != displacedId) &&
              _orbs.Where(o => o.Active && !o.IsHeal).Sum(o => o.Value) >= 1.4f,
            "Boss entrance deleted a minion's XP");

        // Pending levels cannot depend on picking up one more orb after the threshold was crossed.
        StartPilotRun(SwordStyle.Cleaver, 0, 0);
        ClearAllPools();
        _xp = _xpNeed;
        TryOpenPendingLevelUp();
        Check(_level == 2 && _choosingUpgrade, "Pending level-up did not open without another drop");

        void Press(Key key) => _Input(new InputEventKey { PhysicalKeycode = key, Pressed = true });

        // Choice -> pause -> codex -> back must restore exactly the same options.
        var beforePause = _currentOptions.Select(o => o.Id).ToArray();
        Press(Key.Escape);
        Check(_paused && _choicePaused && _modal.IsSummaryMode, "Esc could not pause an upgrade choice");
        Press(Key.G);
        Check(_modal.ShowingCodex, "Codex did not open from a paused choice");
        Press(Key.Escape);
        Press(Key.Escape);
        Check(!_paused && _choosingUpgrade && !_modal.IsSummaryMode &&
              beforePause.SequenceEqual(_currentOptions.Select(o => o.Id)),
            "Pause/codex path lost or replaced the upgrade choices");

        // Destructive pause actions arm once and execute only on the second matching press.
        StartPilotRun(SwordStyle.Cleaver, 0, 0);
        _elapsed = 12f;
        Press(Key.Escape);
        Press(Key.R);
        Check(_runActive && _elapsed == 12f && _confirmAction == PendingRunAction.Restart,
            "R erased a run without confirmation");
        Press(Key.Escape);
        Check(_paused && _runActive && _confirmAction == PendingRunAction.None, "Cancel did not return to pause");
        Press(Key.C);
        Check(_runActive && !_choosingStart && _confirmAction == PendingRunAction.ChangeSword,
            "C erased a run without confirmation");
        Press(Key.C);
        Check(_choosingStart && !_runActive, "Confirmed change-sword action did not run");

        StartPilotRun(SwordStyle.Cleaver, 0, 0);
        Press(Key.Escape);
        Press(Key.X);
        Check(_runActive && _confirmAction == PendingRunAction.Quit, "X requested quit without confirmation");
        Press(Key.Escape);
        Press(Key.Escape);
        Check(!_paused && _runActive && !_modal.Visible, "Pause did not resume after cancelling quit");

        // --- Stage 1 Sword Manual Skeleton Regressions ---

        // 1. Default 1-click install goes straight to advertised slot; Tab switches to manual slot picker;
        //    duplicate upgrades Rank Ⅰ->Ⅱ->Ⅲ in place without duplicating; Rank Ⅲ is filtered out.
        _record = ArenaRecord.Scratch();
        StartPilotRun(SwordStyle.Cleaver, 0, 0);
        _currentOptions.Clear();
        _currentOptions.Add(RunCatalog.ToOption(RunCatalog.Jue("eng_cleave_wave")));
        _choicePhase = ChoicePhase.PickUpgrade;
        _modal.ShowOptions("t", "t", _currentOptions);
        OnModalOptionPicked(0);
        Check(_choicePhase == ChoicePhase.None && _manual.SlotRank(ActionSlot.Primary, "eng_cleave_wave") == 1,
            "Default 1-click pick did not install immediately into recommended Primary slot");

        _currentOptions.Clear();
        _currentOptions.Add(RunCatalog.ToOption(RunCatalog.Jue("eng_fire_sea")));
        _choicePhase = ChoicePhase.PickUpgrade;
        _modal.ShowOptions("t", "t", _currentOptions);
        Press(Key.Tab); // Opt into manual slot picking
        OnModalOptionPicked(0);
        Check(_choicePhase == ChoicePhase.PickSlot && _pendingJueId == "eng_fire_sea", "Tab manual mode did not enter slot picker");
        OnModalOptionPicked((int)ActionSlot.Dash);
        Check(_choicePhase == ChoicePhase.None && _manual.SlotRank(ActionSlot.Dash, "eng_fire_sea") == 1, "Variant did not install into chosen Dash slot");
        _manualSlotPickMode = false;
        for (int rank = 2; rank <= 3; rank++)
        {
            _currentOptions.Clear();
            _currentOptions.Add(RunCatalog.ToOption(RunCatalog.Jue("eng_fire_sea")));
            _choicePhase = ChoicePhase.PickUpgrade;
            OnModalOptionPicked(0);
            Check(_choicePhase == ChoicePhase.None && _manual.SlotRank(ActionSlot.Dash, "eng_fire_sea") == rank &&
                  _manual.AllEquippedJues().Count() == 2, $"Duplicate Variant did not upgrade in place to rank {rank}");
        }
        Check(_manual.IsMaxed("eng_fire_sea"), "Rank 3 Variant was not marked maxed");
        for (int i = 0; i < 12; i++)
        {
            OpenRegularUpgrade();
            Check(_currentOptions.All(o => o.Id != "eng_fire_sea"), "Maxed Variant still appeared in upgrade choices");
            _choicePhase = ChoicePhase.None;
        }

        // 2. Full-slot trade-off (via manual pick onto full Dash): abandon (+35 intent) & replace (evicts old to Bag).
        _intent = 10f;
        _manualSlotPickMode = true;
        _currentOptions.Clear();
        _currentOptions.Add(RunCatalog.ToOption(RunCatalog.Jue("eng_frost_shatter")));
        _choicePhase = ChoicePhase.PickUpgrade;
        OnModalOptionPicked(0);
        OnModalOptionPicked((int)ActionSlot.Dash);
        Check(_choicePhase == ChoicePhase.ResolveFull && _currentOptions.Any(o => o.Id == "replace_0") &&
              _currentOptions.Any(o => o.Id == "store_bag") && _currentOptions.Any(o => o.Id == "abandon_intent"),
            "Full slot did not offer replace/bag/abandon trade-offs");
        OnModalOptionPicked(_currentOptions.FindIndex(o => o.Id == "abandon_intent"));
        Check(_choicePhase == ChoicePhase.None && Mathf.IsEqualApprox(_intent, 45f) && _manual.SlotRank(ActionSlot.Dash, "eng_fire_sea") == 3,
            "Abandoning full-slot Jue did not grant intent or mutated slot");

        _currentOptions.Clear();
        _currentOptions.Add(RunCatalog.ToOption(RunCatalog.Jue("eng_frost_shatter")));
        _choicePhase = ChoicePhase.PickUpgrade;
        OnModalOptionPicked(0);
        OnModalOptionPicked((int)ActionSlot.Dash);
        OnModalOptionPicked(_currentOptions.FindIndex(o => o.Id == "replace_0"));
        Check(_manual.SlotRank(ActionSlot.Dash, "eng_frost_shatter") == 1 && _manual.Bag?.Id == "eng_fire_sea" && _manual.Bag.Rank == 3,
            "Replacing a full slot did not install new Jue and preserve evicted Jue in Bag");

        // 3. Level 4 auto-expands Primary (左键) to 2 grids and opens PickUpgrade directly (single popup!).
        StartPilotRun(SwordStyle.Cleaver, 0, 0);
        ClearAllPools();
        _level = 3;
        _xp = _xpNeed;
        TryOpenPendingLevelUp();
        Check(_level == 4 && _manual.GetSlot(ActionSlot.Primary).Capacity == 2 && _choicePhase == ChoicePhase.PickUpgrade,
            "Level 4 did not auto-expand Primary and open PickUpgrade directly");

        // 4. Pause Manual edit during an active upgrade choice preserves original upgrade options!
        _manual.EquipVariant("eng_fire_sea", ActionSlot.Primary);
        _manual.EquipVariant("detonate_chain", ActionSlot.Primary);
        var savedChoices = _currentOptions.Select(o => o.Id).ToArray();
        Press(Key.Escape);
        Press(Key.B);
        Check(_choicePhase == ChoicePhase.PauseManual, "B in pause did not open PauseManual");
        Press(Key.Key1);
        Press(Key.Key1); // Double-pick Primary swaps Sword Order!
        Check(_manual.GetSlot(ActionSlot.Primary).Variants[0].Id == "detonate_chain" &&
              _manual.GetSlot(ActionSlot.Primary).Variants[1].Id == "eng_fire_sea",
            "PauseManual did not swap left-to-right Sword Order");
        Press(Key.Escape); // Back to Pause menu
        Press(Key.Escape); // Resume PickUpgrade
        Check(!_paused && _choicePhase == ChoicePhase.PickUpgrade && savedChoices.SequenceEqual(_currentOptions.Select(o => o.Id)),
            "PauseManual rearrangement lost or altered the paused upgrade choices");

        // 5. Slot-scoped dispatch: eng_fire_sea in Dash fires on Dash and NOT on Primary finisher.
        StartPilotRun(SwordStyle.Cleaver, 0, 0);
        ClearAllPools();
        _manual.EquipVariant("eng_fire_sea", ActionSlot.Dash);
        for (int i = 0; i < 3; i++) { _lmbCd = 0f; DoPrimaryAttack(); }
        Check(_fires.Count(f => f.Active) == 0, "Dash-slotted Fire Sea fired during Primary attack");
        DoDash(Vector2.Right);
        Check(_fires.Count(f => f.Active) == 1, "Dash-slotted Fire Sea did not spawn a fire pool on Dash");

        // 6. Sword Order (left-to-right) changes combat outcome: [Fire -> Detonate] vs [Detonate -> Fire] in Primary!
        StartPilotRun(SwordStyle.Cleaver, 0, 0);
        ClearAllPools();
        _manual.ExpandSlot(ActionSlot.Primary);
        _manual.EquipVariant("eng_fire_sea", ActionSlot.Primary);
        _manual.EquipVariant("detonate_chain", ActionSlot.Primary);
        for (int i = 0; i < 3; i++) { _lmbCd = 0f; DoPrimaryAttack(); }
        Check(_fires.Count(f => f.Active) == 0, "Sword Order [Fire -> Detonate] failed to detonate newly spawned pool");

        ClearAllPools();
        _manual.SwapOrderInSlot(ActionSlot.Primary); // Now [Detonate -> Fire]
        for (int i = 0; i < 3; i++) { _lmbCd = 0f; DoPrimaryAttack(); }
        Check(_fires.Count(f => f.Active) == 1, "Sword Order [Detonate -> Fire] failed to leave a fresh fire pool");

        _record = ArenaRecord.Scratch();
        GD.Print("ARENA REGRESSION PASS vignette lantern orb-conservation elites summary restart exposure fresh-profile-agency freeze-reset pure-pick boss-xp pending-level pause-confirm choice-restore manual-equip-rank manual-full-tradeoff manual-level4-expand manual-pause-reorder manual-slot-dispatch manual-sword-order");
    }
}
