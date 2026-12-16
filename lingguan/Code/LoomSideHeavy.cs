using Godot;

internal sealed partial class LoomStage
{
    const string SideHeavy="cutHeavySide";
    bool sideHeavy;
    static readonly double[] HeavyTimes=[0,.022,.043,.067,.100,.142,.193,.267,.382,.570];
    static readonly double[] Tendons=[0,.043,.100,.142,.193,.382,.570];

    // Side-facing original rig. The atlas and bind pose are project-owned.
    // Guard continuity at entry/exit; a low waist-level chamber rather than
    // J4's overhead raise. Keep the authored sole targets exactly as on the
    // original tempo, because the ground system owns both landed contacts.
    static Animation CutHeavySide(Animation source)
    {
        var a=(Animation)source.Duplicate(true);
        a.ResourceName=SideHeavy;
        for(int i=0;i<a.GetTrackCount();i++)
        {
            if(a.TrackGetType(i)!=Animation.TrackType.Value)continue;
            string path=a.TrackGetPath(i).ToString();
            var count=a.TrackGetKeyCount(i);
            if(count<2 || path.Contains("/Sole") || path.Contains("/Knee"))continue;
            var rest=a.TrackGetKeyValue(i,count-1);
            for(int k=count-1;k>=0;k--)a.TrackRemoveKey(i,k);
            a.TrackInsertKey(i,0,rest);
        }
        const string Hips="Rig/Root/Seat",Reed=Hips+"/Reed",Ribs=Reed+"/Ribs";
        const string Shoulder=Ribs+"/ShoulderR",Elbow=Shoulder+"/ElbowR",Grip=Elbow+"/Grip";
        const string Spare=Ribs+"/ShoulderL",SpareElbow=Spare+"/ElbowL";
        void Turn(string path,params float[] degrees)=>PoseLattice.Turns(a,path,HeavyTimes,degrees);
        void Place(string path,params Vector2[] points)=>PoseLattice.Points(a,path,HeavyTimes,points);
        Place(Hips,new(1,-31),new(-3,-27),new(-7,-22),new(-12,-21),new(-17,-24),
            new(-16,-23),new(-11,-23),new(-7,-25),new(-3,-29),new(1,-31));
        Place(Ribs,new(-2.28f,-12.54f),new(-1,-12),new(-4,-11),new(-7,-11),
            new(-9,-12),new(-8,-11),new(-7,-11),new(-4,-11),new(-3,-12),new(-2.28f,-12.54f));
        var chest=new float[]{0,-7,-14,-22,-29,-25,-19,-10,-5,0};
        var upper=new float[]{0,-8,-12,13,39,44,31,17,5,0};
        var elbow=new float[]{0,-6,-17,0,14,12,8,2,0,0};
        // Absolute profile bearing before general aim skew and entry transfer.
        // Keep the metal low and on the outside of the right arm before pushing
        // it just above the line of the grip at the existing paid contact.
        var edge=new float[]{146,127,116,138,181,193,186,165,150,146};
        var wrist=new float[edge.Length];
        for(int i=0;i<wrist.Length;i++)wrist[i]=edge[i]-90-chest[i]-upper[i]-elbow[i];
        Turn(Ribs,chest);Turn(Shoulder,upper);Turn(Elbow,elbow);
        Turn(Grip+"/PalmR",wrist);Turn(Grip+"/Blade",wrist);
        Turn(Ribs+"/Neck",0,4,12,17,14,10,12,8,2,0);
        Turn(Spare,0,-18,-38,-49,-58,-44,-29,-14,-4,0);
        Turn(SpareElbow,0,13,27,32,43,34,22,15,5,0);

        // Transmit the turn to the split skirt rather than rolling the
        // silhouette. As with J, each original part retains its own joint.
        for(int i=0;i<4;i++)
        {
            float w=1-i/3f;
            float[] cloth=[0,-4*w,-10*w,-12*w,-6*w,8*w,11*w,4*w,0,0];
            Turn(Reed+"/Wrap"+i,cloth);
        }
        return a;
    }

    Vector2 PressHeavy(Shell pose,double at)
    {
        float t=(float)at;
        var hips=pose.Entity.GetNode<Bone2D>("%Seat").Position-new Vector2(1,-31);
        // Hair and train follow the physical chest, with a different tail
        // decay. These weights come from continuous time, not step samples.
        float lag=Mathf.SmoothStep(.056f,.143f,t)*(1-Mathf.SmoothStep(.211f,.431f,t));
        float counter=Mathf.SmoothStep(.03f,.067f,t)*(1-Mathf.SmoothStep(.106f,.168f,t));
        foreach(var (strand,drift) in pose.Strands)
        {
            for(int i=1;i<strand.Length;i++)
            {
                float u=(float)i/(strand.Length-1);
                float bend=(-.26f*lag+.11f*counter)*u*(float)(.9+drift/.1);
                strand[i].Position=strand[i].Position.Rotated(bend)+
                    u*new Vector2(7.4f*lag,-3.6f*counter);
                strand[i].Rotation+=bend;
            }
        }
        return hips;
    }
}
