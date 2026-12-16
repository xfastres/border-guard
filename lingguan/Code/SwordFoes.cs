using Godot;
using V = Godot.Vector3;

public partial class Game
{
    static readonly V[] Entries=[new(2.75f,0,2.55f),new(4.65f,0,1.1f),
        new(-3.8f,0,.1f),new(-4.3f,0,4.1f),new(4.45f,0,-3.4f)];
    static float Pad(Foe f)=>f.Boss ? .83f:f.Kind==Enemy.Wolf ? .39f:.46f;
    // Arm the caster within her own reach after her approach, not inside
    // the hero's standing E. One open sidestep can still catch the pack.
    static V CinderBank(Road site)=>site==Road.Escort
        ? new V(7.66f,0,-2.24f) : new V(-7.16f,0,3.50f);
    void Arrive(Foe f,Road? post=null,int slot=0)
    {
        f.Post=post;
        f.Ordinal=post.HasValue?slot:nextEnemy++;
        Road site=post??road;
        f.Siege=false;
        f.Arrival=f.Boss ? .82f:.44f+.12f*f.Ordinal;
        var entry = f.Boss ? new V(hero.Position.X>8?-3.35f:3.35f,0,hero.Position.Z>4?-2.35f:2.35f)
            : Entries[f.Ordinal%Entries.Length];
        if(FrostRoad)
        {
            // Inset entrances on the stone itself, not through the rail.
            if(f.Boss)entry=new V(3.63f,0,1.75f);
            else if(f.Kind==Enemy.Mage && (site is Road.Watch or Road.Escort))entry=CinderBank(site);
            else if(site==Road.Escort)entry=f.Ordinal switch {
                0=>new V(3.4f,0,-2.3f),1=>new V(-3.75f,0,-3.78f),
                2=>new V(2.8f,0,2.51f),3=>new V(-4.37f,0,.72f),
                _=>new V(4.16f,0,-.27f) };
        }
        var anchor=post switch {
            Road.Watch=>Outpost,Road.Escort=>Fork,Road.General=>Arch,_=>hero.Position };
        if(CampaignActive && post.HasValue){anchor=campaignAnchor;entry=f.Position-anchor;}
        f.Home=f.Position=Limits(entry+anchor);
        f.Angle=MathF.Atan2(-entry.Z,-entry.X);
        f.Body.FlipH=entry.X<0; // Guard faces its station on load, not the passer-by.
        f.Body.PixelSize*=f.Boss ? .76f:.735f;
        f.Body.Rotation=camera.Rotation;
        if(!FrostRoad){f.Body.Hide();f.Node.Hide();}
        if(FrostRoad)RetinueInk(f);
        ((Footing)f.Node).UseEnemy((int)f.Kind);
        if(FrostRoad && f.Body.MaterialOverride is ShaderMaterial court)
        {
            court.SetShaderParameter("court_ink",1f);
            if(f.Boss)court.SetShaderParameter("boot_art",wardenWalk ??
                throw new InvalidOperationException("Missing warden stride art"));
        }
        f.Stride=.53f*f.Ordinal;
        if(FrostRoad && f.Kind==Enemy.Wolf)
        {
            f.Coat=new Hound(f.Angle,(4+5*f.Ordinal)%16);
            PaintWolf(f,f.Coat);
        }
        if(FrostRoad && f.Kind==Enemy.Soldier)
        {
            f.Blade=new GuardClip(f.Angle,(8+5*f.Ordinal)&15);
            PaintGuard(f,f.Blade);
        }
        f.Delay=f.Boss?0:.44f;
        if(FrostRoad)
        {
            HoldPost(f,0);
            if(!post.HasValue)StartSeal(f);
            return;
        }
        float radius=Pad(f)*1.18f;
        if(swordVerifying)return;
        for(int j=0;j<3;j++)
        {
            var slit=Band(f.Home+V.Up*.03f,radius,Mathf.Tau*j/3+.08f,1.81f,.041f,
                new Color("c4a47d"),true);
            Animate(slit,f.Arrival,t=>
            {
                slit.Scale=V.One*(1.38f-.47f*t);
                slit.Transparency=t>.92f?Mathf.SmoothStep(.92f,1,t):.22f;
            });
        }
    }

