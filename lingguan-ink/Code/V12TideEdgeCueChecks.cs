using System;
using System.Linq;
using Godot;

namespace LingguanInk;

// Graphics-independent: measures the exact world geometry before Canvas clipping.
// Run independently: godot --headless res://tests/V12TideEdgeCueChecks.tscn
public partial class V12TideEdgeCueChecks : Node
{
    private const double Dt=1d/60;
    private static void Need(bool ok,string why)
    { if(!ok)throw new InvalidOperationException("V12 TIDE EDGE: "+why); }

    public override void _Ready()
    {
        try
        {
            foreach(bool low in new[]{false,true})
            {
                ReplayClip(97,new(320,180),1,154,low);
                ReplayClip(441,new(800,450),8,4067,low);
                ControlledVisibility(low);
            }
            GD.Print("V12 TIDE EDGE PASS | exact compact/wide clipped replay, no duplicates, both FX, guided + early unchanged");
            GetTree().Quit(0);
        }
        catch(Exception err){GD.PushError(err.ToString());GetTree().Quit(1);}
    }

    private static V12TideEdgeGlyph? Project(CombatSimulation s,Vector2 half)=>V12TideEdgeCue.Plan(s,half);

    private static void ReplayClip(int seed,Vector2 half,int wave,int waveTick,bool low)
    {
        var r=V12Run.Begin(new(),seed,SwordSchool.Thunder,null);var s=r.Sim;
        s.VisibleHalf=half;s.World.LowVfx=low;
        for(int i=0;i<72000;i++)
        {
            if(r.Clock.CanSave)
            {
                while(r.Growth.Pending>0&&r.Growth.OpenRewards(V12GrowthService.Catalog(s.World.Manual,r.Growth)))
                    Need(V12GrowthService.Choose(r.Growth,s,r.Growth.Offer!.Rows[0]),"could not make ordinary choice");
                Need(r.Advance(false),"could not advance earned safe point");
                continue;
            }
            Need(r.Clock.Phase==V12Phase.Fighting,"replay ended before clipped entrance");
            r.Step(Dt,V12Replay.Act(r,i));
            if(s.V12TideWave!=wave||s.V12TideWaveTicks!=waveTick)continue;
            var before=s.V12TideMarch.ToArray();float hp=s.World.Hero.Hp;
            var glyph=Project(s,half);
            Need(glyph!=null,$"seed={seed}, wave={wave}, tick={waveTick}, low={low}: all strokes for a pending lane are clipped and no neutral edge cue is visible");
            var (center,dir,gate)=glyph!.Value;
            var camera=s.World.CameraPos+s.World.ShakeOffset;
            var rel=center-camera;
            Need(Math.Abs(rel.X)<=half.X-20 && rel.Y>=-half.Y+110 && rel.Y<=half.Y-130 &&
                before.Any(m=>m.Gate==gate) && dir.Dot((gate-center).Normalized())>.99f,"edge cue overlapped trim/HUD or misrepresented its paid entrance");
            for(int j=0;j<12;j++)Need(Equals(Project(s,half),glyph),"edge cue rotated or alternated at identical state");
            Need(before.SequenceEqual(s.V12TideMarch) && hp==s.World.Hero.Hp,"projection mutated enemies/timing or HP");
            GD.Print($"V12 TIDE EDGE REPLAY seed={seed} wave={wave} tick={waveTick} low={low} gate={gate} camera={camera} pos={center}");
            return;
        }
        throw new InvalidOperationException("V12 TIDE EDGE did not reach replay witness");
    }

    private static void ControlledVisibility(bool low)
    {
        var s=new CombatSimulation();s.World.LowVfx=low;s.VisibleHalf=new(800,450);
        s.V12TideBegin(97,7);s.V12TideBeforeStep();
        var march=s.V12TideMarch.ToArray();
        Need(march.Length>0&&Project(s,s.VisibleHalf)==null,"visible standard lane got a duplicate edge cue");
        var final=new V12TidePlan(4,97);
        s.V12TideRestore(new(97,4,final.Total,final.Total,0,12000,600,false,final.Total,final.Total,final.Total+1,0));
        Need(s.V12TideAdvance(true),"valid early challenge");
        s.V12TideBeforeStep();
        var pincer=s.V12TideMarch.ToArray();
        Need(pincer.Select(m=>m.Gate).Distinct().Count()==2&&pincer.All(m=>m.Due-m.Start==90) &&
            Project(s,s.VisibleHalf)==null && pincer.SequenceEqual(s.V12TideMarch),
            "on-screen early Boss got duplicate or altered warnings");
        s.V12TideBegin(441,7);
        s.World.Hero.Pos=s.V12TideBeacon!.Value;s.World.CameraPos=s.World.Hero.Pos;
        Need(s.V12TideInteract(),"no guided event");
        s.V12TideBeforeStep();
        var guided=s.V12TideMarch.ToArray();
        Need(guided.Length>0&&guided.All(m=>m.Guided)&&Project(s,s.VisibleHalf)==null &&
            guided.SequenceEqual(s.V12TideMarch),"on-screen guided marker got duplicate or altered warnings");
        s.World.CameraPos+=new Vector2(0,1000);
        Need(Project(s,s.VisibleHalf)!=null,"guided lane lost its visible cue after camera movement");
        while(s.V12TideWaveTicks<guided.Max(m=>m.Due))s.V12TideBeforeStep();
        Need(s.World.Enemies.Count>=guided.Length&&Project(s,s.VisibleHalf)==null,"edge cue outlived the paid formation");
    }
}
