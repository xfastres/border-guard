using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LingguanInk.NodeGame;

public enum SwordStyle
{
    Torrent = 0, // 回锋·万剑
    Thunder = 1, // 鸣雷·电链
    Inferno = 2, // 燃灯·火海
    Frost = 3,   // 玄冰·碎玉
    Cleaver = 4  // 断岳·开天
}

public enum EnemyArchetype
{
    BladeSoldier = 0,  // 墨刃步兵：前摇扇形斩（可被打断）
    TalismanMage = 1,  // 符箓妖师：游走三发符弹（可消弹/擦弹）
    IronCharger = 2,   // 铁甲骑妖：红线冲撞 + 撞空易伤僵直
    LanternBomber = 3, // 蚀灵灯鬼：膨胀自爆（先杀炸敌）
    Elite = 4,         // 聚宝魔将：双招式 + 掉落质变基石
    Boss = 5           // 镇关墨王：三招循环 + 半血狂暴
}

public enum CardTier
{
    Trigger = 0,
    Engine = 1,
    Keystone = 2
}

public enum BuildTag
{
    Sword = 0,
    Thunder = 1,
    Fire = 2,
    Frost = 3,
    Cleave = 4,
    Finisher = 5,
    Graze = 6,
    Detonate = 7,
    Execute = 8
}

public readonly record struct StyleSpec(
    SwordStyle Style,
    string Name,
    string ShortName,
    string RoleTag,
    Color Primary,
    Color Glow,
    string StartDesc,
    string RmbName,
    string EName,
    string QName,
    BuildTag PrimaryTag);

public readonly record struct ResonanceRecipe(
    string KeystoneId,
    string Name,
    BuildTag TagA,
    BuildTag TagB);

public readonly record struct UpgradeOption(
    string Id,
    string Title,
    string Badge,
    string Desc,
    Color Accent,
    CardTier Tier = CardTier.Engine,
    BuildTag[]? Tags = null,
    string? Tradeoff = null,
    string? ResonanceId = null,
    string? ResonanceHint = null,
    bool IsFusion = false,
    SwordStyle? StartStyle = null,
    string? IconId = null);

public static class RunCatalog
{
    public static string TagName(BuildTag t) => t switch
    {
        BuildTag.Sword => "剑",
        BuildTag.Thunder => "雷",
        BuildTag.Fire => "火",
        BuildTag.Frost => "冰",
        BuildTag.Cleave => "岳",
        BuildTag.Finisher => "收招",
        BuildTag.Graze => "擦弹",
        BuildTag.Detonate => "引爆",
        BuildTag.Execute => "处决",
        _ => ""
    };

    public static readonly StyleSpec[] Styles =
    [
        new(SwordStyle.Torrent, "回锋 · 青玉飞剑", "万剑", "飞剑",
            new Color(.55f, .86f, .84f), new Color(.88f, .98f, .96f),
            "三把飞剑去而复返，右键一起召回。",
            "万剑回身", "扇影剑雨", "万剑归宗", BuildTag.Sword),
        new(SwordStyle.Thunder, "鸣雷 · 紫霄电链", "鸣雷", "连锁",
            new Color(.65f, .52f, .92f), new Color(.94f, .88f, 1f),
            "斩中挂雷印，右键落雷引爆。",
            "九霄雷殛", "雷极脉冲", "紫霄灭世", BuildTag.Thunder),
        new(SwordStyle.Inferno, "燃灯 · 燎原火莲", "燃灯", "布火",
            new Color(.86f, .44f, .18f), new Color(1f, .86f, .58f),
            "边走边留火，右键引爆回血。",
            "焚天核爆", "聚焰红莲", "业火燎原", BuildTag.Fire),
        new(SwordStyle.Frost, "玄冰 · 碎玉", "玄冰", "控场",
            new Color(.45f, .75f, .88f), new Color(.88f, .97f, 1f),
            "冻住再敲碎，碎冰会连锁。",
            "碎玉一斩", "霜环封域", "绝对零度", BuildTag.Frost),
        new(SwordStyle.Cleaver, "断岳 · 巨刃", "断岳", "重斩",
            new Color(.83f, .69f, .40f), new Color(1f, .94f, .78f),
            "一剑一大片，能打断牛将冲锋。",
            "一剑开天", "震岳跃斩", "开天辟地", BuildTag.Cleave)
    ];

