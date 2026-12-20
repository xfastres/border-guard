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
        new(SwordStyle.Torrent, "回锋 · 青玉飞剑", "万剑", "万剑弹幕 · 三段齐射",
            new Color(.55f, .86f, .84f), new Color(.88f, .98f, .96f),
            "三段连斩渐进放剑，第3段收招爆发青玉剑扇；右键万剑回身穿透收割！",
            "万剑回身", "扇影剑雨", "万剑归宗", BuildTag.Sword),
        new(SwordStyle.Thunder, "鸣雷 · 紫霄电链", "鸣雷", "紫电连跳 · 极速控场",
            new Color(.65f, .52f, .92f), new Color(.94f, .88f, 1f),
            "轻快连斩挂雷印，第3段收招必引高跳紫霄电链；右键九霄落雷引爆全场雷印！",
            "九霄雷殛", "雷极脉冲", "紫霄灭世", BuildTag.Thunder),
        new(SwordStyle.Inferno, "燃灯 · 燎原火海", "燃灯", "焦土叠燃 · 全屏核爆",
            new Color(.86f, .44f, .18f), new Color(1f, .86f, .58f),
            "挥斩泼洒焦土火池，第3段收招炸开聚怪红莲；右键焚天核爆引爆全屏火海并回血！",
            "焚天核爆", "聚焰红莲", "业火燎原", BuildTag.Fire),
        new(SwordStyle.Frost, "玄冰 · 冻雕碎玉", "玄冰", "冻结截停 · 多米诺碎冰",
            new Color(.45f, .75f, .88f), new Color(.88f, .97f, 1f),
            "寒霜剑气冻结妖兵（可截停骑妖冲锋与灯鬼自爆），右键碎玉一斩引发全屏连锁冰爆！",
            "碎玉一斩", "霜环封域", "绝对零度", BuildTag.Frost),
        new(SwordStyle.Cleaver, "断岳 · 破甲巨刃", "断岳", "重斩破霸体 · 穿屏月牙",
            new Color(.83f, .69f, .40f), new Color(1f, .94f, .78f),
            "霸体大弧横扫破骑妖冲锋，第3段收招劈出穿屏金色月牙波，右键一剑开天斩碎精英！",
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
        new("finisher_burst", "破空三段 · 收招", "触发器 · 改写第3段",
            "普攻第 3 段收招伤害 ×1.75、范围暴涨并爆出金色破甲震波，豁免触发冷却！",
            new Color(1f, .86f, .44f), CardTier.Trigger, [BuildTag.Finisher, BuildTag.Cleave]),
        new("graze_riposte", "瞬影擦弹 · 反击", "触发器 · 闪避掠弹",
            "闪避擦过敌弹/刀弧/冲锋线时返还 40% 右键与闪避冷却，立刻射出反击剑气与落雷！",
            new Color(.46f, .96f, .90f), CardTier.Trigger, [BuildTag.Graze, BuildTag.Sword]),
        new("detonate_chain", "万法归墟 · 引爆", "触发器 · 强化右键",
            "右键蓄势爆环每引爆 1 个火海/冰雕/雷印/折返剑，威力 +16% 并返还 5 点剑意，右键冷却 -22%！",
            new Color(1f, .62f, .32f), CardTier.Trigger, [BuildTag.Detonate, BuildTag.Fire]),
        new("execute_bloom", "斩妖破阵 · 处决", "触发器 · 击杀扩散",
            "击杀易伤敌、灯鬼或精英时炸开扩散剑环（范围 165px），并获得 1.8 秒极速狂斩！",
            new Color(1f, .42f, .40f), CardTier.Trigger, [BuildTag.Execute, BuildTag.Cleave]),
        new("skill_e_vortex", "聚煞剑涡 · E技异变", "触发器 · 改写E技",
            "施放 E 剑技在落点生成引力剑涡强聚妖兵并统一挂上当前流派印记，E 冷却 -25%！",
            new Color(.74f, .86f, 1f), CardTier.Trigger, [BuildTag.Detonate, BuildTag.Finisher]),

        // --- ENGINES (no longer blocked for same-school mains!) ---
        new("style_ascend", "本命剑诀破境", "核心升阶 · 形态跃迁",
            "当前起手流派直接升阶（最高 4 阶）：飞剑/电链/火海/冰爆/巨刃规模产生肉眼质变！",
            new Color(1f, .88f, .46f), CardTier.Engine, [BuildTag.Finisher]),
        new("eng_sword_orbit", "青玉伴剑 · 飞剑引擎", "核心引擎 · [剑]",
            "普攻第 3 段与闪避额外飙出 6 把折返青玉飞剑，右键可全数召回穿透敌阵！",
            new Color(.42f, .94f, .84f), CardTier.Engine, [BuildTag.Sword]),
        new("eng_thunder_arc", "紫霄导印 · 雷链引擎", "核心引擎 · [雷]",
            "攻击命中挂紫霄雷印；第 3 段收招、暴击或擦弹必触发 6 连跳紫金闪电链！",
            new Color(.76f, .54f, 1f), CardTier.Engine, [BuildTag.Thunder]),
        new("eng_fire_sea", "燎原业火 · 火海引擎", "核心引擎 · [火]",
            "第 3 段收招与 E 技在前方燃起聚怪火海，右键可一键核爆全场火海并回复气血！",
            new Color(1f, .46f, .22f), CardTier.Engine, [BuildTag.Fire, BuildTag.Detonate]),
        new("eng_frost_shatter", "玄冰寒刃 · 碎玉引擎", "核心引擎 · [冰]",
            "攻击与收招叠寒霜冻结（截停铁甲骑妖、暂停灯鬼自爆），击碎冰雕触发连锁碎冰！",
            new Color(.48f, .88f, 1f), CardTier.Engine, [BuildTag.Frost]),
        new("eng_cleave_wave", "巨刃开山 · 破甲引擎", "核心引擎 · [岳]",
            "第 3 段收招与右键劈出穿屏金色月牙波，对易伤与霸体敌人伤害 +60% 且一刀破冲锋！",
            new Color(1f, .82f, .34f), CardTier.Engine, [BuildTag.Cleave, BuildTag.Execute])
    ];

    // Layer 3 (Keystones: build-defining mutations with explicit trade-offs, dropped by Elites!)
    public static readonly UpgradeOption[] KeystoneCards =
    [
        new("ks_thunder_swords", "★ 基石 · 雷霆万剑", "共鸣质变 · [剑 + 雷]",
            "你的每一把青玉飞剑命中均自动触发 4 连跳紫霄电链，剑雨化作雷海！",
            new Color(.64f, .86f, 1f), CardTier.Keystone, [BuildTag.Sword, BuildTag.Thunder],
            Tradeoff: "▲ 代价：普攻单发剑数减半，爆发集中在第3段收招与右键万剑回身",
            ResonanceId: "ks_thunder_swords", IsFusion: true),
        new("ks_steam_lotus", "★ 基石 · 焚玉蒸汽", "共鸣质变 · [冰 + 火]",
            "击碎任意冰雕瞬间引爆周围火海，炸出 2.5 倍毁灭性蒸汽火莲并大额回血！",
            new Color(1f, .66f, .46f), CardTier.Keystone, [BuildTag.Frost, BuildTag.Fire],
            Tradeoff: "▲ 代价：冰冻时长减半，必须快节奏连环碎冰引爆",
            ResonanceId: "ks_steam_lotus", IsFusion: true),
        new("ks_deadly_graze", "★ 基石 · 绝命擦弹", "共鸣质变 · [擦弹 + 雷/剑]",
            "每次闪避擦弹立刻清零右键冷却，并瞬降 3 道九霄天雷 + 射出 6 把追魂飞剑！",
            new Color(.48f, .98f, .92f), CardTier.Keystone, [BuildTag.Graze, BuildTag.Thunder, BuildTag.Sword],
            Tradeoff: "▲ 代价：最大气血 -25%，刀尖起舞以攻代守",
            ResonanceId: "ks_deadly_graze", IsFusion: true),
        new("ks_sky_breaker", "★ 基石 · 开山破阵", "共鸣质变 · [岳 + 处决]",
            "处决精英、灯鬼或易伤骑妖时向四周 4 向斩出贯穿全屏的金色巨月牙！",
            new Color(1f, .86f, .40f), CardTier.Keystone, [BuildTag.Cleave, BuildTag.Execute],
            Tradeoff: "▲ 代价：基础移速 -10%，以 E 技跃斩与闪避转场",
            ResonanceId: "ks_sky_breaker", IsFusion: true),
        new("ks_absolute_zero", "★ 基石 · 极寒雷域", "共鸣质变 · [冰 + 雷]",
            "全部闪电链附带极寒冰封，被冻住的敌人受到雷击伤害直接 ×2.2 并连锁炸碎！",
            new Color(.62f, .90f, 1f), CardTier.Keystone, [BuildTag.Frost, BuildTag.Thunder],
            Tradeoff: "▲ 代价：右键冷却 +25%，主靠电链冰爆连环清屏",
            ResonanceId: "ks_absolute_zero", IsFusion: true)
    ];

    public static StyleSpec Spec(SwordStyle s) => Styles[(int)s];
}
