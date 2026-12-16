using Godot;
using V=Godot.Vector3;

// Two boots span three independently drawn skeletons. The pins are at world
// positions projected onto the paving (one unit = one native portrait pixel).
// This layer is presentational: it can move cloth and bones, never the actor.
internal sealed partial class LoomStage
{
    const float Paving=720f/14f, Depth=.8829476f;
    readonly record struct BootPlace(Vector2 Ground,float Phase,float Air,bool Released=false,
        Vector2 Velocity=default,float Transit=0)
    {
        // Only the shadow reads this envelope. A planted boot stays black.
        // Air still owns all stance, clearance and support decisions.
        public float ContactLift=>Air==0?0:Math.Max(Air,Transit);
    }
    readonly record struct Halt(double Start,Vector2 A,Vector2 B,bool HoldA,bool Reverse);
    readonly record struct Stance(bool Ready,double At,Vector2 Floor,BootPlace A,BootPlace B,
        float Span,Halt Landing,Look Heading,bool Calm,Pressed Load,V Panels);
    Stance stance,source;
    // A diagnostic reads the actual three deformed tips; it cannot write a pose.
    public (Vector2 Back,Vector2 Front,Vector2 Trail) NorthHem=>
        Face==Look.Up ? current!.Robe.Tips : default;

    // A first stride starts with the shoe already on the paving. Count the
    // remaining distance to toe-off instead of teleporting it to the geometric
    // start of a full-speed stride. Both cues retain their .265 s separation.
    public double LaunchPhase(V direction)
    {
        if(!stance.Ready || action!="idle")return 0;
        var offset=stance.A.Ground-stance.Floor;
        float progress=offset.X*direction.X+offset.Y*direction.Z/Depth;
        return Math.Clamp(.06-progress/(6.5*Paving),.018,.095);
    }
    static Vector2 Plane(V world)=>new(world.X*Paving,world.Z*(Paving*Depth));
    static Vector2 Reflect(Vector2 p,int sign)=>new(p.X*sign,p.Y);

    // Commit the open side once at the start of braking. Re-evaluating the
    // side on the frame the heading flips makes both shoes cross under the hem.
    static float Brace(in Stance old,Vector2 floor,V drive,float pace,float pressure)
    {
        if(pressure<=.0001f || !old.Ready)return 0;
        if(old.Span!=0)return old.Span;
        bool first=old.A.Air<=old.B.Air;
        var anchor=first?old.A:old.B;
        float finalX=anchor.Ground.X-floor.X-drive.X*20*pace*pace;
        float side=anchor.Air<.18f && Math.Abs(finalX)>2?
            (first?finalX:-finalX):old.A.Ground.X-old.B.Ground.X;
        return (side>=0?1:-1)*(Math.Abs(drive.X)>.56f?16f:12f);
    }

    static BootPlace Carry(BootPlace old,Vector2 floor,Vector2 destination,float phase,
        float dt,float span,bool near,float pressure)
    {
        // Once the body passes the useful extent of the support, release the
        // heel visibly. A late 180 degree reversal must not stretch a leg to
        // hold a footprint that is now behind the other shoulder.
        var local=old.Ground-floor;
        bool same=phase<=.12f && old.Phase<=.12f && phase>=old.Phase;
        if(same && old.Air<.0001f && local.LengthSquared()<=26*26 && local.Y<=20)
            return new(old.Ground,phase,0);
        if(span!=0)
            destination=destination.Lerp(near?new Vector2(span,4.5f):new Vector2(-span,-2.5f),pressure);
        float air=phase<=.12f?0:MathF.Sin((phase-.12f)*Mathf.Pi/.41f);
        bool early=same || old.Released && phase>.12f && phase<.265f;
        if(early)
        {
            air=Math.Max(air,.38f);
            destination.Y-=5*(1-Mathf.SmoothStep(.12f,.265f,phase));
        }
        air*=1-.86f*pressure;
        // A tick that straddles a contact only has part of its time in
        // flight. Round neither end of the authored support to a whole frame.
        if(old.Phase is >=0 and <=.12f && phase>.12f && old.Air==0)
            dt=Math.Min(phase-.12f,dt*(phase-.12f)/(phase-old.Phase));
        // At near-zero speed virtually no stride distance is left. Do not
        // spend a whole render interval catching an almost stationary toe.
        if(old.Phase>.12f && phase<.12f)
            dt=Math.Min((float)Period-old.Phase,dt*UntilTouch(old.Phase,phase));
        float speed=Math.Min(668,285+24*local.DistanceTo(destination));
        var at=old.Ground.MoveToward(floor+destination,dt*speed*(old.Phase<0?.61f:1));
        return new(at,phase,air,early);
    }

