using Godot;

public partial class Game
{
    // Separate wall-time pass only. Measuring a movie writer's requested
    // presentation timestamps is not a performance test.
    readonly List<double> wallIntervals=new(4096);
    bool wallPass;
    ulong lastFrame, wallStart;
    int loomDraws;
    void BeginLoomMeasure(string[] args)
    {
        wallPass=swordTape && args.Contains("--road-profile");
        if(!wallPass)return;
        lastFrame=wallStart=0;
        wallIntervals.Clear();
        GD.Print($"LOOM WALL renderer={RenderingServer.GetVideoAdapterName()} display={DisplayServer.GetName()} viewport={GetViewport().GetVisibleRect().Size}");
    }
    // The optional snow route also holds a paid contact locally. Distinguish
    // that from frame drops, pause and menu stoppages in the raw draw trace.
    static string ClockReason(Phase mode,bool menu,int t,string action,double sampled)
    {
        if(menu)return "pause";
        if(mode==Phase.Draft)return "choice";
        if(t<0)return "boot";
        if(action=="idle")return "idle";
        if(mode==Phase.End && action=="fall" && sampled>=.63)return "settled";
        return "live";
    }
    void MeasureLoom()
    {
        if(!wallPass)
        {
            if(swordTape && loom is { } rig)
            {
                var reason=ClockReason(phase,paused,clockTick-1,rig.Action,rig.SampleTime);
                if(reason=="live" && SnowSlice && impactTicks>0 && sword.Active)reason="brace";
                int motion=reason=="live"?1:0;
                int stopped=reason is "pause" or "choice"?1:0;
                GD.Print(FormattableString.Invariant(
                    $"DRAW f={loomDraws++} t={clockTick-1} stage={road} motion={motion} face={rig.Face} clip={rig.Action} age={rig.SampleTime:F7} stop={stopped} reason={reason} brakeNext={impactTicks} armAge={rig.ArmAge:F7} push={rig.ArmPush:F5} carry={(rig.Steering?1:0)} plant={rig.LoadFoot} floor={hero.Position.X:F6}/{hero.Position.Z:F6} load={rig.Lift.Y:F6}/{rig.Lift.X:F6} joints={rig.PoseWitness()} arms={rig.ArmWitness()}"));
            }
            return;
        }
        var now=Godot.Time.GetTicksUsec();
        if(lastFrame==0)wallStart=now;
        else wallIntervals.Add((now-lastFrame)/1000.0);
        lastFrame=now;
    }
    void ReportLoom()
    {
        if(!wallPass)return;
        wallPass=false;
        if(wallIntervals.Count<30){GD.PushError("Not enough live render callbacks");return;}
        double seconds=(lastFrame-wallStart)/1000000.0;
        int n=wallIntervals.Count;
        int firstWorst=wallIntervals.IndexOf(wallIntervals.Max());
        var a=wallIntervals.OrderBy(v=>v).ToArray();
        double Percentile(double fraction)=>a[Math.Min(n-1,(int)Math.Ceiling(n*fraction)-1)];
        GD.Print(FormattableString.Invariant(
            $"LOOM WALL samples={n} elapsed={seconds:F4} fps={n/seconds:F3} p50={Percentile(.50):F3} p95={Percentile(.95):F3} p99={Percentile(.99):F3} max={a[^1]:F3} worst={firstWorst} gt20={a.Count(v=>v>20)} gt33={a.Count(v=>v>1000.0/30)} gt50={a.Count(v=>v>50)}"));
        // Batch only after the sample. The trace lets a reviewer inspect stalls.
        for(int offset=0;offset<n;offset+=100)
        {
            var row=wallIntervals.Skip(offset).Take(100).Select(v=>v.ToString("F3",System.Globalization.CultureInfo.InvariantCulture));
            GD.Print($"LOOM MS {offset} {string.Join(",",row)}");
        }
    }
}
