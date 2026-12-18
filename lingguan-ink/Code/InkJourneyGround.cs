using System;
using Godot;

namespace LingguanInk;

public partial class InkGroundRenderer
{
    private CombatSimulation? _journeySim;
    public void BindJourney(CombatSimulation sim) => _journeySim=sim;

    // Gameplay ink marks sit below actors and the dedicated danger overlay. A visible sign
    // means the next entrant will actually arrive here; no effect samples feed the simulation.
    private void DrawJourneyMarks()
    {
        if(_journeySim?.Journey is not { } j || _world==null)return;
        var sim=_journeySim;
        var cam=_world.CameraPos;
        var half=GetViewportRect().Size*.52f+new Vector2(110,110);
        int minX=Mathf.FloorToInt((cam.X-half.X)/InkJourney.CellSize), maxX=Mathf.FloorToInt((cam.X+half.X)/InkJourney.CellSize);
        int minY=Mathf.FloorToInt((cam.Y-half.Y)/InkJourney.CellSize), maxY=Mathf.FloorToInt((cam.Y+half.Y)/InkJourney.CellSize);
        if(!j.BossBegun)
        for(int y=minY;y<=maxY;y++)for(int x=minX;x<=maxX;x++)
        {
            var site=j.Site(x,y); var at=new Vector2(site.X,site.Y);
            if(Math.Abs(at.X-cam.X)>half.X || Math.Abs(at.Y-cam.Y)>half.Y)continue;
            bool spent=j.IsClaimed(site);
            var c=site.Kind switch {JourneySiteKind.Spring=>new Color(.49f,.78f,.77f),JourneySiteKind.Beacon=>new Color(.76f,.40f,.27f),_=>new Color(.81f,.73f,.48f)};
            if(spent)c=new Color(.37f,.39f,.43f);
            DrawSetTransform(at,0,new Vector2(1,.52f));
            DrawCircle(Vector2.Zero,38,new Color(.075f,.11f,.16f,.86f));
            DrawArc(Vector2.Zero,33,Mathf.Pi*.08f,Mathf.Pi*.91f,19,c,2.7f,true);
            DrawArc(Vector2.Zero,33,Mathf.Pi*1.08f,Mathf.Pi*1.91f,19,c,2.7f,true);
            DrawSetTransform(Vector2.Zero,0,Vector2.One);
            var d=new Color(.13f,.17f,.20f);
            if(site.Kind==JourneySiteKind.Spring)
            {
                for(int i=0;i<3;i++)DrawArc(at+new Vector2(0,-3-i*4),6+4*i,0.12f,Mathf.Pi-.12f,12,c,2,true);
            } else if(site.Kind==JourneySiteKind.Beacon)
            {
                DrawLine(at+new Vector2(-12,-5),at+new Vector2(0,-29),d,8,true);
                DrawLine(at+new Vector2(12,-5),at+new Vector2(0,-29),d,8,true);
                DrawLine(at+new Vector2(-10,-7),at+new Vector2(0,-26),c,3,true);
                DrawLine(at+new Vector2(10,-7),at+new Vector2(0,-26),c,3,true);
                DrawLine(at+new Vector2(-12,-11),at+new Vector2(12,-11),c,2,true);
            } else {
                DrawLine(at+new Vector2(-11,-8),at+new Vector2(6,-24),d,10,true);
                DrawLine(at+new Vector2(-11,-8),at+new Vector2(6,-24),c,5,true);
                DrawLine(at+new Vector2(-5,-7),at+new Vector2(11,-22),c.Darkened(.25f),2,true);
            }
        }
        foreach(var entry in sim.JourneyMarch) {
            if(!InkArrivalEdgeCue.HasDelayedMark(entry,j.Ticks))continue;
            DrawArc(entry.Seam,InkArrivalEdgeCue.DelayedRadius,InkArrivalEdgeCue.DelayedStart,Mathf.Pi-InkArrivalEdgeCue.DelayedStart,
                InkArrivalEdgeCue.DelayedPoints,new Color(.72f,.52f,.35f,.48f),1.6f,true);
        }
        if(sim.JourneyGate is Vector2 g)
        {
            var c=new Color(.96f,.64f,.41f);
            DrawArc(g,47,.2f,Mathf.Tau-.2f,36,c,3,true);
            DrawLine(g+new Vector2(-11,4),g+new Vector2(-8,-40),c,4,true);
            DrawLine(g+new Vector2(11,4),g+new Vector2(8,-40),c,4,true);
            DrawLine(g+new Vector2(-8,-40),g+new Vector2(8,-40),c,4,true);
        }
        if(sim.HasJourneyArrival) for(int lane=0;lane<sim.JourneyLaneCount;lane++)
        {
            var at=sim.JourneyLane(lane);bool boss=sim.IsJourneyBossArrival;
            float radius=boss?62:InkArrivalEdgeCue.LaneRadius, progress=sim.ArrivalProgress;
            var c=boss?new Color(.93f,.41f,.36f):new Color(.76f,.53f,.37f);
            DrawArc(at,radius,0,Mathf.Tau,InkArrivalEdgeCue.LanePoints,new Color(c,.4f),2,true);
            if(progress>.01f)DrawArc(at,radius,-Mathf.Pi/2,-Mathf.Pi/2+Mathf.Tau*progress,InkArrivalEdgeCue.LanePoints,c,boss?5:3,true);
        }
        DrawArrivalEdgeCue(sim);
    }
}