    public static string CardIconPath(string id) => id switch
    {
        "finisher_burst" or "graze_riposte" or "detonate_chain" or "execute_bloom" or "skill_e_vortex"
        or "style_ascend" or "eng_sword_orbit" or "eng_thunder_arc" or "eng_fire_sea" or "eng_frost_shatter" or "eng_cleave_wave"
        or "ks_thunder_swords" or "ks_steam_lotus" or "ks_deadly_graze" or "ks_sky_breaker" or "ks_absolute_zero"
            => $"res://assets/ui/icons/card_{id}.png",
        _ => "res://assets/ui/icon_fusion.png"
    };

    public static readonly ResonanceRecipe[] Recipes =
    [
        new("ks_thunder_swords", "雷霆万剑", BuildTag.Sword, BuildTag.Thunder),
        new("ks_steam_lotus", "焚玉蒸汽", BuildTag.Frost, BuildTag.Fire),
        new("ks_deadly_graze", "绝命擦弹", BuildTag.Graze, BuildTag.Thunder),
        new("ks_sky_breaker", "开山破阵", BuildTag.Cleave, BuildTag.Execute),
        new("ks_absolute_zero", "极寒雷域", BuildTag.Frost, BuildTag.Thunder)
    ];

    /// <summary>All 16 migrated Arena Jues modeled on the Sword Manual schema (Stage 1 skeleton).</summary>
    public static readonly JueSpec[] AllJues =
    [
        // --- BASE FORM UPGRADE (free, occupies 0 grids) ---
        new("style_ascend", "本命破境", JueKind.BaseForm, ActionSlot.Primary, false,
            SwordSign.None, SwordSign.None, SwordSign.None, SwordSign.None,
            MaxRank: SwordManual.MaxBaseFormRank, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "初式破境", "本命初式升一阶，招式变大变多，不占剑谱格。",
            new Color(1f, .88f, .46f), CardTier.Engine, [BuildTag.Finisher]),

        // --- VARIANT JUES (migrated Triggers, installable into any of the 5 slots) ---
        new("finisher_burst", "破空三段", JueKind.Variant, ActionSlot.Primary, true,
            SwordSign.Break, SwordSign.None, SwordSign.None, SwordSign.None,
            MaxRank: 3, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "变诀 · 破", "所装槽收招时震出破空剑环，并提升攻速与暴击。",
            new Color(1f, .86f, .44f), CardTier.Trigger, [BuildTag.Finisher, BuildTag.Cleave],
            Rank3Hint: "Ⅲ阶：冲击环额外震退并再炸一道余波"),
        new("detonate_chain", "万法归墟", JueKind.Variant, ActionSlot.Response, true,
            SwordSign.None, SwordSign.All, SwordSign.None, SwordSign.None,
            MaxRank: 3, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "变诀 · 引全", "所装槽冷却缩短，结算时引动场上火莲与飞剑，引得越多炸得越狠。",
            new Color(1f, .62f, .32f), CardTier.Trigger, [BuildTag.Detonate, BuildTag.Fire],
            Rank3Hint: "Ⅲ阶：引爆额外回复剑意并缩短本槽冷却"),
        new("graze_riposte", "瞬影擦弹", JueKind.Variant, ActionSlot.Dash, true,
            SwordSign.Sword | SwordSign.Thunder, SwordSign.None, SwordSign.None, SwordSign.None,
            MaxRank: 3, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "变诀 · 剑/雷", "装于身法：擦弹齐射飞剑并落雷、缩冷却；装于他槽：发动时反射飞剑。",
            new Color(.46f, .96f, .90f), CardTier.Trigger, [BuildTag.Graze, BuildTag.Sword],
            Rank3Hint: "Ⅲ阶：反击齐射附带额外天雷"),
        new("skill_e_vortex", "聚煞剑涡", JueKind.Variant, ActionSlot.SkillE, true,
            SwordSign.None, SwordSign.None, SwordSign.None, SwordSign.None,
            MaxRank: 3, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "变诀 · 聚", "所装槽冷却缩短，落点卷起剑涡聚怪并开启归墟塌缩窗。",
            new Color(.74f, .86f, 1f), CardTier.Trigger, [BuildTag.Detonate, BuildTag.Finisher],
            Rank3Hint: "Ⅲ阶：剑涡范围扩大并延长精英破绽"),
        new("execute_bloom", "斩妖破阵", JueKind.Variant, ActionSlot.Ultimate, true,
            SwordSign.None, SwordSign.Break, SwordSign.None, SwordSign.None,
            MaxRank: 3, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "变诀 · 引破", "斩杀强敌或破绽怪炸开剑环并得疾风；所装槽冲击破绽目标额外爆环。",
            new Color(1f, .42f, .40f), CardTier.Trigger, [BuildTag.Execute, BuildTag.Cleave],
            Rank3Hint: "Ⅲ阶：爆环回复剑意并延长疾风"),

        // --- VARIANT JUES (migrated Engines, installable into any of the 5 slots) ---
        new("eng_sword_orbit", "青玉伴剑", JueKind.Variant, ActionSlot.Primary, true,
            SwordSign.Sword, SwordSign.None, SwordSign.None, SwordSign.None,
            MaxRank: 3, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "变诀 · 生剑", "所装槽出手时放出折返飞剑（装于应对则兼召回旧剑）。",
            new Color(.42f, .94f, .84f), CardTier.Engine, [BuildTag.Sword],
            Rank3Hint: "Ⅲ阶：额外加发回程强化飞剑"),
        new("eng_thunder_arc", "紫霄导印", JueKind.Variant, ActionSlot.Primary, true,
            SwordSign.Thunder, SwordSign.Thunder, SwordSign.None, SwordSign.None,
            MaxRank: 3, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "变诀 · 生雷", "所装槽命中挂雷印并放连锁闪电，装于应对时直接引雷印落雷。",
            new Color(.76f, .54f, 1f), CardTier.Engine, [BuildTag.Thunder],
            Rank3Hint: "Ⅲ阶：电链多跳 3 次并必挂雷印"),
        new("eng_fire_sea", "燎原业火", JueKind.Variant, ActionSlot.Response, true,
            SwordSign.Fire, SwordSign.Fire, SwordSign.None, SwordSign.None,
            MaxRank: 3, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "变诀 · 生火", "所装槽按招式形状留下火莲（装于应对则引爆场上火莲并补莲）。",
            new Color(1f, .46f, .22f), CardTier.Engine, [BuildTag.Fire, BuildTag.Detonate],
            Rank3Hint: "Ⅲ阶：火莲自带牵引且范围扩大"),
        new("eng_frost_shatter", "玄冰寒刃", JueKind.Variant, ActionSlot.Dash, true,
            SwordSign.Frost, SwordSign.Frost, SwordSign.None, SwordSign.None,
            MaxRank: 3, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "变诀 · 生霜", "所装槽按招式形状积寒冻敌，冻住的目标会连锁碎裂。",
            new Color(.48f, .88f, 1f), CardTier.Engine, [BuildTag.Frost],
            Rank3Hint: "Ⅲ阶：碎冰溅射范围更大并扩散寒意"),
        new("eng_cleave_wave", "巨刃开山", JueKind.Variant, ActionSlot.Primary, true,
            SwordSign.Break, SwordSign.Break, SwordSign.None, SwordSign.None,
            MaxRank: 3, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "变诀 · 生破", "所装槽劈出远去剑浪，专破重甲与破绽目标，并增大招式范围。",
            new Color(1f, .82f, .34f), CardTier.Engine, [BuildTag.Cleave, BuildTag.Execute],
            Rank3Hint: "Ⅲ阶：剑浪双发并重创破绽目标"),

        // --- KEYSTONES (Elite drops, global rules with explicit trade-offs) ---
        new("ks_thunder_swords", "基石 · 雷霆万剑", JueKind.Keystone, ActionSlot.Primary, false,
            SwordSign.Sword | SwordSign.Thunder, SwordSign.None, SwordSign.Sword, SwordSign.Thunder,
            MaxRank: 1, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "剑 + 雷", "每把飞剑命中都放出闪电。",
            new Color(.64f, .86f, 1f), CardTier.Keystone, [BuildTag.Sword, BuildTag.Thunder],
            Tradeoff: "代价：普通出剑的飞剑减半", ResonanceId: "ks_thunder_swords"),
        new("ks_steam_lotus", "基石 · 焚玉蒸汽", JueKind.Keystone, ActionSlot.Response, false,
            SwordSign.Fire | SwordSign.Frost, SwordSign.Frost | SwordSign.Fire, SwordSign.Frost, SwordSign.Fire,
            MaxRank: 1, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "冰 + 火", "冰雕碎裂时引爆所有火莲。",
            new Color(1f, .66f, .46f), CardTier.Keystone, [BuildTag.Frost, BuildTag.Fire],
            Tradeoff: "代价：冰冻时间减半", ResonanceId: "ks_steam_lotus"),
        new("ks_deadly_graze", "基石 · 绝命擦弹", JueKind.Keystone, ActionSlot.Dash, false,
            SwordSign.Sword | SwordSign.Thunder, SwordSign.None, SwordSign.None, SwordSign.None,
            MaxRank: 1, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "擦弹", "每次擦弹都引下天雷，右键立刻可用。",
            new Color(.48f, .98f, .92f), CardTier.Keystone, [BuildTag.Graze, BuildTag.Thunder, BuildTag.Sword],
            Tradeoff: "代价：气血上限减少四分之一", ResonanceId: "ks_deadly_graze"),
        new("ks_sky_breaker", "基石 · 开山破阵", JueKind.Keystone, ActionSlot.Primary, false,
            SwordSign.Break, SwordSign.Break, SwordSign.None, SwordSign.None,
            MaxRank: 1, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "岳 + 处决", "斩杀强敌时向四方劈出剑浪。",
            new Color(1f, .86f, .40f), CardTier.Keystone, [BuildTag.Cleave, BuildTag.Execute],
            Tradeoff: "代价：走得慢一成", ResonanceId: "ks_sky_breaker"),
        new("ks_absolute_zero", "基石 · 极寒雷域", JueKind.Keystone, ActionSlot.SkillE, false,
            SwordSign.Frost | SwordSign.Thunder, SwordSign.Frost, SwordSign.Thunder, SwordSign.Frost,
            MaxRank: 1, BuildFamily.SignChain, OrderRule.Any, CycleRole.None,
            "冰 + 雷", "闪电会冻人，冻住的敌人更怕雷。",
            new Color(.62f, .90f, 1f), CardTier.Keystone, [BuildTag.Frost, BuildTag.Thunder],
            Tradeoff: "代价：右键冷却更长", ResonanceId: "ks_absolute_zero")
    ];

