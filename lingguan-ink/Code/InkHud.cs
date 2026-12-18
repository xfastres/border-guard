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

    private readonly Label[] _slotSchoolLabels = new Label[5];
    private readonly ColorRect[] _slotCdOverlays = new ColorRect[5];
    private readonly ColorRect[] _slotAccents = new ColorRect[5];

    // Sword manual overlay (multi-school toggling per slot!)
    private PanelContainer _manualPanel = null!;
    private readonly Button[,] _manualButtons = new Button[4, 3];
    private readonly Label[] _manualDescLabels = new Label[4];

    public bool ShowMeter;
    private int _shownHp = int.MinValue, _shownMax = int.MinValue, _shownIntent = int.MinValue;
    private int _shownLevel = int.MinValue, _shownXp = int.MinValue, _shownXpNext = int.MinValue;
    private int _shownKills = int.MinValue, _shownAlive = int.MinValue, _shownCombo = int.MinValue;
    private bool _shownUlt, _shownAuto, _shownLab, _shownLow, _shownNumbers = true, _shownShake;
    private string _shownNext = "";
    private Label _manualTitle = null!, _manualHint = null!, _formula = null!, _next = null!;
    private PanelContainer _meterPanel = null!;
    private Label _meterText = null!;
    private VBoxContainer _labTools = null!;
    private HBoxContainer _training = null!;
    private Label _hint = null!, _mode = null!;
    private readonly Button[] _perks = new Button[3];
    private Button _assist = null!, _slow = null!, _immune = null!, _waves = null!;
    private BattleMeter? _displayed;
    private ulong _lastSample;

    private PanelContainer _endBanner = null!;
    private Label _endLabel = null!;

    public void Bind(CombatSimulation sim)
    {
        _sim = sim;
        Refresh();
    }

    public override void _Ready()
    {
        var sf = new SystemFont();
        sf.FontNames = new[] { "Microsoft YaHei UI", "KaiTi", "SimHei", "Noto Sans CJK SC" };
        _font = sf;

        BuildTopLeftBars();
        BuildBossBar();
        BuildTopRightStats();
        BuildBottomActionBar();
        BuildManualOverlay();
        BuildMeter();
        BuildEndBanner();
    }

    private StyleBoxFlat MakeInkPanelStyle(Color border, float radius = 6f)
    {
        return new StyleBoxFlat
        {
            BgColor = new Color(0.045f, 0.052f, 0.078f, 0.90f),
            BorderColor = border,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            BorderWidthTop = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = (int)radius,
            CornerRadiusTopRight = (int)radius,
            CornerRadiusBottomLeft = (int)radius,
            CornerRadiusBottomRight = (int)radius,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 10,
            ContentMarginBottom = 10
        };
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

        // HP bar
        var hpBg = new ColorRect { CustomMinimumSize = new Vector2(300, 22), Color = new Color(0.05f, 0.05f, 0.08f, 0.88f) };
        box.AddChild(hpBg);
        _hpFill = new ColorRect { Position = new Vector2(2, 2), Size = new Vector2(296, 18), Color = new Color(0.86f, 0.19f, 0.24f, 1f) };
        hpBg.AddChild(_hpFill);
        _hpText = MakeLabel("气血 120 / 120", 13, new Color(0.96f, 0.95f, 0.94f));
        _hpText.Position = new Vector2(10, 2);
        hpBg.AddChild(_hpText);

        // Q Intent bar
        var qBg = new ColorRect { CustomMinimumSize = new Vector2(300, 18), Color = new Color(0.05f, 0.05f, 0.08f, 0.88f) };
        box.AddChild(qBg);
        _intentFill = new ColorRect { Position = new Vector2(2, 2), Size = new Vector2(120, 14), Color = new Color(0.45f, 0.86f, 0.92f, 1f) };
        qBg.AddChild(_intentFill);
        _intentText = MakeLabel("剑意 55%", 12, new Color(0.92f, 0.96f, 1f));
        _intentText.Position = new Vector2(10, 0);
        qBg.AddChild(_intentText);

        // Spirit XP bar
        var xpBg = new ColorRect { CustomMinimumSize = new Vector2(300, 16), Color = new Color(0.05f, 0.05f, 0.08f, 0.88f) };
        box.AddChild(xpBg);
        _xpFill = new ColorRect { Position = new Vector2(2, 2), Size = new Vector2(0, 12), Color = new Color(0.42f, 0.94f, 0.80f, 0.95f) };
        xpBg.AddChild(_xpFill);
        _xpText = MakeLabel("境界 Lv.1  ·  灵魄 0 / 26", 11, new Color(0.88f, 0.98f, 0.94f));
        _xpText.Position = new Vector2(10, 0);
        xpBg.AddChild(_xpText);

        _comboLabel = MakeLabel("", 24, new Color(1f, 0.82f, 0.38f));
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
            OffsetLeft = -475,
            OffsetRight = -20,
            OffsetTop = 18,
            OffsetBottom = 74
        };
        panel.AddThemeStyleboxOverride("panel", MakeInkPanelStyle(new Color(0.28f, 0.32f, 0.42f, 0.65f)));
        AddChild(panel);

        var vb = new VBoxContainer();
        vb.AddThemeConstantOverride("separation", 2);
        panel.AddChild(vb);

        _statsLabel = MakeLabel("斩妖 0  ·  场上妖群 0", 15, new Color(0.94f, 0.95f, 0.98f));
        _statsLabel.HorizontalAlignment = HorizontalAlignment.Right;
        vb.AddChild(_statsLabel);

        _hint = MakeLabel("", 12, new Color(0.68f, 0.74f, 0.85f));
        _hint.HorizontalAlignment = HorizontalAlignment.Right;
        vb.AddChild(_hint);
        _next = MakeLabel("", 14, new Color(.6f,.93f,.89f));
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
            OffsetLeft = -345,
            OffsetRight = 345,
            OffsetTop = -92,
            OffsetBottom = -18
        };
        hbox.AddThemeConstantOverride("separation", 12);
        AddChild(hbox);

        string[] keys = { "左键 / J", "第四斩 / 右键 K", "Space", "协攻 / E", "Q" };
        string[] names = { "四连斩", "破阵重击", "御风闪步", "灵剑齐发", "万剑归宗" };

        for (int i = 0; i < 5; i++)
        {
            var card = new Control { CustomMinimumSize = new Vector2(128, 70) };
            hbox.AddChild(card);

            var bg = new ColorRect { Size = new Vector2(128, 70), Color = new Color(0.05f, 0.058f, 0.088f, 0.88f) };
            card.AddChild(bg);

            var accent = new ColorRect { Position = new Vector2(0, 0), Size = new Vector2(128, 4), Color = Colors.White };
            card.AddChild(accent);
            _slotAccents[i] = accent;

            var cd = new ColorRect { Position = new Vector2(0, 4), Size = new Vector2(128, 0), Color = new Color(0.02f, 0.02f, 0.04f, 0.72f) };
            card.AddChild(cd);
            _slotCdOverlays[i] = cd;

            var kLbl = MakeLabel(keys[i], 11, new Color(0.64f, 0.70f, 0.82f));
            kLbl.Position = new Vector2(9, 7);
            if (i == 0) _mode = kLbl;
            card.AddChild(kLbl);

            var nLbl = MakeLabel(names[i], 15, new Color(0.95f, 0.96f, 0.99f));
            nLbl.Position = new Vector2(9, 24);
            card.AddChild(nLbl);

            var sLbl = MakeLabel(i < 4 ? "回锋" : "积满释放", 12, new Color(0.75f, 0.95f, 0.95f));
            sLbl.Position = new Vector2(9, 47);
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
            OffsetLeft = -480,
            OffsetRight = 480,
            OffsetTop = -310,
            OffsetBottom = 310,
            Visible = false
        };
        _manualPanel.AddThemeStyleboxOverride("panel", MakeInkPanelStyle(new Color(0.88f, 0.25f, 0.28f, 0.88f), 10f));
        AddChild(_manualPanel);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 13);
        _manualPanel.AddChild(root);

        _manualTitle = MakeLabel("", 25, new Color(1f,.86f,.60f));
        _manualHint = MakeLabel("", 15, new Color(.81f,.88f,.95f));
        root.AddChild(_manualTitle);
        root.AddChild(_manualHint);

        SwordSchool[] schools = { SwordSchool.ReturnEdge, SwordSchool.Thunder, SwordSchool.Lantern };
        for (int s = 0; s < 4; s++)
        {
            var slot = (ActionSlot)s;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 10);
            root.AddChild(row);

            var slotLbl = MakeLabel(SwordManual.SlotName(slot), 16, new Color(0.96f, 0.94f, 0.90f));
            slotLbl.CustomMinimumSize = new Vector2(54, 38);
            slotLbl.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(slotLbl);

            for (int k = 0; k < 3; k++)
            {
                var school = schools[k];
                var btn = new Button { Text = SwordManual.SchoolName(school), CustomMinimumSize = new Vector2(110, 48) };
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

        _formula = MakeLabel("", 16, new Color(.72f,.95f,.91f));
        root.AddChild(_formula);
        _training = Row(root);
        string[] perks = { "淬锋  ·  伤害 +18%", "展弧  ·  范围 +12%", "养元  ·  上限 +15，回 40 血" };
        for (int i = 0; i < perks.Length; i++)
        {
            int k = i;
            _perks[i] = Tool(_training, perks[i], () => _sim?.Cultivate(k));
        }
        _labTools = new VBoxContainer();
        _labTools.AddThemeConstantOverride("separation", 9);
        root.AddChild(_labTools);
        var presets = Row(_labTools);
        string[] names = { "回锋", "鸣雷", "燃灯", "九霄雷剑", "焚天剑阵", "天雷地火" };
        for (int i = 0; i < names.Length; ++i)
        {
            int index = i + 1;
            Tool(presets, $"{index}   {names[i]}", () => _sim?.ApplyPreset(index));
        }
        var controls = Row(_labTools);
        _assist = Tool(controls, "", () => { if (_sim != null) _sim.Assist = !_sim.Assist; });
        _slow = Tool(controls, "", () => { if (_sim != null) _sim.Slow = !_sim.Slow; });
        _immune = Tool(controls, "", () => { if (_sim != null) _sim.Invincible = !_sim.Invincible; });
        _waves = Tool(controls, "", () => { if (_sim != null) _sim.Reinforcements = !_sim.Reinforcements; });
        var packs = Row(_labTools);
        foreach (int count in new[] { 0, 50, 100, 200 })
            Tool(packs, count == 0 ? "清场重置" : $"重置  ·  {count} 只", () => _sim?.PracticePack(count));
        Tool(packs, "B   召首领", () => _sim?.SummonBossNow());
        Tool(root, "合上剑谱    /    Tab", () => { if (_sim != null) _sim.World.ManualOpen = false; });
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
            bool castable = i <= (int)HitSource.Fault;
            string casts = castable ? $"{m.Casts[i] - m.Automatic[i]}/{m.Automatic[i]}" : "—";
            sb.AppendLine($"{HitSources.Names[i],-6} {casts,7} {m.Damage[i],7:F0} {m.AutoDamage[i],7:F0} {m.Kills[i],3}");
        }
        string Miss(int missed, int total) => total == 0 ? "—" : $"{100f * missed / total:F0}%";
        sb.AppendLine($"来源合计 {m.ChannelSum():F0}    总有效 {m.Total:F0}");
        sb.AppendLine($"空放   普 {Miss(m.LightMisses,m.Casts[0])}   重 {Miss(m.Misses[1],m.Finished[1])}   飞 {Miss(m.Misses[3],m.Finished[3])}");
        sb.AppendLine($"就绪未用   重击 {m.HeavyReady:F1}s   飞剑 {m.FlyingReady:F1}s");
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
        _endBanner.AddChild(_endLabel);
    }

    public void Refresh()
    {
        if (_sim == null) return;
        var w = _sim.World;
        var h = w.Hero;

        float hpPct = Mathf.Clamp(h.Hp / h.MaxHp, 0f, 1f);
        _hpFill.Size = new Vector2(296f * hpPct, 18f);
        int hp = Mathf.CeilToInt(h.Hp);
        int maxHp = Mathf.CeilToInt(h.MaxHp);
        if (hp != _shownHp || maxHp != _shownMax)
        {
            _shownHp = hp;
            _shownMax = maxHp;
            _hpText.Text = $"气血 {hp} / {maxHp}";
        }

        float intentPct = Mathf.Clamp(h.Intent / h.MaxIntent, 0f, 1f);
        _intentFill.Size = new Vector2(296f * intentPct, 14f);
        bool ultReady = h.Intent >= h.MaxIntent;
        int intentShown = Mathf.FloorToInt(intentPct * 100f);
        _intentFill.Color = ultReady ? new Color(1.0f, 0.82f, 0.30f, 1f) : SwordManual.SchoolPrimary(w.Manual.Primary(ActionSlot.Light));
        if (ultReady != _shownUlt || intentShown != _shownIntent)
        {
            _shownUlt = ultReady;
            _shownIntent = intentShown;
            _intentText.Text = ultReady ? "剑意已满！按 Q 释放「万剑归宗」" : $"剑意 {intentShown}%  (斩妖蓄满按 Q)";
        }

        float xpPct = Mathf.Clamp(h.Xp / Mathf.Max(1f, h.XpToNext), 0f, 1f);
        _xpFill.Size = new Vector2(296f * xpPct, 12f);
        int xp = Mathf.FloorToInt(h.Xp);
        int xpNext = Mathf.RoundToInt(h.XpToNext);
        if (h.Level != _shownLevel || xp != _shownXp || xpNext != _shownXpNext)
        {
            _shownLevel = h.Level;
            _shownXp = xp;
            _shownXpNext = xpNext;
            _xpText.Text = $"境界 Lv.{h.Level}  ·  灵魄 {xp} / {xpNext}";
        }

        string bossHint = w.ActiveBoss != null
            ? "首领激战中！"
            : (w.BossSpawned ? "已破关" : $"距首领 {Math.Max(0, w.KillsToBoss - w.KillCount)} 斩");
        if (_sim.Lab) bossHint = "演武场  ·  F4 返回";
        _hint.Text = _sim.Lab ? "Tab 演武设置   /   1–6 换谱   /   B 首领   /   F3 监控"
            : "Tab 剑谱   /   F2 低特效   /   F3 监控   /   F4 演武场   /   R 重来";
        string nextText = _sim.Next is Technique next
            ? $"第四斩  ·  {Formation.Name(next)}  " + (_sim.TechniqueCooldown > 0 ? $"{_sim.TechniqueCooldown:F1}s" : "就绪")
            : "飞剑叠两派，第四斩起阵";
        if (!_sim.Lab && _sim.Insight > 0) nextText += $"     Tab  悟道 ×{_sim.Insight}";
        if (nextText != _shownNext)
        {
            _shownNext = nextText;
            _next.Text = nextText;
        }
        if (_sim.AutoSlash != _shownAuto)
        {
            _shownAuto = _sim.AutoSlash;
            _mode.Text = _sim.AutoSlash ? "T  自动  /  左键接管" : "T  手动  /  左键 J";
        }
        RefreshMeter(_sim);
        if (w.KillCount != _shownKills || w.Enemies.Count != _shownAlive || _sim.Lab != _shownLab || w.LowVfx != _shownLow
            || w.ShowNumbers != _shownNumbers || w.ReduceShake != _shownShake)
        {
            _shownKills = w.KillCount;
            _shownAlive = w.Enemies.Count;
            _shownLab = _sim.Lab;
            _shownLow = w.LowVfx;
            _shownNumbers = w.ShowNumbers;
            _shownShake = w.ReduceShake;
            _statsLabel.Text = $"斩妖 {w.KillCount}  ·  场上 {w.Enemies.Count}  ·  {bossHint}"
                + (w.LowVfx ? " [低特效]" : "")
                + (w.ShowNumbers ? "" : " [无数字]")
                + (w.ReduceShake ? " [稳镜头]" : "");
        }
        int comboShown = w.ComboKills >= 5 ? w.ComboKills : 0;
        if (comboShown != _shownCombo)
        {
            _shownCombo = comboShown;
            _comboLabel.Text = comboShown > 0 ? $"{comboShown} 连斩！" : "";
        }

        // Boss HP bar
        if (w.ActiveBoss != null && !w.ActiveBoss.Dead)
        {
            _bossBarPanel.Visible = true;
            float bp = Mathf.Clamp(w.ActiveBoss.Hp / w.ActiveBoss.MaxHp, 0f, 1f);
            _bossHpFill.Size = new Vector2(496f * bp, 10f);
            string phase = bp < 0.5f ? "【狂怒二阶】" : "";
            _bossHpLabel.Text = $"关底首领 · 墨渊镇关将 {phase}  ({Mathf.CeilToInt(w.ActiveBoss.Hp)} / {Mathf.CeilToInt(w.ActiveBoss.MaxHp)})";
        }
        else
        {
            _bossBarPanel.Visible = false;
        }

        // Bottom 5 action cards
        float[] cdRatios =
        {
            0f,
            Mathf.Clamp(h.HeavyCooldown / (h.HeavyMaxCooldown * h.CooldownMult), 0f, 1f),
            Mathf.Clamp(h.DashCooldown / (h.DashMaxCooldown * h.CooldownMult), 0f, 1f),
            Mathf.Clamp(h.FlyingCooldown / (h.FlyingMaxCooldown * h.CooldownMult), 0f, 1f),
            ultReady ? 0f : (1f - intentPct)
        };

        for (int i = 0; i < 5; i++)
        {
            Color col = i < 4
                ? SwordManual.SchoolPrimary(w.Manual.Primary((ActionSlot)i))
                : (ultReady ? new Color(1f, 0.84f, 0.32f) : new Color(0.50f, 0.56f, 0.68f));
            _slotAccents[i].Color = col;
            _slotCdOverlays[i].Size = new Vector2(128f, 66f * cdRatios[i]);
            _slotSchoolLabels[i].AddThemeColorOverride("font_color", col);
            _slotSchoolLabels[i].Text = i < 4
                ? w.Manual.FormatSlotSchools((ActionSlot)i)
                : (ultReady ? "就绪 · 按 Q" : $"{Mathf.FloorToInt(intentPct * 100f)}%");
        }

        // Sword manual overlay
        _manualPanel.Visible = w.ManualOpen;
        if (_manualPanel.Visible)
        {
            _labTools.Visible = _sim.Lab;
            _training.Visible = !_sim.Lab;
            _manualTitle.Text = _sim.Lab ? "演武场    /    六套剑谱自由试招" : $"剑谱    /    悟道  {_sim.Insight}";
            _manualHint.Text = _sim.Lab ? "换诀或切预设将重开本轮并清零统计。F4 返回原对局。"
                : "一点悟道习得一诀，已学免费装卸。每槽保留一诀。下方修炼也消耗一点悟道。";
            _manualTitle.Text += _sim.AutoSlash ? "     T  自动连斩已开" : "     T  自动连斩已关";
            _formula.Text = "飞剑双诀    回锋 × 鸣雷  收网    /    回锋 × 燃灯  驻阵    /    鸣雷 × 燃灯  直线爆发"
                + "\n" + _next.Text + $"    ·    伤害 ×{h.DamageMult:F2}    范围 ×{h.RangeMult:F2}";
            _assist.Text = _sim.Assist ? "自动协攻  开" : "自动协攻  关";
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
                    btn.Disabled = !known && _sim.Insight == 0;
                    btn.Text = (active ? "◆ " : known ? "○ " : "学  ") + SwordManual.SchoolName(schools[k]);
                    btn.Modulate = active ? sc : new Color(0.55f, 0.60f, 0.70f, 0.78f);
                    if (active)
                        summary += (summary.Length > 0 ? " + " : "") + SwordManual.EffectHint(slot, schools[k]);
                }
                _manualDescLabels[s].Text = summary;
            }
        }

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
    }
}
