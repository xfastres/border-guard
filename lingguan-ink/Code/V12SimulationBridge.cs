using System;
using Godot;

namespace LingguanInk;

public sealed partial class CombatSimulation
{
    internal bool V12Enabled { get; private set; }
    internal V12SessionClock? V12Clock { get; private set; }
    internal Action<float, InputFrame>? V12DispatchActions { get; set; }
    internal Action? V12BeforeEnemies { get; set; }
    internal Func<EnemyState, float, float>? V12JudgeDamage { get; set; }
    internal Func<int, float>? V12LevelCost { get; set; }
    internal Action<int>? V12LevelReached { get; set; }
    internal Func<bool>? V12WaveCleared { get; set; }
    internal Func<bool>? V12IsFinalWave { get; set; }
    internal Action<V12Phase>? V12Transition { get; set; }
    internal bool V12StopFixedTicks => V12Enabled && V12Clock?.Phase != V12Phase.Fighting;

    private Vector2 _v12Pointer;
    private bool _v12RecallHeld;
    private InputFrame _v12BufferedInput;

    internal void V12Configure(V12SessionClock clock, int seed)
    {
        Reset();
        V12Enabled = true;
        V12Clock = clock;
        AutoSlash = false;
        ClearJourney();
        World.Rng = new Random(seed);
        World.Enemies.Clear();
        World.NextEnemyId = 1;
        Meter.Spawned = 0;
        V12ClearInput();
    }

    internal void V12ClearInput()
    {
        _v12BufferedInput = default;
        _v12RecallHeld = false;
        ClearCombatInput(true);
    }

    internal static void V12VerifyBossSlam()
    {
        static float Slam(float distance, bool low)
        {
            var clock = new V12SessionClock();
            var sim = new CombatSimulation();
            sim.V12Configure(clock, 17);
            clock.Begin();
            sim.World.LowVfx = low;
            var boss = new EnemyState { Kind=EnemyKind.Boss, BossPattern=1, Pos=Vector2.Zero, Hp=1600, MaxHp=1600 };
            sim.World.Hero.Pos = new Vector2(distance, 0);
            sim.ExecuteEnemyTelegraphedAttack(boss, sim.World.Hero);
            return sim.World.Hero.Hp;
        }
        if (Slam(0,false)!=86 || Slam(194,true)!=86 || Slam(196,false)!=120 || Slam(196,true)!=120)
            throw new InvalidOperationException("V1.2 boss slam damage disagrees with the visible radius");
        GD.Print("V12 SLAM PASS center/194 px damage, 196 px no damage, both VFX modes");
    }

    internal void V12CanonicalSafeMotion()
    {
        var h = World.Hero;
        World.HitstopTimer = 0;
        h.Vel = Vector2.Zero;
        h.DashTimer = h.LungeTimer = h.InvulnTimer = h.HurtFlashTimer = 0;
        h.AttackAnimTimer = h.AttackCooldown = h.HeavyCooldown = h.FlyingCooldown = h.DashCooldown = 0;
        h.ActiveSwing = null;
        h.ComboResetTimer = h.UltActiveTimer = h.UltSpawnAccum = 0;
        h.ComboStep = 0;
        World.Counter.Reset();
        World.ComboKills = 0;
        World.ComboKillTimer = 0;
    }

    internal void V12StepRest(float dt, Vector2 move)
    {
        if (V12Clock?.Phase != V12Phase.Resting) return;
        var h = World.Hero;
        World.HitstopTimer = h.DashTimer = h.LungeTimer = 0;
        // Safe movement uses the real character motor; no action can dispatch in this phase.
        var apply = V12DispatchActions;
        V12DispatchActions = null;
        try { UpdateHero(dt, new InputFrame { Move = move, AimDir = move }); }
        finally { V12DispatchActions = apply; }
        UpdateVfxOnly(dt);
        UpdateShake(dt);
        UpdateCamera(dt);
    }

    private void V12ReadFixedInput(InputFrame next)
    {
        // Edges arriving during hitstop survive until the first actionable fixed step.
        var prior = _v12BufferedInput;
        bool priorAim = prior.LightPressed || prior.FlyingPressed || prior.UltPressed;
        _v12BufferedInput = new InputFrame
        {
            Move = next.Move,
            AimDir = next.AimDir,
            AimWorld = priorAim ? prior.AimWorld : next.AimWorld,
            LightHeld = next.LightHeld,
            LightPressed = prior.LightPressed || next.LightPressed,
            HeavyPressed = prior.HeavyPressed || next.HeavyPressed,
            RecallHeld = next.RecallHeld,
            DashPressed = prior.DashPressed || next.DashPressed,
            FlyingPressed = prior.FlyingPressed || next.FlyingPressed,
            UltPressed = prior.UltPressed || next.UltPressed
        };
    }

    private void V12FinishFixedTick()
    {
        var clock = V12Clock;
        if (clock == null || clock.Phase != V12Phase.Fighting) return;
        if (World.GameOver)
        {
            if (clock.Settle(false)) V12Transition?.Invoke(clock.Phase);
            return;
        }
        if (V12WaveCleared?.Invoke() != true) return;
        if (V12IsFinalWave?.Invoke() == true)
        {
            if (!clock.Settle(true)) return;
            World.Victory = true;
        }
        else if (!clock.FinishWave()) return;
        V12ClearInput();
        V12Transition?.Invoke(clock.Phase);
    }
}
