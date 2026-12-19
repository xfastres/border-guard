using System;
using Godot;

namespace LingguanInk;

public partial class InkDangerLayer
{
    public CombatSimulation? JourneySim {get;set;}
    private void DrawJourneyDanger()
    {
        var sim=JourneySim;
        if(sim?.Journey is not {} j)return;
        if(sim.WardActive && sim.World.ActiveBoss is {} b)
        {
            float angle=sim.WardFacing.Angle();
            // Gold follows the actual legal flank boundary, only during payable recovery.
            // During windup the opaque blue front is a guard, not an invitation to attack.
            float rim=Mathf.Acos(.25f);
            if(sim.WardExposed) {
                DrawArc(b.Pos,55,angle+rim,angle+Mathf.Tau-rim,36,new Color(.98f,.84f,.53f),3.2f,true);
                var mark=b.Pos-Vector2.FromAngle(angle)*55f;
                DrawCircle(mark,4f,new Color(1f,.93f,.7f));
            } else DrawArc(b.Pos,53,angle-rim,angle+rim,24,new Color(.61f,.74f,.81f,.87f),2.7f,true);
        }
        foreach(var e in sim.World.Enemies) {
            if(e.Dead || !sim.TryJourneyGuard(e,out var f))continue;
            float a=f.Angle(), spread=Mathf.Acos(.42f); DrawArc(e.Pos,e.Radius+7,a-spread,a+spread,14,new Color(.65f,.84f,.85f,.90f),2.7f,true);
        }
        foreach(var m in sim.JourneyDanger)
        {
            float t=m.WarningProgress(j.Ticks);
            bool impact=m.ImpactVisible;
            Color edge=m.Ward?new Color(.98f,.43f,.46f):new Color(1f,.26f,.27f);
            float alpha=impact?.48f:.12f+.09f*t;
            if(m.Shape==JourneyStrikeShape.Lane)
            {
                var d=m.Axis*m.Length; var w=m.Axis.Orthogonal()*m.Width;
                var a=m.Center-d-w;var b0=m.Center-d+w;var c=m.Center+d+w;var e=m.Center+d-w;
                DrawColoredPolygon(new[]{a,b0,c,e},new Color(edge,alpha));
                DrawPolyline(new[]{a,b0,c,e,a},new Color(edge,.87f),2.4f,true);
                DrawLine(m.Center-d,m.Center-d+d*(2*t),new Color(edge,impact?1:.65f),impact?5f:2.5f,true);
                DrawCircle(m.Center-d,4f,new Color(edge,.95f));
                if (!m.Ward && !impact && m.Contains(sim.World.Hero.Pos))
                {
                    // Two short exits, only while the hero is actually in the line of fire.
                    var onAxis = m.Center + m.Axis * (sim.World.Hero.Pos - m.Center).Dot(m.Axis);
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        var outDir = m.Axis.Orthogonal() * sign;
                        var tip = onAxis + outDir * (m.Width + 13 + 7*t);
                        var tail = tip - outDir*11;
                        DrawPolyline(new[] {tail - m.Axis*8, tip, tail + m.Axis*8},
                            new Color(1f,.91f,.81f), 3f, true);
                    }
                }
            }
            else
            {
                // Real damage exists in the annulus only. Do not fill the safe center.
                float rad=(m.Width+m.Length)*.5f;
                DrawArc(m.Center,rad,0,Mathf.Tau,72,new Color(edge,alpha),m.Length-m.Width,true);
                DrawArc(m.Center,m.Length,0,Mathf.Tau,64,edge,2.2f,true);
                DrawArc(m.Center,m.Width,0,Mathf.Tau,48,edge,2.2f,true);
                if(t>0.01f)DrawArc(m.Center,rad,-Mathf.Pi/2,-Mathf.Pi/2+Mathf.Tau*t,56,new Color(edge,.78f),2.4f,true);
            }
        }
    }
}
