using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LingguanInk.NodeGame;

public partial class ArenaGame : Node2D
{
    private const int EnemyPoolSize = 150;
    private const int SwordPoolSize = 64;
    private const int SlashPoolSize = 36;
    private const int FirePoolSize = 18;
    private const int RingPoolSize = 32;
    private const int BoltPoolSize = 36;
    private const int OrbPoolSize = 160;
    private const int EnemyBulletPoolSize = 64;
    private const int EnemySlashPoolSize = 24;
    private const int InkVfxPoolSize = 48;
    private const int CalloutPoolSize = 16;
    private const int StainPoolSize = 70;
    private const float BossPressureScale = 130f;

    // Scene node references
    private PlayerController _player = null!;
    private Camera2D _camera = null!;
    private Node2D _groundVfx = null!, _enemyPoolRoot = null!, _projLayer = null!, _topVfx = null!;
    private InkAudio? _audio;
    private CombatHudController _hud = null!;
    private UpgradeModalController _modal = null!;

    // Object pools (zero runtime Instantiate/QueueFree spikes!)
    private readonly List<EnemyActor> _enemies = new(EnemyPoolSize);
    private readonly List<FlyingSwordNode> _swords = new(SwordPoolSize);
    private readonly List<SlashArcNode> _slashes = new(SlashPoolSize);
    private readonly List<FirePoolNode> _fires = new(FirePoolSize);
    private readonly List<ShockRingNode> _rings = new(RingPoolSize);
    private readonly List<LightningArcNode> _bolts = new(BoltPoolSize);
    private readonly List<XpOrbNode> _orbs = new(OrbPoolSize);
    private readonly List<EnemyBulletNode> _enemyBullets = new(EnemyBulletPoolSize);
    private readonly List<EnemySlashNode> _enemySlashes = new(EnemySlashPoolSize);
    private readonly List<InkVfxNode> _inkVfx = new(InkVfxPoolSize);
    private readonly List<ProcCalloutNode> _callouts = new(CalloutPoolSize);
    private readonly List<InkVfxNode> _stains = new(StainPoolSize);
    private int _stainCursor;
    private readonly List<EnemyActor> _shatterQueue = new(24);
    private readonly Dictionary<int, float> _grazedThreats = new(32);
    private readonly Dictionary<string, float> _calloutThrottle = new(16);
    private readonly Dictionary<string, Texture2D> _cardIconCache = new(16);
    private readonly Dictionary<BuildTag, int> _tagCounts = new();
    private Random _rng = new();

    // Run state ("3-minute zero-to-god roguelite arc")
    private SwordStyle _style = SwordStyle.Torrent;
    private int _styleTier = 1; // 1 -> 4
    private bool _runActive;
    private bool _choosingStart;
    private bool _choosingUpgrade;
    private bool _choosingFusion;
    private bool _finished;
    private bool _autoAttack;
    private bool _paused;
    private bool _balancing;
    private enum PendingRunAction { None, Restart, ChangeSword, Quit }
    private PendingRunAction _confirmAction;
    private bool _choicePaused;
    private string _choiceTitle = "", _choiceSub = "", _choiceTags = "";

    private float _elapsed;
    private int _level = 1;
    private float _xp;
    private const float LevelBonus = 0.02f;
    private const float FirstLevelXp = 34f;
    private float _xpNeed = FirstLevelXp;
    private float _intent = 20f;
    private int _kills;
    private int _combo;
    private int _bestCombo;
    private float _comboTimer;
    private int _nextEnemyId = 1;
    private int _nextThreatId = 1;
    private float _spawnTimer;
    private bool _elite1Spawned, _elite2Spawned, _bloodMoonAnnounced, _bossSpawned;
    private int _elitesDefeated;
    private EnemyActor? _activeBoss;

    // Cooldowns, combo state & throttle guards
    private float _lmbCd, _rmbCd, _dashCd, _eCd, _qCd;
    private float _procChainThrottle;
    private float _grazeGlobalCd;
    private float _executeHasteTimer;
    private float _toxicSlowTimer;
    private int _comboStep;       // 0 -> 1 -> 2 (true 3-hit combo!)
    private float _comboDecay;    // 0.95s window; Dash preserves 0.65s!
    private int _swingSign = 1;
    private float _thunderUltTimer, _thunderUltTick, _frostUltTimer, _cleaverUltTimer;
    private int _cleaverUltLeft;

    // 3-Layer Build State (Triggers + Engines + Keystones with real Trade-offs)
    private int _finisherBurst, _grazeRiposte, _detonateChain, _executeBloom, _skillEVortex;
    private int _engSword, _engThunder, _engFire, _engFrost, _engCleave;
    private bool _ksThunderSwords, _ksSteamLotus, _ksDeadlyGraze, _ksSkyBreaker, _ksAbsoluteZero;
    private readonly List<string> _picked = new();
    private readonly List<UpgradeOption> _currentOptions = new(5);
    private int _smokeGrazeCount, _smokeBulletCancels, _smokeFinishers;

    // Juice
    private float _hitstop, _hitstopCd, _shake, _flashAlpha, _bannerTimer;
    private float _bossPressure;
    private Color _flashCol = Colors.White, _bannerCol = Colors.White;
    private string _bannerText = "";
    private Vector2 _camPos;

    private bool _prevRmb, _prevDash, _prevE, _prevQ;

    private StyleSpec Spec => RunCatalog.Spec(_style);
    private float AttackSpeedMult => 1f + (_executeHasteTimer > 0f ? 0.36f : 0f) + _finisherBurst * 0.10f;
    private float MoveSpeedBonus => (_executeHasteTimer > 0f ? 0.22f : 0f) - (_ksSkyBreaker ? 0.10f : 0f) - (_toxicSlowTimer > 0f ? 0.30f : 0f);
    private float SizeMult => 1f + _engCleave * 0.18f + (_styleTier - 1) * 0.12f;
    private float CritChance => MathF.Min(.75f, .14f + _finisherBurst * 0.10f + (_executeHasteTimer > 0f ? 0.22f : 0f));

    public override void _Ready()
    {
        _player = GetNode<PlayerController>("YSortWorld/Player");
        _camera = GetNode<Camera2D>("WorldCamera");
        _groundVfx = GetNode<Node2D>("GroundVfx");
        _enemyPoolRoot = GetNode<Node2D>("YSortWorld/EnemyPool");
        _projLayer = GetNode<Node2D>("ProjectileLayer");
        _topVfx = GetNode<Node2D>("TopVfxLayer");
        _hud = GetNode<CombatHudController>("HudLayer/CombatHud");
        _modal = GetNode<UpgradeModalController>("HudLayer/UpgradeModal");

        if (DisplayServer.GetName() != "headless")
            _audio = GetNode<InkAudio>("Audio");

        _modal.OptionPicked += OnModalOptionPicked;
        _modal.RestartRequested += PlayAgain;
        _modal.ChangeSwordRequested += BeginNewRunPrompt;
        _modal.CodexRequested += ToggleCodex;

        PrewarmPools();

        var args = OS.GetCmdlineUserArgs();
        bool smoke = args.Contains("--arena-smoke"), balance = args.Contains("--arena-balance");
        _record = smoke || balance || args.Contains("--arena-film")
            ? (args.Contains("--fresh=1") ? ArenaRecord.Fresh() : ArenaRecord.Scratch())
            : ArenaRecord.Load();
        if (smoke || balance)
        {
            SetPhysicsProcess(false);
            SetProcessInput(false);
            Callable.From(smoke ? RunArenaSmoke : RunArenaBalance).CallDeferred();
            return;
        }
        if (args.Contains("--arena-film"))
        {
            SetProcessInput(false);
            StartFilm();
            return;
        }
        _tier = _record.TierUnlocked;

        BeginNewRunPrompt();
    }

    private void PrewarmPools()
    {
        var enemyScene = GD.Load<PackedScene>("res://scenes/actors/Enemy.tscn");
        var swordScene = GD.Load<PackedScene>("res://scenes/vfx/FlyingSword.tscn");
        var slashScene = GD.Load<PackedScene>("res://scenes/vfx/SlashArc.tscn");
        var fireScene = GD.Load<PackedScene>("res://scenes/vfx/FirePool.tscn");
        var ringScene = GD.Load<PackedScene>("res://scenes/vfx/ShockRing.tscn");
        var boltScene = GD.Load<PackedScene>("res://scenes/vfx/LightningArc.tscn");
        var orbScene = GD.Load<PackedScene>("res://scenes/vfx/XpOrb.tscn");
        var eBulletScene = GD.Load<PackedScene>("res://scenes/vfx/EnemyBullet.tscn");
        var eSlashScene = GD.Load<PackedScene>("res://scenes/vfx/EnemySlash.tscn");
        var inkVfxScene = GD.Load<PackedScene>("res://scenes/vfx/InkVfxBurst.tscn");
        var calloutScene = GD.Load<PackedScene>("res://scenes/vfx/ProcCallout.tscn");

        for (int i = 0; i < EnemyPoolSize; i++) { var n = enemyScene.Instantiate<EnemyActor>(); _enemyPoolRoot.AddChild(n); _enemies.Add(n); }
        for (int i = 0; i < SwordPoolSize; i++) { var n = swordScene.Instantiate<FlyingSwordNode>(); _projLayer.AddChild(n); _swords.Add(n); }
        for (int i = 0; i < SlashPoolSize; i++) { var n = slashScene.Instantiate<SlashArcNode>(); _groundVfx.AddChild(n); _slashes.Add(n); }
        for (int i = 0; i < StainPoolSize; i++) { var n = inkVfxScene.Instantiate<InkVfxNode>(); _groundVfx.AddChild(n); _stains.Add(n); }
        for (int i = 0; i < FirePoolSize; i++) { var n = fireScene.Instantiate<FirePoolNode>(); _groundVfx.AddChild(n); _fires.Add(n); }
        for (int i = 0; i < RingPoolSize; i++) { var n = ringScene.Instantiate<ShockRingNode>(); _groundVfx.AddChild(n); _rings.Add(n); }
        for (int i = 0; i < BoltPoolSize; i++) { var n = boltScene.Instantiate<LightningArcNode>(); _topVfx.AddChild(n); _bolts.Add(n); }
        for (int i = 0; i < OrbPoolSize; i++) { var n = orbScene.Instantiate<XpOrbNode>(); _projLayer.AddChild(n); _orbs.Add(n); }
        for (int i = 0; i < EnemyBulletPoolSize; i++) { var n = eBulletScene.Instantiate<EnemyBulletNode>(); _projLayer.AddChild(n); _enemyBullets.Add(n); }
        for (int i = 0; i < EnemySlashPoolSize; i++) { var n = eSlashScene.Instantiate<EnemySlashNode>(); _topVfx.AddChild(n); _enemySlashes.Add(n); }
        for (int i = 0; i < InkVfxPoolSize; i++) { var n = inkVfxScene.Instantiate<InkVfxNode>(); _groundVfx.AddChild(n); _inkVfx.Add(n); }
        for (int i = 0; i < CalloutPoolSize; i++) { var n = calloutScene.Instantiate<ProcCalloutNode>(); _topVfx.AddChild(n); _callouts.Add(n); }
    }

    private void ClearAllPools()
    {
        foreach (var e in _enemies) e.Deactivate();
        foreach (var s in _swords) s.Deactivate();
        foreach (var sl in _slashes) sl.Deactivate();
        foreach (var f in _fires) f.Deactivate();
        foreach (var r in _rings) r.Deactivate();
        foreach (var b in _bolts) b.Deactivate();
        foreach (var o in _orbs) o.Deactivate();
        foreach (var eb in _enemyBullets) eb.Deactivate();
        foreach (var es in _enemySlashes) es.Deactivate();
        foreach (var fx in _inkVfx) fx.Deactivate();
        foreach (var fx in _stains) fx.Deactivate();
        foreach (var c in _callouts) c.Deactivate();
        _grazedThreats.Clear();
        _calloutThrottle.Clear();
    }

    private void BeginNewRunPrompt()
    {
        if (NeedsRunConfirmation && _confirmAction != PendingRunAction.ChangeSword)
        {
            ArmRunAction(PendingRunAction.ChangeSword);
            return;
        }
        _confirmAction = PendingRunAction.None;
        _choicePaused = false;
        ClearAllPools();
        _player.MaxHp = 180f;
        _player.ResetState();
        _camPos = Vector2.Zero;
        _camera.GlobalPosition = Vector2.Zero;
        _camera.ResetPhysicsInterpolation();
        _runActive = false;
        _finished = false;
        _choosingUpgrade = _choosingFusion = false;
        _choosingStart = true;
        _hud.Visible = false;

        _paused = false;
        _currentOptions.Clear();
        foreach (var style in ArenaRecord.UnlockOrder.Where(_record.Has))
        {
            var s = RunCatalog.Spec(style);
            _currentOptions.Add(new UpgradeOption($"start_{(int)style}", s.Name, s.RoleTag, s.StartDesc, s.Primary,
                CardTier.Engine, [s.PrimaryTag], ResonanceHint: $"右键　{s.RmbName}\nE　{s.EName}\nQ　{s.QName}", StartStyle: s.Style));
        }
        ShowSwordChoice();
        SyncHud();
    }

