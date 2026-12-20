using System;
using System.IO;
using System.Threading.Tasks;
using Godot;

namespace LingguanInk;

public partial class InkGame
{
    private async void V12CheckEntry()
    {
        string path = Path.Combine(Path.GetTempPath(), "lingguan-v12-entry-" + Guid.NewGuid().ToString("N"));
        try
        {
            V12CheckInputTimeline();
            InitV12Entry(path);
            await V12NextProcessFrame();
            Need(_v12Home.Active && _v12Store!.Profile.Runs == 0, "normal entry is clean courtyard");
            Need(!_ground.IsVisibleInTree() && !_actors.IsVisibleInTree() && !_danger.IsVisibleInTree(),
                "courtyard still rendering covered combat layers");
            await V12CheckStarterKeyboard(Path.Combine(path,"starter-keyboard"));
            Directory.CreateDirectory(path);
            using (var writeLock = File.Open(_v12Store!.SavePath + ".lock", FileMode.OpenOrCreate, System.IO.FileAccess.ReadWrite, FileShare.None))
            {
                V12PushKey(Key.R);
                V12PushKey(Key.Key2);
                await V12NextProcessFrame();
                Need(_v12EntryError && GetViewport().GuiGetFocusOwner() is Button, "failed start left no keyboard recovery");
                V12PushKey(Key.Escape);
                Need(_v12Home.Active && !_v12EntryError, "Esc did not dismiss the failed start screen");
            }
            V12PushKey(Key.R);
            await V12NextProcessFrame();
            Need(_v12Select && !_v12Home.Active && _v12Menu.Visible, "home -> starter via normal R");
            Need(_v12MenuBody.FindChild("ReturnStarter",true,false) is Button { Text: var returning } && returning.Contains("横移") &&
                _v12MenuBody.FindChild("ThunderStarter",true,false) is Button { Text: var thunder } && thunder.Contains("扎堆") &&
                _v12MenuBody.FindChild("LanternStarter",true,false) is Button { Text: var lantern } && lantern.Contains("火区"),
                "each beginner style needs a distinct next action before choosing");
            Need(!_v12NextButton!.IsVisibleInTree() && !_v12SaveButton!.IsVisibleInTree() && !_v12TrialButton!.IsVisibleInTree(),
                "rest commands leaked visibly onto the starter screen");
            Need(_v12MenuBody.FindChild("VoltStarter",true,false) is Button { Disabled:true },
                "clean save advertised an earned-only starter as available");
            V12PushKey(Key.Key4);
            Need(_v12Select && _v12Store!.Active==null, "locked starter hotkey bypassed the same gate as the button");
            V12PushKey(Key.Key2);
            await V12NextProcessFrame();
            Need(_v12 is { Practice: false, Starter: SwordSchool.Thunder } && Sim.V12TideWave == 1,
                "choose Thunder via actual _Input");
            Need(_ground.IsVisibleInTree() && _actors.IsVisibleInTree() && _danger.IsVisibleInTree(),
                "battlefield failed to reappear when combat opened");
            Need(_v12Store!.Active?.Wave == 0 && Sim.World.Manual.EquippedCardCount == 1 &&
                !Sim.BuildAutoReady, "one equipped starter and no spawn automation");
            var r = _v12!;
            V12PushKey(Key.G);
            V12PushKey(Key.Tab);
            await V12NextProcessFrame();
            Need(!r.Growth.Paused && r.Growth.Pending == 0, "reward controls denied during battle");
            float swordIntent = Sim.World.Hero.Intent;
            long priorAction = Sim.V12Swords.LastActionId;
            V12PushKey(Key.Q); // At this edge no sword has left the hand.
            V12PushKey(Key.J);
            await V12NextProcessFrame();
            Need(Sim.V12Swords.LastActionId == priorAction+1 && Sim.World.Hero.Intent == swordIntent,
                "same-frame Q before J must not spend or leapfrog the fire command");
            // Use the live scene's separate candidate store, but never fabricate a victory or payout.
            // Before the first safe point a restart restores the same seed and selected school.
            var checkpoint = _v12Store.Active!;
            V12EnterHome();
            await V12NextProcessFrame();
            V12PushKey(Key.R);
            await V12NextProcessFrame();
            Need(_v12 is { Starter: SwordSchool.Thunder } && _v12Store.Active!.Id == checkpoint.Id &&
                Sim.V12TideWave == 1 && Sim.World.KillCount == 0, "resume uses the same ticket, not a replacement");
            var active = _v12!;
            // Fast-forward the actual run, not a fake ready flag, then use the root scene's UI edges.
            for(int i=0; i<60*120 && active.Clock.Phase==V12Phase.Fighting && active.Growth.Pending==0; i++)
                active.Step(1d/60, V12Replay.Act(active,i));
            Need(active.Clock.Phase==V12Phase.Fighting && active.Growth.Pending>0, "first earned reward not observed during fight");
            await V12NextProcessFrame();
            Need(_v12Note.IsVisibleInTree() && _v12Note.Text.Contains("待领") &&
                _v12Note.Text.Contains("休整") && !active.Growth.Paused, "first earned reward has no nonmodal combat cue");
            for(int i=0; i<60*120 && active.Clock.Phase==V12Phase.Fighting; i++)
                active.Step(1d/60, V12Replay.Act(active,i));
            Need(active.Clock.CanSave, "normal entry did not earn its first break");
            await V12NextProcessFrame();
            string Snapshot() => System.Text.Json.JsonSerializer.Serialize(active.Growth.Capture());
            string initialDraft=Snapshot(), initialDisk=File.ReadAllText(_v12Store.SavePath);
            using (var rewardLock = File.Open(_v12Store.SavePath+".lock",FileMode.OpenOrCreate,
                       System.IO.FileAccess.ReadWrite,FileShare.None))
            {
                V12PushKey(Key.G);
                await V12NextProcessFrame();
                Need(active.Growth.Offer==null && !active.Growth.Paused && Snapshot()==initialDraft
                    && File.ReadAllText(_v12Store.SavePath)==initialDisk,
                    "first reveal leaked uncommitted cards or consumed RNG behind a write lock");
            }
            if (_v12GrowthHud.FindChild("OpenRewards",true,false) is not Button reward)
                throw new InvalidOperationException("R8 reward button not found");
            reward.GrabFocus();
            V12PushKey(Key.Enter);
            await V12NextProcessFrame();
            Need(active.Growth.Paused && !_v12Note.IsVisibleInTree(), "focused Enter did not open rewards without progressing safety or hiding the duplicate note");
            string bankedOffer=Snapshot(), bankedDisk=File.ReadAllText(_v12Store.SavePath);
            string bookBefore=System.Text.Json.JsonSerializer.Serialize(Sim.World.Manual.V12CaptureBuild());
            float hpBefore=Sim.World.Hero.Hp, intentBefore=Sim.World.Hero.Intent;
            using (var rewardLock=File.Open(_v12Store.SavePath+".lock",FileMode.OpenOrCreate,
                       System.IO.FileAccess.ReadWrite,FileShare.None))
            {
                foreach(string id in new[]{"Refresh","Exclude1","Take1","Skip"})
                {
                    var button=_v12GrowthHud.FindChild(id,true,false) as Button
                        ?? throw new InvalidOperationException("Missing reward test control "+id);
                    Need(!button.Disabled,"fixture reward control disabled "+id);
                    button.GrabFocus();
                    V12PushKey(Key.Enter);
                    await V12NextProcessFrame();
                    Need(Snapshot()==bankedOffer && active.Growth.Page==V12GrowthPage.Rewards &&
                        File.ReadAllText(_v12Store.SavePath)==bankedDisk &&
                        System.Text.Json.JsonSerializer.Serialize(Sim.World.Manual.V12CaptureBuild())==bookBefore &&
                        Sim.World.Hero.Hp==hpBefore && Sim.World.Hero.Intent==intentBefore,
                        "write lock changed committed cards/book/resource/phase for "+id);
                }
            }
            var refresh=_v12GrowthHud.FindChild("Refresh",true,false) as Button
                ?? throw new InvalidOperationException("missing Refresh after lock release");
            int priorRevision=_v12Store.Active!.Revision;
            refresh.GrabFocus();
            V12PushKey(Key.Enter);
            await V12NextProcessFrame();
            Need(active.Growth.Offer?.Refreshed==true && _v12Store.Active?.Revision==priorRevision+1,
                "refresh did not publish exactly one committed outcome after lock release");
            var fromDisk=V12Run.Resume(new CombatSimulation(),new V12MetaStore(path));
            Need(fromDisk.Growth.OpenRewards(V12GrowthService.Catalog(fromDisk.Sim.World.Manual,fromDisk.Growth)) &&
                System.Text.Json.JsonSerializer.Serialize(fromDisk.Growth.Capture())==Snapshot(),
                "crash/restart simulation did not preserve the revealed committed refresh");
            GD.Print("V12 REWARD VISIBILITY PASS | Main G → locked reveal; locked refresh/exclude/take/skip unchanged; unlock → one durable refresh");
            V12PushKey(Key.Escape);
            await V12NextProcessFrame();
            Need(!active.Growth.Paused && _v12Note.IsVisibleInTree(), "rest note did not return after closing the panel");
            int savedClock = active.Clock.RestTicks;
            V12PushKey(Key.P);
            Need(_v12 is { Practice: true } && !ReferenceEquals(_v12.Sim, active.Sim), "rest trial uses another simulation");
            Need(!_v12!.Sim.World.ManualOpen, "legacy menu freezes V1.2 trial");
            var trial = _v12;
            for (int i=0; i<240; i++) trial.Step(1d/60, V12Replay.Act(trial,i));
            Need(trial.TrialResult.Issued>1 && trial.Facts.PaidHits>0, "trial never delivered real command or paid hit");
            await V12NextProcessFrame();
            Need(_v12Note.Text.Contains("不产试印") && _v12Note.Text.Contains("返回休整"),
                "rest trial obscures the return path or implies a home reward");
            Need(active.Clock.RestTicks == savedClock, "rest clock moved during trial");
            V12PushKey(Key.Escape);
            Need(ReferenceEquals(active,_v12) && _v12!.Clock.RestTicks==savedClock, "return did not restore original break");
            GD.Print("V12 REST TRIAL PASS | earned wave → isolated practice → same live rest clock and ticket");
            GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
            V12PushKey(Key.Enter);
            Need(active.Clock.Phase==V12Phase.Fighting,"unclaimed Enter did not start next wave");
            using (var terminalLock=File.Open(_v12Store!.SavePath+".lock",FileMode.OpenOrCreate,System.IO.FileAccess.ReadWrite,FileShare.None))
            {
                for (int i=0; i<60*120&&active.Clock.Phase==V12Phase.Fighting;i++) active.Step(1d/60,default);
                Need(active.Clock.Phase==V12Phase.Defeat && active.Error.Length>0,"terminal conflict fixture failed to see transient lock");
                await V12NextProcessFrame();
            }
            var competing=V12Run.Resume(new CombatSimulation(),new V12MetaStore(path));
            Need(competing.Save(),"could not advance authentic competing safe-point revision");
            V12PushKey(Key.R);
            await V12NextProcessFrame();
            Need(active.HasSaveConflict && GetViewport().GuiGetFocusOwner() is Button reload &&
                reload.Text=="重载最近安全点","settlement retry did not replace stale failure with a reachable reload");
            V12PushKey(Key.R);
            await V12NextProcessFrame();
            var latest=_v12 ?? throw new InvalidOperationException("conflicting settlement did not reload");
            Need(latest.Clock.CanSave && latest.Clock.CompletedWaves==1 && _v12Store.Profile is {Materials:6,Cultivation:4},
                "terminal recovery did not return to exact durable checkpoint");
            GD.Print("V12 TERMINAL RECOVERY PASS | temporary lock → stale revision → active reload, no duplicate payout");
            GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
            V12PushKey(Key.Enter);
            for (int i = 0; i < 60 * 120 && latest.Clock.Phase == V12Phase.Fighting; i++)
                latest.Step(1d/60, default);
            Need(latest.Clock.Phase == V12Phase.Defeat, "normal resume with no commands did not reproduce defeat");
            await V12NextProcessFrame();
            bool found = false;
            foreach (Node child in _v12MenuBody.GetChildren())
                if (child is Label copy && copy.Text.Contains("本局带回 6 灵材、4 修为")) found = true;
            Need(found && _v12Store!.Profile is { Materials:6, Cultivation:4 }, "recap does not explain actual durable first-wave payout");
            GD.Print("V12 FIRST-PLAY UI PASS | pending cue during battle → single rest cue → recap names actual saved rewards");
            static bool HasCopy(VBoxContainer body,string token) =>
                System.Linq.Enumerable.Any(body.GetChildren(),n=>n is Label l && l.Text.Contains(token,StringComparison.Ordinal));
            Need(HasCopy(_v12MenuBody,"最后一击") && latest.Sim.V12DefeatHazard!=V12Hazard.Unclassified,
                "defeat recap did not tell the player what actually hit them");
            Need(HasCopy(_v12MenuBody,"下局可试") && HasCopy(_v12MenuBody,"未完成进化"),
                "actual first-tide defeat recap hid a real evolution option");
            V12EnterHome();
            string unlockDir=Path.Combine(path,"starter-unlock");
            V12Replay.EarnThunderForEntryCheck(unlockDir);
            _v12Store=new V12MetaStore(unlockDir);
            V12RecheckStorage();
            Need(_v12Store!.Unlocks.VoltStarter,"actual Thunder victory did not unlock Volt across departures");
            for(int i=0;i<28;i++) _v12Home.Walker.Advance(Vector2.Down,1f/60);
            V12PushKey(Key.F);
            await V12NextProcessFrame();
            Need(_v12Home.OpenSite=="gate","the existing courtyard route did not reach the actual gate");
            var gate=_v12Home.FindChild("ChooseStarter",true,false) as Button
                ?? throw new InvalidOperationException("normal gate missing change starting style");
            Vector2 click=gate.GetGlobalRect().GetCenter();
            using(var down=new InputEventMouseButton{Position=click,GlobalPosition=click,ButtonIndex=MouseButton.Left,Pressed=true})
            using(var up=new InputEventMouseButton{Position=click,GlobalPosition=click,ButtonIndex=MouseButton.Left,Pressed=false})
            { GetViewport().PushInput(down,true); GetViewport().PushInput(up,true); }
            await V12NextProcessFrame();
            Need(_v12Select && _v12MenuBody.FindChild("VoltStarter",true,false) is Button { Disabled:false },
                "normal selector did not expose the durable unlock");
            for(int i=0;i<3;i++)
            {
                V12PushKey(Key.Tab);
                await V12NextProcessFrame();
            }
            Need(GetViewport().GuiGetFocusOwner()?.Name=="VoltStarter",
                "earned fourth starter was not reachable from the keyboard");
            V12PushKey(Key.Key4);
            await V12NextProcessFrame();
            Need(_v12 is {VoltStarter:true} && Sim.World.Manual.EquippedCards(ActionSlot.Light) is [InkMetaContent.VoltCard] &&
                Sim.World.Manual.EquippedCardCount==1, "normal menu failed to start proper Volt book without importing combat power");
            V12EnterHome();
            V12PushKey(Key.R);
            await V12NextProcessFrame();
            Need(_v12 is {VoltStarter:true} && Sim.World.Manual.EquippedCards(ActionSlot.Light) is [InkMetaContent.VoltCard],
                "genuine wave-zero restart lost the selected starter");
            GD.Print("V12 STARTER UNLOCK ENTRY PASS | locked new profile → actual win/net → key 4 → reload same Volt ticket");
            V12EnterHome();
            await V12VerifyVigilBanish(Path.Combine(path,"p2-fire"));
            await V12ReleaseJourney(Path.Combine(path,"whole-r16"));
            V12EnterHome();
            _v12Home.Leave();
            GD.Print("V12 ENTRY PASS | normal scene home → R → 2 → real J → same-ticket resume, isolated candidate store");

            var testLayer = new CanvasLayer { Layer = 70 };
            AddChild(testLayer);
            var stage = new Control { Size = GetViewport().GetVisibleRect().Size };
            testLayer.AddChild(stage);
            await V12GrowthHudChecks.Run(stage);
            testLayer.QueueFree();
            GetTree().Quit();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
    }

    private async Task V12VerifyVigilBanish(string path)
    {
        var store=new V12MetaStore(path);
        // Prior garden hit is a synthetic isolated entitlement. Every tide and reward
        // after departure uses the actual Lantern runtime, matching the review recipe.
        var paid=V12MetaEvidence.Empty with{Kills=1,PaidHits=1,ChainHits=1,Rules=["garden"]};
        Need(store.BeginRun(44,SwordSchool.ReturnEdge,out var prior) && store.FinishRun(prior,false,paid,"",""),
            "could not prepare isolated prior garden receipt");
        var run=V12Run.Begin(new CombatSimulation{VisibleHalf=new(800,450)},97,SwordSchool.Lantern,store);
        int[] choices=[7,8,7];
        int selected=0;
        while(selected<3 || !run.Growth.HasBankedOffer)
        {
            if(run.Clock.Phase==V12Phase.Fighting)
            {
                for(int i=0;i<10000 && run.Clock.Phase==V12Phase.Fighting;i++)run.Step(1d/60,V12Replay.Act(run,i));
                Need(run.Clock.CanSave,"learned fire fixture failed to clear its actual tide");
            }
            while(run.Growth.Pending>0)
            {
                Need(run.CommitGrowth(()=>run.Growth.OpenRewards(V12GrowthService.Catalog(run.Sim.World.Manual,run.Growth))),
                    "fire fixture could not bank a choice");
                if(selected==3)break;
                Need(run.CommitGrowth(()=>run.Growth.Refresh(V12GrowthService.Catalog(run.Sim.World.Manual,run.Growth))) &&
                    run.CommitGrowth(()=>V12GrowthService.Choose(run.Growth,run.Sim,choices[selected])),
                    "fire fixture differs from the review recipe at choice "+selected);
                selected++;
            }
            if(selected==3 && run.Growth.HasBankedOffer)break;
            Need(run.Clock.CompletedWaves<4 && run.Advance(false),"fire fixture could not advance");
        }
        Need(run.Growth.Offer is {Rows:[7,4,InkMetaRewardPool.VigilReward]},"expected the reproduced [7,4,105] fire board");
        _v12Store=new V12MetaStore(path);
        V12BindRun(V12Run.Resume(_run,_v12Store));
        V12PushKey(Key.G);
        await V12NextProcessFrame();
        run=_v12!;
        Button Exclude()=>_v12GrowthHud.FindChild("Exclude3",true,false) as Button
            ?? throw new InvalidOperationException("missing Exclude3 for the real fire reward");
        var button=Exclude();
        Need(!button.Disabled,"actual Main Fire 105 Exclude3 locked despite two available exclusions");
        string before=File.ReadAllText(_v12Store.SavePath);
        using(var busy=File.Open(_v12Store.SavePath+".lock",FileMode.OpenOrCreate,System.IO.FileAccess.ReadWrite,FileShare.None))
        {
            button.GrabFocus();V12PushKey(Key.Enter);
            await V12NextProcessFrame();
            Need(run.Growth.ExclusionsRemaining==2 && run.Growth.Offer is {Rows:[7,4,InkMetaRewardPool.VigilReward]} &&
                before==File.ReadAllText(_v12Store.SavePath),"locked fire exclusion leaked a replacement");
        }
        button=Exclude();
        button.GrabFocus();V12PushKey(Key.Enter);
        await V12NextProcessFrame();
        Need(run.Growth.ExclusionsRemaining==1 && run.Growth.Offer is {Rows:[7,4,3]},
            "actual exclusion did not replace only 105 and spend one exclusion");
        var resumed=V12Run.Resume(new(),new V12MetaStore(path));
        var catalog=()=>V12GrowthService.Catalog(resumed.Sim.World.Manual,resumed.Growth);
        Need(resumed.Growth.OpenRewards(catalog()) && resumed.Growth.Offer is {Rows:[7,4,3]} &&
            resumed.Growth.Capture().Excluded is [InkMetaRewardPool.VigilReward] &&
            resumed.Growth.Refresh(catalog()) && resumed.Growth.Offer is {} draft &&
            Array.IndexOf(draft.Rows,InkMetaRewardPool.VigilReward)<0,
            "resumed exclusion did not retain fire ban through another draw");
        GD.Print("V12 VIGIL EXCLUSION PASS | real Main [7,4,105] lock rollback → [7,4,3] → reload and refresh");
    }

    private static void V12CheckInputTimeline()
    {
        var p=new V12PlayerInput();
        const ulong start=1_000_000;
        p.Observe(V12InputKey.K,true,start,true,Vector2.Right,default);
        // Number of physics steps or stalled rendering is irrelevant: only elapsed
        // monotonic input time rounds a recall into a full recall.
        for(int i=0;i<8;i++) Need(p.Take(start,true).Length==0,"fixed catch-up manufactured input time");
        Need(p.Take(start+250_000,true).Length==0,"250ms was early full recall");
        p.Observe(V12InputKey.K,false,start+250_000,true,default,default,acceptPress:false);
        var shortRecall=p.Take(start+400_000,true);
        Need(shortRecall is [{Slot:ActionSlot.Heavy,RecallAll:false}],"release with modifier left a ghost full recall");
        p.Observe(V12InputKey.K,true,start+500_000,true,Vector2.Right,default,acceptPress:false);
        Need(!p.RecallHeld && p.Take(start+900_000,true).Length==0,"modified press was accepted");
        p.Observe(V12InputKey.K,false,start+900_000,true,default,default);
        p.Observe(V12InputKey.K,true,start+1_000_000,true,Vector2.Right,default);
        p.Observe(V12InputKey.Q,true,start+1_320_000,true,Vector2.Up,default);
        var intent=p.Take(start+1_320_000,true);
        Need(intent is [{Slot:ActionSlot.Heavy,RecallAll:true},{Slot:ActionSlot.Ultimate}],
            "true long recall did not precede later Q");
        p.Observe(V12InputKey.K,false,start+1_330_000,true,default,default);
        Need(p.Take(start+1_330_000,true).Length==0,"long release counted twice");
        p.Observe(V12InputKey.J,true,start+1_400_000,true,Vector2.Right,default);
        p.Boundary(V12InputKey.J);
        p.Observe(V12InputKey.Space,true,start+1_401_000,true,Vector2.Right,Vector2.Up);
        Need(!p.FireHeld && p.Take(start+1_401_000,true) is [{Slot:ActionSlot.Dash,Move:var move}] &&
            move==Vector2.Up,"a pre-existing J blocked a fresh Space or lost its direction");
        GD.Print("V12 INPUT TIMELINE PASS | 250/320ms, modifier, chronological recall and per-key boundary");
    }

    private async Task V12NextProcessFrame()
    {
        for (int i = 0; i < 12; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void V12PushKey(Key key)
    {
        using var down = new InputEventKey {Keycode = key, PhysicalKeycode = key, Pressed = true};
        using var up = new InputEventKey {Keycode = key, PhysicalKeycode = key, Pressed = false};
        GetViewport().PushInput(down, true);
        GetViewport().PushInput(up, true);
    }

    private static void Need(bool ok, string detail)
    { if (!ok) throw new InvalidOperationException("V12 entry: " + detail); }
}
