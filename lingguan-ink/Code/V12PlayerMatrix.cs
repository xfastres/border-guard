using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Godot;

namespace LingguanInk;

// Diagnostics only: no input/pacing changes to the player's live entry.
internal static class V12PlayerMatrix
{
    private const double Dt = 1d / 60d;
    private const int StepLimit = 2 * 60 * 30 * 60;
    private sealed class TideStats
    {
        public int Active, Empty, TelegraphOnly, Moving, Rest, HitsTaken, PeakEnemies, PeakSwords, PeakFx;
        public float HpLost;
    }

    internal static void Run()
    {
        string temp = Path.Combine(Path.GetTempPath(), "lg-matrix-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var failures=new List<string>();
            string? paired=null;
            foreach (int seed in new[] {97,441,1729})
                foreach (SwordSchool school in Enum.GetValues<SwordSchool>())
                    foreach (char strategy in "ABCDEFGHI")
                    {
                        var run=Play(temp,seed,school,strategy,lowFx:false);
                        if (strategy=='H'&&(!run.Win||!run.Autonomous))
                            failures.Add($"{seed}/{school}: earned zero-input route did not win");
                        if(seed==97&&school==SwordSchool.Thunder&&strategy=='D') paired=run.Signature;
                    }
            if(paired!=Play(temp,97,SwordSchool.Thunder,'D',lowFx:true).Signature)
                failures.Add("same manual route changed under low effects");
            if(failures.Count!=0)throw new InvalidOperationException(string.Join("\n",failures));
            GD.Print("V12 PLAYER MATRIX DONE | 82 actual isolated simulation routes; not human play or rendered fps");
        }
        finally { Directory.Delete(temp, true); }
    }

