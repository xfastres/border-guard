using Godot;

// Runs the shipping scene and UI with a deliberately isolated user directory.
// This scene never loads a real profile, even if opened by mistake in the editor.
public partial class VowTrial : Node
{
    public override void _Ready()
    {
        try { Trial(); }
        catch(Exception e){GD.PushError(e.Message);GetTree().Quit(1);}
    }

    static void Need(bool ok,string what)
    {
        if(!ok)throw new InvalidOperationException($"VOW FAIL {what}");
    }

    void Trial()
    {
        string? expected=System.Environment.GetEnvironmentVariable("LINGGUAN_VOW_FIXTURE_HOME");
        string runtimeDir=ProjectSettings.GlobalizePath("user://");
        Need(DisplayServer.GetName()=="headless" && !string.IsNullOrWhiteSpace(expected)
            && System.IO.Path.TrimEndingDirectorySeparator(runtimeDir)==expected,"use the isolated fixture launcher");
        var mode=OS.GetCmdlineUserArgs().Single();
        var game=GD.Load<PackedScene>("res://FrostRoad.tscn").Instantiate<Game>();
        AddChild(game);
        var hud=game.GetNode<CanvasLayer>("Hud");
        bool Opening()=>hud.GetNode<Control>("%Draft").IsVisibleInTree();
        Button Card(int index)=>hud.GetNode<Button>("%Draft"+index);
        void Press(Key key)
        {
            using var e=new InputEventKey{Pressed=true,Keycode=key};
            game._Input(e);
        }
        void Validate(string text)
        {
            Press(Key.Escape);
            string stats=hud.GetNode<Label>("%BloomLegacy").Text;
            Need(stats.Contains(text),$"{mode} report mismatch: {stats}");
            Press(Key.Escape);
        }
        switch(mode)
        {
            case "focus":
            case "spread":
            case "settled":
                Need(Opening() && hud.GetNode<Label>("%DraftTitle").Text.Contains("立誓"),
                    "expected an earned choice before battle");
                Need(!hud.GetNode<Control>("%Fight").IsVisibleInTree(),"actions not frozen before choice");
                Press(Key.J);
                Need(Opening(),"attack escaped the choice");
                Press(Key.Escape);
                Card(1).EmitSignal(Button.SignalName.Pressed);
                Need(!Opening() && !hud.GetNode<Control>("%Fight").IsVisibleInTree(),"paused draft accepted input");
                Press(Key.Escape);
                Need(Opening(),"paused draft lost its decision");
                if(mode=="focus")Press(Key.Key1);
                else if(mode=="spread")Card(1).EmitSignal(Button.SignalName.Pressed);
                else Press(Key.Enter);
                Need(!Opening(),"selection didn't start the run");
                Card(1).EmitSignal(Button.SignalName.Pressed);
                Press(Key.Key2);
                Validate(mode=="focus"?"收锋 · 范围 4.7":mode=="spread"?"散锋 · 范围 8.2":"素行 · 范围 6.7");
                break;
            case "fresh":
            case "resume":
            case "legacy":
                Need(!Opening(),$"{mode} blocked on an extra choice");
                Validate(mode=="resume"?"收锋 · 范围 4.7":"素行 · 范围 6.7");
                break;
            case "restart":
                Need(!Opening(),"resumed draft was presented again");
                Press(Key.R);
                Need(!Opening(),"inadvertent single-key restart");
                Press(Key.R);
                Need(Opening(),"explicit restart did not reopen the choice");
                Press(Key.Enter);
                Validate("素行 · 范围 6.7");
                break;
            default: throw new InvalidOperationException("Unknown vow fixture");
        }
        GD.Print($"VOW LIVE {mode} PASS");
        // No timer or game tick took place before inspecting the normal entry.
        // Exercise the shipping close path and let the audio buffer drain.
        hud.GetNode<Button>("%Exit").EmitSignal(Button.SignalName.Pressed);
    }
}
