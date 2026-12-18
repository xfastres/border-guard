using System;
using System.Linq;
using Godot;

namespace LingguanInk;

public partial class InkHud
{
    private VBoxContainer _book = null!, _legacySlots = null!;
    private Label _bookDetail = null!, _bookSlots = null!;
    private readonly Button[] _bookCards = new Button[InkCards.CardCount];
    private readonly Button[] _bookDestinations = new Button[InkCards.SlotCount];
    private Button _bookReserve = null!;
    private int _chosenCard = -1;

    private void BuildCardBook(VBoxContainer parent)
    {
        _book = new VBoxContainer { Visible = false };
        parent.AddChild(_book);
        _bookDetail = MakeLabel("", 15, Colors.White);
        _bookSlots = MakeLabel("", 14, new Color(.76f, .88f, .95f));
        _book.AddChild(_bookSlots);
        for (int school = 0; school < 3; school++)
        {
            var row = Row(_book);
            for (int verse = 0; verse < 3; verse++)
            {
                int id = school * 3 + verse;
                var button = Tool(row, "", () => { _chosenCard = id; Refresh(); });
                button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                _bookCards[id] = button;
            }
        }
        _book.AddChild(_bookDetail);
        var destinations = Row(_book);
        for (int slot = 0; slot < InkCards.SlotCount; slot++)
        {
            ActionSlot target = (ActionSlot)slot;
            _bookDestinations[slot] = Tool(destinations, SwordManual.SlotName(target), () =>
            { if (_chosenCard >= 0) _sim?.MoveInkCard(_chosenCard, target); Refresh(); });
        }
        _bookReserve = Tool(destinations, "卸下", () =>
        { if (_chosenCard >= 0) _sim?.MoveInkCard(_chosenCard, null); Refresh(); });
    }

    private void UpdateCardBook(CombatSimulation sim)
    {
        var m = sim.World.Manual;
        _book.Visible = m.CardsActive;
        _legacySlots.Visible = !m.CardsActive;
        if (!m.CardsActive) { _chosenCard = -1; return; }
        if (_chosenCard < 0 || m.RankOf(_chosenCard) <= 0)
            _chosenCard = Enumerable.Range(0, InkCards.CardCount).FirstOrDefault(x => m.RankOf(x) > 0, -1);
        for (int i = 0; i < InkCards.CardCount; i++)
        {
            int rank = m.RankOf(i);
            _bookCards[i].Disabled = rank == 0;
            _bookCards[i].Text = (_chosenCard == i ? "◆ " : "") + InkCards.Name(i)
                + (rank == 0 ? " · 未习得" : $" · {rank}重")
                + (m.IsEvolved(i) ? " · 化境" : "");
        }
        _bookSlots.Text = string.Join("    ", Enumerable.Range(0, InkCards.SlotCount).Select(i =>
        {
            ActionSlot slot = (ActionSlot)i;
            var cards = m.EquippedCards(slot);
            return $"{SwordManual.SlotName(slot)} {cards.Count}/{InkCards.Capacity}";
        }));
        ActionSlot? old = _chosenCard >= 0 ? m.EquippedSlot(_chosenCard) : null;
        for (int i = 0; i < InkCards.SlotCount; i++)
        {
            ActionSlot slot = (ActionSlot)i;
            bool full = m.EquippedCards(slot).Count >= InkCards.Capacity;
            _bookDestinations[i].Disabled = _chosenCard < 0 || old == slot || full;
            _bookDestinations[i].TooltipText = _chosenCard < 0 ? "" : InkCards.SlotHint(_chosenCard, slot);
        }
        _bookReserve.Disabled = !old.HasValue;
        if (_chosenCard >= 0)
            _bookDetail.Text = (old is { } slotNow ? "已装于 " + SwordManual.SlotName(slotNow) : "未装入") + " · "
                + InkCards.ShortText(_chosenCard) + "\n" + InkCards.EvolutionHint(_chosenCard);
        else _bookDetail.Text = "选一张已习得的剑诀，再选动作槽。";
    }
}
