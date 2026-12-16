using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // All probes below are confined to --road-check. The same held input and
    // stroke clock meet a miss, an unarmoured unit, and an armoured unit.
    void CheckCatch(LoomStage rig)
    {
        const float dt=1f/60;
        var taps=new[]{4,18,36,54};
        int hits=0,misses=0,projected=0,vertical=0;
        int edges=0,accents=0,strokes=0,pins=0;
        int[] gust=[2,16,33,50];
        Cue[] airCues=[Cue.Cross,Cue.Rise,Cue.Fold,Cue.Drop];
        Cue[] hitCues=[Cue.Hide,Cue.Turn,Cue.Thrum,Cue.Finish];
        float ordinary=0,armoured=0;
        foreach(var axis in new[]{V.Right,V.Left,V.Forward,V.Back})
        {
            var air=new (Vector2 Tip,Vector2 Hand,Vector2 Front,Vector2 Rear,double At)[72];
            var live=new (Vector2 Tip,Vector2 Hand,double Arm,float Push)[air.Length];
            for(int mode=0;mode<4;mode++)
            {
                ResetSword();
                if(mode>=2)Spawn(Enemy.General);
                foreach(var f in foes){f.Arrival=f.Stun=100;}
                var victim=mode<2?foes.First(f=>f.Kind==Enemy.Mage):foes.Single(f=>f.Boss);
                // Keep the one target inside the same cone for the whole chain.
                // Never call the hit handler or drive the animation from here.
                int n=0;
                var path=new List<V>(5);
                for(int t=0;t<air.Length;t++)
                {
                    victim.Arrival=0;victim.Hp=victim.Max;
                    victim.Push=V.Zero;
                    victim.Position=hero.Position+axis*(mode==0?5.7f:2.13f);
                    Step(dt,V.Zero,axis,t<=54,false,0);
                    if(n<4 && t>=gust[n] && t<=taps[n])
                    {
                        if(t==gust[n])path.Clear();
                        var edge=rig.Tip;
                        path.Add(body.ToGlobal(new V(edge.X-256,LoomStage.Pivot-edge.Y,0)*body.PixelSize));
                    }
                    // Independent reference for the scripted 60 Hz route only.
                    // All cues use the live clock in normal play.
                    for(int rank=0;rank<4;rank++)
                    {
                        int cut=t>=gust[rank]?1:0, paid=mode!=0 && t>=taps[rank]?1:0;
                        Demand(Played(airCues[rank])==cut && Played(hitCues[rank])==paid,
                            "air/contact sound early, late, duplicated or missing");
                    }
                    Demand(Played(Cue.Scale)==(mode>=2?taps.Count(q=>t>=q):0)
                        && Played(Cue.Press)==0 && Played(Cue.Heavy)==0,
                        "wrong material or false heavy contact");
                    var at=rig.SampleTime;
                    Demand(rig.ArmAge>=0 && rig.ArmAge<=at+.000001 &&
                        Math.Abs(rig.Tip.DistanceTo(rig.Hand)-110)<.18,
                        "contact response led the clock or stretched the sword");
                    if(mode==0)
                    {
                        air[t]=(rig.Tip,rig.Hand,rig.Left,rig.Right,at);
                        Demand(rig.ArmPush==0 && rig.ArmAge==at,"air cut checked the wrists");
                    }
                    else
                    {
                        var original=air[t];
                        Demand(Math.Abs(original.At-at)<.000001 &&
                            original.Front.DistanceTo(rig.Left)<.05f && original.Rear.DistanceTo(rig.Right)<.05f,
                            "an arm response moved the clock or either planted foot");
                        if(sword.Contact)
                            Demand(original.Tip.DistanceTo(rig.Tip)<.05f && original.Hand.DistanceTo(rig.Hand)<.05f,
                                "the weapon pulled back before the hit");
                        if(mode==1)ordinary=Math.Max(ordinary,rig.ArmPush);
                        if(mode==2)
                        {
                            armoured=Math.Max(armoured,rig.ArmPush);
                            live[t]=(rig.Tip,rig.Hand,rig.ArmAge,rig.ArmPush);
                        }
                        if(mode==3)
                        {
                            var baseline=live[t];
                            Demand(Math.Abs(baseline.Arm-rig.ArmAge)<.000001 &&
                                Math.Abs(baseline.Push-rig.ArmPush)<.001f &&
                                baseline.Tip.DistanceTo(rig.Tip)<.05f && baseline.Hand.DistanceTo(rig.Hand)<.05f,
                                "sampling a later drawing changed the next impulse");
                        }
                    }
                    if(sword.Contact)
                    {
                        Demand(n<4 && taps[n]==t && stroke.Count==(mode==0?0:1)
                            && stroke.Armour==(mode>=2) && rig.ArmPush==0,"bad contact classifier");
                        Demand(Math.Abs(rig.ChestTurn)>.038f,"motion layer did not reach the live skeleton");
                        if(axis.X!=0 && sword.Rank==3)
                            Demand(rig.FreeHandGap>20,"the open sleeve hid the face during the side return");
                        CheckSteel(n+1,gust[n],t,path,mode!=0);
                        strokes++;pins+=path.Count;
                        n++;
                        if(mode==0)misses++;else hits++;
                    }
                    if(n>0 && mode!=0 && t==taps[n-1]+1)
                        Demand(rig.ArmPush>0 && rig.ArmAge<at,"no follow-through pressure");
                    if(mode!=3)continue;
                    SampleLoom(.17*dt);double early=rig.ArmAge;
                    SampleLoom(.88*dt);
                    Demand(rig.ArmAge>early,"fractional arm sample froze or reversed");
                    projected++;
                }
                edges+=airCues.Sum(Played)+hitCues.Sum(Played);
                accents+=Played(Cue.Scale);
                Demand(n==4,"incorrect release count in impact route");
                if(mode==0 && axis.Z!=0)
                {
                    // Reference pixels from the stationary hero's foot anchor.
                    // Pose regression only: never turn these into damage limits.
                    var raised=air[taps[1]];
                    var waist=air[taps[2]];
                    bool north=axis.Z<0;
                    foreach(var sample in new[]{raised,waist})
                    {
                        var tip=(sample.Tip-new Vector2(256,LoomStage.Pivot))*.5f;
                        Demand(Math.Abs(tip.X)<25 && (north?tip.Y< -80:tip.Y>12),
                            "vertical edge drifted away from the facing lane at contact");
                        vertical++;
                    }
                    var shift=(waist.Hand-raised.Hand)*.5f;
                    Demand((north?shift.Y:shift.X)>17,
                        "lift and waist return collapsed into the same grip");
                }
            }
        }
        Demand(strokes==64 && pins==240,"incomplete physical blade evidence");
        GD.Print($"LOOM INK strokes={strokes} pins={pins}");
        Demand(vertical==4,"missing North/South contact poses");
        Demand(edges==112 && accents==32,"missing sword audio events");
        GD.Print($"LOOM VOICE routes=16 edges={edges} accents={accents}");
        GD.Print($"LOOM AXIS rise+waist={vertical}");
        Demand(hits==48 && misses==16 && projected==288 && ordinary>5 && armoured>ordinary,
            "material pressure is absent");
        GD.Print(FormattableString.Invariant(
            $"LOOM CATCH hits={hits} misses={misses} projected={projected} soft={ordinary:F3} armour={armoured:F3}"));
    }

    // --road-check only. Populate Godot's real input singleton for the W/A/S/D
    // edge, deliver J/K to the game callback, then change the axis *before*
    // the next Step. No alternate clock or pointer-driven tape is involved.
    void CheckBladeEdges()
    {
        const float dt=1f/60;
        bool previousAuto=auto;
        int captured=0,throughDash=0,mixed=0;
        void MoveKey(Key code,bool pressed)
        {
            using var evt=new InputEventKey { Keycode=code, Pressed=pressed };
            Input.ParseInputEvent(evt);
            Input.FlushBufferedEvents();
        }
        void Press(Key code)
        {
            using var edge=new InputEventKey { Keycode=code, Pressed=true };
            bool before=swordVerifying;
            try { swordVerifying=false; _Input(edge); }
            finally { swordVerifying=before; }
        }
        void Isolate()
        {
            ResetSword();
            foreach(var f in foes){f.Arrival=100;f.Stun=100;}
        }
        void Tick(V travel=default,bool held=false,Vector2? mouse=null,bool overUi=false)
        {
            var p=mouse.HasValue?ReadViewportBattleAim(held,false,overUi,mouse.Value,queued,travel)
                :ReadBattleAim(held,false,overUi,V.Back,queued,travel);
            queued=0;
            Step(dt,travel,p.Aim,p.Held,p.Assist,p.Commands,p.Gesture,p.HeavyGesture);
        }
        try
        {
            auto=false;
            foreach(var (button,axis) in new[]{ (Key.W,V.Forward),(Key.S,V.Back),(Key.A,V.Left),(Key.D,V.Right) })
            foreach(var attack in new[]{Key.J,Key.K})
            foreach(bool opposite in new[]{false,true})
            {
                Isolate();
                MoveKey(button,true);
                try
                {
                    Demand(WalkAxis().Dot(axis)>.999f,"missing raw key state");
                    Press(attack);
                }
                finally {MoveKey(button,false);}
                Tick(opposite?-axis:V.Zero);
                Demand(sword.Started && facing.Dot(axis)>.999f && sword.Heavy==(attack==Key.K),
                    "quick key press redirected by the next physical step");
                for(int tick=1;tick<=6;tick++)
                {
                    Tick(-axis);
                    if(sword.Contact)
                    {
                        Demand(tick==(attack==Key.J?4:6) && facing.Dot(axis)>.999f &&
                            loom!.Face==LoomStage.Heading(axis),"input was locked but the visible strike turned");
                        captured++;
                    }
                }
            }
            // Two key changes may arrive during a single physics interval.
            // Direction belongs to the Space press, not the final Axis poll.
            void DodgeChord(params Key[] keys)
            {
                foreach(var k in keys)MoveKey(k,true);
                try { Press(Key.Space); }
                finally { foreach(var k in keys)MoveKey(k,false); }
            }
            Key[][] bearings=[[Key.W],[Key.S],[Key.A],[Key.D],
                 [Key.W,Key.A],[Key.W,Key.D],[Key.S,Key.A],[Key.S,Key.D]];
            int dodges=0,avoided=0,hurt=0;
            foreach(var keys in bearings)
            foreach(int carry in new[]{-1,0,1})
            {
                Isolate();
                var axis=new V(keys.Contains(Key.D)?1:keys.Contains(Key.A)?-1:0,
                               0,keys.Contains(Key.S)?1:keys.Contains(Key.W)?-1:0).Normalized();
                var origin=hero.Position;
                DodgeChord(keys);
                Tick(axis*carry,mouse:camera.UnprojectPosition(origin-axis*2.4f));
                Demand(dash>0 && dashDir.Dot(axis)>.999f && loom!.Action=="dash" &&
                     loomAim.Dot(axis)>.999f && protection==Protection.Dodge,
                     "dash pose/edge disagreed with Space chord");
                for(int i=1;i<11;i++)Tick(-axis);
                Demand(dash==0 && (hero.Position-origin-axis*3.23f).Length()<.001f,
                     "new travel input bent or stretched a committed dash");
                dodges++;
            }
            Isolate();Press(Key.Space);Tick();
            Demand(dash>0 && dashDir==V.Back,"neutral Space lost cursor");
            Isolate();Press(Key.Space);
            Tick(V.Right,mouse:camera.UnprojectPosition(hero.Position+V.Left*2.4f));
            Demand(dash>0 && dashDir==V.Right,"neutral Space blocked fresh travel");
            Isolate();DodgeChord(Key.A);DodgeChord(Key.D);Tick(V.Back);
            Demand(dash>0 && dashDir==V.Left,"second Space changed a pending dodge");
            Isolate();dashCd=.26f;DodgeChord(Key.A);Tick();
            Demand(dash==0 && evadeBearing==null,"Space survived a rejected cooldown");
            for(int i=0;i<18;i++)Tick();
            Demand(dash==0,"cooldown auto-fired a rejected dodge");
            Press(Key.Space);Tick();
            Demand(dash>0 && dashDir==V.Back,"new Space inherited an old heading");
            Isolate();DodgeChord(Key.A);ForgetBattleInput();Tick();
            Demand(dash==0 && evadeBearing==null,"cleared Space survived pause/camp");
            Isolate();DodgeChord(Key.D);ResetSword();Tick();
            Demand(dash==0 && evadeBearing==null,"old Space survived restart");
            Foe LockedDisc()
            {
                Isolate();ClearField();
                cameraFocus=hero.Position=V.Zero;
                camera.Position=Eye;
                Spawn(Enemy.General);
                var g=foes.Single();
                RemoveSeal(g);g.Arrival=0;g.Node.Show();g.Body.Show();
                g.Pattern=2;g.Position=V.Forward*3.3f;g.Angle=Mathf.Pi*.5f;
                BeginThreat(g,hero.Position,1.04f);
                return g;
            }
            // The very same 63-tick telegraph; one initial walk. Reverse
            // travel AFTER pressing Space. Test real damage long after
            // the dodge's protection has lapsed, not a temporary immunity.
            foreach(bool outwards in new[]{false,true})
            {
                var g=LockedDisc();
                var locked=g.Mark;
                for(int n=1;n<=63;n++)
                {
                    if(n==41)
                    {
                        Demand(locked.Contains(hero.Position) && hero.Position.X is >1.75f and <1.90f,
                            "disc counterexample did not start on its inner lip");
                        DodgeChord(outwards?Key.D:Key.A);
                    }
                    Tick(n<=19?V.Right:n==41?(outwards?V.Left:V.Right):V.Zero);
                    Demand(g.Mark==locked && g.Fired==(n==63),"disc moved or fired at the wrong time");
                    if(n==62)Demand(invulnerable<=0 && hp==400,"protected or damaged before impact");
                }
                Demand(locked.Round && locked.Contains(hero.Position)!=outwards &&
                       hp==(outwards?400:333),"Space reversed the disc outcome");
                if(outwards)avoided++;else hurt++;
            }
            // J and automatic sword aim should not replace a neutral Space
            // bearing. Reuse the same danger with an opposing sword target,
            // compare on its real damage tick after all dodge i-frames ended.
            int slips=0;
            bool heldDodgeClean=true;
            foreach(var (control,held,assist) in new[]{("J",true,false),("auto",false,true),("both",true,true)})
            {
                var g=LockedDisc();
                var locked=g.Mark;
                V pressed=V.Zero,heading=V.Zero,replant=V.Zero;
                for(int n=1;n<=63;n++)
                {
                    if(n==41)
                    {
                        pressed=hero.Position;
                        var mouse=camera.UnprojectPosition(pressed+V.Right*2.4f);
                        Demand(locked.Contains(pressed) && WalkAxis()==V.Zero &&
                            g.Position.DistanceTo(pressed)<4.4f &&
                            GetViewport().GetVisibleRect().HasPoint(mouse),"neutral Space fixture is not in reach");
                        auto=assist;
                        if(held)MoveKey(Key.J,true);
                        try
                        {
                            Press(Key.Space);
                            Tick(held:Input.IsKeyPressed(Key.J),mouse:mouse);
                        }
                        finally
                        {
                            if(held)MoveKey(Key.J,false);
                            auto=false;
                        }
                        heading=dashDir;
                        Demand(loom!.Action=="dash" && !sword.Contact && protection==Protection.Dodge,
                            "Space lost its ordinary cancel or displayed the wrong action");
                    }
                    else Tick(n<=19?V.Right:V.Zero);
                    if(n==51)replant=hero.Position;
                    Demand(g.Mark==locked && g.Fired==(n==63),"neutral input moved the danger or its release");
                    if(n==62)Demand(invulnerable<=0 && hp==400,"cannot measure neutral dodge under i-frames");
                }
                bool inside=locked.Contains(hero.Position);
                GD.Print(FormattableString.Invariant(
                    $"LOOM ESCAPE input={control} tick=41 from={pressed.X:F3}/{pressed.Z:F3} dir={heading.X:F3}/{heading.Z:F3} replant={replant.X:F3}/{replant.Z:F3} release=63 at={hero.Position.X:F3}/{hero.Position.Z:F3} radius={locked.Radius:F2} inside={inside} hp=400->{hp:F0}"));
                heldDodgeClean&=heading.Dot(V.Right)>.999f && (replant-pressed-V.Right*3.23f).Length()<.001f
                    && !inside && hp==400;
                slips++;
            }
            Demand(slips==3 && heldDodgeClean,"blade aim took over a neutral Space; player dodged into the disc");
            foreach(int pointer in new[]{0,1,2})
            {
                Isolate();
                // Turn only. Space should read this body bearing when the
                // pointer is outside, over a HUD button, or on our own boot.
                for(int i=0;i<12;i++)Tick(mouse:camera.UnprojectPosition(hero.Position+V.Right*3));
                Demand(look.Dot(V.Right)>.999f,"fallback fixture did not turn toward the field");
                var decoy=foes.First();
                decoy.Arrival=0;decoy.Position=hero.Position+V.Left*2.45f;
                var point=pointer switch
                {
                    0=>GetViewport().GetVisibleRect().Position-new Vector2(20,18),
                    1=>camera.UnprojectPosition(hero.Position+V.Left*2.4f),
                    _=>camera.UnprojectPosition(hero.Position+V.Left*.008f)
                };
                Press(Key.Space);
                Tick(held:true,mouse:point,overUi:pointer==1);
                Demand(dash>0 && dashDir.Dot(V.Right)>.999f && evadeBearing==null,
                    "an unusable pointer stole neutral Space from the body bearing");
            }
            Isolate();
            var lantern=foes.First(f=>f.Kind==Enemy.Mage);
            lantern.Arrival=0;lantern.Position=hero.Position+V.Right*2;
            var overLantern=camera.UnprojectPosition(lantern.Position+V.Up*2.45f);
            var groundDirection=hero.Position.DirectionTo(Ground(overLantern));
            Demand(Aim(overLantern)==lantern.Position && groundDirection.Dot(V.Right)<.95f,
                "fixture did not distinguish the sprite from the ground ray");
            Press(Key.Space);Tick(held:true,mouse:overLantern);
            Demand(dashDir.Dot(groundDirection)>.999f,
                "Space snapped to an enemy sprite instead of the ground ray");

            Isolate();dashCd=.36f;
            V at=hero.Position;
            Press(Key.Space);Tick(mouse:camera.UnprojectPosition(at+V.Right*2.4f));
            Demand(dash==0 && evadeBearing==null,"a cooling Space stored a cursor direction");
            dashCd=0;Tick(mouse:camera.UnprojectPosition(at+V.Left*2.4f));
            Demand(dash==0,"old cursor fired Space after cooldown");
            Press(Key.Space);Tick(mouse:camera.UnprojectPosition(at+V.Left*2.4f));
            Demand(dash>0 && dashDir.Dot(V.Left)>.999f,"accepted Space reused a rejected cursor");
            GD.Print("LOOM ESCAPE fallback=3 raw=1 rejected=1 resumed=1");
            Demand(dodges==24 && avoided==1 && hurt==1,"incomplete dash controls");
            GD.Print($"LOOM DODGE chords={dodges} neutral=2 first=1 cleared=3 outside={avoided} inside={hurt}");
            // A cooling K may not redirect an available J. Once it is
            // ready it still wins. Test both orders, held movement and
            // free movement through the dodge buffer.
            foreach(bool cooling in new[]{false,true})
            foreach(bool swap in new[]{false,true})
            foreach(bool stagger in new[]{false,true})
            {
                Isolate();
                heavyCd=cooling?.8f:0;
                queued=Evade;Tick(V.Back);
                for(int t=1;t<=11;t++)
                {
                    if(t==8)
                        CaptureBlade(swap?Crush:Cut,swap?V.Right:V.Left);
                    if(t==(stagger?9:8))
                        CaptureBlade(swap?Cut:Crush,swap?V.Left:V.Right);
                    Tick(V.Forward);
                    Demand(sword.Started==(t==11),"dash leaked a stroke or delayed a new press");
                }
                Demand(sword.Heavy!=cooling && facing.Dot(cooling?V.Left:V.Right)>.999f,
                    "a blocked strike stole the buffered bearing");
                throughDash++;
            }
            Isolate();
            CaptureBlade(Cut,V.Left);
            CaptureBlade(Cut,V.Right);
            Tick(V.Back,true);
            Demand(sword.Started && facing.Dot(V.Left)>.999f,"first light press was overwritten");
            for(int t=1;t<=14;t++)Tick(V.Forward,true);
            Demand(sword.Started && sword.Rank==2 && facing.Dot(V.Forward)>.999f,"held input did not re-aim");
            mixed++;
            Isolate();
            CaptureBlade(Cut,V.Left);
            ForgetBattleInput();Tick(V.Forward);
            Demand(!sword.Active && !sword.Contact,"queued key leaked across a phase transition");
            Press(Key.J);Tick(V.Right);
            Demand(sword.Started && facing.Dot(V.Right)>.999f,"silent key edge survived a reset");
            mixed++;
            Isolate();
            CaptureBlade(Cut,V.Forward);
            SetFieldPress(MouseButton.Left,camera.UnprojectPosition(hero.Position+V.Right*3));
            Tick(V.Left);
            Demand(sword.Started && facing.Dot(V.Right)>.995f,"explicit click lost to a direction chord");
            mixed++;
            Isolate();
            auto=true;
            var bait=foes.First();
            bait.Arrival=0; bait.Position=hero.Position+V.Right*1.92f;
            CaptureBlade(Cut,V.Left); Tick();
            Demand(sword.Started && facing.Dot(V.Left)>.999f,"automatic aim stole a keyed direction");
            mixed++;
            Isolate();
            auto=false;
            heavyCd=.78f;
            CaptureBlade(Crush,V.Right); Tick(V.Left,true);
            Demand(sword.Started && !sword.Heavy && facing.Dot(V.Left)>.999f,"cooling K turned held J");
            mixed++;
            Demand(captured==16 && throughDash==8 && mixed==5,"incomplete key coverage");
            GD.Print($"LOOM INTENT keys={captured} dash={throughDash} mixed={mixed}");
        }
        finally { auto=previousAuto; ForgetBattleInput(); }
    }

    // Only entered by --road-check in the .NET game. It runs Step, not an
    // alternate animation test player or a prerecorded sequence of poses.
    void CheckLoom()
    {
        const float dt=1f/60;
        bool previousAuto=auto;
        auto=false;
        var rig=loom!;
        void Isolate()
        {
            ResetSword();
            foreach(var f in foes){f.Arrival=100;f.Stun=100;}
        }
        void Tick(V aim,int buttons=0,bool held=false,V travelAxis=default)
        {
            var input=ReadBattleAim(held,false,false,aim,buttons,travelAxis);
            Step(dt,travelAxis,input.Aim,input.Held,input.Assist,input.Commands,input.Gesture);
        }
        try
        {
            CheckBladeEdges();
            CheckNorthChamber();
            CheckReadout();
            Demand(score.Count==25 && body.Texture is ViewportTexture,"not the original live rig");
            Demand(Math.Abs(rig.Marks.Sum(q=>q.Length)-1.37)<.00001,"combo length changed");
            Demand(rig.Marks.All(q=>q.Contact-q.Draw is >=.033 and <=.10001),"bad release cue");
            Demand(ClockReason(Phase.Battle,false,4,"attack1",.067)=="live"
                && ClockReason(Phase.End,false,54,"attack4",.10)=="live"
                && ClockReason(Phase.End,false,55,"fall",.11)=="live"
                && ClockReason(Phase.End,false,93,"fall",.63)=="settled"
                && ClockReason(Phase.Draft,false,100,"run",.14)=="choice"
                && ClockReason(Phase.Battle,true,104,"run",.15)=="pause"
                && ClockReason(Phase.Battle,false,105,"idle",.41)=="idle",
                "root deceleration hid an impact or a held pose was audited as live");
            GD.Print("LOOM VISIBLE damage+ending+fall=3");
            Isolate();
            int singles=0;
            for(int t=0;t<63;t++)
            {
                Tick(V.Right,t==0?Cut:0);
                if(sword.Contact)singles++;
            }
            Demand(singles==1 && !sword.Active,"single tap repeated");
            Tick(V.Forward,Cut);
            Demand(sword.Rank==1 && sword.Started,"timeout did not return to first stroke");

            int[] actual=[4,18,36,54,87,101,119,137];
            int[] taps=[0,11,28,45,79,93,111,128];
            V[] route=[V.Left,V.Forward,V.Right,V.Back,V.Right,V.Left,V.Back,V.Forward];
            foreach(bool tapping in new[]{false,true})
            {
                Isolate();
                int count=0,draws=0,begins=0;
                var contact=new List<int>();
                for(int t=0;t<149;t++)
                {
                    int shot=Array.IndexOf(taps,t);
                    V aim=tapping?(shot<0?-route[Math.Min(7,begins)]:route[shot]):route[Math.Min(7,begins)];
                    Tick(aim,shot>=0 && tapping?Cut:0,!tapping);
                    if(sword.Started)
                    {
                        Demand(begins<8 && facing.Dot(route[begins])>.999f,"wrong buffered aim");
                        begins++;
                    }
                    if(sword.Sweeping)
                    {
                        Demand(draws==count && !sword.Contact,"release coincided with impact");
                        draws++;
                    }
                    if(!sword.Contact)continue;
                    Demand(count<8 && actual[count]==t && sword.Rank==count%4+1,"strike drift");
                    Demand(facing.Dot(route[count])>.999f && rig.Face==LoomStage.Heading(facing),"direction lag");
                    Demand((rig.Tip-rig.Hand).Length()>24 && rig.Action==Cuts[sword.Rank],
                        "strike did not own the displayed blade");
                    Demand(stroke.Count==0 && !stroke.Ground && !body.FlipH,"whiff emitted impact or flip");
                    contact.Add(t);count++;
                }
                Demand(count==8 && begins==8 && draws==8,"stroke, release and strike counts diverged");
                GD.Print($"LOOM chain={(tapping?"tap":"hold")} contact={string.Join(",",contact)} count={count}");
            }
            // A side-on reversal can end on the right pose after visibly
            // going backwards. Check every committed step of the hand-off.
            int handOvers=0;
            float lowTurn=360,highTurn=0,tipStep=0;
            foreach(var startSide in new[]{V.Right,V.Left})
            foreach(float offsetDeg in new[]{0f,37f})
            {
                Isolate();
                float slant=Mathf.DegToRad(offsetDeg);
                var afterTurn=-startSide*MathF.Cos(slant)+V.Back*MathF.Sin(slant);
                Vector2 priorEdge=default;
                float priorBearing=0;
                for(int stamp=0;stamp<=18;stamp++)
                {
                    Tick(stamp<14?startSide:afterTurn,held:true);
                    float edgeAngle=(rig.Tip-rig.Hand).Angle();
                    if(stamp>=14)
                    {
                        Demand(sword.Rank==2 && facing.Dot(afterTurn)>.999f &&
                            sword.Contact==(stamp==18),"misdirected side reversal");
                        float turnStep=startSide.X*Mathf.RadToDeg(Mathf.AngleDifference(priorBearing,edgeAngle));
                        lowTurn=Math.Min(lowTurn,turnStep);
                        highTurn=Math.Max(highTurn,turnStep);
                        tipStep=Math.Max(tipStep,priorEdge.DistanceTo(rig.Tip)*.5f);
                    }
                    priorEdge=rig.Tip;
                    priorBearing=edgeAngle;
                }
                handOvers++;
            }
            Demand(lowTurn>8 && highTurn<42 && tipStep<56,"return blade stalled or reversed");
            GD.Print(FormattableString.Invariant(
                $"LOOM TRANSFER pairs={handOvers} min={lowTurn:F2} max={highTurn:F2} tip={tipStep:F2}"));

            // One action route, two presentation cadences. Real movement and
            // locked oblique strokes, then three immediate reversals. Fractional
            // sampling must not change the next committed guard or grip.
            var line=new (Vector2 Grip,Vector2 Point,Vector2 Open,Vector2 Hinge,Vector2 Hair,Vector2 Silk,int Rank,bool Impact)[151];
            int catches=0;
            for(int pass=0;pass<2;pass++)
            {
                Isolate();
                int aimed=0;
                V[] axes=[V.Left,V.Right,V.Forward,(V.Right+V.Back*.64f).Normalized(),
                    V.Left,V.Back,V.Right,V.Forward];
                for(int i=0;i<line.Length;i++)
                {
                    var direction=i<24?(i<8?V.Left:i<16?V.Right:V.Forward):
                        i<114?axes[aimed%axes.Length]:((i/3)%2==0?V.Left:V.Right);
                    bool attacking=i>=24 && i<114;
                    Tick(direction,held:attacking,travelAxis:attacking?V.Zero:direction);
                    if(sword.Started)aimed++;
                    if(rig.Steering)catches++;
                    if(sword.Contact)Demand(!rig.Steering,"wrist steering survived its hit marker");
                    var stamp=(Grip:rig.Hand,Point:rig.Tip,Open:rig.OpenHand,Hinge:rig.Hinge,
                        Hair:rig.HairEnd,Silk:rig.TieEnd,Rank:sword.Rank,Impact:sword.Contact);
                    Demand(Math.Abs((stamp.Point-stamp.Grip).Length()-110)<.08,
                        "projected sword stretched or separated from grip");
                    if(pass==0)line[i]=stamp;
                    else
                    {
                        var expected=line[i];
                        Demand(stamp.Grip.DistanceTo(expected.Grip)<.03f &&
                            stamp.Point.DistanceTo(expected.Point)<.03f &&
                            stamp.Open.DistanceTo(expected.Open)<.03f &&
                            stamp.Hinge.DistanceTo(expected.Hinge)<.03f &&
                            stamp.Hair.DistanceTo(expected.Hair)<.03f &&
                            stamp.Silk.DistanceTo(expected.Silk)<.03f &&
                            stamp.Rank==expected.Rank && stamp.Impact==expected.Impact,
                            "sub-frame pose escaped into physics at "+i);
                        SampleLoom(1.0/240);
                        SampleLoom(1.0/120);
                        SampleLoom(1.0/70);
                    }
                }
            }
            Demand(catches>0,"no overlapping changes of guard");
            GD.Print($"LOOM PIVOT interleaved={line.Length} joins={catches} timing=identical");
            float worstPalm=0,worstPoint=0;
            foreach(int button in new[]{Cut,Crush,Evade})
            foreach(bool reverse in new[]{false,true})
            {
                Isolate();
                for(int i=0;i<16;i++)Tick(V.Left,travelAxis:V.Left);
                var axis=reverse?V.Right:V.Left;
                int hops=0;
                while((rig.Face!=LoomStage.Heading(axis) || rig.Action!="run") && hops++<20)
                    Tick(axis,travelAxis:axis);
                Demand(rig.Face==LoomStage.Heading(axis) && rig.Action=="run","never entered turn");
                var grip=rig.Hand;
                var point=rig.Tip;
                for(int i=0;i<=6;i++)
                {
                    Tick(axis,i==0?button:0,travelAxis:axis);
                    if(i==0)Demand(rig.Steering,"same-view action ignored a live guard");
                    if(sword.Contact)Demand(!rig.Steering,"replanned cut outlived its clock");
                    worstPalm=Math.Max(worstPalm,grip.DistanceTo(rig.Hand)*.5f);
                    worstPoint=Math.Max(worstPoint,point.DistanceTo(rig.Tip)*.5f);
                    grip=rig.Hand;
                    point=rig.Tip;
                }
            }
            Demand(worstPalm<40 && worstPoint<90,"instant turn or attack hand swap");
            GD.Print(FormattableString.Invariant(
                $"LOOM GUARD mirrored+continuous=6 wrist={worstPalm:F3} point={worstPoint:F3}"));
            // Pressing a direction+attack on the very same tick is different
            // from first waiting until the run sprite has already turned.
            int pivots=0;
            float openJump=0,gripJump=0,elbowJump=0,hairJump=0,silkJump=0;
            foreach(var axis in new[]{V.Left,V.Right,V.Forward,V.Back})
            foreach(int wait in new[]{11,17,22,28})
            foreach(int button in new[]{Cut,Crush})
            {
                Isolate();
                for(int i=0;i<wait;i++)Tick(axis,travelAxis:axis);
                Demand(rig.Face==LoomStage.Heading(axis) && rig.Action=="run","palm route not moving");
                var before=rig.OpenHand;
                var oldHair=rig.HairEnd-rig.Nape;
                var oldTie=rig.TieEnd-rig.Nape;
                var grip=rig.Hand;
                var hinge=rig.Hinge;
                Tick(-axis,button,travelAxis:-axis);
                Demand(sword.Started && rig.Face==LoomStage.Heading(-axis) && rig.Steering,
                    "reversal did not honour its locked bearing");
                hairJump=Math.Max(hairJump,.5f*oldHair.DistanceTo(rig.HairEnd-rig.Nape));
                silkJump=Math.Max(silkJump,.5f*oldTie.DistanceTo(rig.TieEnd-rig.Nape));
                openJump=Math.Max(openJump,.5f*before.DistanceTo(rig.OpenHand));
                gripJump=Math.Max(gripJump,.5f*grip.DistanceTo(rig.Hand));
                elbowJump=Math.Max(elbowJump,.5f*hinge.DistanceTo(rig.Hinge));
                Demand(Math.Abs((rig.Tip-rig.Hand).Length()-110)<.08,"lost length on reversal");
                pivots++;
            }
            Demand(openJump<35 && gripJump<30 && elbowJump<31,"palm crossed a torso in one tick");
            GD.Print(FormattableString.Invariant(
                $"LOOM PALM pivots={pivots} grip={gripJump:F3} elbow={elbowJump:F3} free={openJump:F3}"));
            Demand(hairJump<32 && silkJump<32,"silk switched sides before the neck turned");
            GD.Print(FormattableString.Invariant(
                $"LOOM PLUME pivots={pivots} tail={hairJump:F3} silk={silkJump:F3}"));
            // Exercise the actual two AnimationPlayer boots, not the root or
            // a predicted velocity. Face changes, a hard stop, then another
            // launch with projected draws deliberately interleaved.
            Vector2 Mark(Vector2 pin)
            {
                var floor=new Vector2(hero.Position.X,hero.Position.Z*.8829476f)*(720f/14);
                return floor+(pin-new Vector2(256,LoomStage.Pivot))*.5f;
            }
            float worstSlide=0,worstAir=0,worstAhead=0,worstLanding=0,worstCross=0;
            int loadCount=0,projectCount=0,replayed=0;
            var stops=new (Vector2 Left,Vector2 Right,int Sound,
                (Vector2 Back,Vector2 Front,Vector2 Trail) Cloth)[77];
            int northCount=0;
            float hemError=0;
            foreach(var (from,to,toe) in new[]{
                (V.Left,V.Right,17),(V.Forward,V.Back,33),(V.Right,V.Forward,20),
                ((V.Left+V.Back).Normalized(),(V.Right+V.Forward).Normalized(),18)})
            for(int pass=0;pass<2;pass++)
            {
                Isolate();
                var previous=(L:Mark(rig.Left),R:Mark(rig.Right),Air:rig.Lift);
                var priorRender=previous;
                bool tookStep=false;
                for(int i=0;i<stops.Length;i++)
                {
                    V motion=i<toe?from:i<toe+20?to:i<toe+36?V.Zero:from;
                    Tick(motion==V.Zero?to:motion,travelAxis:motion);
                    var here=(L:Mark(rig.Left),R:Mark(rig.Right),Air:rig.Lift);
                    bool walking=rig.Action=="run";
                    if(walking)
                    {
                        float dL=here.L.DistanceTo(previous.L),dR=here.R.DistanceTo(previous.R);
                        worstAir=Math.Max(worstAir,Math.Max(dL,dR));
                        if(pass==1 && tookStep)
                        {
                            float l=here.L.DistanceTo(priorRender.L);
                            float r=here.R.DistanceTo(priorRender.R);
                            worstCross=Math.Max(worstCross,Math.Max(l,r));
                            if(priorRender.Air.Y==0 && here.Air.Y==0)worstLanding=Math.Max(worstLanding,l);
                            if(priorRender.Air.X==0 && here.Air.X==0)worstLanding=Math.Max(worstLanding,r);
                        }
                        if(tookStep && previous.Air.Y==0 && here.Air.Y==0)
                        {worstSlide=Math.Max(worstSlide,dL);loadCount++;}
                        if(tookStep && previous.Air.X==0 && here.Air.X==0)
                        {worstSlide=Math.Max(worstSlide,dR);loadCount++;}
                    }
                    previous=here;tookStep=walking;
                    var tips=rig.NorthHem;
                    if(pass==0)stops[i]=(here.L,here.R,loomSteps,tips);
                    else
                    {
                        var saved=stops[i];
                        Demand(saved.Left.DistanceTo(here.L)<.03f && saved.Right.DistanceTo(here.R)<.03f &&
                            saved.Sound==loomSteps,"presentation changed the next landing at "+i);
                        if(rig.Face==LoomStage.Look.Up)
                        {
                            northCount++;
                            hemError=Math.Max(hemError,Math.Max(tips.Back.DistanceTo(saved.Cloth.Back),
                                Math.Max(tips.Front.DistanceTo(saved.Cloth.Front),
                                    tips.Trail.DistanceTo(saved.Cloth.Trail))));
                        }
                        SampleLoom(1.0/120);
                        if(walking && here.Air.Y==0 && rig.Lift.Y==0)
                        {worstAhead=Math.Max(worstAhead,Mark(rig.Left).DistanceTo(here.L));projectCount++;}
                        if(walking && here.Air.X==0 && rig.Lift.X==0)
                        {worstAhead=Math.Max(worstAhead,Mark(rig.Right).DistanceTo(here.R));projectCount++;}
                        SampleLoom(.99*dt);
                        priorRender=(Mark(rig.Left),Mark(rig.Right),rig.Lift);
                        replayed++;
                    }
                }
            }
            Demand(northCount>20 && hemError<.03f,"sub-frame draws moved a northern hem");
            GD.Print(FormattableString.Invariant(
                $"LOOM HEM replay={northCount} drift={hemError:F4}"));
            Demand(loadCount>75 && projectCount>28 && worstSlide<.06f && worstAhead<.06f,
                "a loaded boot slipped or no double samples were checked");
            Demand(worstLanding<.12f && worstCross<12.6f,"rendered toe missed the incoming footprint");
            Demand(worstAir<12.2f,"turn teleported an airborne boot");
            GD.Print(FormattableString.Invariant(
                $"LOOM SOLE interleaved={replayed} load={loadCount} projected={projectCount} slide={worstSlide:F4} render={worstAhead:F4} peak={worstAir:F4} landing={worstLanding:F4} cross={worstCross:F4}"));
            // A late attack from a moving root used to inherit both airborne
            // boots. Recreate the crossing/counter-step and the very last
            // turn out of rank four using Step, not animation timestamps.
            int cutPairs=0,cutPins=0,cutFrames=0,softSteps=0;
            int equalSamples=0;
            float sameShade=0,nearShade=0;
            float cutSlide=0,cutJump=0,cutLate=0;
            var planted=new (Vector2 Left,Vector2 Right,int Foot,int Sound)[94];
            foreach(var routeIn in new[]{V.Right,V.Forward,V.Left,V.Back})
            for(int pass=0;pass<2;pass++)
            {
                Isolate();
                hero.Position=V.Zero;
                for(int t=0;t<24;t++)Tick(routeIn,travelAxis:routeIn);
                var beforeL=Mark(rig.Left);
                var beforeR=Mark(rig.Right);
                var lateL=beforeL;
                var lateR=beforeR;
                int landed=-9,load=0,issued=0;
                var catchAt=Vector2.Zero;
                for(int t=0;t<planted.Length;t++)
                {
                    V direction=t<10?V.Left:t<28?V.Forward:t<45?V.Back:V.Right;
                    V travel=t<17?routeIn:t<67?-routeIn:V.Zero;
                    // WASD+J follows travel. A held pointer is the actual
                    // orthogonal/reverse aiming path, even while running.
                    if(t==0)primaryField=true;
                    var intent=ReadBattleAim(false,t<76,false,t>=80?V.Left:direction,0,travel);
                    int previousHeelCount=loomSteps;
                    Step(dt,travel,intent.Aim,intent.Held,intent.Assist,intent.Commands,intent.Gesture);
                    if(loomSteps!=previousHeelCount && sword is LoomClock blade && blade.Active &&
                        (blade.Rank<4 || blade.Age<.31))
                    {
                        Demand(loomSteps==previousHeelCount+1 && sword.Contact && rig.LoadFoot!=0 && loomWalking,
                            "running footfall sounded while the stroke was in the air");
                        softSteps++;
                    }
                    var l=Mark(rig.Left);
                    var r=Mark(rig.Right);
                    cutJump=Math.Max(cutJump,Math.Max(l.DistanceTo(beforeL),r.DistanceTo(beforeR)));
                    if(pass==1 && t>0)
                        cutLate=Math.Max(cutLate,Math.Max(l.DistanceTo(lateL),r.DistanceTo(lateR)));
                    beforeL=l;beforeR=r;
                    if(sword.Contact)
                    {
                        Demand(issued<4 && t==actual[issued] && sword.Rank==issued+1 && facing.Dot(direction)>.999f,
                            "travelling strike changed the authored cue");
                        issued++;
                        load=rig.LoadFoot;
                        Demand(load==1 || load==2,"no pressure under a travelling strike");
                        landed=t;catchAt=load==1?l:r;
                        cutPins++;
                    }
                    if(t-landed<=2)
                    {
                        Demand(rig.LoadFoot==load && (load==1?rig.Lift.Y:rig.Lift.X)==0,
                            "pressure escaped before the follow-through");
                        cutSlide=Math.Max(cutSlide,catchAt.DistanceTo(load==1?l:r));
                        cutPairs++;
                    }
                    if(pass==0)planted[t]=(l,r,rig.LoadFoot,loomSteps);
                    else
                    {
                        var expected=planted[t];
                        Demand(l.DistanceTo(expected.Left)<.03f && r.DistanceTo(expected.Right)<.03f &&
                            rig.LoadFoot==expected.Foot && loomSteps==expected.Sound,
                            "extra drawing changed a strike or its sound");
                        if(sword.Active)
                        {
                            var ink=rig.Lift;
                            var pressure=rig.LoadFoot;
                            var rootAt=hero.Position;
                            var release=sword.Contact;
                            int steps=loomSteps;
                            SampleLoom(0);
                            sameShade=Math.Max(sameShade,rig.Lift.DistanceTo(ink));
                            Demand(Mark(rig.Left).DistanceTo(l)<.001f && Mark(rig.Right).DistanceTo(r)<.001f,
                                "a second drawing at the same timestamp moved a boot");
                            SampleLoom(.0001*dt);
                            nearShade=Math.Max(nearShade,rig.Lift.DistanceTo(ink));
                            Demand(pressure==rig.LoadFoot && steps==loomSteps && hero.Position==rootAt
                                && sword.Contact==release,"shadow preview committed a step or blade");
                            equalSamples++;
                        }
                        SampleLoom(.25*dt);SampleLoom(.96*dt);
                        lateL=Mark(rig.Left);lateR=Mark(rig.Right);
                        if(t-landed<=2)
                            cutSlide=Math.Max(cutSlide,catchAt.DistanceTo(Mark(load==1?rig.Left:rig.Right)));
                        cutFrames++;
                    }
                }
                Demand(issued==4 && rig.Action=="idle","a stop or about-face lost the fourth stroke");
            }
            Demand(equalSamples==332 && sameShade<.0001f && nearShade<.0002f,
                "a repeated stamp changed the contact shadow");
            GD.Print(FormattableString.Invariant(
                $"LOOM SHADE exact={equalSamples} near={equalSamples} same={sameShade:F7} onset={nearShade:F7}"));
            Demand(cutPins==32 && cutPairs==96 && softSteps>=8 && cutSlide<.06f && cutJump<12.3f && cutLate<12.8f,
                "feet skipped between cuts, planting, or release");
            GD.Print(FormattableString.Invariant(
                $"LOOM BRACE contacts={cutPins} held={cutPairs} projected={cutFrames} slide={cutSlide:F4} peak={cutJump:F4} late={cutLate:F4} steps={softSteps}"));
            foreach(int cancel in new[]{2,5})
            {
                Isolate();
                Tick(V.Left,Cut);
                for(int t=1;t<cancel;t++)Tick(V.Left);
                Tick(V.Right,Evade);
                Demand(rig.Action=="dash","dash not animated");
                for(int i=1;i<11;i++)Tick(V.Right,i==9?Cut:0);
                Tick(V.Back);
                Demand(sword.Started && sword.Rank==(cancel==2?1:2) && facing.Dot(V.Right)>.999f,
                    "evade lost buffered tap or consumed unreleased stroke");
            }
            Isolate();
            Tick(V.Left,Crush);
            for(int t=1;t<=6;t++)Tick(V.Left);
            Demand(sword.Contact && sword.Heavy && sword.Rank==4,"heavy not on closing cue");
            foreach(var axis in new[]{V.Left,V.Right,V.Forward,V.Back})
            {
                Isolate();
                for(int t=0;t<40;t++)Tick(axis,travelAxis:axis);
                Demand(rig.Action=="run" && rig.Face==LoomStage.Heading(axis),"wrong running view");
                Demand(rig.BoneCount is >=60 and <=100 && rig.Parts is >=23 and <=30,"incomplete binding");
                Demand(loomSteps>=2 && loomSteps==1+(int)Math.Floor(loomRun/.265),"unexpected heel event");
                for(int t=0;t<25;t++)Tick(axis);
                int silent=loomSteps;
                for(int t=0;t<5;t++)Tick(axis);
                Demand(loomSteps==silent && rig.Action=="idle","ghost footstep at rest");
            }
            Isolate();
            hero.Position=new V(-20,0,0);
            for(int i=0;i<21;i++)Tick(V.Left,travelAxis:V.Left);
            Demand(loomSteps==0 && rig.Action=="idle","blocked foot emitted sound");
            Isolate();
            heroForce=V.Left*5.4f;
            for(int i=0;i<17;i++)Tick(V.Right);
            Demand(loomSteps==0,"knockback emitted sound");
            Isolate();
            for(int i=0;i<11;i++)Tick(V.Right,i==0?Evade:0,travelAxis:V.Right);
            Demand(loomSteps==0 && dash==0 && Math.Abs(hero.Position.DistanceTo(Outpost)-.17f*19)<.0002f,
                "dash emitted a walk step or used the entire fractional tail");
            CheckStrokeDynamics(rig);
            CheckCatch(rig);
            GD.Print("LOOM PASS four headings; continuous run; heavy, taps, hold, dodge before/after, wall, recoil");
        }
        finally {auto=previousAuto;}
    }
}
