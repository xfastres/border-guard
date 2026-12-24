using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LingguanInk.NodeGame;

/// <summary>Five action slots aligned with the design charter (L0 自由剑谱) and ZhouTian cycle order.</summary>
public enum ActionSlot
{
    Primary = 0,  // 常攻（左键）
    Response = 1, // 应对（右键）
    Dash = 2,     // 身法（空格）
    SkillE = 3,   // 剑技（E）
    Ultimate = 4  // 爆发（Q）
}

/// <summary>Shared battlefield medium ("剑象") enabling N×M producer/consumer/converter chains.</summary>
[Flags]
public enum SwordSign
{
    None = 0,
    Sword = 1 << 0,   // 剑 · 飞剑
    Thunder = 1 << 1, // 印 · 雷印
    Fire = 1 << 2,    // 火 · 火莲
    Frost = 1 << 3,   // 霜 · 冻结
    Break = 1 << 4,   // 破 · 破绽
    All = Sword | Thunder | Fire | Frost | Break
}

/// <summary>Four charter Jue categories plus Arena elite Keystones.</summary>
public enum JueKind
{
    BaseForm = 0, // 初式：每槽自带、免费、不占格，可升阶
    Form = 1,     // 形诀：指定槽，每槽至多 1 张，占格（阶段 3）
    Variant = 2,  // 变诀：可装入任意槽，按左到右剑序执行
    Mindset = 3,  // 心法：独立心法格，全局转换规则（阶段 2）
    Keystone = 4  // 基石：魔将掉落，改写规则并附带明确代价
}

/// <summary>Reserved slot-order rule for Sword Order ("剑序", Stage 2).</summary>
public enum OrderRule
{
    Any = 0,
    Opener = 1,   // 起手：仅第一格生效
    Finisher = 2  // 收势：仅最后一格生效，需前面均触发
}

/// <summary>Reserved cycle role for ZhouTian ("周天", Stage 2).</summary>
public enum CycleRole
{
    None = 0,
    RelayNext = 1, // 承：下一槽变诀多触发一次
    Reverse = 2    // 逆行：反转周天环方向
}

/// <summary>Reserved Dao Heart ("道心 · 万/一/无", Stage 3) reinterpreting cards.</summary>
public enum DaoHeart
{
    None = 0,
    Myriad = 1, // 万（剑群）
    One = 2,    // 一（本命一剑）
    Void = 3    // 无（以身为剑）
}

/// <summary>Build family taxonomy for progressive unlocks and UI icons.</summary>
public enum BuildFamily
{
    SignChain = 0,
    SwordOrder = 1,
    Cycle = 2,
    Borrow = 3,
    Afterimage = 4,
    Greed = 5,
    Minimal = 6,
    Nurture = 7
}

/// <summary>Three unified events emitted by every action slot.</summary>
public enum SlotEventKind
{
    Cast = 0, // 发动
    Hit = 1,  // 命中
    End = 2   // 结束（常攻为第三剑收招，身法含擦弹与落步）
}

/// <summary>Reserved triple reading for Dao Heart ("万 / 一 / 无", Stage 3).</summary>
public readonly record struct DaoReading(string Myriad, string One, string Void);

/// <summary>Static specification of a Jue (card) in the Sword Manual system.</summary>
public readonly record struct JueSpec(
    string Id,
    string Name,
    JueKind Kind,
    ActionSlot PreferredSlot,
    bool AnySlot,
    SwordSign Produces,
    SwordSign Consumes,
    SwordSign ConvertsFrom,
    SwordSign ConvertsTo,
    int MaxRank,
    BuildFamily Family,
    OrderRule OrderRule,
    CycleRole CycleRole,
    string Badge,
    string Desc,
    Color Accent,
    CardTier LegacyTier,
    BuildTag[] Tags,
    string? Tradeoff = null,
    string? ResonanceId = null,
    string? Rank3Hint = null,
    DaoReading? DaoReadings = null);

/// <summary>Mutable runtime instance of an acquired Jue inside the Sword Manual or Bag.</summary>
public sealed class JueInstance
{
    public string Id { get; }
    public int Rank { get; set; }
    public JueSpec Spec => RunCatalog.Jue(Id);

    public JueInstance(string id, int rank = 1)
    {
        Id = id;
        Rank = Math.Clamp(rank, 1, RunCatalog.Jue(id).MaxRank);
    }
}

