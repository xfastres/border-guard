using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace LingguanInk;

internal static class V12MetaFinaleChecks
{
    private static void Need(bool ok,string why){if(!ok)throw new InvalidOperationException("R18 finale: "+why);}
    private static void Route(string path,bool early,int seed,V12MetaGain expected,bool noInput=false)
    {
        var s=new V12MetaStore(path);
        int oldWins=(int)s.Profile.Wins,oldBank=s.Profile.BankedWaves, oldMats=s.Profile.Materials, oldCult=s.Profile.Cultivation;
        var run=V12Run.Begin(new(),seed,SwordSchool.Thunder,s);
        var id=s.Active!.Id;
        var sim=run.Sim;
        const int cap=60*60*28;
        for(int tick=0;tick<cap;tick++)
        {
            if(run.Clock.Phase is V12Phase.Victory or V12Phase.Defeat)break;
            if(run.Clock.CanSave)
            {
                var book=sim.World.Manual;
                while(run.Growth.Pending>0 && run.Growth.OpenRewards(V12GrowthService.Catalog(book,run.Growth)))
                {
                    int choice=run.Growth.Offer!.Rows[0];
                    Need(run.CommitGrowth(()=>V12GrowthService.Choose(run.Growth,sim,choice)),"earned reward write "+run.Error);
                }
                run.Growth.Close();
                Need(run.Advance(early&&sim.V12TideCanChallenge),"earned advance "+run.Error);
            }
            else run.Step(1d/60,noInput?default:V12Replay.Act(run,tick));
        }
        var fresh=new V12MetaStore(path);
        var receipt=fresh.Profile.History.FirstOrDefault() ?? throw new InvalidOperationException("R18 finale: missing real receipt: "+run.Error);
        Need(run.Clock.Phase==(noInput?V12Phase.Defeat:V12Phase.Victory) && receipt.Id==id&&fresh.Active==null,
            $"real route failed: seed={seed}, early={early}, phase={run.Clock.Phase}, wave={sim.V12TideWave}: {run.Error}");
        int waves=noInput?0:early?5:15;
        Need(receipt.Waves==waves && receipt.Won==!noInput && receipt.RetainedGain==expected &&
             fresh.Profile.BankedWaves==oldBank+Math.Max(0,waves-1) &&
             fresh.Profile.Materials-oldMats==expected.Materials && fresh.Profile.Cultivation-oldCult==expected.Cultivation &&
             fresh.Profile.Wins==oldWins+(noInput?0:1) && run.Finish() &&
             !fresh.FinishRun(id,!noInput,run.Facts,"","",completedWaves:waves),
             "real settlement, reload, or duplicate did not agree with the ledger");
        GD.Print($"R18 FINALE REAL | seed={seed} early={early} waves={waves} priorWins={oldWins} elapsed={run.Clock.CombatTicks/60f:F2}s kept={expected.Materials}/{expected.Cultivation}");
    }

    private static void Concurrent(string dir)
    {
        var s=new V12MetaStore(dir);
        Need(s.BeginRun(97,SwordSchool.Thunder,out var id),"concurrent ticket");
        var none=V12MetaEvidence.Empty;
        for(int wave=1;wave<=4;wave++)Need(s.SaveSafe(id,wave,wave-1,"{}",none),"banked before concurrent finalize");
        var boss=none with{Kills=1,BossKills=1};
        var first=new V12MetaStore(dir);var second=new V12MetaStore(dir);
        bool a=false,b=false;
        Parallel.Invoke(()=>a=first.FinishRun(id,true,boss,"","",4,5),()=>b=second.FinishRun(id,true,boss,"","",4,5));
        Need(a!=b&&s.Reload()&&s.Active==null&&s.Profile.Wins==1&&s.Profile.Materials==38&&s.Profile.Cultivation==28,
            "concurrent terminal settlement granted twice or failed both writes");
        // The missed route count retains old compatible behaviour, never the new full reward.
        Need(s.BeginRun(44,SwordSchool.Thunder,out var legacy),"legacy ticket");
        for(int wave=1;wave<=14;wave++)Need(s.SaveSafe(legacy,wave,wave-1,"{}",none),"legacy banked wave");
        Need(s.FinishRun(legacy,true,boss,"","",expectedRevision:14) &&
            s.Profile.History[0].RetainedGain==new V12MetaGain(147,117),"missing final count issued modern full-route bonus");
    }

    internal static void Run(string parent)
    {
        string path=Path.Combine(parent,"modern-finale");
        var clean=new V12MetaStore(path);
        Need(clean.FinaleQuote(true)==new V12MetaGain(8,6)&&clean.FinaleQuote(false)==new V12MetaGain(48,34),"fresh quote");
        Route(path,false,97,new(0,0),noInput:true);
        Route(path,true,97,new(38,28));
        Need(new V12MetaStore(path).FinaleQuote(true)==new V12MetaGain(0,0),"returning early quote");
        Route(path,true,441,new(30,22));
        Route(path,false,97,new(187,145));
        Concurrent(Path.Combine(parent,"finishing-lock"));
    }
}
