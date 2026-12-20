using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace LingguanInk;

// A wave receipt, its banked materials, actual discoveries and deterministic resume payload are
// one commit. UI may update the same safe boundary, but never back up the revision or pay again.
// A new standalone filename keeps the legacy journal intact. Import is explicit and read-only.
public sealed partial class V12MetaStore
{
    public const int Version = 12, FacilityMax = 2;
    private const int MaxBytes=2*1024*1024, MaxStateBytes=600_000;
    private static readonly string[] Stations=["dao","forge","pool","library","arena","retreat"];
    private static readonly JsonSerializerOptions Json = new(){ PropertyNamingPolicy=JsonNamingPolicy.CamelCase,MaxDepth=48 };
    private readonly string directory;
    private Func<V12MetaCheckpoint,bool>? validateCheckpoint;
    private V12MetaArchive data=new();
    public V12MetaProfile Profile => data.Profile;
    public long QuoteGeneration => data.Generation;
    public bool HasQuoteConflict { get; private set; }
    public V12MetaCheckpoint? Active => data.Active;
    public string LastError { get; private set; }="";
    public string LastWarning { get; private set; }="";
    public string SavePath { get; }
    public bool Readable { get; private set; }=true;
    public bool WriteProtected { get; private set; }

    public V12MetaStore(string directory)
    {
        this.directory=Path.GetFullPath(directory);
        SavePath=Path.Combine(this.directory, "ink-v12-candidate.json");
        Reload();
    }

    /// <summary>
    /// Register a pure semantic validator for the active checkpoint (including in TryRecord transactions).
    /// A rejected replica isn't chosen merely because its outer profile/checkpoint JSON parsed.
    /// Never inspect the player's other save locations or mutate the live simulation in this callback.
    /// </summary>
    public bool Reload(Func<V12MetaCheckpoint,bool>? validate = null)
    {
        HasQuoteConflict=false;
        if(validate!=null)validateCheckpoint=validate;
        try { data=Read(); LastError=""; return Readable=true; }
        catch(Exception ex) when(StorageFault(ex)) { Readable=false; return Reject("不能读取候选存档："+ex.Message); }
    }

    private static bool StorageFault(Exception e) => e is IOException or UnauthorizedAccessException or
        JsonException or NotSupportedException or InvalidDataException or OverflowException;
    private bool Reject(string reason){LastError=reason;return false;}
    internal static bool Token(string? s,int max=96) =>
        !string.IsNullOrWhiteSpace(s) && s.Length<=max && !s.Any(char.IsControl);
    internal static bool Ids(string[]? a,int limit) => a!=null && a.Length<=limit &&
        a.All(s=>Token(s)) && a.Distinct(StringComparer.Ordinal).Count()==a.Length;
    private static bool BoundText(string? text,int max) => text!=null && text.Length<=max &&
        !text.Any(x=>char.IsControl(x) && x!='\n' && x!='\r' && x!='\t');
    private static bool StateShape(string? s)
    {
        if(s==null || System.Text.Encoding.UTF8.GetByteCount(s)>MaxStateBytes) return false;
        try { using var d=JsonDocument.Parse(s,new JsonDocumentOptions{MaxDepth=40});return d.RootElement.ValueKind==JsonValueKind.Object; }
        catch(JsonException){return false;}
    }

    private enum Status { Missing,Invalid,Valid,Future,Oversized,Unreadable }
    private static bool HasFutureHeader(FileStream stream)
    {
        // The normal version field is at the front. Read only a bounded prefix of a file
        // too large for this release, never allocate/parse the whole record just to identify it.
        Span<byte> prefix=stackalloc byte[1024];
        int size=stream.ReadAtLeast(prefix,prefix.Length,false);
        var header=prefix[..size];
        if(header.StartsWith(new byte[]{0xEF,0xBB,0xBF}))header=header[3..];
        var reader=new Utf8JsonReader(header,isFinalBlock:false,state:default);
        try {
            if(!reader.Read()||reader.TokenType!=JsonTokenType.StartObject)return false;
            while(reader.Read()) {
                if(reader.TokenType==JsonTokenType.PropertyName && reader.CurrentDepth==1 && reader.ValueTextEquals("version"u8))
                    return reader.Read() && reader.TokenType==JsonTokenType.Number && reader.TryGetDouble(out double v) && v>Version;
            }
        }
        catch(JsonException){}
        return false;
    }

