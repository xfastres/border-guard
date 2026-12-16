using Godot;
using V=Godot.Vector3;

// An orthographic ink layer. AnimationPlayer is manual: every visible pose,
// including a partial physics interval, comes from the same authored curves.
// The 3D actors see this real-time alpha in their existing occlusion shader.
internal sealed partial class LoomStage
{
    public const float Pivot=324;
    public const float Pixel=14f/720f/2f;
    public const double Period=.53;
    public enum Look { Down, Left, Up, Right }
    const double Fade=.068;
    public readonly CutMark[] Marks=new CutMark[4];
    public readonly SubViewport Canvas;
    readonly Shell[] views;
    readonly PivotPass pass=new();
    readonly record struct SamplePoint(double Now,double At,V Aim,float Turn,float Brake,float Launch,
        float SideHit,double Cycle,V Drive,float Weight,V World,float Rate);
    SamplePoint lastTick;
    bool projected;
    public bool Steering=>pass.Steering;
    Shell? current, trailing;
    double turnTime, clipTime, blendTime;
    float? northFinishFrom;
    internal bool HoldsNorthGuard=>northFinishFrom.HasValue;
    string action="";
    public string Action=>action;
    public Look Face {get;private set;}
    public Vector2 Tip=>current!.Tip.GlobalPosition;
    public Vector2 Hand=>current!.Hand.GlobalPosition;
    public Vector2 OpenHand=>current!.Open.GlobalPosition;
    public Vector2 Nape=>current!.Nape.GlobalPosition;
    public Vector2 HairEnd=>current!.Tail.GlobalPosition;
    public Vector2 TieEnd=>current!.Tie.GlobalPosition;
    public Vector2 Hinge=>current!.Elbow.GlobalPosition;
    public Vector2 Left=>current!.Left.GlobalPosition+new Vector2(0,4);
    public Vector2 Right=>current!.Right.GlobalPosition+new Vector2(0,4);
    public Vector2 Lift {get;private set;}
    public int BoneCount=>current!.Rig.Length;
    public int Parts=>current!.Parts;
    public double SampleTime {get;private set;}

    // Movie checks only. A moving camera or HUD cannot prove the hero moved.
    // Precision here applies to the trace, never the authored motion.
    static string Pair(Bone2D pin)
    {
        var v=pin.GlobalPosition;
        return FormattableString.Invariant($"{v.X:F3}/{v.Y:F3}");
    }
    public string ArmWitness()
    {
        var p=current!;
        return string.Join(":",Pair(p.Shoulder),Pair(p.Elbow),Pair(p.FreeShoulder),
            Pair(p.FreeElbow),Pair(p.Open));
    }
    public string PoseWitness()
    {
        var p=current!;
        return string.Join(":",Pair(p.Head),Pair(p.Ribs),Pair(p.Hand),Pair(p.Tip),
            Pair(p.Left),Pair(p.Right),Pair(p.Tail),Pair(p.Tie));
    }

