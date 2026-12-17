using Godot;

namespace LingguanInk;

public partial class InkGame : Node2D
{
    public CombatSimulation Sim { get; } = new();

    private Camera2D _camera = null!;
    private InkGroundRenderer _ground = null!;
    private InkActorRenderer _actors = null!;
    private InkVfxRenderer _vfx = null!;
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
    private bool _prev1;
    private bool _prev2;
    private bool _prev3;
    private bool _prev4;

    public override void _Ready()
    {
        _camera = GetNode<Camera2D>("WorldCamera");
        _ground = GetNode<InkGroundRenderer>("GroundLayer");
        _actors = GetNode<InkActorRenderer>("ActorLayer");
        _vfx = GetNode<InkVfxRenderer>("VfxGlowLayer");
        _hud = GetNode<InkHud>("HudLayer");

        _audio = new InkAudio();
        AddChild(_audio);

        Sim.Reset();
        _ground.Bind(Sim.World);
        _actors.Bind(Sim.World);
        _vfx.Bind(Sim.World);
        _hud.Bind(Sim);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;

        bool rDown = Input.IsKeyPressed(Key.R);
        if (rDown && !_prevR) Sim.Reset();
        _prevR = rDown;

        bool bDown = Input.IsKeyPressed(Key.B);
        if (bDown && !_prevB) Sim.SummonBossNow();
        _prevB = bDown;

        bool f2Down = Input.IsKeyPressed(Key.F2);
        if (f2Down && !_prevF2) Sim.World.LowVfx = !Sim.World.LowVfx;
        _prevF2 = f2Down;

        bool tabDown = Input.IsKeyPressed(Key.Tab);
        if (tabDown && !_prevTab && !Sim.World.LevelUpOpen)
        {
            Sim.World.ManualOpen = !Sim.World.ManualOpen;
            Sim.World.EmitAudio("chime");
        }
        _prevTab = tabDown;

        // 1/2/3/4 handle Level-Up cards when LevelUpOpen, otherwise quick Sword Manual presets
        HandleNumberKey(Key.Key1, ref _prev1, 0, 1);
        HandleNumberKey(Key.Key2, ref _prev2, 1, 2);
        HandleNumberKey(Key.Key3, ref _prev3, 2, 3);
        HandleNumberKey(Key.Key4, ref _prev4, -1, 4);

        Vector2 move = Vector2.Zero;
        if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) move.Y -= 1f;
        if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) move.Y += 1f;
        if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) move.X -= 1f;
        if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) move.X += 1f;

        bool uiBlocking = Sim.World.ManualOpen || Sim.World.LevelUpOpen;
        bool leftMouse = Input.IsMouseButtonPressed(MouseButton.Left) && !uiBlocking;
        bool rightMouse = Input.IsMouseButtonPressed(MouseButton.Right) && !uiBlocking;
        bool jDown = Input.IsKeyPressed(Key.J);
        bool kDown = Input.IsKeyPressed(Key.K);
        bool spaceDown = Input.IsKeyPressed(Key.Space);
        bool eDown = Input.IsKeyPressed(Key.E);
        bool qDown = Input.IsKeyPressed(Key.Q);

        Vector2 mouseWorld = GetGlobalMousePosition();
        Vector2 toMouse = mouseWorld - Sim.World.Hero.Pos;
        Vector2 aimDir = (jDown || kDown) && move.LengthSquared() > 0.01f
            ? move.Normalized()
            : (toMouse.LengthSquared() > 4f ? toMouse.Normalized() : Sim.World.Hero.AimDir);

        var frame = new InputFrame
        {
            Move = move,
            AimDir = aimDir,
            LightHeld = leftMouse || jDown,
            LightPressed = (leftMouse && !_prevLeftMouse) || (jDown && !_prevJ),
            HeavyPressed = (rightMouse && !_prevRightMouse) || (kDown && !_prevK),
            DashPressed = spaceDown && !_prevSpace,
            FlyingPressed = eDown && !_prevE,
            UltPressed = qDown && !_prevQ
        };

        _prevLeftMouse = leftMouse;
        _prevRightMouse = rightMouse;
        _prevJ = jDown;
        _prevK = kDown;
        _prevSpace = spaceDown;
        _prevE = eDown;
        _prevQ = qDown;

        Sim.Step(dt, frame);

        while (Sim.World.AudioEvents.Count > 0)
            _audio.Play(Sim.World.AudioEvents.Dequeue());

        _camera.GlobalPosition = Sim.World.CameraPos + Sim.World.ShakeOffset;

        _ground.QueueRedraw();
        _actors.QueueRedraw();
        _vfx.QueueRedraw();
        _hud.Refresh();
    }

    private void HandleNumberKey(Key key, ref bool prev, int upgradeIdx, int presetIdx)
    {
        bool down = Input.IsKeyPressed(key);
        if (down && !prev)
        {
            if (Sim.World.LevelUpOpen)
            {
                if (upgradeIdx >= 0) Sim.ChooseUpgrade(upgradeIdx);
            }
            else
            {
                Sim.ApplyPreset(presetIdx);
            }
        }
        prev = down;
    }
}
