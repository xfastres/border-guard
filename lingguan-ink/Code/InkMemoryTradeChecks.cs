using System;
using System.Linq;
using Godot;

namespace LingguanInk;

// Receives real key event objects through InkGame's production handler. Site
// coordinates and draft XP are controlled fixtures, not a recording of play.
internal static class InkMemoryTradeChecks
{
    private const int Seed = 5271;

    private static void Need(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException("INK MEMORY TRADE: " + why);
    }

    private static void Press(InkGame game, bool shift, bool echo = false, bool pressed = true, bool ctrl = false)
    {
        using var key = new InputEventKey { Keycode = Key.F, Pressed = pressed, Echo = echo, ShiftPressed = shift, CtrlPressed = ctrl };
        game._Input(key);
    }

    private static (int Sand, float Intent, int Claimed, int Orbs, int Sounds) Snapshot(CombatSimulation s) =>
        (s.GrowthShards, s.World.Hero.Intent, s.Journey!.SitesClaimed, s.World.XpOrbs.Count, s.World.AudioEvents.Count);

    private static JourneySite Site(InkJourney j, JourneySiteKind kind, int skip = 0)
    {
        for (int y = -3; y <= 3; y++)
        for (int x = -3; x <= 3; x++)
        {
            var site = j.Site(x, y);
            if (site.Kind == kind && skip-- == 0) return site;
        }
        throw new InvalidOperationException("fixed seed lost site fixture");
    }

    private static Vector2 At(JourneySite site) => new(site.X, site.Y);

    private static InkDraftOffer Earn(CombatSimulation sim)
    {
        var w = sim.World;
        w.ManualOpen = false;
        w.XpOrbs.Add(new XpOrb { Pos = w.Hero.Pos, Value = w.Hero.XpToNext });
        sim.Step(1.0 / 60.0, default);
        Need(sim.GrowthOffer is { Rows.Count: 3 }, "fixture could not earn a real draft");
        return sim.GrowthOffer!;
    }

    private static void Start(CombatSimulation sim, int sand)
    {
        sim.BeginGrowthRun(Seed);
        Need(sim.ChooseGrowthStarter(SwordSchool.Thunder), "starter fixture");
        sim.World.Enemies.Clear();
        for (int i = 0; i < sand; i++)
        {
            Earn(sim);
            Need(sim.SkipGrowth(), "could not earn sand from real forfeits");
        }
        sim.World.ManualOpen = false;
        Need(sim.GrowthShards == sand, "fixture sand");
    }

