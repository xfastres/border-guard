using Godot;

namespace LingguanInk;

/// <summary>Collision and drawing share the committed blade position. A stationary blade never fakes motion.</summary>
public partial class V12SwordLayer : Node2D
{
    private readonly Vector2[] _quad=new Vector2[4];
    public CombatSimulation? Sim { get; set; }
    private static readonly Color Silver=new(.89f,.99f,.97f), Jade=new(.19f,.70f,.64f), Gold=new(1,.73f,.29f);
    public override void _Draw()
    {
        if(Sim is not {} sim || !Visible) return;
        var w=sim.World; var rack=sim.V12Swords;
        if(V12SwordLane.TryRead(sim,out var lane)) DrawRecallLane(lane,w.LowVfx);
        int ready=0;
        foreach(var b in rack.Blades)
        {
            if(b.Phase==V12BladePhase.Ready)
            {
                // Three pauldrons of light form the quiver; the numeric reserve is shown by the HUD.
                if(++ready==1 || ready>4) continue;
                var p=w.Hero.Pos+new Vector2(-17-ready*3.5f,-19-ready*2f);
                DrawLine(p,p+new Vector2(6,-16),new Color(.6f,.78f,.76f,.85f),2,true);
                continue;
            }
            var p0=b.Pos; Vector2 axis=b.Dir.IsZeroApprox()?Vector2.Right:b.Dir;
            Vector2 side=axis.Orthogonal();
            bool pinned=b.Phase==V12BladePhase.Anchored, hovering=b.Phase==V12BladePhase.Hover;
            Color tint=b.Slot==ActionSlot.Ultimate || pinned?Gold:b.Phase==V12BladePhase.Returning?new Color(.70f,.79f,1f):Jade;
            // Small marks, not full-screen additive lines: the threat overlay is always in front.
            if(pinned)
            {
                DrawArc(p0,12,0,Mathf.Tau,22,new Color(tint,.78f),2,true);
                DrawLine(p0+new Vector2(-6,6),p0+new Vector2(6,-6),tint,2,true);
            }
            else if(hovering)
            {
                DrawArc(p0,10,-.6f,1.8f,10,new Color(tint,.55f),1.5f,true);
                DrawArc(p0,10,2.55f,4.85f,10,new Color(tint,.55f),1.5f,true);
            }
            else
            {
                float trail=Mathf.Min((p0-b.Previous).Length()*2.8f,51f);
                if(trail>1) DrawLine(p0-axis*trail,p0,new Color(tint,.77f),w.LowVfx?2:3,true);
                if(!w.LowVfx && trail>10) DrawLine(p0-axis*trail+side*3,p0,new Color(tint,.22f),7,true);
            }
            var tip=p0+axis*13; var basePt=p0-axis*11;
            _quad[0]=tip; _quad[1]=basePt+side*3.5f; _quad[2]=basePt-axis; _quad[3]=basePt-side*3.5f;
            DrawColoredPolygon(_quad,tint);
            DrawLine(basePt,tip,Silver,1.4f,true);
            DrawLine(basePt-side*5, basePt+side*5,Gold,2,true);
            DrawLine(basePt,basePt-axis*6,new Color(.48f,.26f,.19f),2.3f,true);
        }
        if(rack.LongRecallProgress>0 && rack.Anchored>0)
            DrawArc(w.Hero.Pos,22,-Mathf.Pi/2,-Mathf.Pi/2+Mathf.Tau*rack.LongRecallProgress,20,Gold,2,true);
    }
    private void DrawRecallLane(V12SwordLane lane,bool reduced)
    {
        Vector2 outwards=lane.Hand.DirectionTo(lane.Tip), side=outwards.Orthogonal();
        bool coming=lane.Phase==V12BladePhase.Returning;
        Color ink=lane.Phase==V12BladePhase.Anchored ? Gold :
            coming ? new Color(.69f,.83f,1f) : Jade;
        float alpha=coming?.88f:.64f;
        // Only short brush marks at the hand and the real blade; no screen-wide line
        // through telegraphs. At long distance three feathers shorten to one as it returns.
        int feathers=coming?Mathf.Clamp(Mathf.CeilToInt(lane.Remaining/185f),1,3):1;
        for(int i=0;i<feathers;i++)
        {
            var dot=lane.Hand+outwards*(38+i*8);
            var back=dot+outwards*5;
            DrawLine(back-side*3,dot,new Color(ink,alpha),1.7f,true);
            DrawLine(dot,back+side*3,new Color(ink,alpha),1.7f,true);
        }
        if(!reduced && lane.Remaining>120)
            DrawLine(lane.Tip-outwards*17,lane.Tip-outwards*29,new Color(ink,.45f),1.5f,true);
        if(lane.Crossing<0)return;
        // Two small brackets flank the first body the current straight recall could touch.
        // A hollow sight rather than a paid-hit flash: a moving target can leave the lane.
        for(int sign=-1;sign<=1;sign+=2)
        {
            var tip=lane.CrossingPoint+side*(sign*7);
            DrawLine(tip,tip+side*(sign*5),new Color(ink,.83f),2,true);
        }
    }
}