    private static (Status, V12MetaArchive?) ReadOne(string file)
    {
        try {
            using var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(stream.Length>MaxBytes)return(HasFutureHeader(stream)?Status.Future:Status.Oversized,null);
            using var doc=JsonDocument.Parse(stream,new JsonDocumentOptions{MaxDepth=Json.MaxDepth});
            var root=doc.RootElement;
            if(root.ValueKind!=JsonValueKind.Object || !root.TryGetProperty("version",out var v) ||
                v.ValueKind!=JsonValueKind.Number || !v.TryGetDouble(out double reportedVersion))return(Status.Invalid,null);
            if(reportedVersion>Version)return(Status.Future,null);
            if(!v.TryGetInt32(out int version) || version!=Version)return(Status.Unreadable,null);
            if(!root.TryGetProperty("profile",out var p) || p.ValueKind!=JsonValueKind.Object ||
               !p.TryGetProperty("runs",out _) || !p.TryGetProperty("facilities",out _) ||
               !root.TryGetProperty("active",out _))return(Status.Invalid,null);
            var obj=root.Deserialize<V12MetaArchive>(Json);
            return obj!=null && Valid(obj) ? (Status.Valid,obj) : (Status.Invalid,null);
        }
        catch(FileNotFoundException){return(Status.Missing,null);}
        catch(DirectoryNotFoundException){return(Status.Missing,null);}
        catch(JsonException){return(Status.Invalid,null);}
        catch(IOException){return(Status.Unreadable,null);}
        catch(UnauthorizedAccessException){return(Status.Unreadable,null);}
    }
    private V12MetaArchive Read()
    {
        var (primary,x)=ReadOne(SavePath);
        var (backup,y)=ReadOne(SavePath+".bak");
        LastWarning="";
        WriteProtected=primary is Status.Oversized or Status.Unreadable || backup is Status.Oversized or Status.Unreadable;
        if(primary==Status.Future || backup==Status.Future)throw new InvalidDataException("较新版本存档不能降级");
        V12MetaArchive From(V12MetaArchive valid,string warning)
        {
            LastWarning=WriteProtected?"已从可用副本恢复。另一份存档超限或不可读；写入暂停，原件保留。":warning;
            // Normalize only the selected valid in-memory profile. A browse never
            // updates either replica, revisions or the active expedition.
            if(valid.Profile.LegacyImported)
                valid.Profile.LearnedVerses=V12ArchiveVerses.Normalize(valid.Profile.LearnedVerses);
            return valid;
        }
        if(primary==Status.Missing && backup==Status.Missing)return new();
        // Check the newest first. A stale but valid mirror may be the only copy available after a crash.
        if(primary==Status.Valid && (backup!=Status.Valid || x!.Generation>=y!.Generation) && Usable(x!))
            return From(x!,backup==Status.Valid?"":"从主档恢复安全点；备份不可用");
        if(backup==Status.Valid && Usable(y!))return From(y!,"从备份恢复安全点");
        if(primary==Status.Valid && Usable(x!))return From(x!,"从主档恢复安全点；备份不可用");
        throw new InvalidDataException("主档和备份均无法恢复有效安全点，原件已保留");
    }

    private bool Usable(V12MetaArchive archive)
    {
        if(validateCheckpoint==null || archive.Active==null)return true;
        try{return validateCheckpoint(archive.Active);}
        catch(Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or InvalidDataException
            or NotSupportedException or OverflowException or NullReferenceException){return false;}
    }

