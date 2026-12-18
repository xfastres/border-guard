using System;
using System.Linq;

namespace LingguanInk;

internal static class InkMetaContent
{
    // Existing verse, new use at the opening. Its normal in-run reward and all baseline
    // opening styles stay eligible even without a profile. No permanent damage/HP grant.
    public const int VoltCard = 5;
    public const string VoltName = "伏雷剑式";
    public const string VoltHint = "以伏雷代替引雷：第一刀命中，就在近敌脚下种雷印。";
    public const string UnlockHint = "至少通关一局，并让九霄雷剑实打到敌人。两条记录可来自不同的局。";

    public static bool VoltUnlocked(InkMetaProfile? profile) =>
        profile is { Wins: > 0 } && profile.CombinationsSeen.Contains("net", StringComparer.Ordinal);

    public static bool VoltJustUnlocked(InkMetaWrite? write, InkRunResult result) =>
        write is { State: InkMetaWriteState.Saved } && VoltUnlocked(write.Profile) &&
        ((result.Won && write.Profile.Wins == 1) || write.NewCombinations.Contains("net", StringComparer.Ordinal));
}

public sealed partial class CombatSimulation
{
    private InkDraft? _metaUnlockDraft;

    /// <summary>Snapshot the previously saved access at the very start of this growth run.</summary>
    internal void ApplyInkMetaUnlocks(InkMetaProfile? profile) =>
        _metaUnlockDraft = !Lab && NeedsStarter && InkMetaContent.VoltUnlocked(profile) ? _draft : null;

    internal bool CanChooseMetaStarter => !Lab && NeedsStarter &&
        !World.GameOver && !World.Victory && _metaUnlockDraft != null && ReferenceEquals(_metaUnlockDraft, _draft);

    internal bool ChooseMetaStarter()
    {
        if (!CanChooseMetaStarter) return false;
        World.Manual.BeginVoltStyle();
        FinishInkStarter(SwordSchool.Thunder);
        return true;
    }

    // Same input/clock transition as the default choices. No other action receives an equipped card.
    private void FinishInkStarter(SwordSchool school)
    {
        Array.Clear(_learned);
        _learned[(int)ActionSlot.Light, (int)school] = true;
        NeedsStarter = false;
        GrowthStarter = school;
        World.ManualOpen = false;
        ClearCombatInput();
        World.EmitAudio("chime");
    }
}

public sealed partial class SwordManual
{
    internal void BeginVoltStyle()
    {
        EndCards();
        CardsActive = true;
        RefreshSockets();
        if (!Acquire(InkMetaContent.VoltCard))
            throw new InvalidOperationException("Volt style could not equip the starting verse");
        if (EquippedSlot(InkMetaContent.VoltCard) != ActionSlot.Light &&
            !MoveCard(InkMetaContent.VoltCard, ActionSlot.Light))
            throw new InvalidOperationException("Volt style could not place the starting verse in Light");
    }
}
