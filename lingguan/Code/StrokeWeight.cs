using Godot;
using V=Godot.Vector3;

// The authored clips have a live grip/foot path but constant rotations on
// the chest and shoulder sockets. The extra weight follows their own clock;
// it cannot change facing, root movement, input buffers or hit resolution.
internal readonly record struct StrokeWeight(float Roll,float Sink,float Reach,float Curl)
{
    public static StrokeWeight At(int rank,double age,CutMark mark)
    {
        if(age<=0 || age>=mark.Length)return default;
        static float Ease(double a,double b,double t)
        {
            float x=(float)Math.Clamp((t-a)/(b-a),0,1);
            return x*x*(3-2*x);
        }
        double h=mark.Contact,end=mark.Length;
        double apex=mark.Draw+(rank==4?.023:.011);
        double settle=rank==4?.044:.026;
        float load=Ease(0,apex,age)*(1-Ease(apex,h,age));
        float turn=Ease(apex,h,age)*(1-Ease(h+settle,end,age));
        float body=Ease(apex,h+settle,age)*(1-Ease(h+settle,end,age));
        float silk=Ease(apex+.031,h+.035,age)*(1-Ease(h+settle+.036,end,age));
        // Strike one opens across the front shoulder. Two rises out of
        // that guard. Three folds back across the waist, then four lifts
        // the body in anticipation before committing its weight down.
        var (roll,level,drive)=rank switch
        {
            1=>(-.252f, 2.55f, 5.65f),
            2=>( .191f,-4.50f, 2.01f),
            3=>( .244f, 2.15f,-3.86f),
            4=>(-.270f, 5.67f, 4.83f),
            _=>throw new ArgumentOutOfRangeException(nameof(rank))
        };
        return new(roll*(turn-.71f*load),level*(body-.69f*load),
            drive*(turn-.66f*load),roll*(silk-.52f*turn));
    }
}

internal sealed partial class LoomStage
{
    public float ChestTurn=>current!.Ribs.Rotation;
    public float FreeHandGap=>current!.Head.GlobalPosition.DistanceTo(OpenHand)*.5f;

    void CarryNorthGuard(Shell pose,double at)
    {
        if(northFinishFrom is not { } bearing)return;
        var mark=Marks[3];
        float borrow=1-Mathf.SmoothStep((float)mark.Draw+.010f,(float)mark.Contact*.89f,(float)at);
        if(borrow<=0)return;
        var authored=(pose.Tip.GlobalPosition-pose.Hand.GlobalPosition).Angle();
        // Same grip, no shortening. The authored contact and follow-through
        // own the blade again before the first paid frame.
        pose.Blade.Rotation+=pose.Sign*Mathf.AngleDifference(authored,bearing)*borrow;
    }

    Vector2 ApplyStrokeWeight(Shell pose,V aim)
    {
        int rank=action[^1]-'0';
        var mark=Marks[rank-1];
        var w=StrokeWeight.At(rank,ArmAge,mark);
        float sign=Face==Look.Up?-1:1;
        bool side=Face is Look.Left or Look.Right;
        Vector2 Lead(StrokeWeight s)=>new(side?-s.Reach:sign*s.Roll*(rank==4?9:17),
            s.Sink+.24f*aim.Z*s.Reach);
        var chest=Lead(w);
        var hip=new Vector2(-chest.X*(rank==4?.40f:.55f),chest.Y*.67f);
        float roll=sign*w.Roll;
        if(HoldsNorthGuard)
        {
            // Load the near boot with the hips first, while the chest and
            // sleeves remain over the high grip. This changes the stance,
            // not either toe pin; both offsets clear before contact.
            float u=(float)(SampleTime/mark.Contact);
            float plant=Mathf.SmoothStep(.055f,.49f,u)*(1-Mathf.SmoothStep(.55f,.94f,u));
            float shoulder=Mathf.SmoothStep(.16f,.56f,u)*(1-Mathf.SmoothStep(.63f,.94f,u));
            hip+=new Vector2(-4.4f,5.8f)*plant;
            chest+=new Vector2(-2.3f,1.35f)*shoulder;
            roll-=.073f*shoulder;
        }
        var socket=pose.Shoulder.GlobalPosition;
        pose.Robe.Counterturn(hip,chest,roll,sign*w.Curl);
        pose.Ribs.Position+=chest-hip;
        pose.Ribs.Rotation+=roll;
        // Pin the authored sword arm, including during oblique guard swaps.
        // The physical blade, trail and visual contact share a single grip.
        pose.Shoulder.GlobalPosition=socket;
        pose.Shoulder.Rotation-=roll;
        pose.Neck.Rotation-=roll*.63f;
        pose.FreeShoulder.Rotation-=roll*.49f;
        if(side && rank==3)
        {
            // Fold the open sleeve down the outside of the ribs. The old
            // backhand put the fingers over the cheek in both side views.
            float h=(float)mark.Contact,t=(float)ArmAge;
            float fold=Mathf.SmoothStep(0,h*.77f,t)*(1-Mathf.SmoothStep(h+.002f,h+.087f,t));
            pose.FreeShoulder.Rotation+=.18f*fold;
            pose.FreeElbow.Rotation-=1.65f*fold;
        }

        // Body drives the knot. Each lock follows with 2-3 frames of lag
        // sampled in seconds, so a render-only sample has no carried state.
        foreach(var (strand,drift) in pose.Strands)
        {
            var prior=StrokeWeight.At(rank,ArmAge-drift*.47,mark);
            var pull=(Lead(prior)-chest)*.72f;
            float angle=(prior.Roll-w.Roll)*.51f-w.Curl*.58f;
            for(int i=1;i<strand.Length;i++)
            {
                float u=(float)i/(strand.Length-1);
                float bend=angle*u;
                strand[i].Position=strand[i].Position.Rotated(bend)+pull*u;
                strand[i].Rotation+=bend;
            }
        }
        return hip;
    }
}
