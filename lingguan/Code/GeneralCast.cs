using Godot;

public partial class Game
{
    // The shadow and the attack footprint stay with the actor. Only the
    // original portrait bends. GeneralFollow is cosmetic only: it does not
    // hold a second hit window or keep an enemy from moving.
    const float FollowThrough=.4f;

    readonly record struct CastInk(Vector4 Chest,Vector4 Sleeve,Vector2 Push);

    static CastInk GeneralPose(Foe f,float ahead)
    {
        bool disc=f.Mark.Round;
        float sign=f.Body.FlipH ? -1 : 1;
        // The same committed fan chooses the hand path even when a player
        // crosses underneath during the wind-up. Never turn after the tell.
        float goal=f.Mark.Forward.X*sign;
        bool backhand=!disc && goal>.115f;
        float rate=Math.Max(1,Engine.PhysicsTicksPerSecond);
        // Wind is in seconds. ReleaseThreat resolves at the first physics
        // boundary on/after zero. E.g. .87 s is tick 53, not tick 52.
        float align=Math.Max(0,MathF.Ceiling(f.WindLength*rate-.00001f)/rate-f.WindLength);
        float t=f.Wind>0 ? Math.Max(.00001f,f.Wind+align-ahead)
            : Math.Max(-FollowThrough,f.GeneralFollow-FollowThrough-ahead);
        float u=f.Wind>0 ? 1-Math.Max(0,f.Wind-ahead)/Math.Max(.001f,f.WindLength) : 1;
        float wind=Mathf.SmoothStep(.05f,.602f,u);
        float reach=Math.Clamp(1-t/(disc ? .376f : .311f),0,1);
        float draw=reach*reach*(2.38f-1.38f*reach);
        float recover=Mathf.SmoothStep(-.363f,-.044f,t);
        float shoulder=(1-Mathf.SmoothStep(.012f,disc ? .31f : .273f,t))*
            Mathf.SmoothStep(-.348f,-.022f,t);
        float raised=disc ? -.52f : backhand ? .69f : .15f;
        float low=disc ? .575f-.068f*goal : backhand ? .08f : .81f;
        float elbow=(raised*wind*(1-shoulder)+low*shoulder)*Mathf.SmoothStep(-.36f,-.058f,t);
        float ready=disc ? -1.47f : backhand ? 2.23f : -.345f;
        float impact=disc ? 1.387f-.465f*goal : backhand ? .142f : 2.57f;
        float arc=ready*wind*(1-draw)+impact*draw*recover;
        float turn=1-Mathf.SmoothStep(.037f,disc ? .288f : .249f,t);
        float coil=wind*(1-turn)*(backhand ? -.72f : 1);
        float fall=turn*Mathf.SmoothStep(-.284f,-.028f,t)*(backhand ? -.49f : 1);
        float press=wind*(1-Mathf.SmoothStep(.167f,.61f,u));
        var chest=new Vector4(coil,fall,press,1);

        // Constrain the projected silhouette to this page, including the tip
        // when recoiling. The hand and the edge share the same moving wrist.
        float pulse=Math.Clamp((f.Recoil-(SnowBrace(f)>0?0:ahead))/.15f,0,1);
        var push=new Vector2(f.HitFrom.X*sign,f.HitFrom.Z)*pulse;
        bool fixedFeet=f.Wind>0 || f.Stun>0 || Mathf.SmoothStep(0,.24f,f.ReleaseTime)>.24f;
        float walk=fixedFeet ? 0 : MathF.Sin(f.Stride)*f.Moving;
        float gx=346+8*MathF.Cos(f.Angle)*sign-6*walk+17*push.X+
            (disc ? 11 : 22)*coil-(disc ? 18 : 30)*fall;
        float gy=237+3*MathF.Sin(f.Angle)-7*Math.Abs(walk)+11*push.Y+
            (disc ? -19 : 9)*coil+(disc ? 21 : 12)*fall+36*press;
        var grip=new Vector2(gx,gy)+new Vector2(99,114).Rotated(elbow);
        float foreshorten=Math.Max(0,MathF.Sin(arc+.342f));
        float span=1-.383f*foreshorten*foreshorten-.055f*Mathf.SmoothStep(0,.117f,-t)*
            Mathf.SmoothStep(-.33f,-.218f,t);
        float c=MathF.Cos(arc),s=MathF.Sin(arc);
        void Fit(float x,float y)
        {
            if(c>.10f)span=Math.Min(span,(686-grip.X+y*s)/(x*c));
            if(s>.10f)span=Math.Min(span,(579-grip.Y-y*c)/(x*s));
            if(s<-.10f)span=Math.Min(span,(grip.Y-4+y*c)/(-x*s));
        }
        Fit(244,90);Fit(162,119);Fit(97,-25);Fit(231,61);
        return new(chest,new Vector4(elbow,arc,Math.Clamp(span,.5f,1),1),push);
    }

    static void GeneralStroke(Foe f,ShaderMaterial ink,float ahead)
    {
        var cast=GeneralPose(f,ahead);
        ink.SetShaderParameter("cast_body",cast.Chest);
        ink.SetShaderParameter("cast_limb",cast.Sleeve);
        ink.SetShaderParameter("action",new Vector2(Math.Abs(cast.Chest.X),Math.Abs(cast.Chest.Y)));
        ink.SetShaderParameter("force",cast.Push);
    }

    void SampleGeneral(double ahead)
    {
        SampleGuardInk(ahead);
        if(road!=Road.General || ahead<=0)return;
        foreach(var f in foes)
        {
            if(PaintNightWarden(f,ahead))continue;
            if(f.Boss && f.Arrival<=0 && f.Hp>0 && (f.Wind>0 || f.GeneralFollow>0 || f.Recoil>0) &&
                f.Body.MaterialOverride is ShaderMaterial ink)
                GeneralStroke(f,ink,(float)ahead);
        }
    }
}
