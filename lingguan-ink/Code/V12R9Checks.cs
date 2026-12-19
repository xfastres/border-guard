using System;
using System.IO;
using System.Linq;
using Godot;

namespace LingguanInk;

internal static class V12R9Checks
{
    private static void Need(bool yes,string why)
    { if(!yes) throw new InvalidOperationException("V12 R9 "+why); }

    internal static void VerifyVigil()
    {
        const int reward=InkMetaRewardPool.VigilReward;
        var sim=new CombatSimulation();
        var clock=new V12SessionClock();
        sim.V12Configure(clock,10);
        clock.Begin();
        var manual=sim.World.Manual;
        manual.BeginCards(SwordSchool.Lantern);
        var g=new V12GrowthRun(10,true);
        for(int level=2;level<=6;level++) g.RecordLevel(level);
        Need(V12BuildBook.Acquire(manual,7) && !V12GrowthService.Catalog(manual,g).Any(x=>x.Id==reward),"Vigil leaked before level seven");
        g.RecordLevel(7);
        Need(V12GrowthService.Catalog(manual,g).Any(x=>x.Id==reward)
            && !V12GrowthService.Catalog(manual,new V12GrowthRun(10)).Any(x=>x.Id==reward),"Vigil catalog activation");
        g.SetSafe(true);
        Need(g.OpenRewards(V12GrowthService.Catalog(manual,g)) && g.Offer?.Rows[2]==reward,"qualified seed did not offer Vigil");
        var before=g.Capture();
        Need(V12GrowthService.Choose(g,sim,reward) && g.VigilState==1 && sim.World.FireRings.Count==0,"Vigil was consumed during the safe period");
        g.RestoreTransaction(before,V12GrowthPage.Rewards);
        Need(g.VigilState==0 && g.Offer?.Rows[2]==reward,"aborted claim failed to restore the option");
        Need(V12GrowthService.Choose(g,sim,reward),"retry of the original Vigil reward failed");
        g=V12GrowthRun.Restore(g.Capture());
        Need(g.VigilState==1 && !V12GrowthService.TryIgniteVigil(g,sim),"Vigil lost its arm state or fired with no enemy");
        var enemy=new EnemyState{Id=91883,Kind=EnemyKind.Boss,Hp=10000,MaxHp=10000,Radius=24,
            Pos=sim.World.Hero.Pos+Vector2.Right*90,AttackCooldown=999};
        sim.World.Enemies.Add(enemy);
        sim.World.Hero.Hp=50;
        Need(V12GrowthService.TryIgniteVigil(g,sim) && g.VigilState==2 && sim.World.FireRings.Count==1,
            "qualifying enemy failed to ignite the kept lamp once");
        for(int i=0;i<30;i++) sim.Step(1.0/60,default);
        Need(sim.World.Hero.Hp>50 && sim.Meter.Damage[(int)HitSource.Ring]>0,"Vigil did not really heal and damage");
        g=V12GrowthRun.Restore(g.Capture());
        Need(g.VigilState==2 && !V12GrowthService.TryIgniteVigil(g,sim),"Vigil could ignite again after restoring the used state");
        GD.Print("V12 VIGIL PASS | eligible roll → approved claim → rest restore → paid burn + healing → once only");
    }

    internal static void VerifyLegacyCopy(string location)
    {
        string source=Path.Combine(location,"separate-prototype-fixture");
        string target=Path.Combine(location,"candidate-fixture");
        var old=new InkMetaStore(source);
        var original=new CombatSimulation();
        original.World.Manual.BeginCards(SwordSchool.Thunder);
        var captured=InkGame.CaptureInkBuild(original);
        var played=new InkRunResult(Guid.NewGuid(),InkRunOrigin.Interactive,DateTimeOffset.UnixEpoch.AddDays(1),
            true,1,"thunder",12,2,4,30,0,captured.Build,[..captured.Learned,"old-foreign"],[new("net",1,1,30,30)],
            [..captured.PendingEvolutions,"untouched-note"]);
        Need(old.TryRecord(played).State==InkMetaWriteState.Saved,"legacy copy fixture failed");
        var candidate=new V12MetaStore(target);
        Need(!candidate.ImportLegacyCopy() && !File.Exists(candidate.SavePath),"default entry searched outside candidate");
        string copy=Path.Combine(target,V12MetaStore.LegacyImportCopyFile);
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        byte[] bytes=File.ReadAllBytes(old.SavePath);
        File.WriteAllBytes(copy,bytes);
        Need(candidate.ImportLegacyCopy() && candidate.Profile.LegacyImported && candidate.Profile.Wins==1 &&
            candidate.Profile.Materials==0 && candidate.Profile.CoreHits==0,"copied archive did not preserve history-only boundary");
        Need(!candidate.ImportLegacyCopy() && candidate.Profile.History.Single().Id==played.Id &&
            bytes.SequenceEqual(File.ReadAllBytes(old.SavePath)) && bytes.SequenceEqual(File.ReadAllBytes(copy)),
            "copy import rewrote source bytes or was duplicable");
        Need(candidate.Profile.LearnedVerses.SequenceEqual(new[]{"card-3","old-foreign"}),
            "real legacy recorder alias not normalized at import; unknown data must survive");
        var savedHistorical=candidate.Profile.History.Single();
        Need(savedHistorical.BuildSummary.Contains("light/verse-3",StringComparison.Ordinal) &&
            V12ArchiveVerses.DisplayBuild(savedHistorical.BuildSummary)=="发剑：引雷 1 重" &&
            V12ArchiveVerses.DisplayEvolution(savedHistorical.PendingEvolution)=="untouched-note · 引雷" &&
            V12ArchiveVerses.DisplayBuild("flying/verse-5×2 · heavy/unknown×3")=="御剑：伏雷 2 重 · heavy/unknown×3",
            "archive must project known slots and card IDs without rewriting unknown history");
        var reserve=new V12GrowthRun(97);reserve.RecordLevel(2);reserve.SetSafe(true);
        Need(reserve.OpenRewards([]) && reserve.Offer is {} fallback && fallback.Rows.All(id=>!reserve.CanBanish(id)),
            "fallback recovery rewards must stay non-excludable");
        static void AddFormerAlias(string path)
        {
            var root=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            root["profile"]!["learnedVerses"]=new System.Text.Json.Nodes.JsonArray(
                "card-3","verse-3","old-foreign");
            File.WriteAllText(path,root.ToJsonString());
        }
        AddFormerAlias(candidate.SavePath);AddFormerAlias(candidate.SavePath+".bak");
        string untouched=File.ReadAllText(candidate.SavePath);
        candidate=new V12MetaStore(target);
        Need(candidate.Profile.LearnedVerses.SequenceEqual(new[]{"card-3","old-foreign"}) &&
            File.ReadAllText(candidate.SavePath)==untouched,
            "already-imported archive aliases not deduplicated on read, or read rewrote disk");
        var subsequent=V12Run.Begin(new(),97,SwordSchool.Thunder,candidate);
        for(int i=0;i<6000 && subsequent.Clock.Phase==V12Phase.Fighting;i++)subsequent.Step(1d/60,default);
        Need(subsequent.Clock.Phase==V12Phase.Defeat && new V12MetaStore(target).Profile.LearnedVerses
            .SequenceEqual(new[]{"card-3","old-foreign"}),"next real expedition split a card back into two aliases");
        GD.Print("V12 LEGACY COPY PASS | actual recorder → copy-only import → old alias and true new defeat retain one card plus unknown entry");
    }
}
