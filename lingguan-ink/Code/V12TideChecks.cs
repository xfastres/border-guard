using System;
using System.Linq;
using Godot;

namespace LingguanInk;

// Test seam only: exercises the same damage/kill accounting as a landed sword.
public sealed partial class CombatSimulation
{
    internal void V12TideWitnessShots()=>UpdateEnemyShots(1f/60f);
    internal void V12TideWitnessHit(EnemyState e, float power) =>
        DamageEnemy(e, power, Vector2.Zero, 0, Array.Empty<SwordSchool>(), false, false, HitSource.Light);
}

internal static class V12TideChecks
{
    static void Require(bool test,string why) { if(!test) throw new InvalidOperationException("V12 TIDE: " + why); }
    static void Frame(CombatSimulation s)
    {
        s.V12TideBeforeStep();
        s.V12TideAfterStep();
    }
    static void FellAll(CombatSimulation s)
    {
        foreach(var e in s.World.Enemies.ToArray()) if(!e.Dead) s.V12TideWitnessHit(e,999999);
        s.World.Enemies.RemoveAll(e=>e.Dead);
    }
    internal static void Run()
    {
        var s=new CombatSimulation(); s.V12TideBegin(97);
        Frame(s);
        Require(s.World.Enemies.Count==0 && s.V12TidePending>0 && !s.V12TideSafe,"unlanded gate counted as an empty field");
        Require(!s.V12TideAdvance(true),"combat admitted premature challenge");
        while(!s.V12TideSafe && s.V12TideWaveTicks<15000)
        { s.V12TideBeforeStep(); FellAll(s); s.V12TideAfterStep(); }
        Require(s.V12TideSafe && s.V12TideWaveKills==s.V12TideBudget && s.V12TideBudget>12,"ordinary full annihilation");
        Require(!s.V12TideCanChallenge && !s.V12TideAdvance(true),"first break offered an unearned challenge");
        int k=s.World.KillCount; var cp=s.V12TideCapture();
        for(int n=0;n<95;n++)Frame(s);
        Require(k==s.World.KillCount && cp==s.V12TideCapture(), "safe state is not repeatable");
        var restored=new CombatSimulation();
        bool rejected=false;
        try{ restored.V12TideRestore(cp with {Born=0,Kills=0}); }catch(ArgumentException){rejected=true;}
        Require(rejected && !restored.V12TideActive,"implausible empty ordinary-wave receipt advanced run");
        restored.V12TideRestore(cp);
        Require(restored.V12TideSafe && restored.V12TideWave==s.V12TideWave,"safe checkpoint recovery");
        Require(s.V12TideAdvance() && restored.V12TideAdvance(),"resume refused next wave");
        for(int n=0;n<130;n++) {Frame(s); Frame(restored);}
        Require(s.World.Enemies.Select(e=>(e.Id,e.Kind,e.Pos,e.Speed,e.Hp)).SequenceEqual(restored.World.Enemies.Select(e=>(e.Id,e.Kind,e.Pos,e.Speed,e.Hp))),
            "restored next wave changed formation");
        var lost=new CombatSimulation(); lost.V12TideBegin(91);
        int historicalId=0;
        for(int n=0;n<12500;n++)
        {
            lost.V12TideBeforeStep();
            if(historicalId==0 && lost.World.Enemies.Count>0){historicalId=lost.World.Enemies[0].Id; lost.World.Enemies.RemoveAt(0);}
            FellAll(lost);lost.V12TideAfterStep();
        }
        Require(historicalId>0 && !lost.V12TideSafe && lost.V12TideWaveKills==lost.V12TideBudget-1,"missing enemy counted as killed");
        var beacon=new CombatSimulation();beacon.V12TideBegin(19,4);
        var signal=beacon.V12TideBeacon!.Value;
        Require(!beacon.V12TideInteract(),"distant signal activated");
        beacon.World.Hero.Pos=signal;
        Require(beacon.V12TideInteract() && !beacon.V12TideInteract(),"signal double spent or inactive");
        int signalGuard=600;while(beacon.V12TideObjectiveId==0 && --signalGuard>0)Frame(beacon);
        Require(signalGuard>0,"signal did not redirect the existing commander");
        var called=beacon.World.Enemies.Single(e=>e.Id==beacon.V12TideObjectiveId);
        Require(called.Pos.DistanceTo(signal)<160,"advertised standard gate and actual officer diverge");
        beacon.V12TideWitnessHit(called,999999);beacon.V12TideAfterStep();
        int boons=beacon.World.XpOrbs.Count(o=>o.Value==42);
        Frame(beacon);
        Require(boons==1 && beacon.World.XpOrbs.Count(o=>o.Value==42)==1,"beacon failed to grant exactly one real reward");
        var special=new CombatSimulation(); special.V12TideBegin(19,4);
        int limit=20000;
        while(special.V12TideObjectiveId==0 && --limit>0)
        {
            special.V12TideBeforeStep();
            foreach(var e in special.World.Enemies.ToArray())
                if(e.Id!=special.V12TideObjectiveId && special.V12TideObjectiveId==0 && !e.Dead)
                    special.V12TideWitnessHit(e,999999);
            special.World.Enemies.RemoveAll(e=>e.Dead);
            special.V12TideAfterStep();
        }
        Require(limit>0 && !special.V12TideSafe && special.V12TideObjectiveId!=0,"missing standard bearer");
        var leader=special.World.Enemies.Single(e=>e.Id==special.V12TideObjectiveId);
        special.World.EnemyShots.Add(new EnemyWaveShot{Duration=2});
        special.V12TideWitnessHit(leader,999999); special.V12TideAfterStep();
        Require(special.V12TideSafe && special.World.EnemyShots.Count==0 && special.V12TidePending==0,"objective or projectile quarantine");
        Require(special.V12TideAdvance(true) && special.V12TideWave==CombatSimulation.V12TideWaves,"qualified challenge did not begin");
        Frame(special);
        var earlyGeneral=special.V12TideMarch.Single(m=>m.General);
        var earlyEscort=special.V12TideMarch.Single(m=>m.Escort);
        Require(earlyGeneral.Gate.DistanceTo(earlyEscort.Gate)>120 &&
            earlyGeneral.Due-earlyGeneral.Start>=90 && earlyEscort.Due-earlyEscort.Start>=90,
            "early challenge did not warn both retinue fronts before either can deal damage");
        while(special.World.ActiveBoss==null && --limit>0)Frame(special);
        Require(special.World.ActiveBoss is not null && special.World.Enemies.Any(e=>!e.Dead && e.Kind!=EnemyKind.Boss),"boss arrived without a retinue");
        var b=special.World.ActiveBoss!;
        float carried=special.V12TideJudge(b,b.MaxHp+1000);
        Require(carried>b.Hp,"armor clamps or locks health");
        special.V12TideWitnessHit(b,b.MaxHp+1000); special.World.Victory=false; // root exclusively owns terminal promotion
        Require(special.V12TideAfterStep(),"terminal depends on pre-set global victory"); Frame(special);
        Require(special.V12TideSafe && special.World.ActiveBoss==null && special.V12TidePending==0 && special.World.EnemyShots.Count==0,"lethal opener left live danger");
        if (Array.IndexOf(OS.GetCmdlineUserArgs(),"--ink-tide-profile")>=0) V12TideR11Checks.Diagnostics();
        V12TideR11Checks.CheckFairRange();
        V12TideR11Checks.CheckGuard();
        V12TideR11Checks.CheckPass();
        V12TideR11Checks.CheckReentry();
        VerifyCrestRelay();
        VerifyTideTransitions();
        VerifyObjectiveLandmark();
        VerifyStatusProjection();
        VerifyQualifiedTides();
        VerifyCompactEntrance();
        GD.Print($"V12 TIDE PASS seed=97 complete={cp.ClearedWave} born={cp.Born} paid={cp.Kills} bossObjective={special.V12TideSafe}");
    }
    static void VerifyQualifiedTides()
    {
        var basic=new CombatSimulation();basic.V12TideBegin(97);
        var first=new CombatSimulation();first.V12TideBegin(97,region:1);
        for(int i=0;i<145;i++){Frame(basic);Frame(first);}
        Require(first.V12TideRegion==1 &&
            first.World.Enemies.Count(e=>e.Kind==EnemyKind.Charger)>basic.World.Enemies.Count(e=>e.Kind==EnemyKind.Charger) &&
            first.World.Enemies.Where(e=>e.Kind==EnemyKind.Wisp).Average(e=>e.Speed)
                >basic.World.Enemies.Where(e=>e.Kind==EnemyKind.Wisp).Average(e=>e.Speed),
            "qualified departure chose the same front and pursuer pressure");
        Require(new V12TidePlan(9,97,1).GapTicks(6)<new V12TidePlan(9,97).GapTicks(6) &&
            new V12TidePlan(14,97,V12TidePlan.MaxRegion).Capacity<=72, "qualified formations are not paced or bounded");
        while(!first.V12TideSafe && first.V12TideWaveTicks<15000)
        { first.V12TideBeforeStep(); FellAll(first); first.V12TideAfterStep(); }
        Require(first.V12TideSafe && first.V12TideWaveKills==first.V12TideBudget, "qualification weakened the all-dead rule");
        var safe=first.V12TideCapture();
        var resume=new CombatSimulation();
        bool rejected=false;
        try{resume.V12TideRestore(safe with {Region=V12TidePlan.MaxRegion+1});}catch(ArgumentException){rejected=true;}
        Require(rejected && !resume.V12TideActive, "out-of-bounds trial region was accepted");
        resume.V12TideRestore(safe);
        Require(first.V12TideAdvance() && resume.V12TideAdvance() && resume.V12TideRegion==1, "region lost during safety resume");
        for(int i=0;i<145;i++){Frame(first);Frame(resume);}
        Require(first.World.Enemies.Select(e=>(e.Id,e.Kind,e.Pos,e.Speed,e.Hp)).SequenceEqual(resume.World.Enemies.Select(e=>(e.Id,e.Kind,e.Pos,e.Speed,e.Hp))),
            "qualified region altered the next formation on restart");
    }

