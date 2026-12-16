using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // A second take of the same road. Only physical commands and aim are
    // supplied. Every actor, including a moving target, keeps normal control.
    bool roadTurns,roadTaps;
    void TurnPilot(float dt)
    {
        int t=roadAge;
        if(t<103)
        {
            var drive=t<24?V.Forward:t<50?V.Left:t<73?V.Back:V.Right;
            Step(dt,drive,drive,false,false,t==79?Evade:0);
            return;
        }
        var target=Nearest(hero.Position);
        var axis=target==null?V.Left:hero.Position.DirectionTo(target.Position);
        V move=target!=null && hero.Position.DistanceTo(target.Position)>2.04f?axis:V.Zero;
        bool press=roadTaps && (t is 103 or 114 or 131 or 148);
        bool hold=!roadTaps && t>=103 && t<181;
        var p=ReadBattleAim(hold,false,false,axis,press?Cut:0);
        Step(dt,move,p.Aim,p.Held,false,p.Commands,p.Gesture);
        if(sword.Contact)GD.Print($"TURN t={t} rank={sword.Rank} face={loom!.Face} count={stroke.Count} hp={hp:0}");
    }

    // Film controls drive the same hero, path limits, purchase handler and
    // combat tick as play. No target is teleported, weakened or injected.
    void FrostPilot(float dt,int choice,bool idle)
    {
        if(phase==Phase.End)
        {
            AdvanceAftermath(dt);roadAge++;
        }
        else if(phase==Phase.Draft)
        {
            if(++roadAge>=148)BuyAtCamp(choice);
        }
        else if(!idle && roadWarden && WardenDetour(dt)){}
        else if(!idle && roadGait && GaitDetour(dt)){}
        else if(!idle && roadPursuit && road==Road.General && roadAge<135)
        {
            // An optional second full run: the player retreats and plants.
            // The General must walk into his own range, with no forced pose.
            var retreat=roadAge is >=8 and <54?V.Left:V.Zero;
            Step(dt,retreat,V.Right,false,false,0);
        }
        else if(!idle && bankTake && road==Road.Escort && roadAge<BankCast)
        {
            BankPilot(dt);
        }
        else if(!idle && roadTurns && road==Road.Watch && roadAge<187)
        {
            TurnPilot(dt);
        }
        else if(!idle && road==Road.Watch && roadAge<61)
        {
            // Cross the entry line instead of waiting at centre. A continuous
            // W -> A -> A+S route puts the fighter on the west approach
            // as its guard arrives. Normal travel, no special protection.
            var run=roadAge<20?V.Forward:roadAge<40?V.Left:(V.Left+V.Back).Normalized();
            Step(dt,run,run,false,false,0);
        }
        else if(Travelling)
        {
            var d=Waypoint-hero.Position;
            if(roadAge>=24 && d.LengthSquared()<=.24f)VisitRoad();
            else Step(dt,roadAge>=24?d.Normalized():V.Zero,d.Normalized(),false,false,0);
        }
        else
        {
            var victim=Nearest(hero.Position);
            V move=V.Zero,aim=V.Back;
            int pressed=0;
            bool held=false;
            if(!idle && victim!=null)
            {
                var distance=hero.Position.DistanceTo(victim.Position);
                aim=hero.Position.DirectionTo(victim.Position);
                if(distance>1.53f)move=aim;
                held=distance<2.84f;
                // An actual K once inside reach, then normal input. The
                // fourth stroke and the echo do not run if the target dies.
                if(road!=Road.Watch && roadAge<172 && heavyCd<=0 && !sword.Active && dash<=0)
                {
                    held=false;
                    if(distance<2.44f)pressed=Crush;
                }
                if(!(bankTake && road==Road.Watch) && roadAge>165 && skillCd<=0 && distance<5.7f && dash<=0)pressed=Skill;
                // A defensive purchase changes the route. Dodge across the
                // first actually overlapping escort attack, not a timer.
                var pendingThreat=jade==Jade.Riposte && jadeHits==0 && road==Road.Escort
                    ? foes.FirstOrDefault(q=>q.Hp>0 && q.Wind>0 && q.Wind<=dt*1.01f
                        && q.Mark.Contains(hero.Position)):null;
                if(pendingThreat!=null && dashCd<=0)
                {
                    pressed=Evade;
                    var toward=hero.Position.DirectionTo(pendingThreat.Position);
                    move=new V(toward.Z,0,-toward.X);
                }
                // Leave the first visible General sweep unguarded.
                else if(victim.Boss && victim.Pattern>0 && victim.Wind is >0 and <.055f &&
                    victim.Mark.Contains(hero.Position) && dashCd<=0)
                {
                    // Step across the blade, rather than out of its radius,
                    // to exercise actual Dodge overlap and the defensive jade.
                    pressed=Evade;move=new V(aim.Z,0,-aim.X);
                }
            }
            Step(dt,move,aim,held,false,pressed);
        }
        if(swordTape && !wallPass)RecordPack();
        clockTick++;
    }

    // Record what happened on the normal route. No special spawn, forced
    // attack, prescribed path for a foe or extra invulnerability for filming.
    void MarkPack(Foe f,string state)
    {
        if(!swordTape || !FrostRoad || f.Boss || road is not (Road.Watch or Road.Escort))return;
        var c=f.Coat;
        var guard=f.Blade;
        GD.Print($"PACK t={clockTick} stage={road} ord={f.Ordinal} kind={f.Kind} cell={c?.Cell??guard?.Cell??-1} state={state} foot={f.Position} hp={f.Hp} yaw={c?.Yaw??guard?.Yaw??f.Angle:F3} head={c?.Heading??guard?.Heading??-1} life={hp}");
    }
    // Witness only: do not steer the camera, change player inputs or tell
    // enemies when to wake. Each line names the actual live Godot node.
    void RecordPost(Foe f,Road site,string state)
    {
        if(!swordTape || wallPass)return;
        var pt=camera.UnprojectPosition(f.Position);
        var screen=GetViewport().GetVisibleRect();
        var uv=(pt-screen.Position)/screen.Size;
        bool seen=f.Body.IsVisibleInTree() && f.Body.Transparency==0;
        GD.Print(FormattableString.Invariant(
            $"SENTRY stage={site} ord={f.Ordinal} t={clockTick} state={state} node={f.Node.GetInstanceId()} x={f.Position.X:F4} z={f.Position.Z:F4} sx={uv.X:F4} sy={uv.Y:F4} visible={(seen?1:0)}"));
    }

    void RecordPack()
    {
        if(road is Road.Approach or Road.Arch)
        {
            var site=road==Road.Approach?Road.Escort:Road.General;
            foreach(var f in sentries)
                if(f.Post==site)RecordPost(f,site,"posted");
        }
        if(road is not (Road.Watch or Road.Escort or Road.General))return;
        foreach(var f in foes)
        {
            if(f.Arrival>0)continue;
            if(f.Fired && !f.Mark.Round)
            {
                // On a disc, the marked centre is the victim, not the emitter.
                GD.Print($"ANCHOR t={clockTick} stage={road} ord={f.Ordinal} kind={f.Kind} source={f.Mark.Center} body={f.Position}");
                if(f.Mark.Center!=f.Position)GD.PushError("Committed ray shifted after release");
            }
            if(f.Boss)
            {
                if(roadPursuit)RecordPursuit(f);
                continue;
            }
            if(f.Life<.02f)MarkPack(f,"arrive");
            else if(f.Fired)MarkPack(f,f.Coat!=null?"bite":"strike");
            else if(f.Wind>0 && f.Wind==f.WindLength)MarkPack(f,"load");
            else if(clockTick%6==0 || f.Coat?.Cell==34 || f.Blade?.Cell is 19 or 44)MarkPack(f,"round");
        }
    }

    void FilmFrost(float dt)
    {
        FrostPilot(dt,roadSkip?2:roadCounter?1:0,defeatTape);
        Refresh();if(!wallPass){TraceDepth();GaitTrace(clockTick-1);}
        if(!wallPass)
            GD.Print(FormattableString.Invariant(
                $"RIG t={clockTick-1} stage={road} face={loom!.Face} clip={loom.Action} at={loom.SampleTime:F6} run={loomWalking} reach={sword.Contact} end={sword.Rank} brakeNext={impactTicks} pace={travel:F4} foot={hero.Position}"));
        if(clockTick%30==0 || sword.Contact)RoadRecord(sword.Contact?"contact":"travel");
        if(clockTick>5400){GD.PushError("ROAD stalled after 90s");GetTree().Quit(2);return;}
        if(phase==Phase.End && roadAge==124 && !string.IsNullOrEmpty(Engine.GetWriteMoviePath()))
            StopRoadAudio();
        if(phase!=Phase.End || roadAge<128)return;
        bool valid=defeatTape?!won:won && skillUses>0 && kills==11 &&
            (roadSkip?purchases==0:purchases==1 && jadeHits>0);
        ReportLoom();
        if(valid)GD.Print("ROAD CAPTURE PASS");
        else GD.PushError("ROAD failed film conditions");
        QuitAfterScore(valid?0:1);
    }

    // Isolated QA only. Attack and damage still run through the real
    // locked Danger and Approach, never a separate collision model.
    void CheckGeneral()
    {
        const float dt=1f/60;
        int casts=0,stays=0,exits=0,emitted=0,probes=0;
        float arcJump=0;
        ResetSword();
        foreach(bool disc in new[]{false,true})
        foreach(bool flip in new[]{false,true})
        foreach(var axis in new[]{V.Left,V.Right})
        foreach(bool leaves in new[]{false,true})
        {
            ClearField();
            Spawn(Enemy.General);
            var f=foes.Single();
            RemoveSeal(f);
            f.Arrival=0;f.Node.Show();f.Body.Show();
            f.Position=V.Zero;
            f.Body.FlipH=flip;
            f.Angle=MathF.Atan2(axis.Z,axis.X);
            f.Pattern=disc ? 2 : 0;
            hero.Position=axis*2;
            hp=400;invulnerable=0;protection=Protection.None;
            BeginThreat(f,hero.Position,disc ? 1.04f : .87f);
            int release=disc ? 63 : 53;
            var locked=f.Mark;
            var ink=(ShaderMaterial)f.Body.MaterialOverride!;
            float prior=GeneralPose(f,0).Sleeve.Y;
            bool reverse=locked.Forward.X*(flip?-1:1)>.115f;
            for(int n=1;n<=release+26;n++)
            {
                if(leaves && n==release-8)hero.Position=-axis*5;
                if(n==release-4)React(f,Heavy,-axis);
                Approach(f,dt);
                var at=GeneralPose(f,0);
                arcJump=Math.Max(arcJump,Math.Abs(at.Sleeve.Y-prior));
                prior=at.Sleeve.Y;
                Demand(f.Mark==locked && (n>release || f.Position==V.Zero),
                    "cast slipped under recoil");
                Demand(f.Fired==(n==release) && hp==(!leaves && n>=release?333:400),
                    "cast marker changed or forecast damage");
                if(n==36 && disc)Demand(prior< -1.25f,"missing raised guard");
                if(n==release)
                {
                    emitted++;
                    Demand(f.GeneralFollow==FollowThrough && f.ReleaseTime==.24f,
                        "gesture not aligned to committed release");
                    float endpoint=disc ? 1.387f-.465f*(reverse?1:-1) : reverse ? .142f : 2.57f;
                    Demand(Math.Abs(prior-endpoint)<.0001f,"stroke resolved on wrong side");
                }
                if(n==release-1 || n==release || n==release+6)
                {
                    var remaining=(f.Wind,f.GeneralFollow,hp,f.Fired);
                    GeneralStroke(f,ink,.22f*dt);GeneralStroke(f,ink,.97f*dt);
                    Demand(GeneralPose(f,0)==at && remaining==(f.Wind,f.GeneralFollow,hp,f.Fired),
                        "render sample mutated a live danger");
                    probes+=2;
                }
            }
            Demand(f.GeneralFollow==0 && Math.Abs(prior)<.0001f,"guard failed to settle");
            casts++;
            if(leaves)exits++;else stays++;
        }
        Demand(arcJump<.27f && emitted==16,"skipped blade arc or extra release");
        GD.Print(FormattableString.Invariant(
            $"LOOM GENERAL casts={casts} hits={stays} exits={exits} release={emitted} projected={probes} gap={arcJump:F4}"));
        ResetSword();
    }

    // Same actor, lock, renderer and damage callback as play. Do not accept
    // comparing two hand-authored footprints or a colour-only charge.
    void CheckLantern()
    {
        const float dt=1f/60;
        const int release=68;
        int casts=0,hits=0,safe=0,samples=0;
        ResetSword();
        foreach(bool flip in new[]{false,true})
        foreach(bool evade in new[]{false,true})
        foreach(bool struck in new[]{false,true})
        {
            ClearField();
            Spawn(Enemy.Mage);
            var f=foes.Single();
            RemoveSeal(f);
            f.Arrival=0;f.Node.Show();f.Body.Show();
            f.Position=V.Zero;f.Body.FlipH=flip;
            var axis=flip ? V.Right : V.Left;
            hero.Position=axis*4;
            hp=400;invulnerable=0;protection=Protection.None;
            BeginThreat(f,hero.Position,1.12f);
            var anchor=f.Mark;
            var ink=(ShaderMaterial)f.Body.MaterialOverride!;
            Demand(anchor.Round && anchor.Center==hero.Position && anchor.Radius==1.95f,
                "lantern must use the existing locked disc");
            var raised=LanternPose(f,0);
            for(int n=1;n<=release+35;n++)
            {
                if(evade && n==release-1)hero.Position=anchor.Center+V.Back*2.05f;
                if(struck && n==release-4)React(f,Heavy,-axis);
                Approach(f,dt);
                var posed=LanternPose(f,0);
                Demand(f.Mark==anchor && f.Body.FlipH==flip && (n>release || f.Position==V.Zero),
                    "lantern turned or moved a locked disc");
                Demand(f.Fired==(n==release) && hp==(!evade && n>=release ? 377 : 400),
                    "lamp gesture predicted or changed the strike");
                if(n==50)raised=posed;
                if(n==release)
                {
                    Demand(f.LanternFollow==LanternAfter && f.ReleaseTime==.24f &&
                        posed.Hand.Y-raised.Hand.Y>78 && posed.Heart.Z-raised.Heart.Z < -36 &&
                        posed.Heart.Y-raised.Heart.Y>13 && posed.Fringe.Z>.98f,
                        "lamp, support arm and chest must act together");
                    casts++;
                    if(evade)safe++;else hits++;
                }
                if(n==release-1 || n==release || n==release+6)
                {
                    var fixedState=(f.Wind,f.LanternFollow,f.Fired,f.Position,hp,f.Life);
                    foreach(float fraction in new[]{.18f,.93f})
                    {
                        LanternStroke(f,ink,fraction*dt);
                        var sent=(Vector4)ink.GetShaderParameter("wisp_hand");
                        Demand(sent.IsEqualApprox(LanternPose(f,fraction*dt).Hand),
                            "lamp was calculated but not delivered to this actor");
                        samples++;
                    }
                    Demand(fixedState==(f.Wind,f.LanternFollow,f.Fired,f.Position,hp,f.Life) &&
                        LanternPose(f,0)==posed,"render sample mutated an attack");
                }
            }
            Demand(f.LanternFollow==0 && LanternPose(f,0).Fringe.Z==0,
                "lantern recovery extended a danger");
        }
        GD.Print($"LOOM LANTERN casts={casts} hits={hits} exits={safe} projected={samples} frame={release}");
        ResetSword();
    }

    // Exercise the actual echo clock and the same locked Mage disc used by
    // ReleaseThreat. Structural failure of a warning or effect fails --road-check.
    void CheckJade()
    {
        const float tick=1f/60;
        bool low=simple, show=figures;
        Foe Target(Jade style)
        {
            ResetSword();ClearField();
            jade=style;hero.Position=V.Zero;
            Spawn(Enemy.Mage);
            var f=foes.Single();
            RemoveSeal(f);
            f.Arrival=0;f.Position=V.Right*1.25f;
            f.Node.Show();f.Body.Show();
            return f;
        }
        bool Waiting()=>jadeMark.Plane.Visible;
        bool Answer()=>jadeStroke.Plane.Visible;
        foreach(bool sparse in new[]{false,true})
        {
            simple=sparse;figures=!sparse;
            var f=Target(Jade.Echo);
            float initial=f.Hp;
            EchoMark(f);
            Demand(Waiting() && !Answer(),"no shoulder mark on live echo");
            float before=jadeMark.Plane.Position.X;
            hero.Position=V.Right*3;
            f.Position+=V.Right*.10f;
            for(int i=0;i<13;i++)CampReturn(tick);
            SampleJade(tick);
            Demand(Waiting() && !Answer() && f.Hp==initial && jadeHits==0 &&
                Math.Abs(jadeMark.Plane.Position.X-before-.10f)<.001f,
                "echo switched flanks or released on a projected frame");
            CampReturn(tick);
            Demand(!Waiting() && Answer() && strokeKind==1 &&
                f.Hp==initial-54 && jadeHits==1,"echo did not coincide with return");
            CampReturn(tick);TickJade(.22f);
            Demand(!Answer() && jadeHits==1,"double or lingering echo");
            EchoMark(f);
            Hurt(f,initial,V.Left);
            Cleanup();
            for(int i=0;i<15;i++)CampReturn(tick);
            Demand(!Waiting() && !Answer() && jadeHits==1,"phantom hit on dead target");

            f=Target(Jade.Riposte);
            initial=f.Hp;
            jadeCharges=1;
            void Incoming(Protection cover,bool outside)
            {
                hero.Position=V.Zero;
                BeginThreat(f,hero.Position,.7f);
                f.Wind=0;
                if(outside)hero.Position=V.Left*(f.Mark.Radius+.04f);
                Protect(cover,.20f);
                ReleaseThreat(f,hero.Position);
            }
            Incoming(Protection.Dodge,true);
            Incoming(Protection.Skill,false);
            Incoming(Protection.Wound,false);
            Demand(!Answer() && jadeCharges==1 && f.Hp==initial && jadeHits==0,
                "miss, cast or wound produced a riposte");
            Incoming(Protection.Dodge,false);
            Demand(Answer() && strokeKind==2 && jadeHits==1 && jadeCharges==0 &&
                f.Hp==initial-84,"no answer on an overlapping dodge");
            TickJade(.22f);
            Incoming(Protection.Dodge,false);
            Demand(!Answer() && jadeHits==1 && f.Hp==initial-84,
                "two answers during one dodge");
            f=Target(Jade.Echo);
            EchoMark(f);
            ResetSword();
            Demand(!Waiting() && !Answer() && jade==Jade.None && echoTarget==null,
                "mark leaked into the next run");
        }
        simple=low;figures=show;
        ResetSword();
        GD.Print("LOOM JADE modes=2 wait=13 release=14 dead=0 real=1 false=0 repeat=0");
    }

    // Exercise the actual mark and UI with synthetic foot samples. This is
    // separate from the subsequent five-enemy routes, which move normally.
    void CheckRoadSigns()
    {
        var floor=lane ?? throw new InvalidOperationException("no guidance material");
        var axes=new (V Vec,string Word)[] {
            (V.Right,"右"),(V.Right+V.Back,"右下"),(V.Back,"下"),(V.Left+V.Back,"左下"),
            (V.Left,"左"),(V.Left+V.Forward,"左上"),(V.Forward,"上"),(V.Right+V.Forward,"右上")
        };
        foreach(var (stage,after,stamp,verb) in new[] {
            (Road.Stall,Road.Bargain,1f,"选购玉佩"),(Road.Approach,Road.Escort,2f,"石径开战"),
            (Road.Arch,Road.General,3f,"问剑鬼将")})
        {
            road=stage;
            RoadMarker();
            Demand((float)floor.GetShaderParameter("guided")==1f &&
                (float)floor.GetShaderParameter("seal_id")==stamp &&
                (float)floor.GetShaderParameter("reach")==RoadReach &&
                (Vector2)floor.GetShaderParameter("waypoint")==new Vector2(Waypoint.X,Waypoint.Z),
                "wrong travel seal or marker radius");
            foreach(var (axis,word) in axes)
            {
                var far=Waypoint-axis.Normalized()*1.421f;
                var near=Waypoint-axis.Normalized()*1.419f;
                TravelHint(far);
                var prompt=Text("Notice").Text;
                Demand(!AtStop(far) && prompt.StartsWith("向"+word+" ") && prompt.EndsWith(verb) &&
                    (float)floor.GetShaderParameter("touching")==0f &&
                    (Vector2)floor.GetShaderParameter("walker")==new Vector2(far.X,far.Z),
                    "a distant mark grants entry or points the wrong way");
                TravelHint(near);
                Demand(AtStop(near) && Text("Notice").Text=="F   /   Enter      "+verb &&
                    (float)floor.GetShaderParameter("touching")==1f,"prompt and interaction radius disagree");
            }
            ReviewMessage("F3    数字 开");
            TravelHint(Waypoint);
            road=after;
            RoadMarker();
            Demand(!AtStop(Waypoint) && (float)floor.GetShaderParameter("guided")==0f &&
                (float)floor.GetShaderParameter("touching")==0f && noticeTicks==0 && Text("Notice").Text=="",
                "a closed station left F/Enter over the shop or fight");
        }
        ResetSword();
        GD.Print("LOOM POST headings=24 ready=24 cleared=3");
    }

    void CheckFrostRoad()
    {
        try
        {
            var portrait=Ui<TextureRect>("Portrait");
            var folio=portrait.Texture;
            var portraitInk=portrait.Material;
            Demand(folio!=null && folio.GetWidth()==1024 && folio.GetHeight()==1024 &&
                portraitInk is ShaderMaterial { Shader: not null },"missing Front portrait material");
            int stamps=0;
            void CheckStamp()
            {
                Demand(portrait.Texture==folio && portrait.Material==portraitInk &&
                    Text("PlayerName").Text=="云  澜","portrait lost across road transition");
                stamps++;
            }
            CheckStamp();
            CheckLoom();
            CheckGeneral();
            CheckMarch();
            CheckSignedGait();
            CheckLantern();
            CheckRain();
            CheckCinderBank();
            CheckJade();
            CheckCloseBlade();
            CheckWolf();
            CheckGuard();
            CheckEncounterTactics();
            CheckTwinFlood();
            CheckEntries();
            CheckFootline();
            CheckRoadSigns();
            CheckRoadFrame();
            // Complete separate purchase, skip, genuine dodge and no-input
            // defeat paths. Press the live restart handler after each.
            var marched=new HashSet<Jade>();
            foreach(var (pick,turning,tapping) in new[]{(0,false,false),(2,false,false),
                (1,false,false),(-1,false,false),(0,true,false),(0,true,true),(1,true,false),(2,true,false)})
            {
                roadTurns=turning;roadTaps=tapping;
                int[] expected=[107,121,139,157];
                int sequence=0;
                var headings=new HashSet<LoomStage.Look>();
                bool evasion=false;
                ResetSword();
                Demand(road==Road.Watch && foes.Count==5 && hp==PlayerHealth && gold==0,"fresh departure");
                Demand(!VisitRoad(),"can't buy from another district");
                bool stopped=false, sawStall=false;
                while(phase!=Phase.End && clockTick<5400)
                {
                    if(road==Road.Stall && !stopped)
                    {
                        CheckStamp();
                        var unlocked=hero.Position;
                        for(int i=0;i<90;i++)Step(1f/60,V.Zero,V.Back,false,false,0);
                        Demand(road==Road.Stall && phase==Phase.Battle && foes.Count==0 && unlocked.DistanceTo(hero.Position)<1.3f,
                            "no timed gate or forced passage");
                        stopped=true;
                    }
                    if(road==Road.Bargain && !sawStall)
                    {
                        sawStall=true;
                        Demand(gold==20 && phase==Phase.Draft && Btn("Draft0").Text.Contains("54") &&
                            Btn("Draft1").Text.Contains("84") && Btn("Draft2").Text.Contains("20"),
                            "merchant labels must quote a real payoff and the current purse");
                        for(int k=0;k<3;k++)
                        {
                            var card=Btn("Draft"+k);
                            var icon=Ui<TextureRect>("Rune"+k);
                            Demand(card.Visible && !card.Disabled &&
                                icon.Material is ShaderMaterial { Shader: not null },
                                "trade choice not ready");
                            foreach(var state in new[]{"normal","hover","pressed","hover_pressed","disabled"})
                                Demand(card.Get("theme_override_styles/"+state).AsGodotObject()
                                    is StyleBoxFlat { ContentMarginTop: >=165f },"trade card shifts on press");
                        }
                    }
                    int at=clockTick;
                    FrostPilot(1f/60,pick,pick<0);
                    if(turning && at<187 && loom is { } active)
                    {
                        if(active.Action=="run")headings.Add(active.Face);
                        if(active.Action=="dash")evasion=true;
                        if(sword.Contact)
                        {
                            Demand(sequence<4 && expected[sequence]==at &&
                                sword.Rank==sequence+1 && active.Action==Cuts[sword.Rank],
                                "live turning route lost contact "+at);
                            sequence++;
                        }
                    }
                }
                if(turning)
                {
                    Demand(sequence==4 && headings.Count==4 && evasion,"missing run, dash or cut");
                    GD.Print($"LOOM real-route taps={tapping} four directions / dash / contact=107,121,139,157");
                }
                Demand(phase==Phase.End && won==(pick>=0),"full road outcome "+pick);
                if(pick>=0)
                {
                    Demand(stopped && sawStall && kills==11 && skillUses>0,"districts, skill, boss");
                    Demand(gold+silverSpent==52 && purchases==(pick==2?0:1),"transaction drift");
                    Demand(pick==2?jadeHits==0:jadeHits>0,"purchased effect against a live opponent "+pick);
                    var chosen=pick==0?Jade.Echo:pick==1?Jade.Riposte:Jade.None;
                    Demand(jade==chosen && silverSpent==(pick==0?16:pick==1?14:0),
                        "wrong stone or price");
                    if(turning)marched.Add(chosen);
                }
                GD.Print($"ROAD route={pick} ticks={clockTick} win={won} kills={kills} hp={hp} proc={jadeHits} spent={silverSpent}");
                if(pick<0)
                {
                    for(int i=0;i<39;i++)AdvanceAftermath(1f/60);
                    Demand(loom!.Action=="fall" && finishAge>=.63f,"fallen silhouette missing");
                }
                CheckStamp();
                FrostInput(Key.Enter);
                CheckStamp();
                if(pick<0)Demand(loom!.Action=="rise","defeat restart did not get back up");
                Demand(hp==PlayerHealth && jade==Jade.None && gold==0 && phase==Phase.Battle &&
                    road==Road.Watch && kills==0 && foes.Count==5 && echoTarget==null,"restart leakage");
            }
            Demand(marched.Count==3,"did not cover both stones and plain sword after turning");
            GD.Print("LOOM MARKET all=3 ordered=1");
            GD.Print($"LOOM PORTRAIT page=Front held={stamps}");
            GD.Print("ROAD PASS buy skip counter defeat restart");
            GetTree().Quit();
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
}
