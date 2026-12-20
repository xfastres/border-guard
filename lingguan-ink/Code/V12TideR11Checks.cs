using System;
using System.Linq;
using Godot;
namespace LingguanInk;

// Entry probe: ordinary combat and earned choices. No test-bought gear, enemy damage injection,
// invulnerability, or saves in the route measurements. Metrics count fixed simulated time, not GPU frames.
internal static class V12TideR11Checks
{
    const double Dt=1d/60;
    static void Check(bool ok,string reason){if(!ok)throw new InvalidOperationException("R11 TIDE "+reason);}
    static bool OnScreen(Vector2 pos,Vector2 camera,Vector2 half)
    {var d=pos-camera;return Math.Abs(d.X)<=half.X && Math.Abs(d.Y)<=half.Y;}
    internal static void Diagnostics()
    {
        foreach(int seed in new[]{97,441,1729})foreach(var mode in new[]{"still","low","ordinary","active","formed","early"})
            Route(seed,mode);
    }
    static void Route(int seed,string mode)
    {
        var r=V12Run.Begin(new(),seed,SwordSchool.Thunder,null);var s=r.Sim;s.VisibleHalf=new(640,360);
        var ticks=new int[16];var empty=new int[16];var silent=new int[16];var maxGap=new int[16];int streak=0,ready=-1;
        int inputs=0;int bossAge=0;int wave=0;
        var cpu=new double[60*60*36];int samples=0;long bytes=0;int peakLive=0;
        for(int t=0;t<60*60*36;t++){
            if(r.Clock.Phase is V12Phase.Defeat or V12Phase.Victory)break;
            if(r.Clock.CanSave){
                while(r.Growth.Pending>0 && r.Growth.OpenRewards(V12GrowthService.Catalog(s.World.Manual,r.Growth))){
                    var book=s.World.Manual;
                    int Score(int id){if(!InkCards.IsCard(id))return id==V12GrowthRun.Tonic?1:0;
                        int role=id%3;bool absent=!Enumerable.Range(0,InkCards.CardCount).Any(i=>i%3==role&&book.RankOf(i)>(role==1?1:0));
                        return (absent&&role==1?40:absent&&role==2?32:8)+(InkCards.School(id)==SwordSchool.Thunder?4:0)
                            +(role==1&&book.RankOf(id)==1?6:0);}
                    var selected=r.Growth.Offer!.Rows.OrderByDescending(Score).First();
                    Check(V12GrowthService.Choose(r.Growth,s,selected),"normal prize refused");
                }
                if(r.Growth.Shards>=3&&s.World.Hero.Hp<85)V12GrowthService.Breathe(r.Growth,s.World.Hero);
                r.Growth.Close();if(ready<0&&s.BuildAutoReady)ready=r.Clock.CombatTicks;
                Check(r.Advance(mode=="early" && s.V12TideCanChallenge),"earned advance refused");streak=0;continue;
            }
            wave=s.V12TideWave;var h=s.World.Hero;var a=V12Replay.Act(r,t);
            var f=mode switch{
                "still"=>default,
                "low" when a.AimWorld.HasValue=>new InputFrame{AimDir=a.AimDir,AimWorld=a.AimWorld,
                    LightPressed=t%60==0, HeavyPressed=t%60==30},
                "ordinary"=>a with{DashPressed=false,UltPressed=false},
                "formed" when ready>=0=>default,
                _=>a};
            if(f.LightPressed||f.HeavyPressed||f.DashPressed||f.UltPressed||f.FlyingPressed)inputs++;
            long b=GC.GetAllocatedBytesForCurrentThread(),start=System.Diagnostics.Stopwatch.GetTimestamp();
            r.Step(Dt,f);
            cpu[samples++]=System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            bytes+=GC.GetAllocatedBytesForCurrentThread()-b;
            if(r.Clock.Phase!=V12Phase.Fighting)continue;
            ticks[wave]++;
            if(s.World.ActiveBoss is {Dead:false})bossAge++;
            bool alive=false,visible=false;
            foreach(var e in s.World.Enemies){if(e.Dead)continue;alive=true; if(OnScreen(e.Pos,s.World.CameraPos,s.VisibleHalf))visible=true;}
            peakLive=Math.Max(peakLive,s.World.Enemies.Count);
            if(!alive)empty[wave]++;
            foreach(var p in s.V12TideMarch)if(OnScreen(p.Gate,s.World.CameraPos,s.VisibleHalf)){visible=true;break;}
            foreach(var p in s.World.EnemyShots)if(OnScreen(p.Pos,s.World.CameraPos,s.VisibleHalf)){visible=true;break;}
            if(!visible){silent[wave]++;maxGap[wave]=Math.Max(maxGap[wave],++streak);}else streak=0;

        }
        string I(int[] n)=>string.Join(",",new[]{11,13,14}.Select(i=>(n[i]/60d).ToString("F2",System.Globalization.CultureInfo.InvariantCulture)));
        Array.Sort(cpu,0,samples);
        double Ms(double percentile)=>cpu[Math.Clamp((int)(percentile*samples),0,samples-1)];
        GD.Print($"R11 CPU seed={seed} mode={mode} n={samples} stepP50_ms={Ms(.5):F4} p95_ms={Ms(.95):F4} p99_ms={Ms(.99):F4} max_ms={cpu[samples-1]:F3} allocBytesPerStep={bytes/(double)samples:F0} peakEnemies={peakLive} (headless logical updates; not GPU/real fps)");
        GD.Print($"R11 ROUTE seed={seed} mode={mode} outcome={r.Clock.Phase} wave={wave} paidKills={s.World.KillCount} damageTaken={s.Meter.Taken:F1} hp={s.World.Hero.Hp:F1} commands={inputs} autoAt={(ready<0?-1:ready/60d):F1} combat={r.Clock.CombatTicks/60d:F2} wave11_13_14={I(ticks)} empty={I(empty)} noVisibleCue={I(silent)} longestQuiet={I(maxGap)} bossAlive={bossAge/60d:F2}");
    }

