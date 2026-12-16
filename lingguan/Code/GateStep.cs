using Godot;

// The ground owns two feet; the art owns hip, knee and separate greave
// cards. Measurements are in unflipped source pixels on projected paving.
// walked is voluntary motion in metres, never crowd or recoil displacement.
internal struct GateStep
{
    internal static readonly Vector2 HomeA=new(68,554),HomeB=new(513,574);
    internal static readonly Vector2 HipA=new(176,375),HipB=new(358,402);
    internal static readonly Vector2 KneeA=new(118,440),KneeB=new(435,465);
    static readonly Vector2 Centre=new(285,569);
    internal const float HalfMetres=.538f;

    public Vector2 A,B,Air,Chest,Cloth;
    public bool IndependentLeg,SupportA;
    public int Transfers;
    public Vector2 DrawA=>HomeA+A-Vector2.Down*(28*Air.X);
    public Vector2 DrawB=>HomeB+B-Vector2.Down*(28*Air.Y);
    public Vector2 GroundA=>HomeA+A;
    public Vector2 GroundB=>HomeB+B;
    bool active,swap;
    Vector2 worldA,worldB,from,right,dir,previousOrigin;
    float distance;
    public void Move(Vector2 origin,Vector2 delta,float walked,float dt)
    {
        if(!IndependentLeg)
        {
            if(walked<.00001f || delta.LengthSquared()<.0001f)return;
            // Seed from the visible fighting stance before the root advances.
            worldA=origin-delta+HomeA;
            worldB=origin-delta+HomeB;
            dir=delta.Normalized();
            right=Vector2.Right;
            SupportA=(worldA-worldB).Dot(dir)>=0;
            IndependentLeg=true;
            previousOrigin=origin-delta;
        }
        // Scripted relocation/restart does not ask a leg to reach off page.
        // Normal avoidance and hits are orders of magnitude smaller.
        if(origin.DistanceSquaredTo(previousOrigin)>270*270)
        {
            this=default;
            return;
        }
        Cloth=Cloth.Lerp(Chest,Mathf.SmoothStep(0,.17f,dt));
        if(walked<.00001f || delta.LengthSquared()<.0001f)
        {
            Settle(dt);
            HoldGround(origin);
            return;
        }
        var toward=delta.Normalized();
        dir=dir.Rotated(Math.Clamp(Mathf.AngleDifference(dir.Angle(),toward.Angle()),-dt*11f,dt*11f));
        var lateral=new Vector2(-dir.Y,dir.X);
        if(lateral.Dot(right)<0)lateral=-lateral;
        right=right.Lerp(lateral,Math.Min(1,dt*11)).Normalized();

        if(!active || swap)
        {
            if(swap)SupportA=!SupportA;
            if(!active)distance=0;
            else distance=Math.Max(0,distance-HalfMetres);
            from=SupportA?worldB:worldA;
            active=true;swap=false;
        }

        distance+=walked;
        float phase=Math.Clamp(distance/HalfMetres,0,1);
        // Place the foot ahead of the body at the predicted touchdown.
        // A turn retargets only the airborne side; neither crowd corrections
        // nor scene FPS accelerate the physical gait.
        float units=delta.Length()/Math.Max(.00001f,walked);
        float preview=(Math.Max(0,HalfMetres-distance)+.28f)*units;
        var goal=origin+Centre+dir*preview+(right*new Vector2(52,29))*(SupportA?1:-1);
        var support=SupportA?worldA:worldB;
        float reach=Mathf.SmoothStep(0,1,phase);
        var flying=from.Lerp(goal,reach);
        float lift=MathF.Sin(Mathf.Pi*phase)*1.05f;
        if(phase>=1){lift=0;swap=true;Transfers++;}
        // Passing toe arcs around the one loaded foot, never through it.
        float clearance=flying.DistanceTo(support);
        if(lift>.04f && clearance<34)
        {
            var away=flying-support;
            if(away.LengthSquared()<.0001f)away=right*(SupportA?1:-1);
            flying=support+away.Normalized()*34;
        }
        if(SupportA){worldB=flying;Air=new(0,lift);}
        else {worldA=flying;Air=new(lift,0);}
        Chest=new Vector2((SupportA?1:-1)*lift,lift*.98f);
        HoldGround(origin);
    }

