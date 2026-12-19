using System;
using System.Linq;

namespace LingguanInk;

public sealed partial class V12MetaStore
{
    // The same amounts are used by the durable transaction and its recap, never by an independent UI table.
    private static V12MetaGain WaveGain(int wave) => new(5+Math.Min(wave,6),3+Math.Min(wave,6));
    private static V12MetaGain FinaleGain { get; }=new(8,6);
    private static void PayGain(V12MetaProfile p,V12MetaGain gain)
    {
        p.Materials=checked(p.Materials+gain.Materials);
        p.Cultivation=checked(p.Cultivation+gain.Cultivation);
    }
    // Earlier V1.2 safety tickets used these same grants but had no displayed per-run receipt.
    private static V12MetaGain PriorWaveGain(int waves)
    {
        var amount=V12MetaGain.Empty;
        for(int wave=1;wave<=waves;wave++)amount=amount.Plus(WaveGain(wave));
        return amount;
    }

    public V12MetaRecapCopy RecapCopy(Guid runId)
    {
        if(Profile.History.FirstOrDefault(run=>run.Id==runId) is {} played)
        {
            string progress=played.Waves>0
                ? $"已完成 {played.Waves} 潮 · 斩妖 {played.Facts.Kills}"
                : $"未完成首潮 · 斩妖 {played.Facts.Kills}";
            string kept=played.RetainedGain switch {
                null=>"旧档没有逐局的留存材料和修为明细。",
                {Materials:0,Cultivation:0}=>"没有波末收益；完成一潮后，灵材和修为才会入账。",
                var bank=>$"本局带回 {bank.Materials} 灵材、{bank.Cultivation} 修为。"
            };
            string evolution=string.IsNullOrWhiteSpace(played.PendingEvolution) ||
                played.PendingEvolution=="已习剑诀无待补进化" ? "" : "未完成进化 · 下局可试：" + played.PendingEvolution;
            string unlocked=played.NewUnlocks.Length==0 ? "" :
                "新解锁：" + string.Join("、",played.NewUnlocks.Select(UnlockName)) + "。下次历练可用。";
            return new(progress,kept,DescribeDiscoveries(played.NewDiscoveries),NextCourtyardStep(),
                DescribePaidLinks(played.Facts),evolution,unlocked);
        }
        if(Active is {} wave && wave.Id==runId)
        {
            var bank=wave.BankedGain??PriorWaveGain(wave.Wave);
            return new("本次结算尚未写入",
                $"已入账 {bank.Materials} 灵材、{bank.Cultivation} 修为；此后未保存的进度不计入。",
                DescribeDiscoveries(wave.NewDiscoveries),"先解决存档问题，再重试结算。",
                DescribePaidLinks(wave.Facts,"已入账实战联动："));
        }
        return new("没有找到本局结算","未确认本局带回的资源。","","可重载最近安全点。");
    }
    private static string DescribeDiscoveries(string[] ids)
    {
        if(ids.Length==0)return "本局没有新的剑理领悟。";
        string known=string.Join("、",ids.Take(4).Select(DiscoveryName));
        return "已留存剑理：" + known + (ids.Length>4?$" 等 {ids.Length} 条。":"。");
    }

    private string NextCourtyardStep()
    {
        var p=Profile;
        var sword=GetBreakthroughStatus(true);
        var cultivation=GetBreakthroughStatus(false);
        if(sword.CanProceed||cultivation.CanProceed)
            return "回府可去闭关室，尝试" + (sword.CanProceed&&cultivation.CanProceed?"剑道或修仙":sword.CanProceed?"剑道":"修仙") + "突破。";

        string? newArt=p.Discoveries.FirstOrDefault(x=>!p.Studied.Contains(x));
        if(newArt!=null)
        {
            string name=DiscoveryName(newArt);
            if(p.Facilities["dao"]>0)return $"回府可去悟道台参悟「{name}」，推进剑道。";
            int cost=BuildCost("dao");
            if(cost>0&&p.Materials>=cost)return $"回府可用 {cost} 灵材修复悟道台，再参悟「{name}」。";
        }
        if(!sword.HasSeal && p.Facilities["arena"]>0 &&
            ((sword.CurrentRealm<sword.MaximumRealm && sword.Current>=sword.WithSealRequired) ||
             (cultivation.CurrentRealm<cultivation.MaximumRealm && cultivation.Current>=cultivation.WithSealRequired)))
            return "回府可到演武场取试印，再去闭关室突破。";
        int forge=BuildCost("forge");
        if(p.Facilities["forge"]==0 && forge>0&&p.Materials>=forge)
            return $"回府可用 {forge} 灵材修复铸剑炉，给本命剑命名、铭刻。";

        if(p.BankedWaves==0)
        {
            var first=WaveGain(1);
            return $"回府可去演武场练回剑。下一局过首潮会留 {first.Materials} 灵材、{first.Cultivation} 修为。";
        }
        return "想升修仙就再过一潮，想进剑道就试一种没打过的剑法。";
    }
}
