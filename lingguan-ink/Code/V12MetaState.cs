using System;
using System.Collections.Generic;
using System.Linq;

namespace LingguanInk;

// A cumulative view of paid gameplay, not forecasts or exercise dummies.
public sealed record V12MetaEvidence(int Kills, int PaidHits, int ReturnHits, int SteerHits,
    int ChainHits, int BossKills, int ActiveSeconds, string[] Learned, string[] Rules, int PaidSwordKills = 0)
{
    public static V12MetaEvidence Empty => new(0,0,0,0,0,0,0,[],[]);
    internal bool Sound() => new[]{Kills,PaidHits,ReturnHits,SteerHits,ChainHits,BossKills,ActiveSeconds}
        .All(x=> x is >=0 and <= 100_000_000) && BossKills<=Kills && PaidSwordKills>=0 && PaidSwordKills<=Kills &&
        V12MetaStore.Ids(Learned,256) && V12MetaStore.Ids(Rules,256);
    internal bool Follows(V12MetaEvidence prior) => Kills>=prior.Kills && PaidHits>=prior.PaidHits &&
        ReturnHits>=prior.ReturnHits && SteerHits>=prior.SteerHits && ChainHits>=prior.ChainHits &&
        BossKills>=prior.BossKills && ActiveSeconds>=prior.ActiveSeconds && PaidSwordKills>=prior.PaidSwordKills &&
        !prior.Rules.Except(Rules).Any() && !prior.Learned.Except(Learned).Any();
}

public sealed record V12MetaArtPage(Guid SourceRun,int? Seed,string Rule,string Build,bool Exact=false)
{
    // Optional pre-R13. Never infer inventory, slot order, or evolution partners from a summary.
    public V12BuildSnapshot? PracticeBook { get; init; }
    public Guid? PracticeSourceRun { get; init; }
    public int? PracticeSeed { get; init; }
}
public sealed record V12MetaTrial(int Issued, int PaidReturnHits, int PaidSteerHits, int PaidChainHits, Guid Id = default);
public sealed record V12MetaGain(int Materials,int Cultivation)
{
    internal static V12MetaGain Empty { get; }=new(0,0);
    internal V12MetaGain Plus(V12MetaGain gain) =>
        new(checked(Materials+gain.Materials),checked(Cultivation+gain.Cultivation));
    internal bool Sound() => Materials>=0 && Cultivation>=0;
}

public sealed record V12MetaRecapCopy(string Progress,string Retained,string Discoveries,string Next,
    string Links="",string Evolution="",string Unlocked="");
public readonly record struct V12MetaUnlocks(bool VoltStarter,bool VigilReward);
public sealed record V12MetaBreakthroughStatus(bool SwordPath,int CurrentRealm,int MaximumRealm,int Current,
    int Required,int WithoutSealRequired,int WithSealRequired,bool HasSeal,bool CanProceed,bool UsesSeal);

public sealed record V12MetaPreparation(int Region, int Realm, string CoreName, SwordSchool? Inscription,
    SwordSchool? Support, int RevisitBonus, string? ResearchedRule);
public sealed record V12MetaCheckpoint(Guid Id, int Seed, SwordSchool Starter, int Wave, int Revision,
    string StateJson, V12MetaEvidence Facts)
{
    public string[] NewDiscoveries { get; init; }=[];
    public V12MetaGain? BankedGain { get; init; }
    public V12MetaUnlocks? RunUnlocks { get; init; }
    public bool VoltStarter { get; init; }
}
public sealed record V12MetaRecap(Guid Id, int? Seed, SwordSchool? Starter, bool Won, int Waves,
    V12MetaEvidence Facts, string BuildSummary, string PendingEvolution, string[] NewDiscoveries,
    DateTimeOffset EndedUtc)
{
    public V12MetaGain? RetainedGain { get; init; }
    public string[] NewUnlocks { get; init; }=[];
    public bool VoltStarter { get; init; }
}

public sealed class V12MetaProfile
{
    public int Materials { get; set; }
    public int Cultivation { get; set; }
    public int Insight { get; set; }
    public int CultivationRealm { get; set; }
    public int SwordRealm { get; set; }
    public int RegionTier { get; set; }
    public int TrialSeal { get; set; }
    public string CoreName { get; set; } = "初雪";
    public SwordSchool? Inscription { get; set; }
    public SwordSchool? Support { get; set; }
    public SwordSchool[] Vault { get; set; } = [];
    public long CoreHits { get; set; }
    public long CoreKills { get; set; }
    public int CoreTemper => CoreHits>=1200 ? 2 : CoreHits>=120 ? 1 : 0;
    public long Runs { get; set; }
    public long Wins { get; set; }
    public int BankedWaves { get; set; }
    public int ClosedTrialCount { get; set; }
    public Guid[] AcceptedTrialIds { get; set; }=[];
    public bool LegacyImported { get; set; }
    public Dictionary<string,int> Facilities { get; set; } = new(StringComparer.Ordinal)
        {["dao"]=0, ["forge"]=0, ["pool"]=0, ["library"]=0, ["arena"]=1, ["retreat"]=1};
    public string[] Discoveries { get; set; } = [];
    public string[] LearnedVerses { get; set; } = [];
    public string[] Studied { get; set; } = [];
    public Dictionary<string,string> NamedArts { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string,V12MetaArtPage> ArtPages { get; set; } = new(StringComparer.Ordinal);
    // Unnamed witnesses survive the 20-recap window. Older version-12 files omit this optional map.
    public Dictionary<string,V12MetaArtPage> ArtSources { get; set; } = new(StringComparer.Ordinal);
    public string? PreparedArt { get; set; }
    public SwordSchool? LastStarter { get; set; }
    public bool LastVoltStarter { get; set; }
    public List<V12MetaRecap> History { get; set; } = [];
    public string[] Achievements => new[]{ Wins>0 ? "破关" : "", CoreHits>=100 ? "百斩" : "",
        Studied.Length>0 ? "剑心初明" : "", Facilities.Values.All(v=>v>0) ? "六庭重明" : "" }
        .Where(x=>x.Length!=0).ToArray();
}

internal sealed class V12MetaArchive
{
    public int Version { get; set; } = V12MetaStore.Version;
    public long Generation { get; set; }
    public V12MetaProfile Profile { get; set; } = new();
    public V12MetaCheckpoint? Active { get; set; }
}
