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
        Need(b.Acquire(0) && b.Acquire(2), "ordinary ownership and slots");
        hud.Refresh();
        Tap(Key.Backspace);
        Need(b.EquippedSlot(0) == ActionSlot.Light, "off-menu event changed equipment");
        w.ManualOpen = true;
        hud.Refresh();
        Tap(Key.Down);
        Tap(Key.Backspace);
        Need(b.EquippedSlot(2) == null && b.EquippedSlot(0) == ActionSlot.Light, "arrow focus did not skip unlearned cards");
        Need(s.MoveInkCard(2, ActionSlot.Heavy), "manual setup for reorder");
        Tap(Key.Up);
        Tap(Key.Right);
        Tap(Key.Right, echo: true);
        Tap(Key.Enter, echo: true);
        Need(b.EquippedSlot(0) == ActionSlot.Light, "repeated key committed");
        Tap(Key.Tab); Tap(Key.Enter);
        Need(b.EquippedSlot(0) == ActionSlot.Light, "Tab preview survived");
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
    }
}
