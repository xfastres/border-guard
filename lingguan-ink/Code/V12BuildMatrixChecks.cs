// Opt-in via --ink-v12-checks --ink-v12-build-matrix. Uses normal rewards, real
// danger, real movement and payable actions. The policy RNG is not the world's RNG.
using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace LingguanInk;
internal static class V12BuildMatrixChecks
{
    internal static void Run()
    {
        string dir=Path.Combine(Path.GetTempPath(),"v12-build-policy-"+Guid.NewGuid().ToString("N"));
        try
        {
            foreach(var school in Enum.GetValues<SwordSchool>())
                foreach(string policy in new[]{"recommended","random","cross","manual"})
                    Play(school,policy,Path.Combine(dir,school.ToString(),policy));
        }
        finally {if(Directory.Exists(dir))Directory.Delete(dir,true);}
    }

    // A synthetic pressure test, not evidence of earning the layout or graphics FPS.
    internal static void Stress()
    {
        (int hits,int links,int returns,int steers,float hp) expected=default;
        foreach(bool low in new[]{false,true})
        {
            var r=V12Run.BeginPractice(new(),97,SwordSchool.ReturnEdge);var sim=r.Sim;var w=sim.World;
            w.LowVfx=low;w.Enemies.Clear();w.Hero.CritChance=0;w.Hero.Pos=Vector2.Zero;
            var book=w.Manual;
            for(int id=0;id<InkCards.RewardCount;id++)while(V12BuildBook.Acquire(book,id)){}
            foreach(int id in new[]{0,3,6,4,7})book.MoveCard(id,ActionSlot.Light);
            book.MoveCard(1,ActionSlot.Flying);book.MoveCard(2,ActionSlot.Heavy);
            book.MoveCard(5,ActionSlot.Dash);book.MoveCard(8,ActionSlot.Ultimate);
            sim.V12Swords.SetCapacity(V12SwordRack.MaxCapacity);
            for(int i=0;i<64;i++)
                w.Enemies.Add(new EnemyState{Id=100+i,Kind=EnemyKind.Wisp,Pos=Vector2.FromAngle(i*Mathf.Tau/64)*(76+12*(i%5)),
                    Hp=100000,MaxHp=100000,Speed=0,Radius=10,AttackCooldown=1000});
            var samples=new double[3600];int maxFx=0,maxMines=0,maxLamps=0;
            long alloc=GC.GetAllocatedBytesForCurrentThread();int gc0=GC.CollectionCount(0);
            for(int i=0;i<samples.Length;i++)
            {
                var aim=w.Enemies[0].Pos;
                var frame=new InputFrame{AimWorld=aim,LightPressed=i%7==0,HeavyPressed=i%43==23,
                    FlyingPressed=i%19==2,DashPressed=i%89==5,UltPressed=i%191==12};
                long t=Stopwatch.GetTimestamp();r.Step(1d/60,frame);samples[i]=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                maxFx=Math.Max(maxFx,w.Slashes.Count+w.Particles.Count+w.LightningBolts.Count+w.ShockRings.Count);
                maxMines=Math.Max(maxMines,w.ThunderMines.Count);maxLamps=Math.Max(maxLamps,w.FireRings.Count);
            }
            long bytes=GC.GetAllocatedBytesForCurrentThread()-alloc;int gcs=GC.CollectionCount(0)-gc0;
            var facts=r.Facts;var state=(facts.PaidHits,facts.ChainHits,facts.ReturnHits,facts.SteerHits,w.Hero.Hp);
            if(!low)expected=state;else if(expected!=state)throw new InvalidOperationException("saturated layout diverges under low FX");
            if(facts.PaidHits==0 || facts.ChainHits==0 || maxMines>24 || maxLamps>18 || sim.V12Swords.Capacity!=12)
                throw new InvalidOperationException("saturated layout did not exercise bounded paid rule chain");
            Array.Sort(samples);
            GD.Print($"V12 BUILD STRESS synthetic low={low} simSteps={samples.Length} contacts={facts.PaidHits} links={facts.ChainHits} returns={facts.ReturnHits} steers={facts.SteerHits} peakFxSubset={maxFx} mines={maxMines} lamps={maxLamps} allocBPerStep={bytes/samples.Length} gen0={gcs} cpuWallP50ms={samples[1800]:F4} cpuWallP95ms={samples[3420]:F4} cpuWallP99ms={samples[3564]:F4}");
        }
    }

