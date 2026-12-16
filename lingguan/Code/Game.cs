using Godot;
using V = Godot.Vector3;

public partial class Game : Node3D
{
    [Export] public bool FrostRoad { get; set; }
    [Export] public bool SwordReview { get; set; }
    [Export] public Godot.Collections.Array<Wave> Waves { get; set; } = new();
    [Export] public Impact Light { get; set; } = null!;
    [Export] public Impact Heavy { get; set; } = null!;
    [ExportGroup("守关")]
    [Export] public float PlayerHealth { get; set; } = 320;
    [Export] public float GateHealth { get; set; } = 400;
    [Export] public float Speed { get; set; } = 6.5f;
    [Export] public float BossHealth { get; set; } = 3400;
    [Export] public int BuildPrice { get; set; } = 60;
    [Export] public int UpgradePrice { get; set; } = 95;
    [Export] public float AuraRange { get; set; } = 6.5f;

    enum Phase { Plan, Battle, Draft, End, Departure }
    enum Enemy { Soldier, Wolf, Mage, General }
    enum Tower { None, Thunder, Echo, Ember }
    enum Art { Conduct, Twin, Inferno, PhaseStep, Harvest, Storm, Edge, Pursuit }
    sealed class Site(Node3D node)
    {
        public readonly Node3D Node = node;
        public Tower Kind;
        public int Level;
        public float Charge, Cooldown;
    }
    sealed partial class Foe(Node3D node, Enemy kind, float hp, bool siege)
    {
        public readonly Node3D Node = node;
        public readonly Sprite3D Body = node.GetNode<Sprite3D>("Body");
        public readonly Enemy Kind = kind;
        public readonly float Max = hp;
        public float Hp = hp, Flash, Delay, Wind, Burn, BurnTick;
        public bool Siege = siege;
        public int Pattern, HitLane;
        public V Push, Target;
        public MeshInstance3D? Warning, Sigil;
        public Danger Mark;
        public EnemyPlan Plan;
        public EnemyIntent Intent;
        public float OpenTime;
        public bool Fired, Breached;
        public float WindLength, Arrival, Stun, ReleaseTime, Stride, Angle, Life, Recoil;
        public Vector2 HoverLag;
        public float HoverRise;
        public float LanternFollow; // Carrier recovery only; no additional contact.
        public float GeneralFollow; // Display time only, not the damage window.
        public int Ordinal;
        public Road? Post;
        public float WatchAge;
        public Hound? Coat;
        public GuardClip? Blade;
        public V Home, Walking, HitFrom, GaitTravel;
        public float Moving;
        public bool Boss => Kind == Enemy.General;
        public V Position { get => Node.Position; set => Node.Position = value; }
    }
    readonly record struct HitEvent(Foe Victim, V Point, V Direction, float Damage, Impact? Attack);
    event Action<HitEvent>? Hit;
    readonly List<Foe> foes = new();
    readonly Queue<Enemy> upcoming = new();
    readonly HashSet<Art> arts = new();
    readonly HashSet<Tower> library = new();
    Random rng = new();
    Site[] sites = [];
    Phase phase;
    Node3D hero = null!, seal = null!;
    Sprite3D body = null!;
    Camera3D camera = null!;
    CanvasLayer hud = null!;
    PackedScene actor = null!;
    Texture2D demons = null!;
    ShaderMaterial flashMaterial = null!;
    int wave, gold, kills, slot, restored;
    float hp, gate, elapsed, stop, spawn, dash, dashCd, heavyCd, skillCd, invulnerable, recovery, wind;
    V dashDir, facing = V.Right, origin;
    Impact? pending;
    bool paused, auto, won;
    Tower legacy;
    Wave Current => Waves[wave];

