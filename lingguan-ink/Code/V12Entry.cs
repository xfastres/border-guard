using System;
using Godot;

namespace LingguanInk;

public partial class InkGame
{
    private bool _v12Entry, _v12Select, _v12Release = true;
    private V12Run? _v12;
    private V12Run? _v12SuspendedAtRest;
    private V12MetaStore? _v12Store;
    private V12HomeLayer _v12Home = null!;
    private V12SwordLayer _v12BladeArt = null!;
    private V12GrowthHud _v12GrowthHud = null!;
    private Button? _v12NextButton, _v12ChallengeButton, _v12SaveButton, _v12TrialButton;
    private Button _v12ReloadButton = null!;
    private Label _v12Note = null!;
    private Control _v12Pane = null!;
    private PanelContainer _v12Menu = null!;
    private VBoxContainer _v12MenuBody = null!;
    private bool _v12RecapShown, _v12EntryError;
    private InkBossContactRelief _v12ContactLayer = null!;
    private InputFrame _v12SceneEdges;
    private HBoxContainer _v12RestActions = null!;

    private void InitV12Entry(string? isolatedSave = null)
    {
        _v12Entry = true;
        _v12ContactLayer = GetNode<InkBossContactRelief>("ContactRelief");
        // Dedicated candidate directory: no reads or migration from the original run journal.
        _v12Store = new V12MetaStore(isolatedSave ?? ProjectSettings.GlobalizePath("user://v12-candidate/"));
        _v12Store.Reload(V12Run.ValidateCheckpoint);
        _v12BladeArt = new V12SwordLayer { ZIndex = 6 };
        AddChild(_v12BladeArt);
        _v12GrowthHud = new V12GrowthHud { Name = "V12Growth" };
        _hud.AddChild(_v12GrowthHud);
        _v12GrowthHud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _v12GrowthHud.Hide();

        var canvas = new CanvasLayer { Layer = 29 };
        AddChild(canvas);
        _v12Pane = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        canvas.AddChild(_v12Pane);
        _v12Pane.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _v12Note = V12MakeLabel("", 15);
        _v12Pane.AddChild(_v12Note);
        _v12Note.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        _v12Note.OffsetLeft = 20; _v12Note.OffsetRight = -20;
        _v12Note.OffsetTop = 104; _v12Note.OffsetBottom = 146;
        _v12Note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _v12Note.Hide();
        _v12Note.HorizontalAlignment = HorizontalAlignment.Center;

        var actions = _v12RestActions = new HBoxContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        actions.AddThemeConstantOverride("separation", 8);
        _v12Pane.AddChild(actions);
        actions.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        actions.OffsetLeft = -290; actions.OffsetRight = 290;
        actions.OffsetTop = -125; actions.OffsetBottom = -89;
        _v12NextButton = V12Button(actions, "Enter · 下波", () => V12RequestAdvance(false));
        _v12ChallengeButton = V12Button(actions, "B · 提前决战", () => V12RequestAdvance(true));
        _v12TrialButton = V12Button(actions, "P · 试剑", V12StartRestTrial);
        _v12SaveButton = V12Button(actions, "F10 · 保存退出", V12SaveExit);
        _v12ReloadButton = V12Button(actions, "重载最近安全点", V12ReloadConflict);
        _v12ReloadButton.Hide();

        _v12Menu = new PanelContainer();
        _v12Menu.AddThemeStyleboxOverride("panel", InkUiTheme.MakeFlatBox(InkUiTheme.InkPaperBg, InkUiTheme.BrassDim, 2, 8, 22, 18));
        _v12Pane.AddChild(_v12Menu);
        _v12Menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        _v12Menu.OffsetLeft = -295; _v12Menu.OffsetRight = 295;
        _v12Menu.OffsetTop = -175; _v12Menu.OffsetBottom = 175;
        _v12MenuBody = new VBoxContainer();
        _v12MenuBody.AddThemeConstantOverride("separation", 10);
        _v12Menu.AddChild(_v12MenuBody);
        _v12Menu.Hide();

        _v12Home = new V12HomeLayer();
        AddChild(_v12Home);
        _v12Home.DepartRequested += V12Depart;
        _v12Home.TrialRequested += V12StartTrial;
        _v12Home.ResumeRequested += V12Resume;
        V12EnterHome();
    }

