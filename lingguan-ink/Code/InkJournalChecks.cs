using System;
using System.IO;
using Godot;

namespace LingguanInk;

/// Pin the interactive combat-to-journal boundary; smoke callers never use the normal save directory.
internal static class InkJournalChecks
{
    public static void Run()
    {
        static void Need(bool condition, string detail)
        {
            if (!condition) throw new InvalidOperationException("INK JOURNAL " + detail);
        }

        string scratch = Path.Combine(Path.GetTempPath(), "lingguan-ink-journal-check-" + Guid.NewGuid().ToString("N"));
        var store = new InkMetaStore(scratch);
        try
        {
            var journal = new InkRunJournal(scratch);
            var game = new CombatSimulation { Assist = false };
            game.Reset();
            journal.Begin(game, 42001, SwordSchool.ReturnEdge);
            Need(!journal.CanStartNextRun(false) && !journal.CanStartNextRun(true),
                "restart keys must not discard a live run");
            var lab = new CombatSimulation(true);
            lab.Reset();
            lab.World.Victory = true;
            Need(journal.Observe(lab) == null && !File.Exists(store.SavePath), "practice terminal wrote interactive profile");

            // Drive a genuine formation against a tough foe, then die to a real near-contact hit.
            game.World.Enemies.Clear();
            game.World.Enemies.Add(new EnemyState
            {
                Id = 98765, Kind = EnemyKind.Boss, Pos = Vector2.Right * 92,
                Hp = 50000, MaxHp = 50000, Radius = 26, AttackCooldown = 999
            });
            game.World.Manual.AddSchool(ActionSlot.Flying, SwordSchool.Thunder);
            for (int i = 0; i < 240 && game.Meter.Damage[(int)HitSource.Net] <= 0; i++)
            {
                game.Step(1.0 / 60, new InputFrame { AimDir = Vector2.Right, LightHeld = true });
                Need(journal.Observe(game) == null, "nonterminal run published a result");
            }
            Need(game.Meter.Damage[(int)HitSource.Net] > 0 && !File.Exists(store.SavePath),
                "test did not land a real net hit");

            game.AutoSlash = false;
            game.ClearCombatInput();
            game.World.Form = null;
            game.World.Enemies.Clear();
            game.World.EnemyShots.Clear();
            game.World.FlyingSwords.Clear();
            game.World.Waves.Clear();
            game.World.Hero.AttackCooldown = 20;
            game.World.Hero.LungeTimer = 0;
            game.World.Hero.Vel = Vector2.Zero;
            game.World.Hero.Hp = 1;
            game.World.Hero.InvulnTimer = 0f;
            game.World.HitstopTimer = 0f;
            game.World.Enemies.Add(new EnemyState
            {
                Id = 98766, Kind = EnemyKind.Wisp, Pos = game.World.Hero.Pos + Vector2.Right * 12,
                Hp = 1000, MaxHp = 1000, Radius = 15, AttackCooldown = 0
            });
            for (int i = 0; i < 8 && !game.World.GameOver; i++) game.Step(1.0 / 60, default);
            Need(game.World.GameOver, "test did not reach real defeat");
            Need(!journal.CanStartNextRun(false), "restart could race an unpublished terminal result");
            var result = journal.Observe(game);
            Need(result is { Won: false, Seed: 42001 } && result.BestCombination is { Id: "net", Damage: > 0 } &&
                result.Damage == game.Meter.Total && result.Kills == game.World.KillCount,
                "terminal snapshot wasn't drawn from paid events");
            var first = result?.BestSingleCombination;
            Need(first is { Id: "net", PeakDamage: > 0 } && first.PeakDamage == first.Damage,
                "the first real cast did not produce a measured single-cast peak");
            var saved = store.Load().Profile.History[0];
            Need(saved.BestSingleCombination?.PeakDamage == first?.PeakDamage,
                "the single-cast peak did not survive reload");
            var mixed = saved with
            {
                Combinations =
                [
                    new("net", 9, 2, 640, 100),
                    new("garden", 2, 3, 380, 300),
                    new("fault", 1, 0, 0)
                ]
            };
            Need(mixed.BestCombination?.Id == "net" && mixed.BestSingleCombination?.Id == "garden",
                "settlement conflated most cumulative damage with hardest cast");
            Need((mixed with { Combinations = [new("net", 9, 2, 640)] }).BestSingleCombination == null,
                "historical totals without a peak were reinterpreted as evidence");
            Need(journal.LastCommit?.State == InkMetaWriteState.Saved &&
                store.Load().Profile.CombinationsSeen.Count == 1, "real combination didn't reach the codex");
            Need(ReferenceEquals(result, journal.Observe(game)) && store.Load().Profile.Runs == 1,
                "terminal repeated frames duplicated progress");

            game.Reset();
            journal.Begin(game, origin: InkRunOrigin.Diagnostic);
            game.World.GameOver = true;
            Need(journal.Observe(game) == null && store.Load().Profile.Runs == 1,
                "diagnostics or resets wrote another run");
            game.Reset();
            journal.Begin(game, 42002, SwordSchool.Lantern);
            game.World.Victory = true;
            using (File.Open(store.SavePath + ".lock", FileMode.Open, System.IO.FileAccess.ReadWrite, FileShare.None))
            {
                var pending = journal.Observe(game);
                Need(journal.LastCommit?.State == InkMetaWriteState.Unavailable && !journal.CanStartNextRun(false),
                    "locked save did not keep pending result");
                Need(ReferenceEquals(pending, journal.Result) && journal.CanStartNextRun(true),
                    "pending result or explicit override incorrect");
            }
            Need(journal.CanStartNextRun(false) && store.Load().Profile.Runs == 2, "restart retry lost result");
            GD.Print("INK JOURNAL PASS");
        }
        finally
        {
            if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        }
    }
}
