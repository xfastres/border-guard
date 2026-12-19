using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

internal static class V12SessionChecks
{
    internal static void Run()
    {
        var clock = new V12SessionClock();
        Check(!clock.FinishWave() && !clock.Settle(false) && clock.Begin() && !clock.Begin(), "ready entry is one-shot");
        for (int i = 0; i < 600; i++) clock.FixedCombatTick();
        Check(clock.FinishWave() && !clock.FinishWave() && clock.CompletedWaves == 1, "wave credit is one-shot");
        Check(!clock.Settle(true) && !clock.Settle(false), "no withdrawal from safe phase");
        for (int i = 0; i < V12SessionClock.Hz * 40; i++) clock.FixedRestTick(true);
        Check(clock.RestTicks == V12SessionClock.RestDuration && !clock.Continue(true), "research freezes break clock");
        for (int i = 0; i < 137; i++) clock.FixedRestTick(false);
        var resumed = V12SessionClock.Restore(clock.CompletedWaves, clock.CombatTicks, clock.RestTicks);
        Check(resumed.CanSave && resumed.RestTicks == 1663 && resumed.CombatTicks == 600, "safe point restores remaining break");
        for (int i = 0; i < 1663; i++) resumed.FixedRestTick(false);
        Check(resumed.RestExpired && resumed.Continue(false) && !resumed.CanSave && !resumed.Continue(false), "expiry transition only once");
        Check(resumed.Settle(false) && resumed.CompletedWaves == 1 && !resumed.Settle(true), "defeat retains completed-wave count");
        Check(clock.Continue(false) && clock.Settle(true) && clock.CompletedWaves == 2, "victory credits final wave once");
        CheckInputPipeline();
    }

    private static void CheckInputPipeline()
    {
        const double dt = 1d/60;
        Vector2 left=new(270,0), right=new(0,-310);
        var sim=new CombatSimulation();
        var run=V12Run.Begin(sim,17,SwordSchool.ReturnEdge,null);
        var accepted=new List<(ActionSlot Slot,Vector2 Aim)>();
        sim.V12SwordAccepted += (slot,point,_,_)=>accepted.Add((slot,point));
        run.Step(dt/2,new InputFrame { LightPressed=true,AimWorld=left });
        Check(accepted.Count==0,"substep issued outside fixed-step clock");
        run.Step(dt/2,new InputFrame { AimWorld=right });
        Check(accepted.Count==1 && accepted[0]==(ActionSlot.Light,left), "later mouse moved a committed fire edge");

        var other=new CombatSimulation();
        run=V12Run.Begin(other,17,SwordSchool.ReturnEdge,null);
        accepted.Clear();
        other.V12SwordAccepted += (slot,point,_,_)=>accepted.Add((slot,point));
        other.World.HitstopTimer=.065f;
        run.Step(dt,new InputFrame {LightPressed=true,AimWorld=left});
        run.Step(dt,new InputFrame {FlyingPressed=true,AimWorld=right});
        for(int i=0;i<5;i++) run.Step(dt,new InputFrame{AimWorld=new(10,10)});
        Check(accepted.Count==2 && accepted[0]==(ActionSlot.Light,left) && accepted[1]==(ActionSlot.Flying,right),
            "distinct J/E edges during hitstop did not preserve their distinct targets");
        GD.Print("V12 INPUT PIPELINE PASS substep fire aim and separate hitstop J/E");
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("V1.2 session: " + message);
    }
}
