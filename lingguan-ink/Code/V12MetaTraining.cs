using System;
using System.Linq;

namespace LingguanInk;

public sealed partial class V12MetaStore
{
    private bool AtHome(Func<V12MetaProfile,bool> cmd) =>
        Edit(a=> a.Active!=null ? Reject("历练尚未结束，不能从战场返回洞府结算") : cmd(a.Profile));

    public static string DiscoveryName(string id) => id switch {
        "return-thread"=>"回剑穿阵", "steer-weave"=>"折锋转向","chain-weave"=>"连环化生",
        "boss-fall"=>"一剑破关","chain:net" or "net"=>"九霄雷剑","garden"=>"焚天剑阵","fault"=>"天雷地火",
        _=>id /* Actual verse and linkage IDs remain identifiable when no display name exists here. */
    };
    public int BuildCost(string key) =>
        Profile.Facilities.TryGetValue(key,out var level)? Price(level) : 0;
    private static int Price(int level) => level switch { 0=>2,1=>6,_=>0 };
    public bool BuildFacility(string key) => AtHome(p=>{
        if(!p.Facilities.TryGetValue(key,out var level))return Reject("未知设施");
        int price=Price(level);
        if(price==0)return Reject("已扩建至本期上限");
        if(p.Materials<price)return Reject($"修建需 {price} 灵材，先完成一波妖潮");
        p.Materials-=price;p.Facilities[key]=level+1;return true;
    });

    public bool Forge(string coreName,SwordSchool inscription) => AtHome(p=>{
        if(p.Facilities["forge"]==0)return Reject("先修铸剑炉");
        if(!Token(coreName,24)||!Enum.IsDefined(inscription))return Reject("剑名限 1～24 字，铭刻须属三派");
        coreName=coreName.Trim();
        if(p.CoreName==coreName&&p.Inscription==inscription)return Reject("铭刻与剑名未变");
        p.CoreName=coreName;p.Inscription=inscription;return true;
    });

    // The sword pool keeps an attuned blade, not copies of an entire previous build.
    public bool EquipSupport(SwordSchool school) => AtHome(p=>{
        if(!Enum.IsDefined(school)||p.Facilities["pool"]==0)return Reject("须修万剑池并选择辅剑");
        if(p.Support==school)return Reject("该辅剑已随行");
        if(!p.Vault.Contains(school)) {
            int price=p.Facilities["pool"]==2?1:2;
            if(p.Materials<price)return Reject($"首次纳入剑藏需 {price} 灵材");
            p.Materials-=price;p.Vault=p.Vault.Append(school).Order().ToArray();
        }
        p.Support=school;return true;
    });

    // Only real combat witnesses enter the library; an attractive but unproved build cannot be named here.
    public bool Research(string discoveryId,string name) => AtHome(p=>{
        if(p.Facilities["library"]==0)return Reject("先修藏经阁");
        if(!p.Discoveries.Contains(discoveryId) || !Token(name,24))return Reject("仅可为已经实证的剑理命名，限 1～24 字");
        if(!p.NamedArts.ContainsKey(discoveryId) && p.NamedArts.Count>=128)return Reject("剑谱名录已满");
        name=name.Trim();
        if(p.NamedArts.TryGetValue(discoveryId,out string? same)&&same==name&&p.PreparedArt==discoveryId)return Reject("已备下此谱");
        // Keep the actual loadout and witness, even after the source recap rotates out of recent history.
        if(!p.ArtPages.ContainsKey(discoveryId)) {
            var receipt=p.History.FirstOrDefault(h=>Discover(h.Facts).Contains(discoveryId,StringComparer.Ordinal));
            if(receipt==null)return Reject("这条剑理尚无可归档的完整实战剑谱；再复现一次即可入阁");
            p.ArtPages[discoveryId]=new(receipt.Id,receipt.Seed,discoveryId,receipt.BuildSummary);
        }
        p.NamedArts[discoveryId]=name;p.PreparedArt=discoveryId;return true;
    });
    public bool Study(string discoveryId) => AtHome(p=>{
        if(p.Facilities["dao"]==0)return Reject("先修悟道台");
        if(!p.Discoveries.Contains(discoveryId))return Reject("须在真实历练中先发现这条剑理");
        if(p.Studied.Contains(discoveryId))return Reject("已领悟此剑理");
        p.Studied=Union(p.Studied,[discoveryId]);p.Insight=checked(p.Insight+2);return true;
    });

