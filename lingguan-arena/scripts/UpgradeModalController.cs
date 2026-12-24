using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk.NodeGame;

public partial class UpgradeModalController : Control
{
    public event Action<int>? OptionPicked;
    public event Action? RestartRequested;
    public event Action? ChangeSwordRequested;
    public event Action? CodexRequested;
    public event Action? ManualRequested;
    public event Action? FullscreenRequested;

    private Label _header = null!, _sub = null!, _tagsLabel = null!, _summaryText = null!;
    private Control _cardsRow = null!, _summaryPanel = null!;
    private Button _restartBtn = null!, _swordBtn = null!, _codexBtn = null!, _manualBtn = null!, _fullscreenBtn = null!;
    private Control _divider = null!;
    public bool ShowingCodex { get; private set; }
    private readonly Button[] _cards = new Button[5];
    private readonly ColorRect[] _accents = new ColorRect[5];
    private readonly TextureRect[] _emblems = new TextureRect[5];
    private readonly Label[] _badges = new Label[5];
    private readonly Label[] _titles = new Label[5];
    private readonly Label[] _descs = new Label[5];
    private readonly Label[] _synergies = new Label[5];
    private readonly Label[] _hints = new Label[5];
    private readonly Texture2D[] _styleIcons = new Texture2D[6];
    private readonly Dictionary<string, Texture2D> _cardIconCache = new();
    private StyleBoxTexture _triggerBox = null!, _engineBox = null!, _keystoneBox = null!;
    private int _shownCount;

    public bool IsSummaryMode => Visible && _summaryPanel.Visible;
    public int ShownCount => _shownCount;

    public override void _Ready()
    {
        _styleIcons[0] = GD.Load<Texture2D>("res://assets/ui/icon_torrent.png");
        _styleIcons[1] = GD.Load<Texture2D>("res://assets/ui/icon_thunder.png");
        _styleIcons[2] = GD.Load<Texture2D>("res://assets/ui/icon_inferno.png");
        _styleIcons[3] = GD.Load<Texture2D>("res://assets/ui/icon_frost.png");
        _styleIcons[4] = GD.Load<Texture2D>("res://assets/ui/icon_cleaver.png");
        _styleIcons[5] = GD.Load<Texture2D>("res://assets/ui/icon_fusion.png");

        _triggerBox = MakeNineSlice("res://assets/ui/card_trigger_frame.png");
        _engineBox = MakeNineSlice("res://assets/ui/card_ink_frame.png");
        _keystoneBox = MakeNineSlice("res://assets/ui/card_keystone_frame.png");

        _header = GetNode<Label>("DimBg/Center/MainFrame/RootBox/HeaderLabel");
        _sub = GetNode<Label>("DimBg/Center/MainFrame/RootBox/SubLabel");
        _tagsLabel = GetNode<Label>("DimBg/Center/MainFrame/RootBox/TagsLabel");
        _cardsRow = GetNode<Control>("DimBg/Center/MainFrame/RootBox/CardsRow");
        _summaryPanel = GetNode<Control>("DimBg/Center/MainFrame/RootBox/SummaryPanel");
        _summaryText = GetNode<Label>("DimBg/Center/MainFrame/RootBox/SummaryPanel/SummaryText");
        _restartBtn = GetNode<Button>("DimBg/Center/MainFrame/RootBox/SummaryPanel/RestartBtn");
        _restartBtn.CustomMinimumSize = new Vector2(176f, 48f);
        _restartBtn.Pressed += () => RestartRequested?.Invoke();
        _divider = GetNode<Control>("DimBg/Center/MainFrame/RootBox/Divider");
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 12);
        _restartBtn.GetParent().AddChild(row);
        _restartBtn.Reparent(row, false);
        _swordBtn = AddButton(row, "换剑（C）", () => ChangeSwordRequested?.Invoke());
        _manualBtn = AddButton(row, "整谱（B）", () => ManualRequested?.Invoke());
        _fullscreenBtn = AddButton(row, "全屏（F11）", () => FullscreenRequested?.Invoke());
        _codexBtn = AddButton(row, "剑悟录（G）", () => CodexRequested?.Invoke());

