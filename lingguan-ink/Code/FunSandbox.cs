using System;
using System.Linq;
using Godot;

namespace LingguanInk;

public partial class FunSandbox : Node2D
{
    private readonly FunSandboxSim _sim = new();
    private Camera2D _camera = null!;
    private FunSandboxRenderer _renderer = null!;
    private InkAudio? _audio;

    // HUD
    private CanvasLayer _hud = null!;
    private ColorRect _flashOverlay = null!;
    private ProgressBar _hpBar = null!, _intentBar = null!, _xpBar = null!;
    private Label _hpLabel = null!, _intentLabel = null!, _xpLabel = null!;
    private Label _comboLabel = null!, _killsLabel = null!, _bannerLabel = null!, _buildLabel = null!;
    private readonly Button[] _styleBtns = new Button[5];
    private readonly PanelContainer[] _slotPanels = new PanelContainer[5];
    private readonly Label[] _slotTitles = new Label[5];
    private readonly Label[] _slotSubs = new Label[5];

    // Level-up modal (instant 1/2/3 or click!)
    private PanelContainer _upgradeDim = null!;
    private readonly Button[] _cardBtns = new Button[3];
    private readonly Label[] _cardBadges = new Label[3];
    private readonly Label[] _cardTitles = new Label[3];
    private readonly Label[] _cardDescs = new Label[3];

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("--fun-sandbox-smoke"))
        {
            SetPhysicsProcess(false);
            SetProcessInput(false);
            GD.Print(FunSandboxSim.RunSmokeChecks());
            GetTree().Quit(0);
            return;
        }

        _camera = new Camera2D { Name = "SandboxCamera", Zoom = Vector2.One };
        AddChild(_camera);
        _renderer = new FunSandboxRenderer();
        _renderer.Bind(_sim);
        AddChild(_renderer);

        if (DisplayServer.GetName() != "headless")
        {
            _audio = new InkAudio();
            AddChild(_audio);
            _sim.PlaySfx = cue => _audio.Play(cue);
        }

        BuildHud();
        _sim.Reset(FunStyle.Torrent);
        SyncHud();
    }

    private void BuildHud()
    {
        _hud = new CanvasLayer { Layer = 20 };
        AddChild(_hud);

        // Full-screen impact flash overlay
        _flashOverlay = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Color = new Color(1, 1, 1, 0) };
        _flashOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hud.AddChild(_flashOverlay);

        // Top-left status cluster: HP, Intent (Q), XP + Combo!
        var topLeft = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        topLeft.Position = new Vector2(24, 20);
        topLeft.CustomMinimumSize = new Vector2(310, 0);
        topLeft.AddThemeConstantOverride("separation", 6);
        _hud.AddChild(topLeft);

        (_hpBar, _hpLabel) = MakeBar(topLeft, new Color(.84f, .24f, .22f), "气血 180 / 180", 24);
        (_intentBar, _intentLabel) = MakeBar(topLeft, new Color(.96f, .76f, .28f), "剑意 Q 蓄势中", 20);
        (_xpBar, _xpLabel) = MakeBar(topLeft, new Color(.34f, .86f, .78f), "境界 Lv.1 · 灵珠 0/55", 18);

        _comboLabel = MakeLabel(topLeft, 34, InkUiTheme.TitleGold, InkUiTheme.TitleFont());
        _killsLabel = MakeLabel(topLeft, 15, InkUiTheme.XuanWhite, InkUiTheme.BodyFont());
        _buildLabel = MakeLabel(topLeft, 13, new Color(.78f, .86f, .84f), InkUiTheme.BodyFont());
        _buildLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        // Top-center quick 5-style switcher + instant upgrade / wave buttons
        var topBar = new HBoxContainer();
        topBar.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        topBar.OffsetLeft = -460;
        topBar.OffsetRight = 460;
        topBar.OffsetTop = 16;
        topBar.Alignment = BoxContainer.AlignmentMode.Center;
        topBar.AddThemeConstantOverride("separation", 8);
        _hud.AddChild(topBar);

        for (int i = 0; i < 5; i++)
        {
            int idx = i;
            var info = FunSandboxSim.Styles[i];
            var btn = new Button
            {
                Text = $"[{i + 1}] {info.Name.Split('·')[1].Trim()}",
                FocusMode = Control.FocusModeEnum.None,
                CustomMinimumSize = new Vector2(118, 34)
            };
            btn.AddThemeFontOverride("font", InkUiTheme.BodyFont());
            btn.AddThemeFontSizeOverride("font_size", 14);
            btn.Pressed += () => { if (!_sim.UpgradeOpen) _sim.SwitchStyle((FunStyle)idx); };
            topBar.AddChild(btn);
            _styleBtns[i] = btn;
        }

        var upBtn = MakeToolBtn(topBar, "[U] 立刻三选一", () => { if (!_sim.UpgradeOpen && !_sim.GameOver) _sim.OpenUpgradeChoices(); });
        var waveBtn = MakeToolBtn(topBar, "[B] 刷大怪潮", () => { if (!_sim.UpgradeOpen && !_sim.GameOver) { _sim.SpawnPack(26, 360f, 520f, false); _sim.SpawnPack(1, 440f, 500f, true); _sim.ShowBanner("妖潮来袭 · 尽情割草！", new Color(1f, .64f, .36f), 1.4f); } });
        MakeToolBtn(topBar, "[Tab] 自动", () => { _sim.AutoAttack = !_sim.AutoAttack; _sim.ShowBanner(_sim.AutoAttack ? "自动连斩：开" : "自动连斩：关", InkUiTheme.JadeAccent, 1.1f); });
        MakeToolBtn(topBar, "[R] 重开", () => _sim.Reset(_sim.Style));
        _ = upBtn; _ = waveBtn;

        // Center banner callout
        _bannerLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _bannerLabel.AddThemeFontOverride("font", InkUiTheme.TitleFont());
        _bannerLabel.AddThemeFontSizeOverride("font_size", 36);
        _bannerLabel.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        _bannerLabel.OffsetLeft = -420;
        _bannerLabel.OffsetRight = 420;
        _bannerLabel.OffsetTop = 76;
        _hud.AddChild(_bannerLabel);

        // Bottom 5-skill action bar
        var bottom = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        bottom.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        bottom.OffsetLeft = -460;
        bottom.OffsetRight = 460;
        bottom.OffsetTop = -92;
        bottom.OffsetBottom = -16;
        bottom.Alignment = BoxContainer.AlignmentMode.Center;
        bottom.AddThemeConstantOverride("separation", 10);
        _hud.AddChild(bottom);

        string[] keys = ["左键 / J", "右键 / K", "Space", "E 剑技", "Q 绝技"];
        for (int i = 0; i < 5; i++)
        {
            var p = new PanelContainer { CustomMinimumSize = new Vector2(174, 72), MouseFilter = Control.MouseFilterEnum.Ignore };
            p.AddThemeStyleboxOverride("panel", InkUiTheme.MakeFlatBox(InkUiTheme.InkDeepBg, InkUiTheme.BrassMid, 1, 6, 10, 6));
            var vb = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            vb.AddThemeConstantOverride("separation", 3);
            p.AddChild(vb);
            var t = MakeLabel(vb, 14, InkUiTheme.TitleGold, InkUiTheme.TitleFont());
            t.Text = keys[i];
            var s = MakeLabel(vb, 12, InkUiTheme.XuanWhite, InkUiTheme.BodyFont());
            s.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            bottom.AddChild(p);
            _slotPanels[i] = p;
            _slotTitles[i] = t;
            _slotSubs[i] = s;
        }

        // Instant in-battle 3-choice upgrade modal!
        _upgradeDim = new PanelContainer { Visible = false };
        _upgradeDim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _upgradeDim.AddThemeStyleboxOverride("panel", InkUiTheme.MakeFlatBox(new Color(.02f, .025f, .035f, .76f), Colors.Transparent, 0, 0, 0, 0));
        _hud.AddChild(_upgradeDim);

        var center = new CenterContainer();
        _upgradeDim.AddChild(center);

        var box = new VBoxContainer { CustomMinimumSize = new Vector2(980, 0) };
        box.AddThemeConstantOverride("separation", 18);
        center.AddChild(box);

        var head = MakeLabel(box, 36, InkUiTheme.TitleGold, InkUiTheme.TitleFont());
        head.HorizontalAlignment = HorizontalAlignment.Center;
        head.Text = "境界突破 · 选一张立刻爽爆战场";
        var sub = MakeLabel(box, 16, InkUiTheme.MutedInk, InkUiTheme.BodyFont());
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        sub.Text = "按数字键 1 / 2 / 3 或直接点击卡牌 —— 选完 1 帧立刻回战场生效！";

        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 20);
        box.AddChild(row);

        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            var cardBtn = new Button
            {
                CustomMinimumSize = new Vector2(305, 290),
                FocusMode = Control.FocusModeEnum.None
            };
            cardBtn.Pressed += () => _sim.PickUpgrade(idx);

            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_left", 18);
            margin.AddThemeConstantOverride("margin_right", 18);
            margin.AddThemeConstantOverride("margin_top", 18);
            margin.AddThemeConstantOverride("margin_bottom", 18);
            cardBtn.AddChild(margin);

            var cv = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            cv.AddThemeConstantOverride("separation", 12);
            margin.AddChild(cv);

            var badge = MakeLabel(cv, 13, InkUiTheme.JadeAccent, InkUiTheme.BodyFont());
            var title = MakeLabel(cv, 26, InkUiTheme.TitleGold, InkUiTheme.TitleFont());
            title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            var desc = MakeLabel(cv, 16, InkUiTheme.XuanWhite, InkUiTheme.BodyFont());
            desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            desc.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            var hint = MakeLabel(cv, 14, InkUiTheme.BrassBright, InkUiTheme.BodyFont());
            hint.Text = $"[ 按 {i + 1} 或点击立刻装备 ]";

            row.AddChild(cardBtn);
            _cardBtns[i] = cardBtn;
            _cardBadges[i] = badge;
            _cardTitles[i] = title;
            _cardDescs[i] = desc;
        }
    }

    private static (ProgressBar, Label) MakeBar(Control parent, Color fill, string init, int height)
    {
        var bar = new ProgressBar
        {
            CustomMinimumSize = new Vector2(300, height),
            ShowPercentage = false,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        bar.AddThemeStyleboxOverride("background", InkUiTheme.MakeFlatBox(new Color(.04f, .045f, .06f, .92f), InkUiTheme.BrassDim, 1, 4, 0, 0));
        bar.AddThemeStyleboxOverride("fill", InkUiTheme.MakeFlatBox(fill, Colors.Transparent, 0, 4, 0, 0));
        var lbl = new Label
        {
            Text = init,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        lbl.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        lbl.AddThemeFontOverride("font", InkUiTheme.BodyFont());
        lbl.AddThemeFontSizeOverride("font_size", 13);
        lbl.AddThemeColorOverride("font_color", Colors.White);
        bar.AddChild(lbl);
        parent.AddChild(bar);
        return (bar, lbl);
    }

    private static Label MakeLabel(Control parent, int size, Color col, Font font)
    {
        var l = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontOverride("font", font);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", col);
        parent.AddChild(l);
        return l;
    }

    private static Button MakeToolBtn(Control parent, string text, Action onClick)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(96, 34) };
        b.AddThemeFontOverride("font", InkUiTheme.BodyFont());
        b.AddThemeFontSizeOverride("font_size", 13);
        b.AddThemeStyleboxOverride("normal", InkUiTheme.MakeFlatBox(InkUiTheme.InkCardBg, InkUiTheme.BrassMid, 1, 5, 8, 4));
        b.AddThemeStyleboxOverride("hover", InkUiTheme.MakeFlatBox(InkUiTheme.InkCardHoverBg, InkUiTheme.BrassBright, 1, 5, 8, 4));
        b.Pressed += onClick;
        parent.AddChild(b);
        return b;
    }

    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey k || !k.Pressed || k.Echo) return;
        var key = k.PhysicalKeycode == Key.None ? k.Keycode : k.PhysicalKeycode;

        if (_sim.UpgradeOpen)
        {
            if (key == Key.Key1) _sim.PickUpgrade(0);
            else if (key == Key.Key2) _sim.PickUpgrade(1);
            else if (key == Key.Key3) _sim.PickUpgrade(2);
            return;
        }

        switch (key)
        {
            case Key.Key1: _sim.SwitchStyle(FunStyle.Torrent); break;
            case Key.Key2: _sim.SwitchStyle(FunStyle.Thunder); break;
            case Key.Key3: _sim.SwitchStyle(FunStyle.Inferno); break;
            case Key.Key4: _sim.SwitchStyle(FunStyle.Frost); break;
            case Key.Key5: _sim.SwitchStyle(FunStyle.Cleaver); break;
            case Key.U: if (!_sim.GameOver) _sim.OpenUpgradeChoices(); break;
            case Key.B: if (!_sim.GameOver) { _sim.SpawnPack(26, 360f, 520f, false); _sim.SpawnPack(1, 440f, 500f, true); } break;
            case Key.Tab: _sim.AutoAttack = !_sim.AutoAttack; _sim.ShowBanner(_sim.AutoAttack ? "自动连斩：开" : "自动连斩：关", InkUiTheme.JadeAccent, 1.1f); break;
            case Key.R: _sim.Reset(_sim.Style); break;
            case Key.Escape: GetTree().Quit(); break;
        }
    }

    private bool _prevRmb, _prevDash, _prevE, _prevQ;

    public override void _PhysicsProcess(double delta)
    {
        float dt = Mathf.Min(.033f, (float)delta);

        Vector2 move = new(
            (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right) ? 1 : 0) - (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left) ? 1 : 0),
            (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down) ? 1 : 0) - (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up) ? 1 : 0));

        Vector2 mouseWorld = GetGlobalMousePosition();
        Vector2 aim = (mouseWorld - _sim.HeroPos).LengthSquared() > 1f ? (mouseWorld - _sim.HeroPos).Normalized() : _sim.AimDir;

        bool lmb = Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsKeyPressed(Key.J);
        bool rmbNow = Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsKeyPressed(Key.K);
        bool dashNow = Input.IsKeyPressed(Key.Space);
        bool eNow = Input.IsKeyPressed(Key.E);
        bool qNow = Input.IsKeyPressed(Key.Q);

        bool rmbPressed = rmbNow && !_prevRmb;
        bool dashPressed = dashNow && !_prevDash;
        bool ePressed = eNow && !_prevE;
        bool qPressed = qNow && !_prevQ;
        _prevRmb = rmbNow; _prevDash = dashNow; _prevE = eNow; _prevQ = qNow;

        // Avoid firing when hovering top bar buttons
        bool mouseOverTopBar = GetViewport().GetMousePosition().Y < 62f;
        if (mouseOverTopBar) { lmb = Input.IsKeyPressed(Key.J); rmbPressed = Input.IsKeyPressed(Key.K) && rmbPressed; }

        _sim.Step(dt, move, aim, lmb, rmbPressed, dashPressed, ePressed, qPressed);

        _camera.Position = _sim.HeroPos + _sim.ShakeOffset;
        _renderer.QueueRedraw();
        SyncHud();
    }

    private void SyncHud()
    {
        _hpBar.MaxValue = _sim.HeroMaxHp;
        _hpBar.Value = _sim.HeroHp;
        _hpLabel.Text = $"气血 {(int)_sim.HeroHp} / {(int)_sim.HeroMaxHp}";

        _intentBar.MaxValue = 100;
        _intentBar.Value = _sim.Intent;
        _intentLabel.Text = _sim.Intent >= 100f ? "★ 剑意已满 · 按 Q 放全屏大招！ ★" : $"剑意 Q · {(int)_sim.Intent}%";

        _xpBar.MaxValue = _sim.XpToNext;
        _xpBar.Value = _sim.Xp;
        _xpLabel.Text = $"Lv.{_sim.Level} · 灵珠 {(int)_sim.Xp} / {(int)_sim.XpToNext}";

        _comboLabel.Text = _sim.Combo >= 3 ? $"{_sim.Combo} 连斩！" : "";
        _killsLabel.Text = $"斩妖 {_sim.Kills}   ·   当前形态：{_sim.StyleInfo.Name}" + (_sim.AutoAttack ? "   [自动开]" : "");
        _buildLabel.Text = _sim.PickedHistory.Count > 0 ? "已叠加：" + string.Join(" · ", _sim.PickedHistory.TakeLast(6)) : "提示：WASD 走位 · 左键割草 · 右键清屏爆发 · 1~5 秒切形态 · U 随时三选一";

        // Flash overlay & banner
        _flashOverlay.Color = new Color(_sim.FlashColor.R, _sim.FlashColor.G, _sim.FlashColor.B, _sim.FlashAlpha);
        _bannerLabel.Visible = _sim.BannerTimer > 0f;
        if (_bannerLabel.Visible)
        {
            _bannerLabel.Text = _sim.BannerText;
            float alpha = Mathf.Min(1f, _sim.BannerTimer * 1.6f);
            _bannerLabel.AddThemeColorOverride("font_color", new Color(_sim.BannerColor.R, _sim.BannerColor.G, _sim.BannerColor.B, alpha));
        }

        // Style quick bar highlighting
        for (int i = 0; i < 5; i++)
        {
            bool active = (int)_sim.Style == i;
            var col = FunSandboxSim.Styles[i].Primary;
            _styleBtns[i].AddThemeStyleboxOverride("normal", InkUiTheme.MakeFlatBox(
                active ? new Color(col.R * .24f, col.G * .24f, col.B * .24f, .96f) : InkUiTheme.InkCardBg,
                active ? col : InkUiTheme.BrassDim, active ? 2 : 1, 5, 8, 4));
            _styleBtns[i].AddThemeColorOverride("font_color", active ? Colors.White : InkUiTheme.XuanWhite);
        }

        // Bottom 5 action slots
        var info = _sim.StyleInfo;
        UpdateSlot(0, _sim.AutoAttack ? "左键/J · 自动" : "左键 / J", info.LmbDesc.Split('·')[0].Trim(), 0f, info.Primary);
        UpdateSlot(1, "右键 / K · 爆发", info.RmbDesc.Split('·')[0].Trim(), _sim.RmbCd, info.Primary);
        UpdateSlot(2, "Space · 闪避", "穿敌无敌 + 形态余招", _sim.DashCd, InkUiTheme.XuanWhite);
        UpdateSlot(3, "E · 剑技", info.EDesc.Split('·')[0].Trim(), _sim.ECd, info.Primary);
        UpdateSlot(4, "Q · 绝技", _sim.Intent >= 100f ? "★ 就绪！立即施放 ★" : info.QDesc.Split('·')[0].Trim(), _sim.Intent >= 100f ? 0f : 1f, new Color(1f, .86f, .38f));

        // Upgrade modal sync
        _upgradeDim.Visible = _sim.UpgradeOpen;
        if (_sim.UpgradeOpen)
        {
            for (int i = 0; i < 3 && i < _sim.CurrentChoices.Count; i++)
            {
                var c = _sim.CurrentChoices[i];
                _cardBadges[i].Text = c.Badge;
                _cardBadges[i].AddThemeColorOverride("font_color", c.Accent);
                _cardTitles[i].Text = c.Title;
                _cardDescs[i].Text = c.Desc;
                _cardBtns[i].AddThemeStyleboxOverride("normal", InkUiTheme.MakeFlatBox(InkUiTheme.InkCardBg, c.Accent, 2, 10, 0, 0));
                _cardBtns[i].AddThemeStyleboxOverride("hover", InkUiTheme.MakeFlatBox(new Color(c.Accent.R * .20f + .08f, c.Accent.G * .20f + .08f, c.Accent.B * .20f + .08f, .98f), Colors.White, 2, 10, 0, 0));
            }
        }
    }

    private void UpdateSlot(int idx, string title, string sub, float cd, Color accent)
    {
        bool ready = cd <= 0.01f;
        _slotTitles[idx].Text = ready ? title : $"{title} ({cd:0.0}s)";
        _slotSubs[idx].Text = sub;
        _slotPanels[idx].AddThemeStyleboxOverride("panel", InkUiTheme.MakeFlatBox(
            ready ? new Color(accent.R * .14f + .04f, accent.G * .14f + .04f, accent.B * .14f + .04f, .92f) : InkUiTheme.InkDeepBg,
            ready ? accent : InkUiTheme.BrassDim, ready ? 2 : 1, 6, 10, 6));
    }
}
