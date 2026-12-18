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

    private void BuildGrowthPanel(VBoxContainer root)
    {
        _growthPanel = new VBoxContainer { Visible = false };
        _growthPanel.AddThemeConstantOverride("separation", 12);
        root.AddChild(_growthPanel);
        _growthNote = MakeLabel("", 16, new Color(.85f, .9f, .98f));
        _growthPanel.AddChild(_growthNote);
        var choices = Row(_growthPanel);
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
            _growthButtons[i] = pick;
            _banish[i] = Tool(_growthBanishRow, $"排除第 {i + 1} 项", () =>
            {
                if (_sim != null && _growthIds[k] >= 0) _sim.BanishGrowth(_growthIds[k]);
                Refresh();
            });
        }
        BuildMetaStarter(_growthPanel);
        _growthActions = Row(_growthPanel);
        _growthRefresh = Tool(_growthActions, "免费刷新", () => { _sim?.RefreshGrowth(); Refresh(); });
        Tool(_growthActions, "暂存，继续战斗", () =>
        {
            if (_sim != null && !_sim.NeedsStarter) _sim.World.ManualOpen = false;
            Refresh();
        });
        Tool(_growthActions, "放弃，换 1 灵砂", () => { _sim?.SkipGrowth(); Refresh(); });
    }

    private static string DraftSeat(int i) => i switch { 0 => "保底", 1 => "随机", _ => "惊喜位" };

    // Read the current book; never simulate accepting, rolling or placing a card.
    private static string GrowthChoiceLabel(SwordManual book, int id)
    {
        if (!InkCards.IsCard(id)) return CombatSimulation.GrowthLabel(id);

        int rank = book.RankOf(id);
        string name = InkCards.Name(id) + (rank == 0 ? " · 新诀" : $" · {rank}→{rank + 1} 重");
        var school = InkCards.School(id);
        if (rank == 0)
        {
            var slot = InkCards.PreferredSlot(id);
            if (book.EquippedCards(slot).Count >= InkCards.Capacity)
                return name + $"\n{SwordManual.SlotName(slot)}槽已满；先收入剑谱";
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
            return name + $"\n{RewardAction(slot)}：{effect}";
        }

        if (book.EquippedSlot(id) is not ActionSlot actualSlot) return name + "\n未装入；装入前不生效";
        string upgrade = rank + 1 == InkCards.MaxRank
            ? (book.RankOf(InkCards.Partner(id)) > 0 ? "余招可再追附近一敌" : "余招可再攻原目标")
            : rank == 1 && id % 3 == 0 && actualSlot != ActionSlot.Ultimate
                ? (actualSlot == ActionSlot.Light ? "命中后补击前方一敌" : "出招时补击前方一敌")
                : "本招的余击更强";
        return name + $"\n{RewardAction(actualSlot)}：{upgrade}";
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
        float halfHeight = starter ? 205 : offer != null ? 235 : 310;
        _manualPanel.OffsetTop = -halfHeight;
        _manualPanel.OffsetBottom = halfHeight;
        RefreshMetaStarter(sim);
        if (!_growthPanel.Visible) return;
        _manualTitle.Text = starter ? "选一式，再入妖潮" : $"境界突破 · 参悟剑诀  ×{sim.GrowthPending}";
        _manualHint.Text = starter ? "只为普攻装入初始剑诀，之后可跨派。"
            : "三选一；暂存不会重抽。排除后，本局不再出现该奖励。";
        _growthNote.Text = starter ? "按 1、2、3 或点击选择。其他基础动作都已开放。"
            : $"灵砂 {sim.GrowthShards} · 残简旁 Shift+F 换剑意   |   按 1、2、3 或点击选择";
        _growthActions.Visible = _growthBanishRow.Visible = !starter;
        _growthRefresh.Disabled = offer == null || offer.Refreshed;
        for (int i = 0; i < 3; i++)
        {
            int count = offer?.Rows.Count ?? 0;
            int id = i < count ? offer!.Rows[i] : -1;
            _growthIds[i] = id;
            _growthButtons[i].Disabled = !starter && id < 0;
            _growthButtons[i].Text = starter
                ? SwordManual.SchoolName((SwordSchool)i) + "\n" + SwordManual.EffectHint(ActionSlot.Light, (SwordSchool)i)
                : id >= 0 ? $"{i + 1}  {DraftSeat(i)}\n" + GrowthChoiceLabel(sim.World.Manual, id) : "暂无合格奖励";
            _banish[i].Disabled = starter || id < 0 || !sim.CanBanishGrowth(id);
        }
    }
}
