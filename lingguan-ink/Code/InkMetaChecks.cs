using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace LingguanInk;

/// Exercises the profile store without Godot, existing user saves, or network access.
internal static class InkMetaChecks
{
    private static void Need(bool result, string detail)
    {
        if (!result) throw new InvalidOperationException("INK META " + detail);
    }

    private static InkRunResult RunFixture(bool won = false, InkRunOrigin source = InkRunOrigin.Interactive) =>
        new(Guid.NewGuid(), source, DateTimeOffset.UnixEpoch.AddDays(100), won,
            6121, "return-edge", 54.5f, 4, 18, 350f, 120f,
            [new("light", "return-edge", 2)],
            ["return-edge", "lantern"],
            [new("net", 3, 3, 192f), new("garden", 1, 0, 0f)],
            []);

    public static void Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "lingguan-ink-meta-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new InkMetaStore(Path.Combine(root, "roundtrip"));
            Need(store.Load().State == InkMetaReadState.New && !Directory.Exists(root), "empty load wrote disk");
            foreach (var source in new[] { InkRunOrigin.Practice, InkRunOrigin.Diagnostic })
                Need(store.TryRecord(RunFixture(true, source)).State == InkMetaWriteState.NotInteractive,
                    "practice or diagnostic wrote progress");
            Need(!Directory.Exists(root), "non-interactive recording wrote directory");
            var first = RunFixture();
            var saved = store.TryRecord(first);
            Need(saved.State == InkMetaWriteState.Saved && saved.Profile.Runs == 1 && saved.Profile.Wins == 0,
                "failed first run not saved");
            Need(saved.NewCombinations.SequenceEqual(new[] { "net" }), "a cast with zero damage became a discovery");
            Need(saved.NewCards.SequenceEqual(new[] { "lantern", "return-edge" }), "mid-run learning missing");
            Need(File.Exists(store.BackupPath), "first run has no recovery copy");
            var panel = new InkMetaStore(Path.GetDirectoryName(store.SavePath)!);
            var loaded = panel.Load();
            Need(loaded.State == InkMetaReadState.Ready && loaded.Profile.History[0].Build[0].Rank == 2 &&
                loaded.Profile.History[0].Seed == 6121 && loaded.Profile.Kills == 18,
                "independent store could not roundtrip");
            byte[] prior = File.ReadAllBytes(store.SavePath);
            Need(panel.TryRecord(first).State == InkMetaWriteState.Duplicate &&
                File.ReadAllBytes(store.SavePath).SequenceEqual(prior), "duplicate wrote save");
            var second = RunFixture(true);
            var next = panel.TryRecord(second);
            Need(next.State == InkMetaWriteState.Saved && next.Profile.Wins == 1 && next.Profile.Kills == 36 &&
                next.Profile.History[0].Id == second.Id && next.NewCombinations.Count == 0,
                "second commit did not update journal");
            Need(File.ReadAllBytes(store.BackupPath).SequenceEqual(prior), "backup isn't the last known good");
            File.WriteAllText(store.SavePath, "{not valid");
            var recovered = store.Load();
            Need(recovered.State == InkMetaReadState.Recovered && recovered.Profile.Runs == 1,
                "didn't recover from valid backup");
            Need(store.TryRecord(second).State == InkMetaWriteState.Saved && store.Load().Profile.Runs == 2 &&
                File.ReadAllBytes(store.BackupPath).SequenceEqual(prior), "recovery overwrote usable backup");
            Need(store.Load().Profile.Achievements.Contains("first-win") &&
                store.Load().Profile.Achievements.Contains("first-combination") &&
                !store.Load().Profile.Achievements.Contains("three-formations"), "achievement not tied to evidence");

            var strict = new InkMetaStore(Path.Combine(root, "strict"));
            Directory.CreateDirectory(Path.GetDirectoryName(strict.SavePath)!);
            File.WriteAllBytes(strict.BackupPath, prior);
            const string future = "{\"version\":2,\"opaque\":true}";
            File.WriteAllText(strict.SavePath, future);
            Need(strict.Load().State == InkMetaReadState.FutureVersion &&
                strict.TryRecord(first).State == InkMetaWriteState.FutureVersion &&
                File.ReadAllText(strict.SavePath) == future &&
                File.ReadAllBytes(strict.BackupPath).SequenceEqual(prior), "future primary overwritten or silently downgraded");
            File.WriteAllText(strict.BackupPath, future);
            File.WriteAllText(strict.SavePath, "torn");
            Need(strict.Load().State == InkMetaReadState.FutureVersion &&
                strict.TryRecord(first).State == InkMetaWriteState.FutureVersion &&
                File.ReadAllText(strict.BackupPath) == future, "future recovery copy overwritten");

            File.WriteAllBytes(strict.SavePath, prior);
            Need(strict.Load().State == InkMetaReadState.Ready &&
                strict.TryRecord(second).State == InkMetaWriteState.FutureVersion &&
                File.ReadAllText(strict.BackupPath) == future &&
                File.ReadAllBytes(strict.SavePath).SequenceEqual(prior), "older valid primary destroyed future backup");

            File.WriteAllText(strict.SavePath, "{\"version\":1}");
            File.WriteAllText(strict.BackupPath, "also torn");
            Need(strict.Load().State == InkMetaReadState.Corrupt &&
                strict.TryRecord(first).State == InkMetaWriteState.Corrupt &&
                File.ReadAllText(strict.SavePath) == "{\"version\":1}", "both invalid files must not be overwritten");

            var invalid = new InkMetaStore(Path.Combine(root, "invalid"));
            Need(invalid.TryRecord(first with { Seconds = float.NaN }).State == InkMetaWriteState.InvalidResult
                && !File.Exists(invalid.SavePath), "nonfinite result spilled into JSON");
            Need(invalid.TryRecord(first with { Id = Guid.Empty }).State == InkMetaWriteState.InvalidResult,
                "anonymous run accepted");

            var crowded = new InkMetaStore(Path.Combine(root, "bounded"));
            for (int i = 0; i < InkMetaStore.HistoryLimit + 2; i++)
                Need(crowded.TryRecord(RunFixture()).State == InkMetaWriteState.Saved, "history write rejected");
            var capped = crowded.Load().Profile;
            Need(capped.History.Count == InkMetaStore.HistoryLimit && capped.Runs == InkMetaStore.HistoryLimit + 2,
                "history bound removed aggregate statistics");

            var contested = new InkMetaStore(Path.Combine(root, "lock"));
            Directory.CreateDirectory(Path.GetDirectoryName(contested.SavePath)!);
            using (File.Open(contested.SavePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                Need(Task.Run(() => contested.TryRecord(first)).Result.State == InkMetaWriteState.Unavailable,
                    "overlapping process ignored exclusive commit lock");
            Need(contested.TryRecord(first).State == InkMetaWriteState.Saved && contested.Load().Profile.Runs == 1,
                "commit couldn't retry after contention");
            Need(!Directory.EnumerateFiles(root, "*.tmp-*", SearchOption.AllDirectories).Any(), "left staging files");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}