    void Approach(Foe f,float dt)
    {
        if(f.Post.HasValue)return;
        f.GaitTravel=V.Zero;
        f.Fired=false;
        bool pending=f.Arrival>0;
        if(pending)f.Arrival=MathF.Max(0,f.Arrival-dt);
        if(f.Sigil!=null)AdvanceSeal(f);
        if(f.Arrival>0)
        {
            if(FrostRoad)HoldPost(f,dt);
            return;
        }
        if(pending)
        {
            if(FrostRoad)
            {
                f.Body.Scale=V.One;
                f.Body.Modulate=Colors.White;
                RecordPost(f,road,"live");
            }
            else {f.Node.Show();f.Body.Show();}
        }
        f.Life+=dt;
        f.Flash=MathF.Max(0,f.Flash-dt);
        if(SnowBrace(f)==0)f.Recoil=MathF.Max(0,f.Recoil-dt);
        f.Stun=MathF.Max(0,f.Stun-dt);
        f.Delay-=dt;
        if(f.OpenTime>0 && (f.OpenTime-=dt)<=0)OpenCounter(f,0);
        f.ReleaseTime=MathF.Max(0,f.ReleaseTime-dt);
        if(f.LanternFollow>0)f.LanternFollow=MathF.Max(0,f.LanternFollow-dt);
        if(f.GeneralFollow>0)f.GeneralFollow=MathF.Max(0,f.GeneralFollow-dt);
        V stride=V.Zero;
        var goal=hero.Position;
        var dir=f.Position.DirectionTo(goal);
        var angle=MathF.Atan2(dir.Z,dir.X);
        var turn=Mathf.AngleDifference(f.Angle,angle);
        if(f.Wind>0)
        {
            f.Wind-=dt;
            if(f.Wind<=0)
            {
                f.Fired=true;
                ReleaseThreat(f,goal);
                if(FrostRoad && f.Kind==Enemy.Mage)
                {
                    f.LanternFollow=LanternAfter;
                    if(swordTape && !wallPass)
                    {
                        var lamp=LanternPose(f,0);
                        GD.Print(FormattableString.Invariant(
                            $"LANTERN t={clockTick} ord={f.Ordinal} lamp={lamp.Hand.Y:F3} counter={lamp.Heart.Z:F3} inside={f.Mark.Contains(goal)} hp={hp:F0}"));
                    }
                }
                if(FrostRoad && f.Boss)
                {
                    f.GeneralFollow=FollowThrough;
                    // A held frame may be drawn several times. Emit once at the
                    // actual release, never by re-reading the last Fired flag.
                    if(swordTape && !wallPass)
                    {
                        var strokeSample=GeneralPose(f,0).Sleeve;
                        float local=f.Mark.Forward.X*(f.Body.FlipH?-1:1);
                        GD.Print(FormattableString.Invariant(
                            $"CAST t={clockTick} type={(f.Mark.Round?"ground":"cross")} local={local:F6} elbow={strokeSample.X:F3} arc={strokeSample.Y:F3} hp={hp:F0}"));
                    }
                }
            }
            else if(f.Warning?.Mesh is PlaneMesh plane && plane.Material is ShaderMaterial mat)
                mat.SetShaderParameter("progress",SnowMove(f)==NightMove.None?1-f.Wind/f.WindLength:SnowProgress(f));
        }
        else if(SnowBrace(f)==0)
        {
            float swivel=f.Boss?5.4f:8.6f;
            f.Angle+=Math.Clamp(turn,-dt*swivel,dt*swivel);
            f.Position=Limits(f.Position+f.Push*dt);
            f.Push=f.Push.MoveToward(V.Zero,dt*29);
            bool canMove=f.Stun<=0 && f.ReleaseTime<.13f;
            if(canMove && f.Plan.Active)
                stride=EncounterStep(f,goal,turn,dt);
            else if(canMove)
            {
                bool mage=f.Kind==Enemy.Mage;
                float reach=f.Boss?3.65f:mage?7.8f:f.Kind==Enemy.Wolf?1.44f:1.27f;
                float distance=f.Position.DistanceTo(goal);
                bool room=f.Boss || !foes.Any(q=>q!=f && q.Hp>0 && q.Wind>0 && !q.Boss &&
                    (q.Wind>q.WindLength-.135f || q.Position.DistanceTo(f.Position)<Pad(q)+Pad(f)+.09f));
                // Don't fix an inside-the-player spawn by starting a frozen swing.
                if(distance>=Pad(f)+.29f && distance<reach && f.Delay<=0 && room && Math.Abs(turn)<.42f)
                {
                    BeginThreat(f,goal,f.Boss?(Circle(f)?1.04f:.87f):mage?1.12f:.52f);
                }
                else
                {
                    float speed=f.Boss?2.43f:mage?1.84f:f.Kind==Enemy.Wolf?4.46f:2.38f;
                    var forward=Flat(f.Angle);
                    var side=new V(-forward.Z,0,forward.X)*(f.Ordinal%2==0?1:-1);
                    var drift=f.Boss?0:MathF.Sin(2.4f*f.Life+f.Ordinal)*.16f;
                    float close=Math.Clamp((distance-(mage?5.4f:reach*.78f))*1.95f,-.93f,1);
                    if(!f.Boss && f.Delay>.52f && distance<reach+.46f)close=-.72f;
                    float around=!room ? .81f:f.Boss ? .12f:distance<reach+.4f ? .61f:.22f;
                    var motion=forward*close+side*(around+drift);
                    var next=Limits(f.Position+motion.LimitLength(1)*speed*dt);
                    stride=next-f.Position;
                    f.Position=next;
                }
            }
        }
        // Never phase a footstep from knockback or the crowd solver.
        f.GaitTravel=stride;
        float walked=stride.Length();
        if(walked>.00001f)f.Walking=stride/walked;
        f.Stride+=walked*(f.Boss?3.37f:f.Kind==Enemy.Wolf?3.96f:4.82f);
        float drive=Math.Clamp(walked/(dt*1.9f),0,1);
        f.Moving=Mathf.Lerp(f.Moving,drive,1-MathF.Exp(-22*dt));
        if(f.Coat is { } coat)TrackWolf(f,coat,stride,dt);
        if(f.Blade is { } guard)TrackGuard(f,guard,stride,dt);
        ShowEnemy(f,stride,dt);
        if(FrostRoad && swordTape && f.Life<=dt)
            GD.Print($"ENTRY stage={road} t={clockTick} ord={f.Ordinal} kind={f.Kind} ink=live alpha={1-f.Body.Transparency:F3}");
    }

