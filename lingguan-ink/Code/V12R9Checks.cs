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
        var played=new InkRunResult(Guid.NewGuid(),InkRunOrigin.Interactive,DateTimeOffset.UnixEpoch.AddDays(1),
            true,1,"thunder",12,2,4,30,0,[],["引雷"],[new("net",1,1,30,30)],[]);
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
        GD.Print("V12 LEGACY COPY PASS | explicit isolated copy → archive once; no source writes or invented wave power");
    }
}
