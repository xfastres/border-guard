using System;
using Godot;

namespace LingguanInk;

public partial class InkHud : CanvasLayer
{
    private CombatSimulation? _sim;
    private Font _font = null!;

    private Label _hpText = null!;
    private ColorRect _hpFill = null!;
    private Label _intentText = null!;
    private ColorRect _intentFill = null!;
    private Label _xpText = null!;
    private ColorRect _xpFill = null!;
    private Label _statsLabel = null!;
    private Label _comboLabel = null!;

    // Boss bar
    private PanelContainer _bossBarPanel = null!;
    private ColorRect _bossHpFill = null!;
    private Label _bossHpLabel = null!;

    private readonly Label[] _slotNames = new Label[5];
    private readonly Label[] _slotSchoolLabels = new Label[5];
    private readonly ColorRect[] _slotCdOverlays = new ColorRect[5];
    private readonly ColorRect[] _slotAccents = new ColorRect[5];

    // Sword manual overlay (multi-school toggling per slot!)
    private PanelContainer _manualPanel = null!;
    private InkFrameOrnament _manualOrnament = null!;
    private StyleBoxFlat _manualFrame = null!, _draftFrame = null!;
    private readonly Button[,] _manualButtons = new Button[4, 3];
    private readonly Label[] _manualDescLabels = new Label[4];

    public bool ShowMeter;
    private int _shownHp = int.MinValue, _shownMax = int.MinValue, _shownIntent = int.MinValue;
    private int _shownLevel = int.MinValue, _shownXp = int.MinValue, _shownXpNext = int.MinValue;
    private int _shownCombo = int.MinValue;
    private bool _shownUlt;
    private V12SwordFeedback? _shownSwordFeedback;
    private string _shownBurstSlot = "";
    private int _shownRackReady = -1, _shownRackCapacity = -1;
    private string _shownRackText = "";
    private string _shownNext = "", _shownStats = "", _shownHint = "", _shownMode = "";
    private readonly string[] _shownSlotText = { "", "", "", "", "" };
    private readonly Color[] _shownSlotColor = new Color[5];
    private Label _manualTitle = null!, _manualHint = null!, _formula = null!, _next = null!;
    private HBoxContainer _manualTabBar = null!;
    private Button _tabBookBtn = null!, _tabSettingsBtn = null!;
    private VBoxContainer _bookTabBody = null!, _settingsTabBody = null!;
    private bool _settingsTabOpen;
    private bool _wasManualOpen;
    private PanelContainer _meterPanel = null!;
    private Label _meterText = null!;
    private VBoxContainer _labTools = null!;
    private HBoxContainer _training = null!;
    private Label _hint = null!, _mode = null!;
    private Button _numbers = null!, _shake = null!, _effects = null!;
    private readonly Button[] _perks = new Button[3];
    private Button _slow = null!, _immune = null!, _waves = null!;
    private BattleMeter? _displayed;
    private ulong _lastSample;

    private PanelContainer _endBanner = null!;
    private Label _endLabel = null!;

    public void Bind(CombatSimulation sim)
    {
        _sim = sim;
        V12ResetPresentation();
        _shownSwordFeedback = null;
        _shownIntent = _shownLevel = int.MinValue;
        string[] names = sim.V12Enabled ? ["发剑", "收剑", "身法", "御剑", "爆发"] : ["连斩", "重击", "闪避", "飞剑", "绝技"];
        for (int i = 0; i < names.Length; i++) _slotNames[i].Text = names[i];
        Refresh();
    }

    public override void _Ready()
    {
        _font = InkUiTheme.BodyFont();

        BuildTopLeftBars();
        BuildBossBar();
        BuildTopRightStats();
        BuildBottomActionBar();
        BuildManualOverlay();
        BuildMeter();
        BuildEndBanner();
    }

    private StyleBoxFlat MakeInkPanelStyle(Color border, float radius = 5f)
    {
        return InkUiTheme.MakeFlatBox(InkUiTheme.InkPaperBg, border, 2, (int)radius, 18, 13);
    }

    private Label MakeLabel(string text, int size, Color color)
    {
        var l = new Label { Text = text };
        l.AddThemeFontOverride("font", _font);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return l;
    }