    V FindSpace(Foe self,V anchor,V direction,float step)
    {
        var pos=self.Position;
        var direct=Limits(pos+direction*step);
        if((direct-pos).Dot(direction)>step*.72f)return direct;
        // A failed outward projection on an edge must turn into a bounded
        // tangential step, never a teleport or free displacement of the player.
        var turn=new V(-direction.Z,0,direction.X)*((self.Ordinal&1)==0?step:-step);
        var left=Limits(pos+turn);var right=Limits(pos-turn);
        var tangent=left.DistanceSquaredTo(anchor)>=right.DistanceSquaredTo(anchor)?left:right;
        return tangent.DistanceSquaredTo(anchor)>direct.DistanceSquaredTo(anchor)?tangent:direct;
    }

    void Separate()
    {
        // Advance already consumed the last wind-up tick. Keep both feet
        // on the true release point until this step has also been drawn.
        // Resolve free partners, never move the player across a warning.
        for(int pass=0;pass<3;pass++)
        for(int i=0;i<foes.Count;i++)
        {
            var a=foes[i];
            if(a.Hp<=0 || a.Arrival>0)continue;
            bool aFixed=a.Wind>0 || (FrostRoad && a.Fired) || SnowBrace(a)>0;
            if(!aFixed)
            {
                V delta=a.Position-hero.Position;
                float deficit=Pad(a)+.38f-delta.Length();
                if(deficit>0)
                    a.Position=FindSpace(a,hero.Position,delta==V.Zero?Flat(a.Angle+Mathf.Pi):delta.Normalized(),Math.Min(deficit,.067f));
            }
            for(int j=0;j<i;j++)
            {
                var b=foes[j];
                bool bFixed=b.Wind>0 || (FrostRoad && b.Fired) || SnowBrace(b)>0;
                if(b.Arrival>0 || b.Hp<=0 || (aFixed && bFixed))continue;
                V d=a.Position-b.Position;
                float depth=Pad(a)+Pad(b)+.10f-d.Length();
                if(depth<=0)continue;
                var n=d==V.Zero?Flat((i*7+j)*2.4f):d.Normalized();
                // On the release, skip the attacker's impulse. Do not give
                // its share to a lighter neighbour and catapult that actor.
                float ratio=a.Wind>0?0:b.Wind>0?1:a.Boss ? .22f:b.Boss ? .78f:.5f;
                float shift=Math.Min(depth,.104f);
                if(!aFixed)a.Position=FindSpace(a,b.Position,n,shift*ratio);
                if(!bFixed)b.Position=FindSpace(b,a.Position,-n,shift*(1-ratio));
            }
        }
    }

