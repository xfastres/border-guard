using System;
using System.IO;
using System.Linq;
using Godot;

namespace LingguanInk;

/// Clears only sandbox profiles and drives actual draft/field/health paths.
internal static class InkMetaVigilChecks
{
    private static void Need(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException("INK META VIGIL " + detail);
    }

    private static InkRunResult Prior(float paid, InkRunOrigin origin = InkRunOrigin.Interactive) =>
        new(Guid.NewGuid(), origin, DateTimeOffset.UnixEpoch.AddDays(100), false, 24, "lantern",
            240f, 8, 41, 6000f, 120f, [], [], [new("garden", 1, 0, paid)], []);

    public static void Run()
    {
        string path = Path.Combine(Path.GetTempPath(), "ink-meta-vigil-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new InkMetaStore(path);
            Need(store.TryRecord(Prior(450, InkRunOrigin.Practice)).State == InkMetaWriteState.NotInteractive &&
                !File.Exists(store.SavePath), "practice unlocked the pool");
            Need(store.TryRecord(Prior(0)).State == InkMetaWriteState.Saved &&
                !InkMetaRewardPool.VigilUnlocked(store.Load().Profile), "unpaid cast unlocked the pool");
            Need(store.TryRecord(Prior(450)).State == InkMetaWriteState.Saved, "paid history fixture failed");
            var profile = new InkMetaStore(path).Load().Profile;
            Need(InkMetaRewardPool.VigilUnlocked(profile), "paid discovery in existing schema didn't unlock pool");
            Need(InkCards.RewardCount == 13 && InkCards.IsSurprise(9) && InkCards.IsSurprise(12),
                "existing catalog changed");

            var noHistory = Start(22, null);
            noHistory.World.Hero.Level = 10;
            noHistory.World.Manual.Acquire(7);
            Need(!noHistory.CanOfferMetaVigil, "empty profile gave a late reward");
            var lowLevel = Start(22, profile);
            lowLevel.World.Manual.Acquire(7);
            Need(!lowLevel.CanOfferMetaVigil, "reward appeared in early draft");
            lowLevel.World.Hero.Level = InkMetaRewardPool.VigilMinLevel;
            Need(lowLevel.CanOfferMetaVigil, "qualified card ownership didn't enter catalog");
            var onlyOne = Start(22, profile);
            onlyOne.World.Hero.Level = 11;
            onlyOne.World.Manual.Acquire(6);
            Need(!onlyOne.CanOfferMetaVigil, "a duplicate rank isn't a second different card");

            CombatSimulation? live = null;
            for (int seed = 0; seed < 320 && live == null; seed++)
            {
                var game = Start(seed, profile);
                game.World.Manual.Acquire(7);
                game.World.Hero.Level = InkMetaRewardPool.VigilMinLevel - 1;
                game.World.Hero.XpToNext = 1f;
                game.World.XpOrbs.Add(new XpOrb { Pos = game.World.Hero.Pos, Value = 1 });
                game.Step(1.0 / 60, default);
                if (game.GrowthOffer?.Rows.Contains(InkMetaRewardPool.VigilReward) == true) live = game;
            }

            Need(live != null, "surprise reward never appeared in real draft");
            var sim = live!;
            var before = sim.GrowthOffer!;
            Need(sim.World.Manual.MoveCard(7, null), "fixture didn't move the card to reserve");
            sim.World.Hero.Hp = 50;
            sim.World.ManualOpen = false;
            sim.Step(1.0 / 60, default);
            sim.World.ManualOpen = true;
            Need(ReferenceEquals(before, sim.GrowthOffer) && sim.CanOfferMetaVigil, "banked offer invalidated after rearranging");
            int queued = sim.GrowthPending;
            float hp = sim.World.Hero.Hp;
            Need(sim.AcceptGrowth(InkMetaRewardPool.VigilReward) && sim.GrowthPending == queued - 1,
                "valid offer couldn't be redeemed and resolved");
            Need(!sim.CanOfferMetaVigil && !sim.AcceptGrowth(InkMetaRewardPool.VigilReward) &&
                sim.World.FireRings.Count == 1 && sim.World.FireRings[0].HealHeroInside &&
                sim.World.FireRings[0].Duration == InkMetaRewardPool.VigilDuration,
                "reward didn't create exactly one bounded field");

            sim.Step(.1, default);
            Need(sim.World.FireRings[0].Age == 0 && sim.World.Hero.Hp == hp, "field progressed during draft pause");
            sim.World.ManualOpen = false;
            sim.World.Enemies.Clear();
            sim.World.Enemies.Add(new EnemyState
            {
                Id = 91881, Kind = EnemyKind.Boss, Pos = sim.World.Hero.Pos + Vector2.Right * 90,
                Hp = 10000, MaxHp = 10000, Radius = 26, AttackCooldown = 999
            });
            for (int i = 0; i < 30; i++) sim.Step(1.0 / 60, default);
            Need(sim.World.Hero.Hp > hp && sim.Meter.Damage[(int)HitSource.Ring] > 0,
                "accepted card didn't actually heal and hit after resume");
            Need(sim.World.Hero.DamageMult == 1 && sim.World.Hero.RangeMult == 1,
                "one-use field wrote stat bonuses");

            sim.BeginGrowthRun(4);
            Need(!sim.CanOfferMetaVigil && sim.World.FireRings.Count == 0,
                "old ring or eligibility leaked across reset");
            sim.ApplyInkMetaRewardAccess(profile);
            Need(sim.ChooseGrowthStarter(SwordSchool.Lantern), "new run could not start after unlock");
            sim.World.Manual.Acquire(7);
            sim.World.Hero.Level = InkMetaRewardPool.VigilMinLevel;
            Need(sim.CanOfferMetaVigil, "persistent unlock was consumed as a permanent one-time flag");
            GD.Print("INK META VIGIL PASS");
        }
        finally
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }
    }

    private static CombatSimulation Start(int seed, InkMetaProfile? profile)
    {
        var game = new CombatSimulation { Assist = false, AutoSlash = false };
        game.BeginGrowthRun(seed);
        game.ApplyInkMetaRewardAccess(profile);
        Need(game.ChooseGrowthStarter(SwordSchool.Lantern), "Lantern starter inaccessible");
        game.World.Enemies.Clear();
        return game;
    }
}
