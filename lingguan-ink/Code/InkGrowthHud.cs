using System;
using Godot;

namespace LingguanInk;

public partial class InkHud
{
    private VBoxContainer _growthPanel = null!, _manualTools = null!;
    private HBoxContainer _growthActions = null!;
    private Label _growthNote = null!;
    private readonly Button[] _growthButtons = new Button[3], _banish = new Button[3];
    private readonly int[] _growthIds = new int[3];
    private Button _growthRefresh = null!;
    private sealed record DraftFace(MarginContainer Root, InkFrameOrnament Ornament, ColorRect Accent, TextureRect Emblem, Label Action, Label Effect, Label Name, Label Source, PanelContainer Badge);
    private readonly record struct DraftCopy(string Action, string Effect, string Name, string Tag, Color Accent, int EmblemKind);
    private readonly DraftFace[] _draftFaces = new DraftFace[3];
    private bool _draftLook;
    private readonly StyleBoxFlat _draftNormal = InkUiTheme.MakeFlatBox(InkUiTheme.InkCardBg, InkUiTheme.BrassDim, 1, 5, 6, 4);
    private readonly StyleBoxFlat _draftHover = InkUiTheme.MakeFlatBox(InkUiTheme.InkCardHoverBg, InkUiTheme.BrassBright, 2, 5, 6, 4);
    private readonly StyleBoxFlat _draftPressed = InkUiTheme.MakeFlatBox(new Color(.18f, .155f, .12f, .99f), InkUiTheme.BrassBright, 2, 5, 6, 4);
    private static readonly StyleBoxFlat BanishSubtleNormal = InkUiTheme.MakeFlatBox(new Color(.055f, .052f, .056f, .55f), new Color(.25f, .21f, .18f, .45f), 1, 3, 8, 2);
    private static readonly StyleBoxFlat BanishSubtleHover = InkUiTheme.MakeFlatBox(new Color(.19f, .09f, .09f, .90f), InkUiTheme.VermilionRim, 1, 3, 8, 2);

    private void BuildGrowthPanel(VBoxContainer root)
    {
        _growthPanel = new VBoxContainer { Visible = false };
        _growthPanel.AddThemeConstantOverride("separation", 10);
        root.AddChild(_growthPanel);
        _growthNote = MakeLabel("", 13, new Color(.65f, .73f, .80f));
        var choices = Row(_growthPanel);
        choices.Name = "RewardChoices";
        choices.AddThemeConstantOverride("separation", 12);
        for (int i = 0; i < 3; ++i)
        {
            int k = i;
            var col = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            col.AddThemeConstantOverride("separation", 4);
            choices.AddChild(col);

            var pick = Tool(col, "", () =>
            {
                if (_sim == null) return;
                if (_sim.NeedsStarter) _sim.ChooseGrowthStarter((SwordSchool)k);
                else if (_growthIds[k] >= 0) _sim.AcceptGrowth(_growthIds[k]);
                Refresh();
            });
            pick.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            pick.CustomMinimumSize = new Vector2(0, 148);
            pick.AddThemeFontSizeOverride("font_size", 18);
            pick.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            pick.Name = $"GrowthChoice{i + 1}";
            _growthButtons[i] = pick;
            _draftFaces[i] = BuildDraftFace(pick, i + 1);

            var banishRow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
            col.AddChild(banishRow);
            var banish = Tool(banishRow, "× 屏蔽此项", () =>
            {
                if (_sim != null && _growthIds[k] >= 0) _sim.BanishGrowth(_growthIds[k]);
                Refresh();
            });
            banish.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
            banish.CustomMinimumSize = new Vector2(96, 24);
            banish.AddThemeFontSizeOverride("font_size", 12);
            banish.AddThemeStyleboxOverride("normal", BanishSubtleNormal);
            banish.AddThemeStyleboxOverride("hover", BanishSubtleHover);
            banish.AddThemeStyleboxOverride("pressed", BanishSubtleHover);
            banish.AddThemeColorOverride("font_color", new Color(.58f, .64f, .70f));
            banish.AddThemeColorOverride("font_disabled_color", new Color(.36f, .40f, .45f, .55f));
            banish.TooltipText = "屏蔽后本局不再刷出该选项";
            _banish[i] = banish;
        }
        BuildMetaStarter(_growthPanel);
        _growthActions = Row(_growthPanel);
        _growthRefresh = Tool(_growthActions, "免费刷新（本轮 1 次）", () => { _sim?.RefreshGrowth(); Refresh(); });
        _growthRefresh.Name = "RewardRefresh";
        _growthRefresh.CustomMinimumSize = new Vector2(0, 34);
        var bank = Tool(_growthActions, "暂存，先继续打 (Tab)", () =>
        {
            if (_sim != null && !_sim.NeedsStarter) _sim.World.ManualOpen = false;
            Refresh();
        });
        bank.Name = "RewardBank";
        bank.CustomMinimumSize = new Vector2(0, 34);
        bank.TooltipText = "保留当前三张选项继续战斗，稍后按 Tab 再回来选";
        var skip = Tool(_growthActions, "放弃，换 1 灵砂", () => { _sim?.SkipGrowth(); Refresh(); });
        skip.Name = "RewardSkip";
        skip.CustomMinimumSize = new Vector2(0, 34);
        skip.TooltipText = "放弃本次三选一并获得 1 灵砂；攒够 3 灵砂可在地图「残简」旁按 Shift+F 补大招剑意";
        QuietDecisionButton(_growthRefresh);
        QuietDecisionButton(bank);
        QuietDecisionButton(skip);
        _growthPanel.AddChild(_growthNote);
    }