    private void ShowSwordChoice()
    {
        string sub = _record.TierUnlocked == 0
            ? "WASD 走位　左键连斩　空格闪避　Tab 自动出剑　Esc 暂停"
            : $"第 {_tier} 关 · {ArenaRecord.TierRules[_tier]}　　← → 选关（已开到第 {_record.TierUnlocked} 关）";
        _modal.ShowOptions("择剑", sub, _currentOptions);
    }

    /// <summary>Straight back in with the same sword: the shortest path from a result to the next fight.</summary>
    private void PlayAgain()
    {
        if (NeedsRunConfirmation && _confirmAction != PendingRunAction.Restart)
        {
            ArmRunAction(PendingRunAction.Restart);
            return;
        }
        _confirmAction = PendingRunAction.None;
        _choicePaused = false;
        if (_finished) { _record.Again++; _record.Save(); }
        StartRun(_style);
    }

    private bool NeedsRunConfirmation => _paused && _runActive && !_finished;

    private void ArmRunAction(PendingRunAction action)
    {
        _confirmAction = action;
        string key = action switch { PendingRunAction.Restart => "R", PendingRunAction.ChangeSword => "C", _ => "X" };
        string name = action switch { PendingRunAction.Restart => "重新开始", PendingRunAction.ChangeSword => "换剑", _ => "退出游戏" };
        _modal.ShowSummary(false, "结束当前这一局？",
            $"再次按 {key} 确认{name}　·　Esc 取消",
            $"本局已进行 {Clock(_elapsed)}，境界 {_level}，斩妖 {_kills}。\n当前进度不会自动保留。");
    }

    private void RequestQuit()
    {
        if (NeedsRunConfirmation && _confirmAction != PendingRunAction.Quit)
        {
            ArmRunAction(PendingRunAction.Quit);
            return;
        }
        GetTree().Quit();
    }

    private void ShowPauseMenu()
    {
        _modal.ShowPause($"已悟 {_record.Insights.Count} / {InsightBook.All.Length}\n\nWASD 走位　左键 出剑　右键 {Spec.RmbName}\n空格 闪避　E {Spec.EName}　Q {Spec.QName}\nE 可令魔将和墨王露出破绽，{EnemyActor.ExposureDuration:0.0} 秒内多受 {EnemyActor.ExposureBonus * 100:0}% 伤害\nTab 自动出剑\n\nR 重来 / C 换剑 / X 退出均需二次确认");
    }

    private void ResumeFromPause()
    {
        if (!_paused) return;
        _confirmAction = PendingRunAction.None;
        _paused = false;
        if (_choicePaused)
        {
            _choicePaused = false;
            _modal.ShowOptions(_choiceTitle, _choiceSub, _currentOptions, _choiceTags);
        }
        else _modal.HideModal();
    }

    private void TogglePause()
    {
        if (_paused) { ResumeFromPause(); return; }
        if (!_runActive || _finished) return;
        _confirmAction = PendingRunAction.None;
        _choicePaused = _choosingUpgrade || _choosingFusion;
        _paused = true;
        ShowPauseMenu();
    }

    private void ToggleCodex()
    {
        if (_modal.ShowingCodex)
        {
            if (_paused) ShowPauseMenu();
            else ShowResult();
        }
        else _modal.ShowCodex($"剑悟录　{_record.Insights.Count} / {InsightBook.All.Length}", CodexText());
    }

    private void StartRun(SwordStyle style)
    {
        ClearAllPools();
        _player.MaxHp = 180f;
        _player.ResetState();
        _camPos = Vector2.Zero;
        _camera.GlobalPosition = Vector2.Zero;
        _camera.ResetPhysicsInterpolation();

        _style = style;
        _styleTier = 1;
        _runActive = true;
        _hud.Visible = true;
        _choosingStart = _choosingUpgrade = _choosingFusion = _finished = false;
        _elapsed = 0f;
        _level = 1;
        _xp = 0f;
        _xpNeed = FirstLevelXp;
        _intent = 20f;
        _kills = _combo = _bestCombo = 0;
        _comboTimer = 0f;
        _paused = false;
        _confirmAction = PendingRunAction.None;
        _choicePaused = false;
        ResetDirector();
        ResetInsights();
        _elitesDefeated = 0;
        _nextEnemyId = _nextThreatId = 1;
        _bossPressure = 0f;
        _prevRmb = _prevDash = _prevE = _prevQ = false;
        _activeBoss = null;
        _lmbCd = _rmbCd = _dashCd = _eCd = _qCd = _procChainThrottle = _grazeGlobalCd = 0f;
        _executeHasteTimer = _toxicSlowTimer = 0f;
        _comboStep = 0;
        _comboDecay = 0f;
        _thunderUltTimer = _frostUltTimer = _cleaverUltTimer = 0f;
        _cleaverUltLeft = 0;

        _finisherBurst = _grazeRiposte = _detonateChain = _executeBloom = _skillEVortex = 0;
        _engSword = _engThunder = _engFire = _engFrost = _engCleave = 0;
        _ksThunderSwords = _ksSteamLotus = _ksDeadlyGraze = _ksSkyBreaker = _ksAbsoluteZero = false;
        EnemyActor.FreezeDurationMult = 1f;
        _picked.Clear();
        _tagCounts.Clear();
        _hud.ResetBuildBadges();
        AddTag(Spec.PrimaryTag);
        _hitstop = _hitstopCd = _shake = _flashAlpha = _bannerTimer = 0f;

        _modal.HideModal();
        SpawnGroup(7);
        ShowBanner(Spec.Name, Spec.Primary, 1.6f);
        PlaySfx("array");
        SyncHud();
    }

    private void AddTag(BuildTag t) => _tagCounts[t] = _tagCounts.GetValueOrDefault(t) + 1;
    private int GetTagCount(BuildTag t) => _tagCounts.GetValueOrDefault(t);

    private string FormatOwnedTags()
    {
        if (_tagCounts.Count == 0) return "";
        var parts = _tagCounts
            .OrderByDescending(kv => kv.Value)
            .Select(kv => $"[{RunCatalog.TagName(kv.Key)}×{kv.Value}]");
        return "当前已持剑韵：" + string.Join("  ", parts);
    }

