using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Only foot-driven travel advances a step. Separation, a missed dash tip,
    // impact recoil and time spent pushing a wall do not own a planted stride.
    V stepAxis;
    float launch, brake, lastDrive, evadeLoad, mantle, hitSide;
    float finishAge, sling, knee;
    Vector2 lift;
    void ResetWeight()
    {
        launch=brake=lastDrive=evadeLoad=mantle=hitSide=finishAge=sling=knee=0;
        stepAxis=V.Zero;
        lift=Vector2.Zero;
        body.Transparency=0;
    }
    void TurnBody(V intent,float dt)
    {
        if(intent.LengthSquared()<.00001f)return;
        float goal=MathF.Atan2(intent.X,intent.Z);
        float error=Mathf.AngleDifference(playerTurn,goal);
        playerTurn+=Math.Clamp(error,-17.5f*dt,17.5f*dt);
        look=new V(MathF.Sin(playerTurn),0,MathF.Cos(playerTurn));
    }
    void FollowGround(float dt,V stride,V intent,bool sliding)
    {
        float distance=stride.Length();
        float speed=Math.Clamp(distance/(Speed*dt),0,1);
        float seconds=MathF.Max(.0001f,dt);
        travel+=distance;
        var axis=distance>.00001f?stride/distance:stepAxis;
        float phase=travel*Mathf.Tau/StrideLength;
        float step=MathF.Sin(phase), bearing=MathF.Cos(phase);
        float lag=1-MathF.Exp(-18*dt);
        float acceleration=Math.Clamp((speed-lastDrive)/seconds/6,-1,1);
        float braking=intent.LengthSquared()<.001f || intent.Dot(gait)<0 ? Math.Max(0,-acceleration):0;
        launch=Mathf.Lerp(launch,sliding?0:Math.Max(0,acceleration),1-MathF.Exp(-28*dt));
        brake=Mathf.Lerp(brake,sliding?0:braking,1-MathF.Exp(-(braking>brake?28:14)*dt));
        evadeLoad=Mathf.Lerp(evadeLoad,sliding?1:0,1-MathF.Exp(-(sliding?41:19)*dt));
        lean=Mathf.Lerp(lean,speed,lag);
        var old=stepAxis;
        stepAxis=axis;
        float yaw=old.X*axis.Z-old.Z*axis.X;
        // The pelvis picks up the new route first. A sleeve and ribbon retain
        // the old pull when the chest brakes or turns through a right angle.
        sling=Math.Clamp(sling*MathF.Exp(-11*dt)+yaw*lastDrive,-1,1);
        mantle=Mathf.Lerp(mantle,look.X*(lean+.65f*evadeLoad)+.55f*sling,1-MathF.Exp(-9*dt));
        lastDrive=speed;

        float Slide(float limit)=>-limit*MathF.Tanh(step/(limit*Mathf.Tau));
        strideShift=new V(axis.X*Slide(.040f),0,axis.Z*Slide(.0295f))*(StrideLength*lean);
        // Phase zero: the rear foot is supporting; at pi the front foot is.
        // Keep the lifted sole inside the measured ankle/shoe window. Distances
        // are deliberately bounded: a single drawing cannot replace a run sheet.
        float pickup=lean*(1-evadeLoad)*Mathf.SmoothStep(.1f,.8f,MathF.Abs(bearing));
        lift=bearing<0 ? new Vector2(pickup,0):new Vector2(0,pickup);
    }

    void RestAfterFight()
    {
        finishAge=0;
        gait=heroForce=V.Zero;
        ForgetBattleInput();
        impactTicks=0;
        dash=invulnerable=0;
        protection=Protection.None;
        if(won)sword.Finish();
        else sword.Evade();
        foreach(var f in foes)
        {
            RemoveSeal(f);
            f.Warning?.QueueFree();
            f.Warning=null;
            f.Wind=0;
            if(SnowSlice)f.BraceRemaining=0;
        }
        if(SnowSlice && !won)
        {
            // Evade cleared the attack clock. Select the fall before this
            // same frame's render pass can sample the former attack at zero.
            loomWalking=loomSliding=false;loomRate=stepBlend=0;
            DrawLoom();
        }
    }
    void AdvanceAftermath(float dt)
    {
        if(finishAge>1.4f)return;
        finishAge+=dt;
        bruise=MathF.Max(0,bruise-dt);
        if(FrostRoad){loomTime+=dt;loomWalking=loomSliding=false;loomRate=stepBlend=0;}
        if(won)sword.Tick(false,false,false,null,dt);
        else
        {
            knee=Mathf.SmoothStep(.035f,.39f,finishAge);
            foreach(var f in foes)
            {
                if(f.Arrival>0)continue;
                f.ReleaseTime=Math.Max(0,f.ReleaseTime-dt);
                if(f.LanternFollow>0)f.LanternFollow=MathF.Max(0,f.LanternFollow-dt);
                if(f.GeneralFollow>0)f.GeneralFollow=Math.Max(0,f.GeneralFollow-dt);
                f.Moving=Mathf.Lerp(f.Moving,0,1-MathF.Exp(-16*dt));
                f.Flash=f.Recoil=0;
                if(f.Coat is { } coat)
                {
                    TrackWolf(f,coat,V.Zero,dt);
                    PaintWolf(f,coat);
                }
                if(f.Blade is { } guard)
                {
                    TrackGuard(f,guard,V.Zero,dt);
                    PaintGuard(f,guard);
                }
                ShowEnemy(f);
            }
        }
        FollowGround(dt,V.Zero,V.Zero,false);
        DrawSword();
    }
}
