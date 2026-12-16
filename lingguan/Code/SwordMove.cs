using Godot;
using V=Godot.Vector3;

public partial class Game
{
    const float SpritePixel=.00517f, StrideLength=2.42f;
    IStrokeClock sword=new SwordClock();
    V gait, heroForce, look, strideShift;
    float travel, playerTurn, lean, bruise;
    int impactTicks;
    void ResetMotion()
    {
        sword=FrostRoad ? new LoomClock(loom!.Marks) : new SwordClock();
        ForgetBattleInput();
        stroke=default;
        dash=dashCd=skillCd=heavyCd=recovery=invulnerable=wind=stop=travel=playerTurn=lean=bruise=0;
        protection=Protection.None;
        buffered=queued=impactTicks=0;
        pending=null;
        gait=heroForce=strideShift=V.Zero;
        facing=look=V.Back;
        ResetWeight();
        if(FrostRoad)ResetLoom();
        DrawSword();
    }

    void SwordStep(float dt,V move,V aim,bool held,bool assist,int commands,V? gesture,V? heavyGesture=null)
    {
        stroke=default;
        if(FrostRoad)CampReturn(dt);
        if(SnowSlice)ReleaseSnowBrace();
        elapsed+=dt;if(noticeTicks>0)noticeTicks--;
        dashCd-=dt;heavyCd-=dt;skillCd-=dt;invulnerable-=dt;bruise-=dt;
        var nearest=Nearest(hero.Position);
        if(assist&&nearest!=null)
        {
            aim=hero.Position.DirectionTo(nearest.Position);
            held|=hero.Position.DistanceTo(nearest.Position)<2.45f;
        }
        if(aim.LengthSquared()<.01f)aim=look;
        // Consume even on rejection. A cooling dodge must not turn
        // a different press (or survive until the cooldown finishes).
        var requestedDash=evadeBearing;
        evadeBearing=null;
        bool evaded=(commands & Evade)!=0 && dashCd<=0;
        if(evaded)
        {
            if(sword.Winding && sword.Heavy)heavyCd=0;
            sword.Evade();
            if(FrostRoad)jadeCharges=1;
            dashGesture=dashHeavyGesture=null;
            buffered=0;
            impactTicks=0;
            dash=.17f;dashCd=1.45f;
            dashDir=requestedDash??(move==V.Zero?aim:move);
            Protect(Protection.Dodge,.267f);
            Note(Cue.Dodge);
        }
        V old=hero.Position;
        bool sliding=dash>0;
        if(sliding)
        {
            if(!simple && !swordVerifying && (int)(dash*60)%3==0)
            {
                if(FrostRoad)DashWisps();else Trail();
            }
            float burst=FrostRoad?Math.Min(dash,dt):dt;
            loomDashAt=.17f-dash;
            dash=MathF.Max(0,dash-dt);
            gait=dashDir*Speed*.48f;
            hero.Position=Limits(hero.Position+dashDir*19f*burst);
            TurnBody(dashDir,dt);
            // No stale queued strikes after an interrupted windup. Only remember
            // a new press made near the end of this dodge.
            // The command is read one tick AFTER the last dash sample.
            // Counting just the remaining distance adds a phantom tenth tick.
            if(SnowSlice?(1+MathF.Ceiling(dash/dt))*dt<=.1500001f:dash<.074f)
            {
                if((commands&Cut)!=0 && (buffered&Cut)==0)dashGesture=gesture;
                if((commands&Crush)!=0 && (buffered&Crush)==0)dashHeavyGesture=heavyGesture??gesture;
                buffered|=commands&(Cut|Crush|Skill);
            }
        }
        else
        {
            // Decide which captured bearing to consume *after* cooldown.
            // A rejected heavy may neither steal nor suppress a valid cut.
            bool preferHeavy=((commands|buffered)&Crush)!=0 && heavyCd<=0;
            if(preferHeavy)gesture=(buffered&Crush)!=0?dashHeavyGesture:heavyGesture??gesture;
            else if((buffered&Cut)!=0)gesture=dashGesture;
            commands|=buffered;buffered=0;dashGesture=dashHeavyGesture=null;
            if(SnowSlice && sword is LoomClock clock)
                clock.SnowTick(held,(commands&Cut)!=0,preferHeavy,gesture,dt,impactTicks>0);
            else sword.Tick(held,(commands&Cut)!=0,preferHeavy,gesture,dt);
            if(sword.Sweeping)PlayAir();
            if(sword.Started)
            {
                facing=sword.StartAim ?? aim;
                if(sword.Heavy)heavyCd=1.55f;
            }
            bool committed=sword is LoomClock live?live.Active && !live.Recovering:sword.Active && sword.Frame<13;
            var intent=committed?facing:move==V.Zero?aim:move;
            TurnBody(intent,dt);
            float drive=!committed?1f:sword.Winding ? .68f:.41f;
            // Hit stop lives inside the contact pose, not on the world clock.
            // Mobs, guard expiry, telegraphs and input buffers remain live.
            if(impactTicks>0){drive=0;}
            float accel=move==V.Zero?54:move.Dot(gait)<0?51:34;
            gait=gait.MoveToward(move*Speed*drive,dt*accel);
            if(impactTicks<=0)hero.Position=Limits(hero.Position+gait*dt);
            else if(!SnowSlice)impactTicks--;
            if(SnowSlice && sword is LoomClock cut)SnowDrive(cut,dt,move);
            if((commands&Skill)!=0 && skillCd<=0)
            {
                skillCd=7;Protect(Protection.Skill,.18f);Note(Cue.Rain);
                if(FrostRoad){skillUses++;BeginRain(dt);RoadRecord("skill");}
                bool styled=FrostRoad && CampaignActive;
                if(styled)BeginBuildSkill();
                float radius=styled?bloom.RainRadius:Bloom.PlainRadius;
                foreach(var f in foes.Where(f=>RainReaches(f,hero.Position,radius)))
                {
                    float before=f.Hp;
                    if(!FrostRoad && !simple && !swordVerifying)RainBlade(f.Position,f.Ordinal);
                    Hurt(f,SnowSlice?NightFlightDamage:styled?bloom.RainDamage:128,hero.Position.DirectionTo(f.Position));
                    if(FrostRoad)MarkRain(f,before-f.Hp);
                    if(styled && before>f.Hp)
                    {
                        if(SnowSlice)NightRecordFlight(f,before);
                        BuildSkillHit(f);
                    }
                }
                if(styled)EndBuildSkill(paidDrops);
            }
            if(sword.Contact)Swing(sword.Heavy?Heavy:Light);
        }
        // Measure self-propelled steps before the incoming hit can move the root.
        V stride=sliding?V.Zero:hero.Position-old;
        if(CampaignActive && (CampaignBattle==1 || CampaignBattle==2 && evaded))LearnOpening(stride,!sliding && sword.Started,evaded);
        FollowGround(dt,stride,move,sliding);
        if(FrostRoad)AdvanceLoom(dt,stride,move,sliding);
        hero.Position=Limits(hero.Position+heroForce*dt);
        heroForce=heroForce.MoveToward(V.Zero,dt*46);
        foreach(var f in sentries)HoldPost(f,dt);
        foreach(var f in foes)if(f.Hp>0)Advance(f,dt);
        Separate();
        DrawSword();
        if(stroke.Rank>0 && !simple && !swordVerifying)BrushWake();
        Cleanup();
        Glide(dt);SortActors();ClearRound(dt);
    }

