using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LingguanInk;

public sealed partial class CombatSimulation
{
    private const int Temper = 12, Reach = 13, Recovery = 14, Quickened = 15, Cleave = 16;
    private const int ShardCache = 90, FieldTonic = 91, SwordIntent = 92;
    private static readonly string[] GrowthPerkNames =
    [
        "淬锋：伤害 +18%", "展弧：范围 +12%", "养元：上限 +15，回 40 血",
        "惊鸿：重击/闪避/飞剑冷却 -15%，伤害 -8%", "碎月：范围 +24%，移速 -8%"
    ];
    private readonly Queue<int> _growthLevels = new();
    private readonly int[] _growthRanks = new int[5];
    private InkDraft? _draft;
    public bool GrowthActive => _draft != null;
    public bool NeedsStarter { get; private set; }
    public int GrowthPending => _growthLevels.Count;
    public int GrowthShards { get; private set; }
    internal bool CanBanishGrowth(int id) => id is >= 0 and < ShardCache && _draft is { ExclusionsRemaining: > 0 };
    internal InkDraftOffer? GrowthOffer =>
        _draft != null && World.ManualOpen && _growthLevels.TryPeek(out int level)
            ? _draft.Open(GrowthCatalog(), level) : null;

    public void BeginGrowthRun(int seed)
    {
        Reset();
        if (Lab) return;
        _draft = new(seed);
        World.Rng = new Random(seed);
        // Reset seeded the first encounter before switching streams. Its layout
        // also follows the run seed, not the legacy replay's fixed seed.
        World.Enemies.Clear();
        World.NextEnemyId = 1;
        Meter.Spawned = 0;
        SpawnRingPack(14, 340f, 520f, includeCharger: false, includeBrute: false);
        NeedsStarter = true;
        World.ManualOpen = true;
    }

    public bool ChooseGrowthStarter(SwordSchool school)
    {
        if (!NeedsStarter || !Enum.IsDefined(school)) return false;
        Array.Clear(_learned);
        for (int i = 0; i < 4; ++i) World.Manual.ClearSlot((ActionSlot)i);
        World.Manual.SetSingle(ActionSlot.Light, school);
        _learned[(int)ActionSlot.Light, (int)school] = true;
        NeedsStarter = false;
        World.ManualOpen = false;
        ClearCombatInput();
        World.EmitAudio("chime");
        return true;
    }

    private void ResetGrowth()
    {
        _draft = null;
        _growthLevels.Clear();
        Array.Clear(_growthRanks);
        GrowthShards = 0;
        NeedsStarter = false;
    }

    private void QueueGrowth(int level)
    {
        _growthLevels.Enqueue(level);
        World.ManualOpen = true;
        World.EmitAudio("levelup");
    }

    private IEnumerable<InkReward> GrowthCatalog()
    {
        for (int slot = 0; slot < 4; ++slot)
        for (int school = 0; school < 3; ++school)
        {
            if (_learned[slot, school]) continue;
            var theme = (SwordSchool)school;
            int priority = World.Manual.Has(ActionSlot.Light, theme) ? 4 : 0;
            if (World.Manual.Has(ActionSlot.Flying, theme)) priority += 2;
            if ((ActionSlot)slot == ActionSlot.Flying && World.Manual.GetAll(ActionSlot.Flying).Count == 1)
                priority += 4; // a missing side of an existing formation
            yield return new(slot * 3 + school, priority);
        }
        if (_growthRanks[0] < 3) yield return new(Temper, 1);
        if (_growthRanks[1] < 3 && World.Hero.RangeMult < 1.6f) yield return new(Reach, 1);
        if (_growthRanks[2] < 3) yield return new(Recovery, World.Hero.Hp * 2f < World.Hero.MaxHp ? 4 : 0);
        if (_growthRanks[3] == 0) yield return new(Quickened, 0, true);
        if (_growthRanks[4] == 0 && World.Hero.RangeMult < 1.6f) yield return new(Cleave, 0, true);
        // Only backfill gaps; finite cards and ordinary perks always get drawn first.
        yield return new(ShardCache, 0, Reserve: true);
        yield return new(FieldTonic, 0, Reserve: true);
        yield return new(SwordIntent, 0, Reserve: true);
    }

    internal static string GrowthLabel(int id)
    {
        if (id == ShardCache) return "拾砂：取得 3 灵砂";
        if (id == FieldTonic) return "回春：恢复 30 气血，另得 2 灵砂";
        if (id == SwordIntent) return "蓄意：恢复 45 剑意，另得 2 灵砂";
        if (id >= Temper && id <= Cleave) return GrowthPerkNames[id - Temper];
        var slot = (ActionSlot)(id / 3);
        var school = (SwordSchool)(id % 3);
        return SwordManual.SlotName(slot) + " · " + SwordManual.SchoolName(school) + "\n" + SwordManual.EffectHint(slot, school);
    }

    internal bool RefreshGrowth() => GrowthOffer is { Refreshed:false } && _growthLevels.TryPeek(out int level)
        && _draft!.Refresh(GrowthCatalog(), level) != null;

    internal bool BanishGrowth(int id) => GrowthOffer?.Rows.Contains(id) == true && _growthLevels.TryPeek(out int level)
        && _draft!.Banish(GrowthCatalog(), level, id);

    internal bool AcceptGrowth(int id)
    {
        if (GrowthOffer?.Rows.Contains(id) != true || !GrowthCatalog().Any(x => x.Id == id)) return false;
        var h = World.Hero;
        if (id >= ShardCache)
        {
            GrowthShards += id == ShardCache ? 3 : 2;
            if (id == FieldTonic) h.Hp = Math.Min(h.MaxHp, h.Hp + 30);
            if (id == SwordIntent) h.Intent = Math.Min(h.MaxIntent, h.Intent + 45);
        }
        else if (id < Temper)
        {
            var slot = (ActionSlot)(id / 3);
            var school = (SwordSchool)(id % 3);
            _learned[(int)slot, (int)school] = true;
            World.Manual.AddSchool(slot, school);
        }
        else
        {
            _growthRanks[id - Temper]++;
            switch (id)
            {
                case Temper: h.DamageMult += .18f; break;
                case Reach: h.RangeMult = Mathf.Min(1.6f, h.RangeMult + .12f); break;
                case Recovery: h.MaxHp += 15; h.Hp = Mathf.Min(h.MaxHp, h.Hp + 40); break;
                case Quickened: h.CooldownMult *= .85f; h.DamageMult *= .92f; break;
                case Cleave: h.RangeMult += .24f; h.MoveSpeedMult *= .92f; break;
            }
        }
        ResolveGrowth();
        return true;
    }

    internal bool SkipGrowth()
    {
        if (GrowthOffer == null) return false;
        GrowthShards++;
        ResolveGrowth();
        return true;
    }

    private void ResolveGrowth()
    {
        _draft!.Close(_growthLevels.Dequeue());
        World.EmitAudio("chime");
        // Leave the manual open to give the player a chance to rearrange.
    }
}
