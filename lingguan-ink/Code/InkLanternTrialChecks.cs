using System;
using Godot;

namespace LingguanInk;

internal static class InkLanternTrialChecks
{
    private const int Seed = 97, Wick = 8, Lamp = 6;
    private const double Tick = 1.0 / 60;

    private static void Need(bool value, string reason)
    {
        if (!value) throw new InvalidOperationException("INK LANTERN TRIAL " + reason);
    }

    private static CombatSimulation Fixture(bool low = false, bool trial = true)
    {
        var sim = new CombatSimulation();
        if (trial) sim.EnableLanternEvolutionTrial();
        sim.BeginGrowthRun(Seed);
        Need(sim.ChooseGrowthStarter(SwordSchool.ReturnEdge), "cross-school starter");
        sim.Assist = false;
        sim.AutoSlash = false;
        var w = sim.World;
        w.LowVfx = low;
        w.Hero.Hp = 77f;
        w.Hero.CritChance = 0f;
        w.Enemies.Clear();
        return sim;
    }

    private static void PrepareEvolution(CombatSimulation sim, bool partner = true, ActionSlot slot = ActionSlot.Light)
    {
        var w = sim.World;
        var book = w.Manual;
        w.ManualOpen = true;
        Need(book.Acquire(Wick) && book.Acquire(Wick) && book.Acquire(Wick), "fixture upgrade");
        if (partner)
        {
            Need(book.Acquire(Lamp) && sim.MoveInkCard(Lamp, null), "natural ownership prerequisite");
            Need(book.IsEvolved(Wick), "cross-school ownership did not open evolution");
        }
        else Need(!book.IsEvolved(Wick), "rank alone changed deterministic condition");
        Need(sim.MoveInkCard(0, ActionSlot.Flying), "original starter can leave the first slot");
        if (slot != ActionSlot.Dash)
            Need(sim.MoveInkCard(Wick, slot), "five-slot movement");
        Need(book.ActiveLinks == 2 && book.EquippedCardCount == 2, "garden link or card capacity changed");
    }

    private static (EnemyState Old, EnemyState Near, EnemyState Relay) Place(CombatSimulation sim)
    {
        var w = sim.World;
        EnemyState Point(Vector2 pos)
        {
            var e = new EnemyState { Id = w.NextEnemyId++, Kind = EnemyKind.Boss, Pos = pos,
                Hp = 1000, MaxHp = 1000, Radius = 12, AttackCooldown = 999 };
            w.Enemies.Add(e);
            return e;
        }
        return (Point(new Vector2(58, 0)), Point(new Vector2(-192, 0)), Point(new Vector2(-211, 76)));
    }

    private readonly record struct Result(float Old, float Near, float Relay, float Lotus, float Hp, int Rings, float X);

    private static Result Cast(LanternTrialForm form, bool move, bool low = false, bool switchWhilePaused = false,
        bool trial = true, ActionSlot slot = ActionSlot.Light, bool capped = false, bool solo = false)
    {
        var sim = Fixture(low, trial);
        var w = sim.World;
        PrepareEvolution(sim, slot: slot);
        if (form != LanternTrialForm.Legacy)
            Need(sim.TrySelectLanternTrial(form), "an eligible verse must accept the trial selection");
        w.ManualOpen = false;
        var p = Place(sim);
        if (capped)
            for (int r=0;r<18;r++)
                w.FireRings.Add(new FireRingState {Pos=new Vector2(7000+r*40, 13000), Radius=17, Duration=10, TickTimer=50});
        if (solo) w.Enemies.Remove(p.Relay);
        sim.Step(Tick, new InputFrame { AimDir = Vector2.Right,
            LightPressed = slot == ActionSlot.Light, HeavyPressed = slot == ActionSlot.Heavy });
        if (switchWhilePaused)
        {
            w.ManualOpen = true;
            Need(sim.TrySelectLanternTrial(LanternTrialForm.Hold), "change path while paused");
            for (int i=0; i<40; i++) sim.Step(Tick,default);
            Need(sim.Meter.Damage[(int)HitSource.Lotus] == 0f, "pending damage ran while the book was open");
            w.ManualOpen = false;
        }
        for (int i=0; i<38; i++)
            sim.Step(Tick, new InputFrame { Move = move ? Vector2.Left : Vector2.Zero });
        return new(p.Old.MaxHp-p.Old.Hp, p.Near.MaxHp-p.Near.Hp, p.Relay.MaxHp-p.Relay.Hp,
            sim.Meter.Damage[(int)HitSource.Lotus],w.Hero.Hp,w.FireRings.Count,w.Hero.Pos.X);
    }

