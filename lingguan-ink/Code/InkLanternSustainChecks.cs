using System;
using Godot;

namespace LingguanInk;

// Real kill/ring processing; only enemy health and setup positions are fixtures.
internal static class InkLanternSustainChecks
{
    private const double Step = 1.0 / 60;
    static void Need(bool ok, string where)
    {
        if (!ok) throw new InvalidOperationException("INK LANTERN SUSTAIN " + where);
    }
    static void Start(CombatSimulation game, bool low = false)
    {
        game.BeginGrowthRun(97);
        Need(game.ChooseGrowthStarter(SwordSchool.Lantern), "starter");
        game.Assist = game.AutoSlash = false;
        game.World.LowVfx = low;
        game.World.Enemies.Clear();
        game.World.Hero.Hp = 40f;
    }
    static void Burn(CombatSimulation game, Vector2 position)
    {
        var w = game.World;
        var target = new EnemyState { Id = w.NextEnemyId++, Kind = EnemyKind.Wisp, Pos = position,
            Radius = 14, Hp = .5f, MaxHp = .5f, BurnTimer = 1f, BurnTickTimer = 0,
            AttackCooldown = 999 };
        int kills = w.KillCount;
        w.Enemies.Add(target);
        game.Step(Step, default);
        Need(w.KillCount == kills + 1, "fixture did not pay a real burning death");
    }
    static float CheckBlooms(bool low)
    {
        var game = new CombatSimulation();
        Start(game, low);
        var w = game.World;
        Burn(game, w.Hero.Pos + Vector2.Right * 260);
        Need(w.Hero.Hp == 40f, "distant burn healed across the arena");
        Burn(game, w.Hero.Pos + Vector2.Right * 45);
        float first = w.Hero.Hp;
        Need(first > 40f, "close bloom did not restore health");
        Burn(game, w.Hero.Pos + Vector2.Left * 40);
        Need(w.Hero.Hp == first, "another kill in place recharged the same stance");
        for (int i = 0; i < 35; i++) game.Step(Step, new InputFrame { Move = Vector2.Right });
        Need(w.Hero.Pos.Length() > 80f, "fixture movement was insufficient");
        Burn(game, w.Hero.Pos + Vector2.Right * 40);
        Need(w.Hero.Hp > first, "genuine reposition did not earn a second bloom");
        float after = w.Hero.Hp;
        Start(game, low);
        Burn(game, w.Hero.Pos + Vector2.Left * 40);
        Need(w.Hero.Hp == first, "same-seed restart leaked its last recovery position");
        return after;
    }
    static float CheckRings(int count, bool low, Vector2 offset)
    {
        var game = new CombatSimulation();
        Start(game, low);
        for (int i = 0; i < count; i++)
            game.World.FireRings.Add(new FireRingState { Pos = offset, Radius = 68, Duration = 3,
                TickTimer = i * .045f, DamagePerTick = 9f, HealHeroInside = true });
        for (int n = 0; n < 64; n++) game.Step(Step, default);
        return game.World.Hero.Hp;
    }
    public static void Run()
    {
        Need(CheckBlooms(false) == CheckBlooms(true), "low FX changed lotus recovery");
        float solo = CheckRings(1, false, Vector2.Zero);
        Need(solo > 40f, "standing inside a lamp no longer heals");
        Need(CheckRings(4, false, Vector2.Zero) == solo, "stacked fields multiplied healing");
        Need(CheckRings(4, true, Vector2.Zero) == solo, "low FX changed ring recovery");
        Need(CheckRings(1, false, Vector2.Up * 180) == 40f, "lamp healed outside the circle");
        GD.Print("INK LANTERN SUSTAIN PASS");
    }
}