    void React(Foe f,Impact? attack,V direction)
    {
        // A lightning echo can pay damage on this very tick. Keep the
        // original sword's stronger directional recoil until it releases.
        if(attack==null && SnowBrace(f)>0){f.Flash=.073f;return;}
        bool finish=attack==Heavy||attack!=null&&sword.Rank==LastStroke;
        f.Recoil=finish ? .165f:.108f;
        f.Flash=.073f;
        f.HitFrom=direction;
        // Hyper-armour still takes damage, but won't drift the attack's root.
        if(f.Boss || f.Wind>0)return;
        f.Stun=Math.Max(f.Stun,finish ? .20f:.093f);
        f.Push=(f.Push+direction*(finish?6.7f:attack==null?2.3f:3.1f)).LimitLength(7f);
    }

    static Vector2 CarryPawn(Vector2 painted,Vector2 expected,bool supporting,
        float reach,ref Vector2 pin,ref bool loaded,ref bool released,ref float lift)
    {
        // Fixed world contact for each support interval; turning and crowd
        // separation are absorbed locally, not integrated into the gait phase.
        // If a turn makes the old pin unreachable for this source art,
        // unweight visibly instead of walking a planted flat foot across stone.
        float radius=reach*WindPixel;
        if(supporting && !released && (!loaded || pin.DistanceSquaredTo(painted)<=radius*radius))
        {
            if(!loaded)pin=expected;
            loaded=true;lift=0;
            return (pin-painted).LimitLength(radius);
        }
        released=supporting;
        if(released)lift=Math.Max(.24f,lift);
        loaded=false;pin=expected;
        return (expected-painted).LimitLength(7.4f*WindPixel);
    }

    void ShowEnemy(Foe f,V travelStep=default,float tick=1f/60)
    {
        if(f.Coat!=null || f.Blade!=null)
        {
            // Resolve its grounded supports in SortActors *after* separation.
            f.Body.Transparency=EntryFade(f);
            return;
        }
        float load=f.Wind>0?Mathf.SmoothStep(0,1,1-f.Wind/f.WindLength):0;
        float strike=Mathf.SmoothStep(0,.24f,f.ReleaseTime);
        float pulse=Math.Clamp(f.Recoil/.15f,0,1);
        bool rooted=f.Wind>0 || f.Stun>0 || strike>.24f;
        float motion=rooted?0:f.Moving;
        var step=MathF.Sin(f.Stride);
        float sign=f.Body.FlipH?-1:1;
        f.Body.Rotation=camera.Rotation;
        f.Body.Position=V.Zero;
        f.Body.Scale=V.One;
        f.Body.Transparency=EntryFade(f);
        f.Body.Modulate=Colors.White;
        var feet=(Footing)f.Node;
        float reach=f.Boss?16:f.Kind==Enemy.Wolf?13:20;
        var stride=new Vector2(sign*f.Walking.X*reach,f.Walking.Z*6.8f);
        var shift=-stride*MathF.Tanh(step*2.1f)*motion;
        float bearing=MathF.Cos(f.Stride);
        float raised=motion*Mathf.SmoothStep(.17f,.76f,Math.Abs(bearing));
        var lifted=bearing<0 ? new Vector2(raised,0) : new Vector2(0,raised);
        Vector2 carry=new Vector2(step,Math.Abs(step))*motion;
        if(FrostRoad && f.Boss)carry=feet.PlantGeneral(travelStep,tick);
        else feet.ShiftEnemy(shift,lifted,f.Kind==Enemy.Wolf);
        if(f.Body.MaterialOverride is ShaderMaterial wash)
        {
            wash.SetShaderParameter("reaction",simple?0f:Mathf.SmoothStep(.015f,.064f,f.Flash));
            wash.SetShaderParameter("from_x",f.HitFrom.X);
            wash.SetShaderParameter("force",new Vector2(f.HitFrom.X*sign,f.HitFrom.Z)*pulse);
            wash.SetShaderParameter("action",new Vector2(load,strike));
            wash.SetShaderParameter("round_hit",f.Mark.Round?1f:0f);
            if(FrostRoad && f.Kind==Enemy.Mage)
            {
                FlowLantern(f,travelStep,tick);
                LanternStroke(f,wash,0);
                feet.HoverShadow(f.HoverRise);
            }
            if(FrostRoad && f.Boss)GeneralStroke(f,wash,0);
            wash.SetShaderParameter("movement",carry);
            wash.SetShaderParameter("bearing",new Vector2(MathF.Cos(f.Angle)*sign,MathF.Sin(f.Angle)));
        }
    }

