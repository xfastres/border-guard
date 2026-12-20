using System;
using System.IO;
using System.Linq;
using Godot;

namespace LingguanInk;

internal static class V12GrowthBanishChecks
{
    private static void Need(bool condition,string detail)
    { if(!condition)throw new InvalidOperationException("guided exclusion: "+detail); }

    internal static void Run()
    {
        string dir=Directory.CreateTempSubdirectory("ink-v12-guided-exclusion-").FullName;
        try
        {
            Verify(Path.Combine(dir,"1-top"),1,0);
            Verify(Path.Combine(dir,"97-top"),97,0);
            Verify(Path.Combine(dir,"1-second"),1,1);
            Verify(Path.Combine(dir,"97-third"),97,2);
            CheckReserve();
            GD.Print("V12 GUIDED EXCLUSION PASS | real first-wave seeds 1/97, other rows and persistence, random and fallback unchanged");
        }
        finally { Directory.Delete(dir,true); }
    }

    private static void Verify(string path,int seed,int row)
    {
        var store=new V12MetaStore(path);
        var run=V12Run.Begin(new(),seed,SwordSchool.ReturnEdge,store);
        for(int i=0;i<60*120 && run.Clock.Phase==V12Phase.Fighting;i++)
            run.Step(1d/60,V12Replay.Act(run,i));
        var g=run.Growth;
        var manual=run.Sim.World.Manual;
        Need(run.Clock.CanSave && run.Clock.CompletedWaves==1 && g.Pending>0,"earn the first offer by actual combat");
        Need(run.CommitGrowth(()=>g.OpenRewards(V12GrowthService.Catalog(manual,g))),run.Error);
        var before=g.Offer!;
        int choice=before.Rows[row];
        var prior=g.Capture();
        var eligible=V12GrowthService.Catalog(manual,g).Where(p=>!p.Surprise && !before.Rows.Contains(p.Id))
            .OrderBy(p=>p.Id).ToArray();
        Need(eligible.Length>1 && eligible.Select(x=>x.Priority).Distinct().Count()>1,"must offer high and low replacements");
        var replacements=row==0 ? eligible.Where(x=>x.Priority==eligible.Max(y=>y.Priority)).ToArray() : eligible;
        uint rng=prior.Rng;
        int expected=replacements[Next(ref rng,replacements.Length)].Id;
        Need(run.CommitGrowth(()=>g.Banish(V12GrowthService.Catalog(manual,g),choice)),run.Error);
        var after=g.Offer!;
        var saved=g.Capture();
        GD.Print($"V12 GUIDED EXCLUSION seed={seed} row={row+1} was={choice} actual={after.Rows[row]} expected={expected}");
        Need(after.Rows[row]==expected && after.Rows.Distinct().Count()==3 &&
            before.Rows.Where((_,i)=>i!=row).SequenceEqual(after.Rows.Where((_,i)=>i!=row)),
            $"seed {seed}, row {row+1}, paid exclusion got [{string.Join(',',after.Rows)}], expected {expected}");
        Need(saved.Rng==rng && before.Number==after.Number && before.Major==after.Major &&
            before.Refreshed==after.Refreshed && saved.Misses==prior.Misses && g.Pending>0 &&
            !g.CanBanish(choice) && g.ExclusionsRemaining==1,"exclusion spent, preserves this offer's other state");
        long revision=store.QuoteGeneration;
        var loadedStore=new V12MetaStore(path);
        var loaded=V12Run.Resume(new(),loadedStore);
        Need(loaded.Growth.OpenRewards(V12GrowthService.Catalog(loaded.Sim.World.Manual,loaded.Growth)) &&
            loaded.Growth.Offer!.Rows.SequenceEqual(after.Rows) && loaded.Growth.Capture().Rng==saved.Rng &&
            loaded.Growth.ExclusionsRemaining==1 && loadedStore.QuoteGeneration==revision,
            "reopen after restart neither rerolls the choice nor writes a new receipt");
    }

    private static void CheckReserve()
    {
        var g=new V12GrowthRun(1);
        g.SetSafe(true);g.RecordLevel(2);
        V12GrowthPick[] one=[new(0,1)];
        Need(g.OpenRewards(one),"single qualified candidate with two fallbacks");
        var before=g.Offer!;
        Need(before.Rows[0]==0&&g.Banish(one,0),"exclusion can fall back when no card is qualified");
        var after=g.Offer!;
        Need(after.Rows[0] is V12GrowthRun.Sand or V12GrowthRun.Tonic or V12GrowthRun.Intent &&
            after.Rows[1]==before.Rows[1]&&after.Rows[2]==before.Rows[2]&&after.Rows.Distinct().Count()==3,
            "reserve fallback must be available without duplicating rows");
    }

    // Independently project the existing unbiased draw from a captured state. The
    // two unguided replacements must keep their original pool, ID ordering and draw.
    private static int Next(ref uint rng,int size)
    {
        uint count=(uint)size,stop=unchecked(0u-count)%count;
        do {rng^=rng<<13;rng^=rng>>17;rng^=rng<<5;} while(rng<stop);
        return (int)(rng%count);
    }
}