    private static readonly Dictionary<string, JueSpec> JueById = AllJues.ToDictionary(j => j.Id, StringComparer.Ordinal);

    public static JueSpec Jue(string id) => JueById[id];
    public static bool TryGetJue(string id, out JueSpec spec) => JueById.TryGetValue(id, out spec);

    public static UpgradeOption ToOption(JueSpec j) => new(
        j.Id, j.Name, j.Badge, j.Desc, j.Accent, j.LegacyTier, j.Tags,
        Tradeoff: j.Tradeoff, ResonanceId: j.ResonanceId, IsFusion: j.Kind == JueKind.Keystone);

    public static readonly UpgradeOption[] RegularCards =
        AllJues.Where(j => j.Kind is JueKind.BaseForm or JueKind.Variant).Select(ToOption).ToArray();

    public static readonly UpgradeOption[] KeystoneCards =
        AllJues.Where(j => j.Kind == JueKind.Keystone).Select(ToOption).ToArray();

    public static string StyleAscendDesc(SwordStyle style) => style switch
    {
        SwordStyle.Torrent => "左键和右键一次射出更多飞剑，飞得更远。",
        SwordStyle.Thunder => "闪电链多跳几次，右键天雷范围更大、更痛。",
        SwordStyle.Inferno => "火莲更大、留得更多，引爆伤害提高。",
        SwordStyle.Frost => "更快冻住妖怪，碎冰范围更大。",
        SwordStyle.Cleaver => "斩击范围更大，普通出剑也会劈出远距剑气。",
        _ => "本命剑招式变大、变强。"
    };

