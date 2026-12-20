using System;
using System.IO;
using System.Linq;

namespace LingguanInk;

internal static class V12MetaChecks
{
    private static void Need(bool yes, string message) {
        if (!yes) throw new InvalidOperationException("V12 META: " + message);
    }

    // All files are synthetic and isolated. Nothing resolves a Godot user:// path.
    public static void Run()
    {
        string dir = Path.Combine(Path.GetTempPath(), "ink-v12-fixture-" + Guid.NewGuid().ToString("N"));
        try { Roundtrip(dir); }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    private static void Roundtrip(string dir)
    {
        var m = new V12MetaStore(dir);
        Need(!Directory.Exists(dir) && m.Active == null, "reading absent store writes files");
        Need(!m.Research("phantom", "幻谱"), "research granted without combat");
        var seed = 713; var start = SwordSchool.Thunder;
        Need(m.BeginRun(seed, start, out var id), m.LastError);
        Need(!m.BeginRun(12, start, out _) && !m.BuildFacility("forge"), "active trial escaped or used home");
        var a = m.Active!;
        var pay = new V12MetaEvidence(9,12,4,3,2,0,51,["引雷"],["chain:net"],7);
        const string offer = "{\"offer\":[2,5,1],\"rng\":826,\"spent\":false}";
        Need(m.SaveSafe(id,1,a.Revision,offer,pay), m.LastError);
        int mats = m.Profile.Materials; var rev = m.Active!.Revision;
        Need(mats > 0 && !m.SaveSafe(id,1,a.Revision,offer,pay) && mats == m.Profile.Materials,
            "duplicate safe commit changed bank");
        Need(!m.SaveSafe(id,3,rev,offer,pay), "skipped wave paid");
        var r = new V12MetaStore(dir);
        Need(r.Active!.StateJson==offer && r.Active.Seed==seed && r.Active.Revision==rev, "restart rerolled");
        const string spent = "{\"offer\":[2,5,1],\"rng\":826,\"spent\":true}";
        Need(r.SaveSafe(id,1,rev,spent,pay) && r.Profile.Materials==mats, "panel action paid another wave");
        Need(!m.SaveSafe(id,1,rev,offer,pay) && m.Active!.StateJson==spent, "stale process rolled back choice");
        Need(!r.FinishRun(id,true,pay,"鸣雷","折影"), "fake boss victory");
        Need(r.FinishRun(id,false,pay,"鸣雷","折影"), r.LastError);
        Need(r.Active==null && r.Profile.Materials==mats && r.Profile.Runs==1 && r.Profile.Wins==0, "loss paid unfinished reward");
        Need(!r.FinishRun(id,false,pay,"鸣雷","折影") && r.Profile.Runs==1, "settled twice");
        Need(r.Profile.CoreHits==12 && r.Profile.CoreKills==7 && r.Profile.Discoveries.Contains("chain:net"), "missing actual sword history");
        Need(r.Profile.History[0].PendingEvolution=="折影" && r.Profile.History[0].BuildSummary=="鸣雷", "missing recap");

        int before = r.Profile.Materials, forgeCost=r.BuildCost("forge");
        Need(forgeCost>0 && r.BuildFacility("forge") && r.Profile.Materials==before-forgeCost,"forge build");
        Need(r.Forge("照雪", SwordSchool.Lantern) && r.Profile.CoreName=="照雪", "original sword lost its name");
        Need(!r.Forge(" ", SwordSchool.Lantern), "accepted blank name");
        Need(r.Profile.CoreHits==12,"forging erased true weapon history");
        Need(r.AwakenedInscription(0)==null && r.AwakenedInscription(2)==SwordSchool.Lantern,"inscription granted at birth or never awakened");

        for(int i=0;i<2;i++) {
            Need(r.BeginRun(seed+i+1,start,out var n),r.LastError);
            Need(r.Active!.Wave==0 && r.Active.StateJson=="{}", "prior run loadout escaped into new run");
            Need(r.SaveSafe(n,1,0,offer,pay),r.LastError);
            var boss=pay with {BossKills=1,Kills=10,ActiveSeconds=70};
            Need(r.FinishRun(n,true,boss,"引雷入鞘","") && r.Profile.Wins==i+1,"boss settlement");
        }
        Need(r.BuildFacility("library")&& r.BuildFacility("dao")&&r.BuildFacility("pool"),r.LastError);
        Need(r.Research("chain:net","照雪雷痕") && r.Profile.NamedArts["chain:net"]=="照雪雷痕","study/name recalled theory");
        Need(r.Profile.ArtPages["chain:net"].Build.Length>0 && r.Profile.ArtPages["chain:net"].SourceRun!=Guid.Empty, "named recipe lost actual source run");
        Need(r.Study("chain:net") && !r.Study("chain:net") && r.Profile.Studied.Contains("chain:net"),"study duplicate");
        int cult = r.Profile.Cultivation, insight = r.Profile.Insight;
        Need(!r.RecordTrial(new(3,0,2,1)) && r.Profile.Insight==insight && r.Profile.Cultivation==cult,"failed trial ate principal");
        Guid trial=Guid.NewGuid();
        Need(!r.RecordTrial(new(3,1,1,0)), "anonymous trial got credited");
        Need(r.RecordTrial(new(3,1,1,0,trial)) && r.Breakthrough(true),"real sword trial");
        var reopened=new V12MetaStore(dir);
        Need(!reopened.RecordTrial(new(3,1,1,0,trial)) && reopened.Profile.TrialSeal==0,
            "spent trial was referenced again after process restart");
        Need(r.Profile.SwordRealm==1 && r.Profile.CultivationRealm==0,"paths tied together");
        Need(r.Breakthrough(false) && r.Profile.CultivationRealm==1, "cultivation path unreachable");
        Need(r.SetRegion(1) && !r.SetRegion(2),"region qualification");
        Need(r.EquipSupport(SwordSchool.Thunder),r.LastError);
        Need(r.AwakenedCapacity(0)==1 && r.AwakenedCapacity(3)>1, "support unlocked all damage at birth or never woke");
        Need(r.Preparation().Support==SwordSchool.Thunder && r.Preparation().Inscription==SwordSchool.Lantern,"preparation not durable");
        Need(r.SetRegion(0) && r.Preparation().RevisitBonus>0,"high realm old-region benefit missing");
        var end = new V12MetaStore(dir);
        Need(end.Profile.Runs==3 && end.Profile.Wins==2 && end.Profile.NamedArts.Count==1 && end.Active==null,"persistence");
        BackupAndConcurrency(dir);
        SemanticRecovery(dir);
        StorageEdges(dir);
        FirstLossCopy(dir);
        OversizedReplica(dir);
        LegacySummaryBounds(dir);
        FinaleWaveAccounting(dir);
        RejectStaleCourtyardQuotes(dir);
        PersistSettledUnlocksAndRecap(dir);
        PreserveDiscoverySources(dir);
        V12MetaR13Checks.Run(dir);
    }
    private static void PersistSettledUnlocksAndRecap(string directory)
    {
        var path=Path.Combine(directory,"settled-unlocks-r9");
        var s=new V12MetaStore(path);
        const string pending="引雷差 1 重，并习得追霆";
        var facts=V12MetaEvidence.Empty with {Kills=2,PaidHits=2,ChainHits=2,Rules=["net","garden"]};
        Need(s.Unlocks==default && !s.BeginRun(42,SwordSchool.Thunder,out _,voltStarter:true) && s.Active==null,
            "fresh profile acquired gated starter or created a rejected ticket");
        Need(s.BeginRun(43,SwordSchool.Lantern,out var first) &&
            s.SaveSafe(first,1,0,"{}",facts),"wave with real-rule facts");
        s=new V12MetaStore(path);
        Need(s.Unlocks==default && s.Profile.Discoveries.Contains("garden") &&
            s.RecapCopy(first).Links.Contains("焚天剑阵") && s.RecapCopy(first).Unlocked.Length==0,
            "safe receipt unlocked current run or claims a pending terminal reward");
        string oldPath=Path.Combine(directory,"active-before-unlocks-r9");
        Directory.CreateDirectory(oldPath);
        var old=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(s.SavePath))!.AsObject();
        Need(old["active"]!.AsObject().Remove("runUnlocks"),"compatibility fixture");
        var oldFile=Path.Combine(oldPath,Path.GetFileName(s.SavePath));
        File.WriteAllText(oldFile,old.ToJsonString()); File.Copy(oldFile,oldFile+".bak");
        var legacy=new V12MetaStore(oldPath);
        Need(legacy.Unlocks==default && legacy.Active?.Wave==1 &&
            legacy.FinishRun(first,false,facts,"","",expectedRevision:1,completedWaves:1) &&
            legacy.Unlocks is {VigilReward:true,VoltStarter:false},
            "legacy safe ticket rerolled into new content before settling");

        Need(s.FinishRun(first,false,facts,"",pending,expectedRevision:1,completedWaves:1) &&
            s.Unlocks is {VigilReward:true,VoltStarter:false} &&
            s.Profile.History[0].NewUnlocks.SequenceEqual([V12MetaStore.VigilUnlockId]) &&
            s.RecapCopy(first).Unlocked.Contains("引渡火灯"),"settled loss unlocks only the earned reward pool");
        Need(s.BeginRun(44,SwordSchool.ReturnEdge,out var won) && s.Unlocks.VigilReward,
            "earned finale with Vigil available");
        for(int wave=1;wave<=4;wave++)
            Need(s.SaveSafe(won,wave,wave-1,"{}",V12MetaEvidence.Empty),"made it to the earliest finale");
        Need(s.FinishRun(won,true,V12MetaEvidence.Empty with{Kills=1,BossKills=1},"","",
                expectedRevision:4,completedWaves:5) &&
            s.Profile.History[0].NewUnlocks.SequenceEqual([V12MetaStore.VoltUnlockId]),
            "an independent later victory did not complete the witnessed Volt condition");
        Need(!s.BeginRun(46,SwordSchool.Lantern,out _,voltStarter:true),"the alternative opening must remain exclusive to Thunder");
        Need(s.BeginRun(47,SwordSchool.Thunder,out var volt,voltStarter:true),"earned alternative opening");

        s=new V12MetaStore(path);
        Need(s.Active is {VoltStarter:true,RunUnlocks:{VoltStarter:true,VigilReward:true}} &&
            s.Profile.LastVoltStarter && s.Active.Id==volt,"chosen starting variant or run access lost after reopen");
        Need(s.FinishRun(volt,false,facts,"",pending,expectedRevision:0,completedWaves:0),
            "repeat settlement fixture");
        var copy=s.RecapCopy(volt);
        Need(copy.Links.Contains("九霄雷剑") && copy.Links.Contains("焚天剑阵") &&
             copy.Discoveries.Contains("没有新的") && copy.Evolution.Contains(pending) &&
             copy.Unlocked.Length==0 && s.Profile.History[0].VoltStarter,
             "repeat links were suppressed, confused with first discovery, or alternate starter history was lost");
        for(int i=0;i<21;i++)
        {
            Need(s.BeginRun(65+i,SwordSchool.Lantern,out var another) &&
                s.FinishRun(another,false,V12MetaEvidence.Empty,"","",expectedRevision:0,completedWaves:0),
                "later histories fixture");
        }
        var latest=new V12MetaStore(path);
        Need(latest.Profile.History.All(x=>x.Id!=first && x.Id!=won) &&
            latest.Unlocks is {VoltStarter:true,VigilReward:true} && !latest.Profile.LastVoltStarter,
            "history rotation removed earned access or vanilla starter kept the previous alternate flag");

        var book=new SwordManual();
        book.BeginCards(SwordSchool.Thunder);
        Need(V12MetaStore.PendingEvolutions(book)=="引雷差 2 重，并习得追霆",
            "first defeat should get the real starter's remaining rank and partner, not unowned options");
        Need(book.Acquire(3) && V12MetaStore.PendingEvolutions(book)==pending,"actual rank and partner gap not described");
        Need(book.Acquire(3) && book.Acquire(4) && book.IsEvolved(3) &&
             !V12MetaStore.PendingEvolutions(book).Contains("引雷"),"completed evolution still advertised as pending");
        Godot.GD.Print("V12 META PROGRESSION PASS | settled cross-run predicates, frozen legacy resume and persistent access, repeated links and real evolution progress");
    }
    private static void RejectStaleCourtyardQuotes(string directory)
    {
        var path=Path.Combine(directory,"quoted-home");
        var first=new V12MetaStore(path);
        var facts=V12MetaEvidence.Empty;
        Need(first.BeginRun(177,SwordSchool.Thunder,out var id),"quote funds fixture");
        for(int w=1;w<=5;w++)Need(first.SaveSafe(id,w,w-1,"{}",facts),"earned one more wave");
        Need(first.FinishRun(id,false,facts,"","",expectedRevision:5,completedWaves:5),"settled quote funds");

        var second=new V12MetaStore(path);
        long quoted=second.QuoteGeneration;
        Need(first.BuildFacility("dao",first.QuoteGeneration),"first clicked repair");
        int materials=first.Profile.Materials;
        byte[] saved=File.ReadAllBytes(first.SavePath);
        Need(!second.BuildFacility("dao",quoted) && second.HasQuoteConflict &&
            second.Profile.Facilities["dao"]==1 && second.Profile.Materials==materials &&
            second.QuoteGeneration==first.QuoteGeneration && File.ReadAllBytes(first.SavePath).SequenceEqual(saved),
            "a stale level-zero repair spent level-one upgrade cost");
        Need(second.BuildFacility("dao",second.QuoteGeneration) && !second.HasQuoteConflict &&
            second.Profile.Materials==materials-6 && second.Profile.Facilities["dao"]==2,
            "a deliberate fresh upgrade did not spend the actual refreshed cost");

        Need(first.Reload(),"refresh before new cultivation quote");
        quoted=first.QuoteGeneration;
        Need(second.Breakthrough(false,second.QuoteGeneration),"one legitimate cultivation breakthrough");
        int cultivation=second.Profile.Cultivation;
        Need(!first.Breakthrough(false,quoted) && first.HasQuoteConflict &&
            first.Profile.CultivationRealm==1 && first.Profile.Cultivation==cultivation &&
            first.QuoteGeneration==second.QuoteGeneration,"a stale breakthrough advanced the next realm");

        Need(first.BuildFacility("pool",first.QuoteGeneration) && second.Reload(),"first pool");
        quoted=second.QuoteGeneration;
        Need(second.SupportCost(SwordSchool.Lantern)==2 && first.BuildFacility("pool",first.QuoteGeneration),
            "rendered pool quote and upgrade");
        materials=first.Profile.Materials;
        Need(!second.EquipSupport(SwordSchool.Lantern,quoted) && second.HasQuoteConflict &&
            second.Profile.Support==null && second.Profile.Materials==materials &&
            second.SupportCost(SwordSchool.Lantern)==1,
            "a changed sword-pool price executed an outdated commitment");
        Need(second.EquipSupport(SwordSchool.Lantern,second.QuoteGeneration) &&
            second.SupportCost(SwordSchool.Lantern)==0 && second.Profile.Materials==materials-1,
            "the fresh sword-pool quote differed from the actual amount");
        Godot.GD.Print("V12 QUOTES PASS | three stale home transactions refuse without paying and reload fresh state");
    }