/// <summary>One of the 5 action slots in the Sword Manual, holding an optional Form Jue and ordered Variants.</summary>
public sealed class SlotPage
{
    public const int MaxArenaCapacity = 2;

    public ActionSlot Slot { get; }
    public int Capacity { get; internal set; } = 1;
    /// <summary>Reserved for Stage 3 Form Jues ("形诀"). Null means using the starting style's BaseForm ("初式").</summary>
    public string? FormJueId { get; internal set; }
    /// <summary>Ordered left-to-right ("剑序"). Variants execute in this exact order on slot events.</summary>
    public List<JueInstance> Variants { get; } = new(MaxArenaCapacity);

    public int UsedGrids => Variants.Count + (FormJueId != null ? 1 : 0);
    public int FreeGrids => Math.Max(0, Capacity - UsedGrids);
    public bool IsFull => FreeGrids <= 0;

    public SlotPage(ActionSlot slot) => Slot = slot;

    public void Reset()
    {
        Capacity = 1;
        FormJueId = null;
        Variants.Clear();
    }
}

/// <summary>Event payload dispatched through a slot's ordered Variant Jues.</summary>
public readonly record struct SlotEventContext(
    ActionSlot Slot,
    SlotEventKind Event,
    Vector2 Origin,
    Vector2 TargetPos,
    Vector2 Dir,
    float Radius,
    EnemyActor? Target = null,
    bool IsFinisher = false,
    bool IsCrit = false,
    bool IsGraze = false,
    int ConsumedCount = 0,
    int ChainDepth = 0);

/// <summary>
/// Runtime Sword Manual ("剑谱") replacing flat per-card integer counters.
/// Holds BaseForm rank, 5 ordered action slots, Mindsets, Keystones, 1 Bag slot, and reserved Dao/Cycle state.
/// </summary>
public sealed class SwordManual
{
    public const int SlotCount = 5;
    public const int MaxBaseFormRank = 4;
    public const int MaxArenaMindsets = 2;
    public const int MaxChainDepth = 4;

    public SwordStyle StartStyle { get; private set; }
    public int BaseFormRank { get; private set; } = 1;
    public DaoHeart Dao { get; set; } = DaoHeart.None;
    public int MindsetCapacity { get; private set; } = 1;
    public SlotPage[] Slots { get; } = new SlotPage[SlotCount];
    public List<JueInstance> Mindsets { get; } = new(MaxArenaMindsets);
    public List<JueInstance> Keystones { get; } = new(4);
    public JueInstance? Bag { get; private set; }
    /// <summary>Reserved for Stage 2 ZhouTian cycle tracking.</summary>
    public ActionSlot? LastCastSlot { get; set; }
    public float LastCastTime { get; set; } = -10f;

    public SwordManual()
    {
        for (int i = 0; i < SlotCount; i++)
            Slots[i] = new SlotPage((ActionSlot)i);
    }

    public void Reset(SwordStyle style)
    {
        StartStyle = style;
        BaseFormRank = 1;
        Dao = DaoHeart.None;
        MindsetCapacity = 1;
        for (int i = 0; i < SlotCount; i++) Slots[i].Reset();
        Mindsets.Clear();
        Keystones.Clear();
        Bag = null;
        LastCastSlot = null;
        LastCastTime = -10f;
    }

    public SlotPage GetSlot(ActionSlot slot) => Slots[(int)slot];

    public static ActionSlot NextInCycle(ActionSlot slot, bool reversed = false)
        => (ActionSlot)(((int)slot + (reversed ? SlotCount - 1 : 1)) % SlotCount);

    public bool UpgradeBaseForm()
    {
        if (BaseFormRank >= MaxBaseFormRank) return false;
        BaseFormRank++;
        return true;
    }

    public bool CanExpandSlot(ActionSlot slot) => Slots[(int)slot].Capacity < SlotPage.MaxArenaCapacity;

    public bool ExpandSlot(ActionSlot slot)
    {
        var page = Slots[(int)slot];
        if (page.Capacity >= SlotPage.MaxArenaCapacity) return false;
        page.Capacity++;
        return true;
    }

    public int TotalFreeVariantGrids()
    {
        int sum = 0;
        for (int i = 0; i < SlotCount; i++) sum += Slots[i].FreeGrids;
        return sum;
    }

