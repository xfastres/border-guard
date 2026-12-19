using System;
using Godot;

namespace LingguanInk;

// This test deliberately drives boundary clocks or places a fixture beside a marker.
// It verifies gameplay wiring, not 26 minutes of balanced play, appearance or frame rate.
public static class InkJourneySmoke
{
    private static void Check(bool ok,string reason) { if(!ok)throw new InvalidOperationException("journey: "+reason); }
    private static CombatSimulation Start(int seed=61)
    {
        var s=new CombatSimulation();
        s.BeginGrowthRun(seed);
        Check(s.Journey?.Seed==seed && s.World.ManualOpen,"seed + starter gate");
        Check(s.ChooseGrowthStarter(SwordSchool.ReturnEdge),"starter");
        return s;
    }
    private static JourneySite Find(InkJourney j,JourneySiteKind kind)
    {
        for(int y=-3;y<=3;y++)for(int x=-3;x<=3;x++)if(j.Site(x,y).Kind==kind)return j.Site(x,y);
        throw new Exception("site pool");
    }
    private static void Wait(CombatSimulation s,int ticks) { for(int i=0;i<ticks;i++)s.Step(1f/60f,default); }
    // This fixture jumps only to the duel and uses overkill to request the first floor. The
    // actual incoming strike, no-damage dodge, Z traversal and deferred seal break all use
    // production inputs/ticks. No external profile or altered permanent progression.
    private static void CheckCounterAndRetreat()
    {
        var s=Start(119);s.World.Enemies.Clear();s.AutoSlash=s.Assist=false;
        var h=s.World.Hero;var j=s.Journey!;
        for(int i=0;i<InkJourney.FinaleTicks;i++)j.AdvanceClock();
        Wait(s,121);var b=s.World.ActiveBoss!;
        h.Pos=b.Pos+Vector2.Right*102;h.DamageMult=250;
        for(int i=0;i<65 && !s.WardActive;i++)
            s.Step(1f/60,new InputFrame{LightPressed=true,AimDir=(b.Pos-h.Pos).Normalized()});
        Check(s.WardActive,"test failed to enter first ward"); h.DamageMult=1;
        for(int i=0;i<50 && s.JourneyDanger.Count==0;i++)Wait(s,1);
        var shot=s.JourneyDanger[0];
        while(j.Ticks<shot.Impact-3)Wait(s,1);
        h.Pos=b.Pos+s.WardFacing*117;h.Vel=Vector2.Zero;h.InvulnTimer=0;
        float before=h.Hp;Check(shot.Contains(h.Pos),"real dodge starts outside marked lane");
        s.Step(1f/60,new InputFrame{Move=-s.WardFacing,DashPressed=true,AimDir=-s.WardFacing});
        for(int i=0;i<56 && s.WardCounterPunishes==0;i++)
            s.Step(1f/60,new InputFrame{LightHeld=true,AimDir=(b.Pos-h.Pos).Normalized()});
        Check(h.Hp==before && s.World.Counter.Earned==1 && s.World.Counter.Casts==1 &&
            s.WardCounterPunishes==1 && s.WardCuts==2 && s.WardOpportunities==1 && s.WardActive,
            $"true Z did not punish first recovery: hp={h.Hp}/{before} earned={s.World.Counter.Earned} casts={s.World.Counter.Casts} paid={s.WardCounterPunishes} cracks={s.WardCuts}");
        // Stay well away; the next two attacks still resolve. A ranged build cannot get
        // permanently blocked by a melee-only puzzle, nor pay extra side cuts off from afar.
        for(int i=0;i<650 && s.WardActive;i++) {
            h.Pos=b.Pos+Vector2.Right*850;h.Vel=Vector2.Zero;
            s.Step(1f/60,default);
        }
        Check(!s.WardActive && s.WardOpportunities==3 && s.WardInterrupts==0,
            "avoiding all further opportunities didn't exhaust the three-stroke guard");
    }
    public static void Run()
    {
        var s=new CombatSimulation();s.BeginGrowthRun(71); var w=s.World;
        Wait(s,18); Check(s.Journey!.Ticks==0,"starter menu spent run clock");
        s.ChooseGrowthStarter(SwordSchool.ReturnEdge);
        w.HitstopTimer=.1f;float t=w.ElapsedTime;
        Wait(s,3);Check(s.Journey.Ticks==3 && t==w.ElapsedTime,"combat hitstop must not lengthen 26m run");
        w.ManualOpen=true;Wait(s,9);Check(s.Journey.Ticks==3,"paused clock");
        w.ManualOpen=false;w.GameOver=true;Wait(s,12);Check(s.Journey.Ticks==3,"dead clock");
        s.Reset();Check(s.Journey==null,"legacy Reset must not run new journey");
        var lab=new CombatSimulation(true);lab.BeginGrowthRun(81);Check(lab.Journey==null,"lab polluted");
        var half=Start();var whole=Start();half.AutoSlash=whole.AutoSlash=half.Assist=whole.Assist=false;
        half.World.Enemies.Clear();whole.World.Enemies.Clear();half.Meter.Spawned=whole.Meter.Spawned=0;
        for(int i=0;i<140;i++){half.Step(1f/30f,default);whole.Step(1f/60f,default);whole.Step(1f/60f,default);}
        Check(half.Journey!.Ticks==whole.Journey!.Ticks && half.Meter.Spawned==whole.Meter.Spawned,"30/60 clock");
        Check(half.HasJourneyArrival && half.ArrivalPosition.DistanceTo(whole.ArrivalPosition)<.01f,$"anchored warning mismatch {half.Journey.Ticks}/{whole.Journey.Ticks} active={half.HasJourneyArrival}/{whole.HasJourneyArrival} position={half.ArrivalPosition}/{whole.ArrivalPosition}");
        var anchored=half.ArrivalPosition;var oldCount=half.Meter.Spawned;
        half.World.Hero.Pos+=new Vector2(135,78);
        Wait(half,36);
        bool found=false;foreach(var e in half.World.Enemies)
            if(e.Id>oldCount && e.Pos.DistanceTo(anchored)<170f)found=true;
        Check(found && !half.HasJourneyArrival,"announced ordinary entry did not land at world marker");

        var spring=Start(11);var j=spring.Journey!;var h=spring.World.Hero;var site=Find(j,JourneySiteKind.Spring);
        Check(!spring.TryJourneyInteract(),"remote spring");h.Pos=new Vector2(site.X,site.Y);
        Check(!spring.TryJourneyInteract()&&!j.IsClaimed(site),"wasted at full HP");
        h.Hp-=45;float before=h.Hp;Check(spring.TryJourneyInteract() && h.Hp>before && j.IsClaimed(site),"spring heal");
        before=h.Hp;Check(!spring.TryJourneyInteract()&&h.Hp==before,"repeat reward");
        var memory=Start(21);var lore=Find(memory.Journey!,JourneySiteKind.Memory);
        memory.World.Hero.Pos=new(lore.X,lore.Y);Check(memory.TryJourneyInteract() && memory.World.XpOrbs.Count>0,"memory generated no real pickup");
        Wait(memory,2);Check(memory.World.Hero.Xp>0,"scroll XP was cosmetic");

        var beacon=Start(31);var cairn=Find(beacon.Journey!,JourneySiteKind.Beacon);
        beacon.World.Hero.Pos=new(cairn.X,cairn.Y);int entered=beacon.Meter.Spawned;
        Check(beacon.TryJourneyInteract() && beacon.HasJourneyArrival && !beacon.IsJourneyBossArrival,"beacon flight");
        var seam=beacon.ArrivalPosition;Wait(beacon,67);EnemyState? champ=null;
        foreach(var e in beacon.World.Enemies)if(e.Kind==EnemyKind.Brute && e.Id>entered)champ=e;
        Check(beacon.Meter.Spawned==entered+4 && champ!=null && champ.Pos.DistanceTo(seam)<110,"beacon failed to produce real elite");
        // Status damage uses the ordinary KillEnemy path (includes provenance, XP, death and meter).
        champ!.Hp=.01f;champ.BurnTimer=1f;champ.BurnTickTimer=0;Wait(beacon,2);
        bool reward=false;foreach(var o in beacon.World.XpOrbs)if(o.Value==40)reward=true;
        Check(reward || beacon.World.Hero.Xp>=40 || beacon.World.Hero.Level>1,"beacon did not reward actual real kill");

        var early=Start(51);j=early.Journey!;
        for(int i=0;i<InkJourney.EarlyTicks;i++)j.AdvanceClock();
        early.World.KillCount=InkJourney.EarlyKills-1;Wait(early,1);Check(early.JourneyGate==null,"gate unlocked on time alone");
        early.World.KillCount++;Wait(early,16);Check(early.JourneyGate.HasValue&&!j.BossBegun,"optional gate auto-summoned");
        early.World.Hero.Pos=early.JourneyGate!.Value;
        Check(early.TryJourneyInteract()&&!early.TryJourneyInteract(),"gate interaction not one shot");
        Wait(early,1);
        Check(j.WasEarly && early.HasJourneyArrival && early.IsJourneyBossArrival && !early.World.BossSpawned,"no early windup");
        seam=early.ArrivalPosition;early.World.Hero.Pos+=new Vector2(135,62);Wait(early,120);
        Check(early.World.ActiveBoss is {} boss && boss.Pos.DistanceTo(seam)<8f && early.World.BossSpawned,"early boss mismatch");
        var forced=Start(41);j=forced.Journey!;
        for(int i=0;i<InkJourney.FinaleTicks;i++)j.AdvanceClock();
        Wait(forced,1);Check(!j.WasEarly && j.BossBegun && forced.World.KillCount==0 && forced.IsJourneyBossArrival,"forced stage");
        // The clock jump deliberately leaves real opening enemies. A paid kill
        // near the hero may earn a draft that legitimately pauses the warning.
        int warningAt=j.Ticks, bornAt=-1, drafts=0;
        void AdvanceForced(int liveTicks)
        {
            int target=j.Ticks+liveTicks;
            for(int attempt=0;attempt<liveTicks+16 && j.Ticks<target;attempt++)
            {
                Check(!forced.World.GameOver && !forced.World.Victory,"forced fixture settled before its gate");
                if(forced.World.ManualOpen)
                {
                    int before=j.Ticks;
                    float progress=forced.ArrivalProgress;
                    var body=forced.World.ActiveBoss;
                    Wait(forced,3);
                    Check(j.Ticks==before && forced.ArrivalProgress==progress && forced.World.ActiveBoss==body,
                        "earned draft advanced the forced warning");
                    Check(forced.GrowthPending>0 && forced.GrowthOffer!=null && forced.SkipGrowth(),"forced fixture has no legal draft");
                    drafts++;
                    if(forced.GrowthPending==0) forced.World.ManualOpen=false; // ordinary book close after resolving the offer
                    continue;
                }
                Wait(forced,1);
                if(forced.World.ActiveBoss!=null && bornAt<0) bornAt=j.Ticks-warningAt;
            }
            Check(j.Ticks==target,"forced fixture did not advance bounded live ticks");
        }
        AdvanceForced(122);
        Check(forced.World.ActiveBoss!=null && bornAt is >= 120 and <= 125 && !forced.HasJourneyArrival,"forced boss missing or warning changed");
        var count=forced.Meter.Spawned;AdvanceForced(10);Check(forced.Meter.Spawned==count,"duplicate final boss");
        GD.Print($"INK FORCED BOSS PASS warning={bornAt} checked=122 repeat=10 earnedPauses={drafts}");
        var ledger=Start(82);ledger.Invincible=true;
        for(int i=0;i<16*60;i++) { if(ledger.World.ManualOpen) { while(ledger.GrowthPending>0)ledger.SkipGrowth(); ledger.World.ManualOpen=false; } ledger.Step(1f/60f,default); }  foreach(var window in ledger.JourneyWindows) Check(window.OtherRemoved==0,"unexplained enemy loss");
        Check(ledger.JourneyWindows.Count>=1,"window not observed");
        // A right-angle sidestep clears a lane; the ring has a real safe hole.
        var ray=new JourneyStrike{Center=Vector2.Zero,Axis=Vector2.Right,Length=18,Width=4};
        Check(ray.Contains(new Vector2(17,3))&&!ray.Contains(new Vector2(17,5))&&!ray.Contains(new Vector2(21,0)),"rendered lane contract");
        ray.Shape=JourneyStrikeShape.Ring;
        Check(!ray.Contains(Vector2.Zero)&&ray.Contains(new Vector2(9,0))&&!ray.Contains(new Vector2(20,0)),"annulus safe center");
        // Fresh run, fixed threat tick. Pause/low-FX cannot turn a true near hit into a miss.
        var ward=Start(53);
        ward.AutoSlash=false;ward.Assist=false;ward.World.Enemies.Clear();
        ward.Journey!.AdvanceClock();
        for(int i=1;i<20*60;i++)ward.Journey.AdvanceClock();
        Wait(ward,1);Check(ward.JourneyDanger.Count==1,"missing ambient telegraph");
        var danger=ward.JourneyDanger[0];
        Check(danger.Contains(ward.World.Hero.Pos),"first shot does not target actual footprint");
        Vector2 beforeShot=ward.World.Hero.Pos;
        Wait(ward,danger.Impact-ward.Journey.Ticks-1);
        float untouched=ward.World.Hero.Hp;Check(untouched==ward.World.Hero.MaxHp,"premature ambient hurt");
        ward.World.LowVfx=true;Wait(ward,1);Check(ward.World.Hero.Hp<untouched && ward.JourneyLaneHits==1,"ambient damage ignored at impact");
        Check(danger.ImpactVisible && danger.WarningProgress(ward.Journey.Ticks)==1f,"damage occurred without visual impact");
        var frozen=Start(53);frozen.AutoSlash=frozen.Assist=false;frozen.World.Enemies.Clear();
        for(int i=0;i<20*60;i++)frozen.Journey!.AdvanceClock();
        Wait(frozen,1);var frozenLane=frozen.JourneyDanger[0];
        Wait(frozen,frozenLane.Impact-frozen.Journey!.Ticks-1);
        frozen.World.HitstopTimer=.075f;
        Wait(frozen,3);
        Check(frozen.Journey!.Ticks>=frozenLane.Impact && !frozenLane.ImpactVisible
            && frozenLane.WarningProgress(frozen.Journey!.Ticks)<1f && frozen.World.Hero.Hp==frozen.World.Hero.MaxHp,
            "warning completed before hitstop resolved its live damage");
        Wait(frozen,5);
        Check(frozenLane.ImpactVisible && frozen.World.Hero.Hp<frozen.World.Hero.MaxHp,
            "stalled strike failed to show and land after hitstop");
        var avoid=Start(53);avoid.AutoSlash=avoid.Assist=false;avoid.World.Enemies.Clear();
        for(int i=0;i<20*60;i++)avoid.Journey!.AdvanceClock();
        Wait(avoid,1);var lane=avoid.JourneyDanger[0];
        avoid.World.Hero.Pos=lane.Center+lane.Axis.Orthogonal()*(lane.Width+32);
        Wait(avoid,86);Check(avoid.World.Hero.Hp==avoid.World.Hero.MaxHp && avoid.JourneyLaneHits==0,"escaped lane dealt damage");

        var duel=Start(91);
        duel.World.Enemies.Clear();duel.AutoSlash=duel.Assist=false;duel.World.Hero.InvulnTimer=100;
        for(int i=0;i<InkJourney.FinaleTicks;i++)duel.Journey!.AdvanceClock();
        Wait(duel,121);var chief=duel.World.ActiveBoss!;Check(chief!=null,"missing encounter");
        duel.World.Hero.DamageMult=240; // artificial overkill to prove both cutoffs; NOT a balance run
        int cutsBankedBeforeImpact=0, credited=0,lastPaidOpportunity=-1;
        bool sawCommittedPose=false,sawPaidOpening=false,sawConsumedOpening=false;
        int patternsSeen=0;
        int floorCount=0;bool sawFirst=false,sawSecond=false;int activeWard=0;
        for(int i=0;i<2000 && !duel.World.Victory;i++)
        {
            if(duel.World.ManualOpen) { while(duel.GrowthPending>0)duel.SkipGrowth();duel.World.ManualOpen=false; }
            var h0=duel.World.Hero;
            if(duel.WardActive)
            {
                if(chief!.SealLoad>.45f && chief.SealAim.LengthSquared()>.95f)sawCommittedPose=true;
                if(duel.WardExposed)sawPaidOpening=true;
                if(duel.WardTell.StartsWith("金隙已用",StringComparison.Ordinal))sawConsumedOpening=true;
                if(duel.WardTell.StartsWith("穿门",StringComparison.Ordinal))patternsSeen|=1;
                if(duel.WardTell.StartsWith("回刃",StringComparison.Ordinal))patternsSeen|=2;
                if(duel.WardTell.StartsWith("落印",StringComparison.Ordinal))patternsSeen|=4;
                if(!sawSecond && duel.WardOpportunities==0) cutsBankedBeforeImpact=Math.Max(cutsBankedBeforeImpact,duel.WardCuts);
                activeWard++;h0.Pos=chief!.Pos+duel.WardFacing.Orthogonal()*90;
                if(Math.Abs(chief.Hp-chief.MaxHp*.70f)<1)sawFirst=true;
                if(Math.Abs(chief.Hp-chief.MaxHp*.32f)<1)sawSecond=true;
            }
            else h0.Pos=chief!.Pos+Vector2.Left*87;
            var aim=(chief.Pos-h0.Pos).Normalized();
            duel.Step(1f/60f,new InputFrame {LightPressed=true,LightHeld=true,AimDir=aim});
            if(duel.WardPunishes!=credited) {
                Check(duel.WardPunishes==credited+1 && duel.WardOpportunities>lastPaidOpportunity &&
                    !duel.WardExposed, "one live strike paid multiple seal cuts or left the gold opening visible");
                credited++;lastPaidOpportunity=duel.WardOpportunities;
            }
        }
        Check(cutsBankedBeforeImpact==0,$"prepaid {cutsBankedBeforeImpact} openings by hitting a winding guard");
        Check(credited>=3 && sawCommittedPose && sawPaidOpening && sawConsumedOpening && patternsSeen==7,
            $"missing authored exchange: paid={credited} pose={sawCommittedPose} open={sawPaidOpening}/{sawConsumedOpening} patterns={patternsSeen}");
        CheckCounterAndRetreat();
        if(sawFirst)floorCount++;if(sawSecond)floorCount++;
        Check(duel.World.Victory && floorCount==2 && duel.WardInterrupts>0 && duel.WardOpportunities>=4 && activeWard>=426,
            $"overkill skipped recovery path floors={floorCount} victory={duel.World.Victory} cuts={duel.WardInterrupts} ticks={activeWard}");
        var parade=Start(197);parade.AutoSlash=parade.Assist=false;parade.World.Hero.InvulnTimer=120;
        // Artificial clock jump into a late crest. Observe ACTUAL actors arriving on
        // different ticks. A warning count or particle count does not satisfy this gate.
        var jj=parade.Journey!;for(int i=0;i<(96*12+49)*60;i++)jj.AdvanceClock();
        int framesWithNew=0,lastBorn=parade.Meter.Spawned,peakPending=0;
        EnemyState? testedGuard=null;Vector2 shieldFace=default;
        for(int i=0;i<240;i++)
        {
            parade.Step(1f/60f,default);
            if(parade.Meter.Spawned>lastBorn)framesWithNew++;
            lastBorn=parade.Meter.Spawned;peakPending=Math.Max(peakPending,parade.JourneyMarch.Count);
            foreach(var e in parade.World.Enemies)
                if(parade.TryJourneyGuard(e,out var f)){testedGuard=e;shieldFace=f;break;}
            if(testedGuard!=null&&framesWithNew>=4)break;
        }
        Check(framesWithNew>=4 && peakPending>3 && testedGuard!=null,"lanes did not actually stagger or produce a captain");
        var captain=testedGuard!;var oldHero=parade.World.Hero.Pos;
        parade.World.Hero.Pos=captain.Pos+shieldFace*290;
        Check(parade.TryJourneyGuard(captain,out _),"captain did not face approach");
        parade.World.Hero.Pos=captain.Pos-shieldFace*290;Check(!parade.TryJourneyGuard(captain,out _),"captain protected its flank");
        parade.World.Hero.Pos=captain.Pos+shieldFace*140;Check(!parade.TryJourneyGuard(captain,out _),"captain immune at close range");
        parade.World.Hero.Pos=oldHero;
        GD.Print("INK JOURNEY SMOKE PASS fixedClock=30/60 paused+hitstop=ok entry=anchored sites=3 early=time+kills+interact forced=26mFixture windows=balanced geometry=lowFX+dodge doubleWard=noPrepay+oneReplyPerOpening+perfectZ+threeStrokeRetreat vanguard=staggered+counterable");
    }
}
