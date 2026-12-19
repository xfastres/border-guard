using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Godot;

namespace LingguanInk;

internal static class V12Replay
{
    private const double Dt = 1d / 60;
    internal static void Run()
    {
        var path = Path.Combine(Path.GetTempPath(), "lingguan-v12-replay-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try
        {
            VerifyLanternResume(Path.Combine(path, "lantern-continuity"));
            V12R9Checks.VerifyVigil();
            V12R9Checks.VerifyLegacyCopy(Path.Combine(path,"legacy-copy"));
            VerifyCompetingSession(Path.Combine(path, "concurrent"));
            VerifyWitnessPreserved(Path.Combine(path, "witness"));
            VerifyInscriptionBoundary(Path.Combine(path, "inscription"));
            var failures = new List<string>();
            Outcome? baselineThunder = null;
            foreach (var school in Enum.GetValues<SwordSchool>())
            {
                var verdict = Play(Path.Combine(path, school.ToString()), 97, school, auto:true, low:false, resume:true);
                if (school==SwordSchool.Thunder) baselineThunder=verdict;
                if (verdict.Result != V12Phase.Victory || verdict.AutoAfter < 0 || verdict.PaidAuto <= 0 ||
                    verdict.ActionsAfterAuto != 0 || verdict.Seconds < 1200 || verdict.Seconds > 1800 ||
                    verdict.Levels is <25 or >35 || verdict.Choices is <12 or >18 || verdict.Breaks is <2 or >3)
                    failures.Add("完整自动路线：" + verdict);
            }
            var uninterrupted = Play(Path.Combine(path, "uninterrupted"),97,SwordSchool.Thunder,auto:true,low:false,resume:false);
            if (baselineThunder?.Gameplay != uninterrupted.Gameplay) failures.Add("波末加载改变后续同种子结果：" + uninterrupted.Gameplay);
            var ordered = Play(Path.Combine(path, "ordered-ui-input"),97,SwordSchool.Thunder,auto:true,low:false,resume:false,ordered:true);
            if (ordered.Result!=V12Phase.Victory || ordered.ActionsAfterAuto!=0 || ordered.PaidAuto<=0)
                failures.Add("有序输入路径没有从真实发剑和领牌进入可持续自动：" + ordered);
            else GD.Print("V12 ORDERED FULL PASS | command path → 15 tides, autonomous after earned formation");
            var on = Play(Path.Combine(path, "active"), 97, SwordSchool.Thunder, auto:false, low:false, resume:false);
            var off = Play(Path.Combine(path, "low"), 97, SwordSchool.Thunder, auto:false, low:true, resume:false);
            if (on.Result != V12Phase.Victory || off.Result != V12Phase.Victory)
                failures.Add("手动对照至少一局未通关");
            if (on.Gameplay != off.Gameplay) failures.Add("低特效改变游戏行为");
            var lossStore = new V12MetaStore(Path.Combine(path, "defeat"));
            var lose = V12Run.Begin(new(), 441, SwordSchool.ReturnEdge, lossStore);
            for (int i=0;i<60*210 && lose.Clock.Phase==V12Phase.Fighting;i++) lose.Step(Dt, default);
            if (lose.Clock.Phase != V12Phase.Defeat || lossStore.Profile.Runs!=1 || lossStore.Profile.Wins!=0)
                failures.Add("零输入未成型败局： " + lose.Clock.Phase);
            else GD.Print($"V12 DEFEAT seconds={lose.Facts.ActiveSeconds} banked={lossStore.Profile.BankedWaves}");
            var bankStore = new V12MetaStore(Path.Combine(path, "banked-defeat"));
            var bankRun = V12Run.Begin(new(), 97, SwordSchool.Thunder, bankStore);
            for (int i=0;i<60*120 && bankRun.Clock.Phase==V12Phase.Fighting;i++) bankRun.Step(Dt, Act(bankRun,i));
            Require(bankRun.Clock.CanSave && bankStore.Profile.BankedWaves==1, "no earned safe point before the loss case");
            int kept = bankStore.Profile.Materials;
            Require(bankRun.Advance(false), "defeat route did not leave banked safety");
            for (int i=0;i<60*180 && bankRun.Clock.Phase==V12Phase.Fighting;i++) bankRun.Step(Dt,default);
            Require(bankRun.Clock.Phase==V12Phase.Defeat && bankStore.Active==null && bankStore.Profile.BankedWaves==1 &&
                bankStore.Profile.Materials==kept && bankStore.Profile.Runs==1, "real defeat lost or repeated the prior wave receipt");
            var newRun=V12Run.Begin(new(),97,SwordSchool.Lantern,bankStore);
            Require(newRun.Sim.World.Hero.Level==1 && !newRun.Sim.BuildAutoReady && bankStore.Profile.Materials==kept &&
                newRun.Growth.Pending==0, "next run incorrectly inherited temporary power or lost materials");
            GD.Print("V12 CROSS-RUN PASS earned wave receipt retained through actual defeat; new run resets temporary growth");
            if (failures.Count>0) throw new InvalidOperationException(string.Join("\n", failures));
            GD.Print("V12 FULL REPLAY PASS");
        }
        finally { Directory.Delete(path, true); }
    }

    private static void VerifyLanternResume(string location)
    {
        var first = new V12MetaStore(location);
        var continued = V12Run.Begin(new(), 1, SwordSchool.Lantern, first);
        var view = new Vector2(800,450);
        continued.Sim.VisibleHalf = view;
        for (int i=0; i<60*120 && continued.Clock.Phase==V12Phase.Fighting; i++)
            continued.Step(Dt, i<200 ? default : Still(continued,i));
        Require(continued.Clock.CanSave && continued.Sim.World.Hero.Hp < continued.Sim.World.Hero.MaxHp,
            "lantern resume did not reach a real injured first break");
        string cloneA=location+"-resumed", cloneB=location+"-low";
        foreach (string dir in new[]{cloneA,cloneB})
        {
            Directory.CreateDirectory(dir);
            var target = new V12MetaStore(dir);
            File.Copy(first.SavePath,target.SavePath);
        }
        var resumed=Load(cloneA,false);
        // Verify a second deserialize/save cycle of the same safe state as well.
        var low=Load(cloneB,true);
        Require(low.Save(),low.Error);
        low=Load(cloneB,true);
        Require(continued.Advance(false)&&resumed.Advance(false)&&low.Advance(false),
            "lantern resume fixture could not advance after actual wave 1");
        for(int i=0;i<60*120 && continued.Clock.Phase==V12Phase.Fighting;i++)
        {
            foreach(var run in new[]{continued,resumed,low}) run.Step(Dt, Still(run,i));
            var a=continued.Sim.World.Hero;
            var b=resumed.Sim.World.Hero;
            var c=low.Sim.World.Hero;
            Require(a.Hp==b.Hp && a.Hp==c.Hp && a.Pos.IsEqualApprox(b.Pos) && a.Pos.IsEqualApprox(c.Pos) &&
                continued.Facts.Kills==resumed.Facts.Kills && continued.Facts.Kills==low.Facts.Kills,
                $"lantern sustain diverged at second tide tick {i+1}: HP {a.Hp}/{b.Hp}/{c.Hp}");
        }
        Require(continued.Clock.CanSave&&resumed.Clock.CanSave&&low.Clock.CanSave,
            "lantern resume did not complete genuine second tide");
        GD.Print("V12 LANTERN RESUME PASS | continuous vs resumed vs repeated resume with low FX, per-step HP/kills/position");
        V12Run Load(string dir,bool lowFx)
        {
            var run=V12Run.Resume(new(),new V12MetaStore(dir));
            run.Sim.VisibleHalf=view;
            run.Sim.World.LowVfx=lowFx;
            return run;
        }
        static InputFrame Still(V12Run run,int i)
        {
            var input=Act(run,i);
            return new InputFrame { AimDir=input.AimDir,AimWorld=input.AimWorld,
                LightPressed=input.LightPressed,LightHeld=input.LightHeld,HeavyPressed=input.HeavyPressed,
                RecallHeld=input.RecallHeld,
                FlyingPressed=input.FlyingPressed };
        }
    }

    private static void VerifyCompetingSession(string location)
    {
        var storeA = new V12MetaStore(location);
        var newer = V12Run.Begin(new(),97,SwordSchool.Thunder,storeA);
        for(int i=0;i<60*120 && newer.Clock.Phase==V12Phase.Fighting;i++)
            newer.Step(Dt,Act(newer,i));
        Require(newer.Clock.CanSave && storeA.Profile.BankedWaves==1, "concurrent probe did not earn a real wave");
        Require(newer.Growth.OpenRewards(V12GrowthService.Catalog(newer.Sim.World.Manual)) && newer.Save(), "could not bank first offer");
        var before = newer.Growth.Offer!;
        var originalFinds = newer.Discoveries;
        Require(originalFinds.Length>0, "concurrent probe failed to witness a real discovery");
        var old = V12Run.Resume(new(),new V12MetaStore(location));
        Require(old.Discoveries.SequenceEqual(originalFinds), "reload dropped current expedition discoveries");
        Require(newer.Growth.Refresh(V12GrowthService.Catalog(newer.Sim.World.Manual)) && newer.Save(), "fresh refresh write failed");
        var after = newer.Growth.Offer!;
        int revision = storeA.Active!.Revision;
        Require(after.Refreshed && (!before.Rows.SequenceEqual(after.Rows) || !before.Refreshed), "fixture did not change draft state");
        Require(old.Growth.OpenRewards(V12GrowthService.Catalog(old.Sim.World.Manual,old.Growth)),
            "stale case could not reopen already durable old offer");
        string oldChoice=System.Text.Json.JsonSerializer.Serialize(old.Growth.Capture());
        Require(!old.CommitGrowth(()=>old.Growth.Refresh(V12GrowthService.Catalog(old.Sim.World.Manual,old.Growth))) &&
            old.HasSaveConflict && old.Growth.Page==V12GrowthPage.Rewards &&
            System.Text.Json.JsonSerializer.Serialize(old.Growth.Capture())==oldChoice,
            "second session leaked a contradictory refresh after committing a newer one");
        Require(!old.Save() && !old.Save() && old.HasSaveConflict, "same stale run stole new revision on second save");
        var resumed = V12Run.Resume(new(),new V12MetaStore(location));
        Require(resumed.Growth.OpenRewards(V12GrowthService.Catalog(resumed.Sim.World.Manual)), "could not inspect kept offer");
        Require(resumed.Growth.Offer!.Rows.SequenceEqual(after.Rows) && resumed.Growth.Offer.Refreshed &&
                resumed.Discoveries.SequenceEqual(originalFinds) && storeA.Active.Revision==revision,
            "stale run changed newest outcome or discoveries");
        GD.Print("V12 CONCURRENT PASS stale Save twice denied, newest selection and discoveries retained");
    }

    private static void VerifyWitnessPreserved(string location)
    {
        var store=new V12MetaStore(location);
        var run=V12Run.Begin(new(),97,SwordSchool.Thunder,store);
        for(int i=0;i<60*120&&run.Clock.Phase==V12Phase.Fighting;i++)run.Step(Dt,Act(run,i));
        Require(run.Clock.CanSave && store.Active!.NewDiscoveries.Contains("return-thread") &&
            store.Active.NewDiscoveries.Contains("steer-weave"),"witness did not come from first wave contact");
        string actual=run.DescribeBook();
        Require(actual.Length>0 && run.Sim.World.Manual.MoveCard(InkCards.Starter(SwordSchool.Thunder),null) &&
            run.Advance(false),"witness test could not legally change course after wave");
        for(int i=0;i<60*120&&run.Clock.Phase==V12Phase.Fighting;i++)run.Step(Dt,default);
        Require(run.Clock.Phase==V12Phase.Defeat && store.Profile.History[0].BuildSummary.Length==0 &&
            store.BuildFacility("library") && store.Research("return-thread","接剑实证"),"real witness recall fixture failed");
        var fresh=new V12MetaStore(location);
        var saved=fresh.Profile.ArtPages["return-thread"];
        Require(saved.Exact && saved.Build==actual,"witness archive took terminal gear rather than paid-hit wave gear");
        for(int j=0;j<20;j++)
        {
            var loss=V12Run.Begin(new(),500+j,SwordSchool.Lantern,fresh);
            for(int i=0;i<60*40&&loss.Clock.Phase==V12Phase.Fighting;i++)loss.Step(Dt,default);
            Require(loss.Clock.Phase==V12Phase.Defeat,"witness history aging did not reach real defeat");
        }
        Require(!fresh.Profile.History.Any(h=>h.Id==saved.SourceRun) &&
            fresh.Research("steer-weave","迟来的折锋") && fresh.Profile.ArtPages["steer-weave"] is { Exact:true } older &&
            older.SourceRun==saved.SourceRun && older.Build==actual,"untitled real witness was lost once old recap aged out");
        GD.Print("V12 WITNESS FULL PASS | actual combat→changed equipment→defeat→archive→20 recaps later");
    }

    private static void VerifyInscriptionBoundary(string location)
    {
        var store = new V12MetaStore(location);
        // Isolated legal prior-history fixture. Both waves below are clean real battles.
        Require(store.BeginRun(19,SwordSchool.Thunder,out Guid id), "inscription history fixture");
        var prior = V12MetaEvidence.Empty with { PaidHits=119 };
        Require(store.SaveSafe(id,1,0,"{}",prior) && store.FinishRun(id,false,prior,"",""),
            "cannot record prior isolated tests");
        Require(store.BuildFacility("forge") && store.Forge("临界",SwordSchool.Thunder), "fixture forge");
        var run = V12Run.Begin(new(),97,SwordSchool.Thunder,store);
        for (int wave=1;wave<=2;wave++)
        {
            for (int i=0;i<60*160 && run.Clock.Phase==V12Phase.Fighting;i++)
            {
                run.Sim.World.Hero.Intent=0; // isolate the credit from existing stored sword energy
                run.Step(Dt, Act(run,i));
            }
            Require(run.Clock.CanSave, "could not earn first two actual waves");
            if (wave==1)
            {
                Require(run.Sim.World.Hero.Intent<18 && store.Profile.CoreTemper==1,"fixture did not cross threshold at wave 1");
                Require(run.Advance(false),run.Error);
            }
        }
        Require(run.Sim.World.Hero.Intent>=18,"crossing the temper threshold suppressed the first inscription credit");
        float paid=run.Sim.World.Hero.Intent;
        var resumed=V12Run.Resume(new(),new V12MetaStore(location));
        var cp=System.Text.Json.JsonSerializer.Deserialize<V12SafeSave>(store.Active!.StateJson);
        Require(resumed.Sim.World.Hero.Intent==paid && cp?.InscriptionApplied==true, "once-only receipt not persisted");
        GD.Print("V12 INSCRIPTION PASS threshold crossed between waves, credit applied once and restored");
    }

    internal static void EarnThunderForEntryCheck(string dir)
    {
        for(int attempt=0;attempt<2;attempt++)
        {
            var outcome=Play(dir,97,SwordSchool.Thunder,auto:true,low:false,resume:false,pursueNet:true);
            var store=new V12MetaStore(dir);
            var latest=store.Profile.History[0];
            Require(outcome.Result==V12Phase.Victory && latest.Facts.Rules.Contains("net") && store.Unlocks.VoltStarter,
                "paid-net victory fixture did not earn Volt: "+string.Join(",",latest.Facts.Rules));
            if(attempt==1)
                Require(!latest.NewDiscoveries.Contains("net") && store.RecapCopy(latest.Id).Links.Contains("九霄雷剑"),
                    "actual repeated net must show in recap, but must not be called a new discovery");
        }
        GD.Print("V12 REPEAT LINK PASS | two real paid-net victories, second recap distinguishes old link from discovery");
    }

    private sealed record Outcome(V12Phase Result, int Levels, int Choices, int Breaks, double Seconds,
        int AutoAfter, int PaidAuto, int ActionsAfterAuto, string Gameplay);

    private static Outcome Play(string dir, int seed, SwordSchool school, bool auto, bool low, bool resume, bool ordered=false, bool pursueNet=false)
    {
        var elapsed = Stopwatch.StartNew();
        var frameMs = new List<double>(120000);
        var store = new V12MetaStore(dir);
        long priorRuns=store.Profile.Runs;
        var run = V12Run.Begin(new(), seed, school, store);
        run.Sim.World.LowVfx = low;
        int autoAfter=-1, actionsAfterAuto=0, paidBeforeAuto=0, resumeCount=0;
        int previousWave = 0, restSteps = 0;
        double research = 0;
        for (int tick=0; tick<60*33*60; tick++)
        {
            var sim=run.Sim;
            if (run.Clock.Phase is V12Phase.Victory or V12Phase.Defeat) break;
            if (run.Clock.CanSave && run.Clock.CompletedWaves != previousWave)
            {
                previousWave = run.Clock.CompletedWaves;
                var clockBefore=run.Clock.RestTicks;
                int taken=0;
                while (run.Growth.Pending>0 && run.Growth.OpenRewards(V12GrowthService.Catalog(sim.World.Manual,run.Growth)))
                {
                    var offer=run.Growth.Offer!;
                    if (resume && resumeCount==0)
                    {
                        Require(run.Save(), run.Error);
                        var saved=store.Active!;
                        var freshStore=new V12MetaStore(dir);
                        var fresh=V12Run.Resume(new(), freshStore);
                        Require(fresh.Growth.OpenRewards(V12GrowthService.Catalog(fresh.Sim.World.Manual,fresh.Growth)), "reopen saved offer");
                        Require(fresh.Growth.Offer!.Rows.SequenceEqual(offer.Rows), "offer rerolled");
                        Require(saved.Wave==fresh.Clock.CompletedWaves && fresh.Clock.RestTicks==clockBefore &&
                                saved.Facts.Kills==fresh.Facts.Kills && store.Profile.BankedWaves==freshStore.Profile.BankedWaves,
                                "resumed clock/kill/ledger diverges");
                        run=fresh; store=freshStore; sim=run.Sim; sim.World.LowVfx=low; resumeCount++;
                    }

                    var book=sim.World.Manual;
                    bool needReturn=pursueNet && !book.EquippedCards(ActionSlot.Light).Any(id=>InkCards.School(id)==SwordSchool.ReturnEdge);
                    var choice = offer.Rows.OrderByDescending(id=> needReturn && id is 0 or 1 ? 10000 : ChoiceWeight(book,school,id)).First();
                    Require(V12GrowthService.Choose(run.Growth,sim,choice), "legal award could not be chosen");
                    if(needReturn && choice is 0 or 1)
                        Require(book.MoveCard(choice,ActionSlot.Light,0),"legal paid-net fixture did not slot its earned verse");
                    taken++;
                    Require(run.Save(), run.Error);
                }
                if (run.Growth.Shards>=3 && sim.World.Hero.Hp<85)
                    V12GrowthService.Breathe(run.Growth,sim.World.Hero);
                run.Growth.Close();
                Require(clockBefore==run.Clock.RestTicks, "research moved rest clock");
                if (auto && autoAfter<0 && sim.BuildAutoReady)
                {
                    autoAfter=run.Clock.CombatTicks/60;
                    paidBeforeAuto=run.Facts.PaidHits;
                }
                research += taken*1.5;
                GD.Print($"V12 WAVE school={school} low={low} autoCase={auto} wave={previousWave} active={run.Clock.CombatTicks/60d:F2} kills={run.Facts.Kills} level={sim.World.Hero.Level} choice={run.Growth.Resolved} major={run.Growth.Breakthroughs} hp={sim.World.Hero.Hp:F1} auto={sim.BuildAutoReady}");
            }

            var frame = run.Clock.Phase == V12Phase.Fighting && (!auto || autoAfter<0)
                ? Act(run, tick) : default;
            bool manual=frame.LightPressed||frame.LightHeld||frame.HeavyPressed||frame.RecallHeld||frame.FlyingPressed||frame.DashPressed||frame.UltPressed||frame.Move!=Vector2.Zero;
            if (autoAfter>=0 && manual) actionsAfterAuto++;
            if(ordered)frame=AsOrdered(frame,sim.World.Hero.Pos);
            if (run.Clock.CanSave) restSteps++;
            long ts=Stopwatch.GetTimestamp();
            run.Step(Dt, frame);
            frameMs.Add(Stopwatch.GetElapsedTime(ts).TotalMilliseconds);
        }
        var rec = store.Profile.History.FirstOrDefault();
        bool terminal=run.Clock.Phase is V12Phase.Defeat or V12Phase.Victory;
        if (terminal) Require(rec!=null && store.Profile.Runs==priorRuns+1 && store.Active==null, "terminal report not durably committed: " + run.Error);
        var sorted=frameMs.ToArray(); Array.Sort(sorted);
        double sec=(run.Clock.CombatTicks+restSteps)/60d;
        var stamp = $"{run.Clock.Phase}:{run.Clock.CombatTicks}:{run.Facts.Kills}:{run.Facts.PaidHits}:{run.Growth.Resolved}:{run.Growth.Breakthroughs}:{run.Sim.World.Hero.Hp:R}";
        GD.Print($"V12 ROUTE school={school} low={low} autoCase={auto} result={run.Clock.Phase} combat={run.Clock.CombatTicks/60d:F1} rest={restSteps/60d:F1} total={sec:F1} estimatedStudyExcluded={research:F1} credits={store.Profile.BankedWaves} autoAt={autoAfter} paidAfterAuto={run.Facts.PaidHits-paidBeforeAuto} manualAfterAuto={actionsAfterAuto} resumes={resumeCount} perfCPU_p95_ms={sorted[(int)(sorted.Length*.95)]:F3} wall={elapsed.Elapsed.TotalSeconds:F2} stamp={stamp}");
        return new(run.Clock.Phase,run.Growth.LevelsGained,run.Growth.Resolved,run.Growth.Breakthroughs,sec,
            autoAfter,run.Facts.PaidHits-paidBeforeAuto,actionsAfterAuto,stamp);
    }

    private static InputFrame AsOrdered(InputFrame f,Vector2 at)
    {
        Vector2 aim=f.AimWorld??(at+f.AimDir*300f);
        if(!f.LightPressed&&!f.HeavyPressed&&!f.FlyingPressed&&!f.DashPressed&&!f.UltPressed)
            return f with {SwordCommands=Array.Empty<V12SwordCommand>(),SwordRecallHeldSeconds=0};
        var commands=new List<V12SwordCommand>(5);
        if(f.LightPressed) commands.Add(new(ActionSlot.Light,f.FireAim??aim));
        if(f.HeavyPressed) commands.Add(new(ActionSlot.Heavy,f.RecallAim??aim));
        if(f.FlyingPressed) commands.Add(new(ActionSlot.Flying,f.SteerAim??aim));
        if(f.DashPressed) commands.Add(new(ActionSlot.Dash,f.DashAim??aim,f.DashMove??f.Move));
        if(f.UltPressed) commands.Add(new(ActionSlot.Ultimate,f.BurstAim??aim));
        return f with {LightPressed=false,HeavyPressed=false,FlyingPressed=false,DashPressed=false,UltPressed=false,
            SwordCommands=commands,SwordRecallHeldSeconds=0};
    }

    private static int ChoiceWeight(SwordManual book, SwordSchool starter, int card)
    {
        if (!InkCards.IsCard(card)) return card==V12GrowthRun.Tonic?1:0;
        int role = card%3, owned=book.RankOf(card);
        bool roleMissing = !Enumerable.Range(0,InkCards.CardCount).Any(i=>i%3==role && book.RankOf(i)>(role==1?1:0));
        return (roleMissing && role==1 ? 40 : roleMissing && role==2 ? 32 : 8) +
            (InkCards.School(card)==starter?4:0) + ((role==1&&owned==1)?6:0);
    }

    internal static InputFrame Act(V12Run run,int tick)
    {
        var sim=run.Sim; var h=sim.World.Hero; var rack=sim.V12Swords;
        var near=sim.World.Enemies.Where(e=>!e.Dead && e.Hp>0).MinBy(e=>e.Pos.DistanceSquaredTo(h.Pos));
        if (near==null) return default;
        var towards=(near.Pos-h.Pos).Normalized();
        float distance=near.Pos.DistanceTo(h.Pos);
        bool boss = near.Kind == EnemyKind.Boss;
        var move = distance<125 ? -towards.Rotated(.45f) : distance>430 ? towards : (tick/120%2==0?towards.Orthogonal():-towards.Orthogonal())*.72f;
        bool dodge=(near.TelegraphTimer > 0 && near.TelegraphTimer < .14f && distance<250) || distance<45;
        bool fire = rack.Ready > 0 && tick%6==0;
        bool steer = rack.Roaming>0 && tick%29==3;
        bool recall = (rack.Roaming>0 || rack.Anchored>0) && tick%41==25 && !steer;
        return new InputFrame {Move=move,AimDir=towards,AimWorld=near.Pos+towards*24,
            LightPressed=fire, HeavyPressed=recall,
            FlyingPressed=steer, DashPressed=dodge, UltPressed=(boss||sim.World.Enemies.Count>15)&&tick%17==0};
    }

    private static void Require(bool value,string msg)
    { if(!value) throw new InvalidOperationException("V12 replay: "+msg); }
}