    void DrawSword()
    {
        if(FrostRoad){DrawLoom();return;}
        int n=knee>.001f?16:sword.Frame;
        body.FlipH=false;
        body.Texture=swordFrames[n-1];
        body.RegionEnabled=true;body.RegionRect=new Rect2(0,0,512,512);
        body.Offset=new Vector2(0,196);
        body.PixelSize=SpritePixel;
        float take=sword.Active&&n<13?1f:0;
        float phase=travel*MathF.Tau/StrideLength;
        float rise=(1-MathF.Cos(2*phase))*.013f*lean;
        float brace=take>0 && sword.Winding ? .02f+.035f*sword.FramePhase : 0;
        // Avoid sliding the whole sprite up and down. Rotation and compression
        // hinge on (256,452); the landing boots keep independent contact shadows.
        float pain=Mathf.SmoothStep(.006f,.173f,bruise);
        float leanInto=.064f*lean+.058f*launch+.15f*evadeLoad+.074f*take;
        float angle=-leanInto*look.X+brake*.078f*stepAxis.X+.028f*sling
            -.137f*hitSide*pain-.137f*knee;
        float down=brace+.126f*brake+.181f*evadeLoad+.074f*pain+.29f*knee;
        body.Rotation=camera.Rotation+new V(0,0,angle);
        body.Scale=new V(1+down*.16f,1+rise-down,1);
        body.Position=V.Zero;
        body.Transparency=.18f*knee;
        body.Modulate=invulnerable>0 && protection!=Protection.Wound
            ? new Color(.87f,1.025f,1.035f) : Colors.White;
        var offset=new Vector2(strideShift.X,strideShift.Z*.88295f)/SpritePixel;
        float movement=Math.Clamp(lean+.40f*evadeLoad,0,1);
        ((Footing)hero).SwordStep(n,offset,lift,movement,phase,look.X,mantle,
            simple?0:Mathf.SmoothStep(.121f,.197f,bruise),hitSide);
    }
}