    private static (bool Win,bool Autonomous,string Signature) Play(string path,int seed,SwordSchool school,char strategy,bool lowFx)
    {
        string dir=Path.Combine(path,$"{seed}-{school}-{strategy}-{lowFx}");
        var store=new V12MetaStore(dir);
        var run=V12Run.Begin(new(),seed,school,store);
        var world=run.Sim.World;
        world.LowVfx=lowFx;
        var hazards=Enum.GetValues<V12Hazard>();
        var actualHits=new int[hazards.Length];
        var actualDamage=new float[hazards.Length];
        run.Sim.V12DamageSample=(hazard,amount)=>{
            actualHits[(int)hazard]++;
            actualDamage[(int)hazard]+=amount;
        };
        run.Sim.VisibleHalf=new Vector2(640,360);
        var waves=new TideStats[CombatSimulation.V12TideWaves];
        for(int i=0;i<waves.Length;i++) waves[i]=new();
        var random=new Random(seed*31+(int)school);
        var timing=new List<double>(96000);
        var picks=new List<int>(20);
        int lastRest=-1, actions=0, autoTick=-1, afterAuto=0;
        bool early=false;
        long alloc=0, ioMax=0;
        int g0=GC.CollectionCount(0),g1=GC.CollectionCount(1),g2=GC.CollectionCount(2);
        for(int tick=0;tick<StepLimit;tick++)
        {
            if(run.Clock.Phase is V12Phase.Victory or V12Phase.Defeat) break;
            var sim=run.Sim;
            int wave=sim.V12TideWave;
            var stats=waves[wave-1];
            if(run.Clock.CanSave)
            {
                if(lastRest!=wave)
                {
                    lastRest=wave;
                    int pausedBefore=run.Clock.RestTicks;
                    if(strategy!='A')
                    {
                        long io=Stopwatch.GetTimestamp();
                        while(run.Growth.Pending>0 && run.Growth.OpenRewards(V12GrowthService.Catalog(world.Manual,run.Growth)))
                        {
                            var offer=run.Growth.Offer!;
                            int pick=strategy switch
                            {
                                'F'=>offer.Rows[random.Next(offer.Rows.Length)],
                                'G'=>offer.Rows.OrderByDescending(x=>InkCards.IsCard(x)&&InkCards.School(x)!=school).First(),
                                'D' or 'H'=>offer.Rows.OrderByDescending(x=>AutoPriority(world.Manual,x)).First(),
                                _=>offer.Rows[0]
                            };
                            if(!V12GrowthService.Choose(run.Growth,sim,pick)||!run.Save())
                                throw new InvalidOperationException($"matrix invalid draft/durability: {seed}/{school}/{strategy}/{wave}/{pick} {run.Error}");
                            picks.Add(pick);
                        }
                        run.Growth.Close();
                        ioMax=Math.Max(ioMax,Stopwatch.GetTimestamp()-io);
                    }
                    if(run.Clock.RestTicks!=pausedBefore) throw new InvalidOperationException("matrix research consumed rest clock");
                    if(!early && strategy=='I' && sim.V12TideCanChallenge)
                    {
                        early=run.Advance(true);
                        if(!early)throw new InvalidOperationException($"matrix early challenge failed: {run.Error}");
                        continue;
                    }
                    if(strategy is 'A' or 'C' or 'I')
                    {
                        if(!run.Advance(false))throw new InvalidOperationException($"matrix next tide failed: {run.Error}");
                        continue;
                    }
                }
                stats.Rest++;
                run.Step(Dt,default);
                continue;
            }
            if(autoTick<0 && sim.BuildAutoReady) autoTick=run.Clock.CombatTicks;
            InputFrame frame=Policy(run,strategy,tick,autoTick>=0);
            bool isAction=frame.LightPressed||frame.LightHeld||frame.HeavyPressed||frame.RecallHeld||
                frame.FlyingPressed||frame.DashPressed||frame.UltPressed;
            if(isAction) { actions++; if(autoTick>=0) afterAuto++; }
            float hp=world.Hero.Hp;
            Vector2 at=world.Hero.Pos;
            int present=0;
            foreach(var enemy in world.Enemies)
                if(!enemy.Dead && enemy.Hp>0) present++;
            bool arrivalPending=sim.V12TidePending>0;
            int before=run.Clock.CombatTicks;
            long memoryBefore=GC.GetAllocatedBytesForCurrentThread(), t=Stopwatch.GetTimestamp();
            run.Step(Dt,frame);
            timing.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);
            alloc+=GC.GetAllocatedBytesForCurrentThread()-memoryBefore;
            if(run.Clock.CombatTicks>before)
            {
                stats.Active++;
                if(present==0)
                {
                    stats.Empty++;
                    if(arrivalPending)stats.TelegraphOnly++;
                }
                if(!at.IsEqualApprox(world.Hero.Pos)) stats.Moving++;
            }
            float lost=hp-world.Hero.Hp;
            if(lost>0.01f) { stats.HpLost+=lost; stats.HitsTaken++; }
            stats.PeakEnemies=Math.Max(stats.PeakEnemies,present);
            stats.PeakSwords=Math.Max(stats.PeakSwords,sim.V12Swords.Roaming+sim.V12Swords.Anchored+sim.V12Swords.Returning);
            stats.PeakFx=Math.Max(stats.PeakFx,world.HitFlashes.Count+world.Slashes.Count+world.LightningBolts.Count+world.Particles.Count+world.ShockRings.Count);
        }
        if(run.Clock.Phase is not (V12Phase.Defeat or V12Phase.Victory))
            throw new InvalidOperationException($"matrix never finished: {seed}/{school}/{strategy}: tide {run.Sim.V12TideWave} {run.Clock.Phase}");
        if(store.Profile.Runs!=1||store.Active!=null)
            throw new InvalidOperationException($"matrix outcome not persisted exactly once: {seed}/{school}/{strategy}");

