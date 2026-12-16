using Godot;
using V=Godot.Vector3;
using System.Security.Cryptography;
using System.Text;

// A snapshot is one paid (or still-pending) decision, never separate
// files for the purse, the route and the build. A .new is not committed.
internal static class CampaignJournal
{
    static string Checksum(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    internal static void Write(string path,string payload)
    {
        var bytes=Encoding.UTF8.GetBytes(Checksum(payload)+"\n"+payload);
        using(var output=new FileStream(path+".new", FileMode.Create, System.IO.FileAccess.Write, FileShare.None))
        {
            output.Write(bytes);
            output.Flush(true);
        }
        if(File.Exists(path))File.Replace(path+".new",path,path+".prev");
        else File.Move(path+".new",path);
    }

    internal static string? Read(string path)
    {
        if(new FileInfo(path).Length is <66 or >65536)return null;
        string data=File.ReadAllText(path);
        return data.Length>65 && data[64]=='\n' && Checksum(data[65..])==data[..64]?data[65..]:null;
    }

    internal static void Retire(string path)
    {
        File.Delete(path+".prev");
        File.Delete(path);
        File.Delete(path+".new");
    }
}

public partial class Game
{
    string? campaignTestPath;
    string? CampaignPath=>CampaignTesting?campaignTestPath:ProjectSettings.GlobalizePath(SnowSlice?
        "user://lingguan-snow-road-1.sav":"user://lingguan-road-1.sav");
    string campaignSaveWarning="";
    bool campaignBlocked;

    void RetireCheckpoint()
    {
        if(CampaignPath is not { } path || campaignBlocked)return;
        try {CampaignJournal.Retire(path);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){RoadSaveError(e);}
    }
    void RoadSaveError(Exception e)
    {
        campaignBlocked=true;
        campaignSaveWarning="\n本局进度未保存";
        GD.PushWarning("Campaign save unavailable: "+e.Message);
    }

    string CampaignSnapshot()
    {
        using var state=new ConfigFile();
        void Put(string key,Variant value)=>state.SetValue("road",key,value);
        Put("v",1);Put("run",CampaignRunId);Put("seed",CampaignSeed);
        if(SnowSlice)
        {
            Put("span",CampaignLength); // a renamed legacy journal is still not a snow run
            Put("snow_fork",snowFork);
        }
        Put("battle",CampaignBattle);Put("road",road.ToString());Put("canal",TideSign);
        Put("position",hero.Position);Put("staging",campaignStaging);
        Put("hp",hp);Put("gold",gold);Put("kills",kills);
        Put("spent",silverSpent);Put("bought",purchases);Put("jade_hits",jadeHits);Put("casts",skillUses);
        Put("clock",roadClock);Put("heavy",Math.Max(0,heavyCd));
        Put("dodge",Math.Max(0,dashCd));Put("rain",Math.Max(0,skillCd));
        WriteBuildCheckpoint(state);
        WriteNightManual(state);
        return state.EncodeToText();
    }

    void SaveCampaign()
    {
        if(CampaignPath is not { } path || campaignBlocked)return;
        try {CampaignJournal.Write(path,CampaignSnapshot());}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){RoadSaveError(e);}
    }

    bool RestoreCampaign()
    {
        if(CampaignPath is not { } path || campaignBlocked)return false;
        try
        {
            foreach(string source in new[]{path,path+".prev"})
            {
                if(!File.Exists(source))continue;
                var payload=CampaignJournal.Read(source);
                using var state=new ConfigFile();
                if(payload!=null && state.Parse(payload)==Error.Ok)
                {
                    if(state.GetValue("road","run","").AsString()==LastBankedRunId && LastBankedRunId.Length>0)
                    {
                        // The lineage made it to disk before the old checkpoint
                        // was unlinked. Do not resurrect this (or its backup).
                        RetireCheckpoint();
                        return false;
                    }
                    if(ResumeRoad(state))
                    {
                        if(source!=path)
                        {
                            campaignSaveWarning="\n已恢复上一处驿印";
                            SaveCampaign();
                        }
                        return true;
                    }
                }
                // Preserve malformed or future data instead of overwriting it.
                File.Move(source,source+".unreadable-"+Guid.NewGuid().ToString("N"));
                campaignSaveWarning="\n旧驿印异常，已保留";
            }
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException){RoadSaveError(e);}
        return false;
    }

