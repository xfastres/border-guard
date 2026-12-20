using Godot;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;

namespace LingguanInk;

// Opt-in normal-scene input regression. Never starts without a dedicated test profile.
public partial class V12PracticeExitCheck : Node
{
    private SubViewport _view = null!;
    public override void _Ready() => Callable.From(Test).CallDeferred();
    private static void Need(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    private async System.Threading.Tasks.Task Frames() { for (int i=0;i<12;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
    private void KeyAt(Key key)
    {
        foreach (bool down in new[]{true,false})
        {
            using var e = new InputEventKey { Keycode=key, PhysicalKeycode=key, Pressed=down };
            _view.PushInput(e,true);
        }
    }
    private void MouseAt(Vector2 point, bool pressed)
    {
        using var motion=new InputEventMouseMotion{Position=point,GlobalPosition=point};_view.PushInput(motion,true);
        using var e=new InputEventMouseButton{Position=point,GlobalPosition=point,ButtonIndex=MouseButton.Left,Pressed=pressed};
        _view.PushInput(e,true);
    }
    private void Click(Control b) { var at=b.GetGlobalRect().GetCenter(); MouseAt(at,true); MouseAt(at,false); }
    private static IEnumerable<T> Scan<T>(Node n) where T:Node
    { foreach (var c in n.GetChildren()) { if(c is T t) yield return t; foreach(var child in Scan<T>(c)) yield return child; } }
    private static Button Visible(Node n,Func<Button,bool> f)=>Scan<Button>(n).Single(b=>b.IsVisibleInTree()&&!b.Disabled&&f(b));
    private static V12Run? Current(InkGame game)=> typeof(InkGame).GetField("_v12",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(game) as V12Run;
    private static void Walk(V12HomeLayer h,string site)
    {
        var there=V12HomeWalk.Sites.Single(s=>s.Key==site).Approach;
        foreach(var p in new[]{new Vector2(660,h.Walker.Feet.Y),new Vector2(660,there.Y),there})
        {
            for(int i=0;i<900&&h.Walker.Feet.DistanceTo(p)>3.9f;i++)h.Walker.Advance((p-h.Walker.Feet).Normalized(),1f/60);
            Need(h.Walker.Feet.DistanceTo(p)<5,"cannot walk into "+site);h.Walker.Stop();
        }
    }
    private async void Test()
    {
        try
        {
            // A normal scene can be pointed to this generated test profile by the harness.
            // Set the user path before loading it; preserve player data under every code path.
            bool small=OS.GetCmdlineUserArgs().Contains("--narrow");
            string actual=ProjectSettings.GlobalizePath("user://v12-candidate/");
            Need(actual.Contains("v12-practice-check-",StringComparison.Ordinal),"use a new isolated XDG_DATA_HOME named v12-practice-check-*");
            var store=new V12MetaStore(actual);
            Need(store.Active==null&&store.Profile.Runs==0,"fixture directory not empty");
            var witness=V12Run.Begin(new(),97,SwordSchool.Thunder,store);
            for(int i=0;i<60*180&&!witness.Clock.CanSave;i++)witness.Step(1d/60,V12Replay.Act(witness,i));
            Need(witness.Clock.CanSave&&store.Profile.Discoveries.Contains("return-thread"),"real first-wave witness");
            Need(witness.Advance(false),"fixture advance");
            for(int i=0;i<60*240&&witness.Clock.Phase==V12Phase.Fighting;i++)witness.Step(1d/60,default);
            Need(witness.Clock.Phase==V12Phase.Defeat&&witness.Finish()&&store.BuildFacility("library")&&store.Research("return-thread","暮羽"),"earn archive from real loss");
            if(store.Profile.Facilities["arena"]==0)Need(store.BuildFacility("arena"),"valid arena");
            _view=new SubViewport { Size=small?new(640,360):new(1600,900),HandleInputLocally=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always };
            AddChild(_view);
            var game=GD.Load<PackedScene>("res://Main.tscn").Instantiate<InkGame>();_view.AddChild(game);await Frames();
            var home=game.GetChildren().OfType<V12HomeLayer>().Single();
            Button Exit()=>Visible(game,b=>b.Name=="PracticeExit");
            bool AnyExit()=>Scan<Button>(game).Any(b=>b.Name=="PracticeExit"&&b.IsVisibleInTree());
            Need(home.Active&&!AnyExit(),"exit leaked into home");
            async System.Threading.Tasks.Task ReturnByMouse(string label,Action checkReturn)
            {
                var run=Current(game);Need(run?.Practice==true,"run is not practice");
                var b=Exit();
                Need(_view.GetVisibleRect().Encloses(b.GetGlobalRect())&&b.Text==label,"bad exit layout or label: "+b.GetGlobalRect());
                byte[] p=File.ReadAllBytes(store.SavePath), backup=File.ReadAllBytes(store.SavePath+".bak");
                int issued=run!.TrialResult.Issued;
                bool priorFx=run.Sim.World.LowVfx;KeyAt(Key.F2);await Frames();
                bool low=run.Sim.World.LowVfx;Need(low!=priorFx,"F2 failed");
                // A press held over the UI is not a sword; release outside must cancel.
                var at=b.GetGlobalRect().GetCenter();MouseAt(at,true);await Frames();
                Need(run.TrialResult.Issued==issued&&Current(game)==run,"exit mouse-down fired or left early");
                MouseAt(Vector2.One,false);await Frames();
                Need(Current(game)==run&&run.TrialResult.Issued==issued,"canceled click escaped or fired");
                Click(b);await Frames();checkReturn();
                Need(game.Sim.World.LowVfx==low,"return lost visual setting");
                Need(p.SequenceEqual(File.ReadAllBytes(store.SavePath))&&backup.SequenceEqual(File.ReadAllBytes(store.SavePath+".bak")),
                    "return changed profile bytes");
                Need(!AnyExit(),"exit remained visible after return");
                GD.Print($"V12 PRACTICE EXIT PASS canvas={_view.Size} route={label} low={low} bounds={b.GetGlobalRect()} no_leak=true");
            }
            Walk(home,"library");KeyAt(Key.F);await Frames();
            var named=Visible(home,b=>b.Name=="StudyRehearsal");
            // Focus scrolls the existing narrow dialog; activation still uses real pointer events.
            named.GrabFocus();await Frames();Click(named);await Frames();
            await ReturnByMouse("归府 [Esc]",()=>Need(home.Active&&home.Walker.Near()?.Key=="gate","first return must be near departure"));
            Walk(home,"arena");KeyAt(Key.F);await Frames();
            Click(Visible(home,b=>b.Text=="入场试剑"));await Frames();
            await ReturnByMouse("归府 [Esc]",()=>Need(home.Active,"ordinary arena return"));
            Walk(home,"arena");KeyAt(Key.F);await Frames();
            Click(Visible(home,b=>b.Text=="入场试剑"));await Frames();
            KeyAt(Key.Escape);await Frames();Need(home.Active&&!AnyExit(),"Escape no longer works");
            KeyAt(Key.F);await Frames();
            Click(Visible(home,b=>b.Name=="ChooseStarter"));await Frames();
            Click(Visible(game,b=>b.Name=="ThunderStarter"));await Frames();
            var regular=Current(game);Need(regular!=null&&!regular.Practice&&!AnyExit(),"practice action leaked into normal combat");
            for(int i=0;i<60*180&&!regular!.Clock.CanSave;i++)regular.Step(1d/60,V12Replay.Act(regular,i));
            Need(regular!.Clock.CanSave,"legit break");int wave=regular.Clock.CompletedWaves;
            await Frames();KeyAt(Key.P);await Frames();
            await ReturnByMouse("返回休整 [Esc]",()=>Need(ReferenceEquals(Current(game),regular)&&regular.Clock.CanSave&&regular.Clock.CompletedWaves==wave,
                "return should restore same safety/ticket, not advance"));
            GetTree().Quit(0);
        }
        catch(Exception ex) { GD.PushError(ex.ToString());GetTree().Quit(1); }
    }
}