    public override void _Ready()
    {
        hero = GetNode<Node3D>("Player");
        origin = hero.Position;
        body = hero.GetNode<Sprite3D>("Body");
        seal = GetNode<Node3D>("Seal");
        camera = GetNode<Camera3D>("Pass/Camera");
        hud = GetNode<CanvasLayer>("Hud");
        sites = GetNode("Sockets").GetChildren().Cast<Node3D>().Select(n => new Site(n)).ToArray();
        actor = GD.Load<PackedScene>("res://Scenes/Actor.tscn");
        demons = GD.Load<Texture2D>("res://art/Demons.png");
        flashMaterial = new ShaderMaterial { RenderPriority = 4, Shader = GD.Load<Shader>("res://art/Hit.gdshader") };
        flashMaterial.SetShaderParameter("atlas", demons);
        Hit += ShowHit;
        SetupTest();
        // The action controller and rendering kit are shared, but the camp,
        // road, victory conditions and route selection live in FrostRoad.
        var cli=OS.GetCmdlineUserArgs();
        if(Testing){FrostRoad=SwordReview=false;}
        else if(cli.Contains("--sword-tape") || cli.Contains("--sword-verify"))
        {
            FrostRoad=false;SwordReview=true;
        }
        else if(FrostRoad)SwordReview=true;
        InitUI();
        initialFov = camera.Fov; GetViewport().SizeChanged += FitCamera; FitCamera();
        if(SwordReview) { ReadySword(); return; }
        LoadProfile();
        PrepareSound();
        ResetRun();
    }

    void ResetRun()
    {
        ClearField();
        arts.Clear();
        foreach (var s in sites) { s.Kind = Tower.None; s.Level = 0; s.Charge = s.Cooldown = 0; }
        if (legacy != Tower.None && library.Contains(legacy))
        {
            sites[0].Kind = legacy;
            sites[0].Level = 1;
        }
        wave = kills = triggers = 0;
        slot = sites[0].Level == 0 ? 0 : 1;
        gold = BuildPrice + 15;
        gate = GateHealth;
        hp = PlayerHealth;
        elapsed = stop = 0;
        Plan();
    }

    void Plan()
    {
        phase = Phase.Plan;
        dash = dashCd = heavyCd = skillCd = recovery = invulnerable = wind = 0;
        pending = null;
        queued = buffered = 0;
        hero.Position = origin;
        Pose(0, false);
        body.Position = V.Zero;
        body.Modulate = Colors.White;
        body.Rotation = camera.Rotation;
        body.Scale = V.One;
        UpdateUI();
    }

    void Build(Tower kind)
    {
        if (phase != Phase.Plan || paused) return;
        var s = sites[slot];
        int cost = s.Level == 0 ? BuildPrice : UpgradePrice;
        if (s.Level >= 2 || (s.Level == 1 && s.Kind != kind) || gold < cost) return;
        gold -= cost;
        s.Kind = kind;
        s.Level++;
        Pulse(s.Node.Position, 1.6f, Hue(kind));
        Play(3);
        UpdateUI();
    }

    void StartWave()
    {
        if (paused || phase != Phase.Plan || !sites.Any(s => s.Level > 0)) return;
        phase = Phase.Battle;
        var mob = Enumerable.Repeat(Enemy.Soldier, Current.Soldiers)
            .Concat(Enumerable.Repeat(Enemy.Wolf, Current.Wolves))
            .Concat(Enumerable.Repeat(Enemy.Mage, Current.Mages)).OrderBy(_ => rng.Next());
        foreach (var k in mob) upcoming.Enqueue(k);
        foreach (var s in sites) s.Cooldown = 0;
        spawn = Current.SpawnInterval;
        if (Current.General) Spawn(Enemy.General);
        for (int i = 0; i < 3 && upcoming.Count > 0; i++) Spawn(upcoming.Dequeue());
        Play(3);
        UpdateUI();
    }

    static void Disband(List<Foe> group)
    {
        foreach (var f in group)
        {
            RemoveSeal(f);
            f.Warning?.QueueFree();
            f.Node.Hide();
            f.Node.QueueFree();
        }
        group.Clear();
    }

    void ClearField()
    {
        Disband(foes);
        Disband(sentries);
        upcoming.Clear();
        ClearFX();
    }

    void End(bool victory)
    {
        won = victory;
        phase = Phase.End;
        ClearField();
        if (victory) restored = Math.Min(3, restored + 1);
        SaveProfile();
        UpdateUI();
    }

