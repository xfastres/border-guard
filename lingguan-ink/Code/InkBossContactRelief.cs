using Godot;

namespace LingguanInk;

// A few strokes of the existing costume, registered to the real animation. Do not redraw
// the sword, an extra pair of feet, a circle or a second actor over the boss. Incoming
// warnings have their own, higher layer. This pass neither clips nor recolours that layer.
public partial class InkBossContactRelief : Node2D
{
    internal readonly record struct Reads(float Head, float Coat, float Hem);
    private static readonly Color Paper = new(.91f,.94f,.96f), Shade = new(.66f,.74f,.81f),
        Ink = new(.065f,.078f,.105f), Tie = new(.93f,.24f,.26f);
    private readonly Vector2[] _cloth = new Vector2[4];
    private InkGame _game = null!;
    private bool _near;

    public override void _Ready() => _game = GetParent<InkGame>();

    public override void _Process(double delta)
    {
        var w = _game.Sim?.World;
        bool near = w?.ActiveBoss is { Dead:false } b && !w.ManualOpen && !w.GameOver &&
            !w.Victory && w.Hero.Pos.DistanceSquaredTo(b.Pos) < 144f * 144f;
        if (near || _near) QueueRedraw(); // Clear the last strokes on exit.
        _near = near;
    }

    // The projected cape/torso owns these pixels only while its feet are in front. When
    // feet cross, the real actor abruptly swaps Y-order: ease the ink out on the visible side.
    private static float Covered(in EnemyPose boss, Vector2 p, float heroY)
    {
        Vector2 q = (p - boss.Pos).Rotated(-boss.Lean) - boss.Offset;
        float fore = 1f-Mathf.SmoothStep(0f,7f,heroY-boss.Pos.Y);
        float width = Mathf.Lerp(35f,47f,Mathf.Clamp((q.Y+53f)/56f,0f,1f));
        return fore * (1f-Mathf.SmoothStep(width-10f,width+2f,Mathf.Abs(q.X))) *
            Mathf.SmoothStep(-82f*boss.ScaleY,-62f*boss.ScaleY,q.Y) * (1f-Mathf.SmoothStep(8f,21f,q.Y));
    }

    private static float Stroke(Vector2 p, Vector2 a, Vector2 b, float width)
    {
        var ab=b-a;
        float t=Mathf.Clamp((p-a).Dot(ab)/Mathf.Max(.0001f,ab.LengthSquared()),0f,1f);
        return 1f-Mathf.SmoothStep(width,width+10f,p.DistanceTo(a+t*ab));
    }

    // Only real, live allied glints across a costume landmark restore that ink. A garden
    // circle painted on the ground cannot hide a solid actor and is deliberately ignored.
    private static float Glare(CombatWorld w, Vector2 p)
    {
        float strongest=0f;
        foreach (var b in w.LightningBolts)
        {
            float life=1f-b.Age/Mathf.Max(.001f,b.Duration);
            if(life<=.16f)continue;
            for(int i=1;i<b.Points.Length;i++)
                strongest=Mathf.Max(strongest,life*Stroke(p,b.Points[i-1],b.Points[i],6f+b.Width));
        }
        foreach(var f in w.HitFlashes)
        {
            float t=f.Age/Mathf.Max(.001f,f.Duration);
            if(t>=.84f)continue;
            var ray=Vector2.FromAngle(f.Angle)*f.Size*(.75f+.65f*t);
            strongest=Mathf.Max(strongest,(1f-t)*Stroke(p,f.Pos-ray,f.Pos+ray,f.IsCrit?10f:7f));
        }
        return strongest*.78f;
    }

    internal static Reads Assess(CombatWorld w, in HeroPose h, in EnemyPose b)
    {
        Vector2 head=h.Head, coat=h.Shoulder.Lerp(h.Hip,.47f), hem=h.Hip.Lerp(h.Hem,.7f);
        float hy=h.Pos.Y;
        return new(Mathf.Max(Covered(b,head,hy),Glare(w,head)),
            Mathf.Max(Covered(b,coat,hy),Glare(w,coat)),Mathf.Max(Covered(b,hem,hy),Glare(w,hem)));
    }

    public override void _Draw()
    {
        if(!_near || _game.Sim.World is not {} w || w.ActiveBoss is not { Dead:false } b)return;
        var h=ActorPoses.Hero(w.Hero,w.Manual.Primary(ActionSlot.Light));
        var boss=ActorPoses.Enemy(b,w.ElapsedTime);
        var r=Assess(w,h,boss);
        // Use the same collar endpoints, hip width, hem and knot as InkActorArt.DrawHero.
        // Split the broken edge into three regions so a single glint cannot repaint the body.
        if(r.Coat>.035f)
        {
            InkActorArt.ProjectRobeCollar(h.Shoulder,h.Hip,h.Torque*.44f,out var left,out var right);
            _cloth[0]=left; _cloth[1]=right;
            _cloth[2]=h.Hip+Vector2.Right*8f; _cloth[3]=h.Hip-Vector2.Right*8f;
            DrawColoredPolygon(_cloth,new Color(h.Hurt?Tie:Paper,.43f*r.Coat));
            InkStroke(left,right,Shade,r.Coat,2.3f);
            InkStroke(left,h.Hip+new Vector2(4,-2),Paper,r.Coat,2.1f);
        }
        if(r.Hem>.035f)
        {
            var side=Mathf.Cos(h.Facing)>=0?-1f:1f;
            var edge=h.Hem+new Vector2(side*(16f+h.Plant*5f),side*h.Stride*3f);
            var fold=h.Hem+new Vector2(side*3f,3f);
            var seam=h.Hip+new Vector2(side*8,-2);
            InkStroke(seam,edge,Shade,r.Hem,2.5f);
            InkStroke(edge,fold,Paper,r.Hem,2.2f);
        }
        if(r.Head>.035f)
        {
            DrawArc(h.Head,10f,3.15f,5.7f,14,new Color(Ink,.90f*r.Head),4.5f,true);
            DrawArc(h.Head,10f,3.15f,5.7f,14,new Color(Paper,.96f*r.Head),2.2f,true);
            var tie=h.Head+new Vector2(-Mathf.Cos(h.Facing)*5f,-6f);
            InkStroke(tie-Vector2.Right*5,tie+Vector2.Right*4,Tie,r.Head,3.3f);
        }
    }

    private void InkStroke(Vector2 a,Vector2 b,Color c,float opacity,float width)
    {
        if(a.DistanceSquaredTo(b)<.01f)return;
        DrawLine(a,b,new Color(Ink,.86f*opacity),width+2.9f,true);
        DrawLine(a,b,new Color(c,.95f*opacity),width,true);
    }
}