    void Settle(float dt)
    {
        // Brake where the last shadow is: only the airborne heel drops.
        // Neither supporting boot is dragged to a canned wide attack stance.
        if(active && swap)SupportA=!SupportA; // last touchdown already happened
        active=swap=false;distance=0;
        Air=Air.MoveToward(Vector2.Zero,dt*8.6f);
        Chest=Chest.MoveToward(Vector2.Zero,dt*9f);
        if(Air==Vector2.Zero && Chest==Vector2.Zero)
            Cloth=Cloth.MoveToward(Vector2.Zero,dt*12f);
    }

    internal Vector2 Origin=>previousOrigin;
    internal void HoldGround(Vector2 origin)
    {
        if(!IndependentLeg)return;
        previousOrigin=origin;
        A=worldA-origin-HomeA;B=worldB-origin-HomeB;
    }

    internal static Vector2 Knee(Vector2 foot,bool left)
    {
        var hip=left?HipA:HipB;
        var trace=left?KneeA:KneeB;
        var home=left?HomeA:HomeB;
        var span=foot-hip;
        var bend=new Vector2(span.Y,-span.X).Normalized()*(left?-28f:28f);
        var joint=hip+.50f*span+bend-Vector2.Down*10f;
        return trace.Lerp(joint,Mathf.SmoothStep(3,128,foot.DistanceTo(home)));
    }
}

public partial class Footing
{
    GateStep march;
    internal GateStep LoadSample=>march;

    Vector2 MarchOrigin()
    {
        var view=Figure.GlobalBasis;
        float sign=Figure.FlipH?-1:1;
        return new Vector2(sign*view.X.Dot(GlobalPosition),-view.Y.Dot(GlobalPosition))/Figure.PixelSize;
    }

    void SendMarch()
    {
        rearStep=march.A;frontStep=march.B;shoeLift=march.Air;
        var motion=new Vector4(rearStep.X,rearStep.Y,frontStep.X,frontStep.Y);
        var lag=new Vector4(march.Cloth.X,march.Cloth.Y,shoeLift.X,shoeLift.Y);
        float sign=Figure.FlipH?-1:1;
        wash.SetShaderParameter("offsets",motion);
        wash.SetShaderParameter("tread_lag",lag);
        wash.SetShaderParameter("tread_pad",march.IndependentLeg?new Vector2(sign*Figure.PixelSize,94):Vector2.Zero);
        wash.SetShaderParameter("boot_active",march.IndependentLeg?1f:0f);
        if(!march.IndependentLeg)return;
        var a=march.DrawA;var b=march.DrawB;
        var ka=GateStep.Knee(a,true);var kb=GateStep.Knee(b,false);
        wash.SetShaderParameter("boot_a",new Vector4(ka.X,ka.Y,a.X,a.Y));
        wash.SetShaderParameter("boot_b",new Vector4(kb.X,kb.Y,b.X,b.Y));
        wash.SetShaderParameter("boot_depth",march.GroundA.Y>march.GroundB.Y?1f:0f);
    }

    internal Vector2 PlantGeneral(Vector3 travel,float dt)
    {
        float sign=Figure.FlipH?-1:1;
        var view=Figure.GlobalBasis;
        var delta=new Vector2(sign*travel.Dot(view.X),-travel.Dot(view.Y))/Figure.PixelSize;
        march.Move(MarchOrigin(),delta,travel.Length(),dt);
        SendMarch();
        return march.Chest;
    }

    internal void ProjectMarch()
    {
        if(!march.IndependentLeg)return;
        // Separation changes drawing offsets, but doesn't change either
        // ground pin or advance the distance clock.
        var origin=MarchOrigin();
        if(origin==march.Origin)return;
        march.HoldGround(origin);
        SendMarch();
    }
}