    internal static void CheckGuard()
    {
        foreach(var seed in new[]{1,19,97,441,1729})foreach(bool low in new[]{false,true}){
            var s=V12Run.Begin(new(),seed,SwordSchool.Thunder,null).Sim;s.World.LowVfx=low;s.V12TideBegin(seed,15);
            for(int tick=0;tick<200 && s.World.ActiveBoss==null;tick++)s.V12TideBeforeStep();
            var boss=s.World.ActiveBoss!;
            Check(boss!=null && s.V12TideArchers.Count==1 && s.V12TideArchers[0].Escort,"boss missing a real interruptible bow guard");
            var a=s.V12TideArchers[0];s.World.Hero.Pos=a.Body.Pos+Vector2.Right*270;
            for(int t=0;t<120 && a.Wind==0;t++)s.V12TideBeforeStep();
            Check(a.Wind==V12TideArcher.Preparation&&a.Direction.IsEqualApprox(Vector2.Right)&&s.World.EnemyShots.Count==0,"guard shot without lane");
            var line=a.Origin;var dir=a.Direction;s.World.Hero.Pos+=Vector2.Down*125;
            for(int t=0;t<V12TideArcher.Preparation-1;t++)s.V12TideBeforeStep();
            Check(a.Origin==line && a.Direction==dir && a.Wind==1&&s.World.EnemyShots.Count==0,"guard retargeted or fired too soon");
            s.V12TideBeforeStep();
            var shot=s.World.EnemyShots.Single();
            Check(shot.Pos.IsEqualApprox(line+dir*V12TideArcher.Offset) && shot.Dir==dir &&
                shot.Speed*shot.Duration==V12TideArcher.Speed*V12TideArcher.Life,"guard shot differs from drawn line");
            for(int t=0;t<100;t++)s.V12TideWitnessShots();
            Check(s.World.Hero.Hp==s.World.Hero.MaxHp && s.World.EnemyShots.Count==0,"sidestep was hit by committed line");
            s.World.Hero.Pos=line+dir*270;
            int guard=400;
            while(s.World.EnemyShots.Count==0 && --guard>0)s.V12TideBeforeStep();
            Check(guard>0,"guard failed to redraw");
            for(int t=0;t<100;t++)s.V12TideWitnessShots();
            Check(s.World.Hero.Hp==s.World.Hero.MaxHp-9,"standing in committed lane was not hit once");
            guard=400;
            while(a.Wind==0 && --guard>0)s.V12TideBeforeStep();
            Check(guard>0,"guard windup missing before interruption");
            s.V12TideWitnessHit(a.Body,10000);s.V12TideBeforeStep();
            Check(s.V12TideArchers.Count==0 && s.V12TideStatus.Contains("110"),"focus kill failed to discharge finite armor exactly once");
            for(int i=0;i<V12TideArcher.Preparation+5;i++)s.V12TideBeforeStep();
            Check(s.V12TideStatus.Contains("110") && s.World.EnemyShots.Count==0,"killed guard repeated reduction or fired a delayed shot");
            s.V12TideWitnessHit(boss!,100000);s.V12TideAfterStep();
            Check(s.V12TideSafe && s.World.EnemyShots.Count==0,"guards blocked a lethal boss hit");
        }
    }