    /// <summary>Plain-language concrete effect of pressing the key this Variant is installed on.</summary>
    public static string SlotEffectPreview(string jueId, ActionSlot slot)
    {
        string key = SwordManual.SlotKeyName(slot);
        return (jueId, slot) switch
        {
            ("finisher_burst", ActionSlot.Primary) => "左键第三剑范围更大，并炸出一圈剑气；攻速和暴击提高。",
            ("finisher_burst", ActionSlot.Dash) => "按空格闪避落地时炸出一圈剑气；攻速和暴击提高。",
            ("finisher_burst", _) => $"按{key}时在落点炸出一圈剑气；攻速和暴击提高。",

            ("detonate_chain", ActionSlot.Response) => "右键冷却缩短；按右键引爆火莲、召回飞剑，引得越多炸得越狠。",
            ("detonate_chain", ActionSlot.Primary) => "左键第三剑自动引爆火莲并召回飞剑，引得越多炸得越狠。",
            ("detonate_chain", _) => $"{key}冷却缩短；按{key}时引爆火莲并召回飞剑。",

            ("graze_riposte", ActionSlot.Dash) => "空格擦过敌方攻击时：反击飞剑并落雷，缩短右键与闪避冷却。",
            ("graze_riposte", ActionSlot.Primary) => "左键第三剑顺势向前齐射反击飞剑。",
            ("graze_riposte", _) => $"按{key}时额外齐射反击飞剑，并缩短{key}冷却。",

            ("skill_e_vortex", ActionSlot.SkillE) => "E 冷却缩短；放 E 把附近小怪吸到一处（紧接着按右键会大爆）。",
            ("skill_e_vortex", ActionSlot.Primary) => "左键第三剑在身前把附近小怪吸到一处。",
            ("skill_e_vortex", ActionSlot.Dash) => "按空格闪避落地时，把附近小怪吸到落点。",
            ("skill_e_vortex", _) => $"{key}冷却缩短；按{key}把附近小怪吸到一处。",

            ("execute_bloom", ActionSlot.Ultimate) => "斩杀强敌或破绽怪会炸开红环并加速；放 Q 额外炸出一圈斩妖环。",
            ("execute_bloom", _) => $"斩杀强敌或破绽怪炸开红环并加速；按{key}打中破绽怪额外炸环。",

            ("eng_sword_orbit", ActionSlot.Primary) => "左键第三剑额外射出折返飞剑，去回两段穿敌。",
            ("eng_sword_orbit", ActionSlot.Response) => "按右键召回全部在外飞剑，并补射一轮折返飞剑。",
            ("eng_sword_orbit", ActionSlot.Dash) => "按空格闪避时向身后射出折返飞剑，边躲边打。",
            ("eng_sword_orbit", ActionSlot.SkillE) => "按 E 时朝落点扇射一群折返飞剑。",
            ("eng_sword_orbit", ActionSlot.Ultimate) => "按 Q 时向四周爆射一圈折返飞剑。",

            ("eng_thunder_arc", ActionSlot.Primary) => "左键砍中几率放连锁闪电，第三剑必放一道闪电链。",
            ("eng_thunder_arc", ActionSlot.Response) => "按右键令带雷印的敌人落雷，并补放连锁闪电。",
            ("eng_thunder_arc", ActionSlot.Dash) => "按空格闪避时向近敌放出一道连锁闪电。",
            ("eng_thunder_arc", ActionSlot.SkillE) => "按 E 时在落点挂雷印并放出大连锁闪电。",
            ("eng_thunder_arc", ActionSlot.Ultimate) => "按 Q 时降下多道连锁闪电劈向妖群。",

            ("eng_fire_sea", ActionSlot.Primary) => "左键砍中几率留火，第三剑在身前留一朵吸怪火莲。",
            ("eng_fire_sea", ActionSlot.Response) => "按右键引爆场上所有火莲，并在身前新留一朵火莲。",
            ("eng_fire_sea", ActionSlot.Dash) => "按空格闪避时在起脚处留一朵火莲，边跑边铺火。",
            ("eng_fire_sea", ActionSlot.SkillE) => "按 E 时在落点留一朵大型吸怪火莲。",
            ("eng_fire_sea", ActionSlot.Ultimate) => "按 Q 时在周身铺开四朵火莲阵。",

            ("eng_frost_shatter", ActionSlot.Primary) => "左键砍中积寒，第三剑放寒环冻敌，冻住后再打会连锁碎冰。",
            ("eng_frost_shatter", ActionSlot.Response) => "按右键震碎周围冰雕，并令附近敌人积寒。",
            ("eng_frost_shatter", ActionSlot.Dash) => "按空格闪避时炸开寒环，冻住身旁逼近的妖怪。",
            ("eng_frost_shatter", ActionSlot.SkillE) => "按 E 时在落点炸开大霜环，冻结并连锁碎冰。",
            ("eng_frost_shatter", ActionSlot.Ultimate) => "按 Q 时全屏寒环冻结并连锁碎冰。",

            ("eng_cleave_wave", ActionSlot.Primary) => "左键第三剑劈出远距剑浪，专破重甲；所有招式范围变大。",
            ("eng_cleave_wave", ActionSlot.Response) => "按右键劈出宽幅重剑浪，专破重甲；所有招式范围变大。",
            ("eng_cleave_wave", ActionSlot.Dash) => "按空格闪避时朝瞄准方向劈出剑浪；所有招式范围变大。",
            ("eng_cleave_wave", ActionSlot.SkillE) => "按 E 时在落点劈出双道剑浪；所有招式范围变大。",
            ("eng_cleave_wave", ActionSlot.Ultimate) => "按 Q 时向四方劈出巨幅剑浪；所有招式范围变大。",

            _ => Jue(jueId).Desc
        };
    }

