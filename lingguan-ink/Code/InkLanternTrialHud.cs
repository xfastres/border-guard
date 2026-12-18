using Godot;

namespace LingguanInk;

public partial class InkHud
{
    private VBoxContainer? _wickTrial;
    private Label _wickTrialStatus = null!;
    private Button _wickHold = null!, _wickRelay = null!;

    private VBoxContainer BuildLanternTrialControls(VBoxContainer book)
    {
        _wickTrial = new VBoxContainer { Visible = false };
        book.AddChild(_wickTrial);
        _wickTrialStatus = MakeLabel("", 14, new Color(.91f,.80f,.68f));
        _wickTrial.AddChild(_wickTrialStatus);
        var paths = Row(_wickTrial);
        _wickHold = Tool(paths, "定灯 · 留在火圈", () =>
        { _sim?.TrySelectLanternTrial(LanternTrialForm.Hold); Refresh(); });
        _wickRelay = Tool(paths, "引灯 · 换位接火", () =>
        { _sim?.TrySelectLanternTrial(LanternTrialForm.Relay); Refresh(); });
        _wickHold.TooltipText = "留在初灯圈内，余焰在原处集中回斩。";
        _wickRelay.TooltipText = "点灯后换位到灯圈外，引火至身侧近敌，可接第二个目标。";
        return _wickTrial;
    }

    private void UpdateLanternTrialControls(CombatSimulation sim)
    {
        if (!sim.LanternTrialEnabled)
        {
            _wickTrial?.Hide();
            return;
        }
        (_wickTrial ?? BuildLanternTrialControls(_book)).Show();
        _wickHold.Disabled = !sim.CanSelectLanternTrial || sim.SelectedLanternTrial == LanternTrialForm.Hold;
        _wickRelay.Disabled = !sim.CanSelectLanternTrial || sim.SelectedLanternTrial == LanternTrialForm.Relay;
        _wickTrialStatus.Text = sim.SelectedLanternTrial switch
        {
            LanternTrialForm.Hold => "守烛试验：定灯 · 在火圈内守住出手点",
            LanternTrialForm.Relay => "守烛试验：引灯 · 到原圈外换位接火",
            _ => "守烛试验：守烛三重＋持有点灯后，选一种余焰"
        };
        if (_chosenCard == CombatSimulation.LanternTrialCard && sim.SelectedLanternTrial != LanternTrialForm.Legacy)
        {
            ActionSlot? where = sim.World.Manual.EquippedSlot(_chosenCard);
            _bookDetail.Text = (where is {} slot ? "已装于 " + SwordManual.SlotName(slot) : "未装入")
                + " · 首次灯圈照常；当前试验选项替换满阶余招。";
        }
    }
}
