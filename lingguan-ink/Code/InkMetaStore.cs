using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LingguanInk;

internal enum InkRunOrigin { Interactive = 0, Practice = 1, Diagnostic = 2 }
internal enum InkMetaReadState { New, Ready, Recovered, Corrupt, FutureVersion, Unavailable }
internal enum InkMetaWriteState { Saved, Duplicate, NotInteractive, InvalidResult, Corrupt, FutureVersion, Unavailable }

internal sealed record InkRunCard(string Slot, string Id, int Rank);
internal sealed record InkRunCombination(string Id, int Casts, int Kills, float Damage, float PeakDamage = 0);
internal sealed record InkRunResult(Guid Id, InkRunOrigin Source, DateTimeOffset EndedUtc, bool Won,
    int? Seed, string? StartingSchool, float Seconds, int Level, int Kills, float Damage, float Taken,
    IReadOnlyList<InkRunCard> Build, IReadOnlyList<string> Learned, IReadOnlyList<InkRunCombination> Combinations,
    IReadOnlyList<string> PendingEvolutions)
{
    [JsonIgnore]
    public InkRunCombination? BestCombination => Combinations.Where(x => x.Damage > 0)
        .OrderByDescending(x => x.Damage).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();

    // Old saves have only aggregate damage. Never estimate a cast peak from that history.
    [JsonIgnore]
    public InkRunCombination? BestSingleCombination => Combinations.Where(x => x.PeakDamage > 0)
        .OrderByDescending(x => x.PeakDamage).ThenBy(x => x.Id, StringComparer.Ordinal).FirstOrDefault();
}

internal sealed record InkMetaProfile(int Version, long Runs, long Wins, long Kills,
    IReadOnlyList<InkRunResult> History, IReadOnlyList<Guid> RecentIds,
    IReadOnlyList<string> CardsSeen, IReadOnlyList<string> CombinationsSeen)
{
    [JsonIgnore]
    public IReadOnlyList<string> Achievements
    {
        get
        {
            var result = new List<string>(3);
            if (Wins > 0) result.Add("first-win");
            if (CombinationsSeen.Count > 0) result.Add("first-combination");
            if (CombinationsSeen.Contains("net") && CombinationsSeen.Contains("garden") &&
                CombinationsSeen.Contains("fault")) result.Add("three-formations");
            return result.AsReadOnly();
        }
    }
}

internal sealed record InkMetaRead(InkMetaReadState State, InkMetaProfile Profile);
internal sealed record InkMetaWrite(InkMetaWriteState State, InkMetaProfile Profile,
    IReadOnlyList<string> NewCards, IReadOnlyList<string> NewCombinations);

