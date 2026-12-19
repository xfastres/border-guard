using System;
using System.Linq;

namespace LingguanInk;

public sealed partial class V12MetaStore
{
    private bool AtHome(Func<V12MetaProfile,bool> cmd,long? expectedGeneration=null) =>
        Edit(a=> a.Active!=null ? Reject("历练尚未结束，不能从战场返回洞府结算") : cmd(a.Profile),expectedGeneration);

    public static string DiscoveryName(string id) => id switch {
        "return-thread"=>"回剑穿阵", "steer-weave"=>"折锋转向","chain-weave"=>"连环化生",
        "boss-fall"=>"一剑破关","chain:net" or "net"=>"九霄雷剑","chain:garden" or "garden"=>"焚天剑阵","chain:fault" or "fault"=>"天雷地火",
        _=>id /* Actual verse and linkage IDs remain identifiable when no display name exists here. */
    };
    public int BuildCost(string key) =>
        Profile.Facilities.TryGetValue(key,out var level)? Price(level) : 0;
    private static int Price(int level) => level switch { 0=>2,1=>6,_=>0 };
    public bool BuildFacility(string key,long? expectedGeneration=null) => AtHome(p=>{
        if(!p.Facilities.TryGetValue(key,out var level))return Reject("未知设施");
        int price=Price(level);
        if(price==0)return Reject("已扩建至本期上限");
        if(p.Materials<price)return Reject($"修建需 {price} 灵材，先完成一波妖潮");
        p.Materials-=price;p.Facilities[key]=level+1;return true;
    },expectedGeneration);

    public bool Forge(string coreName,SwordSchool inscription) => AtHome(p=>{
        if(p.Facilities["forge"]==0)return Reject("先修铸剑炉");
        if(!Token(coreName,24)||!Enum.IsDefined(inscription))return Reject("剑名限 1～24 字，铭刻须属三派");
        coreName=coreName.Trim();
        if(p.CoreName==coreName&&p.Inscription==inscription)return Reject("铭刻与剑名未变");
        p.CoreName=coreName;p.Inscription=inscription;return true;
    });

    // The sword pool keeps an attuned blade, not copies of an entire previous build.
    public int SupportCost(SwordSchool school) => SupportCost(Profile,school);
    private static int SupportCost(V12MetaProfile p,SwordSchool school) =>
        !Enum.IsDefined(school) || p.Vault.Contains(school) ? 0 : p.Facilities["pool"] switch {1=>2,2=>1,_=>0};

    public bool EquipSupport(SwordSchool school,long? expectedGeneration=null) => AtHome(p=>{
        if(!Enum.IsDefined(school)||p.Facilities["pool"]==0)return Reject("须修万剑池并选择辅剑");
        if(p.Support==school)return Reject("该辅剑已随行");
        if(!p.Vault.Contains(school)) {
            int price=SupportCost(p,school);
            if(p.Materials<price)return Reject($"首次纳入剑藏需 {price} 灵材");
            p.Materials-=price;p.Vault=p.Vault.Append(school).Order().ToArray();
        }
        p.Support=school;return true;
    },expectedGeneration);

    // Only real combat witnesses enter the library; an attractive but unproved build cannot be named here.
    public bool Research(string discoveryId,string name) => AtHome(p=>{
        if(p.Facilities["library"]==0)return Reject("先修藏经阁");
        if(!p.Discoveries.Contains(discoveryId) || !Token(name,24))return Reject("仅可为已经实证的剑理命名，限 1～24 字");
        if(!p.NamedArts.ContainsKey(discoveryId) && p.NamedArts.Count>=128)return Reject("剑谱名录已满");
        name=name.Trim();
        if(p.NamedArts.TryGetValue(discoveryId,out string? same)&&same==name&&p.PreparedArt==discoveryId)return Reject("已备下此谱");
        // A genuine older discovery may remain nameable without inventing a missing source.
        if(FindArtSource(p,discoveryId) is {} source)p.ArtPages[discoveryId]=source;
        p.NamedArts[discoveryId]=name;p.PreparedArt=discoveryId;return true;
    });
    public bool Study(string discoveryId) => AtHome(p=>{
        if(p.Facilities["dao"]==0)return Reject("先修悟道台");
        if(!p.Discoveries.Contains(discoveryId))return Reject("须在真实历练中先发现这条剑理");
        if(p.Studied.Contains(discoveryId))return Reject("已领悟此剑理");
        p.Studied=Union(p.Studied,[discoveryId]);p.Insight=checked(p.Insight+2);return true;
    });

