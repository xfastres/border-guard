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
    private InputFrame _v12BufferedInput, _v12RenderEdges;
    private int _v12DeathProcDepth;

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

    private bool V12CounterableCapsule(Vector2 from, Vector2 to, float radius)
    {
        bool Within(Vector2 point)
        {
            Vector2 leg = to - from;
            float span = leg.LengthSquared();
            var nearest = span > .00001f ? from + leg * Math.Clamp((point-from).Dot(leg)/span,0,1) : from;
            return point.DistanceSquaredTo(nearest) <= radius * radius;
        }

        if (WatchingCounter && Within(World.Counter.DodgeRoot)) EarnCounter();
        return Within(World.Hero.Pos);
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

    internal static void V12VerifyTightCombatBounds()
    {
        static CombatSimulation Test(bool low)
        {
            var s = new CombatSimulation();
            var clock = new V12SessionClock();
            s.V12Configure(clock, 23);
            clock.Begin();
            s.World.LowVfx = low;
            s.World.Hero.CritChance = 0;
            return s;
        }
        static float Charge(bool low, float x)
        {
            var s = Test(low);
            s.World.Hero.Pos = new(x,0);
            s.World.Enemies.Add(new EnemyState { Id=1, Kind=EnemyKind.Boss, Radius=48, Hp=1650, MaxHp=1650,
                ChargeDir=Vector2.Right, ChargeTimer=.36f, AttackCooldown=90 });
            for(int i=0;i<23;i++) s.UpdateEnemies(1f/60);
            return s.World.Hero.Hp;
        }
        static float Fan(bool low, float x)
        {
            var s = Test(low);
            s.World.Hero.Pos = new(x,0);
            s.World.EnemyShots.Add(new EnemyWaveShot { Pos=new(34,0), Dir=Vector2.Right, Speed=490, Radius=26, Duration=1.6f, Damage=16 });
            for (int i=0;i<100;i++) s.UpdateEnemyShots(1f/60);
            return s.World.Hero.Hp;
        }
        static (int Kills, int Rings) Bloom(bool low)
        {
            var s = Test(low);
            s.World.Manual.BeginCards(SwordSchool.Lantern);
            for (int i=0;i<34;i++)
                s.World.Enemies.Add(new EnemyState { Id=i+1,Kind=EnemyKind.Wisp,Pos=new(40+112*i,0),Radius=14,
                    Hp=i==0?8:32,MaxHp=32,BurnTimer=3.2f });
            s.V12SwordTick(1f/60,new V12SwordInput(new(50,0),default,true));
            s.V12SwordTick(1f/60,default);
            s.V12SwordTick(1f/60,default);
            return (s.World.KillCount, s.World.ShockRings.FindAll(r=>r.Lotus).Count);
        }
        static int PhaseCross(bool low)
        {
            var s = Test(low);
            var boss = new EnemyState { Id=1, Kind=EnemyKind.Boss, BossPattern=2, V12VolleyCount=3,
                Hp=831, MaxHp=1650, BurnTimer=.2f, BurnTickTimer=0,
                TelegraphTimer=.001f, TelegraphDuration=.75f, TelegraphTarget=new(600,0) };
            s.World.Enemies.Add(boss);
            s.UpdateEnemies(1f/60);
            if (boss.Hp >= 825) throw new InvalidOperationException("fan regression did not cross the rage boundary");
            return s.World.EnemyShots.Count;
        }
        foreach (bool low in new[]{false,true})
        {
            if (PhaseCross(low)!=3)
                throw new InvalidOperationException("Boss added unannounced blades after the preview committed");
            if (Charge(low,360)!=90 || Charge(low,367)!=120 ||
                Fan(low,-4)!=104 || Fan(low,863)!=120)
                throw new InvalidOperationException("V12 swept red warnings diverged from actual boss collision");
            if (Bloom(low)!=(2,1))
                throw new InvalidOperationException("V12 one contact started a recursive death chain or changed in low FX");
        }
        GD.Print("V12 GEOMETRY / BLOOM PASS | charge 360/367, fan -4/863, 2/34 kills with one bloom, both FX modes");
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

    private void V12ReadFixedInput(InputFrame next, float frozenDt)
    {
        // Edges arriving during hitstop survive until the first actionable fixed step.
        var prior = _v12BufferedInput;
        _v12BufferedInput = new InputFrame
        {
            Move = next.Move,
            AimDir = next.AimDir,
            AimWorld = next.AimWorld,
            FireAim = prior.FireAim ?? next.FireAim,
            RecallAim = prior.RecallAim ?? next.RecallAim,
            SteerAim = prior.SteerAim ?? next.SteerAim,
            DashAim = prior.DashAim ?? next.DashAim,
            DashMove = prior.DashMove ?? next.DashMove,
            BurstAim = prior.BurstAim ?? next.BurstAim,
            RecallHeldDuringHitstop = prior.RecallHeldDuringHitstop + (next.RecallHeld ? frozenDt : 0),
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