    void Complete()
    {
        if (wave + 1 == Waves.Count) { End(true); return; }
        gold += Current.Income;
        hp = Math.Min(PlayerHealth, hp + 60);
        wave++;
        ClearField();
        phase = Phase.Draft;
        Roll();
        if (choices.Length == 0) { Plan(); return; }
        Play(3);
        UpdateUI();
    }

    public override void _PhysicsProcess(double delta)
    {
        if(SwordReview) { ReviewInput((float)delta); return; }
        if (Testing) { TestTick(); return; }
        if (paused) return;
        var dt = (float)delta;
        StepFX(dt);
        if (phase != Phase.Battle) return;
        V move = new(Axis(Key.D, Key.A), 0, Axis(Key.S, Key.W));
        var aim = Aim(GetViewport().GetMousePosition()) - hero.Position;
        bool held = Input.IsMouseButtonPressed(MouseButton.Left) || Input.IsKeyPressed(Key.J);
        Step(dt, move.Normalized(), aim.Normalized(), held || (auto && Nearest(hero.Position) is { } foe && foe.Position.DistanceTo(hero.Position) < Light.Radius + 0.4f), auto, queued);
        queued = 0;
        Refresh();
    }

    static int Axis(Key plus, Key minus) => (Input.IsKeyPressed(plus) ? 1 : 0) - (Input.IsKeyPressed(minus) ? 1 : 0);
    V Ground(Vector2 mouse)
    {
        var ray = camera.ProjectRayNormal(mouse);
        var from = camera.ProjectRayOrigin(mouse);
        return from - ray * (from.Y / ray.Y);
    }

    static V Clamp(V p) => new(Math.Clamp(p.X, -9f, 9f), 0, Math.Clamp(p.Z, -5.9f, 5.5f));
    Foe? Nearest(V p) => foes.Where(f => f.Hp > 0 && f.Arrival<=0).MinBy(f => f.Position.DistanceSquaredTo(p));
    const int Evade = 1, Crush = 2, Skill = 4, Cut = 8;