    bool ResumeRoad(ConfigFile state)
    {
        int Number(string k)=>state.GetValue("road",k,-1).AsInt32();
        float Real(string k)=>(float)state.GetValue("road",k,-1f).AsDouble();
        string token=state.GetValue("road","run","").AsString();
        int n=Number("battle");
        if(Number("v")!=1 || !Guid.TryParseExact(token,"N",out _) || n<1 || n>CampaignLength || Number("span")!=(SnowSlice?CampaignLength:-1) ||
            !state.HasSectionKey("road","seed") ||
            !Enum.TryParse<Road>(state.GetValue("road","road","").AsString(),out var mode))return false;
        bool valid=mode switch {
            Road.Watch=>n==1,
            Road.Approach=>n>1 && !AtThrone(n),
            Road.Arch=>AtThrone(n),
            Road.Decision=>n is >1 and <29 && !AtThrone(n),
            Road.Bargain=>n<CampaignLength,
            Road.Crossing=>!SnowSlice && n is (10 or 20),
            _=>false
        };
        if(!valid)return false;
        bool pending=mode is Road.Decision or Road.Bargain;
        int count=pending || mode==Road.Crossing?n:n-1;
        // Earlier saves and paid shortcuts contain fewer kills than a full
        // interception. Rewards and position still belong to a single snapshot.
        int minimum=0,maximum=0;
        for(int i=0;i<count;i++)
        {
            int size=Pilgrimage[i].Pack.Length;
            minimum+=size;maximum+=Orders[i].Maximum(size);
        }
        if(Number("kills")<minimum || Number("kills")>maximum)return false;
        foreach(var k in new[]{"gold","spent","bought","jade_hits","casts"})
            if(Number(k) is <0 or >1000000)return false;
        foreach(var k in new[]{"clock","hp","heavy","dodge","rain"})
            if(!float.IsFinite(Real(k)) || Real(k)<0 || Real(k)>1000000)return false;
        if(Real("hp")<=0 || Real("hp")>PlayerHealth || Real("heavy")>2 || Real("dodge")>2 || Real("rain")>10)return false;
        V Point(string k)=>state.GetValue("road",k,V.Up).AsVector3();
        bool Inside(V p)=>p.IsFinite() && p.Y==0 && Math.Abs(p.X)<=CourtHalf.X && Math.Abs(p.Z)<=CourtHalf.Y;
        V feet=Point("position"), staging=Point("staging");
        if(!Inside(feet) || !Inside(staging))return false;
        if(ChapterOf(n)>0 && feet.X*MarchSide(ChapterOf(n)) < -SealedEdge)return false;
        // Pre-canal saves already beyond the fork retain their exact purse.
        // A save before the fork must still allow either route, never a payout.
        bool passed=n>16 || n==16 && pending;
        Variant storedBank=state.GetValue("road","canal",passed?-1:0);
        if(storedBank.VariantType!=Variant.Type.Int || storedBank.AsInt64() is < -1 or > 1)return false;
        int bank=storedBank.AsInt32();
        if(n<16 && bank!=0 || passed && bank==0)return false;
        if(n==16 && mode==Road.Approach && bank!=0 &&
            feet.DistanceTo(CanalDoor(16,bank))>CanalReach+.001f)return false;
        if(!ReadSnowFork(state,n,mode,feet,out int fork) || !ReadBuildCheckpoint(state))return false;
        TideSign=bank;snowFork=fork;
        CampaignRunId=token;CampaignSeed=Number("seed");CampaignBattle=n;
        hp=Real("hp");gold=Number("gold");kills=Number("kills");
        silverSpent=Number("spent");purchases=Number("bought");
        jadeHits=Number("jade_hits");skillUses=Number("casts");
        elapsed=roadClock=Real("clock");heavyCd=Real("heavy");dashCd=Real("dodge");skillCd=Real("rain");
        road=mode;roadAge=0;wave=n-1;phase=mode==Road.Bargain?Phase.Draft:Phase.Battle;
        ChangeDistrict();
        hero.Position=feet;
        cameraFocus=RoadView(feet);camera.Position=cameraFocus+Eye;
        PostCampaign(count+1,staging);
        if(pending)OfferBuild(n); // seeded by the same run, before any payment
        resumedBattle=n;resumedStage=mode;
        if(mode==Road.Watch)BeginSkirmish();
        else {RoadMarker();ReviewUI();}
        CampaignRecord("resume");
        return true;
    }
}
