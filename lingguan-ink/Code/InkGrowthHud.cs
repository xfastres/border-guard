using System;
using Godot;

namespace LingguanInk;

public partial class InkHud
{
    private VBoxContainer _growthPanel = null!, _manualTools = null!;
    private HBoxContainer _growthBanishRow = null!, _growthActions = null!;
    private Label _growthNote = null!;
    private readonly Button[] _growthButtons = new Button[3], _banish = new Button[3];
    private readonly int[] _growthIds = new int[3];
    private Button _growthRefresh = null!;
    private sealed record DraftFace(MarginContainer Root, Label Action, Label Effect, Label Name, Label Source);
    private readonly record struct DraftCopy(string Action, string Effect, string Name);
    private readonly DraftFace[] _draftFaces = new DraftFace[3];
    private bool _draftLook;
    private readonly StyleBoxFlat _draftNormal = DecisionFrame(new Color(.097f, .137f, .172f, .98f), new Color(.27f, .36f, .40f));
    private readonly StyleBoxFlat _draftHover = DecisionFrame(new Color(.144f, .202f, .235f, .99f), new Color(.71f, .60f, .40f));
    private readonly StyleBoxFlat _draftPressed = DecisionFrame(new Color(.16f, .23f, .25f, .99f), new Color(.71f, .60f, .40f));

    private void BuildGrowthPanel(VBoxContainer root)
    {
        _growthPanel = new VBoxContainer { Visible = false };
        _growthPanel.AddThemeConstantOverride("separation", 12);
        root.AddChild(_growthPanel);
        _growthNote = MakeLabel("", 14, new Color(.65f, .73f, .79f));
        var choices = Row(_growthPanel);
        choices.Name = "RewardChoices";
        choices.AddThemeConstantOverride("separation", 12);
        _growthBanishRow = Row(_growthPanel);
        for (int i = 0; i < 3; ++i)
        {
            int k = i;
            var pick = Tool(choices, "", () =>
            {
                if (_sim == null) return;
                if (_sim.NeedsStarter) _sim.ChooseGrowthStarter((SwordSchool)k);
                else if (_growthIds[k] >= 0) _sim.AcceptGrowth(_growthIds[k]);
                Refresh();
            });
            pick.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            pick.CustomMinimumSize = new Vector2(0, 130);
            pick.AddThemeFontSizeOverride("font_size", 18);
            pick.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            pick.Name = $"GrowthChoice{i + 1}";
            _growthButtons[i] = pick;
            _draftFaces[i] = BuildDraftFace(pick, i + 1);
            _banish[i] = Tool(_growthBanishRow, $"排除第 {i + 1} 项", () =>
            {
                if (_sim != null && _growthIds[k] >= 0) _sim.BanishGrowth(_growthIds[k]);
                Refresh();
            });
            QuietDecisionButton(_banish[i]);
        }
        BuildMetaStarter(_growthPanel);
        _growthActions = Row(_growthPanel);
        _growthRefresh = Tool(_growthActions, "免费刷新", () => { _sim?.RefreshGrowth(); Refresh(); });
        _growthRefresh.Name = "RewardRefresh";
        var bank = Tool(_growthActions, "暂存，继续战斗", () =>
        {
            if (_sim != null && !_sim.NeedsStarter) _sim.World.ManualOpen = false;
            Refresh();
        });
        bank.Name = "RewardBank";
        var skip = Tool(_growthActions, "放弃，换 1 灵砂", () => { _sim?.SkipGrowth(); Refresh(); });
        skip.Name = "RewardSkip";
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
        button.AddThemeStyleboxOverride("normal", DecisionFrame(new Color(.075f, .10f, .126f, .65f),
            new Color(.20f, .26f, .31f, .75f), 5));
        button.AddThemeStyleboxOverride("hover", DecisionFrame(new Color(.14f, .19f, .22f, .94f),
            new Color(.40f, .48f, .49f), 5));
        button.AddThemeColorOverride("font_color", new Color(.71f, .78f, .82f));
    }