    private static StyleBoxFlat DecisionFrame(Color fill, Color border, int radius = 8) => new()
    {
        BgColor = fill, BorderColor = border,
        BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
        CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius,
        CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
        ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 2, ContentMarginBottom = 2
    };

    private static void QuietDecisionButton(Button button)
    {
        button.AddThemeStyleboxOverride("normal", InkUiTheme.MakeFlatBox(InkUiTheme.InkDeepBg, InkUiTheme.BrassDim, 1, 4, 10, 4));
        button.AddThemeStyleboxOverride("hover", InkUiTheme.MakeFlatBox(new Color(.15f, .135f, .11f, .95f), InkUiTheme.BrassMid, 1, 4, 10, 4));
        button.AddThemeColorOverride("font_color", InkUiTheme.XuanWhite);
    }

    private DraftFace BuildDraftFace(Button pick, int number)
    {
        // Tall vertical wuxia sword-tablet face. Button owns hit-testing; children ignore mouse.
        var ornament = InkUiTheme.AttachOrnament(pick, InkUiTheme.BrassMid, showPaper: true, cornerSize: 10f, inset: 4f);
        var root = new MarginContainer { Name = "DraftFace", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        pick.AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddThemeConstantOverride("margin_left", 16);
        root.AddThemeConstantOverride("margin_right", 16);
        root.AddThemeConstantOverride("margin_top", 12);
        root.AddThemeConstantOverride("margin_bottom", 13);
        var face = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        face.AddThemeConstantOverride("separation", 8);
        root.AddChild(face);

        var accent = new ColorRect
        {
            CustomMinimumSize = new Vector2(0, 3),
            Color = InkUiTheme.BrassBright,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        face.AddChild(accent);

        var head = Row(face);
        head.AddThemeConstantOverride("separation", 8);
        head.MouseFilter = Control.MouseFilterEnum.Ignore;
        // Vermilion seal numeral stamp
        var key = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(26, 26), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        key.AddThemeStyleboxOverride("panel", InkUiTheme.MakeFlatBox(InkUiTheme.VermilionFill, InkUiTheme.VermilionRim, 1, 3, 2, 1));
        head.AddChild(key);
        var index = InkUiTheme.StyleTitle(MakeLabel(number.ToString(), 15, InkUiTheme.TitleGold), 15, InkUiTheme.TitleGold);
        index.HorizontalAlignment = HorizontalAlignment.Center;
        index.VerticalAlignment = VerticalAlignment.Center;
        index.MouseFilter = Control.MouseFilterEnum.Ignore;
        key.AddChild(index);

        var emblem = new TextureRect
        {
            CustomMinimumSize = new Vector2(30, 30),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        head.AddChild(emblem);

        var action = MakeLabel("", 14, InkUiTheme.JadeAccent);
        action.Name = "DraftAction";
        action.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        action.VerticalAlignment = VerticalAlignment.Center;
        action.MouseFilter = Control.MouseFilterEnum.Ignore;
        head.AddChild(action);

        face.AddChild(InkUiTheme.CreateDivider(InkUiTheme.BrassDim));

        var effect = MakeLabel("", 19, InkUiTheme.XuanWhite);
        effect.Name = "DraftEffect";
        effect.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        effect.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        effect.VerticalAlignment = VerticalAlignment.Center;
        effect.MouseFilter = Control.MouseFilterEnum.Ignore;
        face.AddChild(effect);

        var foot = Row(face);
        foot.MouseFilter = Control.MouseFilterEnum.Ignore;
        var name = InkUiTheme.StyleTitle(MakeLabel("", 16, InkUiTheme.TitleGold), 16, InkUiTheme.TitleGold);
        name.Name = "DraftName";
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        name.MouseFilter = Control.MouseFilterEnum.Ignore;
        foot.AddChild(name);
        var badge = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        badge.AddThemeStyleboxOverride("panel", InkUiTheme.MakeFlatBox(InkUiTheme.InkDeepBg, InkUiTheme.BrassDim, 1, 3, 7, 2));
        foot.AddChild(badge);
        var source = MakeLabel("", 12, InkUiTheme.XuanWhite);
        source.Name = "DraftSource";
        source.MouseFilter = Control.MouseFilterEnum.Ignore;
        badge.AddChild(source);
        return new DraftFace(root, ornament, accent, emblem, action, effect, name, source, badge);
    }

    private void PaintDraftLook(bool draft)
    {
        if (_draftLook == draft) return;
        _draftLook = draft;
        _manualPanel.AddThemeStyleboxOverride("panel", draft ? _draftFrame : _manualFrame);
        _manualOrnament.Accent = draft ? InkUiTheme.BrassBright : InkUiTheme.BrassMid;
        _manualOrnament.QueueRedraw();
        foreach (var pick in _growthButtons)
        {
            pick.CustomMinimumSize = new Vector2(0, draft ? 226 : 148);
            if (draft)
            {
                pick.AddThemeStyleboxOverride("normal", _draftNormal);
                pick.AddThemeStyleboxOverride("hover", _draftHover);
                pick.AddThemeStyleboxOverride("pressed", _draftPressed);
            }
            else
            {
                pick.RemoveThemeStyleboxOverride("normal");
                pick.RemoveThemeStyleboxOverride("hover");
                pick.RemoveThemeStyleboxOverride("pressed");
            }
        }
    }

    private static bool IsRareReward(int id) =>
        InkCards.IsSurprise(id) || id is 103 or 104 || id == InkMetaRewardPool.VigilReward;

    // Read the current book; never simulate accepting, rolling or placing a card.
    private static DraftCopy GrowthChoice(SwordManual book, int id)
    {
        var goldAccent = new Color(.94f, .76f, .38f);
        var perkAccent = new Color(.64f, .82f, .64f);
        if (!InkCards.IsCard(id))
        {
            bool rare = IsRareReward(id);
            string tag = rare ? "★ 稀有" : "本局属性";
            Color accent = rare ? goldAccent : perkAccent;
            int emblem = rare ? 4 : 3;
            string header = rare ? "稀有强化" : "本局收益";
            string full = CombatSimulation.GrowthLabel(id);
            int at = full.IndexOf('：');
            if (at >= 0) return new(header, full[(at + 1)..], full[..at], tag, accent, emblem);
            int nl = full.IndexOf('\n');
            if (nl >= 0) return new(header, full[(nl + 1)..], full[..nl], tag, accent, emblem);
            return new(header, full, "", tag, accent, emblem);
        }

        int rank = book.RankOf(id);
        var school = InkCards.School(id);
        int scIdx = (int)school;
        Color scColor = SwordManual.SchoolPrimary(school);
        string schoolTag = SwordManual.SchoolName(school) + "派";
        string name = InkCards.Name(id) + (rank == 0 ? " · 新诀" : rank + 1 == InkCards.MaxRank ? $" · {rank}→{rank + 1} 重(满)" : $" · {rank}→{rank + 1} 重");
        if (rank == 0)
        {
            var slot = InkCards.PreferredSlot(id);
            if (book.EquippedCards(slot).Count >= InkCards.Capacity)
                return new("收入剑谱", $"{SwordManual.SlotName(slot)}槽已满；先收入剑谱", name, schoolTag, scColor, scIdx);
            string effect = book.Has(slot, school) ? id switch
            {
                3 => "连斩同一独敌三次可引雷",
                1 or 4 or 7 => "追加攻击优先追击伤敌",
                2 => "在目标附近留下守剑协同斩击",
                5 => "在目标处再种一枚雷印",
                8 => "在目标处另留一盏养息灯回血",
                _ => "已有同派效果，升至二重后强化追加攻击"
            } : (slot, school) switch
            {
                (ActionSlot.Light, SwordSchool.ReturnEdge) => "挥剑后留下剑影复斩原扇面",
                (ActionSlot.Light, SwordSchool.Thunder) => "命中向邻敌传雷；独敌三斩引雷",
                (ActionSlot.Light, SwordSchool.Lantern) => "灼杀敌人处绽开火莲",
                (ActionSlot.Heavy, SwordSchool.ReturnEdge) => "重斩分出两道交叉剑气",
                (ActionSlot.Dash, SwordSchool.Thunder) => "沿途布下三枚雷印，触碰或引爆伤敌",
                (ActionSlot.Dash, SwordSchool.Lantern) => "起步处留火环，站在圈内可回血",
                (ActionSlot.Flying, SwordSchool.ReturnEdge) => "八柄飞剑呈扇形穿透前方敌人",
                (ActionSlot.Flying, SwordSchool.Thunder) => "飞剑命中后向邻敌传雷",
                (ActionSlot.Flying, SwordSchool.Lantern) => "飞剑命中后绽开火莲",
                _ => SlotEffectForBook(id, slot)
            };
            return new($"新诀 · 装入 {RewardAction(slot)}", effect, name, schoolTag, scColor, scIdx);
        }

        if (book.EquippedSlot(id) is not ActionSlot actualSlot)
            return new("暂未装入", "装入前不生效（按 Tab 装入槽位启用）", name, schoolTag, scColor, scIdx);
        string partner = InkCards.Name(InkCards.Partner(id));
        string upgrade = rank + 1 == InkCards.MaxRank
            ? (book.RankOf(InkCards.Partner(id)) > 0
                ? "满级化境：追加攻击可再追击附近 1 名敌人"
                : $"满级强化：追加攻击可再攻原目标（配「{partner}」化境）")
            : rank == 1 && id % 3 == 0 && actualSlot != ActionSlot.Ultimate
                ? (actualSlot == ActionSlot.Light ? "普攻补击 · " + CombatSimulation.SecondVerseHint(school) : "出招时额外补击前方 1 名敌人")
                : "强化本剑诀的追加伤害威力";
        return new($"升阶 · {RewardAction(actualSlot)}", upgrade, name, schoolTag, scColor, scIdx);
    }

    private static string RewardAction(ActionSlot slot) => slot switch
    {
        ActionSlot.Light => "普攻 J", ActionSlot.Heavy => "重击 K", ActionSlot.Dash => "闪避 空格",
        ActionSlot.Flying => "飞剑 E", _ => "绝技 Q"
    };

    private void RefreshGrowthPanel(CombatSimulation sim)
    {
        bool starter = sim.NeedsStarter;
        var offer = sim.GrowthOffer;
        _growthPanel.Visible = starter || offer != null;
        _manualTools.Visible = !_growthPanel.Visible;
        float halfHeight = starter ? 220 : offer != null ? 256 : 316;
        _manualPanel.OffsetTop = -halfHeight;
        _manualPanel.OffsetBottom = halfHeight;
        RefreshMetaStarter(sim);
        PaintDraftLook(!starter && offer != null);
        if (!_growthPanel.Visible) return;
        _manualTitle.Text = starter ? "选一式初始剑法，再入妖潮"
            : sim.GrowthPending > 1 ? $"境界突破 · 参悟三选一  (剩余 ×{sim.GrowthPending})"
            : "境界突破 · 参悟三选一";
        _manualHint.Text = starter ? "按 1、2、3 或点击剑帖选择。只为普攻装入初始剑诀，升级后可自由跨派搭配。"
            : "按 1、2、3 或点击剑帖选择。收入剑谱的剑诀需先装入。";
        _growthNote.Text = starter ? "重击、闪避、飞剑与绝技均已开放（默认仅自动普攻，可在剑谱设置中调整）。"
            : $"当前灵砂：{sim.GrowthShards}（攒满 3 灵砂可在地图「残简」旁按 Shift+F 补大招剑意）";
        _growthActions.Visible = !starter;
        _growthRefresh.Disabled = offer == null || offer.Refreshed;
        _growthRefresh.Text = offer is { Refreshed: true } ? "本轮已刷新" : "免费刷新（本轮 1 次）";
        for (int i = 0; i < 3; i++)
        {
            int count = offer?.Rows.Count ?? 0;
            int id = i < count ? offer!.Rows[i] : -1;
            _growthIds[i] = id;
            var pick = _growthButtons[i];
            var face = _draftFaces[i];
            pick.Disabled = !starter && id < 0;
            face.Root.Visible = !starter;
            face.Ornament.Visible = !starter;
            _banish[i].Visible = !starter;
            if (starter)
            {
                string style = i switch {
                    0 => "剑影复斩 · 拉成一线\n二重  K 后横移收剑",
                    1 => "邻敌传雷 · 聚怪引爆\n二重  普攻接 K 雷爆",
                    _ => "灼杀开莲 · 换位回血\n二重  闪避留火，K 引爆"
                };
                pick.Text = SwordManual.SchoolName((SwordSchool)i) + "\n" + style;
                pick.AccessibilityName = "";
            }
            else
            {
                pick.Text = "";
                var copy = id >= 0 ? GrowthChoice(sim.World.Manual, id) : new("未开放", "暂无合格奖励", "", "", InkUiTheme.BrassDim, 3);
                face.Accent.Color = copy.Accent;
                face.Ornament.Accent = copy.Accent;
                face.Ornament.QueueRedraw();
                face.Emblem.Texture = InkUiTheme.Emblem(copy.EmblemKind);
                face.Action.Text = copy.Action;
                face.Effect.Text = copy.Effect;
                face.Name.Text = copy.Name;
                face.Source.Text = copy.Tag;
                face.Source.AddThemeColorOverride("font_color", copy.Tag.StartsWith("★") ? InkUiTheme.TitleGold : copy.Accent);
                face.Badge.Visible = id >= 0 && copy.Tag.Length > 0;
                face.Root.Modulate = id >= 0 ? Colors.White : new Color(.65f, .62f, .58f);
                pick.AccessibilityName = $"{i + 1} {copy.Action}：{copy.Effect} · {copy.Name}";
            }
            _banish[i].Disabled = starter || id < 0 || !sim.CanBanishGrowth(id);
        }
    }
}