    public static void Run()
    {
        var a = Cast(LanternTrialForm.Hold,false);
        var b = Cast(LanternTrialForm.Hold,true);
        var c = Cast(LanternTrialForm.Relay,false);
        var d = Cast(LanternTrialForm.Relay,true);
        Need(a.X > -30f && b.X < -120f, $"valid path inputs stationary {a.X:F1} moving {b.X:F1}");
        Need(a.Lotus>8f && b.Lotus==0f && a.Near==0f, $"Hold must reward actual position, stay={a} leave={b}");
        Need(c.Lotus==0f && d.Lotus>8f && d.Near>0f && d.Relay>0f,
            $"Relay needs a real new stance and both real contacts, stay={c} move={d}");
        Need(MathF.Abs(a.Lotus-d.Lotus)<.001f && a.Rings==1 && d.Rings==1,
            $"two choices must have the same echo budget and leave one original ring, {a} vs {d}");
        Need(a == Cast(LanternTrialForm.Hold,false,low:true) && d == Cast(LanternTrialForm.Relay,true,low:true),
            "low FX changed hit map, HP or position");
        Need(d == Cast(LanternTrialForm.Relay,true,switchWhilePaused:true), "an in-flight cast changed with a new selection");
        var heavy = Cast(LanternTrialForm.Relay,true,slot:ActionSlot.Heavy);
        Need(heavy.Lotus>10f && heavy == Cast(LanternTrialForm.Relay,true,switchWhilePaused:true,slot:ActionSlot.Heavy),
            "changing the book re-authored a delayed projectile’s evolution");
        Need(Cast(LanternTrialForm.Hold,false,capped:true).Lotus==0f, "failed initial light placement fired a bonus hit");
        Result solo = Cast(LanternTrialForm.Relay,true,solo:true);
        Need(MathF.Abs(a.Lotus-solo.Lotus)<.001f && solo.Near==d.Near+d.Relay,
            $"isolated enemy didn't get the single-hit budget {solo}");

        Need(Cast(LanternTrialForm.Legacy,false) == Cast(LanternTrialForm.Legacy,false,trial:false),
            "untouched trial default does not use baseline");
        Need(Cast(LanternTrialForm.Legacy,true) == Cast(LanternTrialForm.Legacy,true,trial:false),
            "default baseline while moving changed");

        var sim = Fixture();
        var w = sim.World;
        PrepareEvolution(sim,partner:false);
        Need(!sim.TrySelectLanternTrial(LanternTrialForm.Hold), "a missing partner can select an evolution");
        Need(w.Manual.Acquire(Lamp), "learn partner");
        w.ManualOpen = false;
        Need(!sim.TrySelectLanternTrial(LanternTrialForm.Hold), "selection accepted outside a pause");
        w.ManualOpen = true;
        Need(sim.TrySelectLanternTrial(LanternTrialForm.Hold), "eligible pending choice rejected");
        foreach (ActionSlot slot in Enum.GetValues<ActionSlot>())
        {
            if(w.Manual.EquippedSlot(Wick) != slot) Need(sim.MoveInkCard(Wick,slot), $"cannot move to {slot}");
            Need(w.Manual.IsEvolved(Wick) && w.Manual.ActiveLinks==2, "equipment change altered eligibility");
        }
        sim.BeginGrowthRun(Seed);
        Need(!sim.TrySelectLanternTrial(LanternTrialForm.Hold) && sim.SelectedLanternTrial == LanternTrialForm.Legacy,
            "restart leaked old choice or rank eligibility");
        var normal = Fixture(trial:false);
        PrepareEvolution(normal);
        Need(!normal.TrySelectLanternTrial(LanternTrialForm.Hold), "regular pause exposed developer mode");
        GD.Print($"INK LANTERN TRIAL PASS hold={a.Lotus:F3}/{b.Lotus:F3} relay={c.Lotus:F3}/{d.Lotus:F3}, moved-hit={d.Near:F3}+{d.Relay:F3}; matched damage, low FX and reset");
    }
}