    // The ground-space sole owns the boot. A knee and its two connected
    // segments are fitted afterwards; nudging only the ankle pulls the shoe
    // straight out of the cuff on diagonal runs. Decode just two native
    // Beziers per boot while a moving strike owns the shoulders and hands.
    sealed class Leg
    {
        readonly Animation run;
        readonly Bone2D sole,knee,thigh,shin;
        readonly int x,y;
        readonly double contact;
        public Leg(Node2D view,Animation track,string leg,double plant)
        {
            run=track;contact=plant;
            sole=view.GetNode<Bone2D>("%Sole"+leg);
            var pelvis=view.GetNode<Bone2D>("Rig/Root/Seat/Pelvis"+leg);
            knee=pelvis.GetNode<Bone2D>("Knee"+leg);
            thigh=pelvis.GetNode<Bone2D>("Thigh"+leg);
            shin=knee.GetNode<Bone2D>("Shin"+leg);
            var path="Rig/Root/Sole"+leg+":position:";
            x=run.FindTrack(path+"x",Animation.TrackType.Bezier);
            y=run.FindTrack(path+"y",Animation.TrackType.Bezier);
            if(x<0 || y<0)throw new InvalidOperationException("Missing foot support curves: "+leg);
        }
        static void Join(Bone2D segment,Vector2 tip,float length)
        {
            if(tip.LengthSquared()<.001f)return;
            segment.Rotation=tip.Angle()-Mathf.Pi*.5f;
            segment.Scale=new Vector2(segment.Scale.X,tip.Length()/length);
        }
        public Vector2 Target(double cycle,Vector2 slip,float bias,out float t)
        {
            t=(float)((cycle-contact+Period)%Period);
            float d=t<=.12f?t-.06f:.06f-.12f*Mathf.SmoothStep(.12f,.53f,t);
            var arc=new Vector2((float)run.BezierTrackInterpolate(x,cycle),
                (float)run.BezierTrackInterpolate(y,cycle));
            var landed=arc+slip*(d*6.5f*720f/14f);
            return sole.Position.Lerp(landed,bias);
        }
        public void Fit(Vector2 place,Vector2 roll,bool soft)
        {
            var correction=place-sole.Position;
            sole.Position=place;
            knee.Position+=(correction-roll)*.45f;
            if(soft)
            {
                // The high view can fold the shin into a single dark pixel
                // when the body braces. Keep the knee off the planted cuff.
                float reach=knee.GlobalPosition.DistanceTo(sole.GlobalPosition)*.5f;
                if(reach<6.5f)
                    knee.Position+=Vector2.Up*((6.5f-reach)*.92f+
                        (1-Mathf.SmoothStep(2,6.5f,reach))*1.75f);
            }
            Join(thigh,knee.Position,16.9f);
            Join(shin,knee.ToLocal(sole.GlobalPosition),17f);
        }
    }

