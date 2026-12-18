using Godot;

namespace LingguanInk;

// Preview only. Equipment changes go through the same path as a mouse click.
internal sealed class InkBookKeyboard
{
    internal ActionSlot? Target { get; private set; }
    internal void Cancel() => Target = null;
    internal static bool Editable(CombatSimulation s) => !s.Lab && s.World.ManualOpen
        && s.World.Manual.CardsActive && !s.NeedsStarter && s.GrowthPending==0
        && !s.World.GameOver && !s.World.Victory;

    internal bool Handle(CombatSimulation sim, InputEventKey key, ref int selected)
    {
        if (!key.Pressed || key.CtrlPressed || key.AltPressed || key.MetaPressed) return false;
        var code = key.Keycode;
        if (code is Key.Tab or Key.Escape)
        {
            if (!key.Echo) Cancel();
            return false;
        }
        if (!Editable(sim)) { Cancel(); return false; }
        if (code is not (Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter or Key.KpEnter or Key.Backspace)
            || (key.ShiftPressed && code is not (Key.Left or Key.Right))) return false;
        if (key.Echo) return true;

        var b = sim.World.Manual;
        if (!InkCards.IsCard(selected) || b.RankOf(selected)==0)
        {
            Cancel();
            for (int i=0; i<InkCards.CardCount; i++)
                if (b.RankOf(i)>0) { selected=i; break; }
            return true; // Never apply a key for a stale card to its replacement.
        }
        switch (code)
        {
            case Key.Up:
            case Key.Down:
                int step = code==Key.Up ? -1 : 1;
                for (int i=1; i<=InkCards.CardCount; i++)
                {
                    int next=(selected + i*step + InkCards.CardCount)%InkCards.CardCount;
                    if (b.RankOf(next)==0) continue;
                    selected=next;
                    break;
                }
                Cancel();
                break;
            case Key.Left:
            case Key.Right:
                int direction=code==Key.Left ? -1 : 1;
                if (key.ShiftPressed)
                {
                    if (b.EquippedSlot(selected) is ActionSlot page)
                    {
                        var cards=b.EquippedCards(page);
                        for (int i=0; i<cards.Count; i++)
                            if (cards[i]==selected)
                            {
                                int dest=i+direction;
                                if ((uint)dest<cards.Count) sim.MoveInkCard(selected,page,dest);
                                break;
                            }
                    }
                    Cancel();
                }
                else
                {
                    var old=Target ?? b.EquippedSlot(selected);
                    int origin=old is ActionSlot slot ? (int)slot : direction>0 ? -1 : InkCards.SlotCount;
                    Target=(ActionSlot)((origin+direction+InkCards.SlotCount)%InkCards.SlotCount);
                }
                break;
            case Key.Enter:
            case Key.KpEnter:
                if (Target is ActionSlot target && sim.MoveInkCard(selected,target)) Cancel();
                break;
            case Key.Backspace:
                sim.MoveInkCard(selected,null);
                Cancel();
                break;
        }
        return true;
    }
}
