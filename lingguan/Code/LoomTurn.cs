using Godot;

// Drawing only. Never changes the root, target, travel, contact radius, event
// times, hit direction or chain. The three original skeletons have different
// topology: transfer a few world landmarks rather than interpolating bone IDs.
internal sealed partial class LoomStage
{
    sealed class PivotPass
    {
        const double Sweep=.091;
        public const double DashMark=.082, Raise=.040, LinkedRaise=.052;
        const float Press=.135f, Lead=.19f, Detail=.215f;
        readonly ArmCast sword=new(),free=new();
        readonly Plume plume=new();
        Vector2 lastNape,lastHead,coat,chin;
        float oldAngle,rawAngle,follow,turnLoad,cutArc,visualArc;
        double started,duration,chestTime,first;
        bool fresh,live,marked;
        public bool Steering {get;private set;}

        // A facing swap can change both the shoulder span and which wrist
        // reads in front. Work in viewport coordinates, not mirrored bone
        // rotations. The sampled arm is always two rigid links: no hand,
        // sleeve, grip or blade is scaled to bridge the turn.
        sealed class ArmCast
        {
            Vector2 oldWrist,oldElbow;
            float oldUpper,oldLower,startUpper,startLower,bendUpper,bendLower;

            public void Save(Bone2D socket,Bone2D elbow,Bone2D hand)
            {
                oldWrist=hand.GlobalPosition;
                oldElbow=elbow.GlobalPosition;
                oldUpper=(oldElbow-socket.GlobalPosition).Angle();
                oldLower=(oldWrist-oldElbow).Angle();
            }

            public void Begin(Bone2D socket,Bone2D elbow,Bone2D hand)
            {
                var hinge=elbow.GlobalPosition;
                startUpper=(hinge-socket.GlobalPosition).Angle();
                startLower=(hand.GlobalPosition-hinge).Angle();
                bendUpper=Mathf.AngleDifference(startUpper,oldUpper);
                bendLower=Mathf.AngleDifference(startLower,oldLower);
            }

            public void Carry(Shell view,Bone2D socket,Bone2D elbow,Bone2D hand,float amount)
            {
                if(amount<=1e-7f)return;
                var origin=socket.GlobalPosition;
                var hinge=elbow.GlobalPosition;
                var wrist=hand.GlobalPosition;
                var upper=hinge-origin;
                var lower=wrist-hinge;
                // Fix the winding at entry; reselecting the shortest arc per
                // sample can reverse direction while crossing the high guard.
                float a=(bendUpper-Mathf.AngleDifference(startUpper,upper.Angle()))*amount;
                float b=(bendLower-Mathf.AngleDifference(startLower,lower.Angle()))*amount;
                var nextHinge=origin+upper.Rotated(a);
                var nextHand=nextHinge+lower.Rotated(b);
                var target=wrist.Lerp(oldWrist,amount);
                var error=target-nextHand;
                var fore=hinge.Lerp(oldElbow,amount)-nextHinge;
                // Let the jacket follow but never pass the shoulder through
                // the spine to reach an impossible mirrored hand position.
                var slide=error.Lerp(fore,.24f).LimitLength(19*Math.Min(1f,2.65f*amount));
                var radius=origin-view.Ribs.GlobalPosition;
                var axis=radius.Normalized();
                float along=slide.Dot(axis), length=radius.Length();
                slide+=axis*(Math.Clamp(along,-.72f*length,.25f*length)-along);
                // A damped correction instead of unconstrained two-link IK.
                // A wrist crossing the ribs can't flip the elbow in one tick.
                var goal=target-origin-slide;
                var arm=nextHand-origin;
                float lean=Math.Clamp(arm.Cross(goal)/(arm.LengthSquared()+225),-.52f,.52f)*amount;
                a+=lean;b+=lean;
                var forearm=lower.Rotated(b);
                float curl=forearm.Cross(goal-upper.Rotated(a))/(forearm.LengthSquared()+250);
                b+=Math.Clamp(curl,-.43f,.43f)*amount*amount;
                socket.GlobalPosition=origin+slide;
                socket.Rotation+=a*view.Sign;
                elbow.Rotation+=(b-a)*view.Sign;
            }
        }

        // Transfer each authored lock as one curved, weighted piece, relative
        // to its own knot. Moving just the tips turned a 180-degree reversal
        // into a clipped spike; bending every knot separately could fold
        // neighbouring skin triangles over one another.
        sealed class Plume
        {
            readonly Vector2[] previous=new Vector2[3];
            readonly float[] turn=new float[3],start=new float[3];

            public void Save(Shell prior)
            {
                var basePoint=prior.Nape.GlobalPosition;
                for(int i=0;i<previous.Length;i++)
                    previous[i]=prior.Strands[i].Knots[^1].GlobalPosition-basePoint;
            }

            static float AroundNape(Vector2 v)
            {
                float a=v.Angle();
                // The long way over the forehead reads like a second slash.
                return a<-.5f*Mathf.Pi ? a+Mathf.Tau : a;
            }

            public void Begin(Shell view)
            {
                var pin=view.Nape.GlobalPosition;
                for(int i=0;i<turn.Length;i++)
                {
                    var next=view.Strands[i].Knots[^1].GlobalPosition-pin;
                    start[i]=next.Angle();
                    float arc=AroundNape(previous[i])-AroundNape(next);
                    turn[i]=MathF.Abs(arc)>3.7f ? Mathf.AngleDifference(start[i],previous[i].Angle()) : arc;
                }
            }

