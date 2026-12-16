using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // In 512px source space. Follow the outside contour of the existing
    // painted arc rather than drawing a second white circle over the avatar.
    static readonly (Vector2 begin,Vector2 bow,Vector2 end)[] SteelPaths=[
        (new(64,193),new(64,325),new(327,307)),
        (new(402,225),new(409,106),new(220,57)),
        (new(388,240),new(410,305),new(351,452))
    ];
    bool ThreatNear(V p)
    {
        foreach(var f in foes)
            if(f.Hp>0 && f.Wind>0 && (f.Mark.Contains(p) || f.Mark.Contains(hero.Position)))return true;
        return false;
    }

    V BladeWorld(Vector2 px)=>body.ToGlobal(new V(px.X-256,452-px.Y,0)*body.PixelSize);
    void BrushWake()
    {
        bool close=ThreatNear(stroke.Point);
        var cold=new Color(stroke.Rank==2?"a1c4ce":"cad3c8");
        var tint=stroke.Final?new Color("e2bb84"):cold;
        if(FrostRoad && stroke.Count>0 && !close)
            tint=new Color(stroke.Rank switch {1=>"cfebdf",2=>"98d9da",3=>"ebcfb0",_=>"ffc480"});
        V tip;
        if(FrostRoad)
        {
            tip=loomTip;
            ShowSteel(tint,close);
        }
        else
        {
            var (a,b,c)=SteelPaths[stroke.Rank-1];
            tip=BladeWorld(c);
            float power=close ? .28f : stroke.Count>0 ? .63f : .38f;
            float thick=stroke.Heavy ? .105f:.075f;
            var curve=RibbonMesh(BladeWorld(a),BladeWorld(b),tip,thick,new Color(tint,power));
            Animate(curve,.097f,t=>curve.Transparency=t*t);
        }
        // The blade path and damage volume differ. A thin continuation explains a
        // farther aimed hit, but does not imply an extra hitbox on a miss.
        if(stroke.Count>0 && !close && !foes.Any(f=>f.Boss && f.Wind>0))
        {
            var arrival=stroke.Point+camera.GlobalBasis.Y*(stroke.Ground ? 0f:stroke.Armour?1.21f:.68f);
            var length=tip.DistanceTo(arrival);
            if(length>.91f)
            {
                var arc=stroke.Rank==1?-.18f:stroke.Rank==2 ? .44f:.13f;
                var midway=tip.Lerp(arrival,.49f)+camera.GlobalBasis.Y*arc;
                var line=RibbonMesh(tip,midway,arrival,.061f,new Color(tint,.42f));
                var fade=FadeTransient(line);
                Animate(line,.083f,t=>fade.Set(t));
            }
        }
        if(!stroke.Ground || FrostRoad && close)return;
        V at=stroke.Point+V.Up*.036f;
        var d=stroke.Point-hero.Position;
        float angle=MathF.Atan2(d.Z,d.X);
        float width=stroke.Heavy ? 1.09f:.81f;
        for(int k=-1;k<=1;k++)
        {
            float span=k==0?1.09f:.59f;
            var streak=Band(at,width*(k==0?1:.74f),angle+k*1.26f-span*.5f,
                span,.075f,new Color(tint,close ? .32f:.77f),true);
            var fade=FadeTransient(streak);
            Animate(streak,.169f,t=>{
                streak.Scale=V.One*(.23f+.89f*MathF.Sqrt(t));
                fade.Set(Mathf.SmoothStep(.07f,1,t));
            });
        }
    }

    MeshInstance3D RibbonMesh(V a,V b,V c,float width,Color color)
    {
        var mesh=new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip,Ink(Colors.White));
        var normal=camera.GlobalBasis.Z;
        for(int i=0;i<=16;i++)
        {
            float t=i/16f;
            var left=a.Lerp(b,t);
            var right=b.Lerp(c,t);
            var p=left.Lerp(right,t);
            var across=(right-left).Cross(normal).Normalized();
            float w=width*MathF.Sin(Mathf.Pi*t);
            mesh.SurfaceSetColor(new Color(color,color.A*(.22f+.78f*t)));
            mesh.SurfaceAddVertex(p+across*w*.29f);
            mesh.SurfaceSetColor(new Color(color,.015f));
            mesh.SurfaceAddVertex(p-across*w);
        }
        mesh.SurfaceEnd();
        return new MeshInstance3D {
            Mesh=mesh,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        };
    }
    void RainBlade(V p,int ordinal)
    {
        // Already at the target on the E release tick. A short receding
        // sliver, not a late vertical bolt after HP has already fallen.
        var end=p+V.Up*.039f;
        var along=camera.GlobalBasis.Y*1.86f+V.Right*((ordinal&1)==0 ? .67f:-.67f);
        float alpha=ThreatNear(p) ? .33f:.78f;
        var blade=RibbonMesh(end+along,end+.39f*along,end,.115f,new Color(.57f,.77f,.87f,alpha));
        Animate(blade,.147f,t=>{
            blade.Position=-along*.12f*t;
            blade.Transparency=Mathf.SmoothStep(0,1,t);
        });
    }
}
