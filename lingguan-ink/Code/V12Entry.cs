using System;
using Godot;

namespace LingguanInk;

public partial class InkGame
{
    private bool _v12Entry, _v12Select;
    private readonly V12PlayerInput _v12Input = new();
    private BaseButton? _v12EnterTarget;
    private V12Run? _v12;
    private V12Run? _v12SuspendedAtRest;
    private V12HomeRehearsal? _v12Rehearsal;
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
    private ScrollContainer _v12MenuScroll = null!;
    private HBoxContainer _v12MenuFooter = null!;
    private bool _v12RecapShown, _v12EntryError;
    private InkBossContactRelief _v12ContactLayer = null!;
    private HBoxContainer _v12RestActions = null!;

    private void InitV12Entry(string? isolatedSave = null)
    {
        _v12Entry = true;
        _ = V12MetaStore.V12WarmCheckpointCodecsAsync();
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
        V12CreatePracticeExit();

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
        var menuLayout=new VBoxContainer();
        _v12Menu.AddChild(menuLayout);
        _v12MenuScroll=new ScrollContainer{HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            FollowFocus=true,SizeFlagsVertical=Control.SizeFlags.ExpandFill};
        menuLayout.AddChild(_v12MenuScroll);
        _v12MenuBody = new VBoxContainer {SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};
        _v12MenuBody.AddThemeConstantOverride("separation", 8);
        _v12MenuScroll.AddChild(_v12MenuBody);
        _v12MenuFooter=new HBoxContainer{Alignment=BoxContainer.AlignmentMode.Center};
        menuLayout.AddChild(_v12MenuFooter);
        _v12Menu.Hide();

        _v12Home = new V12HomeLayer();
        AddChild(_v12Home);
        _v12Home.DepartRequested += V12Depart;
        _v12Home.TrialRequested += V12StartTrial;
        _v12Home.RehearsalRequested += V12StartRehearsal;
        _v12Home.ResumeRequested += V12Resume;
        _v12Home.RecheckStorageRequested += V12RecheckStorage;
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
        _v12 = null; _v12SuspendedAtRest = null; _v12Rehearsal=null;
        V12ShowPracticeExit(null);
        _v12Select = _v12RecapShown = _v12EntryError = false;
        _v12Menu.Hide(); _v12GrowthHud.Hide(); _hud.Hide(); _v12BladeArt.Hide(); _v12BladeArt.Sim = null;
        _v12Home.Enter(_v12Store,_v12Store.Active!=null,V12HomeLayer.NoticeFor(_v12Store));
        V12SetBattlefieldVisible(false);
        _v12Pane.Hide();
        V12ShieldControls();
    }

    private void V12RecheckStorage()
    {
        if (_v12Store == null) return;
        _v12Store.Reload(V12Run.ValidateCheckpoint);
        V12EnterHome();
    }