    public const int TrialLaunchesRequired=2,TrialReturnHitsRequired=1,TrialFollowupHitsRequired=1;
    public static bool IsTrialQualified(V12MetaTrial? trial) =>
        trial is {Issued:>=TrialLaunchesRequired,PaidReturnHits:>=TrialReturnHitsRequired} && trial.Id!=Guid.Empty &&
        (trial.PaidSteerHits>=TrialFollowupHitsRequired || trial.PaidChainHits>=TrialFollowupHitsRequired);
    public bool RecordTrial(V12MetaTrial trial) => AtHome(p=>{
        if (p.Facilities["arena"]==0)return Reject("演武场未开放");
        if (!IsTrialQualified(trial))return Reject("未得试印：至少两次发剑；以回剑命中，再以改向或联动命中");
        if(p.AcceptedTrialIds.Contains(trial.Id))return Reject("这场演武已受理，重试请重新入场");
        if(p.TrialSeal!=0)return Reject("已持试印，可前往闭关室使用");
        if(p.AcceptedTrialIds.Length>=32)return Reject("本期试炼已完成");
        p.AcceptedTrialIds=p.AcceptedTrialIds.Append(trial.Id).ToArray();
        p.TrialSeal=1;p.ClosedTrialCount=checked(p.ClosedTrialCount+1);return true;
    });
    private const int RealmLimit=3;
    private static int CultNeed(int rank)=>8+rank*8;
    private static int SwordNeed(int rank)=>1+rank;
    public V12MetaBreakthroughStatus GetBreakthroughStatus(bool swordPath) =>
        BreakthroughStatus(Profile,swordPath);
    private static V12MetaBreakthroughStatus BreakthroughStatus(V12MetaProfile profile,bool swordPath)
    {
        int realm=swordPath?profile.SwordRealm:profile.CultivationRealm;
        int current=swordPath?profile.Studied.Length:profile.Cultivation;
        int required=swordPath?SwordNeed(realm):CultNeed(realm);
        int without=swordPath?required+2:required, with=swordPath?required:(required+1)/2;
        bool hasSeal=profile.TrialSeal>0;
        bool canTry=profile.Facilities["retreat"]>0 && realm<RealmLimit;
        bool usesSeal=canTry && hasSeal && current<without && current>=with;
        return new(swordPath,realm,RealmLimit,current,required,without,with,hasSeal,
            canTry&&(current>=without||usesSeal),usesSeal);
    }
    public string BreakthroughHint(bool swordPath)
    {
        var b=GetBreakthroughStatus(swordPath);
        if(b.CurrentRealm>=b.MaximumRealm)return "此路已至本期上限";
        if(swordPath)return $"剑道：已研悟 {b.Current} 条；{b.WithSealRequired} 条加试印，或 {b.WithoutSealRequired} 条自行突破";
        return $"修仙：已有修为 {b.Current}，需 {b.WithoutSealRequired}；或 {b.WithSealRequired} 修为加试印";
    }
    public bool Breakthrough(bool swordPath,long? expectedGeneration=null) => AtHome(p=>{
        var b=BreakthroughStatus(p,swordPath);
        if(p.Facilities["retreat"]<=0)return Reject("闭关室尚不可用");
        if(b.CurrentRealm>=b.MaximumRealm)return Reject(swordPath?"剑道已至本期上限":"修仙已至本期上限");
        if(!b.CanProceed)return Reject(swordPath?"剑道试炼未成；已悟剑理保留，可重试":"修为或试印不足；保留全部积累");
        if(b.UsesSeal)p.TrialSeal=0;
        if(swordPath)p.SwordRealm++;
        else{
            p.Cultivation-=b.UsesSeal?b.WithSealRequired:b.WithoutSealRequired;
            p.CultivationRealm++;
        }
        return true;
    },expectedGeneration);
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
            p.LearnedVerses=V12ArchiveVerses.Normalize(p.LearnedVerses.Concat(legacy.CardsSeen));
            p.Discoveries=Union(p.Discoveries,legacy.CombinationsSeen);
            // Older snapshots have no paid sword-hit or banked-wave evidence. Do not invent them.
            foreach(var h in legacy.History) {
                SwordSchool? school=TrySchool(h.StartingSchool,out var known) ? known : null;
                var f=new V12MetaEvidence(h.Kills,0,0,0,0,0,(int)Math.Min(h.Seconds,100_000_000),
                    V12ArchiveVerses.Normalize(h.Learned),h.Combinations.Where(x=>x.Damage>0).Select(x=>x.Id).Distinct().ToArray());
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
