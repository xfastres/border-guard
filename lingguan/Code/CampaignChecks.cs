using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // --campaign-check ONLY: deterministic progression fixtures. Synthetic
    // clears isolate route, saving and gate safety. They are NOT a playthrough.
    static void CheckPosts()
    {
        int count=0;
        for(int n=1;n<=Pilgrimage.Length;n++)
        for(uint key=0;key<1024;key++)
        {
            var station=Pilgrimage[n-1];
            string pack=(key&1)==0?station.Pack:station.Variant;
            var approach=new V((int)(key%38)-19,0,(int)(key%11)-5);
            var pads=Muster(station,pack,key,ChapterOf(n),approach,entryBattle:n);
            for(int i=0;i<pads.Length;i++)
            {
                Demand(Math.Abs(pads[i].X)<=17.82f && Math.Abs(pads[i].Z)<=4.92f &&
                    pads[i].DistanceTo(approach)>=1.499f,"post clipping");
                if(n==SnowForkBattle)
                {
                    var fork=Muster(station with {Z=0},pack,key,0,approach,entryBattle:n,keepSnowDoors:true);
                    Demand(!BlocksSnowFork(fork[i]),"snow stone occupied");
                }
                for(int j=0;j<i;j++)Demand(pads[j].DistanceTo(pads[i])>=1.599f,"overlap");
                if(n is 16 or 20)
                    foreach(int side in new[]{-1,1})
                        Demand(pads[i].DistanceTo(CanalDoor(n,side))>=3.049f,"canal entry occupied");
                if(pack[i]=='M')Demand(pads[i].DistanceTo(station.At)>6.7f,"lantern auto-clear");
            }
            count++;
        }
        GD.Print($"CAMPAIGN POSTS layouts={count}");
    }

    void CheckResume()
    {
        var stage=road;
        int n=CampaignBattle,bank=TideSign,fork=snowFork,paid=silverSpent,coins=gold,count=kills;
        var run=CampaignRunId;
        var foot=hero.Position;
        var life=hp;
        var build=BuildStatus;var vow=bloom.Opening;
        var rows=Enumerable.Range(0,3).Select(BuildCard).ToArray();
        var placements=sentries.Select(f=>f.Home).ToArray();
        campaignLoaded=false;
        ResetSword();
        Demand(bank==TideSign && fork==snowFork && run==CampaignRunId && n==CampaignBattle && stage==road && count==kills,"resume lost route");
        Demand(foot.DistanceTo(hero.Position)<.001f && Math.Abs(life-hp)<.01f,"resume moved or healed");
        Demand(paid==silverSpent && coins==gold && build==BuildStatus && vow==bloom.Opening,"resume changed build or price");
        Demand(placements.Length==sentries.Count && placements.Zip(sentries).All(pair=>
            pair.First.DistanceTo(pair.Second.Home)<.001f),"checkpoint rerolled guard positions");
        CheckGuideResume();
        if(phase==Phase.Draft)Demand(rows.SequenceEqual(Enumerable.Range(0,3).Select(BuildCard)),"rerolled cards");
    }

    void CheckDeparture(int n)
    {
        const float dt=1/60f;
        bool crossed=false;
        if(road==Road.Crossing)
        {
            CheckResume();
            Demand(!VisitRoad() && foes.Count==0,"remote crossing");
            for(int t=0;t<180;t++)Step(dt,V.Zero,V.Right,false,false,0);
            Demand(road==Road.Crossing && foes.Count==0 && CampaignBattle==n,"timed wave in passage");
        }
        // Shader chapter alone is the convenient fallback on an unblended
        // build. Compare the two adjoining ticks, not distant screenshots.
        float LandingMaterial()
        {
            var v=lane!.GetShaderParameter("blood_passage");
            return v.VariantType==Variant.Type.Float?v.AsSingle():roadSeason==2?1:0;
        }
        var company=sentries.ToArray();
        var westThreshold=roadBeacons.Where(p=>p.Position.X<0).Select(p=>p.Mesh).ToArray();
        for(int t=0;t<610 && Travelling;t++)
        {
            var start=hero.Position;
            bool gate=road==Road.Crossing;
            float stone=gate && n==20?LandingMaterial():0;
            V goal=ChoosingCanal?CanalDoor(16,1):ChoosingSnow?SnowDoor(-1):Waypoint;
            if((road==Road.Arch || ChoosingCanal || ChoosingSnow) && start.DistanceTo(goal)<MarkerReach &&
                roadAge>=12 && campaignSignal<=0)FrostInput(Key.F);
            else
            {
                V walk=start.DirectionTo(goal);
                Step(dt,walk,walk,false,false,0);
            }
            Demand(start.DistanceTo(hero.Position)<.25f,"teleport between encounters");
            if(gate && road!=Road.Crossing)
            {
                crossed=true;
                Demand(road==Road.Approach && foes.Count==0 && CampaignBattle==n+1 &&
                    sealedSide==MarchSide(ChapterOf(n)) &&
                    Math.Abs(CourtX(sealedSide*20)-sealedSide*SealedEdge)<.001f,"door did not close");
                if(n==20)
                {
                    float atGate=LandingMaterial();
                    var bankGuide=lane!.GetShaderParameter("canal_guide");
                    Demand(bankGuide.VariantType==Variant.Type.Float && bankGuide.AsSingle()==0,
                        "W21 still paints the selected W20 safe bank");
                    Demand(atGate==1 && stone==atGate,
                        $"W20 stone jumps at threshold: {stone:F3} -> {atGate:F3}");
                    Demand(roadBeacons.Where(p=>p.Position.X<0).Select(p=>p.Mesh).SequenceEqual(westThreshold),
                        "W20 threshold lamps replaced near player camera");
                    Demand(sentries.SequenceEqual(company) && company.Length==5 &&
                        company.All(f=>f.Node.Visible && f.Body.Transparency==0 && f.Wind==0),
                        "W21 changed a visible posted enemy at gate");
                    CheckResume();
                    Demand(atGate==LandingMaterial(),"W21 crossing lost its stone on resume");
                    Demand(lane!.GetShaderParameter("canal_guide").AsSingle()==0,
                        "W21 resume re-lit the old dry-bank guide");
                    for(int i=0;i<16;i++)Step(dt,V.Left,V.Left,false,false,0);
                    Demand(road==Road.Approach && CampaignBattle==21 && atGate==LandingMaterial() &&
                        hero.Position.X>=-SealedEdge && foes.Count==0,
                        "W21 backward steps reopened the seal or changed the landing");
                }
                else CheckResume();
                company=sentries.ToArray(); // recreated only by reopening the app
            }
        }
        Demand(crossed==AtThrone(n),"crossing missing or extra");
        Demand(!Travelling && CampaignBattle==n+1 && foes.SequenceEqual(company) &&
            sentries.Count==0 && foes.All(f=>f.Post==null && f.Node.Visible),"sentry replaced or not activated");
        if(n==20)
        {
            Demand(LandingMaterial()==1 && roadSeason==2,"W21 did not retain its shared paving");
            GD.Print("REDWATER PASS stable paving and threshold lamps / same five sentry nodes / real walk and resume");
        }
    }

    // Enter the fork using walk inputs, clone only the unpurchased trial
    // save, then play the other arm in the normal route fixture below.
    void CheckCanalFork()
    {
        const float dt=1/60f;
        CheckResume();
        Demand(ChoosingCanal && TideSign==0 && !AtStop(Pilgrimage[15].At) &&
            AtStop(CanalDoor(16,-1)) && AtStop(CanalDoor(16,1)),"two distinct gates");
        Demand(!AtStop(new V(CanalGateX,0,CanalBankZ-.01f)) &&
            !AtStop(new V(CanalGateX,0,-CanalBankZ+.01f)),"sluice touches wet ground");
        var pending=CampaignSnapshot();
        var north=CanalDoor(16,-1);
        int startGold=gold,startKills=kills;
        for(int t=0;t<460 && hero.Position.DistanceTo(north)>.3f;t++)
        {
            V walk=hero.Position.DirectionTo(north);
            Step(dt,walk,walk,false,false,0);
        }
        for(int t=0;t<35;t++)Step(dt,V.Zero,V.Left,false,false,0);
        Demand(ChoosingCanal && AtStop(hero.Position) && foes.Count==0,"auto-purchased canal");
        // Reaching the other gate while the abandon prompt is up must
        // update the world marker without stealing the confirmation line.
        FrostInput(Key.R);
        Refresh();
        Demand(lane!=null && (Vector2)lane.GetShaderParameter("waypoint")==new Vector2(north.X,north.Z) &&
            (float)lane.GetShaderParameter("touching")==1f && Text("Notice").Text.Contains("再按 R"),
            "restart confirmation froze the gate or lost its caption");
        paused=true;
        FrostInput(Key.F);
        paused=false;
        Demand(ChoosingCanal && TideSign==0,"paused fork");
        FrostInput(Key.F);
        Demand(!Travelling && TideSign==-1 && LastBand==2 && !contractOpen,"north relief");
        campaignLoaded=false;ResetSword();
        Demand(!ChoosingCanal && road==Road.Approach && TideSign==-1 && AtStop(hero.Position) &&
            !AtStop(CanalDoor(16,1)) && gold==startGold,"reload rerolled canal");
        for(int t=0;t<60 && Travelling;t++)Step(dt,V.Zero,V.Left,false,false,0);
        Demand(!Travelling && TideSign==-1 && LastBand==2,"north resume did not arm");
        CheckCompanies(16);
        CheckResume();
        Demand(kills==startKills+11 && gold==startGold+11 && TideSign==-1,"north toll or spoil");
        CampaignJournal.Write(campaignTestPath!,pending);
        campaignLoaded=false;ResetSword();
        Demand(ChoosingCanal && gold==startGold && kills==startKills,"trial fork restore");
    }

    void CheckCanalCourt()
    {
        const float dt=1/60f;
        CheckResume();
        string path=campaignTestPath!,original=CampaignSnapshot();
        V feet=hero.Position;
        int coins=gold;
        using var trial=new ConfigFile();
        Demand(trial.Parse(original)==Error.Ok && TideSign==1,"south court baseline");
        void Reopen(string snapshot)
        {
            CampaignJournal.Write(path,snapshot);
            campaignLoaded=false;
            ResetSword();
            Demand(road==Road.Arch && CampaignBattle==20 && !FloodGate && gold==coins &&
                hero.Position.DistanceTo(feet)<.001f,"court restore displaced the player");
        }
        // A syntactically intact save with an invalid side must fall back to
        // the previous durable commit, not award a second choice or bounty.
        trial.SetValue("road","canal",2);
        Reopen(trial.EncodeToText());
        Demand(TideSign==1 && campaignSaveWarning.Length>0 && CampaignJournal.Read(path)==original,
            "invalid side bypassed previous checkpoint");
        trial.EraseSectionKey("road","canal"); // v1 before the sluices
        foreach(int sign in new[]{-1,1})
        {
            Reopen(sign<0?trial.EncodeToText():original);
            Demand(TideSign==sign && AtStop(CanalDoor(20,sign)) && !AtStop(CanalDoor(20,-sign)) &&
                !AtStop(new V(CanalCourtX,0,sign*(CanalBankZ-.01f))),"wrong court");
            CheckDeparture(19);
            Demand(FloodGate && hero.Position.Z*sign>=CanalBankZ,"challenge accepted from water");
            var general=foes.Single(f=>f.Boss);
            for(int t=0;t<360 && general.Mark.Bank==0;t++)Step(dt,V.Zero,V.Left,false,false,0);
            var surge=general.Mark;
            var edge=surge.Center+V.Back*sign*CanalBankZ;
            Demand(surge.Bank==sign && !surge.Contains(edge) && surge.Contains(edge-V.Back*sign*.01f),
                "saved flood edge reversed");
        }
        Reopen(original); // continue the main route from the untouched paid state
    }

    void CheckCompanies(int n)
    {
        int groups=LastBand+1;
        for(int group=0;group<groups;group++)
        {
            Demand(group==band && foes.Count>0 && foes.Count(f=>f.Kind==Enemy.Mage)<=1,
                "invalid relief company "+n);
            foreach(var f in foes)
            {
                f.Arrival=0;
                Hurt(f,f.Hp+1,V.Right);
            }
            Cleanup();
            RoadClear(.1f);
            Demand(!Travelling && phase==Phase.Battle,"last hit obscured by a menu");
            if(group+1<groups)
                Demand(campaignSignal>0 && sentries.All(f=>f.Sigil!=null && !f.Node.Visible),
                    "relief appeared without warning");
            RoadClear(.8f);
        }
    }

    void CheckCampaign()
    {
        string directory=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"lingguan-road-"+Guid.NewGuid().ToString("N"));
        try
        {
            CheckPosts();
            int expected=0;
            Directory.CreateDirectory(directory);
            campaignTestPath=System.IO.Path.Combine(directory,"trial.sav");
            SaveCampaign();
            CheckGuideControls();
            Demand(foes.Count==3 && CampaignBattle==1 && road==Road.Watch,"first formation");
            for(int n=1;n<=CampaignLength;n++)
            {
                Demand(CampaignBattle==n && CampaignRegion==ChapterOf(n) && phase==Phase.Battle &&
                    foes.Count==Pilgrimage[n-1].Pack.Length && foes.Any(f=>f.Boss)==AtThrone(n),"wrong battle "+n);
                if(AtThrone(n))hp=PlayerHealth*.5f;
                bool sparse=n is 16 or 24,wasSimple=simple,hadFigures=figures;
                if(sparse){simple=true;figures=false;}
                if(n==16)Demand(TideSign==1 && LastBand==3 && !contractOpen,"south full relief");
                if(n==20)Demand(FloodGate && TideSign==1 && !contractOpen,"tide did not reach court");
                if(n is 5 or 24)
                {
                    var originalFoot=hero.Position;
                    hero.Position=relic;
                    for(int t=0;t<100;t++)TickContract(1/60f);
                    Demand(contractWon && !contractOpen,"unreachable relic or low-clutter failure");
                    hero.Position=originalFoot;
                }
                expected+=CurrentOrder.Maximum(Pilgrimage[n-1].Pack.Length);
                if(n==5)expected-=CurrentOrder.Relief[^1].Length;
                int before=gold;
                CheckCompanies(n);
                if(n==16)
                {
                    CheckResume();
                    Demand(TideSign==1 && gold==before+28,"south toll or duplicate spoil");
                }
                Demand(kills==expected,"unexpected company count");
                if(sparse){simple=wasSimple;figures=hadFigures;}
                if(n==CampaignLength)break;
                Demand(FullOffer==(phase==Phase.Draft) && foes.Count==0 &&
                    sentries.Count==Pilgrimage[n].Pack.Length && sentries.All(f=>f.Post.HasValue),"wrong draft stage");
                if(AtThrone(n))Demand(Math.Abs(hp-PlayerHealth*.65f)<.01f,"missing boss recovery");
                if(n==1)Demand(Text("DraftHint").Text.Contains("Enter  饮茶"),
                    "first draft does not explain a future skip");
                if(n==2)
                {
                    var choice=GuideLabel();
                    Demand(choice.Contains("F") && choice.Contains("Enter") && choice.Contains("饮茶") &&
                        choice.Contains("不取诀"),"unclear reward/rest fork");
                }
                if(n==1 || AtThrone(n))
                {
                    File.WriteAllText(campaignTestPath+".new","half written");
                    CheckResume();
                }
                if(n==2)
                {
                    for(int t=0;t<52;t++)Step(1/60f,V.Zero,V.Back,false,false,0);
                    Demand(road==Road.Decision && sentries.All(f=>f.Node.Visible && f.Sigil==null) &&
                        foes.Count==0,"idle roadside silently accepted an offer");
                    FrostInput(Key.F);
                }
                if(phase==Phase.Draft)BuyAtCamp(BuildAvailable(0)?0:2);
                else FrostInput(Key.Enter);
                int paid=gold;
                BuyAtCamp(0);
                Demand(gold==paid && phase==Phase.Battle && Travelling,"duplicate payment");
                if(n==2)
                {
                    File.WriteAllText(campaignTestPath,"torn");
                    campaignLoaded=false;
                    ResetSword();
                    Demand(road==Road.Bargain && CampaignBattle==2 && Directory.GetFiles(directory,"*.unreadable-*").Length==1,
                        "damaged current did not restore previous draft");
                    BuyAtCamp(BuildAvailable(0)?0:2);
                    Demand(gold==paid,"double spending after recovery");
                }
                if(n==1 || n==2 || n==29)CheckResume();
                if(n==15)CheckCanalFork();
                if(n==19)CheckCanalCourt();
                CheckDeparture(n);
                if(n==1)CheckGuideBounty();
                if(n==2)CheckGuideRift();
            }
            Demand(won && phase==Phase.End && CampaignBattle==CampaignLength && kills==expected &&
                !File.Exists(campaignTestPath),"final battle or victory retirement");
            string old=CampaignRunId;
            FrostInput(Key.Enter);
            Demand(old!=CampaignRunId && CampaignBattle==1 && hp==PlayerHealth && kills==0 && sealedSide==0 && TideSign==0 && !FloodGate,"restart");
            hp=0;
            RoadClear(1/60f);
            Demand(!won && phase==Phase.End && !File.Exists(campaignTestPath),"defeat retirement");
            campaignTestPath=null;
            if(!SnowSlice)
                GD.Print("CANAL PASS walk + confirm + north 11 kills/11 silver + south 16/28 + bad bank + v1 + both dry lines + reset");
            GD.Print("GUIDE PASS first movement/strike/dodge + lamp option + rest + first rift + reload station");
            if(!SnowSlice)CheckBuildContacts();
            GD.Print(SnowSlice?"SNOW PASS route-fixture 10 battles / 9 rewards / resume + torn-write + restart":
                "CAMPAIGN PASS route-fixture 30 battles / 29 rewards / 2 safe crossings / resume + torn-write + restart");
            GetTree().Quit();
        }
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
        finally
        {
            campaignTestPath=null;
            if(Directory.Exists(directory))
            {
                foreach(string path in Directory.EnumerateFiles(directory))File.Delete(path);
                Directory.Delete(directory);
            }
        }
    }
}