    private static Label V12MakeLabel(string copy, int size)
    {
        var label = new Label { Text = copy, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", InkUiTheme.BodyFont());
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", InkUiTheme.XuanWhite);
        return label;
    }

    private static Button V12Button(Container parent, string copy, Action pressed)
    {
        var btn = new Button { Text = copy, CustomMinimumSize = new Vector2(140, 32) };
        btn.AddThemeFontOverride("font", InkUiTheme.BodyFont());
        btn.AddThemeFontSizeOverride("font_size", 17);
        btn.Pressed += pressed;
        parent.AddChild(btn);
        return btn;
    }

    private void V12EnterHome()
    {
        if (_v12Store == null) return;
        _v12?.ClearInput();
        _v12 = null; _v12SuspendedAtRest = null;
        _v12Select = _v12RecapShown = _v12EntryError = false;
        _v12Menu.Hide(); _v12GrowthHud.Hide(); _hud.Hide(); _v12BladeArt.Hide(); _v12BladeArt.Sim = null;
        _v12Home.Enter(_v12Store, _v12Store.Active != null);
        V12SetBattlefieldVisible(false);
        _v12Pane.Hide();
        V12ShieldControls();
    }

    private void V12Depart(bool quick)
    {
        if (_v12Store == null) return;
        if (_v12Store.Active != null) { V12Resume(); return; }
        if (quick && _v12Store.Profile.LastStarter is { } school)
        {
            V12Start(school);
            return;
        }
        _v12Home.Leave();
        _v12Pane.Show();
        _v12RestActions.Hide();
        _v12Note.Hide();
        _v12Select = true; _v12EntryError = false; _v12Menu.Show();
        V12ClearMenu();
        _v12MenuBody.AddChild(V12MakeLabel("下山 · 选初始剑式", 27));
        _v12MenuBody.AddChild(V12MakeLabel("初诀只装发剑，收剑、改向、身法和爆发均可施展。", 17));
        V12Button(_v12MenuBody, "1 · 回锋：剑影追斩", () => V12Start(SwordSchool.ReturnEdge));
        V12Button(_v12MenuBody, "2 · 鸣雷：引雷传导", () => V12Start(SwordSchool.Thunder));
        V12Button(_v12MenuBody, "3 · 燃灯：火种灼烧", () => V12Start(SwordSchool.Lantern));
        V12Button(_v12MenuBody, "回洞府", () => V12EnterHome());
        V12ShieldControls();
    }

    private void V12Start(SwordSchool school)
    {
        if (_v12Store == null) return;
        try { V12BindRun(V12Run.Begin(_run, GrowthRunSeed(), school, _v12Store)); }
        catch (Exception ex) { V12ShowEntryError(ex.Message); }
    }

    private void V12Resume()
    {
        if (_v12Store == null) return;
        try { V12BindRun(V12Run.Resume(_run, _v12Store)); }
        catch (Exception ex) { V12ShowEntryError(ex.Message); }
    }

    private void V12ShowEntryError(string detail)
    {
        _v12Home.Leave();
        _v12Select = false; _v12EntryError = true;
        _v12RestActions.Hide();
        _v12Note.Hide();
        _v12Pane.Show(); _v12Menu.Show();
        V12ClearMenu();
        _v12MenuBody.AddChild(V12MakeLabel("未能进入历练", 25));
        var message = V12MakeLabel(detail, 16);
        message.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _v12MenuBody.AddChild(message);
        V12Button(_v12MenuBody, "返回洞府", V12EnterHome).GrabFocus();
    }

    private void V12StartTrial()
    {
        V12BindRun(V12Run.BeginPractice(_lab, GrowthRunSeed(), _v12Store?.Profile.LastStarter ?? SwordSchool.ReturnEdge));
    }

    private void V12StartRestTrial()
    {
        if (_v12 is not { } run || !run.Clock.CanSave || run.Growth.Paused || !run.Save()) return;
        var prior = run.Sim.World.Manual.V12CaptureBuild();
        var trial = V12Run.BeginPractice(_lab, GrowthRunSeed(), run.Starter);
        if (!trial.Sim.World.Manual.V12RestoreBuild(prior)) return;
        trial.Sim.V12Swords.SetCapacity(run.Sim.V12Swords.Capacity);
        _v12SuspendedAtRest = run;
        V12BindRun(trial);
    }

    private void V12EndTrial()
    {
        if (_v12 is not { Practice: true } trial || _v12Store == null) return;
        if (_v12SuspendedAtRest is {} suspended)
        {
            _v12SuspendedAtRest = null;
            V12BindRun(suspended);
            return;
        }
        var evidence = trial.TrialResult;
        V12EnterHome();
        _v12Home.ReturnFromTrial(evidence);
    }

    private void V12BindRun(V12Run run)
    {
        var viewSettings = Sim.World;
        bool low = viewSettings.LowVfx, shake = viewSettings.ReduceShake, numbers = viewSettings.ShowNumbers, detail = viewSettings.DetailedNumbers;
        _v12 = run;
        _v12Home.Leave();
        _v12Select = _v12RecapShown = _v12EntryError = false;
        _v12Menu.Hide(); _v12Pane.Show();
        run.Sim.World.LowVfx = low; run.Sim.World.ReduceShake = shake;
        run.Sim.World.ShowNumbers = numbers; run.Sim.World.DetailedNumbers = detail;
        BindSession(run.Sim);
        V12SetBattlefieldVisible(true);
        _hud.Show();
        _v12BladeArt.Sim = run.Sim; _v12BladeArt.Show();
        _v12GrowthHud.Show();
        _v12GrowthHud.SaveIssue = () => run.Error.Length > 0 ? run.Error :
            !run.Practice && _v12Store?.WriteProtected == true ? _v12Store.LastWarning : "";
        _v12GrowthHud.Bind(run.Growth, run.Sim, () => { run.Save(); }, V12ShieldControls);
        V12ShieldControls();
    }

    private void V12SetBattlefieldVisible(bool visible)
    {
        // Preserve scene resources for combat and old diagnostics; do not render through the court.
        _ground.Visible = _actors.Visible = _vfx.Visible = _windAsh.Visible =
            _forms.Visible = _danger.Visible = _v12ContactLayer.Visible = visible;
        _v12ContactLayer.SetProcess(visible);
    }

    private void V12ShieldControls()
    {
        _v12Release = true; _v12SceneEdges = default;
        _v12?.ClearInput();
    }

    private void V12ClearMenu()
    {
        foreach (Node child in _v12MenuBody.GetChildren()) { _v12MenuBody.RemoveChild(child); child.QueueFree(); }
    }

    private void V12RequestAdvance(bool challenge)
    {
        if (_v12?.Advance(challenge) == true) V12ShieldControls();
    }

    private void V12ReloadConflict()
    {
        if (_v12?.HasSaveConflict != true || _v12Store == null) return;
        if (!_v12Store.Reload(V12Run.ValidateCheckpoint))
        {
            V12ShowEntryError(_v12Store.LastError);
            return;
        }
        if (_v12Store.Active != null) V12Resume();
        else V12EnterHome();
    }

    private void V12SaveExit()
    {
        if (_v12 is not { } run || run.Growth.Paused) return;
        if (run.Save()) GetTree().Quit();
    }

    private void V12EntryInput(InputEvent e)
    {
        if (_v12Home.Active) return;
        if (e is InputEventKey { Pressed: true, Echo: false } key && !key.CtrlPressed && !key.AltPressed && !key.MetaPressed)
        {
            if (_v12EntryError)
            {
                if (key.Keycode is Key.Escape or Key.Enter) V12EnterHome();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_v12Select)
            {
                switch (key.Keycode)
                {
                    case Key.Key1: V12Start(SwordSchool.ReturnEdge); break;
                    case Key.Key2: V12Start(SwordSchool.Thunder); break;
                    case Key.Key3: V12Start(SwordSchool.Lantern); break;
                    case Key.Escape: V12EnterHome(); break;
                }
                return;
            }
            if (_v12 == null) return;
            if (key.Keycode == Key.F2) { Sim.World.LowVfx = !Sim.World.LowVfx; return; }
            if (key.Keycode == Key.F3) { _hud.ShowMeter = !_hud.ShowMeter; return; }
            if (key.Keycode == Key.F6) { Sim.World.CycleNumbers(); return; }
            if (key.Keycode == Key.F7) { Sim.World.ReduceShake = !Sim.World.ReduceShake; return; }
            if (_v12.Practice && key.Keycode is Key.Escape or Key.F4) { V12EndTrial(); return; }
            if (_v12.Clock.Phase is V12Phase.Defeat or V12Phase.Victory)
            {
                if (key.Keycode is Key.R or Key.Enter && _v12.Finish()) V12EnterHome();
                return;
            }
            if (_v12.Clock.CanSave)
            {
                if (key.Keycode == Key.Enter) V12RequestAdvance(false);
                if (key.Keycode == Key.B) V12RequestAdvance(true);
                if (key.Keycode == Key.F10) V12SaveExit();
                if (key.Keycode == Key.P) V12StartRestTrial();
                return;
            }
            if (_v12Release) return;
            if (key.Keycode == Key.F && !_v12.Practice) { Sim.V12TideInteract(); return; }
            switch (key.Keycode)
            {
                case Key.J: V12SceneEdge(ActionSlot.Light); break;
                case Key.K: V12SceneEdge(ActionSlot.Heavy); break;
                case Key.E: V12SceneEdge(ActionSlot.Flying); break;
                case Key.Space: V12SceneEdge(ActionSlot.Dash); break;
                case Key.Q: V12SceneEdge(ActionSlot.Ultimate); break;
            }
            return;
        }
        if (!_v12Release && _v12?.Clock.Phase == V12Phase.Fighting &&
            e is InputEventMouseButton { Pressed: true } mouse && mouse.ButtonIndex is MouseButton.Left or MouseButton.Right)
        {
            V12SceneEdge(mouse.ButtonIndex == MouseButton.Left ? ActionSlot.Light : ActionSlot.Heavy);
        }
    }

    private static Vector2 V12ReadMove()
    {
        static bool KeyHeld(Key physical, Key arrow) => Input.IsPhysicalKeyPressed(physical) || Input.IsKeyPressed(arrow);
        return new(
            (KeyHeld(Key.D, Key.Right) ? 1 : 0) - (KeyHeld(Key.A, Key.Left) ? 1 : 0),
            (KeyHeld(Key.S, Key.Down) ? 1 : 0) - (KeyHeld(Key.W, Key.Up) ? 1 : 0));
    }

    private void V12SceneEdge(ActionSlot action)
    {
        Vector2 world = GetGlobalMousePosition();
        _v12SceneEdges = action switch
        {
            ActionSlot.Light when !_v12SceneEdges.LightPressed => _v12SceneEdges with { LightPressed = true, FireAim = world },
            ActionSlot.Heavy when !_v12SceneEdges.HeavyPressed => _v12SceneEdges with { HeavyPressed = true, RecallAim = world },
            ActionSlot.Flying when !_v12SceneEdges.FlyingPressed => _v12SceneEdges with { FlyingPressed = true, SteerAim = world },
            ActionSlot.Dash when !_v12SceneEdges.DashPressed => _v12SceneEdges with { DashPressed = true, DashAim = world, DashMove = V12ReadMove() },
            ActionSlot.Ultimate when !_v12SceneEdges.UltPressed => _v12SceneEdges with { UltPressed = true, BurstAim = world },
            _ => _v12SceneEdges
        };
    }

    private void V12Process(double dt)
    {
        if (_v12 is not { } run || _v12Home.Active || _v12EntryError) return;
        bool fire = Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsKeyPressed(Key.J);
        bool recall = Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsKeyPressed(Key.K);
        if (_v12Release && !fire && !recall && !Input.IsKeyPressed(Key.E) &&
            !Input.IsKeyPressed(Key.Space) && !Input.IsKeyPressed(Key.Q)) _v12Release = false;
        var pointer = GetGlobalMousePosition();
        var edges = _v12Release ? default : _v12SceneEdges;
        _v12SceneEdges = default;
        var view = GetViewport().GetVisibleRect().Size;
        if (view.X > 2 && view.Y > 2) Sim.VisibleHalf = view * .5f;
        if (_hud.ShowMeter && run.Clock.Phase == V12Phase.Fighting) Sim.Meter.RecordFrame((float)dt * 1000);
        run.Step(dt, edges with
        {
            Move = V12ReadMove(), AimWorld = pointer, AimDir = (pointer - Sim.World.Hero.Pos).Normalized(),
            LightHeld = fire && !_v12Release, RecallHeld = recall && !_v12Release
        });

        while (Sim.World.AudioEvents.Count > 0) _audio.Play(Sim.World.AudioEvents.Dequeue());
        _camera.GlobalPosition = Sim.World.CameraPos + Sim.World.ShakeOffset;
        _ground.QueueRedraw(); _actors.QueueRedraw(); _vfx.QueueRedraw(); _windAsh.QueueRedraw();
        _forms.QueueRedraw(); _danger.QueueRedraw(); _v12BladeArt.QueueRedraw();
        _hud.Refresh();
        _v12GrowthHud.Sync();
        bool buttons = run.Clock.CanSave && !run.Growth.Paused;
        _v12RestActions.Visible = buttons;
        _v12ReloadButton.Visible = buttons && run.HasSaveConflict;
        _v12NextButton!.Visible = _v12SaveButton!.Visible = _v12TrialButton!.Visible = buttons && !run.HasSaveConflict;
        _v12ChallengeButton!.Visible = buttons && !run.HasSaveConflict && Sim.V12TideCanChallenge;
        string note = run.Growth.Paused || run.Clock.Phase is V12Phase.Defeat or V12Phase.Victory ? "" :
            run.Practice ? V12HomeLayer.TrialProgress(run.TrialResult, _v12SuspendedAtRest != null,
                _v12Store?.Profile.TrialSeal == 1) :
            _v12Store?.WriteProtected == true ? _v12Store.LastWarning :
            run.Clock.CanSave ? (run.Error.Length > 0 ? "安全点尚未保存：" + run.Error :
                $"休整 {(run.Clock.RestTicks + 59) / 60}s") :
            run.Growth.Pending > 0 ? $"剑诀待领 ×{run.Growth.Pending} · 清完这一潮后在休整时领取" : "";
        if (_v12Note.Text != note) _v12Note.Text = note;
        _v12Note.Visible = note.Length != 0;
        if (!_v12RecapShown && run.Clock.Phase is V12Phase.Defeat or V12Phase.Victory)
        {
            _v12RecapShown = true;
            _v12Menu.Show();
            V12ClearMenu();
            _v12MenuBody.AddChild(V12MakeLabel(run.Clock.Phase == V12Phase.Victory ? "破关 · 归府" : "剑折 · 归府", 28));
            if (run.MetaRecapCopy is { } recap)
            {
                _v12MenuBody.AddChild(V12MakeLabel(recap.Progress, 19));
                foreach (string text in new[] { recap.Retained, recap.Discoveries, recap.Next })
                {
                    if (text.Length == 0) continue;
                    var copy = V12MakeLabel(text, 16);
                    copy.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                    _v12MenuBody.AddChild(copy);
                }
            }
            else _v12MenuBody.AddChild(V12MakeLabel($"斩妖 {run.Facts.Kills}", 19));
            string equipped = run.DescribeBook();
            if (equipped.Length > 0)
            {
                var summary = V12MakeLabel("本局剑谱 · " + equipped, 14);
                summary.AddThemeColorOverride("font_color", InkUiTheme.MutedInk);
                summary.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                _v12MenuBody.AddChild(summary);
            }
            if (run.Error.Length > 0) _v12MenuBody.AddChild(V12MakeLabel("结算待重试：" + run.Error, 16));
            if (run.HasSaveConflict && run.Error.Length > 0)
                V12Button(_v12MenuBody, "重载最近安全点", V12ReloadConflict);
            else V12Button(_v12MenuBody, "回洞府", () => { if (run.Finish()) V12EnterHome(); });
        }
    }
}