    private DraftFace BuildDraftFace(Button pick, int number)
    {
        // The actual Button owns clicks and keyboard actions; its decorative children do not hit-test.
        var root = new MarginContainer { Name = "DraftFace", MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        pick.AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddThemeConstantOverride("margin_left", 14);
        root.AddThemeConstantOverride("margin_right", 14);
        root.AddThemeConstantOverride("margin_top", 11);
        root.AddThemeConstantOverride("margin_bottom", 11);
        var face = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        face.AddThemeConstantOverride("separation", 6);
        root.AddChild(face);
        var head = Row(face);
        head.MouseFilter = Control.MouseFilterEnum.Ignore;
        var key = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(26, 22) };
        key.AddThemeStyleboxOverride("panel", DecisionFrame(new Color(.20f, .22f, .22f), new Color(.49f, .44f, .34f), 4));
        head.AddChild(key);
        var index = MakeLabel(number.ToString(), 16, new Color(.96f, .83f, .62f));
        index.HorizontalAlignment = HorizontalAlignment.Center;
        index.MouseFilter = Control.MouseFilterEnum.Ignore;
        key.AddChild(index);
        var action = MakeLabel("", 16, new Color(.64f, .84f, .83f));
        action.Name = "DraftAction";
        action.MouseFilter = Control.MouseFilterEnum.Ignore;
        head.AddChild(action);

        var effect = MakeLabel("", 21, new Color(.94f, .94f, .91f));
        effect.Name = "DraftEffect";
        effect.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        effect.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        effect.VerticalAlignment = VerticalAlignment.Center;
        effect.MouseFilter = Control.MouseFilterEnum.Ignore;
        face.AddChild(effect);

        var foot = Row(face);
        foot.MouseFilter = Control.MouseFilterEnum.Ignore;
        var name = MakeLabel("", 14, new Color(.70f, .76f, .81f));
        name.Name = "DraftName";
        name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        name.MouseFilter = Control.MouseFilterEnum.Ignore;
        foot.AddChild(name);
        var badge = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        badge.AddThemeStyleboxOverride("panel", DecisionFrame(new Color(.085f, .119f, .14f),
            new Color(.23f, .31f, .34f), 4));
        foot.AddChild(badge);
        var source = MakeLabel("", 12, new Color(.66f, .74f, .79f));
        source.Name = "DraftSource";
        source.MouseFilter = Control.MouseFilterEnum.Ignore;
        badge.AddChild(source);
        return new DraftFace(root, action, effect, name, source);
    }