        for (int i = 0; i < 5; i++)
        {
            int idx = i;
            string p = $"DimBg/Center/MainFrame/RootBox/CardsRow/Card{i}";
            _cards[i] = GetNode<Button>(p);
            _accents[i] = GetNode<ColorRect>($"{p}/VBox/Accent");
            _emblems[i] = GetNode<TextureRect>($"{p}/VBox/Pad/Box/TopRow/Emblem");
            _badges[i] = GetNode<Label>($"{p}/VBox/Pad/Box/TopRow/Badge");
            _titles[i] = GetNode<Label>($"{p}/VBox/Pad/Box/Title");
            _descs[i] = GetNode<Label>($"{p}/VBox/Pad/Box/Desc");
            _synergies[i] = GetNode<Label>($"{p}/VBox/Pad/Box/Synergy");
            _hints[i] = GetNode<Label>($"{p}/VBox/Pad/Box/Hint");
            _cards[i].Pressed += () => OptionPicked?.Invoke(idx);
        }
        Visible = false;
    }

    private static StyleBoxTexture MakeNineSlice(string path)
    {
        var sb = new StyleBoxTexture
        {
            Texture = GD.Load<Texture2D>(path),
            TextureMarginLeft = 18f,
            TextureMarginTop = 18f,
            TextureMarginRight = 18f,
            TextureMarginBottom = 18f
        };
        return sb;
    }

    public void ShowOptions(string header, string sub, IReadOnlyList<UpgradeOption> options, string? ownedTagsSummary = null)
    {
        Visible = true;
        _cardsRow.Visible = true;
        _summaryPanel.Visible = false;
        _header.Text = header;
        _header.Modulate = Colors.White;
        ShowingCodex = false;
        _sub.Text = sub;
        _tagsLabel.Visible = !string.IsNullOrEmpty(ownedTagsSummary);
        _tagsLabel.Text = ownedTagsSummary ?? "";
        _shownCount = Math.Min(5, options.Count);

        float cardWidth = _shownCount <= 3 ? 326f : 212f;
        for (int i = 0; i < 5; i++)
        {
            bool show = i < _shownCount;
            _cards[i].Visible = show;
            if (!show) continue;
            var opt = options[i];
            _cards[i].CustomMinimumSize = new Vector2(cardWidth, 330f);
            // 3-tier frame cohesion: Bronze Trigger / Dark-Ink Engine / Crimson-Gold Keystone!
            var normalStyle = opt.Tier switch
            {
                CardTier.Trigger => _triggerBox,
                CardTier.Keystone => _keystoneBox,
                _ => _engineBox
            };
            _cards[i].AddThemeStyleboxOverride("normal", normalStyle);
            _accents[i].Color = opt.Accent.Lerp(new Color(.12f, .13f, .16f), 0.15f);
            _emblems[i].Texture = ResolveIcon(opt);
            _badges[i].Text = opt.StartStyle is { } st ? RunCatalog.Spec(st).RoleTag : opt.Badge;
            _badges[i].Modulate = opt.Accent.Lerp(Colors.White, 0.25f);
            _titles[i].Text = opt.Title;
            _descs[i].Text = string.IsNullOrEmpty(opt.Tradeoff) ? opt.Desc : $"{opt.Desc}\n{opt.Tradeoff}";

            string note = opt.ResonanceHint ?? "";
            _synergies[i].Visible = !string.IsNullOrEmpty(note);
            _synergies[i].Text = note;
            _synergies[i].Modulate = new Color(.62f, .88f, .82f);
            _hints[i].Text = $"按 {i + 1}";
        }
    }

    private Texture2D ResolveIcon(UpgradeOption opt)
    {
        if (opt.StartStyle is { } s) return _styleIcons[(int)s];
        string iconKey = string.IsNullOrEmpty(opt.IconId) ? opt.Id : opt.IconId;
        if (_cardIconCache.TryGetValue(iconKey, out var cached)) return cached;
        string path = RunCatalog.CardIconPath(iconKey);
        var tex = GD.Load<Texture2D>(path) ?? _styleIcons[5];
        _cardIconCache[iconKey] = tex;
        return tex;
    }

    private Button AddButton(Node row, string text, Action pressed)
    {
        var b = (Button)_restartBtn.Duplicate();
        b.Text = text;
        b.Pressed += pressed;
        row.AddChild(b);
        return b;
    }

    public void ShowSummary(bool victory, string title, string lead, string body)
    {
        ShowPage(title, lead, body);
        _manualBtn.Visible = false;
        _fullscreenBtn.Visible = false;
        _header.Modulate = victory ? Colors.White : new Color(1f, .70f, .62f);
        _restartBtn.Text = "再来一局（R）";
    }

    public void ShowPause(string body, bool allowManual = true, bool isFullscreen = false)
    {
        ShowPage("暂停", "Esc 继续　·　B 整谱　·　F11 全屏　·　X 退出游戏", body);
        _manualBtn.Visible = allowManual;
        _fullscreenBtn.Visible = true;
        SetFullscreenLabel(isFullscreen);
        _restartBtn.Text = "重来（R）";
    }

    public void SetFullscreenLabel(bool isFullscreen)
    {
        if (_fullscreenBtn != null)
            _fullscreenBtn.Text = isFullscreen ? "窗口（F11）" : "全屏（F11）";
    }

    public void ShowCodex(string title, string body)
    {
        ShowPage(title, "做到了，这一页才会写上", body);
        ShowingCodex = true;
        _restartBtn.Visible = _swordBtn.Visible = _manualBtn.Visible = _fullscreenBtn.Visible = false;
        _codexBtn.Text = "返回（G）";
        _summaryText.HorizontalAlignment = HorizontalAlignment.Left;
    }

    private void ShowPage(string title, string lead, string body)
    {
        Visible = true;
        ShowingCodex = false;
        _cardsRow.Visible = _tagsLabel.Visible = false;
        _summaryPanel.Visible = _restartBtn.Visible = _swordBtn.Visible = true;
        _codexBtn.Text = "剑悟录（G）";
        _shownCount = 0;
        _header.Text = title;
        _header.Modulate = Colors.White;
        _sub.Text = lead;
        _summaryText.HorizontalAlignment = HorizontalAlignment.Center;
        _summaryText.Text = body;
    }

    public void HideModal()
    {
        Visible = false;
        ShowingCodex = false;
        _shownCount = 0;
    }
}