    private void V12Depart(bool quick)
    {
        if (_v12Store is not { Readable:true, WriteProtected:false }) return;
        if (_v12Store.Active != null) { V12Resume(); return; }
        if (quick && _v12Store.Profile.LastStarter is { } school)
        {
            V12Start(school,_v12Store.Profile.LastVoltStarter);
            return;
        }
        _v12Home.Leave();
        _v12Pane.Show();
        _v12RestActions.Hide();
        _v12Note.Hide();
        _v12Select = true; _v12EntryError = false; _v12Menu.Show();
        V12ClearMenu();
        _v12MenuBody.AddChild(V12MakeLabel("下山 · 选初始剑式", 27));
        _v12MenuBody.AddChild(V12MakeLabel("只决定第一诀。其他操作开局可用，途中也能换路。", 16));
        var initialStarter=V12Button(_v12MenuBody, "1 · 回锋｜横移收剑，穿过整列", () => V12Start(SwordSchool.ReturnEdge));
        initialStarter.Name="ReturnStarter";
        V12Button(_v12MenuBody, "2 · 鸣雷｜先打扎堆的敌人，让雷接着跳", () => V12Start(SwordSchool.Thunder)).Name="ThunderStarter";
        V12Button(_v12MenuBody, "3 · 燃灯｜引敌走进火区", () => V12Start(SwordSchool.Lantern)).Name="LanternStarter";
        bool volt=_v12Store.Unlocks.VoltStarter;
        var variant=V12Button(_v12MenuBody,volt?"4 · 伏雷剑式：近敌种雷":"4 · 伏雷剑式（未解锁）",
            ()=>V12Start(SwordSchool.Thunder,true));
        variant.Name="VoltStarter";variant.Disabled=!volt;
        variant.FocusMode=volt?Control.FocusModeEnum.All:Control.FocusModeEnum.None;
        var condition=V12MakeLabel(volt?"伏雷代替引雷装入发剑，其他流派仍可修习。":InkMetaContent.UnlockHint,14);
        condition.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        _v12MenuBody.AddChild(condition);
        V12Button(_v12MenuBody, "回洞府", () => V12EnterHome()).Name="BackToCourtyard";
        V12ShieldControls();
        initialStarter.GrabFocus();
    }

