using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // --road-check only. Measure the actual posed sword independently of
    // the ink history, including the route with interleaved render samples.
    void CheckSteel(int rank,int release,int tick,List<V> observed,bool hit)
    {
        int expected=rank switch { 1=>3, 2=>3, 3=>4, _=>5 };
        Demand(!writing && inkCount==expected && observed.Count==expected
            && release+expected-1==tick,"missing or stale blade path");
        var basis=camera.GlobalBasis;
        for(int k=0;k<expected;k++)
        {
            int i=Math.Min(k,expected-2);
            var p=WetAt(inkPins.AsSpan(0,inkCount),i,k-i);
            var point=p.Grip+EdgeRay(p,basis)*p.Reach;
            Demand(point.DistanceTo(observed[k])<.0002f &&
                Math.Abs(p.Reach-body.PixelSize*110)<.002f,
                "missed a committed edge or changed blade length");
        }
        // The two cases are mutually exclusive in a real draw.
        using var clear=new ImmediateMesh();
        using var danger=new ImmediateMesh();
        int normal=LaySteel(clear,Colors.White,false,out float length);
        int thin=LaySteel(danger,Colors.White,true,out float shortLength);
        Demand(normal==(hit?2:1) && thin==1 && length>.19f &&
            Math.Abs(shortLength-length)<.0001f,
            "impact strand on a miss or shortened blade near a warning");
    }
}