    static float UntilTouch(float old,float phase)
    {
        float remaining=Math.Max(0,(float)Period-old);
        return remaining/Math.Max(1e-7f,remaining+phase);
    }

    static BootPlace SetDown(BootPlace prior,BootPlace here,float dt,bool preview)
    {
        // Reversing the rig cannot instantly reverse a flying boot. Respect
        // the previous impulse, but never carry it through a true footfall.
        if(prior.Phase<0 || dt<=1e-6f)return here;
        var velocity=prior.Air<.0001f?Vector2.Zero:prior.Velocity;
        if(prior.Phase>.12f && here.Phase<=.12f)
        {
            velocity*=UntilTouch(prior.Phase,here.Phase);
            if(preview && here.Air==0)
            {
                // Retain the last small bit of toe clearance until physics
                // owns the landing. This never fires a sound or a contact.
                float skim=prior.Air*MathF.Sqrt(Math.Max(0,1-dt*60));
                here=here with { Air=skim,Ground=here.Ground+Vector2.Up*(3.8f*skim) };
            }
        }
        var step=velocity.LimitLength(342)*dt;
        step=step.MoveToward(here.Ground-prior.Ground,361*dt);
        return here with { Ground=prior.Ground+step, Velocity=step/dt };
    }

    static BootPlace Clearance(BootPlace loose,BootPlace firm,Vector2 old,Vector2 other,float dt)
    {
        // A soft passing arc, on the lifted leg only. A near-perfect overlap
        // uses the previous side instead of picking a random normal.
        var gap=loose.Ground-firm.Ground;
        if(gap.LengthSquared()>=100 || loose.Air<.055f)return loose;
        var previous=old-other;
        if(gap.LengthSquared()<.0025f)gap=previous;
        if(gap.Dot(previous)<0)
            gap=new Vector2(-previous.Y,previous.X)*(previous.Cross(gap)>=0?1:-1);
        return loose with { Ground=old.MoveToward(firm.Ground+gap.Normalized()*10,dt*705) };
    }

    static BootPlace Settle(Vector2 ground,Vector2 start,Vector2 idle,double age,bool support,bool reverse)
    {
        // Keep whichever foot actually caught her weight ahead of the other.
        // Only the resting offset changes, not the boot artwork or the hand.
        if(reverse)idle.X=-idle.X;
        float k=Mathf.SmoothStep(0,.103f,(float)age-(support?.048f:0));
        float lift=Mathf.SmoothStep(.05f,3,start.DistanceTo(idle));
        return new(ground+start.Lerp(idle,k),-1,k>=1?0:MathF.Sin(k*Mathf.Pi)*.46f*lift);
    }

    // A travelling stroke uses the running stride between blows, not instead of
    // the planted foot authored into each action. Positions here are still
    // projected paving coordinates, never a second source of actor motion.
    readonly record struct Pressed(bool Active,double Began,int Leg,Vector2 Mark);
    public int LoadFoot {get;private set;}

    static Vector2 LoadedBoot(Vector2 local)
    {
        // A diagonal step has less screen height than width. Limit in the
        // ellipse, not independently on each axis (which jerks at corners).
        var aspect=new Vector2(1,1.31f);
        return (local*aspect).LimitLength(28.4f)/aspect;
    }

    static float Extension(Vector2 p)=>new Vector2(.92f*p.X,1.24f*p.Y).Length();

    // Preserve airborne momentum at a change of target. Both the last
    // projected draw and the next physical step start in the same disk.
    const float Continuation=324, Redirect=370;
    static Vector2 TravelCenter(BootPlace old,float dt)
    {
        return old.Ground+old.Velocity.LimitLength(Continuation)*dt;
    }

