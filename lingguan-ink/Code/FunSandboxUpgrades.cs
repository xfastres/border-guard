using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

internal sealed partial class FunSandboxSim
{
    private static readonly FunUpgradeCard[] PowerCards =
    [
        new("extra_swords", "万剑倍增", "破格强化 · 全流派通用",
            "每次出招额外飙出成群折返青玉飞剑（万剑形态直接迈向 36 剑洪流！）",
            new Color(.42f, .92f, .84f)),
        new("chain_bolt", "暴走电链", "破格强化 · 满屏连电",
            "所有攻击命中都有概率爆出疯狂跳动的紫金闪电链，怪越密越炸裂！",
            new Color(.76f, .55f, 1f)),
        new("inferno_trail", "燎原火种", "破格强化 · 右键核爆",
            "攻击在命中点炸开叠加燃烧的火海，且右键可直接把全屏火海一键核爆！",
            new Color(1f, .46f, .22f)),
        new("frost_shatter", "寒霜碎玉", "破格强化 · 多米诺冰爆",
            "所有攻击冻结妖群为冰雕，冰雕被斩碎时引发全屏连锁碎冰大爆炸！",
            new Color(.48f, .86f, 1f)),
        new("giant_blade", "巨刃开山", "破格强化 · 半屏大剑气",
            "所有斩击与爆炸范围暴涨 +36%，每次普攻额外斩出一道巨大金色月牙波！",
            new Color(1f, .82f, .34f)),
        new("frenzy", "血月狂斩", "破格强化 · 极致攻速暴击",
            "攻速 +34%、暴击率 +22%，刀刀金红暴击火花伴随清脆顿帧！",
            new Color(1f, .36f, .34f)),
        new("nova_rmb", "剑气纵横", "破格强化 · 右键大狂欢",
            "右键清屏技冷却缩减 32%，释放时额外向四周爆出 4 道穿透大月牙！",
            new Color(.96f, .76f, .42f)),
        new("magnet", "吸魂狂潮", "破格强化 · 全屏续航",
            "灵珠吸取范围翻倍、移速大涨，立刻回复 45% 气血并震飞周身妖群！",
            new Color(.52f, .96f, .64f)),
    ];

    internal void SwitchStyle(FunStyle next, bool announce = true)
    {
        Style = next;
        RmbCd = 0f;
        ECd = 0f;
        // Immediate tactile feedback burst on style swap!
        Rings.Add(new FunRingVfx { Pos = HeroPos, StartR = 18f, MaxR = 210f, Duration = .34f, Width = 10f, Color = StyleInfo.Primary, Filled = true });
        HitCircle(HeroPos, 190f, 36f + Level * 4f, StyleInfo.Glow, 320f, false);
        Flash(StyleInfo.Primary, .18f);
        PlaySfx?.Invoke("array");
        if (announce) ShowBanner($"切换形态：{StyleInfo.Name}", StyleInfo.Glow, 1.6f);
    }

    internal void OpenUpgradeChoices()
    {
        UpgradeOpen = true;
        CurrentChoices.Clear();
        PlaySfx?.Invoke("levelup");

        // Always offer 1 other core style morph + 2 wild power-up cards so player sees instant build variety!
        var otherStyles = new List<FunStyle>();
        for (int i = 0; i < Styles.Length; i++)
            if ((FunStyle)i != Style) otherStyles.Add((FunStyle)i);
        var chosenStyle = otherStyles[Rng.Next(otherStyles.Count)];
        var info = Styles[(int)chosenStyle];
        CurrentChoices.Add(new FunUpgradeCard(
            $"style_{(int)chosenStyle}",
            $"换形 · {info.Name}",
            "主形态立刻切换 · 原有破格特效全保留",
            $"左键：{info.LmbDesc}\n右键：{info.RmbDesc}",
            info.Primary,
            chosenStyle));

        var pool = new List<FunUpgradeCard>(PowerCards);
        while (CurrentChoices.Count < 3 && pool.Count > 0)
        {
            int idx = Rng.Next(pool.Count);
            CurrentChoices.Add(pool[idx]);
            pool.RemoveAt(idx);
        }
    }

    internal void PickUpgrade(int index)
    {
        if (!UpgradeOpen || index < 0 || index >= CurrentChoices.Count) return;
        var card = CurrentChoices[index];
        UpgradeOpen = false;
        CurrentChoices.Clear();
        PickedHistory.Add(card.Title);

        if (card.SwitchTo is { } nextStyle)
        {
            SwitchStyle(nextStyle, announce: false);
            ShowBanner($"已换形：{card.Title} · 立刻开割！", card.Accent, 1.8f);
        }
        else
        {
            switch (card.Id)
            {
                case "extra_swords": ExtraSwordsLevel++; break;
                case "chain_bolt": ChainBoltLevel++; break;
                case "inferno_trail": InfernoTrailLevel++; break;
                case "frost_shatter": FrostShatterLevel++; break;
                case "giant_blade": GiantBladeLevel++; break;
                case "frenzy": FrenzyLevel++; break;
                case "nova_rmb": NovaRmbLevel++; break;
                case "magnet":
                    MagnetLevel++;
                    HeroHp = MathF.Min(HeroMaxHp, HeroHp + HeroMaxHp * .45f);
                    break;
            }
            ShowBanner($"习得「{card.Title}」· 立刻生效！", card.Accent, 1.7f);
        }

        // Instant gratifying shockwave on return to battle — clears breathing room & proves card works!
        InvulnTimer = MathF.Max(InvulnTimer, .75f);
        RmbCd = 0f;
        Rings.Add(new FunRingVfx { Pos = HeroPos, StartR = 20f, MaxR = 280f, Duration = .38f, Width = 12f, Color = card.Accent, Filled = true });
        HitCircle(HeroPos, 260f, 62f + Level * 6f, card.Accent, 420f, true);
        AddJuice(.035f, 9f);
        Flash(card.Accent, .20f);
        PlaySfx?.Invoke("levelup");
    }

    internal static string RunSmokeChecks()
    {
        var sim = new FunSandboxSim();
        int totalKills = 0;
        for (int s = 0; s < Styles.Length; s++)
        {
            sim.Reset((FunStyle)s);
            sim.AutoAttack = true;
            for (int tick = 0; tick < 60 * 12; tick++)
            {
                if (sim.UpgradeOpen) sim.PickUpgrade(1); // pick power-up to verify instant stacking
                Vector2 move = Vector2.FromAngle(tick * .03f);
                bool rmb = tick % 150 == 90;
                bool e = tick % 240 == 120;
                bool q = sim.Intent >= 100f;
                bool dash = tick % 180 == 60;
                sim.Step(1f / 60f, move, Vector2.Right, true, rmb, dash, e, q);
            }
            if (sim.Kills < 8)
                throw new InvalidOperationException($"FunSandbox style {(FunStyle)s} only got {sim.Kills} kills in 12s");
            totalKills += sim.Kills;
        }
        return $"FUN SANDBOX SMOKE PASS totalKills={totalKills} all5StylesVerified=true";
    }
}
