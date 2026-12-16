using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // A contiguous, walkable run. There is no round timer on either safe
    // passage. F only works by the marked stall or on the threshold itself.
    enum Road { Watch, Stall, Bargain, Approach, Escort, Arch, General, Done, Decision, Crossing }
    enum Jade { None, Echo, Riposte }
    Road road;
    Jade jade;
    static readonly V Inn=new(-2.35f,0,-2.05f), Fork=new(5.45f,0,1.5f), Arch=new(12.64f,0,-.52f);
    static readonly V Outpost=new(-11.56f,0,.46f);
    bool Travelling=>road is Road.Stall or Road.Approach or Road.Arch or Road.Decision or Road.Crossing;
    V Waypoint=>CampaignActive?CampaignWaypoint:road==Road.Stall?Inn:road==Road.Approach?Fork:Arch;
    const float RoadReach=1.42f;
    // One foot test owns both the prompt and accepting F or Enter.
    // Starting the duel from a valid ring must put BOTH boots beyond
    // the tide seam. The world shader reads this same radius.
    const float CanalReach=CanalSideZ-CanalBankZ-.06f;
    float MarkerReach=>road==Road.Crossing?.86f:
        CampaignActive && (DestinationBattle is 16 or 20)?CanalReach:RoadReach;
    bool AtStop(V feet)=>Travelling &&
        feet.DistanceSquaredTo(ChoosingCanal?CanalDoor(16,NearestBank(feet)):
            ChoosingSnow?SnowDoor(NearestBank(feet)):Waypoint)<=MarkerReach*MarkerReach;
    int roadAge, jadeHits, skillUses, silverSpent, purchases;
    bool roadSkip, defeatTape, roadCounter;
    float roadClock, echoTimer;
    Foe? echoTarget;
    int jadeCharges;
    const int EchoCost=16, CounterCost=14, EchoHit=54, CounterHit=84;
    string JewelName=>jade==Jade.Echo?"回锋佩":jade==Jade.Riposte?"惊雪佩":"素剑";
    string StopName=>road==Road.Stall?"松风商队":road==Road.Approach?"问剑石径":"霜关内门";

    // All rooms share one shot. Future companies have real world bodies
    // but no membership in targeting, threat, loot or wave accounting.
    readonly List<Foe> sentries=new(11);
    void PostCompany(Road site,params Enemy[] roster)
    {
        for(int j=0;j<roster.Length;j++)
        {
            var f=MakeFoe(roster[j],V.Zero,false);
            Arrive(f,site,j);
            sentries.Add(f);
        }
    }

    void StartRoad()
    {
        road=Road.Watch;
        jade=Jade.None;
        ResetJadeInk();ResetRain();
        roadAge=jadeHits=skillUses=gold=silverSpent=purchases=jadeCharges=0;
        roadClock=0;echoTimer=0;echoTarget=null;
        cameraFocus=RoadView(Outpost);
        camera.Position=cameraFocus+Eye;
        if(CampaignActive){StartCampaign();return;}
        PostCompany(Road.Watch,Enemy.Soldier,Enemy.Wolf,Enemy.Soldier,Enemy.Mage,Enemy.Wolf);
        PostCompany(Road.Escort,Enemy.Wolf,Enemy.Mage,Enemy.Soldier,Enemy.Soldier,Enemy.Wolf);
        PostCompany(Road.General,Enemy.General);
        RoadPack(Road.Watch);
        SortActors();
        RoadRecord("departure");
    }

    void RoadPack(Road next)
    {
        road=next;roadAge=0;nextEnemy=0;
        wave=next==Road.Watch?0:next==Road.Escort?1:2;
        // F/Enter wakes the same nodes in place. Never rebuild the
        // formation relative to whichever side of the marker was pressed.
        foreach(var f in sentries)
        {
            if(f.Post!=next)continue;
            f.Post=null;
            foes.Add(f);
            nextEnemy++;
            StartSeal(f);
            RecordPost(f,next,"wake");
        }
        sentries.RemoveAll(q=>q.Post==null);
        if(next!=Road.Watch && (!CampaignActive || !reliefEnRoute))Note(Cue.Veil);
        RoadMarker();
    }

    void RoadRecord(string ev)
    {
        if(swordTape || swordVerifying)
            GD.Print($"ROAD t={clockTick} event={ev} stage={road} point={hero.Position} hp={hp:0} kills={kills} silver={gold} spent={silverSpent} build={jade} proc={jadeHits} casts={skillUses}");
    }

    void RoadTally(Foe victim)
    {
        gold+=CampaignActive?CampaignShare(victim):victim.Boss?12:4;
        if(ReferenceEquals(victim,echoTarget))
        {
            echoTarget=null;
            jadeMark.Plane.Hide();
        }
    }

    void RoadClear(float dt)
    {
        roadClock+=dt;
        roadAge++;
        if(CampaignActive){AdvanceCampaign(dt);return;}
        if(hp<=0 || (road==Road.General && foes.Count==0))
        {
            won=hp>0;
            road=Road.Done;roadAge=0;phase=Phase.End;
            echoTarget=null;echoTimer=0;jadeMark.Plane.Hide();
            RestAfterFight();ForgetBattleInput();
            RoadMarker();ReviewUI();
            RoadRecord(won?"victory":"defeat");
            return;
        }
        if(Travelling || foes.Count>0)return;
        road=road==Road.Watch?Road.Stall:Road.Arch;
        roadAge=0;echoTarget=null;echoTimer=0;jadeMark.Plane.Hide();
        RoadMarker();ReviewUI();
        RoadRecord("road-open");
    }

    void EnterCamp()
    {
        road=Road.Bargain;phase=Phase.Draft;
        shelter.Quad.Hide();
        foreach(var drop in falls)drop.Quad.Hide();
        roadAge=0;ForgetBattleInput();
        RoadMarker();
        ReviewUI();
        RoadRecord("camp");
    }

    void BuyAtCamp(int choice)
    {
        if(road!=Road.Bargain || phase!=Phase.Draft || paused || choice<0 || choice>2)return;
        if(CampaignActive){TakeCampaignBoon(choice);return;}
        int price=choice==0?EchoCost:choice==1?CounterCost:0;
        if(gold<price)return;
        gold-=price;silverSpent+=price;purchases+=price>0?1:0;
        jade=choice==0?Jade.Echo:choice==1?Jade.Riposte:Jade.None;
        road=Road.Approach;phase=Phase.Battle;
        roadAge=0;
        ForgetBattleInput();
        Note(price==0?Cue.Dodge:Cue.Veil);
        RoadMarker();ReviewUI();
        RoadRecord(price==0?"skip":"bought");
    }

    bool VisitRoad()
    {
        if(paused || phase!=Phase.Battle || !AtStop(hero.Position))return false;
        if(CampaignActive)return VisitCampaign();
        if(road==Road.Stall)EnterCamp();
        else
        {
            var next=road==Road.Approach?Road.Escort:Road.General;
            ForgetBattleInput();
            // Markers designate physical locations. Entry never teleports,
            // resets health, or silently refills a cooling action.
            RoadPack(next);ReviewUI();
            RoadRecord(next==Road.Escort?"escort":"general");
        }
        return true;
    }

    void EchoMark(Foe target)
    {
        if(SnowSlice || jade!=Jade.Echo)return;
        echoTarget=target.Hp>0?target:foes.Where(q=>q.Hp>0 && q.Arrival<=0 &&
            q.Position.DistanceSquaredTo(target.Position)<=3.8f*3.8f)
            .MinBy(q=>q.Position.DistanceSquaredTo(target.Position));
        if(echoTarget==null){jadeMark.Plane.Hide();return;}
        echoTimer=EchoDelay;
        MarkJade(echoTarget);
        if(swordTape)GD.Print($"PROMISE t={clockTick} ord={echoTarget.Ordinal}");
        if(swordTape || swordVerifying)RoadRecord("echo-primed");
    }

    void CampReturn(float dt)
    {
        var target=echoTarget;
        if(target==null)return;
        echoTimer-=dt;
        if(echoTimer>0)return;
        echoTarget=null;
        jadeMark.Plane.Hide();
        if(target.Hp>0 && target.Arrival<=0 && foes.Contains(target))
            RoadStrike(target,false);
    }

    void RoadStrike(Foe victim,bool counter)
    {
        if(!FrostRoad || victim.Hp<=0 || victim.Arrival>0)return;
        var normal=hero.Position.DirectionTo(victim.Position);
        float before=victim.Hp;
        Hurt(victim,counter?CounterHit:EchoHit,normal);
        jadeHits++;
        Note(counter?Cue.Rise:Cue.Turn);
        JadeBloom(victim,counter,before-victim.Hp);
        if(CampaignActive)BuildJadeContact(victim,counter);
        RoadRecord(counter?"counter":"echo");
    }

    // Only a real overlapping release protected by this dodge counts.
    // Wound guard, an E cast, a near miss or several victims in the same
    // evasion cannot silently grant additional ripostes.
    void OnRoadDodge(Foe target)
    {
        if(jade!=Jade.Riposte || jadeCharges==0)return;
        if(swordTape)
            GD.Print($"ANSWER t={clockTick} ord={target.Ordinal} source={protection} inside={target.Mark.Contains(hero.Position)}");
        jadeCharges=0;
        if(SnowSlice)NightRetort(target);
        else RoadStrike(target,true);
    }

    bool FrostInput(Key key)
    {
        if(!FrostRoad)return false;
        if(key==Key.B)return true;
        if(CampaignActive && CampaignInput(key))return true;
        if(phase==Phase.Draft)
        {
            int choice=(int)key-(int)Key.Key1;
            if(choice>=0 && choice<3)BuyAtCamp(choice);
            return true;
        }
        if(Travelling && (key==Key.F || key==Key.Enter))
        {
            VisitRoad();return true;
        }
        if(phase==Phase.End && (key==Key.Enter || key==Key.R)){ResetSword();return true;}
        return false;
    }
}