    static void PassToe(ref BootPlace loose,BootPlace fixedFoot,BootPlace prior,
        Vector2 target,float dt)
    {
        const float gap=8.2f;
        float between=loose.Ground.DistanceSquaredTo(fixedFoot.Ground);
        float passing=.24f*(1-Mathf.SmoothStep(gap,11.4f,MathF.Sqrt(between)));
        loose=loose with { Transit=Math.Max(loose.Transit,passing) };
        if(dt<=.000001f || between>=gap*gap)return;
        // Directly pushing a crossing toe away jumps the knee on a reversal.
        // Step around the support instead, using the nearest reachable point
        // on the circle. The bearing foot never participates in the correction.
        var radius=TravelCenter(prior,dt)-fixedFoot.Ground;
        float angle=(target-fixedFoot.Ground).Angle();
        float reach=radius.Length(),step=Redirect*dt;
        float arc=Math.Min(reach+step,gap);
        if(reach>.001f && arc+reach>step)
        {
            float cos=(arc*arc+reach*reach-step*step)/(2*arc*reach);
            float extent=MathF.Acos(Math.Clamp(cos,-1,1));
            float origin=radius.Angle();
            angle=origin+Math.Clamp(Mathf.AngleDifference(origin,angle),-extent,extent);
        }
        var at=fixedFoot.Ground+new Vector2(MathF.Cos(angle),MathF.Sin(angle))*arc;
        loose=loose with { Ground=at,Air=Math.Max(.24f,loose.Air),Velocity=(at-prior.Ground)/dt };
    }

    Pressed SetWeight(Shell pose,SamplePoint frame,in Stance old,Vector2 root,
        Vector2 slip,bool preview,out BootPlace left,out BootPlace right)
    {
        int rank=action[^1]-'0';
        var rhythm=Marks[rank-1];
        float mark=(float)rhythm.Contact;
        float age=(float)frame.At;
        float span=rank==4 ? .079f : .051f;
        float end=mark+span;
        float full=rank==4 ? .31f : (float)rhythm.Length-.027f;
        float blend=Mathf.SmoothStep(end-.014f,full,age)*frame.Weight;
        float lift=MathF.Sin(Mathf.Pi*Math.Clamp((age-mark)/(span+.054f),0,1))*
            Math.Min(frame.Rate*2.45f,1)*frame.Weight;
        float leave=Mathf.SmoothStep(end,end+.060f,age);
        float dt=(float)Math.Max(0,frame.Now-old.At);
        var paving=preview?root+Plane(frame.Drive)*(frame.Rate*6.5f*dt):root;
        var held=old.Load.Active && old.Load.Began==clipTime
            ?old.Load:new Pressed(true,clipTime,0,Vector2.Zero);
        // A forced displacement can dislodge a foot, but cannot invent
        // a second landing. Never stretch a leg to fight knockback.
        if(held.Leg>0 && held.Mark.DistanceSquaredTo(root)>34*34)
            held=held with { Leg=-1 };

        BootPlace Approach(Leg leg,BootPlace prior,int index,out Vector2 target)
        {
            var candidate=leg.Target(frame.Cycle,slip,blend,out float phase);
            target=paving+LoadedBoot(Reflect(candidate,pose.Sign));
            float air=phase<=.12f?0:MathF.Sin((phase-.12f)*Mathf.Pi/.41f)*blend;
            if(held.Leg==index && leave<1)
            {
                target=held.Mark.Lerp(target,leave);
                if(age>end)
                {
                    target=paving+LoadedBoot(target-paving);
                    air=Math.Max(air,MathF.Sin(Mathf.Pi*leave)*.31f*frame.Weight);
                }
            }
            else if(held.Leg>0 && held.Leg!=index)
            {
                target.Y-=lift*4.7f;
                air=Math.Max(air,lift*.56f);
            }
            else if(age<mark)
                air=Math.Max(air,Math.Min(.45f,prior.Ground.DistanceTo(target)*.03f)*
                    (1-Mathf.SmoothStep(mark-.03f,mark,age)));
            var at=TravelCenter(prior,dt).MoveToward(target,Redirect*dt);
            // Preserve the original threshold for choosing the bearing leg.
            // The ink itself must not flick from .01 to .31 at that threshold.
            float transit=frame.Rate>.0001f && age>end?
                Math.Min(.31f,prior.Ground.DistanceTo(at)*.08f)*
                    (1-Mathf.SmoothStep(.63f,1,blend)):0;
            if(air<.01f)air=Math.Max(air,transit);
            var velocity=dt>.000001f?(at-prior.Ground)/dt:Vector2.Zero;
            return new(at,-1,Math.Max(0,air),false,velocity,transit);
        }
        left=Approach(pose.Front,old.A,1,out var leftTarget);
        right=Approach(pose.Rear,old.B,2,out var rightTarget);
        int front=Face is Look.Left or Look.Right?1:2;
        if(!preview && held.Leg==0 && frame.At+1e-7>=rhythm.Contact && age<end)
        {
            // A backward step may already have the forward boot at
            // the limit of its reach. In that case brace on the carrying leg.
            var after=root+Plane(frame.Drive)*(Math.Min(frame.Rate,.53f)*6.5f*span);
            float a=Extension(left.Ground-after),b=Extension(right.Ground-after);
            if((front==1?a:b)>27)front=a<b?1:2;
            held=new(true,clipTime,front,front==1?left.Ground:right.Ground);
        }
        LoadFoot=age<=end && held.Leg>0?held.Leg:0;
        if(LoadFoot==1)left=new(held.Mark,-1,0);
        if(LoadFoot==2)right=new(held.Mark,-1,0);
        int keep=age>end?(left.Air<right.Air?1:2):LoadFoot==0?front:LoadFoot;
        if(keep==1)PassToe(ref right,left,old.B,rightTarget,dt);
        else PassToe(ref left,right,old.A,leftTarget,dt);
        return held;
    }