    internal static void CheckFairRange()
    {
        var r=V12Run.Begin(new(),97,SwordSchool.Thunder,null);var s=r.Sim;
        var e=new EnemyState{Kind=EnemyKind.Charger,Id=212,Pos=new(320,0),Hp=78,MaxHp=78,Radius=21,Speed=215};
        s.World.Enemies.Add(e);float distance=-1;
        for(int i=0;i<90;i++){
            foreach(var other in s.World.Enemies)if(other!=e)other.Dead=true;
            r.Step(Dt,default);
            if(e.TelegraphTimer>0){distance=e.Pos.DistanceTo(s.World.Hero.Pos);break;}
        }
        Check(distance>110 && distance<=CombatSimulation.V12TideChargeReach(e),"rusher opened at unreachable distance");
    }
    internal static void CheckPass()
    {
        // Independent reproduction: stand on the legal outer edge, not on the beacon.
        // Retest regular/low, multiple seeds, and both waves without cheats to the paid roster.
        foreach(int wave in new[]{7,12})foreach(int seed in new[]{97,441,1729,2026})
        {
            V12TideArrival[]? normal=null;
            foreach(bool low in new[]{false,true})
        {
                var s=new CombatSimulation();s.VisibleHalf=new(320,180);s.World.LowVfx=low;
                s.V12TideBegin(seed,wave);var at=s.V12TideBeacon;
                Check(at is not null,"no optional formation to discover");
                Check(!s.V12TideInteract(),"guide usable at range");
                s.World.Hero.Pos=at!.Value+s.V12TidePassAxis.Orthogonal()*98;
                s.World.CameraPos=s.World.Hero.Pos+s.V12TidePassAxis*-18;
                var budget=s.V12TideBudget;int kills=s.World.KillCount;
                var xp=s.World.Hero.Xp;float hp=s.World.Hero.Hp;
                Check(s.V12TideStatus.Contains("F 引阵",StringComparison.Ordinal),"actionable guide not announced to novice");
                var shown=s.V12TidePassGuide!.Value.Gate;
                Check(s.V12TideInteract()&&!s.V12TideInteract(),"signal issued more than once or not at all");
                Check(s.V12TideStatus.Contains("待入口警示",StringComparison.Ordinal),"guide omitted how to read the pending arrival");
                s.V12TideBeforeStep();
                var births=s.V12TideMarch.ToArray();
                Check(s.V12TidePassGuide is null && !s.V12TideStatus.Contains("待入口警示",StringComparison.Ordinal),
                    "stale prospective glyph or wait copy remained after committed warning");
                if(!low)normal=births;
                else Check(normal!.SequenceEqual(births),"low VFX changed guide or paid warning schedule");
                float miss=births[0].Gate.DistanceTo(shown);
                GD.Print($"R18 GUIDE seed={seed} wave={wave} low={low} guideError={miss:F2} fromHero={births[0].Gate.DistanceTo(s.World.Hero.Pos):F2} arrivals={births.Length} budget={budget}");
                Check(miss<.01f,"shown prospective entrance and actual warned entry disagree");
                var model=new V12TidePlan(wave,seed);
                Check(births.Length==model.Order(0).Amount && births.All(x=>!x.Standard&&!x.General&&x.Guided&&x.Due-x.Start>=45) &&
                    births.Select(x=>x.Gate).Distinct().Count()==1,"guide changed population, warning floor, or paid general");
                Vector2 offset=births[0].Gate-s.World.CameraPos;
                Check(Math.Abs(offset.X)<=s.VisibleHalf.X-26+.01f && Math.Abs(offset.Y)<=s.VisibleHalf.Y-26+.01f &&
                    births.Min(m=>m.Body.DistanceTo(s.World.Hero.Pos))>=110,"guided head entered the edge blind or point-blank");
                while(s.V12TideWaveTicks<births.Min(m=>m.Due)-1)s.V12TideBeforeStep();
                Check(s.World.Enemies.Count==0 && s.World.Hero.Hp==hp,"guide materialized or hurt before the warning");
                while(s.V12TideWaveTicks<births.Max(m=>m.Due))s.V12TideBeforeStep();
                Check(s.World.Enemies.Count==births.Length && s.World.Enemies.Zip(births).All(x=>x.First.Pos==x.Second.Body) &&
                    s.World.Enemies.All(x=>x.AttackCooldown>0) && s.World.Hero.Hp==hp,"cutthroat arrival shifted away from its marks or attacked before recovery");
                Check(s.World.Hero.Xp==xp && s.World.XpOrbs.Count==0 && s.V12TideBudget==budget &&
                    s.World.KillCount==kills && !s.V12TideAfterStep(),"guide created unearned receipts or bypassed ordinary enemies");
            }
        }
        foreach(bool low in new[]{false,true})
        {
            var s=new CombatSimulation();s.World.LowVfx=low;var plan=new V12TidePlan(7,97);
            s.V12TideBegin(plan.Seed,plan.Wave);s.V12TideBeforeStep();
            var original=s.V12TideMarch.ToArray();var at=s.V12TideBeacon!.Value;
            Check(original.Length>0 && original.All(m=>!m.Guided),"fixture missing ordinary promised entrance");
            s.World.Hero.Pos=at+s.V12TidePassAxis.Orthogonal()*98;s.World.CameraPos=s.World.Hero.Pos;
            Check(s.V12TideInteract() && original.SequenceEqual(s.V12TideMarch),"signal rewrote already-promised formation");
            // Pressure fixture, not a reward source: fill remaining reserved capacity with distinct living bodies.
            for(int i=original.Length;i<plan.Capacity;i++)
                s.World.Enemies.Add(new EnemyState{Id=-1-i,Kind=EnemyKind.Wisp,Hp=10,MaxHp=10,Pos=new(440,0)});
            while(s.V12TideWaveTicks<original.Max(m=>m.Due)+5)s.V12TideBeforeStep();
            Check(s.V12TidePending==0 && s.World.Enemies.Count==plan.Capacity &&
                s.V12TidePassGuide is not null && s.V12TideStatus.Contains("待入口警示",StringComparison.Ordinal),
                "signal bypassed live capacity, failed to remain pending, or had invisible wait state");
            s.World.Enemies.RemoveAll(e=>e.Id<0);
            s.World.Hero.Pos+=s.V12TidePassAxis*35;s.World.CameraPos=s.World.Hero.Pos;
            var projection=s.V12TidePassGuide!.Value.Gate;
            s.V12TideBeforeStep();
            Check(s.V12TideMarch.Count==plan.Order(1).Amount &&
                s.V12TideMarch.All(a=>a.Guided && a.Gate==projection && a.Due-a.Start>=45) &&
                !s.V12TideStatus.Contains("待入口警示",StringComparison.Ordinal),
                "capacity release replayed old gate, trimmed roster, or showed stale UI");
            GD.Print($"R18 GUIDE WAIT PASS low={low} existing={original.Length} reserved={s.V12TideMarch.Count} cap={plan.Capacity}");
        }
    }
    internal static void CheckReentry()
    {
        var r=V12Run.Begin(new(),97,SwordSchool.ReturnEdge,null);var s=r.Sim;var h=s.World.Hero;
        var e=new EnemyState{Kind=EnemyKind.Charger,Id=212,Pos=new(46,0),Hp=78,MaxHp=78,Radius=21,Speed=215,AttackCooldown=.5f};
        s.World.Enemies.Add(e);int first=-1,second=-1,starts=0;bool prev=false;float hp=h.Hp;
        for(int i=0;i<480;i++){
            // Isolate the close charger; the production movement and warning/hit dispatch still run.
            foreach(var other in s.World.Enemies)if(other!=e)other.Dead=true;
            r.Step(Dt,default);
            bool warning=e.TelegraphTimer>0;
            if(warning&&!prev){starts++;if(first<0)first=i;else second=i;}
            if(first<0)Check(h.Hp==hp,"close charger dealt damage before showing a tell");
            prev=warning;
        }
        GD.Print($"R11 CHARGER starts={starts} first={first} second={second} damage={hp-h.Hp:F1}");
        Check(starts>=2 && first>0 && second>first+31 && hp>h.Hp,"charger trapped in melee proximity");
    }
}