    private void V12Start(SwordSchool school,bool voltStarter=false)
    {
        if (_v12Store == null) return;
        try { V12BindRun(V12Run.Begin(_run, GrowthRunSeed(), school, _v12Store,voltStarter)); }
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

    private void V12StartRehearsal(V12HomeRehearsal request)
    {
        if (!_v12Home.Active || _v12Store?.Active!=null) return;
        var trial=V12Run.BeginPractice(_lab,V12HomeRehearsal.PracticeSeed,SwordSchool.ReturnEdge);
        if (!request.Apply(trial)) return;
        _v12Rehearsal=request;
        V12BindRun(trial);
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
        var rehearsal = _v12Rehearsal;
        V12EnterHome();
        if (rehearsal!=null) _v12Home.ReturnFromRehearsal(rehearsal.Name,evidence);
        else _v12Home.ReturnFromTrial(evidence);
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
        _v12GrowthHud.SaveIssue = () => run.HasSaveConflict
            ? "另一会话已保存。请按 Esc 退出面板，再重载最近安全点。"
            : run.Error.Length > 0 ? run.Error
            : !run.Practice && _v12Store?.WriteProtected == true ? _v12Store.LastWarning : "";
        _v12GrowthHud.Bind(run.Growth, run.Sim, () => { }, V12ShieldControls, commit:run.CommitGrowth);
        V12ShowPracticeExit(run);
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
        _v12Input.Boundary(V12PhysicalDown());
        _v12EnterTarget=null;
        _v12?.ClearInput();
    }

    private void V12ClearMenu()
    {
        foreach (Container container in new Container[]{_v12MenuBody,_v12MenuFooter})
            foreach (Node child in container.GetChildren()) { container.RemoveChild(child); child.QueueFree(); }
        _v12MenuScroll.ScrollVertical=0;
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
        if (_v12Store.Active != null && !_v12Store.WriteProtected) V12Resume();
        else V12EnterHome();
    }

    private void V12SaveExit()
    {
        if (_v12 is not { } run || run.Growth.Paused) return;
        if (run.Save()) GetTree().Quit();
    }

    private void V12EntryInput(InputEvent e)
    {
        V12ObserveAction(e);
        if (_v12Home.Active) return;
        // Space is still a combat dash when the new exit control has keyboard focus.
        if (V12PracticeExitConsumesSpace(e)) { GetViewport().SetInputAsHandled(); return; }
        if (V12FocusedEnter(e)) return;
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
                    case Key.Key4 when _v12Store?.Unlocks.VoltStarter==true: V12Start(SwordSchool.Thunder,true); break;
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
                if (key.Keycode == Key.R) V12ConfirmRecap(_v12);
                return;
            }
            if (_v12.Clock.CanSave)
            {
                if (key.Keycode == Key.B) V12RequestAdvance(true);
                if (key.Keycode == Key.F10) V12SaveExit();
                if (key.Keycode == Key.P) V12StartRestTrial();
                return;
            }
            if (key.Keycode == Key.F && !_v12.Practice) Sim.V12TideInteract();
        }
    }

    private bool V12FocusedEnter(InputEvent e)
    {
        if(e is not InputEventKey key || key.Keycode is not (Key.Enter or Key.KpEnter))return false;
        if(!key.Pressed && _v12EnterTarget is { } target)
        {
            _v12EnterTarget=null;
            GetViewport().SetInputAsHandled();
            if(GodotObject.IsInstanceValid(target) && target.IsVisibleInTree() && !target.Disabled &&
                ReferenceEquals(GetViewport().GuiGetFocusOwner(),target))
                target.EmitSignal(BaseButton.SignalName.Pressed);
            return true;
        }
        if(!key.Pressed || key.CtrlPressed || key.AltPressed || key.MetaPressed ||
            _v12 is not { } run || !(run.Clock.CanSave || run.Clock.Phase is V12Phase.Defeat or V12Phase.Victory) ||
            GetViewport().GuiGetFocusOwner() is not BaseButton focus || !focus.IsVisibleInTree() ||
            !(_v12GrowthHud.IsAncestorOf(focus) || _v12RestActions.IsAncestorOf(focus) || _v12Menu.IsAncestorOf(focus)))
            return false;
        // Scoped keyboard routing follows mouse-button release semantics. The route
        // is explicit even if a platform's ui_accept mapping leaves Enter unhandled.
        if(!key.Echo) _v12EnterTarget=focus;
        GetViewport().SetInputAsHandled();
        return true;
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!_v12Entry || _v12Home.Active || _v12Select || _v12EntryError ||
            _v12 is not { } run || e is not InputEventKey { Pressed:true, Echo:false } key ||
            key.CtrlPressed || key.AltPressed || key.MetaPressed ||
            key.Keycode is not (Key.Enter or Key.KpEnter)) return;
        // Buttons get ui_accept first; only an unclaimed Enter is the global fallback.
        if (run.Clock.Phase is V12Phase.Defeat or V12Phase.Victory) V12ConfirmRecap(run);
        else if (run.Clock.CanSave && !run.Growth.Paused)
        {
            if (run.HasSaveConflict) V12ReloadConflict();
            else V12RequestAdvance(false);
        }
        else return;
        GetViewport().SetInputAsHandled();
    }

    public override void _Notification(int what)
    {
        if (what != NotificationApplicationFocusOut || !_v12Entry) return;
        _v12Input.FocusLost();
        _v12EnterTarget=null;
        _v12?.ClearInput();
    }

    private static V12InputKey V12PhysicalDown()
    {
        V12InputKey mask=0;
        if (Input.IsKeyPressed(Key.J)) mask|=V12InputKey.J;
        if (Input.IsKeyPressed(Key.K)) mask|=V12InputKey.K;
        if (Input.IsKeyPressed(Key.E)) mask|=V12InputKey.E;
        if (Input.IsKeyPressed(Key.Space)) mask|=V12InputKey.Space;
        if (Input.IsKeyPressed(Key.Q)) mask|=V12InputKey.Q;
        if (Input.IsMouseButtonPressed(MouseButton.Left)) mask|=V12InputKey.LeftMouse;
        if (Input.IsMouseButtonPressed(MouseButton.Right)) mask|=V12InputKey.RightMouse;
        return mask;
    }

    private void V12ObserveAction(InputEvent e)
    {
        V12InputKey action;
        bool pressed, modifiers=false;
        if (e is InputEventKey { Echo:false } k)
        {
            action=(k.Keycode!=Key.None?k.Keycode:k.PhysicalKeycode) switch
            {
                Key.J=>V12InputKey.J, Key.K=>V12InputKey.K, Key.E=>V12InputKey.E,
                Key.Space=>V12InputKey.Space, Key.Q=>V12InputKey.Q, _=>V12InputKey.None
            };
            pressed=k.Pressed;
            modifiers=k.CtrlPressed||k.AltPressed||k.MetaPressed;
        }
        else if (e is InputEventMouseButton m)
        {
            action=m.ButtonIndex switch { MouseButton.Left=>V12InputKey.LeftMouse, MouseButton.Right=>V12InputKey.RightMouse, _=>V12InputKey.None };
            pressed=m.Pressed;
            // Keep tracking both physical edges but don't cast a sword on GUI mouse-down.
            modifiers=pressed && action==V12InputKey.LeftMouse && V12PracticeExitHit(m.Position);
        }
        else return;
        if (action==0) return;
        bool playing = !_v12Home.Active && !_v12EntryError && _v12?.Clock.Phase==V12Phase.Fighting;
        _v12Input.Observe(action,pressed,Time.GetTicksUsec(),playing,playing?GetGlobalMousePosition():default,
            playing&&action==V12InputKey.Space?V12ReadMove():default,acceptPress:!modifiers);
    }

    private static Vector2 V12ReadMove()
    {
        static bool KeyHeld(Key physical, Key arrow) => Input.IsPhysicalKeyPressed(physical) || Input.IsKeyPressed(arrow);
        return new(
            (KeyHeld(Key.D, Key.Right) ? 1 : 0) - (KeyHeld(Key.A, Key.Left) ? 1 : 0),
            (KeyHeld(Key.S, Key.Down) ? 1 : 0) - (KeyHeld(Key.W, Key.Up) ? 1 : 0));
    }

    private void V12Process(double dt)
    {
        if (_v12 is not { } run || _v12Home.Active || _v12EntryError) return;
        var pointer = GetGlobalMousePosition();
        ulong now=Time.GetTicksUsec();
        if (_v12Input.HasBlockedKeys) _v12Input.ReconcileBlocked(V12PhysicalDown());
        var before=run.Clock.Phase;
        bool playing=before==V12Phase.Fighting;
        var commands=_v12Input.Take(now,playing);
        var view = GetViewport().GetVisibleRect().Size;
        if (view.X > 2 && view.Y > 2) Sim.VisibleHalf = view * .5f;
        if (_hud.ShowMeter && run.Clock.Phase == V12Phase.Fighting) Sim.Meter.RecordFrame((float)dt * 1000);
        run.Step(dt, new InputFrame
        {
            Move = V12ReadMove(), AimWorld = pointer, AimDir = (pointer - Sim.World.Hero.Pos).Normalized(),
            LightHeld = playing && _v12Input.FireHeld, RecallHeld = playing && _v12Input.RecallHeld,
            SwordCommands=commands, SwordRecallHeldSeconds=_v12Input.RecallSeconds(now)
        });

        if (before!=run.Clock.Phase) { V12ShieldControls(); V12ShowPracticeExit(run); }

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
        bool canChallenge=buttons && !run.HasSaveConflict && Sim.V12TideCanChallenge;
        if (_v12ChallengeButton!.Visible!=canChallenge)
        {
            _v12ChallengeButton.Visible=canChallenge;
            if (canChallenge && _v12Store!=null)
            {
                var quote=_v12Store.FinaleQuote(early:true);
                var full=_v12Store.FinaleQuote(early:false);
                string early=quote.Materials==0 && quote.Cultivation==0
                    ? "提前决战 · 已入账收益保留；本次不另发首胜赏。"
                    : $"提前决战 · 已入账收益保留，首胜另得 {quote.Materials} 灵材、{quote.Cultivation} 修为。";
                _v12ChallengeButton.TooltipText=early+
                    $"\n完整十五潮的决战另得 {full.Materials} 灵材、{full.Cultivation} 修为。";
            }
        }
        string note = run.Growth.Paused || run.Clock.Phase is V12Phase.Defeat or V12Phase.Victory ? "" :
            run.Practice ? (_v12Rehearsal?.Progress(run.TrialResult) ??
                V12HomeLayer.TrialProgress(run.TrialResult, _v12SuspendedAtRest != null,
                    _v12Store?.Profile.TrialSeal == 1)) :
            _v12Store?.WriteProtected == true ? _v12Store.LastWarning :
            run.Clock.CanSave ? (run.Error.Length > 0 ? "安全点尚未保存：" + run.Error :
                $"休整 {(run.Clock.RestTicks + 59) / 60}s" +
                (_v12GrowthHud.RestPendingText.Length == 0 ? "" : " · " + _v12GrowthHud.RestPendingText)) :
            _v12GrowthHud.CombatPendingText;
        if (_v12Note.Text != note) _v12Note.Text = note;
        _v12Note.Visible = note.Length != 0;
        if (!_v12RecapShown && run.Clock.Phase is V12Phase.Defeat or V12Phase.Victory) V12ShowRecap(run);
    }

    private void V12ConfirmRecap(V12Run run)
    {
        if (run.Error.Length>0 && run.HasSaveConflict) { V12ReloadConflict(); return; }
        if (run.Finish()) V12EnterHome();
        else V12ShowRecap(run);
    }

    private static string V12DefeatAdvice(V12Hazard hazard)=>hazard switch
    {
        V12Hazard.CrowdContact=>"最后一击：近身妖物。试着从稀疏侧脱围，再斜收穿过敌列。",
        V12Hazard.Charge=>"最后一击：冲锋。看到红色长道时，往侧面闪开。",
        V12Hazard.GroundSlam=>"最后一击：砸地。先离开预警范围，再等回剑穿入。",
        V12Hazard.Volley=>"最后一击：首领剑雨。找扇面缺口，不要直线后退。",
        V12Hazard.Archer=>"最后一击：远程射击。横移躲开，或先用飞剑打断敌人。",
        _=>""
    };

    private void V12ShowRecap(V12Run run)
    {
        _v12RecapShown=true;
        _v12Menu.Show();
        V12ClearMenu();
        _v12MenuBody.AddChild(V12MakeLabel(run.Clock.Phase==V12Phase.Victory?"破关 · 归府":"剑折 · 归府",28));
        bool blocked=run.Error.Length>0;
        void Wrapped(string text,int size)
        {
            if(text.Length==0)return;
            var copy=V12MakeLabel(text,size);
            copy.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            _v12MenuBody.AddChild(copy);
        }
        if (blocked)
        {
            Wrapped(run.HasSaveConflict?"另一个会话已经更新安全点。请重载，未保存的变更不会覆盖存档。":
                "结算尚未写入。解除占用后可重试；已写入的波末收益不会重复发放。",17);
            string error=run.Error.Length>225?run.Error[..225]+"…":run.Error;
            Wrapped(error,14);
        }
        else
        {
            if (run.Clock.Phase==V12Phase.Defeat) Wrapped(V12DefeatAdvice(run.Sim.V12DefeatHazard),16);
            if (run.MetaRecapCopy is { } recap)
            {
                Wrapped(recap.Progress,19);
                Wrapped(recap.Retained,16);
                Wrapped(recap.Links,16);
                Wrapped(recap.Discoveries,16);
                Wrapped(recap.Evolution,16);
                Wrapped(recap.Unlocked,16);
                Wrapped(recap.Next,16);
            }
            else Wrapped($"斩妖 {run.Facts.Kills}",19);
            Wrapped(_v12GrowthHud.TerminalPendingText,15);
            string equipped=run.DescribeBook();
            if(equipped.Length>0)Wrapped("本局剑谱 · "+equipped,14);
        }
        var button=V12Button(_v12MenuFooter, blocked && run.HasSaveConflict?"重载最近安全点":
            blocked?"重试结算并归府":"回洞府",()=>V12ConfirmRecap(run));
        button.GrabFocus();
    }
}
