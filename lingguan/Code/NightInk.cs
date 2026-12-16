using Godot;
using V=Godot.Vector3;

public partial class Game
{
    const int NightDangerLayer=24;
    static readonly Color SnowBlack=new("101823"),SnowGilt=new("ffcc68"),SnowLight=new("fff0cc");
    // One triangle list per gesture, not one Node/material per fleck. A
    // stroke has a dry tail, a loaded belly and a fine tapered tip.
    sealed class NightBrush
    {
        readonly ImmediateMesh mesh=new();
        public NightBrush(int layer=8)
        {
            var paint=Ink(Colors.White,false);
            paint.NoDepthTest=true;
            paint.RenderPriority=layer;
            mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles,paint);
        }
        void Vertex(V p,Color c)
        {
            mesh.SurfaceSetColor(c);
            mesh.SurfaceAddVertex(p);
        }
        public void Fleck(V root,V tip,V breadth,Color c)
        {
            var belly=root.Lerp(tip,.34f);
            Vertex(root,new Color(c,c.A*.37f));Vertex(belly-breadth,c);Vertex(belly+breadth,c);
            Vertex(belly-breadth,c);Vertex(belly+breadth,c);Vertex(tip,new Color(c,.03f));
        }
        public void Sweep(V from,V shoulder,V to,V normal,float width,Color c)
        {
            V a=from,b=from;
            for(int i=1;i<=18;i++)
            {
                float t=i/18f;
                var l=from.Lerp(shoulder,t);
                var r=shoulder.Lerp(to,t);
                var p=l.Lerp(r,t);
                var w=(r-l).Cross(normal).Normalized()*(width*MathF.Sin(Mathf.Pi*t)*(.53f+.73f*t));
                var h=p+w;var k=p-w*.31f;
                var inside=new Color(c,c.A*.19f);
                Vertex(a,c);Vertex(h,c);Vertex(b,inside);
                Vertex(b,inside);Vertex(h,c);Vertex(k,inside);
                a=h;b=k;
            }
        }
        public MeshInstance3D Close(V spot)
        {
            mesh.SurfaceEnd();
            return new MeshInstance3D { Position=spot,Mesh=mesh,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        }
    }

    // Freeze only the free ink and splinters. The sword's pose lock comes
    // from contact, never from this clock. UI, warnings and foes stay live.
    float nightSuspension;
    void HangInk(float span)
    {
        if(!simple)nightSuspension=Math.Max(span,nightSuspension);
    }
    void Spill(NightBrush brush,V spot,V pull,float span,float size=1,float spread=.50f)
    {
        var node=brush.Close(spot);
        node.Scale=V.One*size;
        var fade=FadeTransient(node);
        Animate(node,span,t=>{
            float ease=t*(2-t);
            node.Position=spot+pull*ease;
            node.Scale=V.One*(size+spread*ease);
            fade.Set(Mathf.SmoothStep(.04f,1,t));
        });
        effects[^1].LooseInk=true;
    }

    void NightSplash(Foe f,bool heavy,bool finish=false)
    {
        if(simple || effects.Count>=90)return;
        var view=camera.GlobalBasis;
        var toward=f.HitFrom.Slide(view.Z).Normalized();
        if(toward.IsZeroApprox())toward=view.X;
        bool danger=ThreatNear(f.Position);
        var ink=new NightBrush(4);
        int n=finish?16:danger?3:heavy?10:6;
        for(int i=0;i<n;i++)
        {
            float h=.5f+.5f*MathF.Sin(i*5.65f+f.Ordinal*12.3f+sword.Rank*.79f);
            float a=finish?i*2.4f:-1.30f+2.60f*(i+.5f*h)/n;
            var axis=toward.Rotated(view.Z,a);var side=axis.Cross(view.Z);
            float r=.19f+.28f*h;
            var from=axis*r;
            var to=axis*(r+.22f+.49f*h);
            ink.Fleck(from,to,side*(.033f+.048f*h),new Color(SnowBlack,.96f));
            ink.Fleck(to,axis*(r+.37f+.47f*h),side*.026f,
                new Color(finish?SnowGilt:heavy?SnowLight:new Color("82c3bb"),.92f));
        }
        var point=f.Position+view.Y*(f.Boss?1.27f:f.Kind==Enemy.Wolf?.53f:.77f);
        Spill(ink,point,toward*(danger?.12f:heavy?.54f:.31f),finish?.37f:heavy?.21f:.155f,
            danger?.38f:finish?.69f:.52f,danger?.16f:finish?1.7f:heavy?.89f:.53f);
    }

    // One isolated bright beat on the *outer* edge of the view, only
    // after paid heavy contact. No white/screen-filling rectangle.
    void NightEdge(V point,bool last)
    {
        var view=camera.GlobalBasis;
        var pixels=GetViewport().GetVisibleRect().Size;
        float hw=.5f*CourtHeight*pixels.X/Math.Max(1,pixels.Y);
        var center=camera.GlobalPosition-view.Z*3;
        var paper=new NightBrush(1);
        int side=(point-hero.Position).Dot(view.X)>=0?1:-1;
        for(int i=0;i<(last?4:2);i++)
        {
            var right=i>=2?-side:side;
            var up=i%2==0?1:-1;
            var edge=view.X*(right*hw)+view.Y*(up*CourtHeight*.23f);
            var dst=edge-view.X*(right*hw*(last?.51f:.34f))-view.Y*(up*2.38f);
            paper.Fleck(edge+view.X*right*1.21f,dst,view.Y*(up*1.36f),
                new Color(last?SnowBlack:SnowLight,last?.50f:.17f));
            for(int k=0;k<5;k++)
            {
                float line=.58f*k+MathF.Sin(k*1.32f)*.29f;
                var pen=edge+view.Y*up*line;
                paper.Fleck(pen,dst+view.Y*up*line,view.Y*(.012f+.008f*k),
                    new Color(last?SnowGilt:SnowLight,last?.68f:.54f));
            }
        }
        var node=paper.Close(center);
        var fade=FadeTransient(node);
        Animate(node,last?.31f:.080f,t=>{
            node.Position=camera.GlobalPosition-camera.GlobalBasis.Z*3;
            fade.Set(t*(2-t));
            if(simple)node.Hide();
        });
    }

    // Positional fissures, not another warning decal. The polar support
    // never exceeds the range or angle of the already-resolved mark.
    void NightCrack(Danger mark,NightMove move)
    {
        if(simple || effects.Count>=90)return;
        var ink=new NightBrush(0);
        int n=move==NightMove.Seal?13:move==NightMove.Hook?5:9;
        for(int i=0;i<n;i++)
        {
            float h=.5f+.5f*MathF.Cos(i*9.89f);
            float a=(2*(i+.5f)/n-1)*mark.HalfArc;
            var aim=mark.Forward.Rotated(V.Up,a);
            var side=aim.Cross(V.Up);
            var tip=aim*(mark.Radius*(.69f+.29f*h));
            var root=tip*(move==NightMove.Hook?.47f:.13f);
            var cut=tip*.71f+side*(.22f*h-.11f);
            ink.Fleck(root,cut,side*.065f,SnowBlack);
            ink.Fleck(cut,tip,side*.043f,SnowBlack);
            ink.Fleck(root+side*.059f,cut,side*.028f,new Color("e8a364"));
        }
        Spill(ink,mark.Center+V.Up*.032f,V.Zero,.274f,.89f,.11f);
    }
}
