using Godot;
using V=Godot.Vector3;

public partial class Game
{
    LoomStage? loom;
    double loomTime, loomRun, loomPain, loomWake;
    float loomRate, stepBlend, loomDashAt;
    bool loomWalking, loomSliding, wakeOnRestart;
    int loomSteps;
    bool pressHeel,previousPress;
    double lastHeel;
    V loomAim=V.Back;
    V loomTip;
    double cutEpoch;
    int loomNumber;

    void OpenLoom()
    {
        loom=new LoomStage(this,body);
        if(body.MaterialOverride is ShaderMaterial ink)ink.SetShaderParameter("court_ink",1f);
        if(swordTape || swordVerifying)
            for(int i=0;i<4;i++)
            {
                var m=loom.Marks[i];
                GD.Print(FormattableString.Invariant(
                    $"SCOREMARK rank={i+1} duration={m.Length:F7} wind=0 release={m.Draw:F7} strike={m.Contact:F7} from_release_ms={(m.Contact-m.Draw)*1000:F3}"));
            }
    }
    void ResetLoom()
    {
        loom!.Reset();
        loomTime=loomRun=0;
        loomPain=-1;
        loomWake=wakeOnRestart?0:-1;
        wakeOnRestart=false;
        loomWalking=loomSliding=false;
        loomRate=stepBlend=loomDashAt=0;loomAim=V.Back;
        loomSteps=loomNumber=0;
        lastHeel=-1;pressHeel=previousPress=false;
    }
    void AdvanceLoom(float dt,V stride,V intent,bool sliding)
    {
        loomTime+=dt;
        pressHeel=false;
        loomSliding=sliding;
        if(sliding)loomPain=-1;
        // The root advances only in SwordStep. The rig's two landing events
        // depend on how far the player travelled under her own control.
        bool wasRunning=loomWalking;
        loomWalking=!sliding && stride.LengthSquared()>.0000001f &&
            heroForce.LengthSquared()<.000001f && loomTime-loomPain>=.31;
        loomRate=loomWalking?stride.Length()/dt/6.5f:0;
        bool prepared=stepBlend>.001f;
        float blend=loomWalking ? 1 : 0;
        if(impactTicks<=0 || sliding)stepBlend=Mathf.MoveToward(stepBlend,blend,dt*(sliding?60:13));
        if(!loomWalking)return;
        bool launchStep=!wasRunning && !prepared;
        double before=loomRun;
        if(launchStep)before=loomRun=sword.Active?0:loom!.LaunchPhase(stride.Normalized());
        loomRun+=loomRate*dt;
        const double half=LoomStage.Period*.5;
        int previous=(int)Math.Floor(before/half);
        int now=(int)Math.Floor(loomRun/half);
        if(intent.Dot(stride)<=.00001f || hp<=0)return;
        // The strike has its own load. Do not play a running toe-off
        // underneath it just because the distance counter wrapped.
        if(sword is LoomClock blade && blade.Active && (blade.Rank<4 || blade.Age<.31))
        {
            pressHeel=sword.Contact;
            return;
        }
        if(launchStep || previous!=now)NoteHeel((now&1)==0,false);
    }
    void NoteHeel(bool left,bool cut)
    {
        // A landing is sound, not a hit. A wall, knockback, standstill,
        // or background view of a turn has no authority to emit one.
        if((cut || previousPress) && loomTime-lastHeel<.105)return;
        lastHeel=loomTime;previousPress=cut;
        loomSteps++;
        bool dust=cut || (loomSteps&2)!=0;
        Note(left ? dust?Cue.DustL:Cue.SoleL : dust?Cue.DustR:Cue.SoleR);
        if(swordTape)
            GD.Print(FormattableString.Invariant(
                $"HEEL t={clockTick} foot={(left?"L":"R")} arc={loomRun:F6} speed={loomRate:F4} brace={(cut?1:0)}"));
    }
    void NoteLoom()
    {
        if(!swordTape || wallPass || sword is not LoomClock clock || !clock.Active)return;
        var mark=loom!.Marks[sword.Rank-1];
        if(clock.Started)
        {
            cutEpoch=loomTime-clock.Age;
            loomNumber++;
        }
        void Emit(string state,double scheduled)
        {
            GD.Print(FormattableString.Invariant(
                $"CUT id={loomNumber} rank={sword.Rank} state={state} t={clockTick} expected={cutEpoch+scheduled:F7} observed={loomTime:F7} age={clock.Age:F7} face={loom.Face} pose={loom.SampleTime:F7} armAge={loom.ArmAge:F7} hits={stroke.Count}"));
        }
        if(clock.Started)Emit("wind",0);
        if(clock.Sweeping)Emit("release",mark.Draw);
        if(clock.Contact)Emit("strike",mark.Contact);
    }

