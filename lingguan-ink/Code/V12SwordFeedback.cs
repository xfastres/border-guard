using Godot;

namespace LingguanInk;

public enum V12SwordHint { FirstShot, SteerOrRecall, ReturningCatch, Anchored, EmptyHeld, Rearm, Basics }
public enum V12BurstStatus { NeedsDeployment, Returning, Cooldown, NeedsIntent, Ready }

/// <summary>A read-only projection of real blade resources. HUD callers may cache this value.</summary>
public readonly record struct V12SwordFeedback(
    V12SwordHint Hint, V12BurstStatus Burst, int Intent, int Cost, int CooldownTenths)
{
    public string GuideText => Hint switch
    {
        V12SwordHint.FirstShot => "瞄准敌人，左键 / J 发剑",
        V12SwordHint.SteerOrRecall => "E 改向 · 横移对线，轻点右键 / K 收剑",
        V12SwordHint.ReturningCatch => "剑回手时，会向来剑一侧斩击近敌",
        V12SwordHint.Anchored => "已有驻剑；长按右键 / K 收回全部剑",
        V12SwordHint.EmptyHeld => "剑匣已空 · 轻点右键 / K 收剑；回匣后松开发剑键再按",
        V12SwordHint.Rearm => "剑已回匣；松开左键 / J，再按可发剑",
        _ => "左键 / J 发剑 · E 改向 · 轻点右键 / K 收剑"
    };

    public string BurstDetail => Burst switch
    {
        V12BurstStatus.NeedsDeployment => $"剑势 {Intent} · 先发剑，再按 Q",
        V12BurstStatus.Returning => $"剑势 {Intent} · 剑在回途中",
        V12BurstStatus.Cooldown => $"剑势 {Intent} · Q 冷却 {CooldownTenths/10}.{CooldownTenths%10} 秒",
        V12BurstStatus.NeedsIntent => $"剑势 {Intent}/{Cost} · 不足以爆发",
        _ => $"Q 可爆发 · 消耗 {Cost} 剑势"
    };

    public string BurstSlotText => Burst switch
    {
        V12BurstStatus.NeedsDeployment => "先发剑",
        V12BurstStatus.Returning => "回剑中",
        V12BurstStatus.Cooldown => $"冷却 {CooldownTenths/10}.{CooldownTenths%10}s",
        V12BurstStatus.NeedsIntent => $"{Intent}/{Cost}",
        _ => "就绪"
    };
}

public sealed partial class CombatSimulation
{
    private V12BurstStatus V12BurstAvailability(int deployed, int returning, int ready)
    {
        if(deployed==0) return returning>0 && ready==0 ? V12BurstStatus.Returning : V12BurstStatus.NeedsDeployment;
        if(!(_v12BurstLock<=0)) return V12BurstStatus.Cooldown;
        return World.Hero.Intent>=V12BurstCost ? V12BurstStatus.Ready : V12BurstStatus.NeedsIntent;
    }

    public V12SwordFeedback V12GetSwordFeedback()
    {
        int ready=0, roaming=0, anchored=0, returning=0;
        foreach(var blade in V12Swords.Blades)
        {
            switch(blade.Phase)
            {
                case V12BladePhase.Ready: ready++; break;
                case V12BladePhase.Outgoing:
                case V12BladePhase.Hover: roaming++; break;
                case V12BladePhase.Anchored: anchored++; break;
                case V12BladePhase.Returning: returning++; break;
            }
        }
        bool heldLatch = _v12FeedbackFireHeld && V12Swords.FireLatched;
        var hint = anchored>0 ? V12SwordHint.Anchored
            : returning>0 ? V12SwordHint.ReturningCatch
            : roaming>0 && ready==0 && heldLatch ? V12SwordHint.EmptyHeld
            : roaming>0 ? V12SwordHint.SteerOrRecall
            : ready>0 && heldLatch ? V12SwordHint.Rearm
            : V12Swords.Catches==0 ? V12SwordHint.FirstShot : V12SwordHint.Basics;
        var burst = V12BurstAvailability(roaming+anchored,returning,ready);
        return new(hint,burst,Mathf.FloorToInt(World.Hero.Intent),(int)V12BurstCost,
            burst==V12BurstStatus.Cooldown ? Mathf.CeilToInt(_v12BurstLock*10f) : 0);
    }
}