    // Lock covers reading the latest edition and atomic renaming, never the gameplay loop.
    private bool Edit(Func<V12MetaArchive,bool> change,long? expectedGeneration=null)
    {
        HasQuoteConflict=false;
        string? tmp=null;
        try {
            Directory.CreateDirectory(directory);
            using var guard=File.Open(SavePath+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            var current=Read();
            // Never expose a partly mutated, uncommitted state on failure.
            data=current; Readable=true; LastError="";
            // The click refers to the price/target actually shown in that window.
            // A stale quote refreshes the view but consumes nothing and never auto-retries.
            if(expectedGeneration.HasValue && expectedGeneration.Value!=current.Generation)
            {
                HasQuoteConflict=true;
                return Reject("洞府已在另一处更新；本次未扣除资源，请核对新报价后重新确认。");
            }
            // A valid sibling may be used to inspect or continue from safety. No transaction may
            // replace bytes whose meaning could not be verified, even if the other copy was valid.
            if(WriteProtected)return Reject(LastWarning);
            var next=JsonSerializer.Deserialize<V12MetaArchive>(JsonSerializer.SerializeToUtf8Bytes(current,Json),Json)!;
            if(!change(next))return false;
            next.Generation=checked(current.Generation+1);
            if(!Valid(next) || !Usable(next))return Reject("存档内容越界，未写入");
            byte[] utf8=JsonSerializer.SerializeToUtf8Bytes(next,Json);
            if(utf8.Length>MaxBytes)throw new IOException("存档已满");
            // Both replicas represent the same *choice*, not the previous offer. A torn primary
            // after a successful refresh must not grant a new opportunity. If an interruption
            // lands between replacements, read the valid snapshot with the higher generation.
            void WriteReplica(string destination)
            {
                tmp=SavePath+".tmp-"+Guid.NewGuid().ToString("N");
                using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    f.Write(utf8); f.Flush(true);
                }
                File.Move(tmp,destination,true);
                tmp=null;
            }
            // From this point the newer generation is a committed record, not a failed edit that
            // can be retried against stale choices. Mirroring it is best effort if the main path fails.
            WriteReplica(SavePath+".bak");
            data=next;
            try { WriteReplica(SavePath); LastWarning=""; }
            catch(Exception ex) when(StorageFault(ex)) {LastWarning="安全点已保存，主档镜像待恢复："+ex.Message;}
            return true;
        }
        catch(Exception ex) when(StorageFault(ex)){return Reject("保存失败，原档保留："+ex.Message);}
        finally{if(tmp!=null)try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }

    private static bool Valid(V12MetaArchive a)
    {
        var p=a.Profile;
        if(a.Version!=Version || a.Generation<0 || p==null || p.Materials<0 || p.Cultivation<0 || p.Insight<0 ||
           p.TrialSeal is <0 or >1 || p.BankedWaves<0 || p.ClosedTrialCount<0 ||
           p.AcceptedTrialIds==null || p.AcceptedTrialIds.Length>32 || p.AcceptedTrialIds.Length>p.ClosedTrialCount ||
           p.AcceptedTrialIds.Any(x=>x==Guid.Empty) || p.AcceptedTrialIds.Distinct().Count()!=p.AcceptedTrialIds.Length ||
           p.CultivationRealm is <0 or >3 || p.SwordRealm is <0 or >3 ||
           p.RegionTier<0 || p.RegionTier>p.CultivationRealm || p.Runs<0 || p.Wins<0 || p.Wins>p.Runs ||
           p.CoreHits<0 || p.CoreKills<0 || !Token(p.CoreName,24) ||
           (p.Inscription is {} inscription && !Enum.IsDefined(inscription)) ||
           (p.Support is {} support && !Enum.IsDefined(support)) ||
           (p.LastStarter is {} starter && !Enum.IsDefined(starter)) ||
           (p.LastVoltStarter && p.LastStarter!=SwordSchool.Thunder) ||
           p.Vault==null || p.Vault.Length>3 || !p.Vault.All(x=>Enum.IsDefined(x)) ||
           p.Vault.Distinct().Count()!=p.Vault.Length || (p.Support is {} s&&!p.Vault.Contains(s)) ||
           p.Facilities==null || p.Facilities.Count!=Stations.Length ||
           !Stations.All(key=>p.Facilities.TryGetValue(key,out int n)&&n is >=0 and <=FacilityMax) ||
           p.Facilities["arena"]<1 || p.Facilities["retreat"]<1 ||
           !Ids(p.Discoveries,512)||!Ids(p.LearnedVerses,512)||!Ids(p.Studied,512) ||
           p.Studied.Except(p.Discoveries).Any() || p.NamedArts==null || p.NamedArts.Count>128 ||
           p.NamedArts.Any(x=>!p.Discoveries.Contains(x.Key) || !Token(x.Value,24)) ||
           p.ArtPages==null || p.ArtPages.Count>p.NamedArts.Count ||
           p.ArtPages.Any(x=>!p.NamedArts.ContainsKey(x.Key)||!ValidArtPage(x.Key,x.Value)) ||
           p.ArtSources==null || p.ArtSources.Count>MaxArtSources ||
           p.ArtSources.Values.Count(x=>x?.Exact==true)>MaxExactArtSources ||
           p.ArtSources.Any(x=>!p.Discoveries.Contains(x.Key)||!ValidArtPage(x.Key,x.Value)||string.IsNullOrWhiteSpace(x.Value.Build)) ||
           (p.PreparedArt!=null && !p.NamedArts.ContainsKey(p.PreparedArt)) ||
           p.History==null || p.History.Count>20 || p.History.Count>p.Runs ||
           p.History.Any(h=>h==null || h.Id==Guid.Empty || (h.Starter.HasValue && !Enum.IsDefined(h.Starter.Value)) || h.Waves is <0 or >256 ||
             (h.VoltStarter && h.Starter!=SwordSchool.Thunder) ||
             h.Facts==null || !h.Facts.Sound() || !BoundText(h.BuildSummary,4096) || !BoundText(h.PendingEvolution,1024) ||
             !Ids(h.NewDiscoveries,256) || !Ids(h.NewUnlocks,2) || h.NewUnlocks.Any(id=>!IsUnlockId(id)) ||
             (h.RetainedGain!=null&&!h.RetainedGain.Sound()) || h.EndedUtc==default) || p.History.Select(h=>h.Id).Distinct().Count()!=p.History.Count) return false;
        return a.Active==null || (a.Active.Id!=Guid.Empty && a.Active.Revision>=0 && a.Active.Wave is >=0 and <=256 &&
            a.Active.Revision>=a.Active.Wave && Enum.IsDefined(a.Active.Starter) &&
            (!a.Active.VoltStarter || (a.Active.Starter==SwordSchool.Thunder && a.Active.RunUnlocks is {VoltStarter:true})) &&
            a.Active.Facts!=null && a.Active.Facts.Sound() && StateShape(a.Active.StateJson) &&
            Ids(a.Active.NewDiscoveries,256) && !a.Active.NewDiscoveries.Except(p.Discoveries).Any() &&
            (a.Active.BankedGain==null || (a.Active.BankedGain.Sound() && a.Active.BankedGain.Materials<=p.Materials &&
                a.Active.BankedGain.Cultivation<=p.Cultivation)) &&
            !p.History.Any(h=>h.Id==a.Active.Id));
    }

    public bool BeginRun(int seed,SwordSchool starter,out Guid id,bool voltStarter=false)
    {
        Guid proposed=Guid.NewGuid();
        bool ok=Edit(a=>{
            if(a.Active!=null)return Reject("已有历练；请从最近的安全点继续");
            if(!Enum.IsDefined(starter))return Reject("未识别的初始剑式");
            var access=AvailableUnlocks(a.Profile);
            if(voltStarter && (starter!=SwordSchool.Thunder || !access.VoltStarter))
                return Reject("尚未解锁伏雷剑式");
            a.Active=new(proposed,seed,starter,0,0,"{}",V12MetaEvidence.Empty){RunUnlocks=access,VoltStarter=voltStarter};
            a.Profile.LastStarter=starter; a.Profile.LastVoltStarter=voltStarter; return true;
        });
        id=ok?proposed:Guid.Empty;return ok;
    }

    public bool SaveSafe(Guid id,int completedWave,int expectedRevision,string stateJson,V12MetaEvidence facts,
        IReadOnlyDictionary<string,string>? discoveryBuilds=null,IReadOnlyDictionary<string,V12BuildSnapshot>? practiceBooks=null)
    {
        return Edit(a=>{
            var w=a.Active;
            if(w==null||w.Id!=id||w.Revision!=expectedRevision)return Reject("安全点已经变化，请重载");
            if(completedWave<w.Wave || completedWave>w.Wave+1 || !StateShape(stateJson) ||
                facts==null || !facts.Sound() || !facts.Follows(w.Facts))return Reject("波序、证据或恢复内容不一致");
            var bank=w.BankedGain??PriorWaveGain(w.Wave);
            if(completedWave>w.Wave) {
                var credit=WaveGain(completedWave);
                PayGain(a.Profile,credit);
                bank=bank.Plus(credit);
                a.Profile.BankedWaves=checked(a.Profile.BankedWaves+1);
            }
            var newThisWave=QualifiedDiscoveries(facts).Except(a.Profile.Discoveries,StringComparer.Ordinal).ToArray();
            MergeEvidence(a.Profile,w.Facts,facts);
            RetainExactSources(a.Profile,w,facts,discoveryBuilds,practiceBooks);
            a.Active=w with{BankedGain=bank,NewDiscoveries=Union(w.NewDiscoveries,newThisWave),Wave=completedWave,Revision=checked(w.Revision+1),StateJson=stateJson,Facts=facts};
            return true;
        });
    }

    private static string[] Union(IEnumerable<string> a,IEnumerable<string> b) =>
        a.Concat(b).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    internal static IEnumerable<string> QualifiedDiscoveries(V12MetaEvidence f)
    {
        if(f.ReturnHits>=3)yield return "return-thread";
        if(f.SteerHits>=2)yield return "steer-weave";
        if(f.ChainHits>=2)yield return "chain-weave";
        if(f.BossKills>0)yield return "boss-fall";
        foreach(var id in f.Rules)yield return id;
    }
    private static void MergeEvidence(V12MetaProfile p,V12MetaEvidence old,V12MetaEvidence now)
    {
        p.CoreHits=checked(p.CoreHits+now.PaidHits-old.PaidHits);
        p.CoreKills=checked(p.CoreKills+now.PaidSwordKills-old.PaidSwordKills);
        var discoveries=Union(p.Discoveries,QualifiedDiscoveries(now));
        p.Insight=checked(p.Insight+discoveries.Length-p.Discoveries.Length);
        p.Discoveries=discoveries;
        p.LearnedVerses=Union(p.LearnedVerses,now.Learned);
    }

    public bool FinishRun(Guid id,bool won,V12MetaEvidence facts,string buildSummary,string pendingEvolution,
        int? expectedRevision=null,int? completedWaves=null,IReadOnlyDictionary<string,string>? discoveryBuilds=null,IReadOnlyDictionary<string,V12BuildSnapshot>? practiceBooks=null)
    {
        int observedRevision=expectedRevision??Active?.Revision??-1;
        return Edit(a=>{
            var w=a.Active;
            if(w==null||w.Id!=id||w.Revision!=observedRevision)return Reject("本局已结算或恢复点已变化");
            if(facts==null||!facts.Sound()||!facts.Follows(w.Facts)|| (won&&facts.BossKills<1) ||
               !BoundText(buildSummary,4096) || !BoundText(pendingEvolution,1024) ||
               (completedWaves.HasValue && (completedWaves is <0 or >256 || completedWaves.Value!=w.Wave+(won?1:0))))
                return Reject("缺少真实结算依据");
            if(won && completedWaves is int shownWaves &&
                (shownWaves is <MinEarlyFinaleWaves or >CombatSimulation.V12TideWaves || facts.BossKills<=w.Facts.BossKills))
                return Reject("首领未在有效决战中被斩落");
            var p=a.Profile;
            var earlier=w.RunUnlocks??AvailableUnlocks(p,w.NewDiscoveries);
            // A discovery banked at wave-end is not "new again" on the recap.
            var newAtFinish=QualifiedDiscoveries(facts).Except(p.Discoveries,StringComparer.Ordinal).ToArray();
            MergeEvidence(p,w.Facts,facts);
            RetainExactSources(p,w,facts,discoveryBuilds,practiceBooks);
            var bank=w.BankedGain??PriorWaveGain(w.Wave);
            if(won) {
                // Quote again inside the write lock. History never changes, and clients that
                // omit the actual counted final tide cannot claim the new full-route grant.
                var finale=completedWaves is int total
                    ? RegionFinale(p,total<CombatSimulation.V12TideWaves) : BaseFinaleGain;
                p.Wins=checked(p.Wins+1);
                PayGain(p,finale);
                bank=bank.Plus(finale);
            }
            p.Runs=checked(p.Runs+1);
            p.History.Insert(0,new(w.Id,w.Seed,w.Starter,won,completedWaves??w.Wave,facts,buildSummary,pendingEvolution,
                Union(w.NewDiscoveries,newAtFinish),DateTimeOffset.UtcNow){
                    RetainedGain=bank,VoltStarter=w.VoltStarter,NewUnlocks=NewlyUnlocked(earlier,AvailableUnlocks(p))});
            if(p.History.Count>20)
            {
                RetainEvictedSummary(p,p.History[20]);
                p.History.RemoveAt(20);
            }
            a.Active=null; return true;
        });
    }
}
