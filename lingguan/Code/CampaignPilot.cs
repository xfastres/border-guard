using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Only the playback client reads these flags. Learner samples visible
    // wind-ups about every 217 ms rather than polling a precise hit mask.
    enum PilotStyle { Precise, Learner, NoDodge }
    PilotStyle pilotStyle;
    bool seekSide;
    int pilotSchool=1,pilotSnow=-1,pilotCanal,pilotFight,pilotWalk,pilotMenus,pilotWounds,pilotDodges;
    float pilotLoss;

    void ReadCampaignClient(string[] args)
    {
        if(!campaignTape)return;
        pilotOpening=args.Contains("--campaign-vow=focus")?Bloom.Vow.Focus:
            args.Contains("--campaign-vow=spread")?Bloom.Vow.Spread:
            args.Contains("--campaign-vow=plain")?Bloom.Vow.Plain:null;
        // A tape with an explicit vow models a player with exactly one ash.
        // It never loads or writes the ordinary profile or route journal.
        if(pilotOpening.HasValue)lineage=new Bloom.Lineage(1,"");
        seekSide=args.Contains("--campaign-route=side");
        pilotSnow=args.Contains("--snow-route=elite")?1:-1;
        pilotCanal=args.Contains("--campaign-canal=north")?-1:args.Contains("--campaign-canal=south")?1:seekSide?-1:1;
        pilotSchool=args.Contains("--campaign-school=jade")?0:args.Contains("--campaign-school=lantern")?2:1;
        pilotStyle=args.Contains("--campaign-pilot=learner")?PilotStyle.Learner:
            args.Contains("--campaign-pilot=nododge")?PilotStyle.NoDodge:PilotStyle.Precise;
    }

    Foe? ReadWindup()
    {
        if(dashCd>0 || pilotStyle==PilotStyle.NoDodge)return null;
        if(pilotStyle==PilotStyle.Precise)
            return foes.FirstOrDefault(q=>q.Hp>0 && q.Wind is >0 and <=.091f && q.Mark.Contains(hero.Position));
        if(clockTick%13!=4)return null;
        return foes.FirstOrDefault(q=>q.Hp>0 && q.Wind is >0 and <=.39f &&
            q.Position.DistanceTo(hero.Position)<(q.Mark.RiftHalf>0?q.Mark.Radius:q.Boss?5.5f:q.Kind==Enemy.Mage?8:2.4f));
    }

    // A playback client: no hidden health, spawns, stat grants, camera or
    // relocation. Menus, walking, skills and dodges go through normal gameplay.
    void CampaignControls(float dt)
    {
        if(DeparturePending)
        {
            if(++roadAge>=42)FrostInput(pilotOpening switch {Bloom.Vow.Focus=>Key.Key1,Bloom.Vow.Spread=>Key.Key2,_=>Key.Enter});
        }
        else if(phase==Phase.End)
        {
            AdvanceAftermath(dt);roadAge++;
        }
        else if(phase==Phase.Draft)
        {
            if(++roadAge>=72)
            {
                int choice=CampaignBattle switch {1=>pilotSchool,10=>0,20=>1,_=>0};
                BuyAtCamp(BuildAvailable(choice)?choice:BuildAvailable(1)?1:2);
            }
        }
        else if(road==Road.Decision)
        {
            if(roadAge>=25)
            {
                bool rest=hp<PlayerHealth*.73f || !BuildAvailable(0) && !BuildAvailable(1);
                FrostInput(rest?Key.Enter:Key.F);
            }
            else Step(dt,V.Zero,look,false,false,0);
        }
        else if(Travelling)
        {
            var marker=ChoosingCanal?CanalDoor(16,pilotCanal):ChoosingSnow?SnowDoor(pilotSnow):Waypoint;
            var direction=hero.Position.DirectionTo(marker);
            if((road==Road.Arch || ChoosingCanal || ChoosingSnow) && hero.Position.DistanceTo(marker)<=MarkerReach &&
                roadAge>=24 && campaignSignal<=0)FrostInput(Key.F);
            else Step(dt,direction,direction,false,false,0);
        }
        else
        {
            var target=Nearest(hero.Position);
            if(seekSide && contractOpen && courier is {Hp:>0,Arrival:<=0})target=courier;
            V move=V.Zero,aim=look;
            int press=0;
            bool attack=false;
            if(target!=null)
            {
                aim=hero.Position.DirectionTo(target.Position);
                float distance=target.Position.DistanceTo(hero.Position);
                if(distance>1.61f)move=aim;
                attack=distance<=2.61f;
                var imminent=ReadWindup();
                if(imminent!=null && dashCd<=0)
                {
                    V toward=hero.Position.DirectionTo(imminent.Position);
                    V sidestep=new(toward.Z,0,-toward.X);
                    if((hero.Position+sidestep*3.1f).DistanceTo(Limits(hero.Position+sidestep*3.1f))>.15f)
                        sidestep=-sidestep;
                    move=sidestep;press=Evade;attack=false;pilotDodges++;
                }
                else if(skillCd<=0 && roadAge>82 && distance<Math.Min(5,bloom.RainRadius-.12f) &&
                    (target.Boss || foes.Count(f=>RainReaches(f,hero.Position,bloom.RainRadius))>1))
                    press=Skill;
                else if(!sword.Active && heavyCd<=0 && distance<2.42f && roadAge>102)
                {press=Crush;attack=false;}
            }
            if(seekSide && ChasingSeal && press!=Evade)
                move=hero.Position.DistanceTo(relic)<RoadRelicRadius*.6f?V.Zero:hero.Position.DirectionTo(relic);
            Step(dt,move,aim,attack,false,press);
        }
        clockTick++;
    }

    void FilmCampaign(float dt)
    {
        float life=hp;
        if(DeparturePending || phase==Phase.Draft || road==Road.Decision)pilotMenus++;
        else if(Travelling)pilotWalk++;
        else if(phase==Phase.Battle)pilotFight++;
        CampaignControls(dt);
        if(hp<life){pilotWounds++;pilotLoss+=life-hp;}
        Refresh();
        if(!wallPass)
        {
            TraceDepth();GaitTrace(clockTick-1);
            if(clockTick%30==0 || sword.Contact)CampaignRecord(sword.Contact?"contact":"play");
        }
        if(clockTick>=campaignFrames || (phase==Phase.End && roadAge>=95))
        {
            CampaignRecord("recording-end");
            GD.Print($"PILGRIM style={pilotStyle} school={pilotSchool} seed={CampaignSeed} won={won} finished={phase==Phase.End} battle={CampaignBattle} fight={pilotFight} walk={pilotWalk} menus={pilotMenus} dodges={pilotDodges} hpDrops={pilotWounds} netDrops={pilotLoss:0} left={hp:0}");
            ReportLoom();
            QuitAfterScore(0);
        }
    }
}