    static void VerifyCompactEntrance()
    {
        foreach(var half in new[]{new Vector2(360,180),new Vector2(360,112)})
        for(int seed=1;seed<=16;seed++)
        {
            var sim=new CombatSimulation{VisibleHalf=half};sim.V12TideBegin(seed,13);
            Frame(sim);
            Require(sim.V12TideMarch.Count>0 && sim.V12TideMarch.All(m=>
                Math.Abs(m.Gate.X)<=half.X && Math.Abs(m.Gate.Y)<=half.Y && m.Due-m.Start>=45),
                "compact viewport put a promised warning beyond the visible extent");
        }
    }

    static void VerifyObjectiveLandmark()
    {
        int measured=0, wrong=0;
        foreach(int region in new[]{0,1,3})
        foreach(int seed in Enumerable.Range(1,32))
        foreach(int wave in new[]{4,9,15})
        foreach(bool lure in wave==15?new[]{false}:new[]{false,true})
        {
            var s=new CombatSimulation();s.V12TideBegin(seed,wave,region);
            if(lure){s.World.Hero.Pos=s.V12TideBeacon!.Value;Require(s.V12TideInteract(),"fixture could not lure standard");}
            V12TideArrival head=default;
            for(int t=0;t<6000;t++)
            {
                s.V12TideBeforeStep();
                head=s.V12TideMarch.FirstOrDefault(e=>e.Standard || e.General);
                if(head.Standard||head.General)break; // check committed gate before the figure is born
                FellAll(s);
            }
            Require(head.Standard || head.General,"expected head of formation never promised");
            var cue=s.World.Callouts.FindLast(c=>c.Text.Contains("将至",StringComparison.Ordinal));
            Require(cue!=null,"formation head missing its announcement");
            ++measured;if(cue!.Pos!=head.Gate)++wrong;
        }
        Require(wrong==0,$"leader cue pointed at a different entrance ({wrong}/{measured} seeds/routes)");
    }

