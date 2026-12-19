using System;
using System.Linq;
using Godot;

namespace LingguanInk;

public partial class InkHud
{
    private VBoxContainer _book = null!, _legacySlots = null!;
    private Label _bookDetail = null!;
    private readonly Button[] _bookCards = new Button[InkCards.CardCount];
    private readonly Button[] _bookDestinations = new Button[InkCards.SlotCount];
    private readonly ColorRect[] _bookSlotAccents = new ColorRect[InkCards.SlotCount];
    private readonly TextureRect[] _bookSlotIcons = new TextureRect[InkCards.SlotCount];
    private readonly Label[] _bookSlotHeads = new Label[InkCards.SlotCount];
    private readonly Label[] _bookSlotBodies = new Label[InkCards.SlotCount];
    private readonly Label[] _bookSlotCues = new Label[InkCards.SlotCount];
    private readonly InkFrameOrnament[] _bookSlotOrns = new InkFrameOrnament[InkCards.SlotCount];
    private Button _bookReserve = null!;
    private int _chosenCard = -1;
    private ActionSlot? _hoverSlot;
    private readonly InkBookKeyboard _bookKeyboard = new();

    private static readonly string[] BookSlotKeys = { "左键/J", "右键/K", "空格", "E", "Q" };
    private static readonly string[] BookSlotBase = { "基础连斩", "基础重斩", "基础闪避", "基础飞剑", "基础绝技" };

    private static readonly StyleBoxFlat TabActiveStyle = InkUiTheme.MakeFlatBox(new Color(.17f, .14f, .105f, .98f), InkUiTheme.BrassBright, 2, 4, 12, 5);
    private static readonly StyleBoxFlat TabIdleStyle = InkUiTheme.MakeFlatBox(InkUiTheme.InkDeepBg, InkUiTheme.BrassDim, 1, 4, 12, 5);
    private static readonly StyleBoxFlat CardLockedStyle = InkUiTheme.MakeFlatBox(new Color(.052f, .050f, .054f, .52f), new Color(.19f, .17f, .15f, .45f), 1, 4, 10, 5);
    private static readonly StyleBoxFlat SlotIdleStyle = InkUiTheme.MakeFlatBox(InkUiTheme.InkCardBg, InkUiTheme.BrassDim, 1, 4, 8, 5);
    private static readonly StyleBoxFlat SlotTargetStyle = InkUiTheme.MakeFlatBox(new Color(.105f, .102f, .098f, .96f), InkUiTheme.BrassMid, 1, 4, 8, 5);
    private static readonly StyleBoxFlat SlotCurrentStyle = InkUiTheme.MakeFlatBox(new Color(.155f, .135f, .102f, .98f), InkUiTheme.BrassBright, 2, 4, 8, 5);
    private static readonly StyleBoxFlat SlotPreviewStyle = InkUiTheme.MakeFlatBox(new Color(.115f, .155f, .148f, .98f), InkUiTheme.JadeAccent, 2, 4, 8, 5);
    private static readonly StyleBoxFlat[] CardOwnedStyles = MakeSchoolStyles(selected: false);
    private static readonly StyleBoxFlat[] CardSelectedStyles = MakeSchoolStyles(selected: true);

    private static StyleBoxFlat[] MakeSchoolStyles(bool selected)
    {
        var arr = new StyleBoxFlat[3];
        for (int i = 0; i < 3; i++)
        {
            Color c = SwordManual.SchoolPrimary((SwordSchool)i);
            arr[i] = InkUiTheme.MakeFlatBox(
                selected ? new Color(c.R * .20f + .085f, c.G * .18f + .08f, c.B * .18f + .075f, .98f)
                         : new Color(c.R * .09f + .072f, c.G * .08f + .068f, c.B * .08f + .068f, .94f),
                selected ? new Color(Mathf.Min(1f, c.R * 1.12f), Mathf.Min(1f, c.G * 1.12f), Mathf.Min(1f, c.B * 1.12f), .98f)
                         : new Color(c.R, c.G, c.B, .60f),
                selected ? 2 : 1, 4, 10, 5);
        }
        return arr;
    }

    private static void StyleManualTab(Button btn, bool active)
    {
        btn.AddThemeFontOverride("font", InkUiTheme.TitleFont());
        btn.AddThemeFontSizeOverride("font_size", 16);
        btn.AddThemeStyleboxOverride("normal", active ? TabActiveStyle : TabIdleStyle);
        btn.AddThemeStyleboxOverride("hover", TabActiveStyle);
        btn.AddThemeStyleboxOverride("pressed", TabActiveStyle);
        btn.AddThemeColorOverride("font_color", active ? InkUiTheme.TitleGold : InkUiTheme.MutedInk);
    }

