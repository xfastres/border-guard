using System;
using System.Linq;

namespace LingguanInk;

internal static class InkMetaRewardPool
{
    // A growth-draft addition, not an existing sword-card ID or a permanent stat.
    public const int VigilReward = 105, VigilMinLevel = 7;
    public const float VigilDuration = 3.2f;
    public const string VigilName = "引渡火灯";
    public const string VigilLabel = "引渡火灯：复战后，原地灯阵灼敌，留在阵中回血（3.2秒，每局一次）";

    public static bool VigilUnlocked(InkMetaProfile? profile) =>
        profile != null && profile.CombinationsSeen.Contains("garden", StringComparer.Ordinal);

    public static string VigilArchiveLabel(InkMetaProfile profile) => VigilUnlocked(profile)
        ? "惊喜池已解锁 · 引渡火灯\n境界 7 级起，习得两种不同燃灯诀后有机会参悟。"
        : "惊喜池待解锁 · 引渡火灯\n在正式对局中让焚天剑阵实际伤到敌人，并完成该局。";
}

public sealed partial class CombatSimulation
{
    private InkDraft? _vigilAccessDraft, _vigilUsedDraft;

    internal void ApplyInkMetaRewardAccess(InkMetaProfile? profile) =>
        _vigilAccessDraft = !Lab && NeedsStarter && InkMetaRewardPool.VigilUnlocked(profile) ? _draft : null;

    internal bool CanOfferMetaVigil
    {
        get
        {
            if (Lab || NeedsStarter || World.GameOver || World.Victory ||
                _vigilAccessDraft == null || !ReferenceEquals(_vigilAccessDraft, _draft) ||
                ReferenceEquals(_vigilUsedDraft, _draft) || World.Hero.Level < InkMetaRewardPool.VigilMinLevel)
                return false;

            // Ownership is monotonic during this run. Banking the choice before removing or moving
            // an equipped verse doesn't make the cached offer suddenly impossible to accept.
            int first = InkCards.Starter(SwordSchool.Lantern);
            var book = World.Manual;
            int learned = 0;
            for (int id = first; id < first + 3; ++id)
                if (book.RankOf(id) > 0) learned++;
            return learned >= 2;
        }
    }

    private bool ClaimMetaVigil()
    {
        if (!CanOfferMetaVigil) return false;
        _vigilUsedDraft = _draft;
        var hero = World.Hero;
        World.FireRings.Add(new FireRingState
        {
            Pos = hero.Pos,
            Radius = 148f,
            Duration = InkMetaRewardPool.VigilDuration,
            TickTimer = .10f,
            DamagePerTick = 16f * hero.DamageMult,
            HealHeroInside = true,
            Automatic = false
        });
        return true;
    }
}
