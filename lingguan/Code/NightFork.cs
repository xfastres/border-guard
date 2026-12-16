using Godot;
using V=Godot.Vector3;

public partial class Game
{
    const int SnowForkBattle=6;
    const int SnowBounty=8;
    const float SnowDoorZ=2.95f;
    static readonly Order SnowPlainOrder=new(Pact.Break,"SSW","WSWS");
    static readonly Order SnowWolfOrder=new(Pact.Break,"WWS","WSWS","WMS");
    int snowFork;
    bool ChoosingSnow=>SnowSlice && CampaignBattle==SnowForkBattle && road==Road.Approach && snowFork==0;
    bool SnowElite=>SnowSlice && CampaignBattle==SnowForkBattle && snowFork>0;
    Order SnowOrder=>SnowElite?SnowWolfOrder:SnowPlainOrder;
    static V SnowDoor(int side)=>new(Pilgrimage[SnowForkBattle-1].X,0,SnowDoorZ*side);
    string SnowRouteLabel=>!SnowSlice || snowFork==0?"":snowFork>0?"破阵":"绕池";
    static bool BlocksSnowFork(V p)=>p.DistanceSquaredTo(SnowDoor(NearestBank(p)))<2.18f*2.18f;

    string SnowForkText(V feet,bool near)
    {
        if(!ChoosingSnow)return "";
        if(!near || roadAge<12 || campaignSignal>0)
            return "上 绕池三阵    /    下 破阵四阵，裂霜狼赏8银    ·    踏印按 F";
        return NearestBank(feet)<0?"F  绕池    ·    三阵，保全气血":"F  破阵    ·    裂霜狼，四阵赏8银";
    }

    MeshInstance3D? snowUpper,snowLower;
    void PaintSnowFork()
    {
        if(!ChoosingSnow){snowUpper?.Hide();snowLower?.Hide();return;}
        // Shared relief ring reveals the exact valid radius. Cold ink is
        // the short path; ochre marks the extra formation and its purse.
        MeshInstance3D Gate(int side,Color ink)
        {
            var gate=Band(SnowDoor(side)+V.Up*.009f,RoadReach,.20f,Mathf.Tau-.40f,.12f,ink);
            gate.Name=side>0?"SnowEliteSeal":"SnowPlainSeal";
            if(gate.Mesh.SurfaceGetMaterial(0) is BaseMaterial3D pigment)pigment.RenderPriority=-3;
            AddChild(gate);
            return gate;
        }
        snowUpper??=Gate(-1,new Color("bde1d7"));
        snowLower??=Gate(1,new Color("e5b880"));
        snowUpper.Show();
        snowLower.Show();
    }

    bool SelectSnowFork()
    {
        if(!ChoosingSnow || roadAge<12 || !AtStop(hero.Position))return false;
        snowFork=NearestBank(hero.Position);
        SaveCampaign(); // commit choice before any fight or bounty
        CampaignRecord(snowFork>0?"snow-elite":"snow-plain");
        return true;
    }

    bool ReadSnowFork(ConfigFile state,int battle,Road mode,V foot,out int sign)
    {
        sign=0;
        if(!SnowSlice)return !state.HasSectionKey("road","snow_fork");
        var value=state.GetValue("road","snow_fork",0);
        if(value.VariantType!=Variant.Type.Int || value.AsInt64() is <-1 or >1)return false;
        sign=value.AsInt32();
        if(battle<SnowForkBattle)return sign==0;
        if(battle>SnowForkBattle || mode is Road.Decision or Road.Bargain)return sign!=0;
        return sign==0 || foot.DistanceSquaredTo(SnowDoor(sign))<=(RoadReach+.001f)*(RoadReach+.001f);
    }
}