    public override void _Input(InputEvent @event)
    {
        if (_sim == null || @event is not InputEventKey key) return;
        if (_metaArchiveOpen || _settingsTabOpen || !_book.IsVisibleInTree()) { _bookKeyboard.Cancel(); return; }
        if (!_bookKeyboard.Handle(_sim, key, ref _chosenCard)) return;
        _hoverSlot = null;
        GetViewport().SetInputAsHandled();
        if (!key.Echo) Refresh();
    }

    private void BuildCardBook(VBoxContainer parent)
    {
        _book = new VBoxContainer { Visible = false };
        _book.AddThemeConstantOverride("separation", 8);
        parent.AddChild(_book);

        // Section 1: 5 visual action slot tablets (click to equip / hover to preview)
        _book.AddChild(InkUiTheme.StyleTitle(MakeLabel("壹 · 五式印槽（选中下方剑诀后，点击任意槽位即可装入）", 15, InkUiTheme.TitleGold), 15, InkUiTheme.TitleGold));
        var destinations = Row(_book);
        destinations.AddThemeConstantOverride("separation", 8);
        for (int slot = 0; slot < InkCards.SlotCount; slot++)
        {
            ActionSlot target = (ActionSlot)slot;
            var btn = new Button
            {
                Text = "",
                CustomMinimumSize = new Vector2(0, 88),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                FocusMode = Control.FocusModeEnum.None
            };
            btn.AddThemeFontOverride("font", _font);
            btn.Pressed += () =>
            {
                _bookKeyboard.Cancel();
                if (_chosenCard >= 0) _sim?.MoveInkCard(_chosenCard, target);
                Refresh();
            };
            btn.MouseEntered += () => { _hoverSlot = target; Refresh(); };
            btn.MouseExited += () => { if (_hoverSlot == target) { _hoverSlot = null; Refresh(); } };
            destinations.AddChild(btn);
            _bookDestinations[slot] = btn;
            _bookSlotOrns[slot] = InkUiTheme.AttachOrnament(btn, InkUiTheme.BrassDim, showPaper: true, cornerSize: 7f, inset: 3f);

            var inner = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            btn.AddChild(inner);
            inner.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            inner.AddThemeConstantOverride("margin_left", 9);
            inner.AddThemeConstantOverride("margin_right", 9);
            inner.AddThemeConstantOverride("margin_top", 5);
            inner.AddThemeConstantOverride("margin_bottom", 6);
            var col = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            col.AddThemeConstantOverride("separation", 3);
            inner.AddChild(col);

            var accent = new ColorRect { CustomMinimumSize = new Vector2(0, 3), Color = InkUiTheme.BrassDim, MouseFilter = Control.MouseFilterEnum.Ignore };
            col.AddChild(accent);
            _bookSlotAccents[slot] = accent;

            var topRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            topRow.AddThemeConstantOverride("separation", 5);
            col.AddChild(topRow);

            var icon = new TextureRect
            {
                CustomMinimumSize = new Vector2(20, 20),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            topRow.AddChild(icon);
            _bookSlotIcons[slot] = icon;

            var head = MakeLabel("", 12, InkUiTheme.MutedInk);
            head.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            head.VerticalAlignment = VerticalAlignment.Center;
            head.MouseFilter = Control.MouseFilterEnum.Ignore;
            topRow.AddChild(head);
            _bookSlotHeads[slot] = head;

            var body = InkUiTheme.StyleTitle(MakeLabel("", 16, InkUiTheme.XuanWhite), 16, InkUiTheme.XuanWhite);
            body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            body.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            body.MouseFilter = Control.MouseFilterEnum.Ignore;
            col.AddChild(body);
            _bookSlotBodies[slot] = body;

            var cue = MakeLabel("", 12, InkUiTheme.JadeAccent);
            cue.MouseFilter = Control.MouseFilterEnum.Ignore;
            col.AddChild(cue);
            _bookSlotCues[slot] = cue;
        }

        _book.AddChild(InkUiTheme.CreateDivider(InkUiTheme.BrassDim));

        // Section 2: 3-school card library with emblems + calligraphy row labels
        _book.AddChild(InkUiTheme.StyleTitle(MakeLabel("贰 · 三派剑诀录（亮色已习得，淡墨待升级参悟）", 15, InkUiTheme.TitleGold), 15, InkUiTheme.TitleGold));
        for (int school = 0; school < 3; school++)
        {
            var sc = (SwordSchool)school;
            var row = Row(_book);
            row.AddThemeConstantOverride("separation", 8);

            var emblem = new TextureRect
            {
                Texture = InkUiTheme.Emblem(school),
                CustomMinimumSize = new Vector2(26, 26),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter
            };
            row.AddChild(emblem);

            var tag = InkUiTheme.StyleTitle(MakeLabel(SwordManual.SchoolName(sc), 16, SwordManual.SchoolPrimary(sc)), 16, SwordManual.SchoolPrimary(sc));
            tag.CustomMinimumSize = new Vector2(44, 36);
            tag.VerticalAlignment = VerticalAlignment.Center;
            row.AddChild(tag);

            for (int verse = 0; verse < 3; verse++)
            {
                int id = school * 3 + verse;
                var button = Tool(row, "", () => { _bookKeyboard.Cancel(); _chosenCard = id; Refresh(); });
                button.CustomMinimumSize = new Vector2(0, 38);
                button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                _bookCards[id] = button;
            }
        }

        // Section 3: Selected card scroll annotation box + unequip button
        var detailPanel = new PanelContainer();
        detailPanel.AddThemeStyleboxOverride("panel", InkUiTheme.MakeFlatBox(InkUiTheme.InkDeepBg, InkUiTheme.BrassMid, 1, 5, 14, 10));
        InkUiTheme.AttachOrnament(detailPanel, InkUiTheme.BrassDim, showPaper: true, cornerSize: 8f, inset: 3f);
        _book.AddChild(detailPanel);

        var detailRow = new HBoxContainer();
        detailRow.AddThemeConstantOverride("separation", 12);
        detailPanel.AddChild(detailRow);

        _bookDetail = MakeLabel("", 14, InkUiTheme.XuanWhite);
        _bookDetail.Name = "SwordBookDetail";
        _bookDetail.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _bookDetail.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _bookDetail.CustomMinimumSize = new Vector2(0, 56);
        detailRow.AddChild(_bookDetail);

        _bookReserve = Tool(detailRow, "从槽位卸下", () =>
        { _bookKeyboard.Cancel(); if (_chosenCard >= 0) _sim?.MoveInkCard(_chosenCard, null); Refresh(); });
        _bookReserve.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
        _bookReserve.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        _bookReserve.CustomMinimumSize = new Vector2(114, 38);
        QuietDecisionButton(_bookReserve);
    }

    private void UpdateCardBook(CombatSimulation sim)
    {
        var m = sim.World.Manual;
        _book.Visible = m.CardsActive;
        _legacySlots.Visible = !m.CardsActive;
        bool keyboard = InkBookKeyboard.Editable(sim) && !_metaArchiveOpen && !_settingsTabOpen;
        if (!keyboard) _bookKeyboard.Cancel();
        if (!m.CardsActive) { _chosenCard = -1; _hoverSlot = null; return; }
        if (_chosenCard < 0 || m.RankOf(_chosenCard) <= 0)
        {
            _bookKeyboard.Cancel();
            _chosenCard = Enumerable.Range(0, InkCards.CardCount).FirstOrDefault(x => m.RankOf(x) > 0, -1);
        }

        for (int i = 0; i < InkCards.CardCount; i++)
        {
            int rank = m.RankOf(i);
            int sc = (int)InkCards.School(i);
            var btn = _bookCards[i];
            btn.Disabled = rank == 0;
            if (rank == 0)
            {
                btn.Text = InkCards.Name(i) + " · 未习得";
                btn.TooltipText = "升级三选一时有概率习得";
                btn.AddThemeStyleboxOverride("normal", CardLockedStyle);
                btn.AddThemeStyleboxOverride("disabled", CardLockedStyle);
                btn.AddThemeColorOverride("font_disabled_color", new Color(.44f, .50f, .58f, .78f));
            }
            else
            {
                bool chosen = _chosenCard == i;
                ActionSlot? where = m.EquippedSlot(i);
                string loc = where is ActionSlot s ? $" [{SwordManual.SlotName(s)}]" : " [未装]";
                btn.Text = (chosen ? "◆ " : "") + InkCards.Name(i) + $" · {rank}重" + (m.IsEvolved(i) ? " ★化境" : "") + loc;
                btn.TooltipText = where is ActionSlot cur ? SlotEffectForBook(i, cur) : "已习得，点击后选择上方动作槽装入";
                var style = chosen ? CardSelectedStyles[sc] : CardOwnedStyles[sc];
                btn.AddThemeStyleboxOverride("normal", style);
                btn.AddThemeStyleboxOverride("hover", CardSelectedStyles[sc]);
                btn.AddThemeStyleboxOverride("pressed", CardSelectedStyles[sc]);
                btn.AddThemeColorOverride("font_color", chosen ? Colors.White : new Color(.88f, .92f, .96f));
            }
        }

        ActionSlot? old = _chosenCard >= 0 ? m.EquippedSlot(_chosenCard) : null;
        ActionSlot? pending = _bookKeyboard.Target ?? (_hoverSlot is ActionSlot hv && hv != old ? hv : null);
        for (int i = 0; i < InkCards.SlotCount; i++)
        {
            ActionSlot slot = (ActionSlot)i;
            var cards = m.EquippedCards(slot);
            bool full = cards.Count >= InkCards.Capacity;
            bool isCurrent = _chosenCard >= 0 && old == slot;
            bool isPreview = _chosenCard >= 0 && pending == slot;

            var btn = _bookDestinations[i];
            btn.Disabled = _chosenCard < 0 || isCurrent || full;
            btn.TooltipText = _chosenCard < 0 ? "" : SlotEffectForBook(_chosenCard, slot);

            Color accentCol = cards.Count > 0
                ? SwordManual.SchoolPrimary(InkCards.School(cards[0]))
                : InkUiTheme.BrassDim;
            _bookSlotAccents[i].Color = accentCol;
            _bookSlotIcons[i].Texture = cards.Count > 0
                ? InkUiTheme.Emblem((int)InkCards.School(cards[0]))
                : InkUiTheme.Emblem(3);
            _bookSlotIcons[i].Modulate = cards.Count > 0 ? Colors.White : new Color(0.55f, 0.52f, 0.48f, 0.65f);
            _bookSlotOrns[i].Accent = isPreview ? InkUiTheme.JadeAccent : isCurrent ? InkUiTheme.BrassBright : accentCol;
            _bookSlotOrns[i].QueueRedraw();
            _bookSlotHeads[i].Text = $"{BookSlotKeys[i]} · {SwordManual.SlotName(slot)} ({cards.Count}/{InkCards.Capacity})";
            _bookSlotBodies[i].Text = cards.Count == 0 ? BookSlotBase[i] : string.Join("、", cards.Select(InkCards.Name));
            _bookSlotBodies[i].AddThemeColorOverride("font_color", cards.Count == 0 ? InkUiTheme.MutedInk : InkUiTheme.XuanWhite);

            if (isPreview)
            {
                _bookSlotCues[i].Text = _bookKeyboard.Target == slot ? "▶ 按 Enter 装入" : "▶ 点击移入此槽";
                _bookSlotCues[i].AddThemeColorOverride("font_color", new Color(.58f, .96f, .88f));
                btn.AddThemeStyleboxOverride("normal", SlotPreviewStyle);
                btn.AddThemeStyleboxOverride("hover", SlotPreviewStyle);
                btn.AddThemeStyleboxOverride("disabled", SlotPreviewStyle);
            }
            else if (isCurrent)
            {
                _bookSlotCues[i].Text = "● 当前所在槽位";
                _bookSlotCues[i].AddThemeColorOverride("font_color", new Color(1f, .86f, .52f));
                btn.AddThemeStyleboxOverride("normal", SlotCurrentStyle);
                btn.AddThemeStyleboxOverride("disabled", SlotCurrentStyle);
            }
            else if (full)
            {
                _bookSlotCues[i].Text = "槽位已满";
                _bookSlotCues[i].AddThemeColorOverride("font_color", new Color(.62f, .52f, .52f));
                btn.AddThemeStyleboxOverride("normal", SlotIdleStyle);
                btn.AddThemeStyleboxOverride("disabled", SlotIdleStyle);
            }
            else if (_chosenCard >= 0)
            {
                _bookSlotCues[i].Text = "点击移入此槽";
                _bookSlotCues[i].AddThemeColorOverride("font_color", new Color(.64f, .82f, .90f));
                btn.AddThemeStyleboxOverride("normal", SlotTargetStyle);
                btn.AddThemeStyleboxOverride("hover", SlotPreviewStyle);
                btn.AddThemeStyleboxOverride("pressed", SlotPreviewStyle);
            }
            else
            {
                _bookSlotCues[i].Text = "";
                btn.AddThemeStyleboxOverride("normal", SlotIdleStyle);
                btn.AddThemeStyleboxOverride("disabled", SlotIdleStyle);
            }
        }

        _bookReserve.Disabled = !old.HasValue;
        _bookDetail.Text = _chosenCard >= 0
            ? BookFocusDetail(m, _chosenCard, old, pending)
            : "先在上方剑诀库中选一张已习得的剑诀，再点击动作槽位装入。";
        UpdateLanternTrialControls(sim);
    }

    private static string BookSlotContents(SwordManual book, ActionSlot slot)
    {
        var cards = book.EquippedCards(slot);
        return cards.Count == 0 ? "无诀（基础动作）" : string.Join("、", cards.Select(InkCards.Name));
    }

    private static string BookFocusDetail(SwordManual book, int id, ActionSlot? current, ActionSlot? pending)
    {
        string name = InkCards.Name(id);
        int rank = book.RankOf(id);
        string Detail(ActionSlot action) => rank >= 2 && id % 3 == 0 && action == ActionSlot.Light
            ? SlotEffectForBook(id, action) + " · " + CombatSimulation.SecondVerseHint(InkCards.School(id))
            : SlotEffectForBook(id, action);
        string position = current is ActionSlot source
            ? $"已装在【{SwordManual.SlotName(source)}】第 {book.EquippedCards(source).TakeWhile(card => card != id).Count() + 1} 位"
            : "当前未装入槽位";
        if (pending is ActionSlot target)
        {
            string status = current == target ? "（本槽）"
                : book.EquippedCards(target).Count >= InkCards.Capacity ? "（已满）" : "（未确认）";
            return $"{name} · {rank}重 · 预览移至 {SwordManual.SlotName(target)}{status} · 槽内：{BookSlotContents(book, target)}\n"
                + "移入效果：" + Detail(target);
        }

        string evolve = book.IsEvolved(id) ? "已达成化境" : $"化境条件：升至 3 重 ＋ 习得「{InkCards.Name(InkCards.Partner(id))}」";
        return current is ActionSlot slot
            ? $"{name} · {rank}重 · {position} · 槽内：{BookSlotContents(book, slot)}\n"
                + "当前效果：" + Detail(slot) + "  |  " + evolve
            : $"{name} · {rank}重 · {position}（点击上方任意动作槽即可装入）\n" + evolve;
    }

    // Use the real school action and the verse's own extra, not a benefit from a different verse.
    internal static string SlotEffectForBook(int id, ActionSlot slot)
    {
        if (!InkCards.IsCard(id) || (uint)slot >= InkCards.SlotCount) return "";
        var school = InkCards.School(id);
        int verse = id % 3;
        if (school == SwordSchool.ReturnEdge && slot == ActionSlot.Ultimate)
            return verse switch
            {
                1 => "开大时以剑影追斩，倾向先追伤敌",
                2 => "开大时在目标附近留守剑",
                _ => "开大时另有剑影追斩近敌"
            };

        string effect = (school, slot) switch
        {
            (SwordSchool.ReturnEdge, ActionSlot.Light) => "普攻带延后的剑影补斩",
            (SwordSchool.ReturnEdge, ActionSlot.Heavy) => "重斩分出两道剑气",
            (SwordSchool.ReturnEdge, ActionSlot.Dash) => "闪避起步处附近留下追斩的剑影",
            (SwordSchool.Thunder, ActionSlot.Light) => id == InkCards.Starter(SwordSchool.Thunder)
                ? "普攻命中向邻敌传雷；连斩同一独敌三次可引雷"
                : "普攻命中向邻敌传雷",
            (SwordSchool.Thunder, ActionSlot.Heavy) => "剑气命中向邻敌传雷",
            _ => InkCards.SlotHint(InkCards.Starter(school), slot)
        };
        string extra = verse switch
        {
            1 => "；余招偏向追袭伤敌",
            2 => school switch
            {
                SwordSchool.ReturnEdge => "；另可在目标附近留守剑",
                SwordSchool.Thunder => "；另可在目标处种雷印",
                _ => "；另可在目标处留养息灯"
            },
            _ => ""
        };
        return effect + extra;
    }
}
