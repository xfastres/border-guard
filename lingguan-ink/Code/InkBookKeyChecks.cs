using System;
using System.Linq;
using Godot;

namespace LingguanInk;

internal static class InkBookKeyChecks
{
    public static void Run(InkGame game)
    {
        static void Need(bool pass, string reason)
        { if (!pass) throw new InvalidOperationException("INK BOOK KEYS: " + reason); }
        var s = game.Sim;
        var hud = game.GetNode<InkHud>("HudLayer");
        s.BeginGrowthRun(217);
        var w = s.World;
        var b = w.Manual;
        void Tap(Key key, bool shift = false, bool echo = false)
        {
            using var e = new InputEventKey { Keycode = key, Pressed = true, ShiftPressed = shift, Echo = echo };
            hud._Input(e);
        }

        Need(s.ChooseGrowthStarter(SwordSchool.Thunder), "starter");
        CheckLightAlias(game, hud, Need);
        var detail = (Label)hud.FindChild("SwordBookDetail", true, false);
        var formula = (Label)hud.FindChild("SwordBookFormula", true, false);
        w.ManualOpen = true;
        hud.Refresh();
        Need(formula.Text.Contains("剑谱装有两派") && !formula.Text.Contains("飞剑装入两派"),
            "growth book still teaches the old flying-only restriction");
        w.ManualOpen = false;
        Need(InkHud.SlotEffectForBook(3,ActionSlot.Light).Contains("独敌")
            && !InkHud.SlotEffectForBook(4,ActionSlot.Light).Contains("独敌")
            && !InkHud.SlotEffectForBook(5,ActionSlot.Light).Contains("独敌")
            && InkHud.SlotEffectForBook(3,ActionSlot.Flying).Contains("向邻敌传雷")
            && !InkHud.SlotEffectForBook(0,ActionSlot.Ultimate).Contains("落剑区"),
            "tooltip states an effect from a different verse or action");
        Need(b.Acquire(0) && b.Acquire(2) && s.Next==Technique.Net, "school link or ordinary ownership");
        hud.Refresh();
        Tap(Key.Backspace);
        Need(b.EquippedSlot(0) == ActionSlot.Light, "off-menu event changed equipment");
        w.ManualOpen = true;
        hud.Refresh();
        Tap(Key.Up); Tap(Key.Up); // Known starter 引雷 → 留锋 → 折影.
        Need(detail.Text.StartsWith("折影", StringComparison.Ordinal), "could not focus the intended card");
        Tap(Key.Down);
        Tap(Key.Backspace);
        Need(b.EquippedSlot(2) == null && b.EquippedSlot(0) == ActionSlot.Light, "arrow focus did not skip unlearned cards");
        Need(s.MoveInkCard(2, ActionSlot.Heavy), "manual setup for reorder");
        Tap(Key.Up);
        Tap(Key.Right);
        Need(detail.Text.Contains("重击（未确认）") && detail.Text.Contains("槽内：留锋")
            && detail.Text.Contains("重斩分出两道剑气") && b.EquippedSlot(0)==ActionSlot.Light,
            "preview must show the new action and target-slot contents before moving");
        Tap(Key.Right, echo: true);
        Tap(Key.Enter, echo: true);
        Need(b.EquippedSlot(0) == ActionSlot.Light, "repeated key committed");
        Tap(Key.Tab); Tap(Key.Enter);
        Need(b.EquippedSlot(0) == ActionSlot.Light && !detail.Text.Contains("未确认"), "Tab preview survived");
        Tap(Key.Right); Tap(Key.Escape); Tap(Key.Enter);
        Need(b.EquippedSlot(0) == ActionSlot.Light, "Esc preview survived");
        Tap(Key.Right); Tap(Key.Enter);
        Need(b.EquippedCards(ActionSlot.Heavy).SequenceEqual([2, 0]), "Enter did not place at end");
        Tap(Key.Left, shift: true);
        Need(b.EquippedCards(ActionSlot.Heavy).SequenceEqual([0, 2]), "reordering did not use same slot");
        Tap(Key.Backspace);
        Need(b.EquippedSlot(0) == null && b.RankOf(0) == 1, "reserve lost ownership");
        for (int i = 0; i < InkCards.SlotCount; i++)
        {
            Tap(Key.Right); Tap(Key.Enter);
            Need(b.EquippedSlot(0) == (ActionSlot)i, "not every slot is accessible");
        }
        Tap(Key.Right);
        w.ManualOpen = false;
        w.Enemies.Clear();
        w.XpOrbs.Add(new XpOrb { Pos = w.Hero.Pos, Value = w.Hero.XpToNext });
        s.Step(1.0 / 60.0, default);
        var offer = s.GrowthOffer;
        hud.Refresh();
        Tap(Key.Enter); Tap(Key.Backspace); Tap(Key.Key2);
        Need(offer != null && ReferenceEquals(offer, s.GrowthOffer) && b.EquippedSlot(0) == ActionSlot.Ultimate,
            "book mutated a pending reward or equipment");
        Need(s.SkipGrowth(), "fixture could not bank reward");
        hud.Refresh(); Tap(Key.Enter);
        Need(b.EquippedSlot(0) == ActionSlot.Ultimate, "prior preview survived a new draft");
        w.Victory = true; hud.Refresh(); Tap(Key.Backspace);
        Need(b.EquippedSlot(0) == ActionSlot.Ultimate, "book accepted after the result");
        GD.Print("INK BOOK KEYS PASS real HUD InputEventKey five slots/cancel/reorder/uninstall/echo/draft");
        InkGrowthRewardChecks.Run(game);
    }

