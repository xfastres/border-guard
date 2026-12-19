using System;
using System.IO;
using System.Linq;
using Godot;

namespace LingguanInk;

/// Pin the interactive combat-to-journal boundary; smoke callers never use the normal save directory.
internal static class InkJournalChecks
{
    private static void Need(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException("INK JOURNAL " + detail);
    }

    public static void Run()
    {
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
            RunRecommendations(Path.Combine(scratch, "recap"), result!);
            GD.Print("INK JOURNAL PASS");
        }
        finally
        {
            if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        }
    }

    private static void RunRecommendations(string scratch, InkRunResult paidNetDefeat)
    {
        var store = new InkMetaStore(scratch);
        var s = new CombatSimulation { Assist = false };
        var journal = new InkRunJournal(scratch, InkGame.CaptureInkBuild);
        void Start(int seed)
        {
            s.BeginGrowthRun(seed);
            journal.Begin(s, seed, SwordSchool.Thunder);
            Need(s.ChooseGrowthStarter(SwordSchool.Thunder), "recommendation fixture starter unavailable");
        }

        Start(42003);
        var book = s.World.Manual;
        Need(book.Acquire(0) && book.Acquire(3) && book.Acquire(4), "recommendation fixture acquisition");
        s.World.ManualOpen = true;
        Need(s.MoveInkCard(0, null), "recommendation fixture reserve");
        s.World.ManualOpen = false;
        s.World.GameOver = true;
        var partial = journal.Observe(s) ?? throw new InvalidOperationException("INK JOURNAL no partial recap");
        Need(partial.PendingEvolutions[0] == "verse-0" && partial.Learned.Contains("verse-4")
            && partial.Build.Any(c => c is { Id: "verse-3", Slot: "light", Rank: 2 })
            && !partial.Build.Any(c => c.Id == "verse-0"), "wrong recommendation snapshot");
        string advice = InkHud.JournalNextRunHint(partial, journal.Profile);
        Need(advice.Contains("引雷") && advice.Contains("还差 1 重") && advice.Contains("追霆") && !advice.Contains("折影"),
            "next-run advice preferred the low-ID reserve instead of the near-evolved equipped card: " + advice);

        Need(store.TryRecord(paidNetDefeat).State == InkMetaWriteState.Saved, "could not stage the observed Net record");
        journal = new InkRunJournal(scratch, InkGame.CaptureInkBuild);
        Need(journal.Profile.Wins == 0 && journal.Profile.CombinationsSeen.Contains("net"), "missing saved Net prerequisite");
        Start(42004);
        for (int id = 0; id < InkCards.CardCount; id++)
            for (int copy = book.RankOf(id); copy < InkCards.MaxRank; copy++)
                Need(book.Acquire(id), "recommendation fixture full mastery");
        s.World.Victory = true;
        using (File.Open(store.SavePath + ".lock", FileMode.Open, System.IO.FileAccess.ReadWrite, FileShare.None))
        {
            var mastered = journal.Observe(s) ?? throw new InvalidOperationException("INK JOURNAL no mastery recap");
            Need(mastered.PendingEvolutions.Count == 0 && mastered.Build.Count == 9 && mastered.Won
                && journal.LastCommit?.State == InkMetaWriteState.Unavailable, "wrong pending-save mastery snapshot");
            string notYet = InkHud.JournalNextRunHint(mastered, journal.Profile);
            Need(notYet.Contains("伏雷剑式") && notYet.Contains("还差一次通关") && !notYet.Contains("开局可选"),
                "recommendation credited a win that hadn't been saved: " + notYet);
        }
        var saved = journal.RetryCommit();
        string ready = InkHud.JournalNextRunHint(journal.Result!, journal.Profile);
        Need(saved?.State == InkMetaWriteState.Saved && ready.Contains("伏雷剑式") && ready.Contains("开局可选"),
            "completed mastery left no actionable saved unlock: " + ready);
        Need(!InkHud.JournalNextRunHint(journal.Result!, null).Contains("开局可选"),
            "unreadable profile promised an unlock");
        GD.Print("INK JOURNAL ADVICE PASS equipped-nearest/authentic-ranks/saved-only/all-evolved");
    }
}
