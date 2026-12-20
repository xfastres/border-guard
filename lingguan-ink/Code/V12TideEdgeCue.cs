using System;
using Godot;

namespace LingguanInk;

internal readonly record struct V12TideEdgeGlyph(Vector2 Center,Vector2 Direction,Vector2 Gate);

internal readonly record struct V12TideTellGeometry(Vector2 Gate,Vector2 Normal,Vector2 Side,Vector2 Tip)
{
    internal static V12TideTellGeometry At(V12TideArrival marcher,Vector2 hero,int tick)
    {
        var gate=marcher.Gate;
        var normal=(hero-gate).Normalized();
        if(normal.IsZeroApprox())normal=Vector2.Up;
        var side=normal.Orthogonal();
        float t=Mathf.Clamp((tick-marcher.Start)/(float)Math.Max(1,marcher.Due-marcher.Start),0,1);
        return new(gate,normal,side,gate+normal*(-13+t*23));
    }

    internal (Vector2 Foot,Vector2 Shoulder,Vector2 Bracket) Corner(int sign)
    {
        var foot=Gate+Side*(sign*17);var shoulder=foot-Normal*13;
        return (foot,shoulder,shoulder+Side*(sign*7));
    }

    internal Vector2 Tail(int sign)=>Tip-Normal*7+Side*(sign*5);

    internal static bool ShowFoot(V12TideArrival m,int tick)=>m.Guided||m.Due-tick<=18;
    internal static (Vector2 From,Vector2 To) Footprint(Vector2 body)
        =>(body+new Vector2(-5,2),body+new Vector2(4,2));
}

internal static class V12TideEdgeCue
{
    // Pure presentation. A mark is a hint toward a pending formation, not a new
    // spawn location or threat. Limit to one, prefer the nearest due (stable list order).
    internal static V12TideEdgeGlyph? Plan(CombatSimulation sim,Vector2 half)
    {
        if(!sim.V12TideActive||sim.V12TideSafe||sim.World.GameOver||sim.World.Victory||
            half.X<80||half.Y<150)return null;
        var march=sim.V12TideMarch;
        int tick=sim.V12TideWaveTicks;
        var camera=sim.World.CameraPos+sim.World.ShakeOffset;
        var hero=sim.World.Hero.Pos;
        Vector2? chosen=null;int best=int.MaxValue;
        for(int i=0;i<march.Count;i++)
        {
            var head=march[i];bool first=true;
            for(int j=0;j<i;j++)
                if(march[j].Gate==head.Gate){first=false;break;}
            if(!first)continue;
            var shape=V12TideTellGeometry.At(head,hero,tick);
            if(BracketVisible(shape,camera,half))continue;
            int due=int.MaxValue;bool seenFoot=false;
            for(int j=i;j<march.Count;j++)
            {
                var m=march[j];
                if(m.Gate!=head.Gate)continue;
                due=Math.Min(due,m.Due);
                if(!V12TideTellGeometry.ShowFoot(m,tick))continue;
                var (a,b)=V12TideTellGeometry.Footprint(m.Body);
                if(Visible(a,b,camera,half,1.3f)){seenFoot=true;break;}
            }
            if(seenFoot||due>=best)continue;
            best=due;chosen=head.Gate;
        }
        if(chosen is not {} gate)return null;
        var at=gate-camera;
        var center=camera+new Vector2(Mathf.Clamp(at.X,-half.X+34,half.X-34),
            Mathf.Clamp(at.Y,-half.Y+126,half.Y-150));
        var direction=(gate-center).Normalized();
        return direction.IsZeroApprox()?null:new(center,direction,gate);
    }

    private static bool BracketVisible(V12TideTellGeometry g,Vector2 center,Vector2 half)
    {
        for(int i=-1;i<=1;i+=2)
        {
            var (a,b,c)=g.Corner(i);
            if(Visible(a,b,center,half,3)||Visible(b,c,center,half,3)||
                Visible(g.Tail(i),g.Tip,center,half,1.5f))return true;
        }
        return false;
    }

    private static bool Visible(Vector2 a,Vector2 b,Vector2 center,Vector2 half,float stroke)
    {
        var r=a-center;var step=b-a;float first=0,last=1;
        return Clip(r.X,step.X,half.X+stroke,ref first,ref last)&&
            Clip(r.Y,step.Y,half.Y+stroke,ref first,ref last);
    }

    private static bool Clip(float start,float step,float half,ref float first,ref float last)
    {
        if(Math.Abs(step)<.00001f)return Math.Abs(start)<=half;
        float a=(-half-start)/step,b=(half-start)/step;
        first=Math.Max(first,Math.Min(a,b));last=Math.Min(last,Math.Max(a,b));
        return first<=last;
    }
}
