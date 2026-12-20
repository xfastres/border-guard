using System;
using System.Linq;
using Godot;

namespace LingguanInk;

// Paid dodge from the regular damage dispatch, not an injected CounterTrace token.
internal static class V12SwordCounterCueChecks
{
    private const double Dt=1d/60;
    private static void Need(bool ok,string why)
    { if(!ok)throw new InvalidOperationException("V12 COUNTER CUE: "+why); }

    private static (string cue,float window,int casts) Play(bool deployed,bool low)
    {
        var sim=new CombatSimulation();
        var run=V12Run.Begin(sim,97,SwordSchool.ReturnEdge,null);
        var hero=sim.World.Hero;var origin=hero.Pos;
        sim.World.LowVfx=low;
        if(deployed)
        {
            sim.V12SwordTick((float)Dt,new(origin+Vector2.Right*720,FirePressed:true));
            for(int i=0;i<65;i++)sim.V12SwordTick((float)Dt,default);
        }
        Need(sim.V12Swords.Ready==(deployed?0:1),"wrong rack setup");
        var slamAt=origin+Vector2.Right*100;
        sim.World.Enemies.Add(new EnemyState{Id=1901,Kind=EnemyKind.Brute,Pos=slamAt,Radius=35,
            Hp=280,MaxHp=280,TelegraphTarget=slamAt,TelegraphTimer=.006f,TelegraphDuration=.68f});
        var aim=origin+Vector2.Left*400;
        run.Step(Dt,new InputFrame{AimWorld=aim,Move=Vector2.Left,
            SwordCommands=new[]{new V12SwordCommand(ActionSlot.Dash,aim,Vector2.Left)}});
        var trace=sim.World.Counter;
        Need(hero.Hp==hero.MaxHp && trace.Earned==1,"real slam failed to earn exactly one dodge credit");
        var cue=sim.World.Callouts.Single(x=>x.Text.StartsWith("看破",StringComparison.Ordinal)).Text;
        float window=trace.ReadyUntil-sim.World.ElapsedTime;
        // The positive cue should continue to predict an accepted launch and a real Z.
        run.Step(Dt,new InputFrame{AimWorld=aim,SwordCommands=new[]{new V12SwordCommand(ActionSlot.Light,aim)}});
        GD.Print($"V12 COUNTER CUE low={low} empty={deployed} window={window:F3}s Z={trace.Casts} cue={cue}");
        return(cue,window,trace.Casts);
    }

    internal static void Run()
    {
        var normal=Play(false,false);var empty=Play(true,false);
        var reduced=Play(false,true);var emptyReduced=Play(true,true);
        Need(normal==reduced&&empty==emptyReduced && Math.Abs(normal.window-.62f)<.0001f &&
            Math.Abs(empty.window-.62f)<.0001f && normal.casts==1 && empty.casts==0,
            "cue repair changed the perfect window, real blade requirement, or FX parity");
        Need(normal.cue=="看破 · 普攻反击"&&empty.cue=="看破 · 空匣，留一剑反击",
            "empty rack promised the docked-sword action instead of teaching reserve");
    }
}