    static readonly string[] Cuts=["idle","attack1","attack2","attack3","attack4"];
    void DrawLoom()
    {
        var stage=loom!;
        bool lost=phase==Phase.End && !won;
        bool standing=loomTime-loomWake<.56 && !loomWalking && !sword.Active && !loomSliding;
        if(!standing)loomWake=-1;
        bool hit=loomTime-loomPain<.31 && !sword.Active && !loomSliding;
        string action=lost?"fall":loomSliding?"dash":sword.Active?Cuts[sword.Rank]:
            hit?"hit":standing?"rise":loomWalking?"run":"idle";
        loomAim=sword.Active?facing:loomSliding?dashDir:loomWalking?stepAxis:look;
        if(loomAim.LengthSquared()<.001f)loomAim=V.Back;
        stage.Select(action,loomAim,loomTime,sword.Active,sword.Started,sword.Heavy);
        if(sword is LoomClock cut && sword.Contact && stroke.Count>0)
            stage.CatchStroke(cut.Age,stroke.Rank,stroke.Heavy,stroke.Armour);
        body.Rotation=camera.Rotation;
        body.Transparency=.08f*knee;
        body.Modulate=invulnerable>0 && protection!=Protection.Wound
            ?new Color(.87f,1.025f,1.035f):Colors.White;
        SampleLoom(0,true);
        if(pressHeel && hp>0 && stage.LoadFoot>0)NoteHeel(stage.LoadFoot==1,true);
        pressHeel=false;
        var edge=stage.Tip;
        loomTip=body.ToGlobal(new V(edge.X-256,LoomStage.Pivot-edge.Y,0)*body.PixelSize);
        FollowSteel(stage,loomTip);
        NoteLoom();
    }
    void SampleLoom(double ahead,bool commit=false)
    {
        if(loom is not { } layer || sword is not LoomClock projection)return;
        double sample=layer.Action switch
        {
            "run"=>(loomRun+ahead*loomRate)%LoomStage.Period,
            "dash"=>Math.Clamp(loomDashAt+ahead,0,.17),
            "hit"=>Math.Min(.31,loomTime-loomPain+ahead),
            "fall"=>Math.Min(.63,finishAge+ahead),
            "rise"=>Math.Min(.56,loomTime-loomWake+ahead),
            "idle"=>(loomTime+ahead)%1.48,
            _=>projection.Project(SnowSlice && impactTicks>0?0:ahead)
        };
        var pain=Mathf.SmoothStep(.008f,.20f,bruise);
        double cycle=(loomRun+ahead*loomRate)%LoomStage.Period;
        layer.Sample(loomTime+ahead,sample,loomAim,sling,brake,launch,pain*hitSide,
            cycle,stepAxis,stepBlend,hero.Position,loomRate,commit);
        SampleRain(layer,ahead,commit);
        ((Footing)hero).WindStep(new Vector4(0,0,1,1),layer.Right,layer.Left,layer.Lift,
            simple?0:Mathf.SmoothStep(.121f,.197f,bruise),hitSide);
    }
    public override void _Process(double delta)
    {
        if(!FrostRoad || loom==null || swordVerifying)return;
        if(paused || phase==Phase.Draft){MeasureLoom();return;}
        // A late render can approach, never overrun, the next physics cue.
        // No input, root translation, damage, score, footsteps or hit prediction here.
        double ahead=Engine.GetPhysicsInterpolationFraction()/Engine.PhysicsTicksPerSecond;
        SampleLoom(ahead);
        SampleGeneral(ahead);
        SampleLantern(ahead);
        SampleJade(ahead);
        MeasureLoom();
    }

    void DashWisps()
    {
        var here=hero.Position+V.Up*.07f;
        if(ThreatNear(here))return;
        V across=new(-dashDir.Z,0,dashDir.X);
        foreach(int edge in new[]{-1,1})
        {
            var start=here+across*(edge*.19f);
            var film=RibbonMesh(start,start-.30f*dashDir+across*.025f,
                start-.75f*dashDir,.035f,new Color(.66f,.77f,.78f,.44f));
            var fade=FadeTransient(film);
            Animate(film,.084f,t=>fade.Set(t));
        }
    }
}
