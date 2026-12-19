using System;
using System.Collections.Generic;

namespace LingguanInk;

internal sealed partial class V12HomeLayer
{
    // Keep the render-time HUD lookup allocation-free once the clamped counters are unchanged.
    // Even extreme combo counts are shown only up to each live milestone.
    private const int TrialLaunches=V12MetaStore.TrialLaunchesRequired;
    private const int TrialReturns=V12MetaStore.TrialReturnHitsRequired;
    private const int TrialFollowups=V12MetaStore.TrialFollowupHitsRequired;
    private const int TrialCopyVariants=3;
    private static readonly string[] _trialProgressCopy=CreateTrialCopy();

    private static string[] CreateTrialCopy()
    {
        var copy=new string[(TrialLaunches+1)*(TrialReturns+1)*(TrialFollowups+1)*TrialCopyVariants];
        for(int cast=0;cast<=TrialLaunches;cast++)
        for(int recall=0;recall<=TrialReturns;recall++)
        for(int follow=0;follow<=TrialFollowups;follow++)
        {
            var progress=$"发剑 {cast}/{TrialLaunches}　回剑命中 {recall}/{TrialReturns}　改向或联动命中 {follow}/{TrialFollowups}";
            copy[TrialCopyIndex(cast,recall,follow,0)]=$"演武试炼 · {progress}　Esc / F4 归府";
            copy[TrialCopyIndex(cast,recall,follow,1)]=$"试炼达成 · {progress}　Esc / F4 归府领印";
            copy[TrialCopyIndex(cast,recall,follow,2)]=$"试炼达成 · {progress}　已持印，Esc / F4 归府";
        }
        return copy;
    }

    private static int TrialCopyIndex(int cast,int recall,int follow,int state)=>
        ((cast*(TrialReturns+1)+recall)*(TrialFollowups+1)+follow)*TrialCopyVariants+state;

    internal static string TrialProgress(V12MetaTrial trial,bool restPractice,bool sealAlreadyHeld=false)
    {
        if(restPractice) return "休整试招 · 不产试印、不计战绩　Esc / F4 返回休整";
        bool qualified=V12MetaStore.IsTrialQualified(trial);
        // The trial accepts the higher of the two alternative routes, not their sum.
        int follow=Math.Max(trial.PaidSteerHits,trial.PaidChainHits);
        return _trialProgressCopy[TrialCopyIndex(
            Math.Clamp(trial.Issued,0,TrialLaunches),Math.Clamp(trial.PaidReturnHits,0,TrialReturns),
            Math.Clamp(follow,0,TrialFollowups),qualified?(sealAlreadyHeld?2:1):0)];
    }

    private void AddRetreatTrack(bool swordPath,long quote)
    {
        if(_store==null)return;
        var status=_store.GetBreakthroughStatus(swordPath);
        var path=swordPath?"剑道":"修仙";
        var unit=swordPath?"条剑理":"点修为";
        if(status.CurrentRealm>=status.MaximumRealm)
        {
            AddCopy($"{path}已达本期上限 · {status.CurrentRealm} 境。",Jade);
            return;
        }
        AddCopy($"{path}：当前 {status.Current} {unit}。不耗试印需 {status.WithoutSealRequired}；用 1 枚试印需 {status.WithSealRequired}。");
        if(status.CanProceed)
        {
            string payment=status.UsesSeal?"将消耗 1 枚试印。":"不消耗试印。";
            AddCopy($"已可突破：{payment}",Jade);
        }
        else
            AddCopy(RetreatNext(status,_store.Profile.Facilities.GetValueOrDefault("dao")>0),Jade);
        var button=AddButton($"尝试{path}突破",()=>Apply(()=>_store.Breakthrough(swordPath,quote),$"{path}突破。"),swordPath?"BreakthroughSword":"BreakthroughCultivation");
        button.Disabled=!status.CanProceed;
    }

    private static string RetreatNext(V12MetaBreakthroughStatus status,bool daoBuilt)
    {
        if(!status.HasSeal&&status.Current>=status.WithSealRequired)
        {
            int missing=status.WithoutSealRequired-status.Current;
            var rest=status.SwordPath?$"再参悟 {missing} 条剑理":$"再积累 {missing} 点修为";
            return $"下一步：演武场领 1 枚试印，或{rest}。";
        }
        int remaining=status.WithSealRequired-status.Current;
        if(status.SwordPath)
            return daoBuilt
                ? $"下一步：将实战发现带到悟道台，再参悟 {remaining} 条即可达到试印门槛。"
                : "下一步：完成妖潮赚材料，归府修好悟道台，再参悟剑理。";
        return $"下一步：下山完成妖潮，胜败归府后结算修为；试印路线还差 {remaining} 点修为。";
    }
}