    private static void Play(SwordSchool school,string policy,string directory)
    {
        const int seed=97;var chooser=new Random(441);
        var run=V12Run.Begin(new(),seed,school,new V12MetaStore(directory));var s=run.Sim;var w=s.World;
        var choices=new List<int>();int formed=-1,evolved=-1,cross=-1,manualCommands=0,after=0,guard=0;
        float hpLost=0,minHp=w.Hero.Hp;double moved=0;var timer=Stopwatch.StartNew();
        while(run.Clock.Phase is V12Phase.Fighting or V12Phase.Resting)
        {
            if(++guard>60*60*35)throw new InvalidOperationException("did not reach terminal phase in 35min: "+policy);
            if(run.Clock.CanSave)
            {
                var g=run.Growth;var m=w.Manual;
                while(g.Pending>0)
                {
                    if(!run.CommitGrowth(()=>g.OpenRewards(V12GrowthService.Catalog(m,g))))throw new InvalidOperationException(run.Error);
                    var rows=g.Offer!.Rows;
                    int id=policy switch {
                        "random"=>rows[chooser.Next(rows.Length)],
                        "cross"=>rows.FirstOrDefault(i=>InkCards.IsCard(i)&&InkCards.School(i)!=school&&m.RankOf(i)==0,rows[0]),
                        _=>rows[0]};
                    if(!run.CommitGrowth(()=>V12GrowthService.Choose(g,s,id)))throw new InvalidOperationException(run.Error);
                    choices.Add(id);
                    if(cross<0 && InkCards.IsCard(id)&&InkCards.School(id)!=school)cross=run.Clock.CompletedWaves;
                    if(formed<0&&s.BuildAutoReady)formed=run.Clock.CombatTicks;
                    if(evolved<0&&Enumerable.Range(0,InkCards.CardCount).Any(m.IsEvolved))evolved=run.Clock.CompletedWaves;
                }
                g.Close();
                if(!run.Advance(false))throw new InvalidOperationException(run.Error);
                continue;
            }
            var f=policy=="manual"||formed<0?V12Replay.Act(run,guard):default;
            bool has=f.LightPressed||f.HeavyPressed||f.FlyingPressed||f.DashPressed||f.UltPressed||f.Move!=Vector2.Zero;
            if(has){manualCommands++;if(formed>=0)after++;}
            var pos=w.Hero.Pos;float hp=w.Hero.Hp;run.Step(1d/60,f);
            hpLost+=Math.Max(0,hp-w.Hero.Hp);minHp=Math.Min(minHp,w.Hero.Hp);
            moved+=pos.DistanceTo(w.Hero.Pos);
        }
        var facts=run.Facts;
        GD.Print($"V12 BUILD POLICY seed={seed} school={school} policy={policy} result={run.Clock.Phase} quickSeconds={run.Clock.CombatTicks/60f:F1} inputFrames={manualCommands} after={after} formedSeconds={(formed<0?-1:formed/60f):F1} crossWave={cross} evolvedWave={evolved} movePx={moved:F0} minHP={minHp:F1} hpSpent={hpLost:F1} returns={facts.ReturnHits} steers={facts.SteerHits} links={facts.ChainHits} kills={facts.Kills} choices={string.Join(',',choices)} wall={timer.Elapsed.TotalSeconds:F2}");
        if(policy!="manual"&&formed>=0&&after!=0)throw new InvalidOperationException("automation required hidden combat input");
    }
}
