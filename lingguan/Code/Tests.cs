using Godot;
using V = Godot.Vector3;

public partial class Game
{
    bool simulating, demo, gallery;
    bool Testing => simulating || demo;
    int ticks, runs;
    string testPath = "";
    void SetupTest()
    {
        var args = OS.GetCmdlineUserArgs();
        simulating = args.Contains("--verify");
        gallery = args.Contains("--gallery");
        demo = gallery || args.Contains("--showcase");
        if (Testing) rng = new Random(2026);
        if (Testing) testPath = $"user://trial-{Guid.NewGuid():N}.cfg";
    }
    // Repeatable visual checks in the real viewport. Advance ordinary 60 Hz simulation
    // in batches between draws so captures are practical on software renderers.
    void CaptureFrames()
    {
        void Snap(string name)
        {
            var image = GetViewport().GetTexture().GetImage();
            if (image.SavePng("user://" + name + ".png") != Error.Ok)
                throw new Exception("Capture failed");
        }
        void PlayFrames(int count, int input = 0)
        {
            for (int k = 0; k < count; k++)
            {
                StepFX(1f / 60);
                Step(1f / 60, V.Zero, V.Right, false, false, k == 0 ? input : 0);
            }
            Refresh();
        }
        switch (++ticks)
        {
            case 4: Snap("plan"); Build(Tower.Thunder); Cycle(); break;
            case 7: Snap("build"); StartWave(); break;
            case 9: PlayFrames(144); break;
            case 11: Snap("skirmish"); PlayFrames(24, Crush); break;
            case 13: Snap("cut"); ClearField(); wave = Waves.Count - 1; Plan(); StartWave(); break;
            case 15: PlayFrames(37); break;
            case 17: Snap("lord"); PlayFrames(17, Crush); break;
            case 19: PlayFrames(9, Skill); break;
            case 21: Snap("strike"); PlayFrames(10); break;
            case 23: Snap("boss"); Pause(); break;
            case 25: Snap("pause"); Pause(); ClearField(); wave = 0; Complete(); break;
            case 27: Snap("pick"); Choose(0); wave = 3; Plan(); StartWave(); break;
            case 29: PlayFrames(180); break;
            case 31: Snap("siege"); PlayFrames(46); break;
            case 33: Snap("warning"); PlayFrames(68); break;
            case 35: Snap("crowd"); PlayFrames(21, Crush); break;
            case 37: Snap("rally"); GetTree().Quit(); break;
        }
    }

    void TestTick()
    {
        try
        {
            if (gallery) { CaptureFrames(); return; }
            if (demo)
            {
                if (ticks == 0)
                {
                    wave = Waves.Count - 1;
                    UpdateUI();
                    Build(Tower.Thunder);
                    StartWave();
                }
                ticks++;
                StepFX(1f / 60);
                if (ticks == 38) Step(1f / 60, V.Zero, V.Right, false, false, Crush);
                else Step(1f / 60, V.Zero, V.Right, false, false, ticks == 55 ? Skill : 0);
                Refresh();
                if (ticks == 64) GetViewport().GetTexture().GetImage().SavePng("user://lightning.png");
                if (ticks == 74) { GetViewport().GetTexture().GetImage().SavePng("user://battle.png"); GetTree().Quit(); }
                return;
            }
            for (int n = 0; n < 90; n++)
            {
                if (++ticks > 100000) throw new Exception("Waves did not terminate");
                if (phase == Phase.Plan)
                {
                    if (runs < 3)
                    {
                        slot = 1;
                        Build((Tower)(runs + 1));
                        if (wave == 1 && sites[slot].Level != 2) throw new Exception("Upgrade failed");
                        if (wave >= 2) { slot = wave + 1; Build((Tower)(runs + 1)); }
                    }
                    StartWave();
                    if (phase != Phase.Battle) throw new Exception("Start blocked");
                    GD.Print($"Route {runs + 1} W{wave + 1} hp={hp} gate={gate} t={elapsed:0.0}");
                }
                else if (phase == Phase.Draft)
                {
                    if (choices.Length != 3 || choices.Distinct().Count() != 3) throw new Exception("Draft repetition");
                    Choose(0);
                }
                else if (phase == Phase.End)
                {
                    GD.Print($"Result {won} kills={kills} links={triggers} hp={hp} gate={gate}");
                    if (runs == 3)
                    {
                        if (won) throw new Exception("Idle run should lose");
                        GD.Print("PASS: three builds, upgrades, rewards, W1-W5, loss, carry, save reload");
                        GetTree().Quit(); return;
                    }
                    if (!won || triggers == 0 || kills != Waves.Sum(w => w.Soldiers + w.Wolves + w.Mages + (w.General ? 1 : 0)))
                        throw new Exception("Combat coverage failed");
                    Choose(runs);
                    legacy = Tower.None; restored = 0;
                    LoadProfile();
                    if (legacy != (Tower)(runs + 1) || sites[0].Kind != legacy || restored != runs + 1) throw new Exception("Carry failed");
                    runs++;
                }
                else
                {
                    var target = foes.Where(f => f.Hp > 0).OrderByDescending(f => f.Siege).ThenBy(f => hero.Position.DistanceTo(f.Position)).FirstOrDefault();
                    V dir = target == null ? V.Right : hero.Position.DirectionTo(target.Position);
                    float d = target == null ? 99 : hero.Position.DistanceTo(target.Position);
                    int intent = d < 4 ? Crush : 0;
                    if (d < 5 && (foes.Count > 2 || target!.Boss)) intent |= Skill;
                    if (target != null && target.Wind > 0 && target.Wind < .12f) intent |= Evade;
                    if (runs == 3) Step(1f / 60, V.Zero, V.Right, false, false, 0);
                    else Step(1f / 60, d is > 2 and < 90 ? dir : V.Zero, dir, d < 3.7f, false, intent);
                }
            }
        }
        catch (Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }

    public override void _ExitTree()
    {
        if (Testing && Godot.FileAccess.FileExists(Profile)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Profile));
    }
}