/// <summary>
/// Persists completed runs only; journal loadouts are historical snapshots, not a next-run unlock or inventory.
/// A valid newer schema and unreadable or irrecoverable saves are never replaced.
/// </summary>
internal sealed class InkMetaStore
{
    public const int CurrentVersion = 1;
    public const int HistoryLimit = 20;
    private const int RecentIdLimit = 128;
    private const int DiscoveryLimit = 512;
    private const int MaxFileBytes = 512 * 1024;
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        MaxDepth = 16
    };
    private static readonly InkMetaProfile Empty = new(CurrentVersion, 0, 0, 0, [], [], [], []);
    private readonly string _directory;
    public string SavePath { get; }
    public string BackupPath => SavePath + ".bak";

    public InkMetaStore(string directory)
    {
        _directory = Path.GetFullPath(directory);
        SavePath = Path.Combine(_directory, "lingguan-ink-profile.json");
    }

    private enum CandidateState { Missing, Valid, Invalid, Future, Unavailable }
    private sealed record Candidate(CandidateState State, InkMetaProfile? Profile = null);

    public InkMetaRead Load()
    {
        var main = ReadCandidate(SavePath);
        return main.State switch
        {
            CandidateState.Valid => new(InkMetaReadState.Ready, main.Profile!),
            CandidateState.Future => new(InkMetaReadState.FutureVersion, Empty),
            CandidateState.Unavailable => new(InkMetaReadState.Unavailable, Empty),
            _ => Choose(main, ReadCandidate(BackupPath))
        };
    }

    private static InkMetaRead Choose(Candidate main, Candidate backup)
    {
        if (main.State == CandidateState.Valid) return new(InkMetaReadState.Ready, main.Profile!);
        if (main.State == CandidateState.Future || backup.State == CandidateState.Future)
            return new(InkMetaReadState.FutureVersion, Empty);
        if (main.State == CandidateState.Unavailable || backup.State == CandidateState.Unavailable)
            return new(InkMetaReadState.Unavailable, Empty);
        if (backup.State == CandidateState.Valid) return new(InkMetaReadState.Recovered, backup.Profile!);
        if (main.State == CandidateState.Invalid || backup.State == CandidateState.Invalid)
            return new(InkMetaReadState.Corrupt, Empty);
        return new(InkMetaReadState.New, Empty);
    }

    public InkMetaWrite TryRecord(InkRunResult result)
    {
        if (result.Source != InkRunOrigin.Interactive)
            return Rejected(InkMetaWriteState.NotInteractive);
        if (!ValidRun(result)) return Rejected(InkMetaWriteState.InvalidResult);

        string? pending = null;
        InkMetaProfile original = Empty;
        try
        {
            Directory.CreateDirectory(_directory);
            // Short-lived exclusive lock prevents two game instances from losing one another's updates.
            // Leave the empty lock file on disk: deleting a live lock would race a second process.
            using var lease = File.Open(SavePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var main = ReadCandidate(SavePath);
            var backup = ReadCandidate(BackupPath);
            var loaded = Choose(main, backup);
            original = loaded.Profile;
            if (loaded.State == InkMetaReadState.FutureVersion || backup.State == CandidateState.Future)
                return Rejected(InkMetaWriteState.FutureVersion, original);
            if (loaded.State == InkMetaReadState.Unavailable || backup.State == CandidateState.Unavailable)
                return Rejected(InkMetaWriteState.Unavailable, original);
            if (loaded.State == InkMetaReadState.Corrupt) return Rejected(InkMetaWriteState.Corrupt, original);
            if (original.RecentIds.Contains(result.Id)) return Rejected(InkMetaWriteState.Duplicate, original);
            if (original.Runs == long.MaxValue || original.Kills > long.MaxValue - result.Kills)
                return Rejected(InkMetaWriteState.InvalidResult, original);

            var next = FreezeRun(result);
            var cards = SortIds(next.Learned.Concat(next.Build.Select(x => x.Id)));
            var combinations = SortIds(next.Combinations.Where(x => x.Damage > 0).Select(x => x.Id));
            var profile = new InkMetaProfile(CurrentVersion, original.Runs + 1, original.Wins + (next.Won ? 1 : 0),
                original.Kills + next.Kills,
                Freeze(original.History.Prepend(next).Take(HistoryLimit)),
                Freeze(original.RecentIds.Prepend(next.Id).Take(RecentIdLimit)),
                SortIds(original.CardsSeen.Concat(cards)), SortIds(original.CombinationsSeen.Concat(combinations)));
            if (!ValidProfile(profile)) return Rejected(InkMetaWriteState.InvalidResult, original);

            pending = WriteStage(profile);
            if (main.State == CandidateState.Valid)
                File.Replace(pending, SavePath, BackupPath, ignoreMetadataErrors: true);
            else
                File.Move(pending, SavePath, overwrite: true); // don't demote an invalid primary over valid backup
            pending = null;

            if (loaded.State == InkMetaReadState.New)
            {
                // The first write has no prior version. Seed the backup after the successful primary commit.
                try
                {
                    pending = WriteStage(profile);
                    File.Move(pending, BackupPath);
                    pending = null;
                }
                catch (IOException) { } // the primary still committed successfully
                catch (UnauthorizedAccessException) { }
            }
            return new(InkMetaWriteState.Saved, profile,
                SortIds(cards.Except(original.CardsSeen, StringComparer.Ordinal)),
                SortIds(combinations.Except(original.CombinationsSeen, StringComparer.Ordinal)));
        }
        catch (IOException) { return Rejected(InkMetaWriteState.Unavailable, original); }
        catch (UnauthorizedAccessException) { return Rejected(InkMetaWriteState.Unavailable, original); }
        finally { RemoveStage(pending); }
    }

    private static InkMetaWrite Rejected(InkMetaWriteState state, InkMetaProfile? profile = null) =>
        new(state, profile ?? Empty, [], []);

    private string WriteStage(InkMetaProfile profile)
    {
        string path = SavePath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using var stream = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            JsonSerializer.Serialize(stream, profile, Json);
            if (stream.Length > MaxFileBytes) throw new IOException("Ink profile exceeds storage limit");
            stream.Flush(flushToDisk: true);
            return path;
        }
        catch
        {
            RemoveStage(path);
            throw;
        }
    }

    private static void RemoveStage(string? path)
    {
        if (path == null) return;
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static Candidate ReadCandidate(string path)
    {
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > MaxFileBytes) return new(CandidateState.Unavailable); // unknown; preserve file
            using var document = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = Json.MaxDepth });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("version", out var header) ||
                header.ValueKind != JsonValueKind.Number || !header.TryGetInt32(out int version))
                return new(CandidateState.Invalid);
            if (version > CurrentVersion) return new(CandidateState.Future);
            if (version != CurrentVersion) return new(CandidateState.Invalid);
            var profile = root.Deserialize<InkMetaProfile>(Json);
            if (profile == null || !ValidProfile(profile)) return new(CandidateState.Invalid);
            return new(CandidateState.Valid, profile with
            {
                History = Freeze(profile.History.Select(FreezeRun)),
                RecentIds = Freeze(profile.RecentIds),
                CardsSeen = SortIds(profile.CardsSeen),
                CombinationsSeen = SortIds(profile.CombinationsSeen)
            });
        }
        catch (FileNotFoundException) { return new(CandidateState.Missing); }
        catch (DirectoryNotFoundException) { return new(CandidateState.Missing); }
        catch (JsonException) { return new(CandidateState.Invalid); }
        catch (IOException) { return new(CandidateState.Unavailable); }
        catch (UnauthorizedAccessException) { return new(CandidateState.Unavailable); }
    }

    private static bool ValidRun(InkRunResult run) =>
        run.Id != Guid.Empty && run.Source == InkRunOrigin.Interactive && run.EndedUtc != default &&
        run.Level > 0 && run.Kills >= 0 && Finite(run.Seconds) && Finite(run.Damage) && Finite(run.Taken) &&
        (run.StartingSchool == null || ValidId(run.StartingSchool)) &&
        run.Build is { Count: <= 25 } && run.Build.All(x => x != null && ValidId(x.Slot) && ValidId(x.Id) && x.Rank >= 1) &&
        run.Build.Select(x => (x.Slot, x.Id)).Distinct().Count() == run.Build.Count &&
        ValidIds(run.Learned, 64) && ValidIds(run.PendingEvolutions, 64) &&
        run.Combinations is { Count: <= 64 } && run.Combinations.All(x => x != null && ValidId(x.Id) &&
            x.Casts >= 0 && x.Kills >= 0 && Finite(x.Damage) && Finite(x.PeakDamage) &&
            x.PeakDamage <= x.Damage + 0.01f && (x.PeakDamage == 0 || x.Casts > 0) &&
            (x.Kills == 0 || x.Damage > 0)) &&
        run.Combinations.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() == run.Combinations.Count;

    private static bool ValidProfile(InkMetaProfile p) =>
        p.Version == CurrentVersion && p.Runs >= 0 && p.Wins >= 0 && p.Wins <= p.Runs && p.Kills >= 0 &&
        p.History != null && p.RecentIds != null && p.History.Count == Math.Min(p.Runs, HistoryLimit) &&
        p.RecentIds.Count == Math.Min(p.Runs, RecentIdLimit) &&
        p.RecentIds.All(x => x != Guid.Empty) && p.RecentIds.Distinct().Count() == p.RecentIds.Count &&
        p.History.All(run => run != null && ValidRun(run)) &&
        p.History.Select(x => x.Id).SequenceEqual(p.RecentIds.Take(p.History.Count)) &&
        p.Wins >= p.History.Count(x => x.Won) && p.Kills >= p.History.Sum(x => (long)x.Kills) &&
        ValidIds(p.CardsSeen, DiscoveryLimit) && ValidIds(p.CombinationsSeen, DiscoveryLimit);

    private static bool Finite(float value) => float.IsFinite(value) && value >= 0;
    private static bool ValidId(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 80 &&
        !value.Any(char.IsControl);
    private static bool ValidIds(IReadOnlyList<string>? values, int limit) =>
        values != null && values.Count <= limit && values.All(ValidId) &&
        values.Distinct(StringComparer.Ordinal).Count() == values.Count;
    private static InkRunResult FreezeRun(InkRunResult result) => result with
    {
        Build = Freeze(result.Build),
        Learned = SortIds(result.Learned),
        Combinations = Freeze(result.Combinations),
        PendingEvolutions = SortIds(result.PendingEvolutions)
    };
    private static IReadOnlyList<T> Freeze<T>(IEnumerable<T> values) => Array.AsReadOnly(values.ToArray());
    private static IReadOnlyList<string> SortIds(IEnumerable<string> values) =>
        Freeze(values.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal));
}