    sealed class Skirts
    {
        readonly Bone2D seat,reed,belt;
        readonly Bone2D[] wrap=new Bone2D[4];
        readonly Bone2D[] folds;
        readonly float side;
        readonly bool parting;
        public Skirts(Node2D owner,Look face)
        {
            seat=owner.GetNode<Bone2D>("%Seat");
            reed=seat.GetNode<Bone2D>("Reed");
            belt=seat.GetNode<Bone2D>("Belt");
            for(int i=0;i<wrap.Length;i++)wrap[i]=reed.GetNode<Bone2D>("Wrap"+i);
            side=face==Look.Up?1:-1;
            parting=face is Look.Down or Look.Up;
            var list=new List<Bone2D>(15);
            foreach(var name in new[]{"SkirtBack","SkirtFront","Train"})
                for(int i=0;i<=4;i++)list.Add(seat.GetNode<Bone2D>(name+i));
            folds=list.ToArray();
        }
        static readonly float[] Curl=[.12159f,.34869f,.64582f,1];
        public (Vector2 Back,Vector2 Front,Vector2 Trail) Tips=>
            (folds[4].GlobalPosition,folds[9].GlobalPosition,folds[14].GlobalPosition);

        // Wrap0..3 are siblings of the ribs in the actual scene, not
        // their descendants. Bind the upper fold to the turning clavicle,
        // the lower to the rear hip. Let the three panels swing from the
        // moving belt rather than shearing individual outer vertices.
        public void Counterturn(Vector2 hip,Vector2 chest,float roll,float curl)
        {
            seat.Position+=hip;
            belt.Rotation-=roll*.44f;
            for(int i=0;i<wrap.Length;i++)
            {
                float blend=1-i/3f;
                wrap[i].Position+=(chest-hip)*blend;
                wrap[i].Rotation+=roll*Mathf.Lerp(-.44f,1,blend);
            }
            for(int k=0;k<3;k++)
            {
                var pivot=folds[k*5].Position;
                float bend=curl*(k==2?1.71f:k==0?1.23f:.72f);
                for(int i=0;i<5;i++)
                {
                    var joint=folds[5*k+i];
                    joint.Position=pivot+(joint.Position-pivot).Rotated(bend);
                    joint.Rotation+=bend;
                }
            }
        }