            public void Swing(Shell view,double elapsed)
            {
                var pin=view.Nape.GlobalPosition;
                for(int i=0;i<turn.Length;i++)
                {
                    var (knots,drift)=view.Strands[i];
                    if(elapsed>=drift)continue;
                    var now=knots[^1].GlobalPosition-pin;
                    float u=Math.Clamp((float)(elapsed/drift),0,1);
                    float w=(1-u)*(1-u*u*u*u);
                    float angle=w*(turn[i]-Mathf.AngleDifference(start[i],now.Angle()));
                    foreach(var link in knots)
                    {
                        var strand=link.GlobalPosition-pin;
                        link.GlobalPosition=pin+strand.Rotated(angle);
                        link.Rotation+=angle*view.Sign;
                    }
                }
            }
        }

        public void Clear()
        {
            fresh=live=Steering=false;
        }
        public void Depart(Shell old)
        {
            lastNape=old.Neck.GlobalPosition;
            lastHead=old.Head.GlobalPosition;
            sword.Save(old.Shoulder,old.Elbow,old.Hand);
            free.Save(old.FreeShoulder,old.FreeElbow,old.Open);
            plume.Save(old);
            oldAngle=(old.Tip.GlobalPosition-old.Hand.GlobalPosition).Angle();
            fresh=live=true;
        }

        public void Carry(Shell e,string clip,double now,double at,float skew,CutMark[] marks,bool heavySide=false)
        {
            Steering=false;
            if(!live || !fresh && now-started>=.097 && (!marked || at-first>=duration))return;
            int slot=clip=="dash"?0:clip.StartsWith("attack",StringComparison.Ordinal)?clip[^1]-'0':-1;
            int bearing=slot==4 && at>.00001 ? 5 : slot;
            if(fresh)
            {
                marked=slot>=0;
                started=now;
                first=at;
                duration=slot switch
                {
                    <0=>Sweep,
                    0=>DashMark-at,
                    _=>marks[slot-1].Contact-at
                };
                chestTime=Math.Min(duration,Fade);
                // A direct line to the last blow's low contact would flatten
                // the entire high guard into a thrust. Hand the blade back at
                // the overhead bearing, earlier than contact. A queued blow
                // can already be a few ms in, so use its second high bearing.
                if(slot==4)duration=Math.Min(duration,(heavySide?.044:bearing==5?LinkedRaise:Raise)-at);
                // Two canvas texels per reference pixel. A short independent
                // neck catch avoids two faces and leaves the pelvis planted.
                coat=(lastNape-e.Neck.GlobalPosition).LimitLength(24);
                chin=(lastHead-e.Head.GlobalPosition-coat).LimitLength(12);
            }
            var age=marked?at-first:now-started;
            if(age<chestTime-1e-7)
            {
                float t=Math.Clamp((float)(age/chestTime),0,1);
                float w=(1-t)*(1-.18f*t);
                e.Ribs.GlobalPosition+=coat*w;
                e.Neck.GlobalPosition+=chin*w;
            }
            if(fresh)
            {
                sword.Begin(e.Shoulder,e.Elbow,e.Hand);
                free.Begin(e.FreeShoulder,e.FreeElbow,e.Open);
                rawAngle=(e.Tip.GlobalPosition-e.Hand.GlobalPosition).Angle();
                float correction=Mathf.AngleDifference(rawAngle,oldAngle);
                follow=Math.Clamp(correction,-2.879793f,2.879793f);
                float route=MathF.Abs(correction);
                if(marked)
                {
                    float goal=(heavySide
                        ? (e.Sign>0?Mathf.DegToRad(117):Mathf.DegToRad(63))
                        : e.Compass[bearing])+skew;
                    cutArc=Mathf.AngleDifference(rawAngle,goal);
                    visualArc=Mathf.AngleDifference(oldAngle,goal);
                    // A borrowed high guard may already point almost the
                    // same way, yet the next contact can be half a turn away.
                    // In that case taking the new clip's local curl in full
                    // briefly turns the wrist back against its transfer.
                    if(slot is 2 or 3)route=Math.Max(route,MathF.Abs(visualArc));
                }
                turnLoad=Math.Clamp((route-.314159f)/2.094395f,0,1);
                plume.Begin(e);
                fresh=false;
            }
            // The hair trails the head, the longer red silk trails the hair.
            // This clock is independent of the sword bearing and contact.
            if(now-started<.097)plume.Swing(e,now-started);
            // Strict upper bound on the anatomical correction. A buffered
            // stroke may enter a few ms into its section; use the time actually
            // left before the shared contact mark, never a fixed count of frames.
            bool bearingReached=age>=duration-1e-7;
            if(bearingReached && age>=chestTime-1e-7)return;
            // The last stroke reaches its high bearing before the torso
            // finishes turning. Keep the upper arms moving into that bearing
            // without carrying the tip past the authored moment of contact.
            float body=1-Math.Clamp((float)(age/chestTime),0,1);
            free.Carry(e,e.FreeShoulder,e.FreeElbow,e.Open,.94f*body);
            Steering=true;
            float progress=Math.Clamp((float)(age/duration),0,1);
            float left=1-progress;
            float amount=marked?(1-Press)*body:left;
            float current=(e.Tip.GlobalPosition-e.Hand.GlobalPosition).Angle();
            float desired=bearingReached?current:current+left*follow;
            if(marked && !bearingReached)
            {
                float detail=Math.Clamp(Mathf.AngleDifference(rawAngle+cutArc*progress,current),-.68f,.68f);
                float attackLead=slot==4 ? .25f : Lead;
                desired=oldAngle+visualArc*(1-left*(1-attackLead))+detail*(1-turnLoad*(1-Detail));
            }
            sword.Carry(e,e.Shoulder,e.Elbow,e.Hand,amount);
            float after=(e.Tip.GlobalPosition-e.Hand.GlobalPosition).Angle();
            e.Blade.Rotation+=e.Sign*Mathf.AngleDifference(after,desired);
        }
    }
}
