using System;
using System.Collections.Generic;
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
    SwordStyle? StartStyle = null);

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

    // Layer 1 (Triggers: transform how you press buttons) + Layer 2 (Engines: mutate style mechanics)
    public static readonly UpgradeOption[] RegularCards =
    [
        // --- TRIGGERS ---
        new("finisher_burst", "破空三段", "收招",
            "第三剑范围更大、更重。",
            new Color(1f, .86f, .44f), CardTier.Trigger, [BuildTag.Finisher, BuildTag.Cleave]),
        new("graze_riposte", "瞬影擦弹", "闪避",
            "闪避擦过攻击时反击，并缩短冷却。",
            new Color(.46f, .96f, .90f), CardTier.Trigger, [BuildTag.Graze, BuildTag.Sword]),
        new("detonate_chain", "万法归墟", "右键",
            "右键引爆得越多，炸得越狠。",
            new Color(1f, .62f, .32f), CardTier.Trigger, [BuildTag.Detonate, BuildTag.Fire]),
        new("execute_bloom", "斩妖破阵", "击杀",
            "斩杀灯鬼、牛将或破绽中的敌人，会炸开剑环。",
            new Color(1f, .42f, .40f), CardTier.Trigger, [BuildTag.Execute, BuildTag.Cleave]),
        new("skill_e_vortex", "聚煞剑涡", "E",
            "放 E 时把附近的妖怪聚到一处。",
            new Color(.74f, .86f, 1f), CardTier.Trigger, [BuildTag.Detonate, BuildTag.Finisher]),

        // --- ENGINES (no longer blocked for same-school mains!) ---
        new("style_ascend", "本命破境", "本命剑",
            "本命剑升一阶，招式变大变多。",
            new Color(1f, .88f, .46f), CardTier.Engine, [BuildTag.Finisher]),
        new("eng_sword_orbit", "青玉伴剑", "剑",
            "收招和闪避时放出折返的飞剑。",
            new Color(.42f, .94f, .84f), CardTier.Engine, [BuildTag.Sword]),
        new("eng_thunder_arc", "紫霄导印", "雷",
            "出剑挂雷印，收招放出连锁闪电。",
            new Color(.76f, .54f, 1f), CardTier.Engine, [BuildTag.Thunder]),
        new("eng_fire_sea", "燎原业火", "火",
            "收招留下火莲，右键可引爆。",
            new Color(1f, .46f, .22f), CardTier.Engine, [BuildTag.Fire, BuildTag.Detonate]),
        new("eng_frost_shatter", "玄冰寒刃", "冰",
            "出剑积寒，冻住的敌人会连锁碎裂。",
            new Color(.48f, .88f, 1f), CardTier.Engine, [BuildTag.Frost]),
        new("eng_cleave_wave", "巨刃开山", "岳",
            "收招劈出远去的剑浪，专破重甲。",
            new Color(1f, .82f, .34f), CardTier.Engine, [BuildTag.Cleave, BuildTag.Execute])
    ];

    // Layer 3 (Keystones: build-defining mutations with explicit trade-offs, dropped by Elites!)
    public static readonly UpgradeOption[] KeystoneCards =
    [
        new("ks_thunder_swords", "基石 · 雷霆万剑", "剑 + 雷",
            "每把飞剑命中都放出闪电。",
            new Color(.64f, .86f, 1f), CardTier.Keystone, [BuildTag.Sword, BuildTag.Thunder],
            Tradeoff: "代价：普通出剑的飞剑减半",
            ResonanceId: "ks_thunder_swords", IsFusion: true),
        new("ks_steam_lotus", "基石 · 焚玉蒸汽", "冰 + 火",
            "冰雕碎裂时引爆所有火莲。",
            new Color(1f, .66f, .46f), CardTier.Keystone, [BuildTag.Frost, BuildTag.Fire],
            Tradeoff: "代价：冰冻时间减半",
            ResonanceId: "ks_steam_lotus", IsFusion: true),
        new("ks_deadly_graze", "基石 · 绝命擦弹", "擦弹",
            "每次擦弹都引下天雷，右键立刻可用。",
            new Color(.48f, .98f, .92f), CardTier.Keystone, [BuildTag.Graze, BuildTag.Thunder, BuildTag.Sword],
            Tradeoff: "代价：气血上限减少四分之一",
            ResonanceId: "ks_deadly_graze", IsFusion: true),
        new("ks_sky_breaker", "基石 · 开山破阵", "岳 + 处决",
            "斩杀强敌时向四方劈出剑浪。",
            new Color(1f, .86f, .40f), CardTier.Keystone, [BuildTag.Cleave, BuildTag.Execute],
            Tradeoff: "代价：走得慢一成",
            ResonanceId: "ks_sky_breaker", IsFusion: true),
        new("ks_absolute_zero", "基石 · 极寒雷域", "冰 + 雷",
            "闪电会冻人，冻住的敌人更怕雷。",
            new Color(.62f, .90f, 1f), CardTier.Keystone, [BuildTag.Frost, BuildTag.Thunder],
            Tradeoff: "代价：右键冷却更长",
            ResonanceId: "ks_absolute_zero", IsFusion: true)
    ];

    public static StyleSpec Spec(SwordStyle s) => Styles[(int)s];
}
