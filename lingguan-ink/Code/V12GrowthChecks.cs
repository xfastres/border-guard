using System;
using System.Linq;
using System.Text.Json;

namespace LingguanInk;

public static class V12GrowthChecks
{
    private static void Need(bool ok, string why)
    { if (!ok) throw new InvalidOperationException("V12 GROWTH: " + why); }

    public static void Run()
    {
        var strict=new V12GrowthRun(641);strict.RecordLevel(2);strict.SetSafe(true);
        Need(strict.OpenRewards(new[]{ new V12GrowthPick(13,999),new V12GrowthPick(99,999) }),
            "fallback offer not available after rejecting unknown IDs");
        Need(strict.Offer!.Rows.All(id=>id is V12GrowthRun.Sand or V12GrowthRun.Tonic or V12GrowthRun.Intent),
            "unknown future catalog IDs were exposed as actual choices");
        var savedStrict=strict.Capture();
        bool Rejects(V12GrowthState state)
        {try {V12GrowthRun.Restore(state);return false;} catch(System.IO.InvalidDataException){return true;}}
        Need(Rejects(savedStrict with {Offer=savedStrict.Offer! with {Rows=[13,14,15]}}),
            "a fake reward hand supersedes a recoverable mirror");
        Need(Rejects(savedStrict with {Excluded=[99]}),"unknown excluded card survived restore");
        Need(Rejects(savedStrict with {Offer=savedStrict.Offer! with {Major=true}}),
            "checkpoint accepted a breakthrough without real earned levels or witnesses");
        var runSim=new CombatSimulation();
        var book=runSim.World.Manual;book.BeginCards(SwordSchool.Thunder);
        Need(V12BuildBook.Acquire(book,6),"fixture could not learn cross-school card");
        V12GrowthRun? reserved=null;
        for(int seed=0; seed<200 && reserved==null; seed++)
        {
            var test=new V12GrowthRun(seed);
            test.RecordLevel(2);test.SetSafe(true);test.OpenRewards(V12GrowthService.Catalog(book));
            if(test.Offer!.Rows.Contains(11))reserved=test;
        }
        Need(reserved!=null,"no legitimate active-school surprise appeared");
        var frozen=reserved!;
        frozen.Close();
        Need(book.MoveCard(6,null) && !book.CanAcquire(11),"normal live eligibility should not treat reserve as equipped");
        var loaded=V12GrowthRun.Restore(frozen.Capture());loaded.SetSafe(true);
        Need(loaded.OpenRewards(V12GrowthService.Catalog(book)) && loaded.Offer!.Rows.Contains(11) &&
             V12GrowthService.OfferBlockReason(book,11)=="" && V12GrowthService.Choose(loaded,runSim,11) && book.RankOf(11)==1,
             "legitimately displayed surprise cannot be claimed after safe reload and slot-only rearrangement");
        var g = new V12GrowthRun(935);
        var pool = Enumerable.Range(0, 10).Select(i => new V12GrowthPick(i, i==2 ? 10:1, i==9)).ToArray();
        bool attempted = false;
        Need(!g.OpenRewards(pool), "cannot summon unearned choices");
        Need(g.RecordLevel(2) == V12GrowthAdvance.Choice && g.RecordLevel(2) == V12GrowthAdvance.None, "paid level only once");
        Need(!g.OpenRewards(pool) && !g.Choose(2, _ => {attempted=true; return true;}) && !attempted && !g.Paused, "battle clocks and inventory remain untouched");
        Need(g.RecordLevel(3) == V12GrowthAdvance.Natural && g.Pending==1 && g.RecordLevel(5)==V12GrowthAdvance.None, "no fabricated gaps");
        g.SetSafe(true);
        Need(g.OpenRewards(pool) && g.Paused && g.Offer is {Rows.Length:3} && g.Offer.Rows[0]==2 && g.Offer.Rows.Distinct().Count()==3, "build support, random, three different");
        var a=g.Offer!.Rows.ToArray(); int pity=g.Misses; uint rng=g.Capture().Rng;
        g.Close(); g.SetSafe(false); g.SetSafe(true);
        Need(g.OpenRewards(pool) && g.Offer!.Rows.SequenceEqual(a) && g.Misses==pity && rng==g.Capture().Rng, "defer and later break cannot redraw");
        Need(g.Refresh(pool) && !g.Refresh(pool) && g.Misses<=pity, "one free refresh, no extra miss");
        var newRows=g.Offer!.Rows;
        Need(g.Banish(pool,newRows[0]) && !g.Offer!.Rows.Contains(newRows[0]) && g.Offer.Rows.Distinct().Count()==3 && g.ExclusionsRemaining==1,"replace selected row in place");
        var save=JsonSerializer.Serialize(g.Capture());
        var restored=V12GrowthRun.Restore(JsonSerializer.Deserialize<V12GrowthState>(save)!);
        Need(!restored.Paused && !restored.OpenRewards(pool),"restore never auto-opens reward, nor allows unsafe claiming");
        restored.SetSafe(true); Need(restored.OpenRewards(pool) && restored.Offer!.Refreshed && !restored.Refresh(pool),"refresh bound to offer in restored run");
        Need(restored.Offer!.Rows.SequenceEqual(g.Offer!.Rows) && restored.Misses==g.Misses && restored.ExclusionsRemaining==1,"RNG and row snapshots persisted");
        int id=restored.Offer.Rows[1];
        Need(!restored.Choose(id,_=>false) && restored.Pending==1,"failed downstream grant cannot consume");
        int grants=0;
        Need(restored.Choose(id,_=>{grants++;return true;}) && !restored.Choose(id,_=>{grants++;return true;}) && grants==1 && restored.Pending==0,"idempotent choice");
        g = new V12GrowthRun(41); bool observedHard=false; bool noRare=false;
        var scarce=pool.Where(x=>!x.Surprise).Take(1).ToArray();
        g.RecordLevel(2);g.SetSafe(true);Need(g.OpenRewards(scarce) && g.Offer!.Rows.Length==3 && g.Misses==0,"fallbacks keep three genuine choices when no rare qualifies");
        g.Close();
        for(int seed=0;seed<200 && !observedHard;seed++)
        {
            var t=new V12GrowthRun(seed); t.SetSafe(true);
            for(int level=2;level<800;level++)
            {
                if(t.RecordLevel(level)!=V12GrowthAdvance.Choice)continue;
                int before=t.Misses;
                if(before==8 && !noRare)
                {
                    Need(t.OpenRewards(scarce) && t.Misses==8 && t.Skip(),"absence of qualified surprise preserves hard pity");noRare=true; continue;
                }
                Need(t.OpenRewards(pool),"earned choice");
                if(before==8) {Need(t.Offer!.Rows.Contains(9) && t.Misses==0,"hard pity on presentation, not just selection");observedHard=true;}
                Need(t.Skip(),"spend chance once");
            }
        }
        Need(observedHard && noRare,"actually reached hard pity and ineligible case");
        var full=new V12GrowthRun(4); full.SetSafe(true);
        foreach(string rule in new[]{"回剑接斩","钉驻","折返"}) full.Witness(rule);
        for(int n=2;n<=31;n++)
            if(full.RecordLevel(n)==V12GrowthAdvance.Choice)
            {
                Need(full.OpenRewards(pool),"earned offer");
                Need(full.Choose(full.Offer!.Rows[0],_=>true),"active decision");
            }
        Need(full.LevelsGained==30 && full.NaturalCount==15 && full.Resolved==15 && full.Breakthroughs==3,"30 growths total; 15 active including 3 breakthroughs, not additive");
        var quiet=new V12GrowthRun(4);quiet.SetSafe(true);
        for(int n=2;n<=31;n++) if(quiet.RecordLevel(n)==V12GrowthAdvance.Choice){quiet.OpenRewards(pool);quiet.Choose(quiet.Offer!.Rows[0],_=>true);}
        Need(quiet.Breakthroughs==0,"no invented combat discoveries");
    }
}