    public static string UpgradeRankDesc(string jueId, int nextRank, string whereKey)
    {
        var spec = Jue(jueId);
        if (nextRank >= spec.MaxRank && !string.IsNullOrEmpty(spec.Rank3Hint))
            return $"升满 Ⅲ 阶（【{whereKey}】）：{spec.Rank3Hint.Replace("Ⅲ阶：", "")}";
        return jueId switch
        {
            "finisher_burst" => $"【{whereKey}】的破空剑环更大更痛，攻速与暴击再提高。",
            "detonate_chain" => $"【{whereKey}】冷却再缩短，每次引爆炸得更狠、涨更多剑意。",
            "graze_riposte" => $"【{whereKey}】反击飞剑变多，冷却缩减更明显。",
            "skill_e_vortex" => $"【{whereKey}】冷却再缩短，吸怪剑涡范围更大。",
            "execute_bloom" => $"斩杀强敌时的红环更大、伤害更高。",
            "eng_sword_orbit" => $"【{whereKey}】一次射出更多折返飞剑。",
            "eng_thunder_arc" => $"【{whereKey}】闪电链再多跳 3 个目标。",
            "eng_fire_sea" => $"【{whereKey}】留下的火莲更大、灼烧更痛。",
            "eng_frost_shatter" => $"【{whereKey}】寒环更大、更快冻住敌人。",
            "eng_cleave_wave" => $"【{whereKey}】剑浪更痛，所有招式范围再扩大。",
            _ => $"【{whereKey}】上的「{spec.Name}」升至 {SwordManual.FormatRank(nextRank)} 阶。"
        };
    }

    public static string SlotActionTitle(StyleSpec spec, ActionSlot slot) => slot switch
    {
        ActionSlot.Primary => "左键 · 连斩",
        ActionSlot.Response => $"右键 · {spec.RmbName}",
        ActionSlot.Dash => "空格 · 闪避",
        ActionSlot.SkillE => $"E · {spec.EName}",
        ActionSlot.Ultimate => $"Q · {spec.QName}",
        _ => SwordManual.SlotKeyName(slot)
    };

    public static StyleSpec Spec(SwordStyle s) => Styles[(int)s];
}