        timing.Sort();
        double P(double p)=>timing[Math.Clamp((int)(timing.Count*p),0,timing.Count-1)];
        double ioMs=ioMax*1000d/Stopwatch.Frequency;
        GD.Print($"MATRIX seed={seed} school={school} strat={strategy} low={lowFx} result={run.Clock.Phase} end={run.Sim.V12TideWave} early={early} active={waves.Sum(w=>w.Active)/60d:F2} total={(waves.Sum(w=>w.Active+w.Rest))/60d:F2} moving={waves.Sum(w=>w.Moving)/60d:F2} rest={waves.Sum(w=>w.Rest)/60d:F2} empty={waves.Sum(w=>w.Empty)/60d:F2} HP={world.Hero.Hp:F1} HPdrop={waves.Sum(w=>w.HpLost):F1} hpDrops={waves.Sum(w=>w.HitsTaken)} actions={actions} autoAt={(autoTick<0?"not-formed":(autoTick/60d).ToString("F2",System.Globalization.CultureInfo.InvariantCulture))} afterAuto={afterAuto} kills={run.Facts.Kills} paid={run.Facts.PaidHits} mats={store.Profile.Materials} picks={string.Join(',',picks)}");
        GD.Print($"MATRIX METER seed={seed} school={school} strat={strategy} low={lowFx} samples={timing.Count} stepP50={P(.50):F4} stepP95={P(.95):F4} stepP99={P(.99):F4} stepMax={P(1):F4} over16.67={timing.Count(x=>x>16.67)} over33.33={timing.Count(x=>x>33.33)} alloc={alloc/(double)timing.Count:F0} gc0={GC.CollectionCount(0)-g0} gc1={GC.CollectionCount(1)-g1} gc2={GC.CollectionCount(2)-g2} ioSequenceMaxMs={ioMs:F2} peakEnemy={waves.Max(w=>w.PeakEnemies)} peakSword={waves.Max(w=>w.PeakSwords)} peakFx={waves.Max(w=>w.PeakFx)}");
        GD.Print("MATRIX DAMAGE seed="+seed+" school="+school+" strat="+strategy+" low="+lowFx+" "+string.Join(" ",hazards.Select(h=>$"{h}:{actualHits[(int)h]}/{actualDamage[(int)h]:F1}")));
        for(int i=0;i<waves.Length;i++)
        {
            var w=waves[i];
            if(w.Active+w.Rest>0 && (i>=7||i==0))
                GD.Print($"MATRIX TIDE seed={seed} school={school} strat={strategy} low={lowFx} wave={i+1} active={w.Active/60d:F2} moving={w.Moving/60d:F2} rest={w.Rest/60d:F2} empty={w.Empty/60d:F2} telegraphOnly={w.TelegraphOnly/60d:F2} hpDrop={w.HpLost:F1}");
        }
        return (run.Clock.Phase==V12Phase.Victory,autoTick>=0&&afterAuto==0,
            $"{run.Clock.Phase}:{run.Clock.CombatTicks}:{world.Hero.Hp:R}:{run.Facts.Kills}:{run.Facts.PaidHits}:{string.Join(',',picks)}:{string.Join(',',actualDamage)}");
    }
    private static int AutoPriority(SwordManual book,int id)
    {
        if(!InkCards.IsCard(id))return -10;
        int role=id%3;
        bool ready=Enumerable.Range(0,InkCards.CardCount).Any(i=>i%3==role&&book.RankOf(i)>=(role==1?2:1));
        return (role==1&&!ready?100:role==2&&!ready?70:10)+(role==1&&book.RankOf(id)==1?40:0);
    }
    private static InputFrame Policy(V12Run run,char strategy,int tick,bool formed)
    {
        if(strategy=='H'&&formed)return default;
        var f=V12Replay.Act(run,tick);
        if(strategy=='A') return f with {Move=Vector2.Zero,HeavyPressed=false,FlyingPressed=false,DashPressed=false,UltPressed=false};
        if(strategy=='C') return f with {Move=Vector2.Zero,DashPressed=false,UltPressed=false};
        if(strategy=='B') return f with {FlyingPressed=false,DashPressed=f.DashPressed&&tick%3==0,UltPressed=false};
        return f;
    }
}
