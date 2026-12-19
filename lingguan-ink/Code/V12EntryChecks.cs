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
            InitV12Entry(path);
            await V12NextProcessFrame();
            Need(_v12Home.Active && _v12Store!.Profile.Runs == 0, "normal entry is clean courtyard");
            Need(!_ground.IsVisibleInTree() && !_actors.IsVisibleInTree() && !_danger.IsVisibleInTree(),
                "courtyard still rendering covered combat layers");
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
            Need(!_v12NextButton!.IsVisibleInTree() && !_v12SaveButton!.IsVisibleInTree() && !_v12TrialButton!.IsVisibleInTree(),
                "rest commands leaked visibly onto the starter screen");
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
            V12PushKey(Key.J);
            await V12NextProcessFrame();
            await V12NextProcessFrame();
            Need(Sim.V12Swords.LastActionId > 0, "normal J dispatched real flight");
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
            V12PushKey(Key.G);
            await V12NextProcessFrame();
            Need(active.Growth.Paused && !_v12Note.IsVisibleInTree(), "rest note competes with the open rewards view");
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
            V12PushKey(Key.Enter);
            for (int i = 0; i < 60 * 120 && active.Clock.Phase == V12Phase.Fighting; i++)
                active.Step(1d/60, default);
            Need(active.Clock.Phase == V12Phase.Defeat, "normal resume with no commands did not reproduce defeat");
            await V12NextProcessFrame();
            bool found = false;
            foreach (Node child in _v12MenuBody.GetChildren())
                if (child is Label copy && copy.Text.Contains("本局带回 6 灵材、4 修为")) found = true;
            Need(found && _v12Store!.Profile is { Materials:6, Cultivation:4 }, "recap does not explain actual durable first-wave payout");
            GD.Print("V12 FIRST-PLAY UI PASS | pending cue during battle → single rest cue → recap names actual saved rewards");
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
