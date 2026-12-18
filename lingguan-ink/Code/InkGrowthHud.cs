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
                : id >= 0 ? $"{i + 1}  {DraftSeat(i)}\n" + CombatSimulation.GrowthLabel(id) : "暂无合格奖励";
            _banish[i].Disabled = starter || id < 0 || !sim.CanBanishGrowth(id);
        }
    }
}
