using System;
using System.IO;
using System.Text.Json.Nodes;
using Godot;

namespace LingguanInk;

internal static class V12MetaProofChecks
{
    private static void Need(bool ok,string why){if(!ok)throw new InvalidOperationException("checkpoint tutorial proof: "+why);}
    private static void Expect(V12Run r,bool paid)=>Need(r.Sim.V12ManualReturnProved==paid && r.Sim.V12ManualSteerProved==paid,
        paid?"real manual proofs lost":"manual proof created without a qualifying saved action");

    internal static void Run(string parent)
    {
        string first=Path.Combine(parent,"proof-start");
        var store=new V12MetaStore(first);
        var run=V12Run.Begin(new(),97,SwordSchool.Thunder,store);
        var initial=V12Run.Resume(new(),new V12MetaStore(first));
        Expect(initial,false);
        Need(initial.Clock.CompletedWaves==0 && store.Active is {Revision:0,Wave:0},"initial resume changed the fresh ticket");

        ClearFirst(run,true);
        Expect(run,true);
        var restoredStore=new V12MetaStore(first);
        var resumed=V12Run.Resume(new(),restoredStore);
        Expect(resumed,true);
        Need(resumed.Facts.ReturnHits==run.Facts.ReturnHits && resumed.Facts.SteerHits==run.Facts.SteerHits &&
             restoredStore.Profile.BankedWaves==1 && restoredStore.Profile.Materials==6,"tutorial fields changed the ledger");
        Need(resumed.Save(),"could not re-save proven flags");
        Expect(V12Run.Resume(new(),new V12MetaStore(first)),true);

        // Same genuine receipt, only omit the two keys as in the old JSON schema.
        string prior=Path.Combine(parent,"proof-prior-format");
        var older=new V12MetaStore(prior);
        Directory.CreateDirectory(prior);
        var archive=JsonNode.Parse(File.ReadAllText(restoredStore.SavePath))!;
        var active=archive["active"]!.AsObject();
        var checkpoint=JsonNode.Parse(active["stateJson"]!.GetValue<string>())!.AsObject();
        Need(checkpoint.Remove("ManualReturnProved") && checkpoint.Remove("ManualSteerProved"),"test must omit both new fields");
        active["stateJson"]=checkpoint.ToJsonString();
        string pre=archive.ToJsonString();
        File.WriteAllText(older.SavePath,pre);
        File.WriteAllText(older.SavePath+".bak",pre);
        var legacy=V12Run.Resume(new(),new V12MetaStore(prior));
        Expect(legacy,false);
        Need(File.ReadAllText(older.SavePath)==pre && legacy.Facts.ReturnHits>0 && legacy.Facts.SteerHits>0,
             "plain resume rewrote old format or discarded its authentic totals");
        Need(legacy.Save(),"could not write next old-format checkpoint");
        Expect(V12Run.Resume(new(),new V12MetaStore(prior)),false);

        // Real auto-paid wave; the legal loadout is supplied to exercise this path.
        string auto=Path.Combine(parent,"proof-auto");
        var dispatch=V12Run.Begin(new(),97,SwordSchool.Thunder,new V12MetaStore(auto));
        var book=dispatch.Sim.World.Manual;
        Need(V12BuildBook.Acquire(book,4) && V12BuildBook.Acquire(book,4) && V12BuildBook.Acquire(book,5) &&
             dispatch.Sim.BuildAutoReady,"isolated formed sword fixture");
        ClearFirst(dispatch,false);
        Need(dispatch.Facts.PaidHits>0 && dispatch.Facts.ReturnHits>0,"auto did not actually pay a return hit");
        Expect(dispatch,false);
        Expect(V12Run.Resume(new(),new V12MetaStore(auto)),false);
        var receipt=new V12MetaStore(auto).Active!;
        var raw=JsonNode.Parse(receipt.StateJson)!.AsObject();raw["ManualSteerProved"]=true;
        Need(!V12Run.ValidateCheckpoint(receipt with{StateJson=raw.ToJsonString(),
            Facts=receipt.Facts with{SteerHits=0}}),"true manual flag without any paid proof accepted");
        GD.Print($"V12 MANUAL PROOF SAVE PASS | seed=97 manual return={run.Facts.ReturnHits}/steer={run.Facts.SteerHits}; auto return={dispatch.Facts.ReturnHits}, no manual lesson; initial/old/re-save");
    }

    private static void ClearFirst(V12Run run,bool manual)
    {
        for(int n=0;n<60*180 && run.Clock.Phase==V12Phase.Fighting;n++)
        {
            var intent=V12Replay.Act(run,n);
            // The automatic fixture drives movement only, all blade actions are shared auto.
            run.Step(1d/60,manual?intent:new InputFrame{Move=intent.Move});
        }
        Need(run.Clock is {CanSave:true,CompletedWaves:1} && run.Error.Length==0,
             "did not earn a real first pause: "+run.Error);
    }
}
