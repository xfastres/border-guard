using Godot;
namespace LingguanInk;

public partial class InkGroundRenderer
{
    private static readonly Color TideBronze=new(.84f,.69f,.44f,.93f);
    private static readonly Color TideInk=new(.10f,.14f,.18f,.93f);
    // No attack collision is represented by these entry glyphs. Never red, and always
    // below the combat danger layer. The sign is at the very same seam the rank marches through.
    internal void DrawV12Tide(CombatSimulation sim)
    {
        if(!sim.V12TideActive || sim.V12TideSafe || sim.World.GameOver || sim.World.Victory)return;
        if(sim.V12TideBeacon is Vector2 beacon && sim.V12TideObjectiveId==0)
        {
            DrawSetTransform(beacon,0,new Vector2(1,.60f));DrawCircle(Vector2.Zero,23,TideInk);
            DrawArc(Vector2.Zero,24,.1f,Mathf.Tau-.16f,26,TideBronze,2,true);
            DrawSetTransform(Vector2.Zero,0,Vector2.One);
            DrawLine(beacon+new Vector2(-11,-3),beacon+new Vector2(-7,-25),TideBronze,3,true);
            DrawLine(beacon+new Vector2(11,-3),beacon+new Vector2(7,-25),TideBronze,3,true);
            DrawLine(beacon+new Vector2(-10,-18),beacon+new Vector2(10,-18),TideBronze,3,true);
            DrawLine(beacon+new Vector2(-5,-24),beacon+new Vector2(3,-34),new Color(.95f,.55f,.31f),4,true);
        }
        var column=sim.V12TideMarch;Vector2 seen0=default,seen1=default;int shown=0;
        foreach(var marcher in column)
        {
            if((shown>0 && marcher.Gate==seen0) || (shown>1 && marcher.Gate==seen1)) continue;
            if(shown==0)seen0=marcher.Gate;else if(shown==1)seen1=marcher.Gate;shown++;
            var gate=marcher.Gate;var normal=(sim.World.Hero.Pos-gate).Normalized();
            if(normal.IsZeroApprox())normal=Vector2.Up;
            var side=normal.Orthogonal();
            float t=Mathf.Clamp((sim.V12TideWaveTicks-marcher.Start)/(float)System.Math.Max(1,marcher.Due-marcher.Start),0,1);
            for(int k=-1;k<=1;k+=2)
            {
                var foot=gate+side*(k*17);var shoulder=foot-normal*13;var bracket=shoulder+side*(k*7);
                DrawLine(foot,shoulder,TideInk,5,true);DrawLine(shoulder,bracket,TideInk,5,true);
                DrawLine(foot,shoulder,TideBronze,2,true);DrawLine(shoulder,bracket,TideBronze,2,true);
            }
            var tip=gate+normal*(-13+t*23);
            DrawLine(tip-normal*7+side*5,tip,TideBronze,2,true);
            DrawLine(tip-normal*7-side*5,tip,TideBronze,2,true);
            if(shown>=3)break;
        }
        foreach(var m in column)
        {
            if(m.Due-sim.V12TideWaveTicks>18)continue;
            DrawLine(m.Body+new Vector2(-5,2),m.Body+new Vector2(4,2),new Color(TideBronze,.65f),1.7f,true);
        }
        if(sim.V12TideObjectiveId==0 || sim.World.ActiveBoss!=null)return;
        foreach(var e in sim.World.Enemies)
        {
            if(e.Dead || e.Id!=sim.V12TideObjectiveId)continue;
            var toe=e.Pos+new Vector2(-e.Radius-8,2);var top=toe+Vector2.Up*51;
            DrawLine(toe,top,TideInk,5,true);DrawLine(toe,top,TideBronze,2,true);
            var cloth=top+new Vector2(16,-3);
            DrawLine(top,cloth,TideBronze,4,true);DrawLine(cloth,top+new Vector2(0,10),TideBronze,3,true);
            break;
        }
    }
}
