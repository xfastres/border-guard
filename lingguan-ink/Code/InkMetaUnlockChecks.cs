using System;
using System.IO;
using Godot;

namespace LingguanInk;

/// Isolates progression fixtures from user:// and plays the real alternative opening attack.
internal static class InkMetaUnlockChecks
{
    private static void Need(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException("INK META UNLOCK " + detail);
    }

    private static InkRunResult Result(bool won, float netDamage) =>
        new(Guid.NewGuid(), InkRunOrigin.Interactive, DateTimeOffset.UnixEpoch.AddDays(100),
            won, 42001, "thunder", 180f, 8, 70, 8000f, 50, [], [],
            [new("net", 1, 0, netDamage)], []);

    public static void Run()
    {
        string path = Path.Combine(Path.GetTempPath(), "ink-meta-unlock-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new InkMetaStore(path);
            var beginner = new CombatSimulation();
            beginner.BeginGrowthRun(6121);
            beginner.ApplyInkMetaUnlocks(store.Load().Profile);
            Need(!beginner.CanChooseMetaStarter && !beginner.ChooseMetaStarter(), "first-run starter leaked");
            foreach (var school in new[] { SwordSchool.ReturnEdge, SwordSchool.Thunder, SwordSchool.Lantern })
            {
                var normal = new CombatSimulation();
                normal.BeginGrowthRun(6121);
                Need(normal.ChooseGrowthStarter(school) && normal.World.Manual.RankOf(InkCards.Starter(school)) == 1 &&
                    normal.World.Manual.EquippedCardCount == 1, "one of the three normal starters was restricted");
            }

            // Casting into empty space is not a discovery, even if the run wins.
            Need(store.TryRecord(Result(true, 0)).State == InkMetaWriteState.Saved, "win fixture didn't save");
            beginner.ApplyInkMetaUnlocks(store.Load().Profile);
            Need(!beginner.CanChooseMetaStarter, "zero paid damage unlocked a variant");
            var winless = new InkMetaStore(Path.Combine(path, "winless"));
            Need(winless.TryRecord(Result(false, 450)).State == InkMetaWriteState.Saved, "damage fixture didn't save");
            beginner.ApplyInkMetaUnlocks(winless.Load().Profile);
            Need(!beginner.CanChooseMetaStarter, "a loss alone unlocked the next starting style");
            Need(store.TryRecord(Result(false, 450)).State == InkMetaWriteState.Saved, "paid discovery didn't save");
            var reopened = new InkMetaStore(path).Load();
            Need(reopened.State == InkMetaReadState.Ready && InkMetaContent.VoltUnlocked(reopened.Profile),
                "genuine win + paid net didn't survive a fresh read");

            var lab = new CombatSimulation(true);
            lab.BeginGrowthRun(6121);
            lab.ApplyInkMetaUnlocks(reopened.Profile);
            Need(!lab.CanChooseMetaStarter && !lab.ChooseMetaStarter(), "practice got the interactive variant");

            var alt = new CombatSimulation { AutoSlash = false, Assist = false };
            alt.BeginGrowthRun(6121);
            alt.ApplyInkMetaUnlocks(reopened.Profile);
            Need(alt.CanChooseMetaStarter && alt.ChooseMetaStarter(), "unlocked variant isn't selectable");
            var book = alt.World.Manual;
            Need(book.RankOf(InkMetaContent.VoltCard) == 1 && book.RankOf(InkCards.Starter(SwordSchool.Thunder)) == 0 &&
                book.EquippedCardCount == 1 && book.EquippedSlot(InkMetaContent.VoltCard) == ActionSlot.Light &&
                alt.GrowthStarter == SwordSchool.Thunder && !alt.NeedsStarter && !alt.World.ManualOpen,
                "variant carried over progress or used a second slot");
            Need(!alt.ChooseMetaStarter(), "mid-run variant could be applied again");

            var stock = new CombatSimulation { AutoSlash = false, Assist = false };
            stock.BeginGrowthRun(6121);
            stock.ApplyInkMetaUnlocks(reopened.Profile);
            Need(stock.ChooseGrowthStarter(SwordSchool.Thunder), "ordinary starter replaced after unlock");
            Strike(stock);
            Strike(alt);
            Need(stock.Meter.Damage[(int)HitSource.Light] > 0 && alt.Meter.Damage[(int)HitSource.Light] > 0,
                "comparison needs real contact");
            Need(stock.World.ThunderMines.Count == 0 && alt.World.ThunderMines.Count > 0 && book.CardBursts > 0,
                "alternate opener didn't use the existing ward mechanic");
            Need(stock.World.Hero.DamageMult == alt.World.Hero.DamageMult &&
                stock.World.Hero.RangeMult == alt.World.Hero.RangeMult, "permanent stats changed");

            alt.BeginGrowthRun(6119);
            Need(!alt.CanChooseMetaStarter, "eligibility leaked through reset without a run's profile");
            alt.ApplyInkMetaUnlocks(reopened.Profile);
            Need(alt.CanChooseMetaStarter && alt.World.Hero.Level == 1, "saved content wasn't reusable after reset");
            GD.Print("INK META UNLOCK PASS");
        }
        finally
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }
    }

    private static void Strike(CombatSimulation game)
    {
        game.World.Enemies.Clear();
        game.World.Enemies.Add(new EnemyState
        {
            Id = 93425, Kind = EnemyKind.Boss, Pos = Vector2.Right * 92,
            Hp = 50000, MaxHp = 50000, Radius = 26, AttackCooldown = 999
        });
        game.Step(1.0 / 60, new InputFrame { AimDir = Vector2.Right, LightPressed = true });
    }
}