    public int TotalCapacity()
    {
        int sum = 0;
        for (int i = 0; i < SlotCount; i++) sum += Slots[i].Capacity;
        return sum;
    }

    public bool HasKeystone(string id)
    {
        for (int i = 0; i < Keystones.Count; i++)
            if (Keystones[i].Id == id) return true;
        return false;
    }

    public bool EquipKeystone(string id)
    {
        if (HasKeystone(id)) return false;
        Keystones.Add(new JueInstance(id, 1));
        if (MindsetCapacity < MaxArenaMindsets) MindsetCapacity = MaxArenaMindsets;
        return true;
    }

    public bool TryFindOwned(string id, out ActionSlot? slot, out int index, out bool inBag, out JueInstance? instance)
    {
        for (int s = 0; s < SlotCount; s++)
        {
            var list = Slots[s].Variants;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Id == id)
                {
                    slot = (ActionSlot)s;
                    index = i;
                    inBag = false;
                    instance = list[i];
                    return true;
                }
            }
        }
        if (Bag != null && Bag.Id == id)
        {
            slot = null;
            index = -1;
            inBag = true;
            instance = Bag;
            return true;
        }
        for (int i = 0; i < Mindsets.Count; i++)
        {
            if (Mindsets[i].Id == id)
            {
                slot = null;
                index = i;
                inBag = false;
                instance = Mindsets[i];
                return true;
            }
        }
        slot = null;
        index = -1;
        inBag = false;
        instance = null;
        return false;
    }

    /// <summary>Equipped rank across all 5 active slots + Mindsets (excludes Bag).</summary>
    public int EquippedRank(string id)
    {
        for (int s = 0; s < SlotCount; s++)
        {
            var list = Slots[s].Variants;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Id == id) return list[i].Rank;
        }
        for (int i = 0; i < Mindsets.Count; i++)
            if (Mindsets[i].Id == id) return Mindsets[i].Rank;
        for (int i = 0; i < Keystones.Count; i++)
            if (Keystones[i].Id == id) return Keystones[i].Rank;
        return 0;
    }

    /// <summary>Rank of a Jue specifically inside one action slot (0 if absent).</summary>
    public int SlotRank(ActionSlot slot, string id)
    {
        var list = Slots[(int)slot].Variants;
        for (int i = 0; i < list.Count; i++)
            if (list[i].Id == id) return list[i].Rank;
        return 0;
    }

    /// <summary>Inherent rank floor granted by active Keystones (preserves Stage 1 keystone self-sufficiency).</summary>
    public int KeystoneFloor(string id) => id switch
    {
        "eng_sword_orbit" => HasKeystone("ks_thunder_swords") ? 1 : 0,
        "eng_thunder_arc" => (HasKeystone("ks_thunder_swords") || HasKeystone("ks_absolute_zero")) ? 1 : 0,
        "eng_frost_shatter" => (HasKeystone("ks_steam_lotus") || HasKeystone("ks_absolute_zero")) ? 1 : 0,
        "eng_fire_sea" => HasKeystone("ks_steam_lotus") ? 1 : 0,
        "graze_riposte" => HasKeystone("ks_deadly_graze") ? 1 : 0,
        "execute_bloom" => HasKeystone("ks_sky_breaker") ? 1 : 0,
        _ => 0
    };

    /// <summary>Effective global rank (equipped rank or keystone floor) for passives, infusions, and insights.</summary>
    public int EffectiveRank(string id) => Math.Max(EquippedRank(id), KeystoneFloor(id));

    public bool IsMaxed(string id)
    {
        var spec = RunCatalog.Jue(id);
        if (spec.Kind == JueKind.BaseForm) return BaseFormRank >= MaxBaseFormRank;
        if (spec.Kind == JueKind.Keystone) return HasKeystone(id);
        return TryFindOwned(id, out _, out _, out _, out var inst) && inst != null && inst.Rank >= spec.MaxRank;
    }

    /// <summary>Charter #11 & #14: duplicate Jue upgrades in place (Ⅰ→Ⅱ→Ⅲ) and never stacks duplicates.</summary>
    public bool TryUpgradeOwned(string id, out int newRank, out string location)
    {
        if (TryFindOwned(id, out var slot, out _, out bool inBag, out var inst) && inst != null)
        {
            int max = RunCatalog.Jue(id).MaxRank;
            if (inst.Rank < max)
            {
                inst.Rank++;
                newRank = inst.Rank;
                location = inBag ? "行囊" : slot is { } s ? SlotName(s) : "心法";
                return true;
            }
        }
        newRank = 0;
        location = "";
        return false;
    }

    public bool EquipVariant(string id, ActionSlot slot)
    {
        if (TryFindOwned(id, out _, out _, out _, out _)) return false;
        var page = Slots[(int)slot];
        if (page.IsFull) return false;
        page.Variants.Add(new JueInstance(id, 1));
        return true;
    }

    public JueInstance? ReplaceVariant(string newId, ActionSlot slot, int index, bool moveEvictedToBag)
    {
        if (TryFindOwned(newId, out _, out _, out _, out _)) return null;
        var page = Slots[(int)slot];
        if (index < 0 || index >= page.Variants.Count) return null;
        var evicted = page.Variants[index];
        page.Variants[index] = new JueInstance(newId, 1);
        if (moveEvictedToBag && Bag == null) Bag = evicted;
        return evicted;
    }

    public JueInstance? StoreInBag(string newId)
    {
        if (TryFindOwned(newId, out _, out _, out _, out _)) return null;
        var prev = Bag;
        Bag = new JueInstance(newId, 1);
        return prev;
    }

    /// <summary>Swaps the two Variants in a 2-grid slot (Sword Order rearrangement during Pause).</summary>
    public bool SwapOrderInSlot(ActionSlot slot)
    {
        var list = Slots[(int)slot].Variants;
        if (list.Count < 2) return false;
        (list[0], list[1]) = (list[1], list[0]);
        return true;
    }

    /// <summary>Moves a Variant to another slot, or swaps with the destination slot's last Variant if full.</summary>
    public bool MoveOrSwapBetweenSlots(ActionSlot fromSlot, int fromIndex, ActionSlot toSlot)
    {
        if (fromSlot == toSlot) return SwapOrderInSlot(fromSlot);
        var src = Slots[(int)fromSlot];
        var dst = Slots[(int)toSlot];
        if (fromIndex < 0 || fromIndex >= src.Variants.Count) return false;
        var moving = src.Variants[fromIndex];
        if (!dst.IsFull)
        {
            src.Variants.RemoveAt(fromIndex);
            dst.Variants.Add(moving);
            return true;
        }
        if (dst.Variants.Count == 0) return false; // occupied only by a Form Jue (charter #12 forbids swapping Form in pause)
        int dstIdx = dst.Variants.Count - 1;
        src.Variants[fromIndex] = dst.Variants[dstIdx];
        dst.Variants[dstIdx] = moving;
        return true;
    }

    /// <summary>Moves a Variant from a slot into the Bag (swapping if Bag already holds one).</summary>
    public bool SwapSlotWithBag(ActionSlot slot, int index)
    {
        var page = Slots[(int)slot];
        if (index < 0 || index >= page.Variants.Count) return false;
        var moving = page.Variants[index];
        if (Bag == null)
        {
            page.Variants.RemoveAt(index);
            Bag = moving;
            return true;
        }
        page.Variants[index] = Bag;
        Bag = moving;
        return true;
    }

    /// <summary>Moves the Bag Jue into a slot (or swaps with its last Variant if full).</summary>
    public bool EquipBagToSlot(ActionSlot toSlot)
    {
        if (Bag == null) return false;
        var dst = Slots[(int)toSlot];
        if (!dst.IsFull)
        {
            dst.Variants.Add(Bag);
            Bag = null;
            return true;
        }
        if (dst.Variants.Count == 0) return false;
        int dstIdx = dst.Variants.Count - 1;
        var evicted = dst.Variants[dstIdx];
        dst.Variants[dstIdx] = Bag;
        Bag = evicted;
        return true;
    }

    public ActionSlot RecommendSlot(string jueId)
    {
        var spec = RunCatalog.Jue(jueId);
        if (!Slots[(int)spec.PreferredSlot].IsFull) return spec.PreferredSlot;
        ActionSlot[] fallback = spec.PreferredSlot switch
        {
            ActionSlot.Primary => [ActionSlot.Dash, ActionSlot.Response, ActionSlot.SkillE, ActionSlot.Ultimate],
            ActionSlot.Response => [ActionSlot.SkillE, ActionSlot.Primary, ActionSlot.Dash, ActionSlot.Ultimate],
            ActionSlot.Dash => [ActionSlot.Response, ActionSlot.SkillE, ActionSlot.Primary, ActionSlot.Ultimate],
            ActionSlot.SkillE => [ActionSlot.Response, ActionSlot.Dash, ActionSlot.Primary, ActionSlot.Ultimate],
            _ => [ActionSlot.SkillE, ActionSlot.Response, ActionSlot.Dash, ActionSlot.Primary]
        };
        foreach (var s in fallback)
            if (!Slots[(int)s].IsFull) return s;
        return spec.PreferredSlot;
    }

    public int GetTagCount(BuildTag tag)
    {
        int count = 0;
        var startTag = RunCatalog.Spec(StartStyle).PrimaryTag;
        if (startTag == tag) count += BaseFormRank;
        for (int s = 0; s < SlotCount; s++)
        {
            var list = Slots[s].Variants;
            for (int i = 0; i < list.Count; i++)
            {
                var spec = list[i].Spec;
                if (spec.Tags.Contains(tag)) count += list[i].Rank;
            }
        }
        for (int i = 0; i < Mindsets.Count; i++)
            if (Mindsets[i].Spec.Tags.Contains(tag)) count += Mindsets[i].Rank;
        for (int i = 0; i < Keystones.Count; i++)
            if (Keystones[i].Spec.Tags.Contains(tag)) count += 1;
        return count;
    }

    public SwordSign ActiveProducedSigns()
    {
        SwordSign signs = StylePrimarySign(StartStyle);
        for (int s = 0; s < SlotCount; s++)
            foreach (var v in Slots[s].Variants) signs |= v.Spec.Produces;
        foreach (var m in Mindsets) signs |= m.Spec.Produces | m.Spec.ConvertsTo;
        foreach (var k in Keystones) signs |= k.Spec.Produces | k.Spec.ConvertsTo;
        return signs;
    }

    public SwordSign ActiveConsumedSigns()
    {
        SwordSign signs = SwordSign.None;
        for (int s = 0; s < SlotCount; s++)
            foreach (var v in Slots[s].Variants) signs |= v.Spec.Consumes;
        foreach (var m in Mindsets) signs |= m.Spec.Consumes | m.Spec.ConvertsFrom;
        foreach (var k in Keystones) signs |= k.Spec.Consumes | k.Spec.ConvertsFrom;
        return signs;
    }

    public IEnumerable<JueInstance> AllEquippedJues()
    {
        for (int s = 0; s < SlotCount; s++)
            foreach (var v in Slots[s].Variants) yield return v;
        foreach (var m in Mindsets) yield return m;
        foreach (var k in Keystones) yield return k;
    }

    public string KeystonesSignature()
        => string.Join(",", Keystones.Select(k => k.Id).OrderBy(x => x, StringComparer.Ordinal));

    public string FormatCompactBar()
    {
        var parts = new List<string>(SlotCount + 1);
        for (int s = 0; s < SlotCount; s++)
        {
            var page = Slots[s];
            string inner;
            if (page.Variants.Count == 0)
                inner = page.Capacity > 1 ? "空×2" : "空";
            else
            {
                inner = string.Join("→", page.Variants.Select(v => $"{ShortJueName(v.Id)}{FormatRank(v.Rank)}"));
                if (page.FreeGrids > 0) inner += "+空";
            }
            parts.Add($"{SlotKeyName((ActionSlot)s)}[{inner}]");
        }
        if (Bag != null) parts.Add($"行囊[{ShortJueName(Bag.Id)}{FormatRank(Bag.Rank)}]");
        return "已装：" + string.Join("　", parts);
    }

    public string FormatDetailedSummary()
    {
        var lines = new List<string>(SlotCount + 3);
        var st = RunCatalog.Spec(StartStyle);
        lines.Add($"本命剑：{st.Name} {FormatRank(BaseFormRank)}");
        for (int s = 0; s < SlotCount; s++)
        {
            var page = Slots[s];
            string content = page.Variants.Count == 0
                ? "空"
                : string.Join(" → ", page.Variants.Select(v => $"{v.Spec.Name}{FormatRank(v.Rank)}"));
            lines.Add($"{s + 1} 【{SlotKeyName((ActionSlot)s)}】({page.UsedGrids}/{page.Capacity} 格)：{content}");
        }
        string ks = Keystones.Count == 0 ? "无" : string.Join(" · ", Keystones.Select(k => k.Spec.Name.Replace("基石 · ", "")));
        string bag = Bag == null ? "空" : $"{Bag.Spec.Name}{FormatRank(Bag.Rank)}";
        lines.Add($"基石：{ks}　　行囊：{bag}");
        return string.Join("\n", lines);
    }

    public string FormatResultLine()
    {
        var items = new List<string>();
        if (BaseFormRank > 1) items.Add($"{RunCatalog.Spec(StartStyle).ShortName}{FormatRank(BaseFormRank)}");
        for (int s = 0; s < SlotCount; s++)
            foreach (var v in Slots[s].Variants)
                items.Add($"{SlotKeyName((ActionSlot)s)}·{v.Spec.Name}{FormatRank(v.Rank)}");
        foreach (var k in Keystones)
            items.Add(k.Spec.Name.Replace("基石 · ", ""));
        return items.Count > 0 ? string.Join(" · ", items) : "未领悟剑诀";
    }

    public static SwordSign StylePrimarySign(SwordStyle style) => style switch
    {
        SwordStyle.Torrent => SwordSign.Sword,
        SwordStyle.Thunder => SwordSign.Thunder,
        SwordStyle.Inferno => SwordSign.Fire,
        SwordStyle.Frost => SwordSign.Frost,
        SwordStyle.Cleaver => SwordSign.Break,
        _ => SwordSign.None
    };

    public static string SlotName(ActionSlot slot) => slot switch
    {
        ActionSlot.Primary => "常攻",
        ActionSlot.Response => "应对",
        ActionSlot.Dash => "身法",
        ActionSlot.SkillE => "剑技",
        ActionSlot.Ultimate => "爆发",
        _ => ""
    };

    public static string SlotShortName(ActionSlot slot) => slot switch
    {
        ActionSlot.Primary => "攻",
        ActionSlot.Response => "应",
        ActionSlot.Dash => "身",
        ActionSlot.SkillE => "技",
        ActionSlot.Ultimate => "爆",
        _ => ""
    };

    public static string SlotKeyName(ActionSlot slot) => slot switch
    {
        ActionSlot.Primary => "左键",
        ActionSlot.Response => "右键",
        ActionSlot.Dash => "空格",
        ActionSlot.SkillE => "E",
        ActionSlot.Ultimate => "Q",
        _ => ""
    };

    public static string FormatRank(int rank) => rank switch
    {
        1 => "Ⅰ",
        2 => "Ⅱ",
        3 => "Ⅲ",
        4 => "Ⅳ",
        _ => rank.ToString()
    };

    public static string FormatSigns(SwordSign signs)
    {
        if (signs == SwordSign.None) return "";
        if (signs == SwordSign.All) return "全剑象";
        var list = new List<string>(5);
        if ((signs & SwordSign.Sword) != 0) list.Add("剑");
        if ((signs & SwordSign.Thunder) != 0) list.Add("雷");
        if ((signs & SwordSign.Fire) != 0) list.Add("火");
        if ((signs & SwordSign.Frost) != 0) list.Add("霜");
        if ((signs & SwordSign.Break) != 0) list.Add("破");
        return string.Join("/", list);
    }

    public static string FormatSignRelation(JueSpec spec)
    {
        var parts = new List<string>(3);
        if (spec.Produces != SwordSign.None) parts.Add($"生[{FormatSigns(spec.Produces)}]");
        if (spec.Consumes != SwordSign.None) parts.Add($"引[{FormatSigns(spec.Consumes)}]");
        if (spec.ConvertsFrom != SwordSign.None && spec.ConvertsTo != SwordSign.None)
            parts.Add($"转[{FormatSigns(spec.ConvertsFrom)}→{FormatSigns(spec.ConvertsTo)}]");
        return string.Join(" ", parts);
    }

    private static string ShortJueName(string id)
    {
        string name = RunCatalog.Jue(id).Name;
        return name.Length <= 2 ? name : name[..2];
    }
}
