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

    // Level-up 3-choice card overlay
    private PanelContainer _levelUpPanel = null!;
    private readonly Button[] _upgradeCards = new Button[3];
    private readonly Label[] _upgradeTitles = new Label[3];
    private readonly Label[] _upgradeSubs = new Label[3];
    private readonly Label[] _upgradeDescs = new Label[3];
    private readonly ColorRect[] _upgradeStripes = new ColorRect[3];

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
        sf.FontNames = new[] { "Microsoft YaHei UI", "KaiTi", "SimHei" };
        _font = sf;

        BuildTopLeftBars();
        BuildBossBar();
        BuildTopRightStats();
        BuildBottomActionBar();
        BuildManualOverlay();
        BuildLevelUpOverlay();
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

        var hint = MakeLabel("Tab 剑谱叠诀  |  1-4 套路  |  B 立即召首领  |  R 重来", 12, new Color(0.68f, 0.74f, 0.85f));
        hint.HorizontalAlignment = HorizontalAlignment.Right;
        vb.AddChild(hint);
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

        string[] keys = { "左键 / J", "右键 / K", "Space", "E", "Q" };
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
            OffsetLeft = -395,
            OffsetRight = 395,
            OffsetTop = -235,
            OffsetBottom = 235,
            Visible = false
        };
        _manualPanel.AddThemeStyleboxOverride("panel", MakeInkPanelStyle(new Color(0.88f, 0.25f, 0.28f, 0.88f), 10f));
        AddChild(_manualPanel);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 13);
        _manualPanel.AddChild(root);

        root.AddChild(MakeLabel("自由剑谱 · 单槽多诀跨派叠装（点击流派可多选叠加）", 20, new Color(0.97f, 0.96f, 0.94f)));
        root.AddChild(MakeLabel("同一动作槽可同时点亮多派剑诀！例如「闪避同时点亮 鸣雷 + 回锋」= 沿路布雷 + 残影自动斩爆雷阵：", 13, new Color(0.76f, 0.82f, 0.92f)));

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
                var btn = new Button { Text = SwordManual.SchoolName(school), CustomMinimumSize = new Vector2(82, 38) };
                btn.AddThemeFontOverride("font", _font);
                btn.AddThemeFontSizeOverride("font_size", 14);
                btn.Pressed += () =>
                {
                    if (_sim == null) return;
                    _sim.World.Manual.ToggleSchool(slot, school);
                    _sim.World.EmitAudio("chime");
                    Refresh();
                };
                row.AddChild(btn);
                _manualButtons[s, k] = btn;
            }

            var desc = MakeLabel("", 12, new Color(0.84f, 0.88f, 0.94f));
            desc.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            desc.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(desc);
            _manualDescLabels[s] = desc;
        }

        var presetRow = new HBoxContainer();
        presetRow.AddThemeConstantOverride("separation", 10);
        root.AddChild(presetRow);

        string[] presetLabels = { "[1] 全回锋", "[2] 全鸣雷", "[3] 全燃灯", "[4] 雷影双诀连锁" };
        for (int i = 0; i < 4; i++)
        {
            int idx = i + 1;
            var pBtn = new Button { Text = presetLabels[i], CustomMinimumSize = new Vector2(138, 38) };
            pBtn.AddThemeFontOverride("font", _font);
            pBtn.AddThemeFontSizeOverride("font_size", 13);
            pBtn.Pressed += () =>
            {
                _sim?.ApplyPreset(idx);
                Refresh();
            };
            presetRow.AddChild(pBtn);
        }

        var closeBtn = new Button { Text = "合上剑谱 (Tab)", CustomMinimumSize = new Vector2(140, 38) };
        closeBtn.AddThemeFontOverride("font", _font);
        closeBtn.AddThemeFontSizeOverride("font_size", 14);
        closeBtn.Pressed += () =>
        {
            if (_sim != null) _sim.World.ManualOpen = false;
            Refresh();
        };
        presetRow.AddChild(closeBtn);
    }

    private void BuildLevelUpOverlay()
    {
        _levelUpPanel = new PanelContainer
        {
            AnchorLeft = 0.5f,
            AnchorRight = 0.5f,
            AnchorTop = 0.5f,
            AnchorBottom = 0.5f,
            OffsetLeft = -430,
            OffsetRight = 430,
            OffsetTop = -195,
            OffsetBottom = 195,
            Visible = false
        };
        _levelUpPanel.AddThemeStyleboxOverride("panel", MakeInkPanelStyle(new Color(0.98f, 0.80f, 0.36f, 0.92f), 10f));
        AddChild(_levelUpPanel);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 14);
        _levelUpPanel.AddChild(root);

        var title = MakeLabel("破境悟诀 · 择一领悟（点击或按 1 / 2 / 3）", 22, new Color(1.0f, 0.92f, 0.68f));
        title.HorizontalAlignment = HorizontalAlignment.Center;
        root.AddChild(title);

        var cardsRow = new HBoxContainer();
        cardsRow.AddThemeConstantOverride("separation", 16);
        cardsRow.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        root.AddChild(cardsRow);

        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            var btn = new Button
            {
                CustomMinimumSize = new Vector2(260, 290),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
            };
            btn.AddThemeStyleboxOverride("normal", MakeInkPanelStyle(new Color(0.32f, 0.36f, 0.48f, 0.85f), 8f));
            btn.AddThemeStyleboxOverride("hover", MakeInkPanelStyle(new Color(1.0f, 0.82f, 0.38f, 0.95f), 8f));
            btn.Pressed += () =>
            {
                _sim?.ChooseUpgrade(idx);
                Refresh();
            };
            cardsRow.AddChild(btn);
            _upgradeCards[i] = btn;

            var inner = new VBoxContainer
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Position = new Vector2(14, 14),
                Size = new Vector2(232, 260)
            };
            inner.AddThemeConstantOverride("separation", 10);
            btn.AddChild(inner);

            var stripe = new ColorRect { CustomMinimumSize = new Vector2(232, 5), Color = Colors.White, MouseFilter = Control.MouseFilterEnum.Ignore };
            inner.AddChild(stripe);
            _upgradeStripes[i] = stripe;

            var keyHint = MakeLabel($"按 [{i + 1}] 选择", 12, new Color(0.68f, 0.74f, 0.86f));
            keyHint.MouseFilter = Control.MouseFilterEnum.Ignore;
            inner.AddChild(keyHint);

            var tLbl = MakeLabel("", 20, Colors.White);
            tLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            tLbl.MouseFilter = Control.MouseFilterEnum.Ignore;
            inner.AddChild(tLbl);
            _upgradeTitles[i] = tLbl;

            var sLbl = MakeLabel("", 13, new Color(0.78f, 0.84f, 0.92f));
            sLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            sLbl.MouseFilter = Control.MouseFilterEnum.Ignore;
            inner.AddChild(sLbl);
            _upgradeSubs[i] = sLbl;

            var dLbl = MakeLabel("", 15, new Color(0.95f, 0.96f, 0.98f));
            dLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            dLbl.MouseFilter = Control.MouseFilterEnum.Ignore;
            inner.AddChild(dLbl);
            _upgradeDescs[i] = dLbl;
        }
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
        _hpText.Text = $"气血 {Mathf.CeilToInt(h.Hp)} / {Mathf.CeilToInt(h.MaxHp)}";

        float intentPct = Mathf.Clamp(h.Intent / h.MaxIntent, 0f, 1f);
        _intentFill.Size = new Vector2(296f * intentPct, 14f);
        bool ultReady = h.Intent >= h.MaxIntent;
        _intentFill.Color = ultReady ? new Color(1.0f, 0.82f, 0.30f, 1f) : SwordManual.SchoolPrimary(w.Manual.Primary(ActionSlot.Light));
        _intentText.Text = ultReady ? "剑意已满！按 Q 释放「万剑归宗」" : $"剑意 {Mathf.FloorToInt(intentPct * 100f)}%  (斩妖蓄满按 Q)";

        float xpPct = Mathf.Clamp(h.Xp / Mathf.Max(1f, h.XpToNext), 0f, 1f);
        _xpFill.Size = new Vector2(296f * xpPct, 12f);
        _xpText.Text = $"境界 Lv.{h.Level}  ·  灵魄 {Mathf.FloorToInt(h.Xp)} / {Mathf.RoundToInt(h.XpToNext)}";

        string bossHint = w.ActiveBoss != null
            ? "首领激战中！"
            : (w.BossSpawned ? "已破关" : $"距首领 {Math.Max(0, w.KillsToBoss - w.KillCount)} 斩");
        _statsLabel.Text = $"斩妖 {w.KillCount}  ·  场上 {w.Enemies.Count}  ·  {bossHint}" + (w.LowVfx ? " [低特效]" : "");
        _comboLabel.Text = w.ComboKills >= 5 ? $"{w.ComboKills} 连斩！" : "";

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
        _manualPanel.Visible = w.ManualOpen && !w.LevelUpOpen;
        if (_manualPanel.Visible)
        {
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
                    btn.Text = (active ? "✓ " : "") + SwordManual.SchoolName(schools[k]);
                    btn.Modulate = active ? sc : new Color(0.55f, 0.60f, 0.70f, 0.78f);
                    if (active)
                        summary += (summary.Length > 0 ? " + " : "") + SwordManual.EffectHint(slot, schools[k]);
                }
                _manualDescLabels[s].Text = summary;
            }
        }

        // Level-up 3-choice cards
        _levelUpPanel.Visible = w.LevelUpOpen;
        if (w.LevelUpOpen)
        {
            for (int i = 0; i < 3; i++)
            {
                if (i < w.PendingUpgrades.Count)
                {
                    var opt = w.PendingUpgrades[i];
                    _upgradeCards[i].Visible = true;
                    _upgradeStripes[i].Color = opt.Accent;
                    _upgradeTitles[i].Text = opt.Title;
                    _upgradeTitles[i].AddThemeColorOverride("font_color", opt.Accent);
                    _upgradeSubs[i].Text = opt.Subtitle;
                    _upgradeDescs[i].Text = opt.Description;
                }
                else
                {
                    _upgradeCards[i].Visible = false;
                }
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