    private static void PreserveDiscoverySources(string directory)
    {
        var path=Path.Combine(directory,"exact-art-evidence");
        var store=new V12MetaStore(path);
        var evidence=V12MetaEvidence.Empty with{Kills=1,PaidHits=3,ReturnHits=3};
        const string rule="return-thread";
        Need(store.BeginRun(842,SwordSchool.ReturnEdge,out var origin),"source initial run");
        Need(store.SaveSafe(origin,1,0,"{}",evidence,new System.Collections.Generic.Dictionary<string,string>{
            [rule]="未装剑诀",["steer-weave"]="伪造见证"}),"first exact evidence receipt");
        store=new V12MetaStore(path);
        Need(store.GetArtSource(rule) is {Exact:true,SourceRun:var original,Seed:842,Build:"未装剑诀"} &&
            original==origin && store.GetArtSource("steer-weave")==null && store.Profile.NamedArts.Count==0,
            "first direct, otherwise-empty arrangement and proven IDs must persist before naming");
        Need(store.SaveSafe(origin,1,1,"{}",evidence,new System.Collections.Generic.Dictionary<string,string>{
            [rule]="重排后的另一套"}) &&
            store.FinishRun(origin,false,evidence,"结算时改过的剑谱","",expectedRevision:2,completedWaves:1),
            "same wave resume and recap");
        Need(store.BuildFacility("library"),"library fixture");
        for(int i=0;i<21;i++)
        {
            Need(store.BeginRun(850+i,SwordSchool.ReturnEdge,out var another) &&
                store.FinishRun(another,false,V12MetaEvidence.Empty,"","",expectedRevision:0,completedWaves:0),
                "synthetic subsequent recap");
        }
        store=new V12MetaStore(path);
        Need(store.Profile.History.All(h=>h.Id!=origin) && store.Research(rule,"持久实证") &&
            store.Profile.ArtPages[rule] is {Exact:true,SourceRun:var source,Build:"未装剑诀"} && source==origin,
            "recap eviction removed or overwritten the first genuine source");

        var oldPath=Path.Combine(directory,"legacy-art-evidence");
        var old=new V12MetaStore(oldPath);
        var both=evidence with{PaidHits=4,SteerHits=2};
        Need(old.BeginRun(12,SwordSchool.Thunder,out var legacy) && old.SaveSafe(legacy,1,0,"{}",evidence) &&
            old.FinishRun(legacy,false,evidence,"","",expectedRevision:1,completedWaves:1),
            "legacy run without exact/closing summary");
        Need(old.BeginRun(13,SwordSchool.Thunder,out var summary) && old.SaveSafe(summary,1,0,"{}",both) &&
            old.FinishRun(summary,false,both,"结算谱","",expectedRevision:1,completedWaves:1),
            "older closing summary");
        var onlyEmpty=Path.Combine(directory,"legacy-empty-art-evidence");
        var empty=new V12MetaStore(onlyEmpty);
        Need(empty.BeginRun(22,SwordSchool.Thunder,out var blank) && empty.SaveSafe(blank,1,0,"{}",evidence) &&
            empty.FinishRun(blank,false,evidence,"","",expectedRevision:1,completedWaves:1) &&
            empty.BuildFacility("library") && empty.Research(rule,"无旧谱") && empty.GetArtSource(rule)==null,
            "old true discovery without a recorded configuration should be nameable without inventing a source");
        Need(old.GetArtSource("steer-weave") is {Exact:false,SourceRun:var oldSource,Build:"结算谱"} &&
             oldSource==summary,"old closing arrangement must not be labelled exact");
        var previousFormatDir=Path.Combine(directory,"pre-r8-json");
        Directory.CreateDirectory(previousFormatDir);
        string previousPath=Path.Combine(previousFormatDir,Path.GetFileName(old.SavePath));
        var prior=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(old.SavePath))!.AsObject();
        var profile=prior["profile"]!.AsObject();
        Need(profile.Remove("artSources"),"new optional table fixture");
        // v12-before-R8 optionally held named pages, without a precision flag.
        profile["namedArts"]!.AsObject()["steer-weave"]="旧本";
        profile["artPages"]!.AsObject()["steer-weave"]=new System.Text.Json.Nodes.JsonObject
        {
            ["sourceRun"]=summary.ToString(),
            ["seed"]=13,
            ["rule"]="steer-weave",
            ["build"]="旧档最后一谱"
        };
        var previousJson=prior.ToJsonString();
        File.WriteAllText(previousPath,previousJson);
        File.WriteAllText(previousPath+".bak",previousJson);
        var previous=new V12MetaStore(previousFormatDir);
        Need(previous.Readable && previous.GetArtSource("steer-weave") is {Exact:false,Build:"旧档最后一谱"} &&
            previous.Profile.ArtSources.Count==0 && File.ReadAllText(previousPath)==previousJson,
            "an earlier v12 named page lost its meaning or triggered an implicit rewrite");
        for(int i=0;i<21;i++)
        {
            Need(old.BeginRun(860+i,SwordSchool.ReturnEdge,out var newer) &&
                old.FinishRun(newer,false,V12MetaEvidence.Empty,"","",expectedRevision:0,completedWaves:0),
                "legacy recap eviction fixture");
        }
        old=new V12MetaStore(oldPath);
        Need(old.Profile.History.All(h=>h.Id!=summary) &&
            old.GetArtSource("steer-weave") is {Exact:false,Build:"结算谱"},
            "a known older closing summary was erased by history rotation");
        Godot.GD.Print("V12 ART SOURCES PASS | preserves first evidenced arrangement, keeps legacy labels, and survives untitled recap eviction");
    }
    private static void BackupAndConcurrency(string directory)
    {
        var path=Path.Combine(directory,"durable");
        var s=new V12MetaStore(path);
        Need(s.BeginRun(310,SwordSchool.Lantern,out var id),"start backup fixture");
        const string first="{\"offers\":[3,1,7],\"rng\":3}";
        const string second="{\"offers\":[7,2,3],\"rng\":9}";
        var noHits=V12MetaEvidence.Empty;
        Need(s.SaveSafe(id,1,0,first,noHits),"first boundary");
        int materials=s.Profile.Materials;
        Need(s.SaveSafe(id,1,1,second,noHits),"edit reward fixture");
        File.WriteAllText(s.SavePath,"torn JSON");
        var resumed=new V12MetaStore(path);
        Need(resumed.Readable && resumed.Active!.StateJson==second && resumed.Profile.Materials==materials,
            "torn primary failed recovery of complete reward/bank pair");
        Need(!resumed.SaveSafe(id,1,1,second,noHits) && resumed.Profile.Materials==materials,
            "replaying recovered safe choice duplicated materials");
        var futureBackup=resumed.SavePath+".bak";
        var backup=File.ReadAllBytes(futureBackup);
        File.WriteAllText(futureBackup,"{\"version\":1000}");
        Need(!resumed.SaveSafe(id,1,2,first,noHits) && File.ReadAllText(futureBackup)=="{\"version\":1000}",
            "older primary clobbered future backup");
        File.WriteAllBytes(futureBackup,backup);
        using (File.Open(s.SavePath+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
            Need(!new V12MetaStore(path).SaveSafe(id,1,2,first,noHits),"other instance ignored write lock");
        Need(resumed.SaveSafe(id,1,2,first,noHits),"lock cannot retry");
        Need(!Directory.EnumerateFiles(path,"*.tmp-*").Any(),"staged file leak");
    }
    private static void SemanticRecovery(string dir)
    {
        var path=Path.Combine(dir,"semantic");
        var store=new V12MetaStore(path);
        Need(store.BeginRun(10,SwordSchool.Thunder,out Guid id),"begin semantic fixture");
        const string good="{\"tide\":{\"complete\":true}}";
        const string bad="{\"tide\":null}";
        var noHits=V12MetaEvidence.Empty;
        Need(store.SaveSafe(id,1,0,good,noHits),"ever banked");
        byte[] goodBytes=File.ReadAllBytes(store.SavePath);
        Need(store.SaveSafe(id,1,1,bad,noHits),"opaque standalone fixture");
        byte[] badBytes=File.ReadAllBytes(store.SavePath);
        File.WriteAllBytes(store.SavePath+".bak",goodBytes);
        static bool Validate(V12MetaCheckpoint cp) => cp.Wave==0 || cp.StateJson.Contains("\"complete\":true",StringComparison.Ordinal);
        Need(store.Reload(Validate) && store.Active!.Revision==1 && store.Active.StateJson==good && store.Profile.Materials==6,
            "bad nested primary won against good backup");
        Need(File.ReadAllBytes(store.SavePath).SequenceEqual(badBytes),"validation alone rewrote original");
        Need(!store.SaveSafe(id,1,1,bad,noHits) && store.Active!.Revision==1,
            "invalid new checkpoint replaced available backup");
        Need(!store.SaveSafe(id,1,0,good,noHits) && !store.FinishRun(id,false,noHits,"","",expectedRevision:0),
            "stale revision reused a newer checkpoint");
        Need(store.SaveSafe(id,1,1,good,noHits) && store.Active!.Revision==2,"could not safely repair from validated replica");
        File.WriteAllBytes(store.SavePath,badBytes);File.WriteAllBytes(store.SavePath+".bak",badBytes);
        Need(!store.Reload(Validate) && !store.Readable &&
            !store.SaveSafe(id,1,2,good,noHits) && File.ReadAllBytes(store.SavePath).SequenceEqual(badBytes) &&
            File.ReadAllBytes(store.SavePath+".bak").SequenceEqual(badBytes),"both invalid replicas were written");
    }

    private static void OversizedReplica(string path)
    {
        string dir=Path.Combine(path,"oversized");
        var store=new V12MetaStore(dir);
        Need(store.BeginRun(67,SwordSchool.Thunder,out var id),"oversized fixture depart");
        const string offered="{\"offer\":[1,3,7]}";
        Need(store.SaveSafe(id,1,0,offered,V12MetaEvidence.Empty),"oversized fixture receipt");
        byte[] valid=File.ReadAllBytes(store.SavePath);
        int size=2*1024*1024+1;
        byte[] known=new byte[size];
        System.Text.Encoding.UTF8.GetBytes("{\"version\":12,\"padding\":\"").CopyTo(known,0);
        byte[] unknown=new byte[size];
        System.Text.Encoding.UTF8.GetBytes("{\"unclassified\":\"").CopyTo(unknown,0);
        byte[] future=new byte[size];
        System.Text.Encoding.UTF8.GetBytes("{\"version\":365,\"padding\":\"").CopyTo(future,0);
        foreach(string oversized in new[]{store.SavePath,store.SavePath+".bak"})
        {
            string good=oversized==store.SavePath?store.SavePath+".bak":store.SavePath;
            foreach(byte[] bytes in new[]{known,unknown})
            {
                File.WriteAllBytes(oversized,bytes);
                Need(store.Reload()&&store.WriteProtected&&store.Active is {Revision:1,StateJson:offered}&&store.Profile.Materials==6,
                    "oversized replica blocked a healthy mirror");
                Need(!store.SaveSafe(id,1,1,offered,V12MetaEvidence.Empty)&&
                    bytes.SequenceEqual(File.ReadAllBytes(oversized))&&valid.SequenceEqual(File.ReadAllBytes(good)),
                    "protected recovery silently replaced an oversized replica or its healthy mirror");
            }
            File.WriteAllBytes(oversized,future);
            Need(!store.Reload() && store.LastError.Contains("较新版本",StringComparison.Ordinal) &&
                !store.SaveSafe(id,1,1,offered,V12MetaEvidence.Empty) && future.SequenceEqual(File.ReadAllBytes(oversized)),
                "large future version was silently downgraded or replaced");
            File.WriteAllText(oversized,"{\"version\":1,\"opaque\":true}");
            Need(store.Reload()&&store.WriteProtected&&!store.SaveSafe(id,1,1,offered,V12MetaEvidence.Empty) &&
                File.ReadAllText(oversized).Contains("opaque",StringComparison.Ordinal),
                "unsupported old candidate schema was silently replaced");
            File.WriteAllText(oversized,"{\"version\":1000000000000,\"opaque\":true}");
            Need(!store.Reload()&&store.LastError.Contains("较新版本",StringComparison.Ordinal) &&
                File.ReadAllText(oversized).Contains("opaque",StringComparison.Ordinal),
                "out-of-Int32 future schema was misclassified as damaged");
            File.WriteAllBytes(oversized,valid);
        }
        Need(store.Reload()&&!store.WriteProtected&&store.SaveSafe(id,1,1,offered,V12MetaEvidence.Empty)&&store.Active?.Revision==2,
            "healthy repair could not renew revision");
    }

    private static void LegacySummaryBounds(string path)
    {
        var old=new InkMetaStore(Path.Combine(path,"long-legacy"));
        static string[] Ids(char c,int count) =>
            Enumerable.Range(0,count).Select(i=>$"{c}{i:000}"+new string(c,76)).ToArray();
        var build=Ids('x',25).Zip(Ids('y',25),(a,b)=>new InkRunCard(a,b,3)).ToArray();
        var legacy=new InkRunResult(Guid.NewGuid(),InkRunOrigin.Interactive,DateTimeOffset.UnixEpoch.AddDays(60),
            true,62,"thunder",1200,30,300,9000,10,build,[],[],Ids('z',64));
        Need(old.TryRecord(legacy).State==InkMetaWriteState.Saved,"old valid larger legacy fixture didn't persist");
        byte[] primary=File.ReadAllBytes(old.SavePath),backup=File.ReadAllBytes(old.BackupPath);
        var dest=new V12MetaStore(Path.Combine(path,"long-legacy-import"));
        Need(dest.ImportLegacy(old),"valid legacy summary did not import");
        var actual=dest.Profile.History.Single();
        Need(actual.Id==legacy.Id&&actual.Won&&actual.BuildSummary.Length<=4096&&actual.PendingEvolution.Length<=1024
            &&actual.BuildSummary.Contains("已截断",StringComparison.Ordinal)&&actual.PendingEvolution.Contains("已截断",StringComparison.Ordinal),
            "archive dropped outcome or silently truncated its display");
        Need(primary.SequenceEqual(File.ReadAllBytes(old.SavePath))&&backup.SequenceEqual(File.ReadAllBytes(old.BackupPath)),
            "legacy import changed the archive source");
    }

    private static void FinaleWaveAccounting(string path)
    {
        var store=new V12MetaStore(Path.Combine(path,"finale-wave"));
        Need(store.BeginRun(63,SwordSchool.Thunder,out var id), "finale fixture begin");
        var noHits=V12MetaEvidence.Empty;
        Need(store.SaveSafe(id,1,0,"{}",noHits),"first ordinary wave");
        var boss=noHits with { Kills=1,BossKills=1 };
        Need(!store.FinishRun(id,true,boss,"","",expectedRevision:1,completedWaves:1) &&
            !store.FinishRun(id,true,boss,"","",expectedRevision:1,completedWaves:3) &&
            !store.FinishRun(id,true,boss,"","",expectedRevision:0,completedWaves:2),
            "an omitted final wave, non-earned extra wave, or stale revision was accepted");
        Need(!store.FinishRun(id,true,boss,"","",expectedRevision:1,completedWaves:2),
            "a count-matching but impossible premature boss run was accepted");
        for(int wave=2;wave<=4;wave++)
            Need(store.SaveSafe(id,wave,wave-1,"{}",noHits),"earned ordinary prerequisite wave");
        Need(store.FinishRun(id,true,boss,"","",expectedRevision:4,completedWaves:5) &&
            store.Profile.History[0].Waves==5 && store.Profile.BankedWaves==4 && store.Profile.Wins==1,
            "finale result not included in completion history or paid a second ordinary wave");
        Need(store.BeginRun(64,SwordSchool.ReturnEdge,out id) &&
            !store.FinishRun(id,false,noHits,"","",expectedRevision:0,completedWaves:1) &&
            store.FinishRun(id,false,noHits,"","",expectedRevision:0,completedWaves:0),
            "loss could add a wave to the terminal entry");
        Need(store.Profile.History[0].Waves==0 && store.Profile.BankedWaves==4,"loss changed earned accounting");
    }

    private static void FirstLossCopy(string path)
    {
        var store=new V12MetaStore(Path.Combine(path,"player-recap"));
        var no=V12MetaEvidence.Empty;
        Need(store.BeginRun(97,SwordSchool.Thunder,out var bare) &&
             store.FinishRun(bare,false,no,"引雷","",expectedRevision:0,completedWaves:0),"first defeat fixture");
        var fresh=store.RecapCopy(bare);
        Need(fresh.Progress.Contains("未完成首潮") && fresh.Retained.Contains("没有波末收益") &&
             fresh.Next.Contains("演武场") && fresh.Next.Contains("修为"),
            "a first loss doesn't explain earnings or an actionable next step");
        Need(store.BeginRun(97,SwordSchool.Thunder,out var banked),"banked loss fixture");
        var hits=no with {PaidHits=6, ReturnHits=3, SteerHits=2, Kills=48};
        Need(store.SaveSafe(banked,1,0,"{}",hits),"actual fixture wave receipt");
        var stillNotSettled=store.RecapCopy(banked);
        Need(stillNotSettled.Progress.Contains("尚未写入") && stillNotSettled.Retained.Contains("6 灵材") &&
            stillNotSettled.Retained.Contains("4 修为") && !stillNotSettled.Next.Contains("归来"),
            "pending settlement advertised unsaved progress");
        Need(store.FinishRun(banked,false,hits,"引雷","",expectedRevision:1,completedWaves:1),"banked defeat fixture");
        var after=new V12MetaStore(Path.GetDirectoryName(store.SavePath)!);
        var recap=after.RecapCopy(banked);
        Need(recap.Progress.Contains("已完成 1 潮") && recap.Retained.Contains("6 灵材") &&
             recap.Retained.Contains("4 修为") && recap.Discoveries.Contains("回剑穿阵") &&
             recap.Discoveries.Contains("折锋转向") && !recap.Discoveries.Contains("return-thread") &&
             recap.Next.Contains("悟道台") && recap.Next.Contains("2 灵材"),"banked defeat copy not grounded in ledger");
        Need(after.BuildFacility("dao") && after.Study("return-thread"),"study fixture seeded from real rules");
        var sword=after.GetBreakthroughStatus(true);var cultivation=after.GetBreakthroughStatus(false);
        Need(sword is {Current:1,WithSealRequired:1,WithoutSealRequired:3,CanProceed:false} &&
             cultivation is {Current:4,WithSealRequired:4,WithoutSealRequired:8,CanProceed:false},
            "requirements not reading real sword/cultivation progress");
        var practice=new V12MetaTrial(2,1,1,0,Guid.NewGuid());
        Need(V12MetaStore.IsTrialQualified(practice)&&!V12MetaStore.IsTrialQualified(practice with {Id=Guid.Empty}) &&
             after.RecordTrial(practice) && after.GetBreakthroughStatus(true).UsesSeal &&
             after.GetBreakthroughStatus(false).UsesSeal,"qualifications diverged from real trial and breakthrough");
        var next=after.RecapCopy(banked);
        Need(next.Next.Contains("闭关室"),"earned actual breakthrough missing from suggested next action");
        Need(after.BeginRun(98,SwordSchool.ReturnEdge,out var early),"early finale fixture");
        for(int wave=1;wave<=4;wave++)
            Need(after.SaveSafe(early,wave,wave-1,"{}",no),"saved before early challenge");
        var final=no with {Kills=1,BossKills=1};
        Need(after.FinishRun(early,true,final,"回锋","",expectedRevision:4,completedWaves:5),"early win fixture");
        var won=after.RecapCopy(early);
        Need(won.Progress.Contains("已完成 5 潮")&&won.Retained.Contains("38 灵材")&&won.Retained.Contains("28 修为")
             &&won.Discoveries.Contains("一剑破关"),"early finale included unplayed waves or omitted actual boss credit");
    }

    private static void StorageEdges(string dir)
    {
        var corrupt = Path.Combine(dir,"damaged"); Directory.CreateDirectory(corrupt);
        var a=new V12MetaStore(corrupt);
        File.WriteAllText(a.SavePath,"{\"version\":5678}");
        var stale=new V12MetaStore(corrupt);
        Need(!stale.BeginRun(0,SwordSchool.Thunder,out _) && File.ReadAllText(a.SavePath)=="{\"version\":5678}","future overwritten");
        File.WriteAllText(a.SavePath,"{incomplete");
        Need(!stale.BeginRun(0,SwordSchool.Thunder,out _) && File.ReadAllText(a.SavePath)=="{incomplete","corrupt overwritten");
        var old=new InkMetaStore(Path.Combine(dir,"legacy-fixture"));
        var legacy=new InkRunResult(Guid.NewGuid(),InkRunOrigin.Interactive,DateTimeOffset.UnixEpoch.AddDays(1),
            true,1,"thunder",12,2,4,30,0,[],["引雷"],[new("net",1,1,30,30)],[]);
        Need(old.TryRecord(legacy).State==InkMetaWriteState.Saved,"invalid legacy fixture");
        var imported = new V12MetaStore(Path.Combine(dir,"new-legacy-fixture"));
        byte[] untouched=File.ReadAllBytes(old.SavePath);
        Need(imported.ImportLegacy(old) && imported.Profile.Runs==1 && imported.Profile.Wins==1,"legacy history not preserved");
        Need(untouched.SequenceEqual(File.ReadAllBytes(old.SavePath)) && !imported.ImportLegacy(old),"changed legacy file or imported twice");
        Need(!new V12MetaStore(Path.Combine(dir,"blank-import")).ImportLegacy(new InkMetaStore(Path.Combine(dir,"no-such-old"))),"phantom old history");
    }
}
