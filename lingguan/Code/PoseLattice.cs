using Godot;

// All authored cuts and articulated retinue poses share one continuous
// sampling facility. These native tracks own drawing only, never combat.
internal static class PoseLattice
{
    public static void Keys<T>(Animation a,string path,double[] times,T[] values,
        Func<T,Variant> value, Animation.InterpolationType ease=Animation.InterpolationType.Cubic)
    {
        if(times.Length!=values.Length || times.Length==0)
            throw new ArgumentException("Bad authored pose: "+path);
        var node=new NodePath(path);
        int i=a.FindTrack(node,Animation.TrackType.Value);
        if(i<0)
        {
            i=a.AddTrack(Animation.TrackType.Value);
            a.TrackSetPath(i,node);
        }
        for(int k=a.TrackGetKeyCount(i)-1;k>=0;k--)a.TrackRemoveKey(i,k);
        a.TrackSetInterpolationType(i,ease);
        a.TrackSetInterpolationLoopWrap(i,false);
        for(int k=0;k<times.Length;k++)a.TrackInsertKey(i,times[k],value(values[k]));
    }
    public static void Points(Animation a,string path,double[] times,params Vector2[] values)
        =>Keys(a,path+":position",times,values,v=>v);
    public static void Turns(Animation a,string path,double[] times,params float[] degrees)
        =>Keys(a,path+":rotation",times,degrees,v=>Mathf.DegToRad(v));
}
