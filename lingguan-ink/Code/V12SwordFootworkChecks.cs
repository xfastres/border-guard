using System;
using Godot;

namespace LingguanInk;

internal static class V12SwordFootworkChecks
{
    private const double Dt=1d/60;
    // Same first wave, not an arena dummy: identical seed, pointer and recall tick.
    // Compare one 26-step sideways movement with staying in place.
    private static (int initial,int cuts,int main,bool seen,int others) Opening(int strafe,bool low)
    {
        const double dt=1d/60;const int seed=97,angle=90,delay=35,stepCount=26;
        var s=new CombatSimulation();var r=V12Run.Begin(s,seed,SwordSchool.ReturnEdge,null);
        s.World.LowVfx=low;
        EnemyState? first=null;
        for(int tick=0;tick<600;tick++){
            r.Step(dt,default);
            foreach(var e in s.World.Enemies)
                if(!e.Dead && e.Pos.DistanceTo(s.World.Hero.Pos)<325 && (first==null||e.Id<first.Id))first=e;
            if(first!=null)break;
        }
        if(first==null)return (-1,0,0,false,0);
        var h=s.World.Hero;
        Vector2 bearing=h.Pos.DirectionTo(first.Pos), side=bearing.Orthogonal();
        var point=h.Pos+bearing*510f+side*angle;
        int initial=0,cuts=0,others=0,main=0;bool seen=false;
        s.V12SwordPaid+=(id,slot,e,contact,automatic)=>{
            if(slot==ActionSlot.Light)initial++;
            if(slot!=ActionSlot.Heavy)return;
            if(s.World.Hero.ActiveSwing?.IsSwordCatch??false){others++;return;}
            cuts++;if(e.Id==first.Id)main++;
        };
        r.Step(dt,new InputFrame{AimWorld=point,LightPressed=true});
        for(int i=0;i<delay;i++){
            r.Step(dt,new InputFrame{Move=i<stepCount?strafe*side:Vector2.Zero,AimWorld=point});
            if(V12SwordLane.TryRead(s,out var lane)&&lane.Crossing==first.Id)seen=true;
        }
        r.Step(dt,new InputFrame{AimWorld=point,HeavyPressed=true});
        for(int i=0;i<45&&s.V12Swords.Catches==0;i++)r.Step(dt,default);
        return(initial,cuts,main,seen,others);
    }
    internal static void Run()
    {
        var poseState=new HeroState();
        poseState.FacingAngle=Mathf.Pi/2-.001f;
        var before=ActorPoses.Hero(poseState,SwordSchool.ReturnEdge);
        poseState.FacingAngle=Mathf.Pi/2+.001f;
        var after=ActorPoses.Hero(poseState,SwordSchool.ReturnEdge);
        float jump=before.FreeHand.DistanceTo(after.FreeHand);
        GD.Print($"V12 HERO TURN | free-hand jump {jump:F3}px");
        if(jump>.25f)throw new InvalidOperationException("free hand teleports across the hero at a vertical heading");
        var a=Opening(0,false);var b=Opening(-1,false);
        if(a.initial!=0||b.initial!=0||a.main!=0||b.main!=1||!b.seen||
            Opening(0,true)!=a || Opening(-1,true)!=b)
            throw new InvalidOperationException($"seed 97 first front: still={a}; cross={b}");
        GD.Print($"V12 OPENING FOOTWORK | first wave seed 97 stationary={a}, strafe={b}; same in reduced FX");
        LaneStress();
        var solid=CatchWeight(true,false);var reduced=CatchWeight(true,true);var air=CatchWeight(false,false);
        GD.Print($"V12 CATCH WEIGHT | real hit {solid}, reduced {reduced}, air {air}");
        if(solid.pause<.025f||solid!=reduced||solid.damage!=32||air.damage!=0||air.pause!=0)
            throw new InvalidOperationException("close paid catch lacks bounded contact pause or applies it to air");
        var s=new CombatSimulation();
        var run=V12Run.BeginPractice(s,97,SwordSchool.ReturnEdge);
        s.World.Enemies.Clear();
        Vector2 blade=s.World.Hero.Pos+Vector2.Right*360;
        run.Step(Dt,new InputFrame{LightPressed=true,AimWorld=blade});
        for(int i=0;i<30;i++)run.Step(Dt,new InputFrame{AimDir=Vector2.Left});
        run.Step(Dt,new InputFrame{AimDir=Vector2.Left,AimWorld=Vector2.Left*200,HeavyPressed=true});
        var h=s.World.Hero;
        float error=Math.Abs(Mathf.AngleDifference(h.FacingAngle,h.Pos.AngleToPoint(s.V12Swords.Blades[0].Pos)));
        GD.Print($"V12 RECALL DRAW | facing error {Mathf.RadToDeg(error):F1} degrees");
        if(s.V12Swords.Returning!=1 || error>.02f)
            throw new InvalidOperationException("recall gesture faces away from the actual arriving sword");
    }
    private static (float damage,float pause) CatchWeight(bool inArc,bool low)
    {
        var sim=new CombatSimulation();var r=V12Run.BeginPractice(sim,97,SwordSchool.ReturnEdge);
        var w=sim.World;w.Enemies.Clear();w.LowVfx=low;w.Hero.CritChance=0;
        var foe=new EnemyState{Id=7,Kind=EnemyKind.Wisp,Pos=w.Hero.Pos+new Vector2(inArc?48:-115,39),Hp=200,MaxHp=200,Radius=10};
        w.Enemies.Add(foe);
        r.Step(Dt,new InputFrame{LightPressed=true,AimWorld=w.Hero.Pos+Vector2.Right*280});
        for(int i=0;i<25;i++)r.Step(Dt,default);
        r.Step(Dt,new InputFrame{HeavyPressed=true});
        for(int i=0;i<36 && sim.V12Swords.Catches==0;i++)r.Step(Dt,default);
        return(200-foe.Hp,w.HitstopTimer);
    }
    private static void LaneStress()
    {
        var sim=new CombatSimulation();var run=V12Run.BeginPractice(sim,97,SwordSchool.ReturnEdge);
        var w=sim.World;w.Enemies.Clear();Vector2 hand=w.Hero.Pos;
        run.Step(Dt,new InputFrame{LightPressed=true,AimWorld=hand+Vector2.Right*500});
        for(int i=0;i<40;i++)run.Step(Dt,default);
        if(!V12SwordLane.TryRead(sim,out var idle) || idle.Crossing>=0 || idle.Phase!=V12BladePhase.Hover)
            throw new InvalidOperationException("empty recall lane or phase is misleading");
        const int bodies=72;
        for(int i=0;i<bodies;i++)w.Enemies.Add(new EnemyState{Id=100+i,Kind=EnemyKind.Wisp,
            Pos=hand+new Vector2(480-i*4,100),Radius=10,MaxHp=100,Hp=100});
        // After control is given to the player, the nearest actual surface wins;
        // the enemy centre need not be inside a painted line. The grazing outside one does not.
        w.Enemies[0].Pos=hand+new Vector2(320,20.025f);
        w.Enemies[1].Pos=hand+new Vector2(290,19.975f);
        var b=sim.V12Swords.Blades[0];
        if(!V12SwordLane.TryRead(sim,out var lane)||lane.Crossing!=101)throw new InvalidOperationException("return guide grazes wrong body");
        for(int i=0;i<32;i++)V12SwordLane.TryRead(sim,out _);
        var start=System.Diagnostics.Stopwatch.GetTimestamp();
        long allocated=GC.GetAllocatedBytesForCurrentThread();int sum=0;
        for(int i=0;i<10000;i++)if(V12SwordLane.TryRead(sim,out lane))sum+=lane.Crossing;
        long bytes=GC.GetAllocatedBytesForCurrentThread()-allocated;
        var time=System.Diagnostics.Stopwatch.GetElapsedTime(start);
        if(sum!=1010000||bytes!=0||w.Enemies[1].Hp!=100||b.Paid.Count!=0||sim.V12Swords.Catches!=0)
            throw new InvalidOperationException($"lane query mutated state or allocated {bytes} bytes");
        // The guide does not represent a catch if there is nothing deployed, nor paint
        // a second target selection system over autonomous play.
        sim.V12SwordSafePoint();
        if(V12SwordLane.TryRead(sim,out _))throw new InvalidOperationException("phantom recall lane after reset");
        sim.V12SwordTick(1f/60,default,new V12SwordIntent(ActionSlot.Light,hand+Vector2.Right*510));
        for(int i=0;i<40;i++)sim.V12SwordTick(1f/60,default);
        if(V12SwordLane.TryRead(sim,out _))throw new InvalidOperationException("auto fire displays manual guide");
        GD.Print($"V12 LANE CPU | {bodies} enemies x 10000 reads, {time.TotalMilliseconds:F1} ms total, {bytes} managed bytes; not rendered FPS");
    }
}