    void SortActors()
    {
        int slot=2;
        bool inserted=false;
        foreach(var f in foes.Concat(sentries).OrderBy(q=>q.Position.Z))
        {
            if(!inserted && f.Position.Z>hero.Position.Z)
            {
                body.RenderPriority=slot++;inserted=true;
            }
            if(FrostRoad && f.Boss && f.Arrival<=0)
            {
                ((Footing)f.Node).ProjectMarch();
                PaintNightWarden(f,0);
            }
            if(f.Arrival<=0 && f.Coat is { } coat)PaintWolf(f,coat);
            if(f.Arrival<=0 && f.Blade is { } guard)PaintGuard(f,guard);
            f.Body.RenderPriority=slot++;
            CoverEnemy(f,f.Position.Z>hero.Position.Z);
        }
        if(!inserted)body.RenderPriority=slot;
    }

    void Collapse(Foe f)
    {
        if(swordTape)MarkPack(f,"down");
        if(PlayNightFall(f))return;
        if(f.Blade is { } guard)
        {
            FallGuard(f,guard);
            return;
        }
        if(f.Coat is { } coat)
        {
            Animate(f.Node,.55f,t=>
            {
                coat.Cell=24+Math.Min(4,(int)(t*6.6f));
                PaintWolf(f,coat);
                if(t>.38f)f.Body.RenderPriority=1;
                CoverEnemy(f,t<=.38f && f.Body.RenderPriority>body.RenderPriority);
                f.Body.Transparency=Mathf.SmoothStep(.44f,.98f,t);
            });
            return;
        }
        var initial=f.Body.Rotation;
        var direction=f.HitFrom;
        float sign=direction.X>=0?-1:1;
        var wash=f.Body.MaterialOverride as ShaderMaterial;
        var dressed=FrostRoad && wash!=null;
        Vector4 Hold(string name)
        {
            if(wash==null)return Vector4.Zero;
            var ink=wash.GetShaderParameter(name);
            return ink.VariantType==Variant.Type.Vector4 ? (Vector4)ink:Vector4.Zero;
        }
        var axe=dressed && f.Boss ? Hold("cast_limb"):Vector4.Zero;
        var lantern=dressed && !f.Boss ? Hold("wisp_hand"):Vector4.Zero;
        if(wash!=null)
        {
            wash.SetShaderParameter("reaction",0f);
            wash.SetShaderParameter("action",Vector2.Zero);
            wash.SetShaderParameter("movement",Vector2.Zero);
            wash.SetShaderParameter("hero_relief",0f);
        }
        Animate(f.Node,.55f,t=>
        {
            float knee=Mathf.SmoothStep(.10f,.51f,t);
            float drop=Mathf.SmoothStep(.28f,.85f,t);
            f.Body.Position=direction*(.30f*Mathf.SmoothStep(0,.51f,t))-V.Up*drop*.12f;
            if(dressed)
            {
                // A heavy harness buckles while the axe follows its weight.
                // A lantern carrier comes apart heel-free: silk descends first
                // and the hinged lamp lingers at the wrist for a brief arc.
                wash!.SetShaderParameter("death_pose",new Vector4(knee,drop,sign,f.Boss?1:0));
                if(f.Boss)
                    wash.SetShaderParameter("cast_limb",new Vector4(axe.X*(1-knee),axe.Y*(1-drop),
                        Mathf.Lerp(axe.Z,1,drop),axe.W*(1-drop)));
                else
                    wash.SetShaderParameter("wisp_hand",new Vector4(lantern.X,lantern.Y+24*drop,
                        lantern.Z+.11f*sign*drop,lantern.W));
                f.Body.Rotation=initial+new V(0,0,sign*(.045f*knee+(f.Boss?.24f:.095f)*drop));
                f.Body.Scale=V.One;
            }
            else
            {
                f.Body.Rotation=initial+new V(0,0,sign*(.13f*knee+.91f*drop));
                f.Body.Scale=new V(1-.07f*drop,1-.28f*knee-.17f*drop,1);
            }
            if(knee>.6f)f.Body.RenderPriority=1;
            CoverEnemy(f,knee<=.6f && f.Body.RenderPriority>body.RenderPriority);
            f.Body.Transparency=Mathf.SmoothStep(dressed?.51f:.34f,.98f,t);
        });
    }
}
