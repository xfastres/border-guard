using System;
using System.Collections.Generic;

namespace LingguanInk;

// One bridge for HUD and replays: hand policy, legal acquisitions, reserve grants and effects
// must not be bypassed by a separately implemented diagnostic or by selection through a GUI.
public static class V12GrowthService
{
    public static IEnumerable<V12GrowthPick> Catalog(SwordManual manual,V12GrowthRun? growth=null)
    {
        for(int id=0;id<InkCards.RewardCount;id++)
        {
            int priority=V12BuildBook.Priority(manual,id);
            if(priority>=0)yield return new(id,priority,InkCards.IsSurprise(id));
        }
        if(growth!=null && CanOfferVigil(growth,manual))
            yield return new(InkMetaRewardPool.VigilReward,0,true);
    }
    internal static bool CanOfferVigil(V12GrowthRun growth,SwordManual manual)
    {
        if(!growth.VigilAccess || growth.VigilState!=0 || growth.LevelsGained+1<InkMetaRewardPool.VigilMinLevel)
            return false;
        int first=InkCards.Starter(SwordSchool.Lantern),owned=0;
        for(int id=first;id<first+3;id++)
            if(manual.RankOf(id)>0 && ++owned>=2)return true;
        return false;
    }

    internal static bool TryIgniteVigil(V12GrowthRun growth,CombatSimulation sim)
    {
        var w=sim.World;var hero=w.Hero;
        if(growth.Safe || growth.VigilState!=1 || w.GameOver || w.Victory || hero.Hp<=0 || w.FireRings.Count>=18)
            return false;
        const float radius=148f;
        foreach(var e in w.Enemies)
        {
            if(e.Dead || e.Hp<=0 || e.Pos.DistanceSquaredTo(hero.Pos)>radius*radius)continue;
            if(!growth.ConsumeVigil())return false;
            w.FireRings.Add(new FireRingState{Pos=hero.Pos,Radius=radius,Duration=InkMetaRewardPool.VigilDuration,
                TickTimer=.10f, DamagePerTick=16f*hero.DamageMult, HealHeroInside=true,Automatic=false});
            w.EmitAudio("fire");return true;
        }
        return false;
    }
    public static bool Choose(V12GrowthRun run,CombatSimulation sim,int id) =>
        run.Choose(id, reward => {
            var hero=sim.World.Hero;
            switch(reward)
            {
                case InkMetaRewardPool.VigilReward:
                    return CanOfferVigil(run,sim.World.Manual) && run.ArmVigil();
                case V12GrowthRun.Sand: return true;
                case V12GrowthRun.Tonic: hero.Hp=Math.Min(hero.MaxHp,hero.Hp+30f);return true;
                case V12GrowthRun.Intent:hero.Intent=Math.Min(hero.MaxIntent,hero.Intent+35f);return true;
                default:return V12BuildBook.AcquireOffered(sim.World.Manual,reward);
            }
        });
    internal static string OfferBlockReason(SwordManual manual,int id,V12GrowthRun? growth=null)
    {
        if(id==InkMetaRewardPool.VigilReward)
            return growth!=null && CanOfferVigil(growth,manual)?"":"引渡火灯需在本局达到7级并持有两种不同燃灯诀。";
        if (id is V12GrowthRun.Sand or V12GrowthRun.Tonic or V12GrowthRun.Intent ||
            V12BuildBook.CanAcquireOffered(manual,id)) return "";
        if (InkCards.IsCard(id) && manual.RankOf(id)>=InkCards.MaxRank) return "已达三重，无需重复领取。";
        if (InkCards.IsSurprise(id) && manual.RankOf(id)>0) return "本局已领悟这条剑理。";
        return id switch
        {
            9=>"需要持有回锋与鸣雷剑诀。",
            10=>"需要持有回锋与燃灯剑诀。",
            11=>"需要持有鸣雷与燃灯剑诀。",
            12=>"至少完成一次剑诀进化后才能领悟逆脉血契。",
            _=>"当前不能领取，此次机会仍保留。"
        };
    }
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
