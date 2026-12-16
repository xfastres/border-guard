using Godot;

public partial class Game
{
    bool quittingScore;

    void InstallRoadExit()
    {
        var tree=GetTree();
        var window=GetWindow();
        void RequestExit()=>QuitAfterScore(0);
        Btn("Exit").Pressed+=RequestExit;
        if(!tree.AutoAcceptQuit)return; // An embedding host owns close requests.
        tree.AutoAcceptQuit=false;
        window.CloseRequested+=RequestExit;
        TreeExiting+=()=>
        {
            window.CloseRequested-=RequestExit;
            tree.AutoAcceptQuit=true;
        };
    }

    void StopRoadAudio()
    {
        // Both the loop and short overlapping strikes are direct children.
        // Stop() also retires paused voices, unlike the UI's Playing test.
        foreach(var child in GetChildren())
            if(child is AudioStreamPlayer speaker)speaker.Stop();
    }

    void QuitAfterScore(int code)
    {
        if(quittingScore)return;
        quittingScore=true;
        var tree=GetTree();
        StopRoadAudio();
        // MovieWriter mixes on the frame clock. Its last few authored frames
        // already drain the voices; appending idle frames would retime the cut.
        if(!string.IsNullOrEmpty(Engine.GetWriteMoviePath()))
        {
            tree.Quit(code);
            return;
        }
        if(!swordTape)paused=true;
        SetPhysicsProcess(false);
        SetProcessInput(false);
        SetProcessUnhandledInput(false);
        // Godot retires a stopped playback on the next audio mix, then frees
        // its references on a main-thread update. No sleeps or simulation time.
        ulong start=Time.GetTicksUsec();
        bool mixed=false, finalFrame=true;
        void Drain()
        {
            // Finish the last physics tick's original draw, never a new one.
            if(!finalFrame)SetProcess(false);
            finalFrame=false;
            double elapsed=(Time.GetTicksUsec()-start)/1_000_000.0;
            if(mixed || elapsed>=.150)
            {
                tree.ProcessFrame-=Drain;
                tree.Quit(code);
                return;
            }
            mixed=elapsed>=.025 && AudioServer.GetTimeSinceLastMix()+.001<elapsed;
        }
        tree.ProcessFrame+=Drain;
    }
}
