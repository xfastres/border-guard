using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // One optional contract at a time. Rewards, jade charges and cooldowns
    // span the whole encounter; these companies do not add new draft screens.
    enum Pact { Break, Hunt, Silence, Tribute, Refill, Sluice, Tide }
    readonly record struct Order(Pact Aim,params string[] Relief)
    {
        public int Maximum(int primary)=>primary+Relief.Sum(s=>s.Length);
    }
    static readonly Order[] Orders=[
        // Snow bridge: wolves, then the lamp bounty, then the first flank.
        new(Pact.Break),
        new(Pact.Hunt),
        new(Pact.Break,"SWW"),
        new(Pact.Break,"WSSW","MSS"),
        new(Pact.Silence,"WSMS","SWWS"),
        new(Pact.Break,"SSW","WSWS","WMS"),
        new(Pact.Hunt,"SWSW","MSSW"),
        new(Pact.Tribute,"WSS","WWSW"),
        new(Pact.Silence,"SWSM","WWSS","MSSWW"),
        new(Pact.Refill),
        // Copper ward: pay attention to the escort or cut off their summons.
        new(Pact.Tribute,"SWW","MWSS"),
        new(Pact.Break,"SSM","WSSS","SWSWW"),
        new(Pact.Silence,"WSWS","SSWM"),
        new(Pact.Hunt,"SWMS","WSS","MWSWS"),
        new(Pact.Break,"WSWW","SWMS"),
        new(Pact.Sluice,"SSW","MWSW","SWWSS"),
        new(Pact.Silence,"WMSW","SSWSW"),
        new(Pact.Break,"SWSW","MWSS","WSSSW"),
        new(Pact.Hunt,"WWSSM","SSWS","MSSWW"),
        new(Pact.Tide),
        // Blood hall: pressure at the flanks, bought breaths, then a pursuit.
        new(Pact.Break,"MSSW","WSSWW"),
        new(Pact.Silence,"WSSM","SWWS","WSSMS"),
        new(Pact.Hunt,"SWWS","WMSSW"),
        new(Pact.Tribute,"WSWSW","MSWS","SSWW"),
        new(Pact.Silence,"WSWMS","SWSWS","WSSMW"),
        new(Pact.Break,"SWMW","WSWSW"),
        new(Pact.Tribute,"WSSS","MSSWW","SWWSW"),
        new(Pact.Silence,"MWSWW","WSSSW","SSMWS"),
        new(Pact.Hunt,"WSSMW","SWSWW","MWSSW"),
        new(Pact.Refill)
    ];

    Order CurrentOrder=>SnowSlice && CampaignBattle==SnowForkBattle?SnowOrder:Orders[CampaignBattle-1];
    int band,startingKills;
    bool contractOpen,contractWon,reliefEnRoute;
    float sealCharge;
    V relic;
    Foe? courier;
    int LastBand=>CurrentOrder.Relief.Length-
        (CurrentOrder.Aim==Pact.Silence && contractWon || CurrentOrder.Aim==Pact.Sluice && TideSign<0?1:0);
    bool ChasingSeal=>contractOpen && CurrentOrder.Aim!=Pact.Hunt &&
        (CurrentOrder.Aim!=Pact.Refill || foes.Any(f=>f.Boss && f.Hp<=f.Max*.62f));

    void CloseContract()
    {
        contractOpen=false;
        courier=null;
        HideRoadRelic();
    }

    void GiveOrders()
    {
        CloseContract();
        band=0;startingKills=kills;
        if(CampaignBattle==3)ArmHunt();
        contractWon=reliefEnRoute=false;
        sealCharge=0;
        var order=CurrentOrder;
        if(order.Aim is Pact.Break or Pact.Sluice or Pact.Tide)return;
        if(order.Aim==Pact.Hunt)
            courier=foes.FirstOrDefault(f=>f.Kind==Enemy.Mage);
        contractOpen=order.Aim!=Pact.Hunt || courier!=null;
        var home=Pilgrimage[CampaignBattle-1].At;
        float branch=(MusterKey(CampaignSeed,CampaignBattle)&4)==0?1:-1;
        float across=Math.Abs(home.Z)<.8f?branch*2.74f:-Math.Sign(home.Z)*2.65f;
        float forward=MarchSide(CampaignRegion)*(AtThrone(CampaignBattle)?-3.8f:3.7f);
        relic=new V(Math.Clamp(home.X+forward,-16.6f,16.6f),0,across);
    }

    string ContractText()
    {
        if(!contractOpen)return "";
        if(CurrentOrder.Aim==Pact.Hunt)return "先斩灯使    ·    赏银 8";
        if(!ChasingSeal)return "";
        bool near=hero.Position.DistanceSquaredTo(relic)<=RoadRelicRadius*RoadRelicRadius;
        string direction=near?$"守印  {(int)(100*sealCharge)}%":$"向{RoadBearing(relic-hero.Position)}  夺印";
        string reward=CurrentOrder.Aim switch {
            Pact.Silence=>"截断末队援兵",
            Pact.Tribute=>"赏银 12",
            _=>"万剑立即就绪"
        };
        return $"{direction}    ·    {reward}";
    }

    void TickContract(float dt)
    {
        if(!contractOpen)return;
        if(CurrentOrder.Aim==Pact.Hunt)
        {
            if(kills==startingKills)return;
            contractWon=courier is {Hp:<=0};
            CloseContract();
            if(contractWon){gold+=8;ReviewMessage("灯使已伏    ·    赏银 +8",82);}
            else ReviewMessage("灯使失手    ·    继续破阵",70);
            CampaignRecord(contractWon?"bounty":"bounty-missed");
            return;
        }
        if(!ChasingSeal)return;
        const float radius2=RoadRelicRadius*RoadRelicRadius;
        bool inside=hero.Position.DistanceSquaredTo(relic)<=radius2;
        bool contested=foes.Any(f=>f.Hp>0 && f.Arrival<=0 && f.Position.DistanceSquaredTo(relic)<=radius2);
        // A full-speed pass can contribute. Leave the mark to dodge without
        // losing progress; a contested mark still responds at reduced speed.
        if(inside && foes.Count!=0)sealCharge=Math.Min(1f,sealCharge+dt*(contested?.68f:1.64f));
        if(sealCharge<1f)
        {
            PositionRoadRelic(relic,CampaignRegion,sealCharge,contested);
            return;
        }
        contractWon=true;
        CloseContract();
        switch(CurrentOrder.Aim)
        {
            case Pact.Silence:ReviewMessage("烽令已断    ·    末队援兵撤退",106);break;
            case Pact.Tribute:gold+=12;ReviewMessage("铜契归手    ·    赏银 +12",90);break;
            case Pact.Refill:
                skillCd=0;
                ReviewMessage("封印已破    ·    E  万剑就绪",94);
                break;
        }
        if(!simple)Note(Cue.Veil);
        CampaignRecord("relic");
    }

    // Keep money tight even when a long room has more bodies. A shortcut
    // saves fighting at the cost of its spoils. The three boss purses are fixed.
    int CampaignShare(Foe fallen)
    {
        if(AtThrone(CampaignBattle))return fallen.Boss?12:4;
        int initial=Pilgrimage[CampaignBattle-1].Pack.Length;
        int total=CurrentOrder.Maximum(initial);
        int paid=kills-startingKills;
        int pool=4*initial;
        return pool*paid/total-pool*(paid-1)/total;
    }

    void SendRelief()
    {
        var station=Pilgrimage[CampaignBattle-1];
        var pack=CurrentOrder.Relief[band];
        uint key=MusterKey(CampaignSeed,CampaignBattle+(band+1)*Pilgrimage.Length);
        float turn=((key&2)==0?1:-1)*(band%2==0?1:-1);
        var aim=station.At+new V(turn*3.3f,0,station.Z<0?3f:-3f);
        if(CurrentOrder.Aim==Pact.Sluice)
            aim=CanalDoor(16,TideSign)+V.Left*(band+1)*1.32f;
        var center=hero.Position+(aim-hero.Position).LimitLength(3.8f);
        center.X=Math.Clamp(center.X,-13.5f,13.5f);
        center.Z=Math.Clamp(center.Z,-2.6f,2.6f);
        var line=pack.Contains('M')?Wing.Screen:pack[0]=='W'?Wing.Hunt:band%2==0?Wing.Pincer:Wing.Wall;
        if(CurrentOrder.Aim==Pact.Sluice && !pack.Contains('M'))line=TideSign<0?Wing.Wall:Wing.Pincer;
        var muster=station with {X=center.X,Z=center.Z,Line=line};
        var pads=Muster(muster,pack,key,CampaignRegion,hero.Position,foes);
        CreateCompany(CampaignBattle,muster,pack,pads);
        reliefEnRoute=true;
        SignalCompany();
        CampaignRecord("flank-ink");
    }

    // Telegraph before the final guards fall. A reserve has no target,
    // attack or loot until the previous front really breaks. We never arm
    // two lanterns, or swap a live warning for a reinforcement mid-swing.
    bool HoldFront(float dt)
    {
        TickContract(dt);
        if(band>=LastBand)
        {
            if(foes.Count!=0)return true;
            CloseContract();
            return false;
        }
        bool deciding=CurrentOrder.Aim==Pact.Silence && contractOpen &&
            band==CurrentOrder.Relief.Length-1;
        if(!reliefEnRoute && (foes.Count==0 || !deciding && foes.Count<=2 && !foes.Any(f=>f.Wind>0)))
        {
            if(deciding)CloseContract(); // a visible reserve cannot be rescinded
            SendRelief();
        }
        if(foes.Count!=0 || campaignSignal>0)return true;
        band++;
        int age=roadAge;
        foreach(var f in sentries)f.Arrival=.17f+.075f*f.Ordinal;
        RoadPack(EncounterSite(CampaignBattle));
        roadAge=age;reliefEnRoute=false;
        if(SnowElite && band==1)ArmHunt(); // one new tactical opening, no enlarged HP pool
        wave=CampaignBattle-1;
        CampaignRecord("flank-live");
        return true;
    }
}