    public static void Run(InkGame game)
    {
        var s = game.Sim;
        Start(s, 2);
        var w = s.World;
        var h = w.Hero;
        var j = s.Journey!;
        var memory = Site(j, JourneySiteKind.Memory);
        h.Pos = At(memory);
        h.Intent = 18;
        var limited = Snapshot(s);
        Press(game, shift: true);
        Need(Snapshot(s) == limited && !j.IsClaimed(memory), "unaffordable Shift+F spent or silently took free F");
        Need(s.JourneyHint.Contains("2/3"), "nearby hint omitted affordability before spending");
        Press(game, shift: false);
        Need(s.GrowthShards == 2 && h.Intent == 18 && j.IsClaimed(memory)
            && w.XpOrbs.Count == 1 && w.XpOrbs[0].Magnetized && w.XpOrbs[0].Value == 12,
            "plain F no longer gave its original free 12 XP pickup");

        Start(s, 6);
        w = s.World;
        h = w.Hero;
        j = s.Journey!;
        memory = Site(j, JourneySiteKind.Memory);
        var next = Site(j, JourneySiteKind.Memory, 1);
        h.Pos = At(memory) + Vector2.Right * (InkJourney.SiteReach + 1);
        h.Intent = 19;
        var before = Snapshot(s);
        Press(game, shift: true);
        Need(Snapshot(s) == before, "remote Shift+F changed state");
        h.Pos = At(Site(j, JourneySiteKind.Spring));
        h.Hp -= 31;
        float hp = h.Hp;
        Press(game, shift: true);
        Need(h.Hp == hp && Snapshot(s) == before, "Shift+F fell through to free spring");
        h.Pos = At(Site(j, JourneySiteKind.Beacon));
        Press(game, shift: true);
        Need(!s.HasJourneyArrival && Snapshot(s) == before, "Shift+F summoned free beacon");
        h.Pos = At(memory);
        w.ManualOpen = true;
        Press(game, shift: true);
        Need(Snapshot(s) == before, "spent during open sword book");
        w.ManualOpen = false;
        w.GameOver = true;
        Press(game, shift: true);
        Need(Snapshot(s) == before, "spent after death");
        w.GameOver = false;
        w.Victory = true;
        Press(game, shift: true);
        Need(Snapshot(s) == before, "spent after victory");
        w.Victory = false;
        Press(game, shift: true, echo: true);
        Press(game, shift: true, pressed: false);
        Press(game, shift: true, ctrl: true);
        Need(Snapshot(s) == before, "repeated/released/extra-modifier event spent sand");
        h.Intent = h.MaxIntent;
        var full = Snapshot(s);
        Press(game, shift: true);
        Need(Snapshot(s) == full && s.JourneyHint.Contains("剑意已满"), "full sword intent consumed or advertised a trade");

        h.Intent = 19;
        Need(s.JourneyHint.Contains("Shift+F") && s.JourneyHint.Contains("+45"), "available paid alternative not explained");
        var distantOrb = new XpOrb { Pos = h.Pos + Vector2.Down * 300, Value = 1 };
        w.XpOrbs.Add(distantOrb);
        Press(game, shift: true);
        Need(s.GrowthShards == 3 && h.Intent == 64 && j.IsClaimed(memory) && w.XpOrbs.Count == 2
            && distantOrb.Magnetized && w.XpOrbs[1].Magnetized && w.XpOrbs[1].Value == 12,
            "paid choice must add only +45 intent at price 3 and not remove the original free XP");
        Need(s.JourneyHint.Contains("灵砂 6→3") && s.JourneyHint.Contains("剑意 +45"),
            "paid transaction has no separate visible receipt");
        w.ManualOpen = true;
        Need(!s.JourneyHint.Contains("残简已换"), "receipt overlay stayed visible on a paused book");
        w.ManualOpen = false;
        for (int i=0; i<68; i++) j.AdvanceClock();
        Need(s.JourneyHint.Contains("灵砂 6→3"), "receipt vanished before its reading window");
        j.AdvanceClock();
        Need(!s.JourneyHint.Contains("残简已换"), "spent receipt did not expire");

        h.Pos = At(next);
        var cooldown = Snapshot(s);
        Press(game, shift: true);
        Need(Snapshot(s) == cooldown && !j.IsClaimed(next), "paid bypassed normal site cooldown");
        for (int i = 69; i < 45 * InkJourney.Hz; i++) j.AdvanceClock();
        h.Pos = At(memory);
        Press(game, shift: true);
        Press(game, shift: false);
        Need(Snapshot(s) == cooldown, "claimed site yielded a second paid or free reward");
        h.Pos = At(next);
        h.Intent = 92;
        w.LowVfx = true;
        Press(game, shift: true);
        w.LowVfx = false;
        Need(h.Intent == h.MaxIntent && s.GrowthShards == 0 && j.IsClaimed(next), "paid restore overfilled or did not charge exact remainder");

        Start(s, 3);
        w = s.World;
        j = s.Journey!;
        for (int i = 0; i < InkJourney.EarlyTicks; i++) j.AdvanceClock();
        w.KillCount = InkJourney.EarlyKills;
        s.Step(1.0 / 60.0, default);
        Need(s.JourneyGate.HasValue && j.EarlyEligible(w.KillCount), "early shrine fixture");
        w.Hero.Pos = s.JourneyGate!.Value;
        var nearGate = Snapshot(s);
        Press(game, shift: true);
        Need(Snapshot(s) == nearGate && j.EarlyEligible(w.KillCount), "paid chord activated the shrine");
        Press(game, shift: false);
        Need(!j.EarlyEligible(w.KillCount), "plain F lost ability to invoke the shrine");
        s.Step(1.0 / 60.0, default);
        Need(j.BossBegun, "shrine did not start the encounter");
        w.Hero.Pos = At(Site(j, JourneySiteKind.Memory));
        var duringBoss = Snapshot(s);
        Press(game, shift: true);
        Need(Snapshot(s) == duringBoss, "paid chord worked after the boss was summoned");

        // Paired, already-refreshed offers keep their snapshots through the trade,
        // and a subsequent generation must still match an untouched same-seed run.
        var control = new CombatSimulation();
        Start(s, 3);
        Start(control, 3);
        Earn(s); Earn(control);
        Need(s.RefreshGrowth() && control.RefreshGrowth(), "refresh fixture");
        var paidOffer = s.GrowthOffer!;
        Need(control.GrowthOffer!.Rows.SequenceEqual(paidOffer.Rows), "fixture seed mismatch");
        s.World.ManualOpen = control.World.ManualOpen = false;
        s.World.Hero.Pos = control.World.Hero.Pos = At(Site(s.Journey!, JourneySiteKind.Memory));
        Press(game, shift: true);
        Need(control.TryJourneyInteract() && s.GrowthShards == 0
            && s.World.XpOrbs.Select(x => x.Value).SequenceEqual(control.World.XpOrbs.Select(x => x.Value)),
            "banked draft prevented the spend, or paid and free yielded different XP");
        s.World.ManualOpen = control.World.ManualOpen = true;
        Need(ReferenceEquals(paidOffer, s.GrowthOffer) && !s.RefreshGrowth() && !control.RefreshGrowth(),
            "transaction affected banked cards or their once-only refresh");
        Need(s.AcceptGrowth(paidOffer.Rows[0]) && control.AcceptGrowth(paidOffer.Rows[0]), "resolve fixture");
        Need(Earn(s).Rows.SequenceEqual(Earn(control).Rows), "trade advanced the draft random stream");
        Need(Enumerable.Range(0, 8).All(_ => s.World.Rng.Next() == control.World.Rng.Next()),
            "trade advanced the combat random stream");
        GD.Print("INK MEMORY TRADE PASS realF/ShiftF freeXP=12 price=3 gain=45/capped noRemote/noDuplicate/noReroll");
    }
}