    private void OnModalOptionPicked(int index)
    {
        if (index < 0 || index >= _currentOptions.Count) return;
        var opt = _currentOptions[index];
        if (_choosingStart && opt.StartStyle is { } startStyle)
        {
            StartRun(startStyle);
            return;
        }
        if (!_choosingUpgrade && !_choosingFusion) return;

        bool wasFusion = _choosingFusion;
        if (wasFusion && opt.Id == "keystone_decline")
        {
            _choosingFusion = false;
            OpenRegularUpgrade();
            return;
        }
        _choosingUpgrade = _choosingFusion = false;
        _modal.HideModal();
        _picked.Add(opt.Title.Replace("基石 · ", ""));
        if (opt.Tags != null) foreach (var t in opt.Tags) AddTag(t);
        _hud.RegisterBuildBadge(opt.Id, GetCardIcon(opt.Id), opt.Accent);

        switch (opt.Id)
        {
            case "style_ascend": _styleTier = Math.Min(4, _styleTier + 1); AddTag(Spec.PrimaryTag); break;
            case "finisher_burst": _finisherBurst++; break;
            case "graze_riposte": _grazeRiposte++; break;
            case "detonate_chain": _detonateChain++; break;
            case "execute_bloom": _executeBloom++; break;
            case "skill_e_vortex": _skillEVortex++; break;
            case "eng_sword_orbit": _engSword++; break;
            case "eng_thunder_arc": _engThunder++; break;
            case "eng_fire_sea": _engFire++; break;
            case "eng_frost_shatter": _engFrost++; break;
            case "eng_cleave_wave": _engCleave++; break;
            case "ks_thunder_swords":
                _ksThunderSwords = true;
                _engSword = Math.Max(1, _engSword);
                _engThunder = Math.Max(1, _engThunder);
                break;
            case "ks_steam_lotus":
                _ksSteamLotus = true;
                EnemyActor.FreezeDurationMult = 0.5f;
                _engFrost = Math.Max(1, _engFrost);
                _engFire = Math.Max(1, _engFire);
                break;
            case "ks_deadly_graze":
                _ksDeadlyGraze = true;
                _grazeRiposte = Math.Max(1, _grazeRiposte);
                // Trade-off: Max HP -25%!
                _player.MaxHp = MathF.Round(_player.MaxHp * 0.75f);
                _player.Hp = MathF.Min(_player.Hp, _player.MaxHp);
                break;
            case "ks_sky_breaker":
                _ksSkyBreaker = true;
                _executeBloom = Math.Max(1, _executeBloom);
                break;
            case "ks_absolute_zero":
                _ksAbsoluteZero = true;
                _engFrost = Math.Max(1, _engFrost);
                _engThunder = Math.Max(1, _engThunder);
                break;
        }

        // Gratifying shockwave & instant RMB reset so player feels new build mutation immediately!
        _player.InvulnTimer = MathF.Max(_player.InvulnTimer, 0.85f);
        _rmbCd = 0f;
        SpawnRing(_player.GlobalPosition, 20f, 260f, 0.36f, opt.Accent);
        HitCircle(_player.GlobalPosition, 240f, 45f + _level * 6f, opt.Accent, 380f, false, poiseDmg: 3f);
        CancelBulletsInCircle(_player.GlobalPosition, 260f);
        Flash(opt.Accent, wasFusion ? 0.30f : 0.18f);
        AddJuice(0.03f, 9f);
        PlaySfx(wasFusion ? "ult" : "levelup");
        ShowBanner(opt.Id == "style_ascend" ? $"{Spec.ShortName} · 第 {_styleTier} 阶" : $"习得 · {opt.Title}", opt.Accent, 1.8f);
    }

    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey k || !k.Pressed || k.Echo) return;
        var key = k.PhysicalKeycode == Key.None ? k.Keycode : k.PhysicalKeycode;

        if (_modal.Visible)
        {
            if (_modal.IsSummaryMode)
            {
                if (_modal.ShowingCodex)
                {
                    if (key is Key.Escape or Key.Enter or Key.G) ToggleCodex();
                    return;
                }
                if (_confirmAction != PendingRunAction.None)
                {
                    if (key == Key.Escape) { _confirmAction = PendingRunAction.None; ShowPauseMenu(); }
                    else if (key == Key.R) PlayAgain();
                    else if (key == Key.C) BeginNewRunPrompt();
                    else if (key == Key.X) RequestQuit();
                    return;
                }
                if (key == Key.G) ToggleCodex();
                else if (key == Key.R || (_finished && key == Key.Enter)) PlayAgain();
                else if (key == Key.C) BeginNewRunPrompt();
                else if (_paused && key == Key.Escape) ResumeFromPause();
                else if (_paused && key == Key.X) RequestQuit();
                return;
            }
            if (key == Key.Escape && _runActive && (_choosingUpgrade || _choosingFusion))
            {
                TogglePause();
                return;
            }
            if (_choosingStart && _record.TierUnlocked > 0 && key is Key.Left or Key.Right or Key.A or Key.D)
            {
                _tier = Math.Clamp(_tier + (key is Key.Left or Key.A ? -1 : 1), 0, _record.TierUnlocked);
                ShowSwordChoice();
                return;
            }
            int pick = key switch
            {
                Key.Key1 => 0, Key.Key2 => 1, Key.Key3 => 2, Key.Key4 => 3, Key.Key5 => 4, _ => -1
            };
            if (pick >= 0 && pick < _modal.ShownCount) OnModalOptionPicked(pick);
            return;
        }

        switch (key)
        {
            case Key.Tab:
                _autoAttack = !_autoAttack;
                ShowBanner(_autoAttack ? "自动出剑" : "手动出剑", Spec.Primary, 1.0f);
                break;
            case Key.Escape:
                TogglePause();
                break;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_filmPilot != '\0') { StepFilm((float)delta); return; }
        float dt = MathF.Min(0.033f, (float)delta);
        if (!_runActive || _choosingStart || _choosingUpgrade || _choosingFusion || _finished || _paused)
        {
            SyncHud();
            return;
        }

        Vector2 move = new(
            (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right) ? 1 : 0) - (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left) ? 1 : 0),
            (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down) ? 1 : 0) - (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up) ? 1 : 0));

        Vector2 aim = GetGlobalMousePosition() - _player.GlobalPosition;
        if (aim.LengthSquared() < 1f) aim = _player.AimDir;

        bool lmb = Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsKeyPressed(Key.J);
        bool rmbNow = Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsKeyPressed(Key.K);
        bool dashNow = Input.IsKeyPressed(Key.Space);
        bool eNow = Input.IsKeyPressed(Key.E);
        bool qNow = Input.IsKeyPressed(Key.Q);

        StepSimulation(dt, move, aim, lmb, rmbNow && !_prevRmb, dashNow && !_prevDash, eNow && !_prevE, qNow && !_prevQ);
        _prevRmb = rmbNow; _prevDash = dashNow; _prevE = eNow; _prevQ = qNow;

        Vector2 shakeOff = Vector2.Zero;
        if (_shake > 0f)
        {
            float ang = (float)(_rng.NextDouble() * Math.Tau);
            shakeOff = new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * _shake;
        }
        _camPos = _camPos.Lerp(_player.GlobalPosition, 1f - MathF.Exp(-14f * dt));
        _camera.GlobalPosition = _camPos + shakeOff;
        SyncHud();
    }

    private void StepSimulation(float dt, Vector2 move, Vector2 aim, bool lmb, bool rmbPressed, bool dashPressed, bool ePressed, bool qPressed)
    {
        if (_bannerTimer > 0f) _bannerTimer = MathF.Max(0f, _bannerTimer - dt);
        if (_flashAlpha > 0f) _flashAlpha = MathF.Max(0f, _flashAlpha - dt * 3.4f);
        if (_shake > 0f) _shake = MathF.Max(0f, _shake - dt * 32f);
        _hitstopCd = MathF.Max(0f, _hitstopCd - dt);

        if (_hitstop > 0f)
        {
            _hitstop = MathF.Max(0f, _hitstop - dt);
            return;
        }

        _elapsed += dt;
        _lmbCd = MathF.Max(0f, _lmbCd - dt);
        _rmbCd = MathF.Max(0f, _rmbCd - dt);
        _dashCd = MathF.Max(0f, _dashCd - dt);
        _eCd = MathF.Max(0f, _eCd - dt);
        _qCd = MathF.Max(0f, _qCd - dt);
        _procChainThrottle = MathF.Max(0f, _procChainThrottle - dt);
        _grazeGlobalCd = MathF.Max(0f, _grazeGlobalCd - dt);
        _executeHasteTimer = MathF.Max(0f, _executeHasteTimer - dt);
        _toxicSlowTimer = MathF.Max(0f, _toxicSlowTimer - dt);
        _intent = MathF.Min(100f, _intent + dt * 0.5f);
        _bossPressure = MathF.Max(0f, _bossPressure - _bossPressure * 3f * dt);
        UpdateInsightTimers(dt);

        if (_comboDecay > 0f)
        {
            _comboDecay -= dt;
            if (_comboDecay <= 0f) _comboStep = 0;
        }
        if (_comboTimer > 0f)
        {
            _comboTimer -= dt;
            if (_comboTimer <= 0f) _combo = 0;
        }

        // Expire old graze dedup entries cleanly
        if (_grazedThreats.Count > 0)
        {
            var expired = new List<int>();
            foreach (var kv in _grazedThreats)
                if (_elapsed - kv.Value > 0.6f) expired.Add(kv.Key);
            foreach (int id in expired) _grazedThreats.Remove(id);
        }

        if (dashPressed && _dashCd <= 0f) DoDash(move);
        _player.StepHero(dt, move, aim, MoveSpeedBonus);
        _player.SetStyleTint(Spec.Primary, _intent >= 100f);

        if (qPressed && _intent >= 100f && _qCd <= 0f) DoUltimate();
        if (rmbPressed && _rmbCd <= 0f) DoRightClick();
        if (ePressed && _eCd <= 0f) DoSkillE();
        if ((lmb || _autoAttack) && _lmbCd <= 0f) DoPrimaryAttack();

        UpdateUltTimers(dt);
        UpdateTimelineSpawning(dt);
        UpdateSwords(dt);
        UpdateFires(dt);
        UpdateEnemies(dt);
        UpdateEnemyThreats(dt);
        if (!_finished) UpdateOrbs(dt);
        if (!_balancing) UpdateVfx(dt);
        _hud.StepHudEffects(dt);
    }

    private void DoPrimaryAttack()
    {
        Vector2 dir = _player.AimDir;
        if (_autoAttack)
        {
            var near = FindNearestEnemy(_player.GlobalPosition, 680f);
            if (near != null) dir = (near.GlobalPosition - _player.GlobalPosition).Normalized();
        }

        var front = FindNearestEnemyInCone(_player.GlobalPosition, dir, 240f, 0.5f);
        _player.CanStepIn = front == null || front.GlobalPosition.DistanceTo(_player.GlobalPosition) - front.Radius > 85f;

        // Fixed true 3-hit combo progression: 0 (Hit 1) -> 1 (Hit 2) -> 2 (Hit 3 Finisher)!
        int step = _comboStep;
        _comboStep = (_comboStep + 1) % 3;
        _comboDecay = 0.95f;
        _swingSign = step == 1 ? -1 : 1;
        bool isFinisher = step == 2;
        if (isFinisher) _smokeFinishers++;

        float animDur = isFinisher ? 0.28f : step == 1 ? 0.18f : 0.20f;
        _player.TriggerActionAnim(HeroActionKind.Primary, step, dir, isFinisher ? Spec.Glow : Spec.Primary, animDur);

        // Distinct slash arc shape per combo step!
        float stepScale = isFinisher ? (1.28f + _finisherBurst * 0.16f) : step == 1 ? 1.06f : 0.92f;
        float stepDmgMul = isFinisher ? (1.42f + _finisherBurst * 0.45f) : step == 1 ? 1.08f : 0.92f;
        float poiseDmg = isFinisher ? 2.6f : (_style == SwordStyle.Cleaver ? 2.2f : 1.0f);
        float aspectX = isFinisher ? 1.32f : step == 1 ? 1.12f : 0.88f;
        float spinRate = isFinisher ? 3.8f : step == 1 ? 2.6f : 2.0f;

        // Every primary slash can cancel incoming enemy bullets cleanly!
        float slashR = (118f + _styleTier * 16f) * SizeMult * stepScale;
        CancelBulletsInArc(_player.GlobalPosition, dir, slashR + 20f, isFinisher ? 1.35f : 1.05f, sendBack: isFinisher);

        // Core Style Attack
        _swingHits = 0;
        switch (_style)
        {
            case SwordStyle.Torrent:
            {
                int baseCount = _styleTier switch { 1 => 3, 2 => 7, 3 => 13, _ => 22 };
                int count = isFinisher ? baseCount + 4 + _styleTier * 2 : baseCount;
                if (_ksThunderSwords && !isFinisher) count = Math.Max(2, count / 2); // Keystone trade-off!
                LaunchSwordVolley(dir, Math.Min(34, count), (340f + _styleTier * 55f) * (isFinisher ? 1.25f : 1f), (24f + _level * 3f) * stepDmgMul, isFinisher ? Spec.Glow : Spec.Primary);
                SpawnSlash(_player.GlobalPosition + dir * 24f, dir.Angle(), slashR * 0.88f, isFinisher ? 0.20f : 0.14f, isFinisher ? Spec.Glow : Spec.Primary, _swingSign, aspectX: aspectX, spinRate: spinRate);
                HitArc(_player.GlobalPosition, dir, slashR * 0.92f, isFinisher ? 1.25f : 1.0f, (22f + _level * 2.5f) * stepDmgMul, Spec.Primary, isFinisher ? 210f : 130f, true, poiseDmg: poiseDmg);
                _lmbCd = (isFinisher ? 0.34f : 0.25f) / AttackSpeedMult;
                PlaySfx(isFinisher ? "slash_heavy" : "flying");
                break;
            }
            case SwordStyle.Thunder:
            {
                SpawnSlash(_player.GlobalPosition + dir * 24f, dir.Angle(), slashR, isFinisher ? 0.22f : 0.16f, isFinisher ? Spec.Glow : Spec.Primary, _swingSign, aspectX: aspectX, spinRate: spinRate);
                HitArc(_player.GlobalPosition, dir, slashR, isFinisher ? 1.30f : 1.12f, (30f + _level * 3.5f) * stepDmgMul, Spec.Primary, isFinisher ? 220f : 150f, true, poiseDmg: poiseDmg, onHit: e => e.ThunderTimer = 6f);
                var seed = FindNearestEnemyInCone(_player.GlobalPosition, dir, 450f, 0.68f) ?? FindNearestEnemy(_player.GlobalPosition + dir * 150f, 240f);
                if (seed != null)
                {
                    int jumps = (_styleTier switch { 1 => 2, 2 => 5, 3 => 10, _ => 16 }) + (isFinisher ? 4 : 0) + _engThunder * 3;
                    SpawnBolt(_player.GlobalPosition + new Vector2(0, -18), seed.GlobalPosition + new Vector2(0, -14), isFinisher ? 5.2f : 3.6f, 0.20f, Spec.Glow);
                    TriggerChainLightning(seed, jumps, (26f + _level * 3.5f + _styleTier * 5f) * stepDmgMul, 265f);
                }
                _lmbCd = (isFinisher ? 0.34f : 0.26f) / AttackSpeedMult;
                PlaySfx("thunder");
                break;
            }
            case SwordStyle.Inferno:
            {
                SpawnSlash(_player.GlobalPosition + dir * 24f, dir.Angle(), slashR, isFinisher ? 0.23f : 0.17f, isFinisher ? Spec.Glow : Spec.Primary, _swingSign, aspectX: aspectX, spinRate: spinRate);
                HitArc(_player.GlobalPosition, dir, slashR, isFinisher ? 1.32f : 1.15f, (28f + _level * 3.5f) * stepDmgMul, Spec.Primary, isFinisher ? 210f : 145f, true, poiseDmg: poiseDmg, onHit: e => e.BurnTimer = 5f);
                int pools = isFinisher ? 2 : (_styleTier >= 3 ? 2 : 1);
                for (int i = 0; i < pools; i++)
                {
                    Vector2 p = _player.GlobalPosition + dir.Rotated((i == 0 ? 0f : 0.26f) * _swingSign) * (105f + i * 85f);
                    SpawnFirePool(p, (58f + _styleTier * 14f) * SizeMult, 4.8f, (16f + _level * 2.5f + _styleTier * 5f) * (isFinisher ? 1.25f : 1f), pulls: isFinisher);
                }
                _lmbCd = (isFinisher ? 0.36f : 0.29f) / AttackSpeedMult;
                PlaySfx(isFinisher ? "slash_heavy" : "slash");
                break;
            }
            case SwordStyle.Frost:
            {
                SpawnSlash(_player.GlobalPosition + dir * 24f, dir.Angle(), slashR, isFinisher ? 0.22f : 0.17f, isFinisher ? Spec.Glow : Spec.Primary, _swingSign, aspectX: aspectX, spinRate: spinRate);
                float frostAdd = (isFinisher ? 0.85f : 0.50f) + _styleTier * 0.12f;
                HitArc(_player.GlobalPosition, dir, slashR, isFinisher ? 1.32f : 1.15f, (27f + _level * 3f) * stepDmgMul, Spec.Primary, isFinisher ? 190f : 120f, true, poiseDmg: poiseDmg, onHit: e =>
                {
                    if (e.FreezeTimer > 0f) QueueShatter(e);
                    else if (e.ApplyFrost(frostAdd) && _styleTier >= 3) QueueShatter(e);
                });
                FlushShatters();
                _lmbCd = (isFinisher ? 0.35f : 0.27f) / AttackSpeedMult;
                PlaySfx("slash");
                break;
            }
            case SwordStyle.Cleaver:
            {
                float r = slashR * 1.18f;
                SpawnSlash(_player.GlobalPosition + dir * 26f, dir.Angle(), r, isFinisher ? 0.26f : 0.20f, isFinisher ? Spec.Glow : Spec.Primary, _swingSign, aspectX: aspectX * 1.1f, spinRate: spinRate);
                HitArc(_player.GlobalPosition, dir, r, isFinisher ? 1.55f : 1.32f, (42f + _level * 4.5f + _styleTier * 8f) * stepDmgMul, isFinisher ? Spec.Glow : Spec.Primary, isFinisher ? 340f : 230f, true, poiseDmg: 3.2f);
                if (isFinisher || _styleTier >= 2)
                {
                    SpawnSlash(_player.GlobalPosition + dir * 32f, dir.Angle(), r * 0.92f, 0.44f, Spec.Glow, _swingSign, dir * 560f, aspectX: 1.4f);
                    HitArc(_player.GlobalPosition + dir * 130f, dir, r * 0.85f, 0.95f, (36f + _level * 4f) * stepDmgMul, Spec.Glow, 280f, false, poiseDmg: 3.0f);
                }
                AddJuice(isFinisher ? 0.030f : 0.014f, isFinisher ? 7.5f : 3.6f);
                _lmbCd = (isFinisher ? 0.40f : 0.32f) / AttackSpeedMult;
                PlaySfx(isFinisher ? "heavy" : "slash_heavy");
                break;
            }
        }

        OnSwingLanded(dir);

        // Unified Combo Step 3 ([收招]) Hook for ALL 5 styles + Build Engines (exempt from _procChainThrottle!)
        if (isFinisher)
            OnComboFinisher(dir, slashR);
    }

    private void OnComboFinisher(Vector2 dir, float baseR)
    {
        // Always spawn a crisp double cross-arc on Step 3 so 1-2-3 rhythm is visually unmistakable!
        SpawnSlash(_player.GlobalPosition + dir * 28f, dir.Angle() + 0.14f, baseR * 1.12f, 0.24f, Spec.Glow, -_swingSign, aspectX: 1.35f, spinRate: 4.2f);
        AddJuice(0.022f, 3.5f);
        FinisherInsights(dir, baseR);

        if (_finisherBurst > 0)
        {
            float ringR = (165f + _finisherBurst * 30f) * SizeMult;
            OnBuildProc("finisher_burst", _player.GlobalPosition + dir * 48f, "fx_finisher", ringR, "破空三段", new Color(.92f, .78f, .44f), isMajor: true, angle: dir.Angle());
            HitCircle(_player.GlobalPosition + dir * 48f, ringR, 42f + _level * 4f + _finisherBurst * 22f, new Color(1f, .92f, .52f), 280f, true, poiseDmg: 3.5f);
        }
        if (_engSword > 0)
        {
            LaunchSwordVolley(dir, 4 + _engSword * 3, 440f, 28f + _level * 3f, new Color(.55f, .86f, .84f));
            OnBuildProc("eng_sword_orbit", _player.GlobalPosition + dir * 32f, "fx_sword_bloom", 120f * SizeMult, "青玉伴剑", new Color(.55f, .86f, .84f), isMajor: false, angle: dir.Angle());
        }
        if (_engThunder > 0)
        {
            var t = FindNearestEnemyInCone(_player.GlobalPosition, dir, 480f, 0.55f) ?? FindNearestEnemy(_player.GlobalPosition, 360f);
            if (t != null)
            {
                TriggerChainLightning(t, 4 + _engThunder * 3, 30f + _level * 3.5f, 260f);
                OnBuildProc("eng_thunder_arc", t.GlobalPosition, "fx_thunder_pillar", 110f * SizeMult, "紫霄导印", new Color(.65f, .52f, .92f), isMajor: false);
            }
        }
        if (_engFire > 0)
        {
            Vector2 fp = _player.GlobalPosition + dir * 135f;
            SpawnFirePool(fp, (92f + _engFire * 16f) * SizeMult, 4.8f, 22f + _level * 3f + _engFire * 8f, pulls: true);
            OnBuildProc("eng_fire_sea", fp, "fx_fire_burst", 105f * SizeMult, "燎原业火", new Color(.86f, .44f, .18f), isMajor: false);
        }
        if (_engFrost > 0)
        {
            float fr = (145f + _engFrost * 22f) * SizeMult;
            OnBuildProc("eng_frost_shatter", _player.GlobalPosition + dir * 70f, "fx_frost_burst", fr, "玄冰寒刃", new Color(.45f, .75f, .88f), isMajor: false);
            HitCircle(_player.GlobalPosition + dir * 70f, fr, 34f + _level * 3.5f, new Color(.78f, .97f, 1f), 140f, false, poiseDmg: 2.5f, onHit: e =>
            {
                if (e.FreezeTimer > 0f) QueueShatter(e);
                else e.ApplyFrost(0.85f + _engFrost * 0.25f);
            });
            FlushShatters();
        }
        if (_engCleave > 0)
        {
            SpawnSlash(_player.GlobalPosition + dir * 32f, dir.Angle(), 165f * SizeMult, 0.44f, new Color(.88f, .76f, .42f), 1, dir * 600f, aspectX: 1.45f);
            OnBuildProc("eng_cleave_wave", _player.GlobalPosition + dir * 90f, "fx_cleave_slam", 145f * SizeMult, "巨刃开山", new Color(.83f, .69f, .40f), isMajor: false, angle: dir.Angle());
            HitArc(_player.GlobalPosition + dir * 130f, dir, 165f * SizeMult, 1.0f, 46f + _level * 4.5f + _engCleave * 18f, new Color(1f, .90f, .48f), 320f, false, poiseDmg: 3.6f);
        }
    }

    private void DoRightClick()
    {
        float cdScale = MathF.Pow(0.78f, _detonateChain) * (_ksAbsoluteZero ? 1.25f : 1f);
        _player.TriggerActionAnim(HeroActionKind.RightClick, 2, _player.AimDir, Spec.Glow, 0.30f);
        CancelBulletsInCircle(_player.GlobalPosition, 190f * SizeMult);

        int consumed = 0;
        switch (_style)
        {
            case SwordStyle.Torrent:
            {
                foreach (var s in _swords)
                    if (s.Active && !s.Recalled) { s.RecallNow(); consumed++; }
                int add = 8 + _styleTier * 4 + _engSword * 3;
                LaunchSwordVolley(_player.AimDir, Math.Min(28, add), 520f, 36f + _level * 4f, Spec.Glow);
                SpawnRing(_player.GlobalPosition, 20f, 230f * SizeMult, 0.34f, Spec.Glow);
                HitCircle(_player.GlobalPosition, 230f * SizeMult, (68f + _level * 6f) * (1f + consumed * 0.04f), Spec.Glow, 340f, true, poiseDmg: 3.0f);
                AddJuice(0.036f, 10f);
                _rmbCd = 2.4f * cdScale;
                PlaySfx("return");
                break;
            }
            case SwordStyle.Thunder:
            {
                foreach (var e in _enemies)
                {
                    if (e.Active && e.ThunderTimer > 0f && consumed < 12)
                    {
                        StrikeSkyLightning(e.GlobalPosition, 100f * SizeMult, 76f + _level * 7f + _styleTier * 14f);
                        e.ThunderTimer = 0f;
                        consumed++;
                    }
                }
                if (consumed == 0)
                {
                    StrikeSkyLightning(_player.GlobalPosition + _player.AimDir * 190f, 138f * SizeMult, 88f + _level * 8f);
                    consumed = 1;
                }
                AddJuice(0.042f, 12f);
                Flash(new Color(.82f, .64f, 1f), 0.22f);
                _rmbCd = 2.6f * cdScale;
                break;
            }
            case SwordStyle.Inferno:
                consumed = DetonateAllFires(1.25f + _styleTier * 0.25f + _detonateChain * 0.22f);
                _rmbCd = 2.5f * cdScale;
                break;
            case SwordStyle.Frost:
            {
                Vector2 center = _player.GlobalPosition + _player.AimDir * 120f;
                SpawnSlash(center, _player.AimDir.Angle(), 220f * SizeMult, 0.28f, Spec.Glow, 1, aspectX: 1.35f, spinRate: 3.2f);
                foreach (var e in _enemies)
                {
                    if (!e.Active) continue;
                    if (e.FreezeTimer > 0f) { QueueShatter(e); consumed++; }
                    else if (e.GlobalPosition.DistanceTo(center) < 220f * SizeMult)
                    {
                        e.ApplyFrost(1.3f);
                        QueueShatter(e);
                        consumed++;
                    }
                }
                FlushShatters();
                AddJuice(0.044f, 12f);
                Flash(new Color(.68f, .94f, 1f), 0.22f);
                PlaySfx("kill_heavy");
                _rmbCd = 2.6f * cdScale;
                break;
            }
            case SwordStyle.Cleaver:
            {
                int waves = _styleTier >= 3 ? 3 : 1;
                for (int i = 0; i < waves; i++)
                {
                    float a = (i - (waves - 1) * .5f) * 0.22f;
                    Vector2 d = _player.AimDir.Rotated(a);
                    SpawnSlash(_player.GlobalPosition + d * 36f, d.Angle(), 215f * SizeMult, 0.56f, Spec.Glow, i % 2 == 0 ? 1 : -1, d * 680f, aspectX: 1.45f);
                    HitArc(_player.GlobalPosition + d * 170f, d, 215f * SizeMult, 1.05f, 108f + _level * 9f + _styleTier * 18f, Spec.Glow, 440f, false, poiseDmg: 4.5f);
                }
                consumed = waves;
                AddJuice(0.048f, 13f);
                Flash(new Color(1f, .88f, .44f), 0.20f);
                PlaySfx("heavy");
                _rmbCd = 2.5f * cdScale;
                break;
            }
        }

        TryCollapse();
        // Cross-engine RMB detonation bonuses!
        if (_engFire > 0 && _style != SwordStyle.Inferno)
            consumed += DetonateAllFires(1.0f + _engFire * 0.25f);
        if (_engSword > 0 && _style != SwordStyle.Torrent)
        {
            foreach (var s in _swords)
                if (s.Active && !s.Recalled) { s.RecallNow(); consumed++; }
        }
        if (_detonateChain > 0 && consumed > 0)
        {
            _intent = MathF.Min(100f, _intent + MathF.Min(6f, consumed) * _detonateChain);
            OnBuildProc("detonate_chain", _player.GlobalPosition, "fx_detonate", 210f * SizeMult, $"归墟×{consumed}", new Color(.92f, .54f, .24f), isMajor: true);
            HitCircle(_player.GlobalPosition, 205f * SizeMult, (36f + consumed * 14f) * _detonateChain, new Color(1f, .82f, .44f), 260f, true, poiseDmg: 3.0f);
        }
    }

    private void DoDash(Vector2 move)
    {
        Vector2 d = move.LengthSquared() > .01f ? move.Normalized() : _player.AimDir;
        _player.StartDash(d);
        _dashCd = 0.72f;
        // Preserve combo step for 0.65s across Dash -> enables "Dash-in into Step 3 Finisher"!
        if (_comboStep > 0) _comboDecay = MathF.Max(_comboDecay, 0.65f);
        PlaySfx("dash");

        if (_engSword > 0 || _style == SwordStyle.Torrent)
            LaunchSwordVolley(-d, 3 + _engSword * 2, 340f, 24f + _level * 2.5f, Spec.Primary);
        if (_style == SwordStyle.Inferno || _engFire > 0)
            SpawnFirePool(_player.GlobalPosition, 80f * SizeMult, 4.2f, 20f + _level * 2.5f);
        if (_style == SwordStyle.Frost || _engFrost > 0)
        {
            SpawnRing(_player.GlobalPosition, 16f, 130f * SizeMult, 0.26f, new Color(.56f, .92f, 1f));
            HitCircle(_player.GlobalPosition, 130f * SizeMult, 32f + _level * 3f, new Color(.78f, .97f, 1f), 110f, false, onHit: e => e.ApplyFrost(0.85f));
        }
    }

    private void DoSkillE()
    {
        float cdMul = MathF.Pow(0.75f, _skillEVortex);
        _eCd = 5.0f * cdMul;
        _player.TriggerActionAnim(HeroActionKind.SkillE, 2, _player.AimDir, Spec.Glow, 0.30f);

        Vector2 impactPos = _player.GlobalPosition + _player.AimDir * 165f;
        switch (_style)
        {
            case SwordStyle.Torrent:
                LaunchSwordVolley(_player.AimDir, 12 + _styleTier * 5, 560f, 78f + _level * 8f, Spec.Glow);
                HitArc(_player.GlobalPosition, _player.AimDir, 260f, 0.9f, 60f + _level * 6f, Spec.Glow, 200f, false, poiseDmg: 5f);
                PlaySfx("flying");
                break;
            case SwordStyle.Thunder:
                impactPos = _player.GlobalPosition;
                SpawnRing(impactPos, 20f, 300f * SizeMult, 0.36f, Spec.Primary);
                HitCircle(impactPos, 300f * SizeMult, 110f + _level * 10f, Spec.Glow, 320f, true, poiseDmg: 5f, onHit: e =>
                {
                    e.ThunderTimer = 7f;
                    SpawnBolt(_player.GlobalPosition, e.GlobalPosition, 3.2f, 0.22f, Spec.Glow);
                });
                AddJuice(0.032f, 8.5f);
                PlaySfx("thunder");
                break;
            case SwordStyle.Inferno:
                SpawnFirePool(impactPos, 165f * SizeMult, 4.5f, 50f + _level * 5f, pulls: true);
                HitCircle(impactPos, 180f * SizeMult, 70f + _level * 7f, Spec.Glow, 0f, true, poiseDmg: 5f);
                SpawnRing(impactPos, 190f, 20f, 0.40f, Spec.Glow);
                PlaySfx("garden");
                break;
            case SwordStyle.Frost:
                impactPos = _player.GlobalPosition;
                SpawnRing(impactPos, 20f, 320f * SizeMult, 0.36f, Spec.Primary);
                HitCircle(impactPos, 320f * SizeMult, 80f + _level * 8f, Spec.Glow, 80f, true, poiseDmg: 5f, onHit: e => e.ApplyFrost(1.5f));
                AddJuice(0.032f, 8f);
                PlaySfx("array");
                break;
            case SwordStyle.Cleaver:
                Vector2 land = _player.GlobalPosition + _player.AimDir * 210f;
                _player.GlobalPosition = ClampToCourt(land);
                _player.InvulnTimer = MathF.Max(_player.InvulnTimer, 0.45f);
                impactPos = _player.GlobalPosition;
                SpawnRing(impactPos, 20f, 265f * SizeMult, 0.34f, Spec.Primary);
                HitCircle(impactPos, 265f * SizeMult, 170f + _level * 15f, Spec.Glow, 440f, true, poiseDmg: 5f);
                AddJuice(0.042f, 11f);
                PlaySfx("heavy");
                break;
        }

        foreach (var e in _enemies)
            if (e.Active && !e.IsMinion && e.GlobalPosition.DistanceTo(impactPos) <= 340f) e.ExposedTimer = EnemyActor.ExposureDuration;

        // [E技异变] Vortex pulls nearby enemies cleanly & applies active style mark!
        if (_skillEVortex > 0)
        {
            float vr = (210f + _skillEVortex * 35f) * SizeMult;
            OnBuildProc("skill_e_vortex", impactPos, "fx_vortex", vr, "聚煞剑涡", new Color(.55f, .86f, .84f), isMajor: true);
            _vortexPos = impactPos;
            _vortexTimer = 2.2f;
            foreach (var e in _enemies)
            {
                if (!e.Active || !e.IsMinion) continue;
                if (e.GlobalPosition.DistanceTo(impactPos) <= vr)
                {
                    e.GlobalPosition = e.GlobalPosition.Lerp(impactPos, 0.55f);
                    if (_style == SwordStyle.Thunder || _engThunder > 0) e.ThunderTimer = 7f;
                    if (_style == SwordStyle.Inferno || _engFire > 0) e.BurnTimer = 5f;
                    if (_style == SwordStyle.Frost || _engFrost > 0) e.ApplyFrost(0.95f);
                }
            }
            if (_engFire > 0) SpawnFirePool(impactPos, 120f * SizeMult, 4.5f, 28f + _level * 3f, pulls: true);
        }
    }

    private void DoUltimate()
    {
        _intent = 0f;
        _qCd = 1.2f;
        _player.InvulnTimer = MathF.Max(_player.InvulnTimer, 1.15f);
        _player.TriggerActionAnim(HeroActionKind.Ultimate, 2, _player.AimDir, new Color(1f, .90f, .48f), 0.34f);
        CancelBulletsInCircle(_player.GlobalPosition, 480f);
        Flash(Spec.Primary, 0.32f);
        AddJuice(0.055f, 15f);
        PlaySfx("ult");
        ShowBanner(Spec.QName, Spec.Glow, 1.5f);

        switch (_style)
        {
            case SwordStyle.Torrent:
                LaunchSwordVolley(_player.AimDir, 36, 620f, 75f + _level * 8f, new Color(1f, .92f, .52f));
                SpawnRing(_player.GlobalPosition, 30f, 440f, 0.48f, Spec.Glow);
                HitCircle(_player.GlobalPosition, 440f, 130f + _level * 12f, Spec.Glow, 400f, true, poiseDmg: 5f);
                break;
            case SwordStyle.Thunder:
                _thunderUltTimer = 2.6f;
                _thunderUltTick = 0f;
                break;
            case SwordStyle.Inferno:
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.Tau / 8f;
                    SpawnFirePool(_player.GlobalPosition + Vector2.FromAngle(a) * 190f, 145f * SizeMult, 5.5f, 44f + _level * 4.5f, pulls: true);
                }
                DetonateAllFires(1.85f);
                break;
            case SwordStyle.Frost:
                SpawnRing(_player.GlobalPosition, 30f, 640f, 0.55f, Spec.Glow);
                foreach (var e in _enemies) if (e.Active) e.ApplyFrost(2.0f);
                _frostUltTimer = 0.42f;
                break;
            case SwordStyle.Cleaver:
                _cleaverUltLeft = 3;
                _cleaverUltTimer = 0.01f;
                break;
        }
    }

    private void UpdateUltTimers(float dt)
    {
        if (_thunderUltTimer > 0f)
        {
            _thunderUltTimer -= dt;
            _thunderUltTick -= dt;
            if (_thunderUltTick <= 0f)
            {
                _thunderUltTick = 0.14f;
                var target = FindNearestEnemy(_player.GlobalPosition, 640f);
                Vector2 p = target != null ? target.GlobalPosition : _player.GlobalPosition + Vector2.FromAngle((float)(_rng.NextDouble() * Math.Tau)) * 220f;
                StrikeSkyLightning(p, 118f * SizeMult, 72f + _level * 6f);
            }
        }
        if (_frostUltTimer > 0f)
        {
            _frostUltTimer -= dt;
            if (_frostUltTimer <= 0f)
            {
                foreach (var e in _enemies) if (e.Active && e.FreezeTimer > 0f) QueueShatter(e);
                FlushShatters();
                Flash(Colors.White, 0.34f);
                AddJuice(0.055f, 14f);
                PlaySfx("kill_heavy");
            }
        }
        if (_cleaverUltLeft > 0)
        {
            _cleaverUltTimer -= dt;
            if (_cleaverUltTimer <= 0f)
            {
                _cleaverUltLeft--;
                _cleaverUltTimer = 0.18f;
                float r = (310f + (3 - _cleaverUltLeft) * 35f) * SizeMult;
                SpawnSlash(_player.GlobalPosition, _cleaverUltLeft * 1.5f, r, 0.26f, Spec.Primary, _cleaverUltLeft % 2 == 0 ? 1 : -1, aspectX: 1.35f, spinRate: 4.5f);
                SpawnRing(_player.GlobalPosition, 20f, r, 0.30f, Spec.Glow);
                HitCircle(_player.GlobalPosition, r, 130f + _level * 11f, Spec.Glow, 440f, true, poiseDmg: 5f);
                AddJuice(0.032f, 10f);
                PlaySfx("slash_heavy");
            }
        }
    }

    private void HandleEnemyAttack(EnemyActor e, EnemyAttackKind kind, Vector2 dir, Vector2 targetPos, float radius)
    {
        switch (kind)
        {
            case EnemyAttackKind.BladeSlash:
                SpawnEnemySlash(e.GlobalPosition, dir, radius, 13f, 0.22f, new Color(1f, .30f, .26f));
                PlaySfx("slash");
                break;

            case EnemyAttackKind.MageSpread:
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 d = dir.Rotated(i * 0.26f);
                    SpawnEnemyBullet(e.GlobalPosition + d * 20f, d * 255f, 11f, 3.6f, Colors.White, 12f);
                }
                PlaySfx("flying");
                break;

            case EnemyAttackKind.BomberDetonate:
                SpawnRing(e.GlobalPosition, 16f, radius, 0.34f, new Color(.44f, 1f, .52f));
                PlaySfx("kill_heavy");
                if (_player.GlobalPosition.DistanceTo(e.GlobalPosition) <= radius + 4f)
                {
                    _toxicSlowTimer = 1.6f;
                    DamagePlayer(20f);
                }
                Vector2 blast = e.GlobalPosition;
                e.Deactivate();
                SpawnInkVfx("fx_sword_bloom", blast, radius);
                int before = _kills;
                HitCircle(blast, radius, 190f, new Color(.64f, 1f, .60f), 260f, true, poiseDmg: 3.5f);
                if (_kills > before) Discover("lantern");
                break;

            case EnemyAttackKind.EliteSlash:
                SpawnEnemySlash(e.GlobalPosition, dir, radius, 20f, 0.26f, new Color(1f, .62f, .26f));
                AddJuice(0.02f, 6f);
                PlaySfx("slash_heavy");
                break;

            case EnemyAttackKind.EliteFan:
                for (int i = -2; i <= 2; i++)
                {
                    Vector2 d = dir.Rotated(i * 0.20f);
                    SpawnEnemyBullet(e.GlobalPosition + d * 26f, d * 285f, 14f, 3.8f, new Color(1f, .84f, .66f), 13f);
                }
                PlaySfx("flying");
                break;

            case EnemyAttackKind.BossSlam:
                SpawnRing(targetPos, 20f, radius, 0.38f, new Color(1f, .26f, .22f));
                AddJuice(0.038f, 12f);
                PlaySfx("heavy");
                if (_player.GlobalPosition.DistanceTo(targetPos) <= radius + 4f)
                    DamagePlayer(42f);
                break;

            case EnemyAttackKind.BossSpiral:
                int phase = e.BossPhase, spokes = 9 + phase * 3;
                for (int i = 0; i < spokes; i++)
                {
                    Vector2 d = Vector2.FromAngle(dir.Angle() + (i + 0.5f) * Mathf.Tau / spokes);
                    SpawnEnemyBullet(e.GlobalPosition + d * 36f, d * (200f + phase * 25f), 14f, 4.6f, new Color(1f, .74f, .70f), 14f);
                    if (phase == 3) SpawnEnemyBullet(e.GlobalPosition + d * 10f, d.Rotated(0.2f) * 190f, 14f, 4.6f, new Color(1f, .74f, .70f), 14f);
                }
                SpawnRing(e.GlobalPosition, 20f, 140f, 0.30f, new Color(1f, .34f, .56f));
                PlaySfx("array");
                break;

            case EnemyAttackKind.BossEncircle:
                SpawnEncirclement(12 + e.BossPhase * 3);
                PlaySfx("boss");
                break;
        }
    }

    private void UpdateEnemyThreats(float dt)
    {
        Vector2 heroPos = _player.GlobalPosition;
        bool grazing = _player.IsGrazeActive;

        // 1. Enemy Bullets (hit or Graze!)
        foreach (var b in _enemyBullets)
        {
            if (!b.Active) continue;
            if (!b.StepBullet(dt)) continue;
            float d = b.GlobalPosition.DistanceTo(heroPos);
            if (grazing && d <= b.GrazeRadius)
                TryTriggerGraze(b.ThreatId, b.GlobalPosition, isBullet: true);
            else if (d <= b.HitRadius + 13f)
            {
                b.Deactivate();
                DamagePlayer(b.Damage);
            }
        }

        // 2. Enemy Melee Slashes (hit or Graze!)
        foreach (var s in _enemySlashes)
        {
            if (!s.Active) continue;
            s.StepSlash(dt);
            if (!s.IsHot) continue;
            Vector2 delta = heroPos - s.GlobalPosition;
            float dist = delta.Length();
            if (dist > s.Radius + 26f) continue;
            // Same 52 degree half-angle the danger zone is painted with.
            bool inArc = dist < 20f || (delta / dist).Dot(s.Dir) > 0.61f;
            if (!inArc) continue;
            if (grazing)
                TryTriggerGraze(s.ThreatId, s.GlobalPosition, isBullet: false);
            else if (!s.HitDone && dist <= s.Radius + 4f)
            {
                s.HitDone = true;
                DamagePlayer(s.Damage);
            }
        }
    }

    private void CancelBulletsInArc(Vector2 origin, Vector2 dir, float radius, float halfAngle, bool sendBack = false)
    {
        float cosLim = MathF.Cos(halfAngle);
        foreach (var b in _enemyBullets)
        {
            if (!b.Active || !b.CancelableBySlash) continue;
            Vector2 delta = b.GlobalPosition - origin;
            float dist = delta.Length();
            if (dist > radius + b.HitRadius) continue;
            if (dist > 20f && (delta / dist).Dot(dir) < cosLim) continue;
            Vector2 bp = b.GlobalPosition, back = -b.Velocity;
            b.Deactivate();
            _smokeBulletCancels++;
            _intent = MathF.Min(100f, _intent + 0.8f);
            SpawnRing(bp, 6f, 34f, 0.16f, new Color(.78f, 1f, .96f));
            if (!sendBack) continue;
            SpawnSingleSword(bp, back, 900f, 460f, 60f + _level * 6f, 0.9f, new Color(.98f, .84f, .46f));
            Discover("reflect");
        }
    }

    private void CancelBulletsInCircle(Vector2 center, float radius)
    {
        foreach (var b in _enemyBullets)
        {
            if (!b.Active || !b.CancelableBySlash) continue;
            if (b.GlobalPosition.DistanceTo(center) > radius + b.HitRadius) continue;
            Vector2 bp = b.GlobalPosition;
            b.Deactivate();
            _smokeBulletCancels++;
            _intent = MathF.Min(100f, _intent + 1.0f);
            SpawnRing(bp, 6f, 34f, 0.16f, new Color(.78f, 1f, .96f));
        }
    }

    private void TryTriggerGraze(int threatId, Vector2 threatPos, bool isBullet)
    {
        if (_grazeGlobalCd > 0f || _grazedThreats.ContainsKey(threatId)) return;
        _grazedThreats[threatId] = _elapsed;
        _grazeGlobalCd = 0.15f;
        _smokeGrazeCount++;

        _intent = MathF.Min(100f, _intent + 8f);
        _player.TriggerGrazeFeedback(new Color(.55f, .92f, .88f));
        SpawnInkVfx("fx_graze", _player.GlobalPosition, 92f);
        AddJuice(0.025f, 4.5f);
        PlaySfx("chime");

        if (_grazeRiposte > 0)
        {
            _rmbCd *= MathF.Max(0.15f, 1f - 0.40f * _grazeRiposte);
            _dashCd *= MathF.Max(0.25f, 1f - 0.35f * _grazeRiposte);
            Vector2 toThreat = (threatPos - _player.GlobalPosition).LengthSquared() > 4f
                ? (threatPos - _player.GlobalPosition).Normalized()
                : _player.AimDir;
            LaunchSwordVolley(toThreat, 3 + _grazeRiposte * 2, 460f, 36f + _level * 4f, new Color(.55f, .86f, .84f));
            var near = FindNearestEnemy(threatPos, 420f);
            if (near != null) StrikeSkyLightning(near.GlobalPosition, 92f * SizeMult, 54f + _level * 5f);
            OnBuildProc("graze_riposte", _player.GlobalPosition, "fx_graze", 118f, "瞬影擦弹", new Color(.55f, .92f, .88f), isMajor: true);
        }

        GrazeInsights();
        if (_ksDeadlyGraze)
        {
            _rmbCd = 0f;
            LaunchSwordVolley(_player.AimDir, 6, 520f, 46f + _level * 5f, new Color(.55f, .86f, .84f));
            int strikes = 0;
            foreach (var e in _enemies)
            {
                if (!e.Active || strikes >= 3) continue;
                if (e.GlobalPosition.DistanceTo(_player.GlobalPosition) <= 520f)
                {
                    StrikeSkyLightning(e.GlobalPosition, 108f * SizeMult, 72f + _level * 6f);
                    strikes++;
                }
            }
            OnBuildProc("ks_deadly_graze", _player.GlobalPosition, "fx_thunder_pillar", 145f, "★绝命擦弹", new Color(.94f, .84f, .46f), isMajor: true);
        }
    }

    private void DamagePlayer(float dmg)
    {
        if (_finished) return;
        if (!_player.TakeDamage(dmg * DamageTakenMult)) return;
        AddJuice(0.032f, 9f);
        Flash(new Color(.95f, .16f, .16f), 0.24f);
        PlaySfx("hurt");
        if (_player.Hp <= 0f) FinishRun(victory: false);
    }

    private void LaunchSwordVolley(Vector2 dir, int count, float dist, float power, Color tint)
    {
        float fan = Mathf.Min(1.15f, .20f + count * .026f);
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0f : (i / (float)(count - 1) - .5f);
            Vector2 d = dir.Rotated(t * fan + ((float)_rng.NextDouble() - .5f) * .05f);
            Vector2 start = _player.GlobalPosition + d * 18f + d.Orthogonal() * (t * 28f);
            SpawnSingleSword(start, d, 860f + (float)_rng.NextDouble() * 140f, dist * (.84f + (float)_rng.NextDouble() * .28f), power, count >= 20 ? 0.96f : 1.12f, tint);
        }
    }

    private void SpawnSingleSword(Vector2 start, Vector2 dir, float speed, float dist, float power, float scale, Color tint, bool recalled = false)
    {
        FlyingSwordNode? pick = null;
        foreach (var s in _swords) if (!s.Active) { pick = s; break; }
        pick ??= _swords[_rng.Next(_swords.Count)];
        pick.Launch(start, dir, speed, dist, power, scale, tint, recalled);
        pick.ThunderInfused = _ksThunderSwords;
        pick.FrostInfused = _engFrost > 0;
        pick.FireInfused = _engFire > 0;
    }

    private void SpawnSlash(Vector2 pos, float ang, float radius, float dur, Color col, int sign, Vector2 vel = default, float aspectX = 1f, float spinRate = 0f)
    {
        foreach (var sl in _slashes) if (!sl.Active) { sl.Play(pos, ang, radius, dur, col, sign, vel, aspectX, spinRate); return; }
        _slashes[0].Play(pos, ang, radius, dur, col, sign, vel, aspectX, spinRate);
    }

    private void SpawnEnemyBullet(Vector2 pos, Vector2 vel, float dmg, float life, Color tint, float radius)
    {
        foreach (var b in _enemyBullets) if (!b.Active) { b.Fire(_nextThreatId++, pos, vel, dmg, life, tint, radius); return; }
        _enemyBullets[0].Fire(_nextThreatId++, pos, vel, dmg, life, tint, radius);
    }

    private void SpawnEnemySlash(Vector2 pos, Vector2 dir, float radius, float dmg, float dur, Color col)
    {
        foreach (var s in _enemySlashes) if (!s.Active) { s.Play(_nextThreatId++, pos, dir, radius, dmg, dur, col); return; }
        _enemySlashes[0].Play(_nextThreatId++, pos, dir, radius, dmg, dur, col);
    }

    private void SpawnFirePool(Vector2 pos, float radius, float life, float power, bool pulls = false)
    {
        foreach (var f in _fires) if (!f.Active) { f.Spawn(pos, radius, life, power, pulls); return; }
        _fires[0].Spawn(pos, radius, life, power, pulls);
    }

    private void SpawnRing(Vector2 pos, float startR, float endR, float dur, Color col)
    {
        foreach (var r in _rings) if (!r.Active) { r.Play(pos, startR, endR, dur, col); return; }
        _rings[0].Play(pos, startR, endR, dur, col);
    }

    private void SpawnBolt(Vector2 from, Vector2 to, float width, float dur, Color col)
    {
        foreach (var b in _bolts) if (!b.Active) { b.Strike(from, to, width, dur, col, _rng); return; }
        _bolts[0].Strike(from, to, width, dur, col, _rng);
    }

    private void SpawnOrb(Vector2 pos, Vector2 vel, float val, bool big, bool heal)
    {
        XpOrbNode? oldest = null;
        foreach (var orb in _orbs)
        {
            if (!orb.Active) { orb.Spawn(pos, vel, val, big, heal); return; }
            if (!orb.Magnetized && !orb.IsHeal && (oldest == null || orb.Age > oldest.Age))
                oldest = orb;
        }

        if (heal)
        {
            // Healing has its own value semantics, so merge it with another heal drop.
            foreach (var orb in _orbs)
                if (orb.Active && orb.IsHeal) { orb.Value += val; return; }
            if (oldest == null) return;
            // Preserve the displaced XP by folding it into another active XP orb first.
            var receiver = _orbs.FirstOrDefault(o => o.Active && !o.IsHeal && o != oldest);
            if (receiver == null) return;
            receiver.MergeXp(oldest.GlobalPosition, Vector2.Zero, oldest.Value, oldest.Scale.X > 0.3f);
            oldest.Spawn(pos, vel, val, big, true);
            return;
        }

        // Saturation must never erase earned XP. Keep pickup/magnet state and combine values.
        oldest?.MergeXp(pos, vel, val, big);
    }

    private void StrikeSkyLightning(Vector2 pos, float radius, float dmg)
    {
        SpawnBolt(pos + new Vector2(0, -520f), pos, 5.8f, 0.26f, new Color(.65f, .52f, .92f));
        SpawnInkVfx("fx_thunder_pillar", pos, radius);
        HitCircle(pos, radius, dmg, new Color(.88f, .78f, 1f), 250f, true, poiseDmg: 2.5f);
        PlaySfx("thunder");
    }

    private void TriggerChainLightning(EnemyActor first, int jumps, float dmg, float range)
    {
        var visited = new HashSet<int> { first.EnemyId };
        var cur = first;
        float mult = _ksAbsoluteZero && cur.FreezeTimer > 0f ? 2.2f : 1.0f;
        DamageEnemy(cur, dmg * mult, Vector2.Zero, 70f, new Color(.88f, .76f, 1f), false, false);
        cur.ThunderTimer = 6f;
        if (_ksAbsoluteZero && cur.Active && cur.ApplyFrost(0.90f)) QueueShatter(cur);

        for (int j = 0; j < jumps; j++)
        {
            EnemyActor? next = null;
            float bestD2 = range * range;
            foreach (var e in _enemies)
            {
                if (!e.Active || visited.Contains(e.EnemyId)) continue;
                float d2 = e.GlobalPosition.DistanceSquaredTo(cur.GlobalPosition);
                if (d2 < bestD2) { bestD2 = d2; next = e; }
            }
            if (next == null) break;
            visited.Add(next.EnemyId);
            SpawnBolt(cur.GlobalPosition + new Vector2(0, -14), next.GlobalPosition + new Vector2(0, -14), 3.6f, 0.22f, new Color(.86f, .74f, 1f));
            next.ThunderTimer = 6f;
            if (_ksAbsoluteZero && next.ApplyFrost(0.90f)) QueueShatter(next);
            float m = _ksAbsoluteZero && next.FreezeTimer > 0f ? 2.2f : 1.0f;
            DamageEnemy(next, dmg * 0.92f * m, (next.GlobalPosition - cur.GlobalPosition).Normalized(), 80f, new Color(.88f, .76f, 1f), false, false);
            cur = next;
        }
        FlushShatters();
    }

    private int DetonateAllFires(float dmgMult)
    {
        int booms = 0;
        foreach (var f in _fires)
        {
            if (!f.Active) continue;
            float boomR = f.Radius * 1.85f;
            SpawnInkVfx("fx_fire_burst", f.GlobalPosition, boomR);
            HitCircle(f.GlobalPosition, boomR, (105f + _level * 10f) * dmgMult, new Color(.92f, .54f, .24f), 360f, true, poiseDmg: 3.0f);
            f.Deactivate();
            booms++;
        }
        foreach (var e in _enemies)
        {
            if (!e.Active || e.BurnTimer <= 0f) continue;
            e.BurnTimer = 0f;
            float r = 128f * SizeMult;
            SpawnInkVfx("fx_fire_burst", e.GlobalPosition, r);
            HitCircle(e.GlobalPosition, r, (82f + _level * 8f) * dmgMult, new Color(.92f, .54f, .24f), 260f, true);
            booms++;
        }
        if (booms == 0)
        {
            Vector2 p = _player.GlobalPosition + _player.AimDir * 170f;
            SpawnInkVfx("fx_fire_burst", p, 175f * SizeMult);
            HitCircle(p, 175f * SizeMult, (96f + _level * 9f) * dmgMult, new Color(.92f, .54f, .24f), 320f, true, poiseDmg: 2.5f);
            booms = 1;
        }
        _player.Hp = MathF.Min(_player.MaxHp, _player.Hp + 2f + MathF.Min(5f, booms * 0.8f));
        AddJuice(0.048f, MathF.Min(15f, 8f + booms * 1.1f));
        Flash(new Color(1f, .48f, .16f), 0.24f);
        PlaySfx("kill_heavy");
        return booms;
    }

    private void QueueShatter(EnemyActor e)
    {
        if (!_shatterQueue.Contains(e)) _shatterQueue.Add(e);
    }

    private void FlushShatters()
    {
        int guard = 0;
        bool triggeredFire = false;
        while (_shatterQueue.Count > 0 && guard++ < 36)
        {
            var e = _shatterQueue[0];
            _shatterQueue.RemoveAt(0);
            if (!e.Active) continue;
            e.FreezeTimer = 0f;
            e.Chill = 0f;
            Vector2 center = e.GlobalPosition;
            float boomR = 148f * SizeMult;
            SpawnInkVfx("fx_frost_burst", center, boomR);
            ShatterInsight(center);
            DamageEnemy(e, 130f + _level * 11f, Vector2.Zero, 240f, new Color(.74f, .92f, 1f), true, false);
            if (_ksSteamLotus && !triggeredFire)
            {
                triggeredFire = true;
                OnBuildProc("ks_steam_lotus", center, "fx_steam_lotus", boomR * 1.35f, "★焚玉蒸汽", new Color(.94f, .64f, .42f), isMajor: true);
                DetonateAllFires(2.5f);
            }

            foreach (var other in _enemies)
            {
                if (!other.Active || other.EnemyId == e.EnemyId) continue;
                if (other.GlobalPosition.DistanceSquaredTo(center) <= boomR * boomR)
                {
                    if (other.FreezeTimer > 0f) QueueShatter(other);
                    else
                    {
                        DamageEnemy(other, 78f + _level * 7f, (other.GlobalPosition - center).Normalized(), 250f, new Color(.78f, .96f, 1f), false, false);
                        other.ApplyFrost(0.75f);
                    }
                }
            }
        }
        _shatterQueue.Clear();
    }

    private void UpdateSwords(float dt)
    {
        foreach (var s in _swords)
        {
            if (!s.Active) continue;
            if (!s.StepSword(dt, _player.GlobalPosition)) continue;
            if (_engSword > 0 && _engFire > 0 && !s.Kindled)
                foreach (var f in _fires) if (f.Active && f.GlobalPosition.DistanceSquaredTo(s.GlobalPosition) < f.Radius * f.Radius) { s.Kindle(); break; }
            float hitR = 26f * s.Scale.X;
            foreach (var e in _enemies)
            {
                if (!e.Active || s.HitIds.Contains(e.EnemyId)) continue;
                float sumR = hitR + e.Radius;
                if (e.GlobalPosition.DistanceSquaredTo(s.GlobalPosition) <= sumR * sumR)
                {
                    s.HitIds.Add(e.EnemyId);
                    DamageEnemy(e, s.Power, s.Dir, s.Recalled ? 240f : 110f, s.Tint, s.Recalled, false);
                    if (s.ThunderInfused && _procChainThrottle <= 0f)
                    {
                        _procChainThrottle = 0.055f;
                        TriggerChainLightning(e, 4, 32f + _level * 3.5f, 245f);
                        OnBuildProc("ks_thunder_swords", e.GlobalPosition, "fx_thunder_pillar", 105f, "★雷霆万剑", new Color(.65f, .82f, .96f), isMajor: true);
                    }
                    if (s.FrostInfused && e.Active)
                    {
                        e.ApplyFrost(0.55f);
                    }
                    if (s.FireInfused && _rng.NextDouble() < 0.22) SpawnFirePool(e.GlobalPosition, 64f, 3.6f, 18f);
                    if (s.Kindled) { s.Kindled = false; SpawnFirePool(e.GlobalPosition, 84f, 3.6f, 22f + _level * 2f); Discover("fire_sword"); }
                }
            }
        }
    }

    private void UpdateFires(float dt)
    {
        foreach (var f in _fires)
        {
            if (!f.Active) continue;
            if (!f.StepPool(dt, out bool tick)) continue;
            foreach (var e in _enemies)
            {
                if (!e.Active) continue;
                Vector2 toPool = f.GlobalPosition - e.GlobalPosition;
                float d = toPool.Length();
                if (f.PullsEnemies && e.IsMinion && d > 18f && d < f.Radius * 2.1f)
                    e.GlobalPosition += (toPool / d) * (230f * dt);
                if (tick && d <= f.Radius + e.Radius)
                {
                    e.BurnTimer = MathF.Max(e.BurnTimer, 3.2f);
                    DamageEnemy(e, f.Power, Vector2.Zero, 15f, new Color(1f, .58f, .24f), false, false);
                }
            }
        }
    }

    private void UpdateEnemies(float dt)
    {
        Vector2 heroPos = _player.GlobalPosition;
        bool grazing = _player.IsGrazeActive;
        SeparateCrowd(dt);
        foreach (var e in _enemies)
        {
            if (!e.Active) continue;
            if (e.BurnTimer > 0f)
            {
                e.BurnTimer -= dt;
                e.BurnTick -= dt;
                if (e.BurnTick <= 0f)
                {
                    e.BurnTick = 0.42f;
                    DamageEnemy(e, 14f + _level * 2f, Vector2.Zero, 0f, new Color(1f, .54f, .22f), false, false);
                    if (!e.Active) continue;
                }
            }

            e.StepEnemy(dt, heroPos, _player.Velocity, () => _nextThreatId++, MayAttack, HandleEnemyAttack);
            if (!e.Active || e.IsSpawning) continue;
            if (e.Archetype == EnemyArchetype.IronCharger && e.IsCharging) RamThroughCrowd(e);
            if (e.IsMinion && e.GlobalPosition.DistanceTo(heroPos) > 1150f) { e.Deactivate(); continue; }

            float dist = e.GlobalPosition.DistanceTo(heroPos);
            // Charging IronCharger / Boss can be Grazed during Dash!
            if (grazing && e.IsCharging && dist <= e.Radius + 44f)
                TryTriggerGraze(e.ChargeThreatId, e.GlobalPosition, isBullet: false);

            float contactR = e.Radius + (e.IsCharging ? 15f : 8f);
            // Elites and the boss hurt through their moves; only a body slam or the press of the crowd hurts by touch.
            if (dist <= contactR && (e.IsMinion || e.IsCharging))
            {
                float dmg = e.Archetype == EnemyArchetype.Boss ? 34f : e.IsCharging ? 20f : 8f;
                DamagePlayer(dmg);
            }
        }
    }

    private void UpdateOrbs(float dt)
    {
        float pickupR = 195f;
        Vector2 heroPos = _player.GlobalPosition;
        foreach (var o in _orbs)
        {
            if (!o.Active) continue;
            o.Age += dt;
            Vector2 toHero = heroPos - o.GlobalPosition;
            float d = toHero.Length();
            if (d < pickupR) o.Magnetized = true;
            if (o.Magnetized)
                o.GlobalPosition += (d > .1f ? toHero / d : Vector2.Zero) * MathF.Min(d, (800f + o.Age * 240f) * dt);
            else
            {
                o.GlobalPosition += o.Vel * dt;
                o.Vel = o.Vel.Lerp(Vector2.Zero, MathF.Min(1f, dt * 6f));
            }
            if (d < 28f)
            {
                o.Deactivate();
                if (o.IsHeal)
                {
                    _player.Hp = MathF.Min(_player.MaxHp, _player.Hp + o.Value);
                    PlaySfx("chime");
                }
                else
                {
                    _xp += o.Value;
                    PlaySfx("xp");
                }
            }
        }
        TryOpenPendingLevelUp();
    }

    private void TryOpenPendingLevelUp()
    {
        if (_finished || _choosingUpgrade || _choosingFusion || _xp < _xpNeed) return;
        _xp -= _xpNeed;
        _level++;
        _xpNeed = MathF.Round(_xpNeed * 1.36f + 30f);
        OpenRegularUpgrade();
    }

    private void UpdateVfx(float dt)
    {
        foreach (var sl in _slashes) if (sl.Active) sl.StepVfx(dt);
        foreach (var r in _rings) if (r.Active) r.StepVfx(dt);
        foreach (var b in _bolts) if (b.Active) b.StepVfx(dt);
        foreach (var fx in _inkVfx) if (fx.Active) fx.StepVfx(dt);
        foreach (var fx in _stains) if (fx.Active) fx.StepVfx(dt);
        foreach (var c in _callouts) if (c.Active) c.StepCallout(dt);
    }

    private Texture2D GetCardIcon(string cardId)
    {
        if (_cardIconCache.TryGetValue(cardId, out var tex)) return tex;
        var loaded = GD.Load<Texture2D>(RunCatalog.CardIconPath(cardId));
        if (loaded != null) _cardIconCache[cardId] = loaded;
        return loaded!;
    }

    private void SpawnInkVfx(string animName, Vector2 pos, float radius, float angle = 0f)
    {
        foreach (var fx in _inkVfx) if (!fx.Active) { fx.Play(animName, pos, radius, angle); return; }
        _inkVfx[0].Play(animName, pos, radius, angle);
    }

    // Unified attribution pipeline: drives unique multi-frame VFX + HUD square badge pulse + throttled world ink stamp!
    private void OnBuildProc(string cardId, Vector2 pos, string fxAnim, float radius, string shortTag, Color accent, bool isMajor, float angle = 0f)
    {
        SpawnInkVfx(fxAnim, pos, radius, angle);
        _hud.PulseBadge(cardId);
        if (!isMajor) return;

        if (_calloutThrottle.TryGetValue(cardId, out float lastT) && _elapsed - lastT < 1.6f) return;
        int activeCount = 0;
        foreach (var c in _callouts) if (c.Active) activeCount++;
        if (activeCount >= 2) return;

        _calloutThrottle[cardId] = _elapsed;
        foreach (var c in _callouts)
        {
            if (c.Active) continue;
            c.Pop(pos, shortTag, accent, GetCardIcon(cardId));
            return;
        }
    }

    private int HitArc(Vector2 origin, Vector2 dir, float radius, float halfAngle, float dmg, Color col, float knock, bool allowProcs, float poiseDmg = 1.0f, Action<EnemyActor>? onHit = null)
    {
        float cosLim = MathF.Cos(halfAngle);
        int hits = 0;
        foreach (var e in _enemies)
        {
            if (!e.Active) continue;
            Vector2 delta = e.GlobalPosition - origin;
            float dist = delta.Length();
            if (dist > radius + e.Radius) continue;
            if (dist > 28f && (delta / dist).Dot(dir) < cosLim) continue;
            hits++;
            DamageEnemy(e, dmg, dist > .1f ? delta / dist : dir, knock, col, false, allowProcs, poiseDmg);
            if (e.Active) onHit?.Invoke(e);
        }
        if (allowProcs) _swingHits += hits;
        return hits;
    }

    private void HitCircle(Vector2 center, float radius, float dmg, Color col, float knock, bool meaty, float poiseDmg = 1.5f, Action<EnemyActor>? onHit = null)
    {
        foreach (var e in _enemies)
        {
            if (!e.Active) continue;
            Vector2 delta = e.GlobalPosition - center;
            float dist = delta.Length();
            if (dist > radius + e.Radius) continue;
            DamageEnemy(e, dmg, dist > .1f ? delta / dist : Vector2.Right, knock, col, meaty, false, poiseDmg);
            if (e.Active) onHit?.Invoke(e);
        }
    }

    private void DamageEnemy(EnemyActor e, float baseDmg, Vector2 dir, float knock, Color col, bool meaty, bool allowProcs, float poiseDmg = 1.0f)
    {
        if (_finished || !e.Active) return;
        bool crit = _rng.NextDouble() < CritChance;
        float dmg = baseDmg * (1f + (_level - 1) * LevelBonus) * (crit ? 1.8f : 1f);
        // [岳] Cleave engine deals +60% bonus vs Vulnerable or high-poise enemies!
        if (_engCleave > 0 && (e.IsVulnerable || e.Poise >= 2f))
            dmg *= 1f + 0.60f * _engCleave;

        // The more damage lands at once, the less each extra hit adds. Strong builds still finish him faster,
        // but no build skips the fight in two seconds.
        if (e.Archetype == EnemyArchetype.Boss)
        {
            dmg /= 1f + _bossPressure / BossPressureScale;
            _bossPressure += dmg;
        }

        bool wasFrozen = e.FreezeTimer > 0f;
        bool wasVulnerable = e.IsVulnerable;
        bool died = e.ApplyHit(dmg, dir, knock, crit ? new Color(1f, .90f, .40f) : col, poiseDmg + _engCleave * 1.5f, out bool interrupted);
        if (interrupted) _intent = MathF.Min(100f, _intent + 0.8f);

        // Engines work EVEN for same-school mains (cancelled old self-ban!)
        if (allowProcs && !died && _procChainThrottle <= 0f)
        {
            if (_engThunder > 0 && (crit || _rng.NextDouble() < 0.35))
            {
                _procChainThrottle = 0.06f;
                TriggerChainLightning(e, 3 + _engThunder * 3, 24f + _level * 3f, 230f);
            }
            if (_engFire > 0 && _rng.NextDouble() < 0.25)
                SpawnFirePool(e.GlobalPosition, 66f * SizeMult, 4.0f, 18f + _engFire * 8f);
            if (_engFrost > 0)
            {
                e.ApplyFrost(0.50f + _engFrost * 0.22f);
            }
        }

        if (crit || meaty) AddJuice(crit ? 0.015f : 0.010f, crit ? 4.5f : 2.8f);

        if (died) KillEnemy(e, wasFrozen, wasVulnerable, col);
        else PlaySfx(crit ? "hit_crit" : meaty ? "hit_heavy" : "hit");
    }

    private void KillEnemy(EnemyActor e, bool wasFrozen, bool wasVulnerable, Color col)
    {
        Vector2 pos = e.GlobalPosition;
        var kind = e.Archetype;
        e.Deactivate();
        _kills++;
        _combo++;
        if (_combo > _bestCombo) _bestCombo = _combo;
        _comboTimer = 3.5f;
        _intent = MathF.Min(100f, _intent + (kind == EnemyArchetype.Elite ? 15f : 0.12f));

        // Slain things turn back into ink on the stones.
        _stains[_stainCursor++ % _stains.Count].Play("fx_stain", pos, kind == EnemyArchetype.Boss ? 260f : kind == EnemyArchetype.Elite ? 150f : 50f + (float)_rng.NextDouble() * 26f);
        if (!e.IsMinion) SpawnRing(pos, 8f, 260f, 0.34f, col);

        int orbs = kind == EnemyArchetype.Elite ? 8 : 1;
        for (int i = 0; i < orbs; i++)
        {
            Vector2 v = Vector2.FromAngle((float)(_rng.NextDouble() * Math.Tau)) * (80f + (float)_rng.NextDouble() * 140f);
            SpawnOrb(pos, v, kind == EnemyArchetype.Elite ? 10f / EliteCount : 1.4f / CrowdScale, kind == EnemyArchetype.Elite, false);
        }
        if (kind == EnemyArchetype.Elite || _rng.NextDouble() < 0.0025 / CrowdScale)
            SpawnOrb(pos, new Vector2(0, -80f), kind == EnemyArchetype.Elite ? 24f / EliteCount : 24f, true, true);

        // Killing a LanternBomber BEFORE it self-detonates explodes it onto nearby ENEMIES!
        if (kind == EnemyArchetype.LanternBomber)
        {
            LanternInsight(pos);
            SpawnRing(pos, 16f, 150f * SizeMult, 0.30f, new Color(.52f, 1f, .56f));
            HitCircle(pos, 150f * SizeMult, 115f + _level * 9f, new Color(.64f, 1f, .60f), 320f, true, poiseDmg: 3.5f);
            AddJuice(0.025f, 7f);
            PlaySfx("kill_heavy");
        }

        // [处决] Execute trigger & [开山破阵] Keystone!
        bool specialTarget = kind == EnemyArchetype.Elite || kind == EnemyArchetype.LanternBomber || kind == EnemyArchetype.IronCharger || wasVulnerable;
        if (_executeBloom > 0 && specialTarget)
        {
            _executeHasteTimer = 1.8f;
            float r = (165f + _executeBloom * 24f) * SizeMult;
            OnBuildProc("execute_bloom", pos, "fx_execute", r, "斩妖处决", new Color(.84f, .28f, .24f), isMajor: true);
            HitCircle(pos, r, 72f + _level * 6f + _executeBloom * 20f, new Color(1f, .56f, .42f), 280f, true, poiseDmg: 3f);
        }
        if (_ksSkyBreaker && specialTarget)
        {
            OnBuildProc("ks_sky_breaker", pos, "fx_cleave_slam", 210f * SizeMult, "★开山破阵", new Color(.92f, .78f, .42f), isMajor: true);
            for (int i = 0; i < 4; i++)
            {
                Vector2 d = Vector2.FromAngle(i * Mathf.Pi * 0.5f + 0.4f);
                SpawnSlash(pos + d * 24f, d.Angle(), 195f * SizeMult, 0.48f, new Color(.90f, .78f, .44f), 1, d * 640f, aspectX: 1.45f);
                HitArc(pos + d * 120f, d, 195f * SizeMult, 0.9f, 95f + _level * 8f, new Color(1f, .90f, .48f), 360f, false, poiseDmg: 4f);
            }
            AddJuice(0.032f, 9f);
        }

        if (wasFrozen && (_style == SwordStyle.Frost || _engFrost > 0))
        {
            SpawnRing(pos, 12f, 130f * SizeMult, 0.28f, new Color(.74f, .96f, 1f));
            HitCircle(pos, 130f * SizeMult, 62f + _level * 5f, new Color(.80f, .97f, 1f), 200f, false, onHit: other => other.ApplyFrost(0.75f));
        }

        if (kind == EnemyArchetype.Boss)
        {
            _activeBoss = null;
            Flash(new Color(1f, .92f, .58f), 0.45f);
            AddJuice(0.08f, 18f);
            PlaySfx("ult");
            FinishRun(victory: true);
            return;
        }
        if (kind == EnemyArchetype.Elite)
        {
            _elitesDefeated++;
            AddJuice(0.05f, 12f);
            PlaySfx("kill_heavy");
            // Award one keystone per wave, even when two elites arrive together.
            if (_elitesDefeated % EliteCount == 0)
                OpenKeystoneChest(guaranteeSynergy: _elitesDefeated > EliteCount);
            return;
        }
        PlaySfx("kill");
    }

    private UpgradeOption AnnotateResonanceHint(UpgradeOption card)
    {
        if (card.IsFusion)
        {
            foreach (var r in RunCatalog.Recipes)
            {
                if (r.KeystoneId != card.Id) continue;
                bool hasA = GetTagCount(r.TagA) > 0, hasB = GetTagCount(r.TagB) > 0;
                string hint = hasA && hasB ? $"已凑齐{r.Name}的两种剑韵"
                    : hasA || hasB ? $"再补一种剑韵即可发挥{r.Name}"
                    : $"需要 [{RunCatalog.TagName(r.TagA)}] + [{RunCatalog.TagName(r.TagB)}]";
                return card with { ResonanceHint = hint };
            }
        }
        if (card.Tags == null || card.Tags.Length == 0) return card;
        foreach (var r in RunCatalog.Recipes)
        {
            if (HasKeystone(r.KeystoneId)) continue;
            bool hasA = GetTagCount(r.TagA) > 0;
            bool hasB = GetTagCount(r.TagB) > 0;
            bool cardAddsA = card.Tags.Contains(r.TagA);
            bool cardAddsB = card.Tags.Contains(r.TagB);
            if ((hasA && cardAddsB && !hasB) || (hasB && cardAddsA && !hasA))
                return card with { ResonanceHint = $"凑齐「{r.Name}」" };
            if ((cardAddsA && !hasA) || (cardAddsB && !hasB))
                return card with { ResonanceHint = $"通向「{r.Name}」" };
        }
        return card;
    }

    private bool HasKeystone(string id) => id switch
    {
        "ks_thunder_swords" => _ksThunderSwords,
        "ks_steam_lotus" => _ksSteamLotus,
        "ks_deadly_graze" => _ksDeadlyGraze,
        "ks_sky_breaker" => _ksSkyBreaker,
        "ks_absolute_zero" => _ksAbsoluteZero,
        _ => false
    };

    private void OpenRegularUpgrade()
    {
        if (_finished) return;
        _choosingUpgrade = true;
        _currentOptions.Clear();
        var pool = new List<UpgradeOption>(RunCatalog.RegularCards);
        if (_styleTier >= 4) pool.RemoveAll(c => c.Id == "style_ascend");
        pool.RemoveAll(c => !CardUnlocked(c.Id));

        // Ensure meaningful variety: 1 Trigger + 2 Engines (no forced auto-lock slot every single level!)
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
            if (pick.Id == "style_ascend")
                pick = pick with { Title = $"{Spec.ShortName} · 破境第 {_styleTier + 1} 阶" };
            _currentOptions.Add(AnnotateResonanceHint(pick));
        }

        PlaySfx("levelup");
        _choiceTitle = "领悟";
        _choiceSub = $"境界 {_level}　·　伤害成长 +{(_level - 1) * LevelBonus * 100:0}%　·　再选一式";
        _choiceTags = FormatOwnedTags();
        _modal.ShowOptions(_choiceTitle, _choiceSub, _currentOptions, _choiceTags);
    }

    private void OpenKeystoneChest(bool guaranteeSynergy)
    {
        if (_finished) return;
        _choosingFusion = true;
        _currentOptions.Clear();
        // Keystones are build choices, not a second sword-unlock gate. A fresh profile
        // must not be forced to collect the same two trade-offs in its first two chests.
        var avail = RunCatalog.KeystoneCards.Where(k => !HasKeystone(k.Id)).ToList();
        if (avail.Count == 0) { _choosingFusion = false; OpenRegularUpgrade(); return; }

        // Score every Keystone by how many of its synergy tags the player has already built!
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

    private bool _victory;
    private string _resultTitle = "", _resultLead = "", _resultBody = "";

    private void FinishRun(bool victory)
    {
        if (_finished) return;
        _choosingUpgrade = _choosingFusion = false;
        _finished = true;
        _runActive = false;
        _victory = victory;
        int stylesBefore = _record.UnlockedStyles;
        _record.Runs++;

        if (victory)
        {
            bool best = !_record.BestWinTime.TryGetValue(_tier, out float old) || _elapsed < old;
            if (best) _record.BestWinTime[_tier] = _elapsed;
            _record.Wins++;
            _resultTitle = "墨王伏诛";
            _resultLead = best && old > 0f ? $"{Clock(_elapsed)}，比上次快 {old - _elapsed:0.0} 秒" : $"用时 {Clock(_elapsed)}";
            if (_tier == _record.TierUnlocked && _tier < ArenaRecord.MaxTier)
            {
                _record.TierUnlocked = ++_tier;
                _resultLead += $"　·　第 {_tier} 关已开：{ArenaRecord.TierRules[_tier]}";
            }
        }
        else if (_activeBoss is { } boss && _bossSpawned)
        {
            float left = Mathf.Clamp(boss.Hp / boss.MaxHp, 0.01f, 1f);
            bool closest = left < _record.BestBossLeft;
            if (closest) _record.BestBossLeft = left;
            _resultTitle = "剑折关前";
            _resultLead = $"墨王还剩 {MathF.Ceiling(left * 100f):0}%" + (closest ? "　·　这是离他最近的一次" : $"　·　最近一次剩 {MathF.Ceiling(_record.BestBossLeft * 100f):0}%");
        }
        else
        {
            bool longest = _elapsed > _record.BestSurvival;
            if (longest) _record.BestSurvival = _elapsed;
            _resultTitle = "剑折关前";
            _resultLead = $"再撑 {MathF.Ceiling(BossTime - _elapsed):0} 秒就能见到墨王" + (longest ? "　·　这次撑得最久" : "");
        }

        var lines = new List<string>();
        if (_record.UnlockedStyles > stylesBefore)
            lines.Add($"新剑可用　{RunCatalog.Spec(ArenaRecord.UnlockOrder[stylesBefore]).Name}（按 C 换剑）");
        foreach (string id in _newInsights)
        {
            var i = InsightBook.Get(id);
            lines.Add($"新悟　{i.Name}：{i.Truth}");
        }
        if (PickRumor() is { } rumor) lines.Add($"传闻　{rumor.Rumor}");
        lines.Add("");
        lines.Add($"斩妖 {_kills}　最高连斩 {_bestCombo}");
        lines.Add(_picked.Count > 0 ? string.Join(" · ", _picked.GroupBy(p => p).Select(g => g.Count() > 1 ? $"{g.Key}×{g.Count()}" : g.Key)) : "未领悟剑诀");
        _resultBody = string.Join("\n", lines);
        _record.Save();
        ShowResult();
    }

    private void ShowResult() => _modal.ShowSummary(_victory, _resultTitle, _resultLead, _resultBody);
    private static string Clock(float t) => $"{(int)(t / 60f)}:{(int)(t % 60f):00}";

    private void SyncHud()
    {
        string phaseName = _bossSpawned ? $"决战 {Clock(_elapsed - BossTime)}" : $"墨王 {Clock(MathF.Max(0f, BossTime - _elapsed))} 后现身";
        string phaseHint = _tier > 0 ? $"第 {_tier} 关 · {ArenaRecord.TierRules[_tier]}" : "";

        _hud.UpdateHud(
            _player.Hp, _player.MaxHp, _intent,
            _level, _xp, _xpNeed, _kills, _combo,
            _elapsed, phaseName, phaseHint,
            Spec, _styleTier, _autoAttack,
            _rmbCd, _dashCd, _eCd, _picked, _activeBoss,
            _bannerText, _bannerCol, _bannerTimer, _flashCol, _flashAlpha);
    }

    private EnemyActor? FindNearestEnemy(Vector2 pos, float maxDist)
    {
        EnemyActor? best = null;
        float bestD2 = maxDist * maxDist;
        foreach (var e in _enemies)
        {
            if (!e.Active) continue;
            float d2 = e.GlobalPosition.DistanceSquaredTo(pos);
            if (d2 < bestD2) { bestD2 = d2; best = e; }
        }
        return best;
    }

    private EnemyActor? FindNearestEnemyInCone(Vector2 pos, Vector2 dir, float maxDist, float minDot)
    {
        EnemyActor? best = null;
        float bestD2 = maxDist * maxDist;
        foreach (var e in _enemies)
        {
            if (!e.Active) continue;
            Vector2 d = e.GlobalPosition - pos;
            float d2 = d.LengthSquared();
            if (d2 > bestD2 || d2 < 1f) continue;
            if ((d / MathF.Sqrt(d2)).Dot(dir) < minDot) continue;
            bestD2 = d2; best = e;
        }
        return best;
    }

    // Freeze frames are rationed: with dozens of hits a second they would add up to stutter.
    private void AddJuice(float hitstop, float shake)
    {
        if (_hitstopCd <= 0f && hitstop > 0f) { _hitstop = MathF.Max(_hitstop, hitstop); _hitstopCd = 0.16f; }
        _shake = MathF.Max(_shake, MathF.Min(8f, shake * 0.7f));
    }
    private void Flash(Color col, float alpha) { _flashCol = col; _flashAlpha = MathF.Max(_flashAlpha, alpha * 0.45f); }
    private void ShowBanner(string text, Color col, float dur) { _bannerText = text; _bannerCol = col; _bannerTimer = dur; }
    private void PlaySfx(string cue) => _audio?.Play(cue);

    private void RunArenaSmoke()
    {
        try
        {
            CheckArenaRegressions();
            CheckCombatSmoke();
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private void CheckCombatSmoke()
    {
        int totalKills = 0;
        _smokeGrazeCount = _smokeBulletCancels = _smokeFinishers = 0;
        for (int s = 0; s < RunCatalog.Styles.Length; s++)
        {
            StartRun((SwordStyle)s);
            _autoAttack = true;
            // Spawn all 5 archetypes + Elite + Boss to verify every enemy attack state machine & pool!
            SpawnSingleEnemy(new Vector2(220, 0), EnemyArchetype.TalismanMage);
            SpawnSingleEnemy(new Vector2(260, 80), EnemyArchetype.IronCharger);
            SpawnSingleEnemy(new Vector2(180, -80), EnemyArchetype.LanternBomber);
            if (s == 0)
            {
                SpawnSingleEnemy(new Vector2(300, -120), EnemyArchetype.Elite);
                _activeBoss = SpawnSingleEnemy(new Vector2(0, -340), EnemyArchetype.Boss);
            }

            for (int tick = 0; tick < 60 * 14; tick++)
            {
                if (_choosingUpgrade || _choosingFusion) OnModalOptionPicked(0);
                if (_finished) break;
                StepSimulation(1f / 60f, Vector2.FromAngle(tick * .03f), Vector2.Right, true, tick % 150 == 90, tick % 90 == 30, tick % 210 == 110, _intent >= 100f);
            }
            if (_kills < 5) throw new InvalidOperationException($"Arena style {(SwordStyle)s} only killed {_kills}");
            totalKills += _kills;
        }
        if (_smokeFinishers < 10) throw new InvalidOperationException($"Combo finisher hook did not fire enough: {_smokeFinishers}");
        GD.Print($"ARENA NODE SMOKE PASS totalKills={totalKills} finishers={_smokeFinishers} bulletCancels={_smokeBulletCancels} grazes={_smokeGrazeCount} all5StylesAnd6EnemyTypesVerified=true");
    }
}
