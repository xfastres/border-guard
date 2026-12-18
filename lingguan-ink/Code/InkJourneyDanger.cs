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
            for(int i=-1;i<=1;i+=2)
                DrawArc(b.Pos,54,angle+i*1.34f-.17f,angle+i*1.34f+.17f,8,new Color(.91f,.85f,.57f),3,true);
        }
        foreach(var e in sim.World.Enemies) {
            if(e.Dead || !sim.TryJourneyGuard(e,out var f))continue;
            float a=f.Angle(), spread=Mathf.Acos(.42f); DrawArc(e.Pos,e.Radius+7,a-spread,a+spread,14,new Color(.65f,.84f,.85f,.90f),2.7f,true);
        }
        foreach(var m in sim.JourneyDanger)
        {
            float t=m.WarningProgress(j.Ticks);
            bool impact=m.ImpactVisible;
            Color edge=m.Ward?new Color(.98f,.43f,.46f):new Color(.91f,.54f,.31f);
            float alpha=impact?.48f:.12f+.09f*t;
            if(m.Shape==JourneyStrikeShape.Lane)
            {
                var d=m.Axis*m.Length; var w=m.Axis.Orthogonal()*m.Width;
                var a=m.Center-d-w;var b0=m.Center-d+w;var c=m.Center+d+w;var e=m.Center+d-w;
                DrawColoredPolygon(new[]{a,b0,c,e},new Color(edge,alpha));
                DrawPolyline(new[]{a,b0,c,e,a},new Color(edge,.87f),2.4f,true);
                DrawLine(m.Center-d,m.Center-d+d*(2*t),new Color(edge,impact?1:.65f),impact?5f:2.5f,true);
                DrawCircle(m.Center-d,4f,new Color(edge,.95f));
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
