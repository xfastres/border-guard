using System;
using System.Collections.Generic;
using System.Linq;

namespace LingguanInk;

/// <summary>M3 can supply actual inventory and pending evolution IDs instead of the prototype's school-slot snapshot.</summary>
internal sealed record InkRunBuildEvidence(IReadOnlyList<InkRunCard> Build,
    IReadOnlyList<string> Learned, IReadOnlyList<string> PendingEvolutions);

/// <summary>
/// The input/session adapter calls Begin after resetting a real run and Observe just after Sim.Step.
/// Neither the simulation nor the lab owns file I/O. Repeated observations of a terminal run return
/// the same snapshot. Explicitly retry a failed write without allocating another run ID.
/// </summary>
internal sealed class InkRunJournal
{
    private static readonly (ActionSlot Slot, string Id)[] PrototypeSlots =
    [
        (ActionSlot.Light, "light"), (ActionSlot.Heavy, "heavy"),
        (ActionSlot.Dash, "dash"), (ActionSlot.Flying, "flying")
    ];
    private static readonly SwordSchool[] Schools = [SwordSchool.ReturnEdge, SwordSchool.Thunder, SwordSchool.Lantern];
    private static readonly (HitSource Source, string Id)[] Formations =
    [
        (HitSource.Net, "net"), (HitSource.Garden, "garden"), (HitSource.Fault, "fault")
    ];
    private readonly InkMetaStore _store;
    private readonly Func<CombatSimulation, InkRunBuildEvidence> _captureBuild;
    private CombatSimulation? _interactive;
    private Guid _runId;
    private int? _seed;
    private string? _starter;

    public InkRunResult? Result { get; private set; }
    public InkMetaWrite? LastCommit { get; private set; }
    public InkMetaProfile Profile { get; private set; }
    public InkMetaReadState ReadState { get; private set; }

    public InkRunJournal(string profileDirectory, Func<CombatSimulation, InkRunBuildEvidence>? captureBuild = null)
    {
        _store = new InkMetaStore(profileDirectory);
        _captureBuild = captureBuild ?? CapturePrototypeBuild;
        var loaded = _store.Load();
        Profile = loaded.Profile;
        ReadState = loaded.State;
    }

    public void Begin(CombatSimulation game, int? seed = null, SwordSchool? starter = null,
        InkRunOrigin origin = InkRunOrigin.Interactive)
    {
        _interactive = origin == InkRunOrigin.Interactive && !game.Lab && !game.World.GameOver &&
            !game.World.Victory ? game : null;
        _runId = _interactive == null ? Guid.Empty : Guid.NewGuid();
        _seed = seed;
        _starter = starter is SwordSchool chosen ? SchoolId(chosen) : null;
        Result = null;
        LastCommit = null;
    }

    /// <summary>For an opening selection shown after Begin but before the first live simulation step.</summary>
    public void SetStartingSchool(SwordSchool school)
    {
        if (_interactive is { } game && Result == null && game.World.ElapsedTime == 0)
            _starter = SchoolId(school);
    }

    public InkRunResult? Observe(CombatSimulation game)
    {
        if (!ReferenceEquals(game, _interactive) || game.Lab) return null;
        if (Result != null) return Result;
        var world = game.World;
        if (!world.GameOver && !world.Victory) return null;

        var build = _captureBuild(game);
        var combos = new List<InkRunCombination>(Formations.Length);
        var meter = game.Meter;
        foreach (var (source, key) in Formations)
        {
            int i = (int)source;
            // Seeing a forecast or even casting into empty air doesn't discover a combination.
            // Attempts are kept in the run recap, separately from unlocked codex evidence.
            if (meter.Casts[i] != 0 || meter.Damage[i] > 0)
                combos.Add(new(key, meter.Casts[i], meter.Kills[i], meter.Damage[i], meter.SingleCastPeaks[i]));
        }
        Result = new(_runId, InkRunOrigin.Interactive, DateTimeOffset.UtcNow, world.Victory && !world.GameOver,
            _seed, _starter, world.ElapsedTime, world.Hero.Level, world.KillCount, meter.Total, meter.Taken,
            Freeze(build.Build), Freeze(build.Learned), combos.AsReadOnly(), Freeze(build.PendingEvolutions));
        RetryCommit();
        return Result;
    }

    public InkMetaWrite? RetryCommit()
    {
        if (Result == null || LastCommit?.State is InkMetaWriteState.Saved or InkMetaWriteState.Duplicate)
            return LastCommit;

        var write = _store.TryRecord(Result);
        LastCommit = write;
        if (write.State is InkMetaWriteState.Saved or InkMetaWriteState.Duplicate)
        {
            Profile = write.Profile;
            ReadState = InkMetaReadState.Ready;
        }
        return write;
    }

    internal bool CanStartNextRun(bool discardPending)
    {
        // The interactive input adapter calls this before stepping and observing the
        // frame. Do not discard a fight or race a terminal frame that isn't published yet.
        if (Result == null) return false;
        if (discardPending || LastCommit?.State is not InkMetaWriteState.Unavailable) return true;
        return RetryCommit()?.State is not InkMetaWriteState.Unavailable;
    }

    private static InkRunBuildEvidence CapturePrototypeBuild(CombatSimulation game)
    {
        var equipped = new List<InkRunCard>();
        var learned = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (slot, id) in PrototypeSlots)
        {
            foreach (var school in game.World.Manual.GetAll(slot))
                equipped.Add(new(id, SchoolId(school), 1));
            foreach (var school in Schools)
                if (game.Learned(slot, school)) learned.Add(SchoolId(school));
        }
        // The pinned prototype has no evolution state: an empty report is more truthful than imagined candidates.
        return new(equipped.AsReadOnly(), Freeze(learned.OrderBy(x => x, StringComparer.Ordinal)), []);
    }

    private static IReadOnlyList<T> Freeze<T>(IEnumerable<T> values) => Array.AsReadOnly(values.ToArray());

    private static string SchoolId(SwordSchool school) => school switch
    {
        SwordSchool.ReturnEdge => "return-edge",
        SwordSchool.Thunder => "thunder",
        SwordSchool.Lantern => "lantern",
        _ => throw new ArgumentOutOfRangeException(nameof(school))
    };

    public static string CardLabel(string id) => id switch
    {
        "return-edge" => SwordManual.SchoolName(SwordSchool.ReturnEdge),
        "thunder" => SwordManual.SchoolName(SwordSchool.Thunder),
        "lantern" => SwordManual.SchoolName(SwordSchool.Lantern),
        _ => id // the M3 UI can look up other IDs in its own catalog
    };

    public static string SlotLabel(string id) => id switch
    {
        "light" => "普攻", "heavy" => "重击", "dash" => "闪避", "flying" => "飞剑", "ultimate" => "绝技",
        _ => id
    };

    public static string CombinationLabel(string id) => id switch
    {
        "net" => Formation.Name(Technique.Net),
        "garden" => Formation.Name(Technique.Garden),
        "fault" => Formation.Name(Technique.Fault),
        _ => id
    };
}
