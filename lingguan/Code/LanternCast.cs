using Godot;

public partial class Game
{
    const float LanternAfter=.55f;
    readonly record struct WispPose(Vector4 Hand,Vector4 Heart,Vector4 Fringe);

    // A hovering carrier has no boot cycle. The pinch leads the hanging lamp;
    // the far hand counters it and the silk catches up after the blow.
    static WispPose RaiseLantern(float time,float wind,float age,float run,float drift,float kickX,float kickY)
    {
        float breath=MathF.Sin(age*3.8f);
        float slip=MathF.Cos(age*4.6f);
        float lift=Mathf.SmoothStep(.03f,.75f,wind);
        float turn=1f-Mathf.SmoothStep(.004f,.226f,time);
        float rise=lift*(1f-turn);
        float drop=turn*Mathf.SmoothStep(-.255f,-.018f,time);
        float catchup=Mathf.SmoothStep(-.525f,-.15f,time);
        float sway=MathF.Sin(17f*time)*catchup*Mathf.SmoothStep(.65f,.84f,wind);
        float late=1f-Mathf.SmoothStep(-.082f,.158f,time);
        float trail=late*Mathf.SmoothStep(-.448f,-.058f,time);
        float handX=6f+20f*rise+8f*drop+5f*slip+kickX*10f;
        float handY=6f*breath-64f*rise+36f*drop+9f*kickY;
        float arc=.046f*slip+.061f*drift-.101f*rise+.108f*drop+.077f*sway;
        arc=Math.Clamp(arc,-.15f,.125f);
        float crown=8f*drift+15f*rise-20f*drop+kickX*15f;
        float chest=6f*breath-12f*rise+17f*drop-6f*run+kickY*11f;
        float stream=9f*MathF.Sin(age*5.2f-1f)-12f*rise+14f*trail;
        float free=9f*slip+29f*rise-35f*drop;
        float fold=11f*MathF.Sin(age*4.3f-2f)-23f*drift-13f*rise+24f*trail;
        float end=13f*MathF.Cos(age*4.1f)+16f*rise-21f*trail;
        float spark=rise*.58f+drop;
        float tassel=10f*slip-11f*drift-24f*sway;
        return new(new(handX,handY,arc,1f),new(crown,chest,free,stream),new(fold,end,spark,tassel));
    }

    static void FlowLantern(Foe f,Godot.Vector3 step,float dt)
    {
        if(dt<=0)return;
        float mirror=f.Body.FlipH?-1:1;
        var drive=new Vector2(step.X*mirror,step.Z)/dt;
        f.HoverLag=f.HoverLag.Lerp(drive,1-MathF.Exp(-6.2f*dt));
        float target=1+f.HoverLag.Length()*.13f;
        f.HoverRise=Mathf.Lerp(f.HoverRise,target,1-MathF.Exp(-8*dt));
    }

    static WispPose LanternPose(Foe f,float ahead)
    {
        // As for the General, project to but never past the next committed
        // release. 1.12 s spans 68 (not 67) full physics steps at 60 Hz.
        float hz=Math.Max(1,Engine.PhysicsTicksPerSecond);
        float edge=Math.Max(0,MathF.Ceiling(f.WindLength*hz-.00001f)/hz-f.WindLength);
        float t=f.Wind>0 ? Math.Max(.00001f,f.Wind+edge-ahead)
            : Math.Max(-LanternAfter,f.LanternFollow-LanternAfter-ahead);
        float u=f.Wind>0 ? 1-Math.Max(0,f.Wind-ahead)/Math.Max(.001f,f.WindLength)
            : f.LanternFollow>0 ? 1 : 0;
        float facing=f.Body.FlipH ? -1 : 1;
        float impulse=Math.Clamp((f.Recoil-ahead)/.15f,0,1);
        var pose=RaiseLantern(t,u,f.WatchAge+f.Life+ahead+.813f*(f.Ordinal+1),f.Moving,
            f.Walking.X*facing*f.Moving,f.HitFrom.X*facing*impulse,f.HitFrom.Z*impulse);
        var trail=f.HoverLag;
        return new(pose.Hand+new Vector4(-5*trail.X,-3*trail.Y,.013f*trail.X,0),
            pose.Heart+new Vector4(4*trail.X,3*trail.Y,0,-5*trail.X),
            pose.Fringe+new Vector4(-14*trail.X,-8*trail.Y,0,7*trail.X));
    }

    static void LanternStroke(Foe f,ShaderMaterial ink,float ahead)
    {
        var pose=LanternPose(f,ahead);
        ink.SetShaderParameter("wisp_hand",pose.Hand);
        ink.SetShaderParameter("wisp_heart",pose.Heart);
        ink.SetShaderParameter("wisp_fringe",pose.Fringe);
        float lift=Math.Clamp(17f+10f*f.HoverRise+
            4f*MathF.Sin(3.1f*(f.WatchAge+f.Life+ahead)),11f,26f);
        ink.SetShaderParameter("wisp_air",lift);
    }

    void SampleLantern(double ahead)
    {
        if(phase!=Phase.Battle || ahead<=0)return;
        foreach(var f in foes)
            if(f.Kind==Enemy.Mage && f.Arrival<=0 && f.Hp>0 &&
                f.Body.MaterialOverride is ShaderMaterial ink)
                LanternStroke(f,ink,(float)ahead);
    }
}