    sealed class Shell
    {
        public readonly Node2D Entity;
        public readonly AnimationPlayer Player;
        public readonly Bone2D Tip,Hand,Blade,Right,Left,Train,Tail,Tie,Ribs;
        public readonly Leg Front,Rear;
        public readonly Skirts Robe;
        public readonly Sleeves Cloth;
        public readonly Bone2D[] Rig;
        public readonly int Parts, Sign;
        public readonly Bone2D Shoulder,Elbow,FreeShoulder,FreeElbow,Open,Neck,Head,Nape;
        public readonly float[] Compass=new float[6];
        public readonly (Bone2D[] Knots,double Drift)[] Strands;
        readonly (CanvasItem Piece,float Leave,float Enter)[] inkLayers;
        bool faded;
        readonly Transform2D[] from;
        readonly CanvasItem ink;
        public Shell(SubViewport canvas,string scene,Look direction,CutMark[] marks)
        {
            Entity=GD.Load<PackedScene>("res://art/Loom/"+scene+".tscn").Instantiate<Node2D>();
            Entity.Name=direction.ToString();
            Sign=direction==Look.Right?-1:1;
            Entity.Position=new Vector2(256,Pivot);
            Entity.Scale=new Vector2(2*Sign,2);
            Entity.Visible=false;
            canvas.AddChild(Entity);
            Player=Entity.GetNode<AnimationPlayer>("Loom");
            var skeleton=Entity.GetNode<Skeleton2D>("Rig");
            Rig=new Bone2D[skeleton.GetBoneCount()];
            var run=Player.GetAnimation("run");
            Robe=new Skirts(Entity,direction);
            Front=new Leg(Entity,run,"L",0);Rear=new Leg(Entity,run,"R",.265);
            from=new Transform2D[Rig.Length];
            for(int i=0;i<Rig.Length;i++)Rig[i]=skeleton.GetBone(i);
            ink=Entity.GetNode<CanvasItem>("Ink");
            // In the north-facing drawing the unarmed hand passes behind
            // the back. Drawing it on top of the sash on a reversal made
            // the left cuff read as a second sword grip for two frames.
            if(direction==Look.Up)
            {
                var near=ink.GetNode<Polygon2D>("ArmR");
                foreach(string part in new[]{"ArmL","SleeveL","CuffL","PalmL"})
                    ink.MoveChild(ink.GetNode<Polygon2D>(part),near.GetIndex());
            }
            Parts=ink.GetChildCount();
            if(Rig.Length is <60 or >100 || Parts is <23 or >30)
                throw new InvalidOperationException("Incomplete original rig: "+scene);
            foreach(var clip in new[]{"idle","run","dash","hit","fall","rise"})
                if(!Player.HasAnimation(clip))throw new InvalidOperationException(scene+"/"+clip);
            for(int i=0;i<4;i++)
            {
                var mark=CutMark.Read(Player.GetAnimation("attack"+(i+1)));
                if(direction==Look.Down)marks[i]=mark;
                if(marks[i]!=mark)throw new InvalidOperationException("Unequal strike windows "+scene);
            }
            Bone2D Joint(string name)=>Entity.GetNode<Bone2D>("%"+name);
            Tip=Joint("SwordPoint");Hand=Joint("Grip");Blade=Joint("Blade");
            Right=Joint("SoleR");Left=Joint("SoleL");
            Train=Joint("Train4");Tail=Joint("Ponytail5");Tie=Joint("TieLong5");Ribs=Joint("Ribs");
            Shoulder=Ribs.GetNode<Bone2D>("ShoulderR");
            Elbow=Shoulder.GetNode<Bone2D>("ElbowR");
            FreeShoulder=Ribs.GetNode<Bone2D>("ShoulderL");
            FreeElbow=FreeShoulder.GetNode<Bone2D>("ElbowL");
            Open=FreeElbow.GetNode<Bone2D>("Seal");
            Neck=Ribs.GetNode<Bone2D>("Neck");Head=Joint("Head");
            Nape=Head.GetNode<Bone2D>("Nape");
            Cloth=new Sleeves(Rig.Where(b=>b==Ribs || b==Shoulder || b==FreeShoulder ||
                Shoulder.IsAncestorOf(b) || FreeShoulder.IsAncestorOf(b)).ToArray());
            Bone2D[] Lock(string name,int count)
            {
                var points=new Bone2D[count];
                for(int i=0;i<count;i++)points[i]=Nape.GetNode<Bone2D>(name+i);
                return points;
            }
            Strands=[(Lock("Ponytail",6),.080),(Lock("TieLong",6),.097),(Lock("TieShort",4),.073)];
            var layers=new List<(CanvasItem,float,float)>(Parts);
            foreach(var part in ink.GetChildren().OfType<CanvasItem>())
            {
                var (a,b)=part.Name.ToString() switch
                {
                    "Ponytail"=>(.20f,1f),
                    "TieShort" or "TieLong"=>(.075f,1f),
                    "Train" or "SkirtBack" or "KnotTail"=>(.43f,.70f),
                    "SleeveR" or "SleeveL" or "SkirtFront"=>(.26f,.84f),
                    _=>(0f,1f)
                };
                layers.Add((part,a,b));
            }
            inkLayers=layers.ToArray();

            // Take the authored guard bearings once while hidden. No look-ahead
            // seek, decoded image, or animation event in the combat loop.
            for(int slot=0;slot<Compass.Length;slot++)
            {
                Player.Play(slot==0?"dash":"attack"+Math.Min(slot,4));
                double cue=slot switch
                {
                    0=>PivotPass.DashMark,
                    4=>PivotPass.Raise,
                    5=>PivotPass.LinkedRaise,
                    _=>marks[slot-1].Contact
                };
                Player.Seek(cue,true,true);
                Compass[slot]=(Tip.GlobalPosition-Hand.GlobalPosition).Angle();
            }
            if(direction is Look.Left or Look.Right)
            {
                var heavy=CutHeavySide(Player.GetAnimation("attack4"));
                if(CutMark.Read(heavy)!=marks[3])
                    throw new InvalidOperationException("Independent heavy pose changed a combat mark");
                Player.GetAnimationLibrary("").AddAnimation(SideHeavy,heavy);
            }
            Player.Stop();
        }
        public void SetLayer(bool departing)
        {
            Entity.ZIndex=departing?0:1;
            foreach(var (part,leave,_) in inkLayers)
            {
                part.Visible=!departing || leave>0;
                part.SelfModulate=new Color(1,1,1,departing?leave:1);
            }
            Entity.Modulate=Colors.White;
            faded=true;
        }
        public void Dress(float fade)
        {
            if(!faded)return;
            foreach(var (part,_,enter) in inkLayers)
                if(enter<1)part.SelfModulate=new Color(1,1,1,Mathf.Lerp(enter,1,fade));
            if(fade>=1)faded=false;
        }
        public void Remember()
        {
            for(int i=0;i<Rig.Length;i++)from[i]=Rig[i].Transform;
        }
        public void Mix(float k)
        {
            if(k>=1)return;
            for(int i=0;i<Rig.Length;i++)Rig[i].Transform=from[i].InterpolateWith(Rig[i].Transform,k);
        }
    }