    private void BuildTopLeftBars()
    {
        var box = new VBoxContainer
        {
            Position = new Vector2(22, 18),
            CustomMinimumSize = new Vector2(310, 100)
        };
        box.AddThemeConstantOverride("separation", 6);
        AddChild(box);

        // HP bar (dark ink trough + antique brass rim + vermilion ink fill)
        var hpBg = new ColorRect { CustomMinimumSize = new Vector2(304, 24), Color = new Color(0.045f, 0.042f, 0.048f, 0.92f) };
        box.AddChild(hpBg);
        InkUiTheme.AttachOrnament(hpBg, InkUiTheme.BrassDim, showPaper: false, cornerSize: 5f, inset: 0f);
        _hpFill = new ColorRect { Position = new Vector2(2, 2), Size = new Vector2(300, 20), Color = new Color(0.76f, 0.17f, 0.19f, 1f) };
        hpBg.AddChild(_hpFill);
        _hpText = MakeLabel("气血 120 / 120", 13, InkUiTheme.XuanWhite);
        _hpText.Position = new Vector2(10, 3);
        hpBg.AddChild(_hpText);

        // Q Intent bar
        var qBg = new ColorRect { CustomMinimumSize = new Vector2(304, 22), Color = new Color(0.045f, 0.042f, 0.048f, 0.92f) };
        box.AddChild(qBg);
        InkUiTheme.AttachOrnament(qBg, InkUiTheme.BrassDim, showPaper: false, cornerSize: 5f, inset: 0f);
        _intentFill = new ColorRect { Position = new Vector2(2, 2), Size = new Vector2(120, 18), Color = new Color(0.45f, 0.86f, 0.92f, 1f) };
        qBg.AddChild(_intentFill);
        _intentText = MakeLabel("剑意 55%", 13, InkUiTheme.XuanWhite);
        _intentText.Position = new Vector2(10, 1);
        qBg.AddChild(_intentText);

        // Spirit XP bar
        var xpBg = new ColorRect { CustomMinimumSize = new Vector2(304, 20), Color = new Color(0.045f, 0.042f, 0.048f, 0.92f) };
        box.AddChild(xpBg);
        InkUiTheme.AttachOrnament(xpBg, InkUiTheme.BrassDim, showPaper: false, cornerSize: 4f, inset: 0f);
        _xpFill = new ColorRect { Position = new Vector2(2, 2), Size = new Vector2(0, 16), Color = new Color(0.36f, 0.80f, 0.68f, 0.96f) };
        xpBg.AddChild(_xpFill);
        _xpText = MakeLabel("境界 Lv.1  ·  灵魄 0 / 26", 12, InkUiTheme.XuanWhite);
        // Keep labels legible over both the empty track and bright fill.
        foreach (var label in new[] { _hpText, _intentText, _xpText })
        {
            label.AddThemeColorOverride("font_outline_color", new Color(.025f, .022f, .028f, .96f));
            label.AddThemeConstantOverride("outline_size", 4);
        }
        _xpText.Position = new Vector2(10, 1);
        xpBg.AddChild(_xpText);

        _comboLabel = InkUiTheme.StyleTitle(MakeLabel("", 28, InkUiTheme.TitleGold), 28, new Color(1f, 0.84f, 0.44f));
        box.AddChild(_comboLabel);
    }

    private void BuildBossBar()
    {
        _bossBarPanel = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            OffsetLeft = -270,
            OffsetRight = 270,
            OffsetTop = 16,
            OffsetBottom = 74,
            Visible = false
        };
        _bossBarPanel.AddThemeStyleboxOverride("panel", MakeInkPanelStyle(new Color(0.95f, 0.24f, 0.28f, 0.92f)));
        AddChild(_bossBarPanel);

        var vb = new VBoxContainer();
        vb.AddThemeConstantOverride("separation", 5);
        _bossBarPanel.AddChild(vb);

        _bossHpLabel = MakeLabel("关底首领 · 墨渊镇关将", 15, new Color(1.0f, 0.86f, 0.78f));
        _bossHpLabel.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(_bossHpLabel);

