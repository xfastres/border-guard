using Godot;

namespace LingguanInk;

public partial class InkGame : Node2D
{
    private readonly CombatSimulation _run = new();
    private readonly CombatSimulation _lab = new(true);
    public CombatSimulation Sim { get; private set; } = null!;
    private InkFormationLayer _forms = null!;
    private InkDangerLayer _danger = null!;
    private readonly bool[] _number = new bool[6];
    private bool _prevF3, _prevF4, _prevEscape;
    private bool _blockMouse, _prevT;

    private Camera2D _camera = null!;
    private InkGroundRenderer _ground = null!;
    private InkActorRenderer _actors = null!;
    private InkVfxRenderer _vfx = null!;
    private InkWindAshLayer _windAsh = null!;
    private InkHud _hud = null!;
    private InkAudio _audio = null!;

    private bool _prevLeftMouse;
    private bool _prevRightMouse;
    private bool _prevJ;
    private bool _prevK;
    private bool _prevSpace;
    private bool _prevE;
    private bool _prevQ;
    private bool _prevTab;
    private bool _prevR;
    private bool _prevB;
    private bool _prevF2;
    private bool _prevF6;
    private bool _prevF7;
    private int _previewFrame = -1;
    private int _shot = -1;
    private string _shotDir = "";
    private int _renderBench = -1;
    private int _renderPack;
    private int _feel = -1;
    private string _feelDir = "";
    private readonly float[] _renderMs = new float[240];
    public override void _Ready()
    {
        _camera = GetNode<Camera2D>("WorldCamera");
        _ground = GetNode<InkGroundRenderer>("GroundLayer");
        _actors = GetNode<InkActorRenderer>("ActorLayer");
        _vfx = GetNode<InkVfxRenderer>("VfxGlowLayer");
        _windAsh = new InkWindAshLayer { Name = "SwordWindAsh" };
        AddChild(_windAsh);
        _vfx.WindAsh = _windAsh;
        _hud = GetNode<InkHud>("HudLayer");

        _audio = new InkAudio();
        AddChild(_audio);

        _forms = new InkFormationLayer { ZIndex = -3 };
        AddChild(_forms);
        _danger = new InkDangerLayer { ZIndex = 15 };
        AddChild(_danger);
        bool tools = System.Array.Exists(OS.GetCmdlineUserArgs(), arg => arg.StartsWith("--ink-", System.StringComparison.Ordinal) && !arg.StartsWith("--ink-seed=", System.StringComparison.Ordinal));
        // This opt-in growth run never opens the gameplay journal or reads owner unlocks.
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--ink-lantern-trial") >= 0)
        {
            _run.EnableLanternEvolutionTrial();
            _run.BeginGrowthRun(GrowthRunSeed());
        }
        else _run.Reset();
        BindSession(_run);
        if (!tools) InitV12Entry();
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--ink-v12-entry-check") >= 0)
            Callable.From(V12CheckEntry).CallDeferred();
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--ink-growth-preview") >= 0)
        {
            _run.BeginGrowthRun(97);
            _growthPreview = 0;
        }
        if (System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--ink-preview") >= 0)
            _previewFrame = 0;
        var userArgs = OS.GetCmdlineUserArgs();
        if (System.Array.IndexOf(userArgs, "--ink-benchmark") >= 0)
            RunBatch(() => InkBench.Benchmark());
        if (System.Array.IndexOf(userArgs, "--ink-soak") >= 0)
            RunBatch(InkAudit.RunSoak);
        if (System.Array.IndexOf(userArgs, "--ink-shots") >= 0)
        {
            _shotDir = System.IO.Path.Combine(System.IO.Directory.GetParent(ProjectSettings.GlobalizePath("res://").TrimEnd('\\', '/'))?.FullName ?? ".", "ink-out", "shots");
            System.IO.Directory.CreateDirectory(_shotDir);
            _lab.Reset();
            _lab.Invincible = true;
            _lab.Assist = true;
            _lab.ApplyPreset(1);
            _lab.PracticePack(40, 20261217);
            _lab.World.ManualOpen = false;
            BindSession(_lab);
            _shot = 0;
        }
        if (System.Array.IndexOf(userArgs, "--ink-balance") >= 0)
            RunBatch(() => InkBench.Balance());
        if (System.Array.IndexOf(userArgs, "--ink-smoke") >= 0)
            RunBatch(() => { InkRmbAimChecks.Run(this); InkMemoryTradeChecks.Run(this); InkBookKeyChecks.Run(this); InkUltimateDashChecks.Run(this); InkSmoke.Run(); });
        if (System.Array.IndexOf(userArgs, "--ink-v12-checks") >= 0)
            RunBatch(() =>
            {
                V12SessionChecks.Run(); CombatSimulation.V12VerifyBossSlam(); CombatSimulation.V12VerifyTightCombatBounds(); CombatSimulation.V12VerifyAuditCorrections(); GD.Print(V12SwordChecks.Run()); GD.Print(V12BuildChecks.Run());
                V12TideChecks.Run(); V12GrowthChecks.Run(); V12MetaChecks.Run(); V12HomeChecks.Run(this);
                GD.Print("INK V1.2 MODULE CHECKS PASS");
            });
        if (System.Array.IndexOf(userArgs, "--ink-v12-replay") >= 0)
            RunBatch(V12Replay.Run);
        if (System.Array.IndexOf(userArgs, "--ink-v12-player-matrix") >= 0)
            RunBatch(V12PlayerMatrix.Run);
        if (System.Array.IndexOf(userArgs, "--ink-audit") >= 0)
            RunBatch(() => { InkAudit.RunInput(); InkAudit.RunClock(); InkAudit.RunHorde(); });
        if (System.Array.IndexOf(userArgs, "--ink-feel") >= 0)
        {
            _feelDir = System.IO.Path.Combine(System.IO.Directory.GetParent(ProjectSettings.GlobalizePath("res://").TrimEnd('\\', '/'))?.FullName ?? ".", "ink-out", "feel");
            System.IO.Directory.CreateDirectory(_feelDir);
            _lab.Reset();
            _lab.Invincible = true;
            _lab.Assist = false;
            _lab.AutoSlash = true;
            _lab.ApplyPreset(1);
            BindSession(_lab);
            PlaceFeel(1, 118f);
            _feel = 0;
        }
        if (System.Array.IndexOf(userArgs, "--ink-render") >= 0)
        {
            _lab.Reset();
            _lab.Invincible = true;
            _lab.Assist = true;
            int renderCount = 200;
            foreach (var arg in userArgs)
            {
                const string key = "--render-count=";
                if (arg.StartsWith(key) && int.TryParse(arg.Substring(key.Length), out int parsed))
                    renderCount = Mathf.Clamp(parsed, 1, 600);
            }
            _lab.ApplyPreset(4);
            _renderPack = renderCount;
            _lab.PracticePack(renderCount, 20261217);
            _lab.World.ManualOpen = false;
            BindSession(_lab);
            _renderBench = 0;
        }
    }

    private void RunBatch(System.Action run)
    {
        // SceneTree.Quit is deferred. A CLI audit has no interactive frames; do not start
        // gameplay or an AudioStreamPlayback on a stray frame while the tree is exiting.
        SetProcess(false);
        SetProcessInput(false);
        try
        {
            run();
            GetTree().Quit();
        }
        catch (System.Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private void BindSession(CombatSimulation session)
    {
        Sim = session;
        _blockMouse = true;
        _forms.World = Sim.World;
        _danger.World = Sim.World;
        _danger.JourneySim = session;
        _ground.Bind(Sim.World);
        _ground.BindJourney(Sim);
        _actors.Bind(Sim.World);
        _actors.V12BladeView = Sim.V12Enabled ? Sim.V12Swords : null;
        _vfx.Bind(Sim.World);
        _windAsh.Bind(session, session.IsSwordWind);
        _hud.Bind(Sim);
    }

    public override void _Input(InputEvent @event)
    {
        if (_v12Entry) { V12EntryInput(@event); return; }
        if (Sim.World.ManualOpen || Sim.World.GameOver || Sim.World.Victory) return;
        Vector2 move = ReadMove();
        Vector2 aim = ReadAim(move, Input.IsKeyPressed(Key.J) || Input.IsKeyPressed(Key.K));
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.F)
            {
                if (key.ShiftPressed && (key.CtrlPressed || key.AltPressed || key.MetaPressed)) return;
                Sim.TryJourneyInteract(spendSandForIntent: key.ShiftPressed);
                return;
            }
            InputFrame edge = key.Keycode switch
            {
                Key.J => new InputFrame { LightPressed = true, Move = move, AimDir = aim },
                Key.K => new InputFrame { HeavyPressed = true, Move = move, AimDir = aim },
                Key.Space => new InputFrame { DashPressed = true, Move = move, AimDir = aim },
                Key.E => new InputFrame { FlyingPressed = true, Move = move, AimDir = aim },
                Key.Q => new InputFrame { UltPressed = true, Move = move, AimDir = aim },
                _ => default
            };
            if (edge.LightPressed || edge.HeavyPressed || edge.DashPressed || edge.FlyingPressed || edge.UltPressed)
                Sim.CaptureEdge(edge);
        }
        else if (@event is InputEventMouseButton mouse && mouse.Pressed && !_blockMouse)
        {
            if (mouse.ButtonIndex == MouseButton.Left)
                Sim.CaptureEdge(new InputFrame { LightPressed = true, Move = move, AimDir = aim });
            else if (mouse.ButtonIndex == MouseButton.Right)
                Sim.CaptureEdge(new InputFrame { HeavyPressed = true, Move = move, AimDir = ReadAim(move, keyAim: false) });
        }
    }

    private void SyncAttackKeys()
    {
        _prevLeftMouse = Input.IsMouseButtonPressed(MouseButton.Left);
        _prevRightMouse = Input.IsMouseButtonPressed(MouseButton.Right);
        _prevJ = Input.IsKeyPressed(Key.J);
        _prevK = Input.IsKeyPressed(Key.K);
        _prevSpace = Input.IsKeyPressed(Key.Space);
        _prevE = Input.IsKeyPressed(Key.E);
        _prevQ = Input.IsKeyPressed(Key.Q);
    }

    private static Vector2 ReadMove()
    {
        Vector2 move = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move.Y -= 1f;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Y += 1f;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move.X -= 1f;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1f;
        return move;
    }

    private Vector2 ReadAim(Vector2 move, bool keyAim)
    {
        Vector2 toMouse = GetGlobalMousePosition() - Sim.World.Hero.Pos;
        if (keyAim && move.LengthSquared() > 0.01f) return move.Normalized();
        return toMouse.LengthSquared() > 4f ? toMouse.Normalized() : Sim.World.Hero.AimDir;
    }

    private void AdvanceShots()
    {
        _shot++;
        if (_shot == 50) SaveShot("01-combat");
        if (_shot == 51) _hud.ShowMeter = true;
        if (_shot == 80) SaveShot("02-meter");
        if (_shot == 81) { _hud.ShowMeter = false; Sim.World.ManualOpen = true; }
        if (_shot == 110) SaveShot("03-manual");
        if (_shot == 111)
        {
            Sim.World.ManualOpen = false;
            Sim.ApplyPreset(4);
            Sim.PracticePack(60, 20261217);
            Sim.World.ManualOpen = false;
            Sim.Invincible = true;
        }
        if (_shot == 175) SaveShot("04-net");
        if (_shot == 176) { Sim.ApplyPreset(5); Sim.PracticePack(60, 20261217); Sim.World.ManualOpen = false; Sim.Invincible = true; }
        if (_shot == 250) SaveShot("05-garden");
        if (_shot == 251) { Sim.ApplyPreset(6); Sim.PracticePack(60, 20261217); Sim.World.ManualOpen = false; Sim.Invincible = true; }
        if (_shot == 330) SaveShot("06-fault");
        if (_shot == 331) { Sim.PracticePack(30, 20261217); Sim.World.ManualOpen = false; Sim.SummonBossNow(); }
        if (_shot == 420) SaveShot("07-boss");
        if (_shot == 421) GetTree().Quit();
    }

    private InputFrame AdvanceFeel()
    {
        int t = _feel++;
        if (t == 0) PlaceFeel(1, 118f);
        if (t == 8 || t == 16 || t == 28 || t == 40) SaveFeel("duel-" + t);
        if (t == 48)
        {
            _lab.ApplyPreset(1);
            BindSession(_lab);
            PlaceFeel(10, 132f);
        }
        if (t == 70 || t == 96) SaveFeel("pack-" + t);
        if (t == 110)
        {
            _lab.ApplyPreset(2);
            BindSession(_lab);
            PlaceFeel(12, 140f);
        }
        if (t == 124) SaveFeel("thunder");
        if (t == 160)
        {
            _lab.ApplyPreset(3);
            BindSession(_lab);
            PlaceFeel(12, 140f);
        }
        if (t == 172) SaveFeel("lantern");
        if (t == 210)
        {
            _lab.ApplyPreset(4);
            BindSession(_lab);
            _lab.Assist = true;
            PlaceFeel(16, 150f);
        }
        if (t == 230) SaveFeel("net");
        if (t == 280)
        {
            _lab.ApplyPreset(6);
            BindSession(_lab);
            _lab.Assist = true;
            PlaceFeel(16, 160f);
        }
        if (t == 300) SaveFeel("fault");
        if (t == 360)
        {
            _lab.World.ShowNumbers = false;
            _lab.World.ReduceShake = true;
            _lab.World.LowVfx = true;
            _lab.ApplyPreset(1);
            BindSession(_lab);
            PlaceFeel(8, 130f);
        }
        if (t == 400) SaveFeel("quiet");
        if (t == 420) GetTree().Quit();
        bool heavy = t == 34;
        return new InputFrame { AimDir = Vector2.Right, HeavyPressed = heavy };
    }

    private void PlaceFeel(int count, float radius)
    {
        _lab.SpawnLab(6, count, 3);
        _lab.World.ManualOpen = false;
        _lab.Invincible = true;
        _lab.AutoSlash = true;
        for (int i = 0; i < _lab.World.Enemies.Count; i++)
        {
            float arc = count <= 1 ? 0f : -0.8f + i * 1.6f / (count - 1);
            _lab.World.Enemies[i].Pos = Vector2.FromAngle(arc) * radius;
        }
    }

    private void SaveFeel(string name)
    {
        var image = GetViewport().GetTexture().GetImage();
        image.SavePng(System.IO.Path.Combine(_feelDir, name + ".png"));
        GD.Print($"FEEL {name}");
    }

    private void SaveShot(string name)
    {
        var image = GetViewport().GetTexture().GetImage();
        image.SavePng(System.IO.Path.Combine(_shotDir, name + ".png"));
        GD.Print($"SHOT {name}");
    }

    private static int GrowthRunSeed()
    {
        const string prefix = "--ink-seed=";
        foreach (string arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith(prefix, System.StringComparison.Ordinal) &&
                int.TryParse(arg.AsSpan(prefix.Length), out int seed)) return seed;
        return System.Random.Shared.Next();
    }

    public override void _Process(double delta)
    {
        if (_v12Entry) { V12Process(delta); return; }
        float dt = (float)delta;

        bool f4 = Input.IsKeyPressed(Key.F4);
        if (f4 && !_prevF4)
        {
            _run.ClearCombatInput();
            _lab.ClearCombatInput();
            if (Sim.Lab) BindSession(_run);
            else
            {
                _lab.Reset();
                _lab.CopyAutoSkills(_run);
                _lab.Invincible = true;
                _lab.Slow = false;
                _lab.Reinforcements = true;
                _lab.World.LowVfx = _run.World.LowVfx;
                _lab.World.ReduceShake = _run.World.ReduceShake;
                _lab.World.ShowNumbers = _run.World.ShowNumbers;
                _lab.World.DetailedNumbers = _run.World.DetailedNumbers;
                _lab.World.ManualOpen = true;
                _lab.ApplyPreset(4);
                BindSession(_lab);
            }
            SyncAttackKeys();
        }
        _prevF4 = f4;
        bool f3 = Input.IsKeyPressed(Key.F3);
        if (f3 && !_prevF3) _hud.ShowMeter = !_hud.ShowMeter;
        _prevF3 = f3;

        bool rDown = Input.IsKeyPressed(Key.R);
        bool restarted = rDown && !_prevR;
        if (restarted && Sim.GrowthActive && _journal != null)
            restarted = _journal.CanStartNextRun(Input.IsKeyPressed(Key.Shift));
        if (restarted)
        {
            if (Sim.GrowthActive) BeginJournalRun();
            else Sim.Reset();
            if (Sim.Lab) Sim.Reinforcements = true;
            SyncAttackKeys();
        }
        _prevR = rDown;

        bool bDown = Input.IsKeyPressed(Key.B);
        if (bDown && !_prevB) Sim.SummonBossNow();
        _prevB = bDown;

        bool f2Down = Input.IsKeyPressed(Key.F2);
        if (f2Down && !_prevF2) Sim.World.LowVfx = !Sim.World.LowVfx;
        _prevF2 = f2Down;
        if (Input.IsKeyPressed(Key.F6) && !_prevF6) Sim.World.CycleNumbers();
        _prevF6 = Input.IsKeyPressed(Key.F6);
        if (Input.IsKeyPressed(Key.F7) && !_prevF7) Sim.World.ReduceShake = !Sim.World.ReduceShake;
        _prevF7 = Input.IsKeyPressed(Key.F7);

        bool tDown = Input.IsKeyPressed(Key.T);
        if (tDown && !_prevT && !Sim.World.GameOver && !Sim.World.Victory)
        {
            Sim.AutoSlash = !Sim.AutoSlash;
            Sim.World.LightBufferTimer = 0f;
            Sim.World.EmitAudio("chime");
        }
        _prevT = tDown;
        bool tabDown = Input.IsKeyPressed(Key.Tab);
        bool escape = Input.IsKeyPressed(Key.Escape);
        if (tabDown && !_prevTab && !Sim.NeedsStarter && !Sim.World.Victory && !Sim.World.GameOver)
        {
            Sim.World.ManualOpen = !Sim.World.ManualOpen;
            Sim.World.EmitAudio("chime");
        }
        if (escape && !_prevEscape && !Sim.NeedsStarter) Sim.World.ManualOpen = false;
        _prevEscape = escape;
        _prevTab = tabDown;
        for (int i = 0; i < _number.Length; i++)
        {
            bool down = Input.IsKeyPressed((Key)((int)Key.Key1 + i));
            if (down && !_number[i])
            {
                if (Sim.Lab)
                {
                    Sim.ApplyPreset(i + 1);
                    SyncAttackKeys();
                }
                else if (i < 3 && Sim.NeedsStarter) Sim.ChooseGrowthStarter((SwordSchool)i);
                else if (i == 3 && Sim.NeedsStarter) Sim.ChooseMetaStarter();
                else if (i < 3 && Sim.GrowthOffer is { } offer && i < offer.Rows.Count)
                    Sim.AcceptGrowth(offer.Rows[i]);
            }
            _number[i] = down;
        }

        Vector2 move = ReadMove();

        if (Sim.World.ManualOpen) _blockMouse = true;
        else if (!Input.IsMouseButtonPressed(MouseButton.Left) && !Input.IsMouseButtonPressed(MouseButton.Right))
            _blockMouse = false;
        bool uiBlocking = Sim.World.ManualOpen || _blockMouse;
        bool leftMouse = Input.IsMouseButtonPressed(MouseButton.Left) && !uiBlocking;
        bool rightMouse = Input.IsMouseButtonPressed(MouseButton.Right) && !uiBlocking;
        bool jDown = Input.IsKeyPressed(Key.J);
        bool kDown = Input.IsKeyPressed(Key.K);
        bool spaceDown = Input.IsKeyPressed(Key.Space);
        bool eDown = Input.IsKeyPressed(Key.E);
        bool qDown = Input.IsKeyPressed(Key.Q);

        Vector2 aimDir = ReadAim(move, jDown || kDown);
        bool suppressEdges = restarted || Sim.World.ManualOpen || Sim.World.GameOver || Sim.World.Victory;
        bool heavyKeyEdge = !suppressEdges && kDown && !_prevK;
        bool heavyMouseEdge = !suppressEdges && rightMouse && !_prevRightMouse;
        // Polling fallback must latch just RMB's pointer aim, not the J/K movement aim in the frame.
        // The real event latch, if already present, still wins. Poll-only ties keep keyboard K.
        if (heavyMouseEdge && !heavyKeyEdge && _feel < 0 && _previewFrame < 0 && _growthPreview < 0)
            Sim.CaptureEdge(new InputFrame { HeavyPressed = true, Move = move, AimDir = ReadAim(move, keyAim: false) });
        var frame = new InputFrame
        {
            Move = move,
            AimDir = aimDir,
            LightHeld = !suppressEdges && (leftMouse || jDown),
            LightPressed = !suppressEdges && ((leftMouse && !_prevLeftMouse) || (jDown && !_prevJ)),
            HeavyPressed = heavyKeyEdge,
            DashPressed = !suppressEdges && spaceDown && !_prevSpace,
            FlyingPressed = !suppressEdges && eDown && !_prevE,
            UltPressed = !suppressEdges && qDown && !_prevQ
        };

        _prevLeftMouse = leftMouse;
        _prevRightMouse = rightMouse;
        _prevJ = jDown;
        _prevK = kDown;
        _prevSpace = spaceDown;
        _prevE = eDown;
        _prevQ = qDown;

        if (_feel >= 0)
            frame = AdvanceFeel();
        if (_previewFrame >= 0)
        {
            // 900 rendered frames: normal controls, then three moving encounters.
            int tick = _previewFrame++;
            if (tick < 180)
            {
                _run.World.ManualOpen = tick >= 110;
                frame = new InputFrame { AimDir = Vector2.Right, Move = Vector2.Right,
                    DashPressed = tick == 38, LightPressed = tick == 72 };
            }
            else
            {
                int slice = (tick - 180) / 240;
                int phase = (tick - 180) % 240;
                if (phase == 0 && slice < 3)
                {
                    _lab.Reset();
                    _lab.Invincible = false;
                    _lab.ApplyPreset(4 + slice);
                    _lab.PracticePack(100);
                    _lab.World.ManualOpen = false;
                    BindSession(_lab);
                }
                Vector2 previewMove = phase < 55 ? Vector2.Right : phase < 110 ? Vector2.Left : Vector2.Up;
                frame = new InputFrame { Move = previewMove, AimDir = previewMove,
                    LightPressed = phase == 55, HeavyPressed = phase == 90, DashPressed = phase == 120 };
                if (phase == 239 && slice < 3)
                    GD.Print($"PREVIEW {slice}: casts={Sim.Meter.Casts[5 + slice]} damage={Sim.Meter.Damage[5 + slice]} kills={Sim.World.KillCount}");
            }
        }
        if (_growthPreview >= 0) frame = GrowthPreviewInput();
        var view = GetViewport().GetVisibleRect().Size;
        if (view.X > 2f && view.Y > 2f) Sim.VisibleHalf = view * 0.5f;
        if (_hud.ShowMeter && !Sim.World.ManualOpen && !Sim.World.GameOver && !Sim.World.Victory)
            Sim.Meter.RecordFrame((float)delta * 1000);
        if (!Sim.Lab && Sim.GrowthStarter is { } school) _journal?.SetStartingSchool(school);
        Sim.Step(dt, frame);
        _journal?.Observe(Sim);

        while (Sim.World.AudioEvents.Count > 0)
            _audio.Play(Sim.World.AudioEvents.Dequeue());

        _camera.GlobalPosition = Sim.World.CameraPos + Sim.World.ShakeOffset;

        _ground.QueueRedraw();
        _actors.QueueRedraw();
        _vfx.QueueRedraw();
        _windAsh.QueueRedraw();
        _forms.QueueRedraw();
        _danger.QueueRedraw();
        _hud.Refresh();
        if (_shot >= 0) AdvanceShots();
        if (_renderBench >= 0)
        {
            if (_renderBench < _renderMs.Length) _renderMs[_renderBench] = (float)delta * 1000f;
            _renderBench++;
            if (_renderBench == _renderMs.Length)
            {
                var samples = (float[])_renderMs.Clone();
                System.Array.Sort(samples);
                int n = samples.Length;
                GD.Print($"INK RENDER pack={_renderPack} alive={Sim.World.Enemies.Count} frames={n} p50={samples[n / 2]:F2} p95={samples[(int)(n * 0.95)]:F2} p99={samples[(int)(n * 0.99)]:F2} max={samples[n - 1]:F2}");
                GetTree().Quit();
            }
        }
    }
}