    public LoomStage(Game game,Sprite3D body)
    {
        Canvas=new SubViewport
        {
            Name="InkPortrait",Disable3D=true,World2D=new World2D(),TransparentBg=true,
            Size=new Vector2I(512,512),RenderTargetUpdateMode=SubViewport.UpdateMode.Always
        };
        game.AddChild(Canvas);
        views=[new(Canvas,"Front",Look.Down,Marks),new(Canvas,"Side",Look.Left,Marks),
               new(Canvas,"Back",Look.Up,Marks),new(Canvas,"Side",Look.Right,Marks)];
        body.Texture=Canvas.GetTexture();
        body.RegionEnabled=false;
        // Retain the UV dimensions for projective occlusion and the foot probes.
        body.RegionRect=new Rect2(0,0,512,512);
        body.Offset=new Vector2(0,Pivot-256);
        body.PixelSize=Pixel;body.FlipH=false;
        body.Scale=V.One;body.Position=V.Zero;
    }
    public void Reset()
    {
        current=trailing=null;action="";
        northFinishFrom=null;sideHeavy=false;
        turnTime=clipTime=blendTime=0;
        projected=false;stance=source=default;reaction=default;pass.Clear();
        foreach(var v in views){v.Entity.Hide();v.SetLayer(false);}
    }
    static V Axis(Look d)=>d switch { Look.Left=>V.Left,Look.Up=>V.Forward,Look.Right=>V.Right,_=>V.Back };
    internal static Look Heading(V aim)=>
        MathF.Abs(aim.X)>MathF.Abs(aim.Z)?aim.X>0?Look.Right:Look.Left:aim.Z<0?Look.Up:Look.Down;