    static void VerifyStatusProjection()
    {
        var s=new CombatSimulation();s.V12TideBegin(97);
        var opening=s.V12TideStatus;
        var text=s.V12TideStatus;
        Require(ReferenceEquals(opening,text),"unchanged HUD status allocates a replacement every frame");
        while(s.World.Enemies.Count==0)Frame(s);
        var e=s.World.Enemies[0];
        s.V12TideWitnessHit(e,999999);
        Require(s.V12TideStatus.Contains("歼敌 1/48",StringComparison.Ordinal) && !ReferenceEquals(opening,s.V12TideStatus),
            "status did not reflect a real paid kill in that same update");
        s.V12TideBegin(97,4);
        var at=s.V12TideBeacon!.Value;
        s.World.Hero.Pos=at + Vector2.Right*128;
        Require(s.V12TideStatus.EndsWith("←",StringComparison.Ordinal),"beacon compass points the wrong way");
        s.World.Hero.Pos=at+Vector2.Left*128;
        Require(s.V12TideStatus.EndsWith("→",StringComparison.Ordinal),"beacon compass update was deferred");
        s.World.Hero.Pos=at;
        Require(s.V12TideStatus.EndsWith("F 鸣烽诱旗",StringComparison.Ordinal),"beacon reach prompt was delayed");
        Require(s.V12TideInteract() && !s.V12TideStatus.Contains("鸣烽诱旗",StringComparison.Ordinal),"stale prompt after activation");
    }

