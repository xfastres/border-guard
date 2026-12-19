using System;
using System.Linq;
using Godot;

namespace LingguanInk;

internal static class InkGrowthRewardChecks
{
    internal static void Run(InkGame game)
    {
        static void Need(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("INK REWARD ACTION " + message);
        }
        var s = game.Sim;
        var hud = game.GetNode<InkHud>("HudLayer");

        static InkDraftOffer Earn(CombatSimulation sim)
        {
            var w = sim.World;
            w.ManualOpen = false;
            w.Enemies.Clear();
            w.XpOrbs.Add(new XpOrb { Pos = w.Hero.Pos, Value = w.Hero.XpToNext });
            sim.Step(1.0 / 60.0, default);
            return sim.GrowthOffer ?? throw new InvalidOperationException("INK REWARD ACTION no earned fixture choice");
        }

        static InkDraftOffer Draft(CombatSimulation sim, int seed, SwordSchool school)
        {
            sim.BeginGrowthRun(seed);
            if (!sim.ChooseGrowthStarter(school))
                throw new InvalidOperationException("INK REWARD ACTION fixture starter");
            return Earn(sim);
        }

        Button Row(int index) => (Button)hud.FindChild($"GrowthChoice{index + 1}", true, false);
        Label Part(int index, string role) => (Label)Row(index).FindChild($"Draft{role}", true, false);
        string Read(int index) => Row(index).AccessibilityName;

        void Tap(Key key)
        {
            foreach (bool down in new[] { true, false })
            {
                using var e = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down };
                Input.ParseInputEvent(e);
                Input.FlushBufferedEvents();
                Need(Input.IsKeyPressed(key) == down, $"Godot did not receive {key}");
                game._Process(0);
            }
        }