        // Projected soles, not a free-running sine. A rising knee lifts its
        // own panel immediately. Cloth settles over 56ms while the foot
        // leaves; the next press can reverse this without delaying the shoe.
        public V PartNorth(Vector2 a,Vector2 b,V prior,float elapsed,float mix)
        {
            float l=Mathf.SmoothStep(-1,14,-a.Y),r=Mathf.SmoothStep(-1,14,-b.Y);
            static float Side(float x)=>Mathf.SmoothStep(-3,9,x);
            static float Centre(float x)=>1-Mathf.SmoothStep(9,24,Math.Abs(x));
            float left=Math.Max(l*Side(-a.X),r*Side(-b.X));
            float right=Math.Max(l*Side(a.X),r*Side(b.X));
            float trail=r*Centre(b.X)-l*Centre(a.X);
            float hang=MathF.Exp(-Math.Max(0,elapsed)/.056f);
            float Tip(float last,float aim)=>Math.Abs(aim)<Math.Abs(last) && last*aim>=0
                ? aim+(last-aim)*hang : aim;
            var caps=new V(Tip(prior.X,.39f*left),Tip(prior.Y,-.49f*right),Tip(prior.Z,.52f*trail));

            // All five knots rotate about knot zero together. Moving only
            // knots 1..4 shears weighted triangles at the waist. When the
            // fore-panel bunches, guide its tangents back onto its chord.
            void Swing(int start,float lift)
            {
                Vector2 hinge=folds[start].Position,chord=folds[start+4].Position-hinge;
                float axis=chord.Angle()-Mathf.Pi*.5f;
                float tension=1-Mathf.SmoothStep(15,23,chord.Length());
                float soften=(start==0 ? .095f : start==5 ? .12f+.77f*tension : 0)*mix;
                float angle=lift*mix;
                for(int i=0;i<5;i++)
                {
                    Bone2D knot=folds[start+i];
                    float direction=knot.Rotation;
                    knot.Position=hinge+(knot.Position-hinge).Rotated(angle);
                    knot.Rotation=direction+Mathf.AngleDifference(direction,axis)*soften+angle;
                }
            }
            Swing(0,caps.X);Swing(5,caps.Y);Swing(10,caps.Z);
            return caps;
        }

        public Vector2 Lower(Vector2 left,Vector2 right,float x,float z,float push,float pressure,float mix)
        {
            // Counter-lean the chest; don't translate the boots with the seat.
            var roll=new Vector2(x*(push*2-pressure*3.6f),
                pressure*(3.8f+2.2f*Math.Abs(x))+push*1.6f+z*(1.1f*push-.75f*pressure))*mix;
            seat.Position+=roll;
            reed.Position+=new Vector2(-x*2.15f*pressure*mix,0);
            if(!parting)return roll;
            void Panel(int start,float outward,float lift)
            {
                for(int i=0;i<4;i++)
                {
                    float dy=lift*Curl[i]*mix;
                    folds[start+i].Position+=new Vector2(outward*.4f*dy,-dy);
                }
            }
            Panel(1,-side,Mathf.SmoothStep(1,15,-left.Y)*5.6f+pressure*3.8f);
            Panel(6,side,Mathf.SmoothStep(1,15,-right.Y)*5.6f+pressure*3.8f);
            Panel(11,.18f*side,pressure*5.5f+Mathf.SmoothStep(4,23,Math.Abs(left.Y-right.Y))*4);
            return roll;
        }
    }

