using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Ordinary play is the pilgrimage. AF31's shorter routes are frozen,
    // opt-in regression fixtures, not a fallback game or a campaign pass.
    bool CampaignActive { get; set; }
    bool SnowSlice { get; set; }
    int CampaignLength=>SnowSlice?ChapterLength:Pilgrimage.Length;
    bool CampaignTesting=>campaignCheck || campaignTape;
    int CampaignBattle { get; set; }=1;
    int CampaignRegion=>ChapterOf(CampaignBattle);
    string CampaignTitle=>CampaignNames[CampaignRegion];
    string CampaignRunId { get; set; }="";
    int CampaignSeed { get; set; }
    bool campaignCheck,campaignTape,campaignLoaded;
    int? forcedSeed;
    int campaignFrames=900;
    int sealedSide;
    float quietTime,campaignSignal;
    bool inviting;
    ulong restartDeadline;

    void ConfigureCampaign(string[] args)
    {
        CampaignActive=FrostRoad && !swordVerifying && !swordTape;
        if(!CampaignActive)return;
        SnowSlice=args.Contains("--snow-campaign");
        campaignCheck=args.Contains("--campaign-check");
        campaignTape=!campaignCheck && args.Contains("--campaign-tape");
        swordVerifying=campaignCheck;
        swordTape=campaignTape;
        ReadCampaignClient(args);
        foreach(string arg in args)
        {
            if(arg.StartsWith("--campaign-seed=") && int.TryParse(arg[16..],out int n))forcedSeed=n;
            if(arg.StartsWith("--campaign-frames=") && int.TryParse(arg[18..],out int frames))
                campaignFrames=Math.Clamp(frames,60,54000);
        }
    }

    float CourtX(float x)=>Math.Clamp(x,sealedSide<0?-SealedEdge:-CourtHalf.X,
        sealedSide>0?SealedEdge:CourtHalf.X);
    void ChangeDistrict()
    {
        sealedSide=CampaignRegion switch {1=>1,2=>-1,_=>0};
        SetRoadSeason(CampaignRegion);
        // The aqueduct continues beneath the Blood Hall entrance. The
        // bank's inlay carries across the sill; FloodGate alone owns combat.
        SetCanalCourse(CampaignRegion>0?TideSign:0);
        lane?.SetShaderParameter("gate_sealed_side",(float)sealedSide);
        PaintBloodPassage();
        ResetCanalGuide();
    }

    // A physical choice at the bell tower changes both this fight and
    // the distant court. Z<0 is the upper bank in the fixed camera.
    int TideSign;
    bool FloodGate=>CampaignActive && CampaignBattle==20 && road==Road.General && phase==Phase.Battle;
    bool ChoosingCanal=>CampaignActive && CampaignBattle==16 && road==Road.Approach && TideSign==0;
    static int NearestBank(V feet)=>feet.Z>0?1:-1;
    static V CanalDoor(int battle,int side)=>new(battle==16?CanalGateX:CanalCourtX,0,side*CanalSideZ);
    string OpenBank=>TideSign>0?"南岸（下）":"北岸（上）";
    int DestinationBattle=>road==Road.Decision?CampaignBattle+1:CampaignBattle;
    V CampaignWaypoint=>road==Road.Crossing?ExitStone(CampaignRegion):DestinationBattle switch {
        SnowForkBattle when ChoosingSnow=>SnowDoor(NearestBank(hero.Position)),
        SnowForkBattle when SnowSlice && snowFork!=0=>SnowDoor(snowFork),
        16 when ChoosingCanal=>CanalDoor(16,NearestBank(hero.Position)),
        16 or 20 when TideSign!=0=>CanalDoor(DestinationBattle,TideSign),
        _=>Pilgrimage[DestinationBattle-1].At
    };
    float CampaignSeal=>!Travelling?0f:road==Road.Crossing || AtThrone(DestinationBattle)?3f:2f;
    bool FullOffer=>CampaignBattle is 1 or 10 or 20 or 29;

    void StartCampaign()
    {
        restartDeadline=0;
        ClearGuide();
        CloseContract();
        quietTime=campaignSignal=0;inviting=false;sealedSide=TideSign=snowFork=0;
        CampaignRunId=Guid.NewGuid().ToString("N");
        CampaignSeed=forcedSeed??(CampaignTesting?6121:Random.Shared.Next());
        CampaignBattle=1;
        ResetNightEncounter();
        Array.Clear(nightRanks);nightOffers=[];
        BeginBuildRun();
        bool firstStart=!campaignLoaded;
        campaignLoaded=true;
        if(firstStart && RestoreCampaign())return;
        if(!firstStart)RetireCheckpoint();
        ChangeDistrict();
        if(CanOfferDeparture){phase=Phase.Departure;return;}
        DepartCampaign();
    }

    void DepartCampaign()
    {
        phase=Phase.Battle;
        PostCampaign(1);
        BeginSkirmish();
        SaveCampaign();
        if(bloom.Opening!=Bloom.Vow.Plain)ReviewMessage(DepartureTip,180);
    }

    void BeginSkirmish()
    {
        quietTime=campaignSignal=0;inviting=false;
        ForgetBattleInput();
        if(SnowSlice)ResetNightEncounter();
        RoadPack(EncounterSite(CampaignBattle));
        wave=CampaignBattle-1;
        GiveOrders();
        ReviewUI();
        var site=Pilgrimage[wave];
        if(CampaignBattle>3)ReviewMessage(CampaignBattle switch {
            16=>TideSign<0?"北闸已开    ·    末队援兵已断":"南闸已开    ·    破四阵赏银 12",
            20=>$"先避横扫，再退{OpenBank}    ·    踏潮闪避可破甲",
            _=>site.Hint
        },105);
        CampaignRecord("fight");
    }

    // Roadside reinforcements are announced where their feet will land.
    // They wait on that post (no hitbox, clock, target or loot) until the
    // player reaches the seal. The later wake uses those exact same nodes.
    void AnnounceCompany(int next)
    {
        PostCampaign(next);
        if(phase!=Phase.Draft && next!=1)SignalCompany();
    }
    void SignalCompany()
    {
        campaignSignal=.54f;
        foreach(var f in sentries)
        {
            f.Node.Hide();
            StartSeal(f);
        }
        if(!simple && !foes.Any(f=>f.Wind>0))Note(Cue.Veil);
    }
    void ShowCompany(float dt)
    {
        if(campaignSignal<=0)return;
        campaignSignal=Math.Max(0,campaignSignal-dt);
        foreach(var f in sentries)
        {
            if(f.Sigil?.Mesh is PlaneMesh plane && plane.Material is ShaderMaterial paint)
                paint.SetShaderParameter("remaining",campaignSignal);
            if(campaignSignal<=0){RemoveSeal(f);f.Node.Show();}
        }
    }

    void AdvanceCampaign(float dt)
    {
        if(phase!=Phase.Battle)return;
        if(hp<=0){FinishCampaign(false);return;}
        ShowCompany(dt);
        if(Travelling)
        {
            // No time-based encounter transitions. A build decision must
            // be explicit, and a general still waits for an explicit challenge.
            if(road is Road.Approach or Road.Crossing && !ChoosingCanal && !ChoosingSnow && roadAge>=12 &&
                campaignSignal<=0 && AtStop(hero.Position))VisitRoad();
            return;
        }
        if(HoldFront(dt))return;
        if(!inviting)
        {
            inviting=true;
            if(SnowElite)
            {
                gold+=SnowBounty;
                ReviewMessage("破阵尽敌    ·    赏银 +8",84);
                CampaignRecord("snow-paid");
            }
            if(CampaignBattle==16 && TideSign>0)
            {
                gold+=12;
                ReviewMessage("南闸尽破    ·    赏银 +12",82);
                CampaignRecord("canal-paid");
            }
            echoTarget=null;echoTimer=0;jadeMark.Plane.Hide();
            quietTime=AtThrone(CampaignBattle)?.81f:.42f;
        }
        quietTime-=dt;
        if(CampaignBattle==20)PaintCanalGuide(Mathf.SmoothStep(0,.36f,quietTime));
        if(quietTime>0)return; // Let the last stagger, dissolve and rewards read.
        inviting=false;
        if(CampaignBattle==CampaignLength){FinishCampaign(true);return;}
        if(AtThrone(CampaignBattle))hp=Math.Min(PlayerHealth,hp+.15f*PlayerHealth);
        OfferBuild(CampaignBattle);
        ForgetBattleInput();
        roadAge=0;
        if(FullOffer)EnterCamp();
        else {road=Road.Decision;RoadMarker();ReviewUI();}
        AnnounceCompany(CampaignBattle+1);
        SaveCampaign();
        CampaignRecord("offer");
    }

    void TakeCampaignBoon(int choice)
    {
        if(paused || road is not (Road.Bargain or Road.Decision))return;
        if(road==Road.Decision && (choice!=2 || FullOffer))return;
        if(!BuildAvailable(choice) || !ApplyBuild(choice))return;
        band=0;contractWon=false;sealCharge=0;
        if(AtThrone(CampaignBattle))road=Road.Crossing;
        else
        {
            CampaignBattle++;
            road=AtThrone(CampaignBattle)?Road.Arch:Road.Approach;
        }
        phase=Phase.Battle;roadAge=0;
        ForgetBattleInput();
        RoadMarker();ReviewUI();
        SaveCampaign();
        CampaignRecord("chosen");
    }

    bool VisitCampaign()
    {
        if(campaignSignal>0 || road==Road.Decision)return false;
        if(road==Road.Crossing)
        {
            // The character stays on the same stone, facing the same way.
            // Seal the threshold behind them; only the direction of travel
            // and material treatment change at this physical crossing.
            CampaignBattle++;
            ChangeDistrict();
            road=Road.Approach;roadAge=0;
            ForgetBattleInput();
            Note(Cue.Veil);RoadMarker();ReviewUI();
            SaveCampaign();
            CampaignRecord("crossed");
            return true;
        }
        if(road is not (Road.Arch or Road.Approach))return false;
        if(ChoosingSnow && !SelectSnowFork())return false;
        if(ChoosingCanal)
        {
            if(roadAge<12)return false; // don't double-tap through a rest
            TideSign=NearestBank(hero.Position);
            SetCanalCourse(TideSign);
            SaveCampaign(); // same paid state and approach foot, before the first hit
            CampaignRecord(TideSign<0?"canal-north":"canal-south");
        }
        BeginSkirmish();
        return true;
    }

    bool CampaignInput(Key key)
    {
        if(paused)return false;
        if(DeparturePending)return DepartureInput(key);
        if(phase is Phase.End or Phase.Draft)return false;
        if(key==Key.R)
        {
            ulong now=Godot.Time.GetTicksMsec();
            if(restartDeadline!=0 && now<=restartDeadline)ResetSword();
            else restartDeadline=now+2200;
            return true;
        }
        restartDeadline=0;
        if(road!=Road.Decision)return false;
        if(key==Key.F){EnterCamp();SaveCampaign();return true;}
        if(key==Key.Enter){TakeCampaignBoon(2);return true;}
        return false;
    }

    void FinishCampaign(bool victory)
    {
        if(phase==Phase.End)return;
        CloseContract();
        won=victory;road=Road.Done;roadAge=0;phase=Phase.End;
        echoTarget=null;echoTimer=0;jadeMark.Plane.Hide();
        RestAfterFight();
        BankBuildRun(won);
        RetireCheckpoint();
        RoadMarker();ReviewUI();
        CampaignRecord(victory?"victory":"defeat");
    }

    void CampaignRecord(string what)
    {
        if(CampaignTesting)
            GD.Print($"CAMPAIGN t={clockTick} event={what} seed={CampaignSeed} battle={CampaignBattle} chapter={CampaignRegion+1} stage={road} hero={hero.Position} hp={hp:0} kills={kills} silver={gold} live={foes.Count} posted={sentries.Count}");
    }
}