        const int seed = 20261217;
        var first = Draft(s, seed, SwordSchool.Lantern);
        var w = s.World;
        var book = w.Manual;
        Need(first.Rows.SequenceEqual([6, 7, 4]), "matched real Lantern level-2 offer drift");
        var freshPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"lingguan-draft-{Guid.NewGuid():N}");
        var journal = new InkRunJournal(freshPath);
        hud.BindJournal(journal);
        try
        {
            hud.Refresh();
            var link = hud.FindChildren("*", "Button", true, false).OfType<Button>()
                .Single(b => b.IsVisibleInTree() && b.Text.StartsWith("江湖录", StringComparison.Ordinal));
            var title = hud.FindChildren("*", "Label", true, false).OfType<Label>()
                .Single(l => l.IsVisibleInTree() && l.Text.StartsWith("境界突破", StringComparison.Ordinal));
            Need(title.GetParent() is HBoxContainer && link.GetParent().GetParent().GetInstanceId() == title.GetParent().GetInstanceId(),
                "journal takes a full separate row ahead of the immediate draft choices");

            var modal = (PanelContainer)title.GetParent().GetParent().GetParent();
            var decisionBorder = (StyleBoxFlat)modal.GetThemeStylebox("panel");
            Need(decisionBorder.BorderWidthTop == 1 && decisionBorder.BorderColor.R < .62f
                && decisionBorder.BorderColor.G > .35f, "reward still uses the legacy danger-red frame");
            var pane = (PanelContainer)hud.FindChild("JournalArchivePanel", true, false);
            var bank = (Button)hud.FindChild("RewardBank", true, false);
            for (int i = 0; i < 3; ++i)
            {
                var action = Part(i, "Action");
                var effect = Part(i, "Effect");
                var name = Part(i, "Name");
                var source = Part(i, "Source");
                Need(Row(i).IsVisibleInTree() && Row(i).Text.Length == 0 && effect.IsVisibleInTree()
                    && action.GetParent().GetIndex() < effect.GetIndex() && effect.GetIndex() < name.GetParent().GetIndex()
                    && effect.GetThemeFontSize("font_size") > name.GetThemeFontSize("font_size")
                    && effect.GetThemeFontSize("font_size") > source.GetThemeFontSize("font_size")
                    && Read(i).Contains(action.Text) && Read(i).Contains(effect.Text),
                    "key/action and effect must lead the actual card, with a full screen-reader name");
            }
            Need(journal.ReadState == InkMetaReadState.New && journal.Profile.Runs == 0, "journal fixture is not a fresh profile");
            link.EmitSignal(Button.SignalName.Pressed);
            Need(pane.Visible && pane.FindChildren("*", "Label", true, false).OfType<Label>()
                    .Any(l => l.Text.Contains("正式对局 0", StringComparison.Ordinal))
                && ReferenceEquals(first, s.GrowthOffer), "could not read a real journal during a pending draft");
            bank.EmitSignal(Button.SignalName.Pressed);
            Need(!w.ManualOpen && !pane.Visible && s.GrowthOffer == null && s.GrowthPending == 1, "archive obstructed the bank action");
            Tap(Key.Tab);
            Need(w.ManualOpen && !pane.Visible && ReferenceEquals(first, s.GrowthOffer), "Tab did not reopen the same banked offer");
            link.EmitSignal(Button.SignalName.Pressed);
            Tap(Key.Tab);
            Need(!w.ManualOpen && !pane.Visible && s.GrowthOffer == null && s.GrowthPending == 1, "Tab did not close a pending archive");
            Tap(Key.Tab);
            link.EmitSignal(Button.SignalName.Pressed);
            Tap(Key.Escape);
            Need(!w.ManualOpen && !pane.Visible && s.GrowthOffer == null && s.GrowthPending == 1, "Esc did not close a pending archive");
            Tap(Key.Tab);
            Tap(Key.Key2);
            Need(w.ManualOpen && s.GrowthPending == 0 && book.RankOf(7) == 1
                && book.EquippedSlot(7) == ActionSlot.Flying && book.RankOf(4) == 0,
                "real keyboard choice did not award only the selected card");
            var bookBorder = (StyleBoxFlat)modal.GetThemeStylebox("panel");
            Need(bookBorder.BorderWidthTop == 2 && bookBorder.BorderColor.IsEqualApprox(new Color(.88f, .25f, .28f, .88f)),
                "draft border leaked into the ordinary sword manual");
            GD.Print("INK REWARD LAYOUT PASS actual card order, fresh profile archive, real 2/Tab/Esc, bank and ownership");
        }
        finally { hud.BindJournal(null!); }
        first = Draft(s, seed, SwordSchool.Lantern);
        w = s.World;
        book = w.Manual;
        hud.Refresh();
        Need(Read(0).Contains("1→2") && Read(0).Contains("普攻 J")
            && Read(0).Contains("补击") && Read(0).Contains("空格") && Read(0).Contains("K 引爆"), "starter duplicate did not say what rank 2 adds to the existing J");
        Need(Read(1).Contains("飞剑 E") && Read(1).Contains("火莲")
            && Read(2).Contains("飞剑 E") && Read(2).Contains("向邻敌传雷"),
            "two E cards did not show different hit consequences");
        for (int i = 0; i < 3; ++i)
            Need(!Read(i).Contains("解锁") && !Read(i).Contains("仅手动") && !Read(i).Contains("自动"),
                "reward invented a key unlock or changed the auto setting");
        for (int i = 0; i < 4; ++i) hud.Refresh();
        w.ManualOpen = false; hud.Refresh();
        w.ManualOpen = true; hud.Refresh();
        Need(ReferenceEquals(first, s.GrowthOffer) && book.RankOf(6) == 1
            && book.RankOf(7) == 0 && book.RankOf(4) == 0 && book.EquippedCardCount == 1,
            "reading or banking the preview modified the offer, rank or loadout");

        var control = new CombatSimulation();
        Need(Draft(control, seed, SwordSchool.Lantern).Rows.SequenceEqual(first.Rows), "no-HUD twin offer");
        Row(2).EmitSignal(Button.SignalName.Pressed);
        Need(control.AcceptGrowth(4) && book.RankOf(4) == 1
            && book.EquippedSlot(4) == ActionSlot.Flying && s.Next == Technique.Fault
            && s.GrowthPending == 0 && w.ManualOpen, "cross-school pick or resolution changed");
        Need(Earn(s).Rows.SequenceEqual(Earn(control).Rows)
            && s.RefreshGrowth() && control.RefreshGrowth()
            && s.GrowthOffer!.Rows.SequenceEqual(control.GrowthOffer!.Rows),
            "reward rendering advanced a future draw or refresh");

        void FireE(int rowIndex, HitSource expected, HitSource forbidden)
        {
            Need(Draft(s, seed, SwordSchool.Lantern).Rows.SequenceEqual([6, 7, 4]), "paired E seed");
            hud.Refresh();
            Row(rowIndex).EmitSignal(Button.SignalName.Pressed);
            var world = s.World;
            world.ManualOpen = false;
            for (int i = 0; i < InkCards.SlotCount; i++) s.SetAutoSkill((ActionSlot)i, false);
            world.Enemies.Add(new EnemyState { Id = 9001, Hp = 800, MaxHp = 800, Radius = 19,
                Pos = world.Hero.Pos + new Vector2(156, 0) });
            world.Enemies.Add(new EnemyState { Id = 9002, Hp = 800, MaxHp = 800, Radius = 19,
                Pos = world.Hero.Pos + new Vector2(171, 60) });
            for (int frame = 0; frame < 34; ++frame)
                s.Step(1.0 / 60.0, new InputFrame { AimDir = Vector2.Right, FlyingPressed = frame == 0 });
            Need(s.Meter.Casts[(int)HitSource.Flying] == 1
                && s.Meter.Damage[(int)expected] > 0 && s.Meter.Damage[(int)forbidden] == 0,
                "rendered E option and real E damage source disagree");
        }
        FireE(1, HitSource.Lotus, HitSource.Chain);
        FireE(2, HitSource.Chain, HitSource.Lotus);

        // A cached real offer and a full preferred slot can coexist after editing a banked loadout.
        var capped = Draft(s, seed, SwordSchool.Lantern);
        book = s.World.Manual;
        foreach (int id in new[] { 0, 1, 2, 3, 5 })
        {
            Need(book.Acquire(id), "capacity fixture acquisition");
            if (book.EquippedSlot(id) != ActionSlot.Flying)
                Need(s.MoveInkCard(id, ActionSlot.Flying), "capacity fixture move");
        }
        Need(book.Acquire(3) && book.Acquire(3) && !book.IsEvolved(3)
            && book.EquippedCards(ActionSlot.Flying).Count == 5 && ReferenceEquals(capped, s.GrowthOffer),
            "capacity fixture invalidated cached offer");
        hud.Refresh();
        Need(Read(2).Contains("已满") && Read(2).Contains("先收入剑谱") && !Read(2).Contains("命中")
            && !Read(2).Contains("不生效"),
            "full page must not promise immediate socketing or deny an owned-partner evolution");
        Row(2).EmitSignal(Button.SignalName.Pressed);
        Need(book.RankOf(4) == 1 && book.EquippedSlot(4) == null && book.IsEvolved(3)
            && book.EquippedCards(ActionSlot.Flying).SequenceEqual([0, 1, 2, 3, 5]),
            "full page replaced an equipped card or failed the ownership-based evolution");

        Need(Draft(s, seed, SwordSchool.Lantern).Rows[0] == 6, "duplicate fixture");
        Need(s.MoveInkCard(6, ActionSlot.Heavy), "reslot fixture");
        hud.Refresh();
        Need(Read(0).Contains("重击 K") && !Read(0).Contains("普攻 J"), "duplicate ignored its current slot");
        Need(s.MoveInkCard(6, null), "reserve fixture");
        hud.Refresh();
        Need(Read(0).Contains("未装入") && Read(0).Contains("装入前")
            && !Read(0).Contains("飞剑 E"), "uninstalled duplicate claimed an active consequence");
        Row(0).EmitSignal(Button.SignalName.Pressed);
        Need(s.World.Manual.RankOf(6) == 2 && s.World.Manual.EquippedSlot(6) == null, "reserve upgrade armed itself");

        Need(Draft(s, 20261218, SwordSchool.ReturnEdge).Rows.SequenceEqual([0, 101, 103]), "numeric fixture");
        hud.Refresh();
        Need(Read(0).Contains("K 后横移"), "recall upgrade did not explain movement");
        Need(Part(1, "Name").Text == "展弧" && Part(1, "Effect").Text == "范围 +12%"
            && Part(2, "Name").Text == "惊鸿" && Part(2, "Effect").Text == "重击/闪避/飞剑冷却 -15%，伤害 -8%",
            "numeric reward or its trade-off was paraphrased");
        Need(Draft(s, seed, SwordSchool.ReturnEdge).Rows.SequenceEqual([0, 7, 5]), "dash fixture");
        hud.Refresh();
        Need(Read(2).Contains("闪避 空格") && Read(2).Contains("沿途") && Read(2).Contains("雷印"),
            "dash card failed to preview where the new action places its mines");
        GD.Print("INK REWARD ACTION PASS real buttons, earned offer, duplicate, same-E real casts, reserve/full, numeric, seed parity");
    }
}