    Stance Weigh(Shell pose,in SamplePoint frame,in Stance old,Vector2 idleA,Vector2 idleB,float mix,bool preview,Vector2 hip)
    {
        bool running=action=="run",resting=action=="idle";
        bool strike=action.StartsWith("attack",StringComparison.Ordinal);
        bool movingCut=strike && (frame.Weight>.0001f || old.Ready &&
            (old.Load.Active || old.Heading!=Face || old.Landing.Reverse || old.A.Phase>=0));
        bool active=running || movingCut;
        var root=Plane(frame.World);
        var load=default(Pressed);
        LoadFoot=0;
        var a=Reflect(pose.Left.Position,pose.Sign);
        var b=Reflect(pose.Right.Position,pose.Sign);
        var contactA=new BootPlace(root+a,-1,0);
        var contactB=new BootPlace(root+b,-1,0);
        var landing=new Halt(-1,default,default,false,false);
        bool fit=active;
        float pressure=Mathf.SmoothStep(.13f,.86f,frame.Brake);
        float spread=0;
        if(active)
        {
            var axis=Axis(Face);
            var slip=Reflect(new Vector2(axis.X-frame.Drive.X,(axis.Z-frame.Drive.Z)*Depth),pose.Sign);
            if(movingCut && old.Ready && old.Floor.DistanceSquaredTo(root)<225)
            {
                load=SetWeight(pose,frame,old,root,slip,preview,out contactA,out contactB);
            }
            else
            {
                float bias=running?1:frame.Weight;
                a=Reflect(pose.Front.Target(frame.Cycle,slip,bias,out float ta),pose.Sign);
                b=Reflect(pose.Rear.Target(frame.Cycle,slip,bias,out float tb),pose.Sign);
                if(running && old.Ready && old.Floor.DistanceSquaredTo(root)<225)
                {
                    float dt=(float)Math.Max(0,frame.Now-old.At);
                    // Physics interpolation is off in this project. The root is
                    // unchanged between ticks; apply only the airborne foot's
                    // visual follow-through in the last measured direction.
                    var paving=preview?root+Plane(frame.Drive)*(frame.Rate*6.5f*dt):root;
                    spread=Brace(old,root,frame.Drive,frame.Rate,pressure);
                    contactA=Carry(old.A,paving,a,ta,dt,spread,true,pressure);
                    contactB=Carry(old.B,paving,b,tb,dt,spread,false,pressure);
                    if(contactA.Air>contactB.Air)
                        contactA=Clearance(contactA,contactB,old.A.Ground,old.B.Ground,dt);
                    else contactB=Clearance(contactB,contactA,old.B.Ground,old.A.Ground,dt);
                    contactA=SetDown(old.A,contactA,dt,preview);
                    contactB=SetDown(old.B,contactB,dt,preview);
                }
                else
                {
                    // Keep the exact authored load and timing through every cut.
                    static float Air(float t,float amount)=>t<.12f?0:MathF.Sin((t-.12f)*Mathf.Pi/.41f)*amount;
                    contactA=new(root+a,running?ta:-1,Air(ta,bias));
                    contactB=new(root+b,running?tb:-1,Air(tb,bias));
                }
            }
        }
        else if(resting && old.Ready)
        {
            landing=old.Landing;
            if(old.A.Phase>=0 || old.Load.Active || old.Calm && old.Heading!=Face)
            {
                float width=old.A.Ground.X-old.B.Ground.X;
                bool reverse=(Face is Look.Left or Look.Right) && Math.Abs(width)>7 && width*(idleA.X-idleB.X)<0;
                bool support=old.Load.Active?old.Load.Leg==1:old.A.Phase<.265f;
                landing=new(frame.Now,old.A.Ground-root,old.B.Ground-root,support,reverse);
            }
            if(landing.Start>=0 && (frame.Now-landing.Start<.153 || landing.Reverse))
            {
                double elapsed=frame.Now-landing.Start;
                fit=true;
                contactA=Settle(root,landing.A,idleA,elapsed,landing.HoldA,landing.Reverse);
                contactB=Settle(root,landing.B,idleB,elapsed,!landing.HoldA,landing.Reverse);
            }
            else landing=new(-1,default,default,false,false);
        }
        a=contactA.Ground-root;b=contactB.Ground-root;
        Vector2 roll=hip;
        if(running || resting && (fit || pressure>0))
            roll=pose.Robe.Lower(a,b,frame.Aim.X*pose.Sign,frame.Aim.Z,
                running?Mathf.SmoothStep(.17f,.95f,frame.Launch):0,pressure,mix);
        if(fit || hip!=Vector2.Zero)
        {
            pose.Front.Fit(Reflect(a,pose.Sign),roll,running || resting || movingCut);
            pose.Rear.Fit(Reflect(b,pose.Sign),roll,running || resting || movingCut);
        }
        V panels=default;
        if(Face==Look.Up && (running || resting || strike))
        {
            V prior=old.Ready && old.Heading==Face?old.Panels:default;
            panels=pose.Robe.PartNorth(pose.Left.Position,pose.Right.Position,prior,
                (float)(frame.Now-old.At),mix);
        }
        Lift=new Vector2(contactB.ContactLift,contactA.ContactLift);
        if(preview && movingCut && old.Load.Active && old.Load.Began==clipTime)
        {
            // A partial drawing starts from the current two shadows, not
            // from a second independent footfall at the same instant. The
            // projected ground points, solved knees and held foot are final.
            float q=Math.Clamp((float)((frame.Now-old.At)*Engine.PhysicsTicksPerSecond),0,1);
            var start=new Vector2(old.B.ContactLift,old.A.ContactLift);
            Lift=start.Lerp(Lift,q);
        }
        return new(true,frame.Now,root,contactA,contactB,spread,landing,Face,resting || strike,load,panels);
    }
}