    static void VerifyCrestRelay()
    {
        foreach(int region in new[]{0,V12TidePlan.MaxRegion})
        {
            var s=new CombatSimulation{VisibleHalf=new(800,450)};s.V12TideBegin(97,11,region);
            var plan=new V12TidePlan(11,97,region);
            // Reach the crest through the director and real kill accounting, not field overrides.
            for(int group=0;group<=17;group++)
            {
                int wait=700;
                while(s.V12TidePending==0 && --wait>0)Frame(s);
                Require(wait>0,"crest fixture did not announce original formations");
                while(s.V12TidePending>0 && --wait>0)Frame(s);
                Require(wait>0,"crest fixture did not land original formations");
                if(group!=17)FellAll(s);
            }
            Frame(s);
            Require(s.V12TidePending==0,"a crowded front must not advance the crest");
            foreach(var e in s.World.Enemies.Skip(2).ToArray())s.V12TideWitnessHit(e,999999);
            var tails=s.World.Enemies.Where(e=>!e.Dead).ToArray();
            Require(tails.Length==2,"crest fixture did not retain two real enemies");
            tails[0].Pos=Vector2.Right*100; tails[1].Pos=Vector2.Right*900;
            Frame(s);
            Require(s.V12TidePending==0,"an offscreen tail must not start a crest relay");
            tails[1].Pos=Vector2.Left*100;
            Frame(s);
            Require(s.V12TideMarch.Count==plan.Order(18).Amount &&
                    s.V12TideMarch.All(x=>x.Due-x.Start>=45) && !s.V12TideSafe,
                "wave 11 crest cannot hand off to group 18 with the two visible tail enemies");
            for(int t=0;t<12000&&!s.V12TideSafe;t++)
            { s.V12TideBeforeStep(); FellAll(s); s.V12TideAfterStep(); }
            Require(s.V12TideSafe && s.V12TideCapture() is {Retreated:0} cp &&
                cp.Born==plan.Total && cp.Kills==plan.Total, "crest relay changed the all-dead receipt");
        }
        // Adjacent beats still breathe; the added cadence is local to the central crest.
        Require(!new V12TidePlan(11,97).CanRelay(15) &&
                !new V12TidePlan(11,97).CanRelay(19) &&
                !new V12TidePlan(11,97).CanRelay(27) &&
                !new V12TidePlan(8,97).CanRelay(18), "crest relay escaped the narrow wave-11 window");
        GD.Print("V12 CREST RELAY PASS | wave 11, both realms, capped preview and paid all-dead");
    }

