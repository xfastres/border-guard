using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
namespace LingguanInk;

// Opt-in, no change to Main. Never opens a normal player directory. These numbers measure
// CPU-side duration of the named call and thread allocations, NOT GPU or presented frames.
public partial class V12PerformanceProbe: Node
{
    private sealed class Series(string label)
    {
        public readonly string Name=label;
        private readonly List<long> _ticks=new(1024);
        private long _bytes,_g0,_g1,_g2;
        public int PeakEnemies,PeakBlades,PeakFx;
        private long _start,_alloc,_lastBytes; private int _last0,_last1,_last2;
        private int _c0,_c1,_c2;
        public void Begin(){_c0=GC.CollectionCount(0);_c1=GC.CollectionCount(1);_c2=GC.CollectionCount(2);_alloc=GC.GetAllocatedBytesForCurrentThread();_start=Stopwatch.GetTimestamp();}
        public void End(){long stop=Stopwatch.GetTimestamp();_bytes+=_lastBytes=GC.GetAllocatedBytesForCurrentThread()-_alloc;
            _g0+=_last0=GC.CollectionCount(0)-_c0;_g1+=_last1=GC.CollectionCount(1)-_c1;_g2+=_last2=GC.CollectionCount(2)-_c2;_ticks.Add(stop-_start);}
        public void IncludeLatest(Series measured){_ticks.Add(measured._ticks[^1]);_bytes+=measured._lastBytes;
            _g0+=measured._last0;_g1+=measured._last1;_g2+=measured._last2;}
        public void World(V12Run run){
            var w=run.Sim.World;PeakEnemies=Math.Max(PeakEnemies,w.Enemies.Count);
            PeakBlades=Math.Max(PeakBlades,run.Sim.V12Swords.Capacity-run.Sim.V12Swords.Ready);
            PeakFx=Math.Max(PeakFx,w.Particles.Count+w.Stains.Count+w.LightningBolts.Count+w.FireRings.Count+w.ShadowEchoes.Count+w.Slashes.Count+w.HitFlashes.Count+w.ShockRings.Count+w.Afterimages.Count+w.UltDrops.Count);
        }
        public void Print(){
            if(_ticks.Count==0)return;
            var a=_ticks.ToArray();Array.Sort(a);int n=a.Length;
            double Ms(long t)=>t*1000.0/Stopwatch.Frequency;
            double Q(double p)=>Ms(a[Math.Clamp((int)Math.Ceiling(n*p)-1,0,n-1)]);
            int slow16=a.Count(t=>Ms(t)>1000.0/60),slow33=a.Count(t=>Ms(t)>1000.0/30);
            GD.Print(FormattableString.Invariant($"V12PERF {Name} n={n} avg_ms={a.Average(t=>Ms(t)):F5} p50={Q(.5):F5} p95={Q(.95):F5} p99={Q(.99):F5} max={Ms(a[^1]):F3} over16={slow16} over33={slow33} B_per_step={_bytes/(double)n:F1} gen0={_g0} gen1={_g1} gen2={_g2} peak_enemies={PeakEnemies} peak_deployed={PeakBlades} peak_fx={PeakFx}"));
        }
    }
    public override void _Ready()=>Callable.From(Run).CallDeferred();
    private async void Run(){
        var dir=Directory.CreateTempSubdirectory("lg-v12-prof-").FullName;
        try{
            GD.Print("V12PERF host="+OS.GetName()+" display="+DisplayServer.GetName()+" logical_step=1/60 native_frames=not_measured gpu=not_measured");
            if(OS.GetCmdlineUserArgs().Contains("--stress-only")){Stress();GetTree().Quit();return;}
            var home=new V12HomeLayer();AddChild(home);home.Enter(new V12MetaStore(Path.Combine(dir,"home")));
            SampleHome(home,"home_idle");
            if(!home.TryUseNear() || home.OpenSite!="gate")throw new InvalidOperationException("Default F did not open the real gate");
            SampleHome(home,"home_modal");
            var idle=new V12HomeWalk();var walk=new Series("home_zero_input");for(int i=0;i<10000;i++){walk.Begin();idle.Advance(Vector2.Zero,1f/60);walk.End();}walk.Print();
            home.Leave();home.Free();
            await BookAndCourtyardChurn(dir);
            if(!OS.GetCmdlineUserArgs().Contains("--home-only"))
            {
                Stress();
                foreach (var mode in new[]{false,true}) foreach (var school in Enum.GetValues<SwordSchool>())
                    Battle(Path.Combine(dir,$"run-{school}-{mode}"),school,mode);
            }
            var proc=System.Diagnostics.Process.GetCurrentProcess();
            GD.Print("V12PERF max_RSS_bytes="+proc.PeakWorkingSet64+" current_GC_heap_bytes="+GC.GetTotalMemory(false)+" process_GC_pause_ms_including_explicit_probes="+GC.GetTotalPauseDuration().TotalMilliseconds);
            GetTree().Quit();
        }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
        finally{try{Directory.Delete(dir,true);}catch(IOException){}}
    }
    private async System.Threading.Tasks.Task BookAndCourtyardChurn(string dir){
        var home=new V12HomeLayer(); AddChild(home);
        var store=new V12MetaStore(Path.Combine(dir,"churn"));
        var hud=new V12GrowthHud();AddChild(hud);
        var sim=new CombatSimulation();var run=V12Run.Begin(sim,97,SwordSchool.Thunder,null);
        for(int i=0;i<60*180&&!run.Clock.CanSave;i++)run.Step(1d/60,V12Replay.Act(run,i));
        if(!run.Clock.CanSave)throw new InvalidOperationException("UI test could not reach first safe point");
        hud.Bind(run.Growth,sim,()=>{});
        var book=new Series("UI_book_open_close");var court=new Series("UI_court_enter_leave");
        var tab=new InputEventKey{PhysicalKeycode=Key.Tab,Keycode=Key.Tab,Pressed=true};var esc=new InputEventKey{PhysicalKeycode=Key.Escape,Keycode=Key.Escape,Pressed=true};
        long StableBytes(){GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();return GC.GetTotalMemory(false);}
        long start=0;
        for(int i=0;i<85;i++){
            court.Begin();home.Enter(store);home.Leave();court.End();
            book.Begin();hud._Input(tab);if(!run.Growth.Paused)throw new InvalidOperationException("Book failed to open");
            hud._Input(esc);if(run.Growth.Paused)throw new InvalidOperationException("Book trapped input");book.End();
            // Allow old Godot controls queued for deletion to retire before the next cycle.
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(i==4)start=StableBytes();
        }
        long after=StableBytes();book.Print();court.Print();GD.Print($"V12PERF UI_churn_80 post_forced_gc_heap_before={start} after={after} delta={after-start}");
        home.Free();hud.Free();
    }
    private static void SampleHome(V12HomeLayer home,string id){
        for(int i=0;i<120;i++)home._Process(1d/60);
        var series=new Series(id);
        for(int i=0;i<4800;i++){series.Begin();home._Process(1d/60);series.End();}series.Print();
    }
    // Explicit sandbox fixture: max legal ranks and capacity, 72 replenished living targets.
    // This is a resource/performance bound; it makes no claim about normal acquisition or difficulty.
    private static void Stress()
    {
        foreach(var school in Enum.GetValues<SwordSchool>())
        {
            (int K,int Hits,int Links,float Hp)? normal=null;
            foreach(bool low in new[]{false,true})
            {
                var sim=new CombatSimulation(true);var run=V12Run.BeginPractice(sim,97,school);
                var book=sim.World.Manual;
                for(int a=0;a<3;a++)for(int role=0;role<3;role++)
                {
                    int id=(((int)school+a)%3)*3+role;
                    while(book.CanAcquire(id)) if(!V12BuildBook.Acquire(book,id))throw new InvalidOperationException("sandbox card acquisition");
                }
                for(int id=9;id<InkCards.RewardCount;id++)if(book.CanAcquire(id))book.Acquire(id);
                sim.V12Swords.SetCapacity(V12SwordRack.MaxCapacity);sim.World.LowVfx=low;
                var row=new Series($"fixture_72_cap/{school}/{(low?"low":"normal")}");
                var burst=new Series($"fixture_72_cap/{school}/{(low?"low":"normal")}/burst_edge");
                int edges=0;
                for(int i=0;i<2400;i++)
                {
                    sim.MaintainCrowd(72);
                    var frame=V12Replay.Act(run,i);
                    if(i%90==45){sim.World.Hero.Intent=sim.World.Hero.MaxIntent;frame=frame with{UltPressed=true};}
                    bool deployed=sim.V12Swords.Ready<sim.V12Swords.Capacity;
                    row.Begin();run.Step(1d/60,frame);row.End();row.World(run);
                    if(frame.UltPressed&&deployed){burst.IncludeLatest(row);burst.World(run);edges++;}
                }
                row.Print();burst.Print();
                var result=(sim.World.KillCount,run.Facts.PaidHits,run.Facts.ChainHits,sim.World.Hero.Hp);
                if(low && result!=normal)throw new InvalidOperationException($"Fixture low FX changed gameplay: {normal} -> {result}");
                normal=result;
                GD.Print($"V12PERF fixture_combat school={school} low={low} Q_edges_with_sword={edges} kills={result.KillCount} paid={result.PaidHits} links={result.ChainHits}");
            }
        }
    }
    private static void Battle(string dir,SwordSchool school,bool low){
        var store=new V12MetaStore(dir);var sim=new CombatSimulation();var run=V12Run.Begin(sim,97,school,store);
        sim.World.LowVfx=low;
        string key=$"{school}-{(low?"low":"normal")}";
        string[] labels=["first","middle","late","boss-and-guards","safe-step","burst-input","formed-auto","save"];
        var s=labels.Select(n=>new Series(key+"/"+n)).ToArray();int rest=-1, lastTick=0,bAuto=0;
        for(int tick=0;tick<125000;tick++){
            if(run.Clock.Phase is V12Phase.Victory or V12Phase.Defeat)break;
            if(run.Clock.CanSave && run.Clock.CompletedWaves!=rest){
                rest=run.Clock.CompletedWaves;
                while(run.Growth.Pending>0&&run.Growth.OpenRewards(V12GrowthService.Catalog(sim.World.Manual,run.Growth))){
                    var o=run.Growth.Offer!;
                    int Score(int card){if(!InkCards.IsCard(card))return 0;int role=card%3;
                        bool missing=!Enumerable.Range(0,InkCards.CardCount).Any(i=>i%3==role&&sim.World.Manual.RankOf(i)>(role==1?1:0));
                        return (missing&&role==1?40:missing&&role==2?32:8)+(InkCards.School(card)==school?4:0)+(role==1&&sim.World.Manual.RankOf(card)==1?6:0);}
                    int id=o.Rows.OrderByDescending(Score).First();
                    s[7].Begin();bool ok=run.CommitGrowth(()=>V12GrowthService.Choose(run.Growth,sim,id));s[7].End();
                    if(!ok)throw new InvalidOperationException("Profile reward failed: "+run.Error);
                }
                run.Growth.Close();
            }
            bool safe=run.Clock.CanSave; bool auto=sim.BuildAutoReady;
            // One normal Q attempt every two seconds after a formation, when a sword is deployed.
            // This is an explicit manual input scenario and is not an automation proof.
            var input=(!safe&&!auto)?V12Replay.Act(run,tick):default;
            if(!safe&&auto&&tick%120==0&&sim.V12Swords.Ready<sim.V12Swords.Capacity)
                input=input with { UltPressed=true,AimWorld=sim.World.Hero.Pos+Vector2.Right*120 };
            int bucket=safe?4:input.UltPressed?5:sim.V12TideWave>=15?3:sim.V12TideWave>=10?2:sim.V12TideWave>1?1:0;
            var b=s[bucket];
            b.Begin();run.Step(1d/60,input);b.End();
            b.World(run);
            if(auto&&!safe){bAuto++;s[6].IncludeLatest(b);s[6].World(run);}
            lastTick=tick;
        }
        foreach(var row in s)row.Print();
        GD.Print($"V12PERF outcome={run.Clock.Phase} key={key} seed=97 steps={lastTick+1} formed_steps={bAuto} kills={sim.World.KillCount} hp={sim.World.Hero.Hp}");
        if(run.Clock.Phase is not (V12Phase.Victory or V12Phase.Defeat))throw new InvalidOperationException("Profile did not terminate");
    }
}
