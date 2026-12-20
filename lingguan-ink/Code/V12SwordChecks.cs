using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

// Focused fixed-step checks against actual CombatSimulation.DamageEnemy. No damage injections,
// profile, renderer or dropped assertions. Deliberately stationary training targets isolate trajectories.
internal static class V12SwordChecks
{
    private const float Dt=1f/60f;
    private static void Must(bool yes,string why) { if(!yes) throw new InvalidOperationException("V12 sword: "+why); }
    private static CombatSimulation Field(int capacity=1,bool low=false)
    {
        var s=new CombatSimulation(); s.Reset(); s.World.Enemies.Clear(); s.World.LowVfx=low;
        s.World.Rng=new Random(8831); s.World.Hero.CritChance=0; s.World.Hero.Intent=42;
        s.V12SwordReset(capacity); return s;
    }
    private static EnemyState Foe(CombatSimulation sim,int id,Vector2 p)
    {
        var e=new EnemyState{Id=id,Kind=EnemyKind.Wisp,Pos=p,Radius=10,Hp=1000,MaxHp=1000,AttackCooldown=99};
        sim.World.Enemies.Add(e);return e;
    }
    private static void Beat(CombatSimulation s,V12SwordInput input=default,V12SwordIntent? auto=null)
    {
        s.World.ElapsedTime+=Dt; s.V12SwordTick(Dt,input,auto);
    }
    private static void Wait(CombatSimulation s,int ticks,V12SwordInput input=default)
    {for(int i=0;i<ticks;i++) Beat(s,input);}
    private static void Fire(CombatSimulation s,Vector2 target,bool held=false)
    {Beat(s,new(target,FirePressed:true,FireHeld:held));}
    private static (float rear,float catchDamage,int events) ReturnCut(bool cross,bool low)
    {
        var s=Field(low:low); var to=new Vector2(240,0);
        var cut=Foe(s,1,new(120,70)); var catcher=Foe(s,2,new(56,145)); // outside moving return line
        var eventIds=new List<long>();
        s.V12SwordPaid=(id,slot,e,_,automatic)=>{Must(!automatic&&id>0,"incorrect paid contact attribution");eventIds.Add(id);};
        Fire(s,to); Wait(s,20); Must(cut.Hp==1000 && catcher.Hp==1000,"outgoing sword hit an off-line foe");
        Beat(s,new(to,RecallPressed:true));
        if(cross) s.World.Hero.Pos=new(0,140); // Move after issuing recall; the target is the live hand.
        Wait(s,25);
        Must(s.V12Swords.Ready==1&&s.V12Swords.Catches==1,"recall never caught");
        return (1000-cut.Hp,1000-catcher.Hp,eventIds.Count);
    }
    private static void Latch()
    {
        var s=Field(2); var a=new Vector2(240,20); var b=new Vector2(-220,80);
        Fire(s,a,true); Wait(s,15,new(b,FireHeld:true));
        Must(s.V12Swords.Ready==0&&s.V12Swords.FireLatched,"shoot-and-hold did not exhaust the finite magazine");
        var goal=s.V12Swords.Blades[1].Target;
        Wait(s,40,new(new(-220,-300),FireHeld:true)); Must(s.V12Swords.Blades[1].Target==goal,"moving mouse re-aimed an existing sword");
        Beat(s,new(a,FireHeld:true,RecallPressed:true));
        Wait(s,40,new(b,FireHeld:true)); Must(s.V12Swords.Ready==2&&s.V12Swords.LastActionId==3,"refilled sword refired during the same held press");
        Beat(s); Fire(s,b);Must(s.V12Swords.Ready==1&&s.V12Swords.LastActionId==4,"fresh press did not rearm");
        s.V12SwordSafePoint(); var serial=s.V12Swords.LastActionId;
        Wait(s,10,new(a,FireHeld:true)); Must(s.V12Swords.LastActionId==serial,"unconfirmed UI mouse hold leaked from break");
    }
    private static void FastTap()
    {
        var s=Field(2); var a=new Vector2(200,0);var b=new Vector2(-160,50);
        Fire(s,a); Beat(s); Fire(s,b); // A tap shortly before cadencing opens. The mouse then moves.
        Wait(s,12,new(new(0,-250)));
        Must(s.V12Swords.Ready==0&&s.V12Swords.Blades[1].Target==b,"tap during cadence vanished or follow-up stole its world point");
        s.V12SwordSafePoint(); Wait(s,12,new(new(0,-250),FireHeld:true));
        Must(s.V12Swords.Ready==2,"buffer survived safe boundary");
    }
    private static void Pins()
    {
        var s=Field(2); var p=Foe(s,10,new(90,0)); var farther=Foe(s,8,new(140,0));
        s.V12SwordWantsAnchor=slot=>slot==ActionSlot.Light;
        Fire(s,new(230,0)); Wait(s,13); Must(p.Hp<1000&&farther.Hp==1000&&s.V12Swords.Anchored==1,"first tangible contact must pin before a farther foe");
        s.V12SwordWantsAnchor=null; Fire(s,new(-140,55)); Wait(s,15);
        var pinned=s.V12Swords.Blades[0].Pos;
        Beat(s,new(new(0,-120),SteerPressed:true)); Wait(s,18);
        Must(s.V12Swords.Blades[0].Pos==pinned&&s.V12Swords.Blades[1].Target==new Vector2(0,-120),"E moved a pin or failed to retarget a roaming blade");
        Beat(s,new(new(99,70),RecallPressed:true,RecallHeld:true)); Wait(s,5,new(new(99,70),RecallHeld:true));Beat(s);
        Wait(s,20);Must(s.V12Swords.Ready==1&&s.V12Swords.Anchored==1,"tap recall moved pinned sword");
        Beat(s,new(new(40,40),RecallPressed:true,RecallHeld:true));Wait(s,17,new(new(40,40),RecallHeld:true));
        Must(s.V12Swords.Anchored==0&&s.V12Swords.Returning==1,"long recall did not retrieve the pinned blade at threshold");
        Wait(s,30);Must(s.V12Swords.Ready==2,"long recall failed to return both blades");
    }
    private static void ShortRecallAndBoundary()
    {
        var s=Field(2); var to=new Vector2(230,0);
        Fire(s,to); Wait(s,20); Must(s.V12Swords.Pin(0,to),"fixture pin unavailable");
        Fire(s,new(0,210)); Wait(s,20);
        var serial=s.V12Swords.LastActionId;
        // A physical down/up between physics steps: edge true, level already false.
        Beat(s,new(to,RecallPressed:true,RecallHeld:false));
        Must(s.V12Swords.Returning==1&&s.V12Swords.Anchored==1&&s.V12Swords.LastActionId==serial+1,
            "quick K must emit exactly one light recall on the same step");
        Wait(s,20);Must(s.V12Swords.Ready==1&&s.V12Swords.Anchored==1,"quick K advanced a long recall later");
        Beat(s,new(to,RecallPressed:true,RecallHeld:true));
        Wait(s,14,new(to,RecallHeld:true)); // 15 frames held < 0.28 seconds
        Beat(s);
        Must(s.V12Swords.Anchored==1&&s.V12Swords.LastActionId==serial+1,"subthreshold K hold recalled a pin");
        Beat(s,new(to,RecallPressed:true,RecallHeld:true));Wait(s,8,new(to,RecallHeld:true));
        s.V12SwordSafePoint();
        Must(s.V12Swords.Ready==2&&s.V12Swords.Roaming+s.V12Swords.Returning+s.V12Swords.Anchored==0&&
            s.V12Swords.LongRecallProgress==0,"safe boundary did not clear all flight/hold state");
        Beat(s,new(to,FirePressed:true,RecallHeld:true));Wait(s,30,new(to,RecallHeld:true));Beat(s);
        Must(s.V12Swords.Roaming==1&&s.V12Swords.Ready==1&&s.V12Swords.LastActionId==serial+2,
            "K held across safe boundary recalled a next-wave blade");
        // Switching the view to lab is non-destructive to source state.
        var actor=new InkActorRenderer();
        try
        {
            actor.V12BladeView=s.V12Swords;
            Must(actor.V12BladeInHand,"reserve no longer drawn while one real sword is docked");
            Fire(s,new(-200,0));Must(!actor.V12BladeInHand,"launched the last sword but still painted a blade in hand");
            actor.V12BladeView=null;Must(actor.V12BladeInHand,"legacy art changed without rack binding");
        }
        finally { actor.Free(); }
    }
    private static void BurstAndPriority()
    {
        var s=Field(); var a=new Vector2(180,0);var b=new Vector2(30,210);
        var accepted=new List<(ActionSlot slot,bool automatic,long serial)>();
        s.V12SwordAccepted=(slot,_,automatic,serial)=>accepted.Add((slot,automatic,serial));
        Beat(s,new(b,BurstPressed:true));Must(s.World.Hero.Intent==42&&accepted.Count==0,"empty Q invented a sword or stole intent");
        Beat(s,new(a,FirePressed:true),new(ActionSlot.Light,b)); Wait(s,20);
        Must(accepted.Count==1&&!accepted[0].automatic&&accepted[0].serial==1&&s.V12Swords.Blades[0].Target==a,"auto stole the manual action");
        var actual=s.V12Swords.Blades[0].Pos;
        Beat(s,new(b,BurstPressed:true));Must(s.World.Hero.Intent==6&&accepted[^1].slot==ActionSlot.Ultimate,"real deployed burst did not spend intent");
        Must(s.V12Swords.Blades[0].Previous==actual&&s.V12Swords.Blades[0].Phase==V12BladePhase.Outgoing,"Q fabricated a projectile instead of reusing the owned sword");
        Wait(s,28);Beat(s,new(a,SteerPressed:true));Must(s.V12Swords.Blades[0].Target==a,"burst destroyed post-Q command authority");
        for(int i=0;i<12;i++) Beat(s,default,new(ActionSlot.Heavy,b,true));
        Must(s.V12Swords.Returning==0,"passive guidance instantly erased a manual target");
        for(int i=0;i<48;i++) Beat(s,default,new(ActionSlot.Heavy,b,true));
        Must(s.V12Swords.Ready==1&&accepted[^1].automatic,"automatic recall uses same real inventory");
        Beat(s,default,new(ActionSlot.Light,b));Must(s.V12Swords.Ready==0&&accepted[^1].automatic,"automatic fire duplicated or failed to consume the sword");
        var last=s.V12Swords.LastActionId;
        s.V12SwordSafePoint(); Must(s.V12Swords.LastActionId==last&&s.V12Swords.Ready==1,"safe boundary reused an action ID or blade");
    }
    private static void Dodge()
    {
        var s=Field();
        Beat(s,new(new(220,0),Move:Vector2.Up,DashPressed:true));var h=s.World.Hero;
        Must(h.DashDir==Vector2.Up&&h.DashTimer>0&&h.InvulnTimer>0,"dash ignored movement or supplied no actual body motion/iframes");
        Must(s.World.Counter.Earned==0,"dash button awarded an unearned perfect counter");
        var last=s.V12Swords.LastActionId;Beat(s,new(new(80,0),Move:Vector2.Right,DashPressed:true));
        Must(s.V12Swords.LastActionId==last&&h.DashDir==Vector2.Up,"queued automatic or repeat dash bypassed cooldown");
    }
    private static void DistinctBufferedCommands()
    {
        var s=Field();
        var common=new Vector2(-160,0); var fire=new Vector2(220,0); var steer=new Vector2(0,240);
        var burst=new Vector2(0,-180);
        var casts=new List<(ActionSlot slot,Vector2 target)>();
        s.V12SwordAccepted=(slot,point,_,__)=>casts.Add((slot,point));
        Beat(s,new(common,FirePressed:true,SteerPressed:true,FireAim:fire,SteerAim:steer));
        Must(casts.Count==2&&casts[0]==(ActionSlot.Light,fire)&&casts[1]==(ActionSlot.Flying,steer)&&
            s.V12Swords.Blades[0].Target==steer,"queued J and E must preserve separate world positions");
        Beat(s,new(common,BurstPressed:true,BurstAim:burst));
        Must(casts[^1]==(ActionSlot.Ultimate,burst)&&s.World.Hero.Intent==6,
            "buffered Q did not use its captured target and real cost");
    }
    private static void RecallThroughHitstop()
    {
        var s=Field(); var target=new Vector2(210,0);
        Fire(s,target); Wait(s,20);
        Must(s.V12Swords.Pin(0,target),"fixture could not pin blade");
        Beat(s,new(target,RecallPressed:true,RecallHeld:true,RecallAim:target));
        Wait(s,13,new(target,RecallHeld:true)); // 14 unfrozen ticks.
        Beat(s,new(target,RecallHeldDuringHitstop:3*Dt)); // Just reached 17 ticks; sample was released inside hitstop.
        Wait(s,25);
        Must(s.V12Swords.Catches==1&&s.V12Swords.Ready==1,
            "long K released during hitstop reverted to a short recall or repeated");
        Fire(s,target); Wait(s,20); Must(s.V12Swords.Pin(0,target),"fixture could not re-pin blade");
        Beat(s,new(target,RecallPressed:true,RecallHeld:true,RecallAim:target)); Wait(s,9,new(target,RecallHeld:true));
        Beat(s,new(target,RecallHeldDuringHitstop:6*Dt)); // 16 ticks remain below long threshold.
        Wait(s,25);
        Must(s.V12Swords.Catches==1&&s.V12Swords.Anchored==1,
            "frozen held duration was double-counted or carried over from previous gesture");
    }
    private static void DashUsesActualRay()
    {
        var s=Field(); var start=s.World.Hero.Pos; var mouse=new Vector2(-220,0);
        Vector2 glyphRay=Vector2.Zero;
        s.V12SwordAccepted=(slot,point,_,__)=> { if (slot==ActionSlot.Dash) glyphRay=point-start; };
        Beat(s,new(mouse,DashPressed:true,DashAim:mouse,DashMove:Vector2.Right));
        Must(s.World.Hero.DashDir==Vector2.Right && glyphRay.X>0 && Math.Abs(glyphRay.Y)<.001f,
            "dash took the live cursor instead of captured move, or sent card glyphs backwards");
        s.V12SwordSafePoint();
        s.World.Hero.DashCooldown=s.World.Hero.DashTimer=0;
        Beat(s,new(mouse,Move:Vector2.Down,DashPressed:true,DashAim:mouse,DashMove:Vector2.Zero));
        Must(s.World.Hero.DashDir==Vector2.Left && glyphRay.X<0,
            "captured no-movement dash used a later movement sample instead of captured pointer");
    }
    private static void PinUsesFirstBodyEntry()
    {
        foreach(bool low in new[]{false,true})
        {
            var s=Field(low:low);
            s.V12SwordWantsAnchor=slot=>slot==ActionSlot.Light;
            var late=Foe(s,1,new(25,21)); late.Radius=13;
            var first=Foe(s,2,new(40,0)); first.Kind=EnemyKind.Brute; first.Radius=26;
            Fire(s,new(220,0));
            // The blade starts at (14,0), already inside the larger expanded body.
            // Center projection alone favors the small target even though its entry is later.
            Must(first.Hp<1000&&late.Hp==1000&&s.V12Swords.Blades[0].Phase==V12BladePhase.Anchored&&
                s.V12Swords.Blades[0].Pos.DistanceSquaredTo(new(14,0))<.0001f,
                "pin must stop at the first expanded body, not the nearest projected enemy center");

            s=Field(low:low);
            s.V12SwordWantsAnchor=slot=>slot==ActionSlot.Light;
            var highId=Foe(s,90,new(30,12));highId.Radius=5;
            var lowId=Foe(s,3,new(30,-12));lowId.Radius=5;
            Fire(s,new(220,0));
            // Equal entry t, reversed insertion order. Expanded radius=15, x contact=30-sqrt(225-144)=21.
            Must(lowId.Hp<1000&&highId.Hp==1000&&s.V12Swords.Blades[0].Pos.DistanceSquaredTo(new(21,0))<.0001f,
                "equal first entries must tie-break by enemy ID and pin at the boundary, not its center");
        }
    }
    private static void SwordFeedbackMatchesState()
    {
        var s=Field();var a=new Vector2(230,0);var q=new Vector2(0,-230);
        var initial=s.V12GetSwordFeedback();
        Must(initial.Hint==V12SwordHint.FirstShot&&initial.Burst==V12BurstStatus.NeedsDeployment&&
            !s.V12CanBurst&&initial.Intent==42&&initial.Cost==36&&!initial.GuideText.Contains("驻剑"),
            "initial guide must teach fire, not an unplayable pin, and explain Q at affordable intent");
        Fire(s,a); var deployed=s.V12GetSwordFeedback();
        Must(deployed.Hint==V12SwordHint.SteerOrRecall&&deployed.Burst==V12BurstStatus.Ready&&s.V12CanBurst&&
            deployed==s.V12GetSwordFeedback()&&s.V12Swords.LastActionId==1&&s.World.Hero.Intent==42,
            "reading the HUD changed weapon state or failed to show deployed abilities");
        // A tap never shows the hold-specific notice. Explicitly holding with an empty
        // rack does, and releasing must clear it before the manual reservation expires.
        Fire(s,a,true);
        Must(s.V12GetSwordFeedback().Hint==V12SwordHint.EmptyHeld&&s.V12Swords.LastActionId==1,
            "holding an empty rack failed to explain why manual fire and automatic guidance stop");
        Beat(s);
        Must(s.V12GetSwordFeedback().Hint==V12SwordHint.SteerOrRecall,
            "empty-hold notice outlived the real held input");
        Fire(s,a,true);
        s.World.Hero.Intent=23;
        var shortfall=s.V12GetSwordFeedback();
        Must(shortfall.Burst==V12BurstStatus.NeedsIntent&&shortfall.BurstSlotText=="23/36"&&!s.V12CanBurst,
            "deployed Q has a real, concrete low-resource reason, not a percentage");
        s.World.Hero.Intent=42;
        Beat(s,new(q,FireHeld:true,BurstPressed:true)); var cooling=s.V12GetSwordFeedback();
        Must(cooling.Burst==V12BurstStatus.Cooldown&&cooling.CooldownTenths>0&&!s.V12CanBurst&&s.World.Hero.Intent==6,
            "Q cooldown and cost no longer agree with the dispatcher");
        Beat(s,new(a,FireHeld:true,RecallPressed:true)); var returning=s.V12GetSwordFeedback();
        Must(returning.Hint==V12SwordHint.ReturningCatch&&returning.Burst==V12BurstStatus.Returning&&
            returning.GuideText.Contains("近敌")&&!s.V12CanBurst,
            "guide must show the catch slash while the blade can actually return");
        Wait(s,30,new(a,FireHeld:true));
        Must(s.V12Swords.Catches==1&&s.V12GetSwordFeedback().Hint==V12SwordHint.Rearm&&
            s.V12GetSwordFeedback().Burst==V12BurstStatus.NeedsDeployment,
            "refilled depleted hold must tell the player to release before firing");
        Wait(s,45);s.World.Hero.Intent=55;Fire(s,a);
        Must(s.V12Swords.Pin(0,new(95,0))&&s.V12GetSwordFeedback().Hint==V12SwordHint.Anchored&&
            s.V12GetSwordFeedback().GuideText.Contains("长按")&&s.V12CanBurst,
            "only a real anchored blade may suggest full recall, and pins count for Q");
        // Returning a second, loose sword does not hide the long-recall direction for a pin.
        s.V12Swords.SetCapacity(2); Wait(s,9); Fire(s,new(-220,0)); Wait(s,14);
        Beat(s,new(a,RecallPressed:true));
        Must(s.V12Swords.Returning==1&&s.V12Swords.Anchored==1&&s.V12GetSwordFeedback().Hint==V12SwordHint.Anchored,
            "short recall hid the long-recall instruction while a real pin remained");
        var pinned=s.V12GetSwordFeedback();
        s.World.LowVfx=true;
        Must(pinned==s.V12GetSwordFeedback(),"low FX altered the command hint or eligibility");
    }
    private static void OrderedAndContour()
    {
        var target=new Vector2(240,0);
        var fire=new V12SwordCommand(ActionSlot.Light,target);
        var burst=new V12SwordCommand(ActionSlot.Ultimate,new Vector2(330,29));
        var first=Field();
        Beat(first,new(target,Commands:[burst,fire],RecallHeldSeconds:0));
        Must(first.World.Hero.Intent==42 && first.V12Swords.LastActionId==1,"ordered Q before J spent without a blade");
        var second=Field();
        Beat(second,new(target,Commands:[fire,burst],RecallHeldSeconds:0));
        Must(second.World.Hero.Intent==6 && second.V12Swords.LastActionId==2,"ordered J before Q did not accept legal burst");
        var held=Field(2);
        Beat(held,new(target,FireHeld:true,Commands:[fire],RecallHeldSeconds:0));
        Wait(held,15,new(target,FireHeld:true,Commands:[],RecallHeldSeconds:0));
        Must(held.V12Swords.Ready==0 && held.V12Swords.LastActionId==2,"new real held input did not repeat before empty");
        Beat(held,new(target,FireHeld:true,Commands:[new(ActionSlot.Heavy,target,RecallAll:true)],RecallHeldSeconds:0));
        Wait(held,85,new(target,FireHeld:true,Commands:[],RecallHeldSeconds:0));
        Must(held.V12Swords.Ready==2 && held.V12Swords.LastActionId==3,"refill rearmed the same depressed button");

        foreach(bool low in new[]{false,true})
        {
            var s=new CombatSimulation();
            var run=V12Run.BeginPractice(s,97,SwordSchool.ReturnEdge);
            s.World.Enemies.Clear();
            s.World.LowVfx=low;
            s.World.Hero.CritChance=0;
            Vector2 origin=s.World.Hero.Pos;
            var inside=Foe(s,1,origin+Vector2.FromAngle(.64f)*79);
            var outside=Foe(s,2,origin+Vector2.FromAngle(.64f)*91);
            var wide=Foe(s,3,origin+Vector2.FromAngle(1.12f)*79);
            Vector2 aim=origin+Vector2.Right*359;
            run.Step(1d/60,new InputFrame{AimWorld=aim,LightPressed=true});
            for(int i=0;i<35;i++)run.Step(1d/60,default);
            run.Step(1d/60,new InputFrame{AimWorld=aim,HeavyPressed=true});
            for(int i=0;i<49 && s.V12Swords.Catches==0;i++)run.Step(1d/60,default);
            var h=s.World.Hero;
            var arc=h.ActiveSwing ?? throw new InvalidOperationException("V12 ordered: missing catch arc");
            var drawn=InkVfxRenderer.SwordCatchContour(arc);
            Must(s.V12Swords.Catches==1&&inside.Hp==968&&outside.Hp==1000&&wide.Hp==1000,"off-axis catch perimeter changed");
            Must(arc.IsSwordCatch&&arc.SwingSign==h.LastSwingSign&&drawn.Radius==86f&&
                Math.Abs((drawn.To-drawn.From)-2.18f)<.001f,"catch draw/pose disagrees with paid radius and fan");
            float prior=ActorPoses.Hero(h,SwordSchool.ReturnEdge).Blade;
            for(int i=0;i<18;i++)
            {
                run.Step(1d/60,default);
                float next=ActorPoses.Hero(h,SwordSchool.ReturnEdge).Blade;
                Must(Math.Abs(Mathf.AngleDifference(prior,next))<.95f,"catch recovery blade jumps back across its arc");
                prior=next;
            }
        }
        GD.Print("V12 ORDERED SWORD/CATCH PASS | Q/J order, held magazine, same contour and continuous catch in both FX modes");
    }

    public static string Run()
    {
        V12SwordFootworkChecks.Run();
        V12SwordReceiptChecks.Run();
        V12SwordCounterCueChecks.Run();
        OrderedAndContour();
        SwordFeedbackMatchesState();PinUsesFirstBodyEntry();DistinctBufferedCommands();RecallThroughHitstop();DashUsesActualRay();
        Latch();FastTap();Pins();ShortRecallAndBoundary();BurstAndPriority();Dodge();var straight=ReturnCut(false,false);var cross=ReturnCut(true,false);
        Must(straight.rear==0&&cross.rear>0,"same recall paid same targets after lateral footwork");
        Must(cross.catchDamage>0,"close catch slash never paid an off-trajectory foe");
        Must(ReturnCut(true,true)==cross,"low effects changed collision or paid events");
        return $"V12 SWORD PASS | 2-slot hold/refill=2 ready, no refire; 1 pin ignores E/tap, long retrieves; manual lease, shared auto resource, controlled Q; return straight/cross {straight.rear}/{cross.rear}; catch arc {cross.catchDamage}; low FX {cross.events} paid contacts identical";
    }
}
