using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

// Strong stationary control: free perfect nearest-enemy aim, continuous LMB only
// (timed charge/release for Duanyue). No patched damage, no movement or skills.
internal static class V13TestStanding
{
    internal static void Run(int seed)
    {
        foreach(var form in new[]{V13School.Duanyue,V13School.Huifeng,V13School.Minglei,V13School.Randeng})
        foreach(bool idle in new[]{true,false}){
            var a=new V13Arena(seed,form,modeB:true);
            var batch=new List<V13InputCommand>(1);
            for(int t=0;t<V13Scenario.Length && !a.World.GameOver;t++){
                V13Scenario.BeforeTick(a);
                Vector2 aim=Vector2.Right;float best=float.PositiveInfinity;
                foreach(var e in a.World.Enemies){
                    if(e.Dead)continue;
                    var delta=e.Pos-a.Hero.Pos;float length=delta.LengthSquared();
                    if(length>=best)continue;best=length;aim=delta.IsZeroApprox()?Vector2.Right:delta.Normalized();
                }
                batch.Clear();
                if(!idle){
                    var gesture=t==0?V13Gesture.Press:V13Gesture.Held;
                    if(form==V13School.Duanyue)gesture=t%48==0?V13Gesture.Press:t%48==45?V13Gesture.Release:V13Gesture.Held;
                    batch.Add(new(ActionSlot.Light,gesture,aim));a.SetAim(aim);
                }
                a.Tick(Vector2.Zero,batch);
            }
            GD.Print($"V13 STANDING seed={seed} B={form} input={(idle?"none":"nearest+left")} ticks={a.TickIndex} dead={a.World.GameOver} hp={a.Hero.Hp:F1} taken={a.DamageTaken:F1} kills={a.World.KillCount} peakEnemies={a.PeakEnemies}");
            if(idle)V13Replay.Check(a.World.GameOver&&a.Hits==0,"hands-off sample fought autonomously or was invincible: "+form);
            if(!idle && form==V13School.Huifeng)
                V13Replay.Check(a.DamageTaken>0,"stationary light-only return stream trivialized all side pressure");
        }
    }
}
