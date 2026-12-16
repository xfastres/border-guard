using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // World points from THIS stroke, captured only from the committed
    // physical pose. No pre-authored trails, next-target lookups or movement
    // of the visual blade. The rendered interpolation has no write access.
    readonly record struct WetPoint(V Grip,float Angle,float Reach);
    readonly WetPoint[] inkPins=new WetPoint[32];
    int inkCount;
    bool writing;
    double inkLast;

    void FollowSteel(LoomStage stage,V tip)
    {
        if(sword.Started || !sword.Active)
        {
            inkCount=0;
            writing=false;
            inkLast=-1;
        }
        if(sword.Sweeping && inkLast!=loomTime)
        {
            inkCount=0;
            writing=true;
        }
        if(!writing || inkLast==loomTime)return;
        inkLast=loomTime;
        var palm=stage.Hand;
        var grip=body.ToGlobal(new V(palm.X-256,LoomStage.Pivot-palm.Y,0)*body.PixelSize);
        var ray=tip-grip;
        var basis=camera.GlobalBasis;
        float angle=MathF.Atan2(ray.Dot(basis.Y),ray.Dot(basis.X));
        if(inkCount!=0)
        {
            float from=inkPins[inkCount-1].Angle;
            angle=from+Mathf.AngleDifference(from,angle);
        }
        // At 60 Hz this is 3, 3, 4 and 5 samples respectively on the first
        // chain. Preserve both ends on a developer's high-rate configuration.
        if(inkCount==inkPins.Length)inkCount--;
        inkPins[inkCount++]=new WetPoint(grip,angle,ray.Length());
        if(sword.Contact)writing=false;
    }

    // Interpolate the grip and unwrapped angle, NOT a quadratic shortcut
    // through a control point. The sword doesn't shorten on a sharp turn.
    static WetPoint WetAt(ReadOnlySpan<WetPoint> pts,int i,float t)
    {
        var b=pts[i];
        var c=pts[i+1];
        if(t<=0)return b;
        if(t>=1)return c;
        bool first=i==0,last=i+2==pts.Length;
        var a=first?b:pts[i-1];
        var d=last?c:pts[i+2];
        var w=c.Grip-b.Grip;
        float r=c.Angle-b.Angle;
        var enter=first?w+(w-(d.Grip-c.Grip))*.35f:(c.Grip-a.Grip)*.5f;
        var leave=last?w+(w-(b.Grip-a.Grip))*.35f:(d.Grip-b.Grip)*.5f;
        float up=first?r+(r-(d.Angle-c.Angle))*.35f:(c.Angle-a.Angle)*.5f;
        float down=last?r+(r-(b.Angle-a.Angle))*.35f:(d.Angle-b.Angle)*.5f;
        float mu=t*t*(3-2*t),u=t*(1-t)*(1-t),v=t*t*(1-t);
        var wrist=b.Grip+w*mu+enter*u-leave*v;
        float turn=b.Angle+r*mu+up*u-down*v;
        return new WetPoint(wrist,turn,b.Reach+(c.Reach-b.Reach)*t);
    }

    static V EdgeRay(WetPoint dot,Basis basis)=>
        basis.X*MathF.Cos(dot.Angle)+basis.Y*MathF.Sin(dot.Angle);

    int LaySteel(ImmediateMesh mesh,Color tint,bool close,out float length)
    {
        length=0;
        if(inkCount<2 || writing)return 0;
        var basis=camera.GlobalBasis;
        for(int j=1;j<inkCount;j++)
        {
            var a=inkPins[j-1];
            var b=inkPins[j];
            length+=(b.Grip+EdgeRay(b,basis)*b.Reach).DistanceTo(a.Grip+EdgeRay(a,basis)*a.Reach);
        }
        if(length<.025f)return 0;
        // Cross, lift, quick waist return, weighted finish. There is only
        // one bright strand; any broad ink lies INSIDE the moving blade.
        float limit=stroke.Rank switch
        {
            1=>.112f,
            2=>.148f,
            3=>.098f,
            _=>stroke.Heavy ? .207f:.183f
        };
        // Broaden inward from the recorded edge; never enlarge damage or
        // paint an extra invented arc through cover on a miss.
        bool snow=SnowSlice && !close;
        bool stamp=snow && (stroke.Heavy || stroke.Final);
        float brush=stamp?2.14f:snow?1.42f:1;
        float width=Math.Clamp(length*.128f,.027f,limit)*brush*(close ? .48f:1f);
        float strength=close ? .25f:stroke.Count>0 ? .71f:.43f;
        var paint=Ink(Colors.White);
        int strips=!close && length>.19f && stroke.Count>0?2:1;
        for(int band=0;band<strips;band++)
        {
            bool bright=band!=0;
            mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip,paint);
            var hue=bright?new Color("ece8df"):tint;
            for(int j=0;j<inkCount-1;j++)
            for(int k=j==0?0:1;k<=6;k++)
            {
                float at=k/6f;
                float phase=(j+at)/(inkCount-1);
                var pin=WetAt(inkPins.AsSpan(0,inkCount),j,at);
                var outward=EdgeRay(pin,basis);
                var edge=pin.Grip+outward*pin.Reach;
                float taper=MathF.Sin(Mathf.Pi*phase);
                float breadth=(bright ? .031f*brush:width)*MathF.Max(0,taper);
                float density=(bright ? .53f:strength)*(.15f+.85f*phase);
                mesh.SurfaceSetColor(new Color(hue,density));
                mesh.SurfaceAddVertex(edge);
                mesh.SurfaceSetColor(new Color(hue,0));
                mesh.SurfaceAddVertex(edge-outward*breadth);
            }
            mesh.SurfaceEnd();
        }
        return strips;
    }

    void ShowSteel(Color tint,bool close)
    {
        var mesh=new ImmediateMesh();
        int strips=LaySteel(mesh,tint,close,out var length);
        if(strips==0)
        {
            mesh.Dispose();
            return;
        }
        var wake=new MeshInstance3D { Mesh=mesh,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        float span=stroke.Rank switch { 1=>.078f, 2=>.090f, 3=>.067f, _=>.109f };
        if(SnowSlice && !close)span*=stroke.Heavy || stroke.Final?1.45f:1.18f;
        var fade=FadeTransient(wake);
        Animate(wake,span,t=>fade.Set(t*t));
        if(swordTape && !wallPass)
            GD.Print(FormattableString.Invariant(
                $"WAKE id={loomNumber} t={clockTick} rank={stroke.Rank} pins={inkCount} live={stroke.Count} thin={(close?1:0)} bands={strips} reach={length:F3} ms={span*1000:F1}"));
    }
}