    void Step(float dt, V move, V aim, bool attacking, bool assist, int commands, V? gesture=null, V? heavyGesture=null)
    {
        if(SwordReview){ SwordStep(dt,move,aim,attacking,assist,commands,gesture,heavyGesture); return; }
        if (stop > 0) { stop -= dt; buffered |= commands; return; }
        commands |= buffered;
        buffered = 0;
        elapsed += dt;
        spawn -= dt;
        if (spawn <= 0 && upcoming.Count > 0) { Spawn(upcoming.Dequeue()); spawn = Current.SpawnInterval; }
        foreach (var site in sites) site.Cooldown -= dt;
        dashCd -= dt; heavyCd -= dt; skillCd -= dt; invulnerable -= dt; recovery -= dt;
        var nearest = Nearest(hero.Position);
        if (assist && nearest != null && (commands & (Crush | Evade)) == 0) aim = hero.Position.DirectionTo(nearest.Position);
        if (aim.LengthSquared() < .1f) aim = facing;
        if ((commands & Evade) != 0 && dashCd <= 0)
        {
            if (!simulating) Trail();
            dash = .17f;
            dashCd = arts.Contains(Art.PhaseStep) ? .9f : 1.45f;
            dashDir = move == V.Zero ? aim : move;
            Protect(Protection.Dodge,.32f);
            if (pending == Heavy) heavyCd = 0;
            pending = null;
            recovery = 0;
            Play(0);
        }
        if (dash > 0)
        {
            if (!simulating && dash > .02f && (int)(dash * 60) % 3 == 0) Trail();
            dash -= dt;
            hero.Position = Clamp(hero.Position + dashDir * 22 * dt);
            Pose(1, dashDir.X < 0);
            if (dash <= 0 && arts.Contains(Art.PhaseStep)) Blast(hero.Position, 3.3f, 66, Cyan);
        }
        else
        {
            hero.Position = Clamp(hero.Position + move * Speed * dt * (pending != null ? .45f : 1));
            if ((commands & Skill) != 0 && skillCd <= 0)
            {
                skillCd = arts.Contains(Art.Storm) ? 4 : 7;
                Protect(Protection.Skill,.18f);
                Play(3);
                Blast(hero.Position, 6.7f, 138, Cyan);
                foreach (var f in foes.Where(f => f.Position.DistanceTo(hero.Position) < 6.7f))
                    SwordRain(f.Position);
            }
            bool strong = (commands & Crush) != 0 && heavyCd <= 0;
            // Do not lose a heavy input while the automatic light swing is winding up.
            if (strong && pending == Light) buffered |= Crush;
            if (pending == null && (strong || (recovery <= 0 && (attacking || (commands & Cut) != 0))))
            {
                pending = strong ? Heavy : Light;
                wind = pending.Windup;
                facing = aim;
                if (strong) heavyCd = 1.55f;
            }
            if (pending != null && (wind -= dt) <= 0)
            {
                Swing(pending);
                recovery = pending.Recovery;
                pending = null;
            }
            int pose = pending != null ? 2 : recovery > .13f ? 3 : move != V.Zero ? 1 : 0;
            Pose(pose, (pose > 1 ? facing : move != V.Zero ? move : aim).X < 0);
            body.Rotation = camera.Rotation + new V(0, 0, pose == 2 ? .11f : pose == 3 ? -.09f : 0) * (body.FlipH ? -1 : 1);
            body.Position = V.Up * (pose == 1 ? .10f * MathF.Abs(MathF.Sin(elapsed * 14)) : .02f * MathF.Sin(elapsed * 5));
        }
        body.Scale = pending == Heavy ? new V(1.07f, .90f, 1) : dash > 0 ? new V(1.16f, .88f, 1) : V.One;
        body.Modulate = invulnerable > 0 ? new Color(.82f, 1.12f, 1.35f, .95f) : Colors.White;
        foreach (var f in foes) if (f.Hp > 0) Advance(f, dt);
        Cleanup();
        if (hp <= 0 || gate <= 0) End(false);
        else if (upcoming.Count + foes.Count == 0) Complete();
    }
    int buffered;
    // The ray hits the ground behind tall sprites. Snap to the feet only when hovering their visible body.
    V Aim(Vector2 mouse)
    {
        foreach (var f in foes.OrderByDescending(m => m.Position.Z))
        {
            if(f.Arrival>0)continue;
            if(f.Coat is { } coat)
            {
                if(ReadWolf(f,coat,mouse))return f.Position;
                continue;
            }
            if(f.Blade is { } guard)
            {
                if(ReadGuard(f,guard,mouse))return f.Position;
                continue;
            }
            Vector2 feet = camera.UnprojectPosition(f.Position);
            float height = (feet - camera.UnprojectPosition(f.Position + V.Up)).Length()
                * (f.Boss ? 6.1f : f.Kind == Enemy.Wolf ? 2.2f : 2.75f);
            if(SwordReview)height=(f.WardenPaint!=null?588:f.Body.RegionRect.Size.Y)*f.Body.PixelSize*GetViewport().GetVisibleRect().Size.Y/camera.Size*.88f;
            if (Math.Abs(mouse.X - feet.X) < height * .36f && mouse.Y <= feet.Y && mouse.Y > feet.Y - height)
                return f.Position;
        }
        return Ground(mouse);
    }

    void Cleanup()
    {
        for (int i = foes.Count - 1; i >= 0; --i)
        {
            var f = foes[i];
            if (f.Hp > 0) continue;
            RemoveSeal(f);
            // Death cancels any unresolved floor mark immediately, even
            // while its actor is retained for the fall or a delayed charm.
            f.Warning?.QueueFree();
            f.Warning=null;
            f.Wind=0;
            Fall(f);
            foes.RemoveAt(i);
            kills++;
            if(FrostRoad)RoadTally(f);
            if (arts.Contains(Art.Harvest)) hp = Math.Min(PlayerHealth, hp + 6);
        }
    }
}