    static void VerifyTideTransitions()
    {
        var s=new CombatSimulation{VisibleHalf=new(800,450)};s.V12TideBegin(97,8);
        for(int group=0;group<2;group++)
        {
            int wait=800;
            while(s.V12TidePending==0 && --wait>0)Frame(s);
            Require(wait>0,"late pressure fixture did not announce its pack");
            while(s.V12TidePending>0 && --wait>0)Frame(s);
            Require(wait>0 && s.World.Enemies.Count>=3,"late pressure fixture did not finish pack entry");
            if(group==0)FellAll(s);
        }
        Frame(s);
        Require(s.V12TidePending==0,"next pack announced while previous wave still crowded");
        foreach(var e in s.World.Enemies.Skip(2).ToArray())s.V12TideWitnessHit(e,999999);
        var tails=s.World.Enemies.Where(e=>!e.Dead).ToArray();
        Require(tails.Length==2,"fixture must retain two actual living enemies");
        tails[0].Pos=Vector2.Right*3000;tails[1].Pos=Vector2.Left*3000;
        Frame(s);
        Require(s.V12TidePending==0,"unseen remnants should not accelerate the next warning");
        tails[0].Pos=Vector2.Right*100;
        Frame(s);
        Require(s.V12TidePending==0,"one remaining foe is not yet visible");
        tails[1].Pos=Vector2.Left*100;
        Frame(s);
        Require(s.V12TidePending>0 && s.V12TideMarch.All(x=>x.Due-x.Start>=45),
            "visible late pack handoff missing or warning shorter than 45 ticks");
        Require(!s.V12TideSafe,"announced pack advanced the normal tide early");
        while(!s.V12TideSafe && s.V12TideWaveTicks<12000)
        { s.V12TideBeforeStep(); FellAll(s); s.V12TideAfterStep(); }
        Require(s.V12TideSafe && s.V12TideWaveKills==s.V12TideBudget &&
            s.V12TideCapture().Retreated==0,"relay must preserve the full ordinary kill receipt");

        var started=V12Run.Begin(new(),97,SwordSchool.Thunder,null);
        started.Sim.V12TideBegin(97,15);
        for(int i=0;i<180&&started.Sim.World.ActiveBoss==null;i++)started.Step(1d/60,default);
        var b=started.Sim.World.ActiveBoss ?? throw new InvalidOperationException("finale did not actually spawn");
        started.Sim.World.Hero.Pos=b.Pos+Vector2.Right*320;
        int wind=0;
        for(int i=1;i<=55;i++)
        {
            started.Step(1d/60,default);
            if(b.TelegraphTimer>0){wind=i;break;}
        }
        Require(wind is >=27 and <=45 && b.TelegraphDuration>=.62f && b.ChargeTimer<=0 &&
                started.Sim.World.EnemyShots.Count==0, "first live boss tell is late/missing or became an immediate unannounced hit");

        var distant=V12Run.Begin(new(),441,SwordSchool.Thunder,null);
        distant.Sim.V12TideBegin(441,15);
        for(int i=0;i<180&&distant.Sim.World.ActiveBoss==null;i++)distant.Step(1d/60,default);
        var f=distant.Sim.World.ActiveBoss ?? throw new InvalidOperationException("distant finale did not actually spawn");
        distant.Sim.World.Hero.Pos=f.Pos+Vector2.Right*1400;
        for(int i=0;i<85;i++)distant.Step(1d/60,default);
        Require(f.TelegraphTimer<=0&&f.ChargeTimer<=0&&distant.Sim.World.EnemyShots.Count==0,
            "boss began an impossible attack out of range");
    }

}