    private static void CheckLightAlias(InkGame game, InkHud hud, Action<bool, string> need)
    {
        var sim = game.Sim;
        var light = hud.GetChildren().OfType<HBoxContainer>()
            .Single(row => row.GetChildCount() == 5 && row.GetChild(0).GetChildren()
                .OfType<Label>().Any(label => label.Text == "连斩")).GetChild<Control>(0);
        var mode = light.GetChildren().OfType<Label>().First();
        var otherSlots = Enumerable.Range(1, InkCards.SlotCount - 1).Select(i => (ActionSlot)i).ToArray();
        var autoBefore = otherSlots.Select(sim.AutoSkill).ToArray();

        void T(bool pressed, bool echo = false)
        {
            using var e = new InputEventKey { Keycode = Key.T, PhysicalKeycode = Key.T, Pressed = pressed, Echo = echo };
            Input.ParseInputEvent(e);
            Input.FlushBufferedEvents();
            need(Input.IsKeyPressed(Key.T) == pressed, "Godot input did not receive the T edge");
            game._Process(0);
        }

        need(sim.AutoSlash, "normal start should still auto-slash");
        T(true);
        need(!sim.AutoSlash, "T did not turn automatic basic attacks off");
        string off = mode.Text;
        T(true, echo: true);
        need(!sim.AutoSlash, "held T repeated the toggle");
        T(false);
        need(!sim.AutoSlash, "T release toggled light auto mode");
        T(true);
        need(sim.AutoSlash, "second T press did not turn automatic basic attacks on");
        T(false);

        need(autoBefore.SequenceEqual(otherSlots.Select(sim.AutoSkill)), "T changed automatic settings on a different action");
        need(off == "左键/J" && mode.Text == "左键/J · 自动",
            $"light aliases must remain visible in both modes; off='{off}' on='{mode.Text}'");
        float width = mode.GetMinimumSize().X;
        float available = light.CustomMinimumSize.X - 2 * mode.Position.X;
        need(mode.GetThemeFontSize("font_size") == 14 && width <= available,
            $"existing 14px light HUD text overflow: {width:F2}/{available:F2}");
        GD.Print($"INK LIGHT HUD PASS actual T press/hold/release; 14px logical width {width:F2}/{available:F2}; other auto switches unchanged");
    }
}