    public bool RecordTrial(V12MetaTrial trial) => AtHome(p=>{
        if (p.Facilities["arena"]==0)return Reject("演武场未开放");
        if (trial==null || trial.Id==Guid.Empty || trial.Issued<2 || trial.PaidReturnHits<1 ||
            (trial.PaidSteerHits<1 && trial.PaidChainHits<1))return Reject("未得试印：至少两次出令；以回剑命中，再以改向或联动命中");
        if(p.AcceptedTrialIds.Contains(trial.Id))return Reject("这场演武已受理，重试请重新入场");
        if(p.TrialSeal!=0)return Reject("已持试印，可前往闭关室使用");
        if(p.AcceptedTrialIds.Length>=32)return Reject("本期试炼已完成");
        p.AcceptedTrialIds=p.AcceptedTrialIds.Append(trial.Id).ToArray();
        p.TrialSeal=1;p.ClosedTrialCount=checked(p.ClosedTrialCount+1);return true;
    });
    private static int CultNeed(int rank)=>8+rank*8;
    private static int SwordNeed(int rank)=>1+rank;
    public string BreakthroughHint(bool swordPath)
    {
        var p=Profile;
        if((swordPath?p.SwordRealm:p.CultivationRealm)>=3)return "此路已至本期上限";
        if(swordPath)return $"剑道：实悟 {p.Studied.Length}/{SwordNeed(p.SwordRealm)} 条；凭演武试印，或多悟两条自行突破";
        return $"修仙：修为 {p.Cultivation}/{CultNeed(p.CultivationRealm)}，或半数修为加演武试印";
    }
    public bool Breakthrough(bool swordPath) => AtHome(p=>{
        if(p.Facilities["retreat"]<=0)return Reject("闭关室尚不可用");
        if(swordPath){
            if(p.SwordRealm>=3)return Reject("剑道已至本期上限");
            int need=SwordNeed(p.SwordRealm);
            bool extra=p.Studied.Length>=need+2;
            if(p.Studied.Length<need||(!extra&&p.TrialSeal==0))return Reject("剑道试炼未成；已悟剑理保留，可重试");
            if(!extra)p.TrialSeal=0;
            p.SwordRealm++;
        }else{
            if(p.CultivationRealm>=3)return Reject("修仙已至本期上限");
            int need=CultNeed(p.CultivationRealm);
            if(p.Cultivation>=need)p.Cultivation-=need;
            else if(p.TrialSeal>0 && p.Cultivation>=(need+1)/2){p.Cultivation-=(need+1)/2;p.TrialSeal=0;}
            else return Reject("修为或试印不足；保留全部积累");
            p.CultivationRealm++;
        }
        return true;
    });
    public bool SetRegion(int tier) => AtHome(p=>{
        if(tier<0||tier>p.CultivationRealm)return Reject("修仙境界不足或区域无效");
        p.RegionTier=tier;return true;
    });
    public V12MetaPreparation Preparation()
    {
        var p=Profile;
        return new(p.RegionTier,p.CultivationRealm,p.CoreName,p.Inscription,p.Support,
            Math.Max(0,p.CultivationRealm-p.RegionTier),p.PreparedArt);
    }
    public SwordSchool? AwakenedInscription(int completedWave) =>
        completedWave >= (Profile.Facilities["forge"]>=2 || Profile.CoreTemper>=1 ? 1 : 2) ? Profile.Inscription : null;
    public int AwakenedCapacity(int completedWave)
    {
        // The first departure always begins with one core blade. Support and cultivation
        // room wake only after participation in this battle. There is no saved runtime loadout.
        if(completedWave<1)return 1;
        return 1+(Profile.Support!=null && completedWave>=2?1:0)+
            (Profile.CultivationRealm>=1 && completedWave>=3?1:0)+
            (Profile.SwordRealm>=2 && completedWave>=5?1:0)+
            (Profile.CoreTemper>=2 && completedWave>=5?1:0);
    }

    // Explicit, one-time migration from a caller-selected store, never automatic discovery
    // or editing of an old save. Test coverage only supplies synthetic, isolated directories.
    internal bool ImportLegacy(InkMetaStore source)
    {
        var old=source.Load();
        if(old.State!=InkMetaReadState.Ready && old.State!=InkMetaReadState.Recovered)
            return Reject("旧档不存在或不受支持，不迁移");
        return AtHome(p=>{
            if(p.LegacyImported || p.Runs!=0 || p.BankedWaves!=0)return Reject("只能向空白候选档导入一次旧履历");
            var legacy=old.Profile;p.LegacyImported=true;p.Runs=legacy.Runs;p.Wins=legacy.Wins;
            p.LearnedVerses=Union(p.LearnedVerses,legacy.CardsSeen);
            p.Discoveries=Union(p.Discoveries,legacy.CombinationsSeen);
            // Older snapshots have no paid sword-hit or banked-wave evidence. Do not invent them.
            foreach(var h in legacy.History) {
                SwordSchool? school=TrySchool(h.StartingSchool,out var known) ? known : null;
                var f=new V12MetaEvidence(h.Kills,0,0,0,0,0,(int)Math.Min(h.Seconds,100_000_000),
                    h.Learned.ToArray(),h.Combinations.Where(x=>x.Damage>0).Select(x=>x.Id).Distinct().ToArray());
                string build=string.Join(" · ",h.Build.Select(c=>$"{c.Slot}/{c.Id}×{c.Rank}"));
                p.History.Add(new(h.Id,h.Seed,school,h.Won,0,f,BoundLegacySummary(build,4096),
                    BoundLegacySummary(string.Join(" · ",h.PendingEvolutions),1024),[],h.EndedUtc));
            }
            return true;
        });
    }
    private static string BoundLegacySummary(string text,int limit)
    {
        if(text.Length<=limit)return text;
        const string truncated="…（旧档摘要已截断）";
        int length=limit-truncated.Length;
        if(char.IsHighSurrogate(text[length-1]))length--;
        return text[..length]+truncated;
    }

    private static bool TrySchool(string? s,out SwordSchool school)
    {
        switch(s){
            case "return-edge": school=SwordSchool.ReturnEdge;return true;
            case "thunder":school=SwordSchool.Thunder;return true;
            case "lantern":school=SwordSchool.Lantern;return true;
            default:school=default;return false;
        }
    }
}
