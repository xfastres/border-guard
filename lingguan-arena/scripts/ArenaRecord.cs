using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using FileAccess = Godot.FileAccess;

namespace LingguanInk.NodeGame;

/// <summary>What survives between runs: unlocked swords, difficulty tiers, discoveries and how often the player chose to go again.</summary>
public sealed class ArenaRecord
{
    public const int MaxTier = 5;
    private const string SavePath = "user://arena_record.json";

    /// <summary>Swords in the order they become available. The first two are open from the start.</summary>
    public static readonly SwordStyle[] UnlockOrder =
        [SwordStyle.Cleaver, SwordStyle.Torrent, SwordStyle.Thunder, SwordStyle.Inferno, SwordStyle.Frost];

    public static readonly string[] TierRules =
    [
        "寻常妖潮",
        "妖潮更密",
        "牛将成对冲锋",
        "魔将双至",
        "妖怪出手更快",
        "受到的伤害更重"
    ];

    public int Runs { get; set; }
    public int Wins { get; set; }
    /// <summary>Times the player started another run straight from a result screen.</summary>
    public int Again { get; set; }
    public int TierUnlocked { get; set; }
    /// <summary>Lowest boss health share reached in a lost run, 1 when the boss was never met.</summary>
    public float BestBossLeft { get; set; } = 1f;
    public float BestSurvival { get; set; }
    public bool Fullscreen { get; set; }
    public Dictionary<int, float> BestWinTime { get; set; } = new();
    public HashSet<string> Insights { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore] public bool Persist { get; private set; }

    public int UnlockedStyles => Math.Min(UnlockOrder.Length, 2 + Runs);
    public bool Has(SwordStyle s) => Array.IndexOf(UnlockOrder, s) < UnlockedStyles;

    public static ArenaRecord Load()
    {
        ArenaRecord? rec = null;
        if (FileAccess.FileExists(SavePath))
        {
            string text = FileAccess.GetFileAsString(SavePath);
            try { rec = JsonSerializer.Deserialize<ArenaRecord>(text); }
            catch (JsonException e)
            {
                // Keep the unreadable file so nothing the player earned is silently overwritten.
                GD.PushWarning($"Arena record unreadable, starting fresh: {e.Message}");
                using var backup = FileAccess.Open(SavePath + ".broken", FileAccess.ModeFlags.Write);
                backup?.StoreString(text);
            }
        }
        rec ??= new ArenaRecord();
        rec.TierUnlocked = Math.Clamp(rec.TierUnlocked, 0, MaxTier);
        rec.Persist = true;
        return rec;
    }

    /// <summary>Everything open, nothing written. For automated runs.</summary>
    public static ArenaRecord Scratch() => new() { Runs = UnlockOrder.Length, TierUnlocked = MaxTier };

    /// <summary>A genuinely new player profile, also in memory only. CI must cover this path.</summary>
    public static ArenaRecord Fresh() => new();

    public void Save()
    {
        if (!Persist) return;
        using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
        if (f == null) { GD.PushWarning($"Arena record not saved: {FileAccess.GetOpenError()}"); return; }
        f.StoreString(JsonSerializer.Serialize(this));
    }
}

public readonly record struct Insight(string Id, string Name, string Rumor, string Truth, string[] Needs);

public static class InsightBook
{
    /// <summary>Interactions the game never explains up front. Rumours hint; doing it writes the page.</summary>
    public static readonly Insight[] All =
    [
        new("ram", "借刀杀人", "牛将冲起来，可不认得自己人。", "引牛将冲过妖群，沿途小妖会被撞死。", []),
        new("lantern", "引灯入阵", "灯鬼只认火，不认主。", "灯鬼自爆同样会炸死身边的妖怪。", []),
        new("reflect", "还符", "第三剑若碰上符，符会记起来时的路。", "收招那一剑能把飞符劈回去。", []),
        new("pierce", "一线天", "站成一线的敌人，只值一剑。", "一剑同时斩中八个以上，剑意大涨。", []),
        new("fire_sword", "剑过火海", "剑穿过火，会带走一些。", "飞剑飞越火莲后，命中处留下新火。", ["eng_sword_orbit", "eng_fire_sea"]),
        new("frost_step", "霜影", "擦身而过的寒意，比刀更快。", "擦弹时冻住身边的敌人。", ["graze_riposte", "eng_frost_shatter"]),
        new("collapse", "归墟塌缩", "先聚，再碎。", "放完 E 的两息内按右键，剑涡会塌缩爆开。", ["skill_e_vortex", "detonate_chain"]),
        new("thunder_end", "惊雷收招", "雷印在等最后一剑。", "收招斩中带雷印的敌人，会引下天雷。", ["finisher_burst", "eng_thunder_arc"]),
        new("ghost_fire", "鬼火归我", "灯灭了，火还在。", "斩杀灯鬼，它的火会替你烧一阵。", ["execute_bloom", "eng_fire_sea"]),
        new("ice_blade", "碎玉飞刃", "冰碎的时候，每一片都是剑。", "冰雕碎裂时飞出剑刃。", ["eng_cleave_wave", "eng_frost_shatter"]),
        new("sword_heart", "剑心通明", "人躲开时，剑还记得你在哪。", "擦弹时，在外的飞剑全部回身穿敌。", ["eng_sword_orbit", "graze_riposte"]),
        new("echo", "余音", "剑停了，声音没有。", "本命剑二阶后，收招会再响一次。", ["finisher_burst", "style_ascend"]),
    ];

    public static Insight Get(string id) => All.First(i => i.Id == id);
}