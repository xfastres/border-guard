using System;
using System.Collections.Generic;

namespace LingguanInk;

// One bridge for HUD and replays: hand policy, legal acquisitions, reserve grants and effects
// must not be bypassed by a separately implemented diagnostic or by selection through a GUI.
public static class V12GrowthService
{
    public static IEnumerable<V12GrowthPick> Catalog(SwordManual manual)
    {
        for(int id=0;id<InkCards.RewardCount;id++) if(manual.CanAcquire(id))
            yield return new(id,V12BuildBook.Priority(manual,id),InkCards.IsSurprise(id));
    }
    public static bool Choose(V12GrowthRun run,CombatSimulation sim,int id) =>
        run.Choose(id, reward => {
            var hero=sim.World.Hero;
            switch(reward)
            {
                case V12GrowthRun.Sand: return true;
                case V12GrowthRun.Tonic: hero.Hp=Math.Min(hero.MaxHp,hero.Hp+30f);return true;
                case V12GrowthRun.Intent:hero.Intent=Math.Min(hero.MaxIntent,hero.Intent+35f);return true;
                default:return V12BuildBook.Acquire(sim.World.Manual,reward);
            }
        });
    public static bool Breathe(V12GrowthRun run,HeroState hero)
    {
        if (hero.Hp >= hero.MaxHp && hero.Intent >= hero.MaxIntent) return false;
        return run.SpendThreeShards(() => {
            hero.Hp=Math.Min(hero.MaxHp,hero.Hp+24f);hero.Intent=Math.Min(hero.MaxIntent,hero.Intent+24f);
        });
    }
    public static void Natural(HeroState hero)
    {
        // Actual sword hits use DamageMult. This is local tempering, not permanent power.
        hero.DamageMult+=.02f;
        hero.Intent=Math.Min(hero.MaxIntent,hero.Intent+5f);
    }
    public static string SlotName(ActionSlot slot) => slot switch
    {
        ActionSlot.Light=>"发剑",ActionSlot.Heavy=>"收剑",ActionSlot.Flying=>"御剑",
        ActionSlot.Dash=>"身法",ActionSlot.Ultimate=>"爆发",_=>"备选"
    };
}
