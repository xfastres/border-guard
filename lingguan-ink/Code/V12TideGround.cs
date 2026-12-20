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
        if(sim.V12TideSiteOpen && sim.V12TideBeacon is Vector2 beacon)
        {
            DrawSetTransform(beacon,0,new Vector2(1,.60f));DrawCircle(Vector2.Zero,23,TideInk);
            DrawArc(Vector2.Zero,24,.1f,Mathf.Tau-.16f,26,TideBronze,2,true);
            DrawSetTransform(Vector2.Zero,0,Vector2.One);
            DrawLine(beacon+new Vector2(-11,-3),beacon+new Vector2(-7,-25),TideBronze,3,true);
            DrawLine(beacon+new Vector2(11,-3),beacon+new Vector2(7,-25),TideBronze,3,true);
            DrawLine(beacon+new Vector2(-10,-18),beacon+new Vector2(10,-18),TideBronze,3,true);
            if(sim.V12TidePass){
                DrawLine(beacon+new Vector2(-15,-30),beacon+new Vector2(-3,-20),new Color(.61f,.87f,.78f),3,true);
                DrawLine(beacon+new Vector2(15,-30),beacon+new Vector2(3,-20),new Color(.61f,.87f,.78f),3,true);
            }else DrawLine(beacon+new Vector2(-5,-24),beacon+new Vector2(3,-34),new Color(.95f,.55f,.31f),4,true);
        }
        if(sim.V12TidePassGuide is {} guide && sim.V12TideBeacon is Vector2 signal)
        {
            // Perceptibly separate the beacon (signal) from the preview beyond it.
            // A dashed ink tail is a preview, never the bronze arrival warning.
            var ink=new Color(.60f,.86f,.77f,.64f);
            for(int i=1;i<9;i++)
                DrawLine(signal.Lerp(guide.Gate,i/9f),signal.Lerp(guide.Gate,(i+.32f)/9f),ink,1.5f,true);
            var wing=guide.Axis.Orthogonal()*6;
            DrawLine(guide.Gate-guide.Axis*10+wing,guide.Gate,ink,2,true);
            DrawLine(guide.Gate-guide.Axis*10-wing,guide.Gate,ink,2,true);
            DrawArc(guide.Gate,12,.25f,Mathf.Tau-.25f,16,ink,1.5f,true);
        }
        var column=sim.V12TideMarch;Vector2 seen0=default,seen1=default;int shown=0;
        foreach(var marcher in column)
        {
            if((shown>0 && marcher.Gate==seen0) || (shown>1 && marcher.Gate==seen1)) continue;
            if(shown==0)seen0=marcher.Gate;else if(shown==1)seen1=marcher.Gate;shown++;
            var shape=V12TideTellGeometry.At(marcher,sim.World.Hero.Pos,sim.V12TideWaveTicks);
            for(int k=-1;k<=1;k+=2)
            {
                var (foot,shoulder,bracket)=shape.Corner(k);
                DrawLine(foot,shoulder,TideInk,5,true);DrawLine(shoulder,bracket,TideInk,5,true);
                DrawLine(foot,shoulder,TideBronze,2,true);DrawLine(shoulder,bracket,TideBronze,2,true);
                DrawLine(shape.Tail(k),shape.Tip,TideBronze,2,true);
            }
            if(shown>=3)break;
        }
        foreach(var m in column)
        {
            if(!V12TideTellGeometry.ShowFoot(m,sim.V12TideWaveTicks))continue;
            var (from,to)=V12TideTellGeometry.Footprint(m.Body);
            DrawLine(from,to,new Color(TideBronze,.65f),1.7f,true);
        }
        if(V12TideEdgeCue.Plan(sim,GetViewportRect().Size*.5f) is {} edge)
        {
            var tail=edge.Center-edge.Direction*7;var tip=edge.Center+edge.Direction*9;
            var side=edge.Direction.Orthogonal()*6;
            DrawLine(tail+side,tip,TideInk,5,true);DrawLine(tail-side,tip,TideInk,5,true);
            DrawLine(tail+side,tip,TideBronze,2,true);DrawLine(tail-side,tip,TideBronze,2,true);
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

public partial class InkDangerLayer
{
    // Both VFX modes show the same swept space as the damaging projectile, above sword effects.
    internal void DrawV12ArcherWarnings(CombatSimulation sim)
    {
        var archers=sim.V12TideArchers;
        for(int i=0;i<archers.Count;i++){
            var a=archers[i];
            if(a.Body.Dead)continue;
            var eye=a.Body.Pos+Vector2.Up*(a.Body.Radius+16);
            DrawLine(eye+new Vector2(-6,0),eye+new Vector2(0,-5),new Color(.96f,.75f,.52f),2,true);
            DrawLine(eye+new Vector2(0,-5),eye+new Vector2(6,0),new Color(.96f,.75f,.52f),2,true);
            if(a.Wind>0)DrawV12ChargeLane(a.Origin+a.Direction*V12TideArcher.Offset,a.Direction,
                V12TideArcher.Speed*V12TideArcher.Life,V12TideArcher.Radius+V12TideArcher.HeroRadius,
                1-a.Wind/(float)V12TideArcher.Preparation);
        }
    }
}