    // This is called only by the physics path. A render-only pose must never
    // reselect a facing, advance a chain or double-emit a cue.
    public void Select(string clip,V aim,double now,bool strike,bool newCut,bool heavy=false)
    {
        var facing=Heading(aim);
        if(!strike && current!=null && aim.Dot(Axis(Face))>.65f)facing=Face;
        bool changing=current==null || Face!=facing;
        bool dedicated=heavy && clip=="attack4" && facing is Look.Left or Look.Right;
        bool bridge=sideHeavy || dedicated;
        if(changing || action!=clip || newCut)
        {
            // A 120 Hz render between steps must not become the next 60 Hz
            // blend's physical start pose, even after a rapid reversal.
            if(projected && current!=null)Pose(lastTick);
            projected=false;
            reaction=default;
            pass.Clear();
        }
        if(changing)
        {
            if(trailing!=null)trailing.Entity.Hide();
            trailing=current;
            if(trailing!=null)
            {
                trailing.SetLayer(true);
                if(clip is "run" or "idle" or "dash" || strike)pass.Depart(trailing);
            }
            current=views[(int)facing];
            current.SetLayer(false);
            current.Entity.Show();
            turnTime=now;Face=facing;
        }
        if(changing || action!=clip || newCut)
        {
            // Every chained stroke begins at the previous stroke's endpoint.
            // Never smooth away the first few milliseconds of a real attack.
            bool linked=!bridge && strike && action.StartsWith("attack",StringComparison.Ordinal)
                && ((action[^1]=='4' && clip[^1]=='1') || clip[^1]==action[^1]+1);
            // An action can arrive on the next input tick after the facing
            // changed. A fresh stroke, dodge or large oblique redirect must
            // catch the last visible guard, not jump through a one-tick mix.
            bool catchGuard=!changing && (clip=="dash" ||
                strike && (!linked || lastTick.Aim.Dot(aim)<.9396926f));
            // The north return already ends in the overhead guard. Re-use
            // that committed bearing rather than flick out, then back in.
            // A new heading, a heavy input, a dodge or an idle breaks the link.
            northFinishFrom=!changing && !catchGuard && !heavy && linked &&
                Face==Look.Up && action=="attack3" && clip=="attack4"
                ?(current!.Tip.GlobalPosition-current.Hand.GlobalPosition).Angle():null;
            if(catchGuard)pass.Depart(current!);
            blendTime=changing || linked || catchGuard ? 0 : StrideBlend(clip);
            if(blendTime>0)current!.Remember();
            action=clip;clipTime=now;sideHeavy=dedicated;
            current!.Player.Play(sideHeavy?SideHeavy:action);
        }
        static double StrideBlend(string clip)=>clip=="hit" ? .04 : clip=="fall" ? .06 : .078;
    }
    public void Sample(double now,double at,V aim,float turn,float brake,float launch,float sideHit,
        double cycle,V drive,float weight,V world,float rate,bool commit)
    {
        var frame=new SamplePoint(now,at,aim,turn,brake,launch,sideHit,cycle,drive,weight,world,rate);
        // At 60 Hz capture the display fraction is usually exactly zero.
        // The authoritative drawing already exists, including which toe is
        // airborne. Do not run that pose a second time against itself.
        if(!commit && !projected && stance.Ready && frame==lastTick)return;
        if(commit)
        {
            source=stance;
            lastTick=frame;
        }
        projected=!commit;
        var landed=Pose(frame,!commit);
        if(commit)stance=landed;
    }
    Stance Pose(SamplePoint frame,bool present=false)
    {
        var (now,at,aim,turn,brake,launch,sideHit,_,_,_,_,_)=frame;
        var pose=current!;
        float fade=trailing==null?1:Mathf.SmoothStep(0,(float)Fade,(float)(now-turnTime));
        if(trailing!=null)
        {
            // The trailing ink contains cloth and wisps only; no second head, boots or weapon.
            trailing.Entity.Modulate=new Color(1,1,1,1-fade);
            if(fade>=1){trailing.Entity.Hide();trailing=null;}
        }
        pose.Dress(fade);
        SampleTime=at;
        ApplyCatch(pose,at,aim);
        var axis=Axis(Face);
        var skew=Mathf.AngleDifference(MathF.Atan2(axis.Z,axis.X),MathF.Atan2(aim.Z,aim.X));
        var hip=Vector2.Zero;
        // Keep one rigid blade rooted in the hand. An oblique swing borrows
        // wrist rotation, not a rotation of the character or a flipped camera.
        if(action.StartsWith("attack",StringComparison.Ordinal))
        {
            hip=sideHeavy?PressHeavy(pose,at):ApplyStrokeWeight(pose,aim);
            pose.Blade.Rotation+=pose.Sign*Math.Clamp(skew,-.786f,.786f);
        }
        var drift=new Vector2(1.8f*turn-1.55f*aim.X*launch+2.4f*aim.X*brake,
                              1.7f*aim.Z*(brake-launch));
        drift.X*=pose.Sign;
        pose.Tie.Position+=drift*1.5f;
        pose.Tail.Position+=drift*.92f;
        pose.Train.Position+=drift*.72f;
        if(action!="hit" && action!="fall" && action!="rise")
            pose.Ribs.Rotation-=.060f*sideHit*pose.Sign;
        var idleA=Reflect(pose.Left.Position,pose.Sign);
        var idleB=Reflect(pose.Right.Position,pose.Sign);
        float mix=1;
        if(blendTime>0)
        {
            mix=Mathf.SmoothStep(0,(float)blendTime,(float)(now-clipTime));
            pose.Mix(mix);
        }
        // A restored physical sample always starts from its original contacts.
        // A render fraction instead starts at the most recent committed pose.
        var next=Weigh(pose,frame,present?stance:source,idleA,idleB,mix,present,hip);
        float angle=action.StartsWith("attack",StringComparison.Ordinal)?Math.Clamp(skew,-.786f,.786f):0;
        pass.Carry(pose,action,now,at,angle-.060f*sideHit,Marks,sideHeavy);
        CarryNorthGuard(pose,at);
        return next;
    }
}