    private void PaintDraftLook(bool draft)
    {
        if (_draftLook == draft) return;
        _draftLook = draft;
        _manualPanel.AddThemeStyleboxOverride("panel", draft ? _draftFrame : _manualFrame);
        foreach (var pick in _growthButtons)
        {
            pick.CustomMinimumSize = new Vector2(0, draft ? 154 : 130);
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

    private static string DraftSeat(int i) => i switch { 0 => "保底", 1 => "随机", _ => "惊喜位" };

    // Read the current book; never simulate accepting, rolling or placing a card.
    private static DraftCopy GrowthChoice(SwordManual book, int id)
    {
        if (!InkCards.IsCard(id))
        {
            string full = CombatSimulation.GrowthLabel(id);
            int at = full.IndexOf('：');
            return at < 0 ? new("本局收益", full, "") : new("本局收益", full[(at + 1)..], full[..at]);
        }

        int rank = book.RankOf(id);
        string name = InkCards.Name(id) + (rank == 0 ? " · 新诀" : $" · {rank}→{rank + 1} 重");
        var school = InkCards.School(id);
        if (rank == 0)
        {
            var slot = InkCards.PreferredSlot(id);
            if (book.EquippedCards(slot).Count >= InkCards.Capacity)
                return new("收入剑谱", $"{SwordManual.SlotName(slot)}槽已满；先收入剑谱", name);
            string effect = book.Has(slot, school) ? id switch
            {
                3 => "连斩同一独敌三次可引雷",
                1 or 4 or 7 => "余招优先追击伤敌",
                2 => "在目标附近留下守剑",
                5 => "在目标处再种一枚雷印",
                8 => "在目标处另留一盏养息灯",
                _ => "已有同派效果，二重才添余招"
            } : (slot, school) switch
            {
                (ActionSlot.Light, SwordSchool.ReturnEdge) => "剑影稍后复斩原扇面",
                (ActionSlot.Light, SwordSchool.Thunder) => "命中传雷；独敌三斩可引雷",
                (ActionSlot.Light, SwordSchool.Lantern) => "灼杀处绽开火莲",
                (ActionSlot.Heavy, SwordSchool.ReturnEdge) => "重斩分出两道剑气",
                (ActionSlot.Dash, SwordSchool.Thunder) => "沿途布下三枚雷印",
                (ActionSlot.Dash, SwordSchool.Lantern) => "起步处留火环，圈内可回血",
                (ActionSlot.Flying, SwordSchool.ReturnEdge) => "八柄飞剑呈扇形穿敌",
                (ActionSlot.Flying, SwordSchool.Thunder) => "命中向邻敌传雷",
                (ActionSlot.Flying, SwordSchool.Lantern) => "命中绽开火莲",
                _ => SlotEffectForBook(id, slot)
            };
            return new(RewardAction(slot), effect, name);
        }

        if (book.EquippedSlot(id) is not ActionSlot actualSlot) return new("暂未装入", "装入前不生效", name);
        string upgrade = rank + 1 == InkCards.MaxRank
            ? (book.RankOf(InkCards.Partner(id)) > 0 ? "余招可再追附近一敌" : "余招可再攻原目标")
            : rank == 1 && id % 3 == 0 && actualSlot != ActionSlot.Ultimate
                ? (actualSlot == ActionSlot.Light ? "命中后补击前方一敌" : "出招时补击前方一敌")
                : "本招的余击更强";
        return new(RewardAction(actualSlot), upgrade, name);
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
        float halfHeight = starter ? 205 : offer != null ? 204 : 310;
        _manualPanel.OffsetTop = -halfHeight;
        _manualPanel.OffsetBottom = halfHeight;
        RefreshMetaStarter(sim);
        PaintDraftLook(!starter && offer != null);
        if (!_growthPanel.Visible) return;
        _manualTitle.Text = starter ? "选一式，再入妖潮" : $"境界突破 · 参悟剑诀  ×{sim.GrowthPending}";
        _manualHint.Text = starter ? "按 1、2、3 或点击选择。只为普攻装入初始剑诀，之后可跨派。"
            : "按 1、2、3 或点击卡牌，选一项";
        _growthNote.Text = starter ? "其他基础动作都已开放。"
            : $"灵砂 {sim.GrowthShards} · 残简旁 Shift+F 换剑意   |   暂存保留这一组；排除后本局不再出现";
        _growthActions.Visible = _growthBanishRow.Visible = !starter;
        _growthRefresh.Disabled = offer == null || offer.Refreshed;
        for (int i = 0; i < 3; i++)
        {
            int count = offer?.Rows.Count ?? 0;
            int id = i < count ? offer!.Rows[i] : -1;
            _growthIds[i] = id;
            var pick = _growthButtons[i];
            var face = _draftFaces[i];
            pick.Disabled = !starter && id < 0;
            face.Root.Visible = !starter;
            if (starter)
            {
                pick.Text = SwordManual.SchoolName((SwordSchool)i) + "\n" + SwordManual.EffectHint(ActionSlot.Light, (SwordSchool)i);
                pick.AccessibilityName = "";
            }
            else
            {
                pick.Text = "";
                var copy = id >= 0 ? GrowthChoice(sim.World.Manual, id) : new("未开放", "暂无合格奖励", "");
                face.Action.Text = copy.Action;
                face.Effect.Text = copy.Effect;
                face.Name.Text = copy.Name;
                face.Source.Text = id >= 0 ? DraftSeat(i) : "";
                face.Source.GetParent<PanelContainer>().Visible = id >= 0;
                face.Root.Modulate = id >= 0 ? Colors.White : new Color(.65f, .70f, .76f);
                pick.AccessibilityName = $"{i + 1} {copy.Action}：{copy.Effect} · {copy.Name} · {face.Source.Text}";
            }
            _banish[i].Disabled = starter || id < 0 || !sim.CanBanishGrowth(id);
        }
    }
}