        var bg = new ColorRect { CustomMinimumSize = new Vector2(500, 14), Color = new Color(0.08f, 0.04f, 0.06f, 0.95f) };
        vb.AddChild(bg);
        _bossHpFill = new ColorRect { Position = new Vector2(2, 2), Size = new Vector2(496, 10), Color = new Color(0.94f, 0.20f, 0.26f, 1f) };
        bg.AddChild(_bossHpFill);
    }

    private void BuildTopRightStats()
    {
        var panel = new PanelContainer
        {
            AnchorLeft = 1f,
            AnchorRight = 1f,
            GrowHorizontal = Control.GrowDirection.Begin, // Dynamic hints grow inward, preserving the edge gutter.
            OffsetLeft = -332,
            OffsetRight = -20,
            OffsetTop = 18,
            OffsetBottom = 74
        };
        panel.AddThemeStyleboxOverride("panel", InkUiTheme.MakeFlatBox(InkUiTheme.InkPaperBg, InkUiTheme.BrassMid, 1, 4, 14, 9));
        AddChild(panel);
        InkUiTheme.AttachOrnament(panel, InkUiTheme.BrassMid, showPaper: true, cornerSize: 8f, inset: 3f);

        var vb = new VBoxContainer();
        vb.AddThemeConstantOverride("separation", 2);
        panel.AddChild(vb);

        _statsLabel = InkUiTheme.StyleTitle(MakeLabel("斩妖 0  ·  场上妖群 0", 16, InkUiTheme.TitleGold), 16, InkUiTheme.TitleGold);
        _statsLabel.HorizontalAlignment = HorizontalAlignment.Right;
        vb.AddChild(_statsLabel);

        _hint = MakeLabel("", 13, InkUiTheme.MutedInk);
        _hint.HorizontalAlignment = HorizontalAlignment.Right;
        vb.AddChild(_hint);
        _next = MakeLabel("", 13, InkUiTheme.JadeAccent);
        _next.HorizontalAlignment = HorizontalAlignment.Right;
        vb.AddChild(_next);
    }

    private void BuildBottomActionBar()
    {
        var hbox = new HBoxContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetLeft = -298,
            OffsetRight = 298,
            OffsetTop = -76,
            OffsetBottom = -18
        };
        hbox.AddThemeConstantOverride("separation", 9);
        AddChild(hbox);

        string[] keys = { "左键", "右键 / K", "Space", "E", "Q" };
        string[] names = { "连斩", "重击", "闪避", "飞剑", "绝技" };

        for (int i = 0; i < 5; i++)
        {
            var card = new Control { CustomMinimumSize = new Vector2(116, 56) };
            hbox.AddChild(card);

            var bg = new ColorRect { Size = new Vector2(116, 56), Color = InkUiTheme.InkPaperBg };
            card.AddChild(bg);
            InkUiTheme.AttachOrnament(card, InkUiTheme.BrassDim, showPaper: true, cornerSize: 7f, inset: 2f);

            var accent = new ColorRect { Position = new Vector2(2, 2), Size = new Vector2(112, 3), Color = Colors.White };
            card.AddChild(accent);
            _slotAccents[i] = accent;

            var cd = new ColorRect { Position = new Vector2(2, 5), Size = new Vector2(112, 0), Color = new Color(0.02f, 0.02f, 0.03f, 0.76f) };
            card.AddChild(cd);
            _slotCdOverlays[i] = cd;

            var kLbl = MakeLabel(keys[i], 14, InkUiTheme.MutedInk);
            kLbl.Position = new Vector2(9, 7);
            if (i == 0) _mode = kLbl;
            card.AddChild(kLbl);

            var nLbl = InkUiTheme.StyleTitle(MakeLabel(names[i], 16, InkUiTheme.XuanWhite), 16, InkUiTheme.XuanWhite);
            nLbl.Position = new Vector2(9, 27);
            _slotNames[i] = nLbl;
            card.AddChild(nLbl);

            var sLbl = MakeLabel(i < 4 ? "回锋" : "积满释放", 13, InkUiTheme.JadeAccent);
            sLbl.Position = new Vector2(54, 29);
            if (i == 1) sLbl.Name = "HeavySlotState";
            card.AddChild(sLbl);
            _slotSchoolLabels[i] = sLbl;
        }
    }

    private void BuildManualOverlay()
    {
        _manualPanel = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -490,
            OffsetRight = 490,
            OffsetTop = -310,
            OffsetBottom = 310,
            Visible = false
        };
        _manualFrame = MakeInkPanelStyle(new Color(0.88f, 0.25f, 0.28f, 0.88f), 6f);
        _draftFrame = InkUiTheme.MakeFlatBox(InkUiTheme.InkPaperBg, new Color(.60f, .49f, .31f, .88f), 1, 6, 20, 15);
        _manualPanel.AddThemeStyleboxOverride("panel", _manualFrame);
        AddChild(_manualPanel);
        _manualOrnament = InkUiTheme.AttachOrnament(_manualPanel, InkUiTheme.BrassMid, showPaper: true, cornerSize: 15f, inset: 6f);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        _manualPanel.AddChild(root);

        _manualTitle = InkUiTheme.StyleTitle(MakeLabel("", 26, InkUiTheme.TitleGold), 26, InkUiTheme.TitleGold);
        _manualHint = MakeLabel("", 14, InkUiTheme.MutedInk);
        var heading = Row(root);
        _manualTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        heading.AddChild(_manualTitle);
        BuildMetaArchive(heading);
        root.AddChild(_manualHint);
        root.AddChild(InkUiTheme.CreateDivider(InkUiTheme.BrassMid));
        BuildGrowthPanel(root);
        _manualTools = new VBoxContainer();
        _manualTools.AddThemeConstantOverride("separation", 8);
        root.AddChild(_manualTools);

        _manualTabBar = Row(_manualTools);
        _tabBookBtn = Tool(_manualTabBar, "剑谱配招", () => { _settingsTabOpen = false; });
        _tabSettingsBtn = Tool(_manualTabBar, "自动与设置", () => { _settingsTabOpen = true; });
        _tabBookBtn.CustomMinimumSize = new Vector2(140, 34);
        _tabSettingsBtn.CustomMinimumSize = new Vector2(140, 34);

        _bookTabBody = new VBoxContainer();
        _bookTabBody.AddThemeConstantOverride("separation", 8);
        _manualTools.AddChild(_bookTabBody);

        BuildCardBook(_bookTabBody);
        _legacySlots = new VBoxContainer();
        _legacySlots.AddThemeConstantOverride("separation", 8);
        _bookTabBody.AddChild(_legacySlots);

        SwordSchool[] schools = { SwordSchool.ReturnEdge, SwordSchool.Thunder, SwordSchool.Lantern };
        for (int s = 0; s < 4; s++)
        {
            var slot = (ActionSlot)s;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            _legacySlots.AddChild(row);

            var slotLbl = MakeLabel(SwordManual.SlotName(slot), 16, new Color(0.96f, 0.94f, 0.90f));
            slotLbl.CustomMinimumSize = new Vector2(54, 38);
            slotLbl.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(slotLbl);

            for (int k = 0; k < 3; k++)
            {
                var school = schools[k];
                var btn = new Button { Text = SwordManual.SchoolName(school), CustomMinimumSize = new Vector2(110, 48) };
                btn.AddThemeColorOverride("font_disabled_color", new Color(.62f, .68f, .76f));
                btn.FocusMode = Control.FocusModeEnum.None;
                btn.TooltipText = SwordManual.EffectHint(slot, school);
                btn.AddThemeFontOverride("font", _font);
                btn.AddThemeFontSizeOverride("font_size", 14);
                btn.Pressed += () =>
                {
                    if (_sim == null) return;
                    _sim.Select(slot, school);
                    Refresh();
                };
                row.AddChild(btn);
                _manualButtons[s, k] = btn;
            }

            var desc = MakeLabel("", 14, new Color(0.84f, 0.88f, 0.94f));
            desc.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            desc.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(desc);
            _manualDescLabels[s] = desc;
        }

        _formula = MakeLabel("", 14, new Color(.70f, .92f, .88f));
        _formula.Name = "SwordBookFormula";
        _bookTabBody.AddChild(_formula);
        _training = Row(_bookTabBody);
        string[] perks = { "淬锋  ·  伤害 +18%", "展弧  ·  范围 +12%", "养元  ·  上限 +15，回 40 血" };
        for (int i = 0; i < perks.Length; i++)
        {
            int k = i;
            _perks[i] = Tool(_training, perks[i], () => _sim?.Cultivate(k));
        }
        _labTools = new VBoxContainer();
        _labTools.AddThemeConstantOverride("separation", 8);
        _bookTabBody.AddChild(_labTools);
        var presets = Row(_labTools);
        string[] names = { "回锋", "鸣雷", "燃灯", "九霄雷剑", "焚天剑阵", "天雷地火" };
        for (int i = 0; i < names.Length; ++i)
        {
            int index = i + 1;
            Tool(presets, $"{index}   {names[i]}", () => _sim?.ApplyPreset(index));
        }
        var controls = Row(_labTools);
        _slow = Tool(controls, "", () => { if (_sim != null) _sim.Slow = !_sim.Slow; });
        _immune = Tool(controls, "", () => { if (_sim != null) _sim.Invincible = !_sim.Invincible; });
        _waves = Tool(controls, "", () => { if (_sim != null) _sim.Reinforcements = !_sim.Reinforcements; });
        var packs = Row(_labTools);
        foreach (int count in new[] { 0, 50, 100, 200 })
            Tool(packs, count == 0 ? "清场重置" : $"重置  ·  {count} 只", () => _sim?.PracticePack(count));
        Tool(packs, "B   召首领", () => _sim?.SummonBossNow());

        _settingsTabBody = new VBoxContainer { Visible = false };
        _settingsTabBody.AddThemeConstantOverride("separation", 10);
        _manualTools.AddChild(_settingsTabBody);

        _settingsTabBody.AddChild(MakeLabel("自动施法开关（开启后自动释放，手动按键随时抢先；T 键可快速切换自动普攻）", 14, new Color(.84f, .90f, .96f)));
        BuildAutoSwitches(_settingsTabBody);

        _settingsTabBody.AddChild(MakeLabel("画面与反馈", 14, new Color(.84f, .90f, .96f)));
        var display = Row(_settingsTabBody);
        _effects = Tool(display, "", () => { if (_sim != null) _sim.World.LowVfx = !_sim.World.LowVfx; });
        _numbers = Tool(display, "", () => _sim?.World.CycleNumbers());
        _shake = Tool(display, "", () => { if (_sim != null) _sim.World.ReduceShake = !_sim.World.ReduceShake; });

        _settingsTabBody.AddChild(MakeLabel("按键速查", 14, new Color(.84f, .90f, .96f)));
        var keyBox = new PanelContainer();
        keyBox.AddThemeStyleboxOverride("panel", DecisionFrame(new Color(.06f, .075f, .105f, .85f), new Color(.22f, .28f, .36f, .8f), 6));
        var keyVbox = new VBoxContainer();
        keyVbox.AddThemeConstantOverride("separation", 5);
        keyBox.AddChild(keyVbox);
        keyVbox.AddChild(MakeLabel("战斗：WASD 移动  ·  左键/J 连斩  ·  右键/K 重击  ·  空格 闪避  ·  E 飞剑  ·  Q 绝技  ·  T 切换自动连斩", 14, new Color(.92f, .95f, .98f)));
        keyVbox.AddChild(MakeLabel("交互与调试：F 场景交互（残简/寒泉/烽台） ·  F3 战斗监控  ·  F4 演武场  ·  R 重开本局  ·  Tab/Esc 返回", 13, new Color(.70f, .78f, .86f)));
        keyVbox.AddChild(MakeLabel("剑谱键盘：↑↓ 选诀  ·  ←→ 预览槽位  ·  Enter 装入  ·  Backspace 卸下  ·  Shift+←/→ 同槽调序", 13, new Color(.70f, .78f, .86f)));
        _settingsTabBody.AddChild(keyBox);

        var closeBtn = Tool(_manualTools, "返回战斗  ( Tab / Esc )", () => { if (_sim != null) _sim.World.ManualOpen = false; });
        closeBtn.CustomMinimumSize = new Vector2(0, 36);
        QuietDecisionButton(closeBtn);
    }

    private static HBoxContainer Row(VBoxContainer parent)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        parent.AddChild(row);
        return row;
    }

    private Button Tool(Container row, string text, Action action)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(120, 38),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
        button.AddThemeColorOverride("font_disabled_color", new Color(.62f, .68f, .76f));
        button.AddThemeFontOverride("font", _font);
        button.AddThemeFontSizeOverride("font_size", 15);
        button.Pressed += () => { action(); Refresh(); };
        row.AddChild(button);
        return button;
    }

    private void BuildMeter()
    {
        _meterPanel = new PanelContainer { AnchorLeft = 1, AnchorRight = 1, OffsetLeft = -430,
            OffsetRight = -12, OffsetTop = 96, Visible = false };
        _meterPanel.AddThemeStyleboxOverride("panel", MakeInkPanelStyle(new Color(.36f,.68f,.72f,.65f)));
        _meterText = MakeLabel("", 14, new Color(.82f,.94f,.96f));
        _meterPanel.AddChild(_meterText);
        AddChild(_meterPanel);
    }

    private void RefreshMeter(CombatSimulation sim)
    {
        _meterPanel.Visible = ShowMeter && !sim.World.ManualOpen;
        if (!_meterPanel.Visible) return;
        ulong now = Time.GetTicksMsec();
        if (now - _lastSample < 180 && _displayed == sim.Meter) return;
        _displayed = sim.Meter;
        _lastSample = now;
        var m = sim.Meter;
        float sec = Mathf.Max(.01f, sim.World.ElapsedTime);
        var fps = Engine.GetFramesPerSecond();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"{fps:0} FPS    {m.FrameStats()}");
        sb.AppendLine($"{sim.World.ElapsedTime:F1} 秒    入场 {m.Spawned}    承伤 {m.Taken:F0}");
        sb.AppendLine($"存活 {m.Alive}    峰值 {m.Peak}    {m.Trend()}");
        sb.AppendLine($"有效伤害 {m.Total/sec:F0}/秒    斩妖 {sim.World.KillCount/sec:F1}/秒");
        sb.AppendLine("来源        手动/自动    伤害   其中自动   击杀");
        for (int i = 0; i < HitSources.Count; ++i)
        {
            if (m.Damage[i] <= 0f && m.Casts[i] == 0) continue;
            bool castable = i <= (int)HitSource.Fault || i == (int)HitSource.Counter;
            string casts = castable ? $"{m.Casts[i] - m.Automatic[i]}/{m.Automatic[i]}" : "—";
            sb.AppendLine($"{HitSources.Names[i],-6} {casts,7} {m.Damage[i],7:F0} {m.AutoDamage[i],7:F0} {m.Kills[i],3}");
        }
        string Miss(int missed, int total) => total == 0 ? "—" : $"{100f * missed / total:F0}%";
        sb.AppendLine($"来源合计 {m.ChannelSum():F0}    总有效 {m.Total:F0}");
        if (sim.V12Enabled)
            sb.AppendLine($"有剑可收 {m.HeavyReady:F1}s   有游剑可改 {m.FlyingReady:F1}s");
        else
        {
            sb.AppendLine($"空放   普 {Miss(m.LightMisses,m.Casts[0])}   重 {Miss(m.Misses[1],m.Finished[1])}   飞 {Miss(m.Misses[3],m.Finished[3])}");
            sb.AppendLine($"就绪未用   重击 {m.HeavyReady:F1}s   飞剑 {m.FlyingReady:F1}s");
        }
        if (m.Interval > 0) sb.AppendLine($"最近两次起阵间隔 {m.Interval:F1}s");
        if (m.PackSize > 0) sb.AppendLine(m.ClearTime > 0 ? $"清场 {m.ClearTime:F2}s" : $"固定敌群 {m.PackSize} 只");
        sb.Append("持续连锁含灼烧、火圈、火莲和传导");
        _meterText.Text = sb.ToString();
    }

    private void BuildEndBanner()
    {
        _endBanner = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.42f,
            AnchorBottom = 0.42f,
            OffsetLeft = -270,
            OffsetRight = 270,
            OffsetTop = -54,
            OffsetBottom = 54,
            Visible = false
        };
        _endBanner.AddThemeStyleboxOverride("panel", MakeInkPanelStyle(new Color(0.95f, 0.25f, 0.28f, 0.95f), 8f));
        AddChild(_endBanner);

        _endLabel = MakeLabel("", 22, new Color(1f, 0.90f, 0.78f));
        _endLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _endLabel.VerticalAlignment = VerticalAlignment.Center;
        var content = new VBoxContainer();
        content.AddChild(_endLabel);
        _endBanner.AddChild(content);
        BuildJournal(content);
    }

    // The label reports the same charge used by the real K action, never a second resource.
    internal static string HeavySlotStatus(CombatSimulation sim)
    {
        float cooldown = sim.World.Hero.HeavyCooldown;
        if (cooldown > 0f) return $"{cooldown:F1}s";
        if (sim.SwordWindReady) return "风卷";
        if (sim.EmberReady) return "引火";
        if (sim.ThunderReady) return "雷爆";
        return sim.RecallReady ? "回剑" : "就绪";
    }

    private string RackText(V12SwordRack rack)
    {
        int ready=rack.Ready, capacity=rack.Capacity;
        if (ready != _shownRackReady || capacity != _shownRackCapacity)
        {
            _shownRackReady=ready; _shownRackCapacity=capacity;
            _shownRackText=$"{ready}/{capacity} 剑";
        }
        return _shownRackText;
    }

    public void Refresh()
    {
        if (_sim == null) return;
        var w = _sim.World;
        var h = w.Hero;

        float hpPct = Mathf.Clamp(h.Hp / h.MaxHp, 0f, 1f);
        _hpFill.Size = new Vector2(300f * hpPct, 20f);
        int hp = Mathf.CeilToInt(h.Hp);
        int maxHp = Mathf.CeilToInt(h.MaxHp);
        if (hp != _shownHp || maxHp != _shownMax)
        {
            _shownHp = hp;
            _shownMax = maxHp;
            _hpText.Text = $"气血 {hp} / {maxHp}";
        }

        float intentPct = Mathf.Clamp(h.Intent / h.MaxIntent, 0f, 1f);
        _intentFill.Size = new Vector2(300f * intentPct, 18f);
        bool v12 = _sim.V12Enabled;
        var swordFeedback = v12 ? _sim.V12GetSwordFeedback() : default;
        bool ultReady = v12 ? swordFeedback.Burst == V12BurstStatus.Ready : h.Intent >= h.MaxIntent;
        int intentShown = Mathf.FloorToInt(intentPct * 100f);
        _intentFill.Color = ultReady ? new Color(1.0f, 0.82f, 0.30f, 1f) : SwordManual.SchoolPrimary(w.Manual.Primary(ActionSlot.Light));

        if (v12)
        {
            if (_shownSwordFeedback != swordFeedback)
            {
                _shownSwordFeedback = swordFeedback;
                _intentText.Text = swordFeedback.BurstDetail;
                _shownBurstSlot = swordFeedback.BurstSlotText;
            }
        }
        else if (ultReady != _shownUlt || intentShown != _shownIntent)
        {
            _shownUlt = ultReady;
            _shownIntent = intentShown;
            _intentText.Text = ultReady ? "剑意已满    Q  万剑归宗" : $"剑意 {intentShown}%";
        }

        float xpPct = Mathf.Clamp(h.Xp / Mathf.Max(1f, h.XpToNext), 0f, 1f);
        _xpFill.Size = new Vector2(300f * xpPct, 16f);
        int xp = Mathf.FloorToInt(h.Xp);
        int xpNext = Mathf.RoundToInt(h.XpToNext);
        if (h.Level != _shownLevel || xp != _shownXp || xpNext != _shownXpNext)
        {
            _shownLevel = h.Level;
            _shownXp = xp;
            _shownXpNext = xpNext;
            _xpText.Text = $"{(v12 ? "本局等级" : "境界")} Lv.{h.Level}  ·  灵魄 {xp} / {xpNext}";
        }

        string statsText, hintText, nextText;
        if (_sim.V12Enabled)
        {
            statsText = _sim.Lab ? "演武场 · F4 返回" : _sim.V12TideStatus;
            V12FitObjective();
            (hintText,nextText) = V12BattleCopy(_sim,swordFeedback);
        }
        else
        {
            string bossHint = w.ActiveBoss != null
                ? "首领激战中！"
                : w.BossSpawned ? "已破关" : $"距首领 {Math.Max(0, w.KillsToBoss - w.KillCount)} 斩";
            if (_sim.Journey != null) bossHint = _sim.JourneyStatus;
            statsText = _sim.Lab ? $"演武场    场上 {w.Enemies.Count}    F4 返回" : bossHint;
            hintText = _sim.Lab ? "Tab 调整敌群    1–6 换谱    B 首领"
                : _sim.GrowthPending > 0 ? $"Tab  继续参悟  ×{_sim.GrowthPending}"
                : _sim.Insight > 0 ? $"Tab  选新剑诀    悟道 ×{_sim.Insight}"
                : w.ElapsedTime < 9f ? "WASD 移动    空格闪避    Tab 剑谱" : "Tab  剑谱与操作";
            if (_sim.Journey != null && !_sim.World.ManualOpen && _sim.JourneyHint.Length > 0) hintText += "    ·    " + _sim.JourneyHint;
            nextText = _sim.Next is Technique next
                ? $"第四斩 · {Formation.Name(next)}  " + (_sim.TechniqueCooldown > 0 ? $"{_sim.TechniqueCooldown:F1}s" : "就绪")
                : w.Manual.CardsActive ? "剑谱装有两派，第四斩可引阵" : "飞剑装入两派剑诀，第四斩起阵";
        }
        if (statsText != _shownStats) { _shownStats = statsText; _statsLabel.Text = statsText; }
        if (hintText != _shownHint) { _shownHint = hintText; _hint.Text = hintText; }
        _hint.Visible = !v12 || hintText.Length != 0;
        _hint.Modulate = _sim.Insight > 0 && !_sim.Lab ? new Color(1.45f, 1.22f, .66f) : Colors.White;
        _next.Visible = (v12 ? nextText.Length != 0 : _sim.Next != null) && !w.ManualOpen;
        if (nextText != _shownNext)
        {
            _shownNext = nextText;
            _next.Text = nextText;
        }
        string modeText = !_sim.V12Enabled && _sim.AutoSlash ? "左键/J · 自动" : "左键/J";
        if (modeText != _shownMode) { _shownMode = modeText; _mode.Text = modeText; }
        RefreshMeter(_sim);
        int comboShown = w.ComboKills >= 5 ? w.ComboKills : 0;
        if (comboShown != _shownCombo)
        {
            _shownCombo = comboShown;
            _comboLabel.Text = comboShown > 0 ? $"{comboShown} 连斩！" : "";
        }

        // Boss HP bar
        if (w.ActiveBoss != null && !w.ActiveBoss.Dead)
        {
            V12FitBossPanel(v12);
            _bossBarPanel.Visible = true;
            float bp = Mathf.Clamp(w.ActiveBoss.Hp / w.ActiveBoss.MaxHp, 0f, 1f);
            _bossHpFill.Size = new Vector2((_v12CompactBoss==true?288f:496f) * bp, _v12CompactBoss==true?4f:10f);
            string phase = bp < 0.5f ? "【狂怒二阶】" : "";
            _bossHpLabel.Text = $"关底首领 · 墨渊镇关将 {phase}  ({Mathf.CeilToInt(w.ActiveBoss.Hp)} / {Mathf.CeilToInt(w.ActiveBoss.MaxHp)})";
        }
        else
        {
            _bossBarPanel.Visible = false;
        }

        // Bottom 5 action cards
        Span<float> cdRatios = stackalloc float[]
        {
            0f,
            Mathf.Clamp(h.HeavyCooldown / (h.HeavyMaxCooldown * h.CooldownMult), 0f, 1f),
            Mathf.Clamp(h.DashCooldown / (h.DashMaxCooldown * h.CooldownMult), 0f, 1f),
            Mathf.Clamp(h.FlyingCooldown / (h.FlyingMaxCooldown * h.CooldownMult), 0f, 1f),
            ultReady ? 0f : (1f - intentPct)
        };

        if (_sim.V12Enabled)
        {
            cdRatios[1] = _sim.V12Swords.LongRecallProgress;
            cdRatios[3] = 0;
        }
        for (int i = 0; i < 5; i++)
        {
            Color col = i < 4
                ? SwordManual.SchoolPrimary(w.Manual.Primary((ActionSlot)i))
                : (ultReady ? new Color(1f, 0.84f, 0.32f) : new Color(0.50f, 0.56f, 0.68f));
            _slotAccents[i].Color = col;
            _slotCdOverlays[i].Size = new Vector2(112f, 50f * cdRatios[i]);
            // Keep the accent in its equipped school's color. Only the qualified K text changes.
            Color lblCol = i == 1 && _sim.SwordWindReady ? new Color(0.94f, 0.91f, 0.78f) : col;
            if (lblCol != _shownSlotColor[i])
            {
                _shownSlotColor[i] = lblCol;
                _slotSchoolLabels[i].AddThemeColorOverride("font_color", lblCol);
            }
            string slotText = _sim.V12Enabled ? i switch
            {
                0 => RackText(_sim.V12Swords),
                1 => _sim.V12Swords.Anchored > 0 ? "长按全收" : "回剑",
                3 => _sim.V12Swords.Roaming > 0 ? "可改向" : "无游剑",
                4 => _shownBurstSlot,
                _ => cdRatios[i] <= 0f ? "就绪" : $"{h.DashCooldown:F1}s"
            } : i switch
            {
                0 => w.Manual.FormatSlotSchools(ActionSlot.Light),
                1 => HeavySlotStatus(_sim),
                4 => ultReady ? "就绪" : $"{intentShown}%",
                _ when cdRatios[i] <= 0f => "就绪",
                _ => $"{(i == 2 ? h.DashCooldown : h.FlyingCooldown):F1}s"
            };
            if (slotText != _shownSlotText[i])
            {
                _shownSlotText[i] = slotText;
                _slotSchoolLabels[i].Text = slotText;
            }
        }

        // Sword manual overlay
        bool openNow = w.ManualOpen && !w.GameOver && !w.Victory;
        if (openNow && !_wasManualOpen) { _settingsTabOpen = false; _hoverSlot = null; }
        _wasManualOpen = openNow;
        _manualPanel.Visible = openNow;
        if (_manualPanel.Visible)
        {
            _bookTabBody.Visible = !_settingsTabOpen;
            _settingsTabBody.Visible = _settingsTabOpen;
            StyleManualTab(_tabBookBtn, !_settingsTabOpen);
            StyleManualTab(_tabSettingsBtn, _settingsTabOpen);
            _effects.Text = w.LowVfx ? "F2  精简特效" : "F2  完整特效";
            _numbers.Text = "F6  伤害数字 · " + (!w.ShowNumbers ? "关闭" : w.DetailedNumbers ? "完整" : "精简");
            _shake.Text = w.ReduceShake ? "F7  轻微震动" : "F7  标准震动";
            _labTools.Visible = _sim.Lab;
            _training.Visible = !_sim.Lab && !_sim.GrowthActive;
            _manualTitle.Text = _sim.Lab ? "演武场  ·  六套剑谱自由试招" : $"剑谱  ·  悟道 {_sim.Insight}";
            _manualHint.Text = _sim.Lab ? "换诀或切预设将重开本轮并清零统计 · F4 返回原对局"
                : "点「学」消耗 1 点悟道。◆ 已装备，○ 可装入。每槽至少留一诀。";
            if (_sim.GrowthActive)
            {
                _manualTitle.Text = $"剑谱  ·  灵砂 {_sim.GrowthShards}";
                _manualHint.Text = _settingsTabOpen
                    ? "可独立切换各技能自动释放与画面反馈 · 按 Tab 或 Esc 返回战斗"
                    : "先在下方选中已习得的剑诀，再点击上方任意动作槽位即可免费装卸";
            }
            _manualTitle.Text += _sim.AutoSlash ? "     (自动连斩: 开)" : "     (自动连斩: 关)";
            _formula.Text = (w.Manual.CardsActive ? "" :
                "飞剑双诀：回锋×鸣雷 收网 / 回锋×燃灯 驻阵 / 鸣雷×燃灯 直线爆发\n")
                + _next.Text + $"   ·   当前伤害 ×{h.DamageMult:F2}   范围 ×{h.RangeMult:F2}";
            RefreshAutoSwitches(_sim);
            _slow.Text = _sim.Slow ? "慢放  ×0.25" : "正常  ×1";
            _immune.Text = _sim.Invincible ? "无敌  开" : "无敌  关";
            _waves.Text = _sim.Reinforcements ? "刷怪  开" : "刷怪  关";
            for (int i = 0; i < 3; i++) _perks[i].Disabled = _sim.Insight == 0 || (i == 1 && h.RangeMult >= 1.6f);
            SwordSchool[] schools = { SwordSchool.ReturnEdge, SwordSchool.Thunder, SwordSchool.Lantern };
            for (int s = 0; s < 4; s++)
            {
                var slot = (ActionSlot)s;
                string summary = "";
                for (int k = 0; k < 3; k++)
                {
                    bool active = w.Manual.Has(slot, schools[k]);
                    Color sc = SwordManual.SchoolPrimary(schools[k]);
                    var btn = _manualButtons[s, k];
                    bool known = _sim.Learned(slot, schools[k]);
                    btn.Disabled = !known && (_sim.GrowthActive || _sim.Insight == 0);
                    btn.Text = (active ? "◆ " : known ? "○ " : "学  ") + SwordManual.SchoolName(schools[k]);
                    btn.Modulate = active ? sc : Colors.White;

                    if (active)
                        summary += (summary.Length > 0 ? " + " : "") + SwordManual.EffectHint(slot, schools[k]);
                }
                _manualDescLabels[s].Text = summary;
            }
        }

        if (_manualPanel.Visible) { UpdateCardBook(_sim); RefreshGrowthPanel(_sim); }

        // End banner (Victory or GameOver)
        if (w.Victory)
        {
            _endBanner.Visible = true;
            _endLabel.Text = $"破关凯旋！共斩妖 {w.KillCount} 只 · 境界 Lv.{h.Level}\n按 R 立即再战一局";
        }
        else if (w.GameOver)
        {
            _endBanner.Visible = true;
            _endLabel.Text = $"剑断身陨 · 斩妖 {w.KillCount} 只 · 境界 Lv.{h.Level}\n按 R 立即重战";
        }
        else
        {
            _endBanner.Visible = false;
        }
        if (_sim.V12Enabled) _endBanner.Visible = false;
        RefreshJournal();
        RefreshMetaArchive();
    }
}
