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
    private readonly InkBookKeyboard _bookKeyboard = new();

    public override void _Input(InputEvent @event)
    {
        if (_sim == null || @event is not InputEventKey key) return;
        if (_metaArchiveOpen || !_book.IsVisibleInTree()) { _bookKeyboard.Cancel(); return; }
        if (!_bookKeyboard.Handle(_sim, key, ref _chosenCard)) return;
        GetViewport().SetInputAsHandled();
        if (!key.Echo) Refresh();
    }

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
                var button = Tool(row, "", () => { _bookKeyboard.Cancel(); _chosenCard = id; Refresh(); });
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
            { _bookKeyboard.Cancel(); if (_chosenCard >= 0) _sim?.MoveInkCard(_chosenCard, target); Refresh(); });
        }
        _bookReserve = Tool(destinations, "卸下", () =>
        { _bookKeyboard.Cancel(); if (_chosenCard >= 0) _sim?.MoveInkCard(_chosenCard, null); Refresh(); });
    }

    private void UpdateCardBook(CombatSimulation sim)
    {
        var m = sim.World.Manual;
        _book.Visible = m.CardsActive;
        _legacySlots.Visible = !m.CardsActive;
        bool keyboard = InkBookKeyboard.Editable(sim) && !_metaArchiveOpen;
        if (!keyboard) _bookKeyboard.Cancel();
        if (!m.CardsActive) { _chosenCard = -1; return; }
        if (_chosenCard < 0 || m.RankOf(_chosenCard) <= 0)
        {
            _bookKeyboard.Cancel();
            _chosenCard = Enumerable.Range(0, InkCards.CardCount).FirstOrDefault(x => m.RankOf(x) > 0, -1);
        }
        if (keyboard)
            _manualHint.Text = "↑↓ 选诀 · ←→ 选槽 · Enter 装入 · Backspace 卸下 · Shift+←/→ 调序";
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
            bool focused = _bookKeyboard.Target == slot;
            _bookDestinations[i].Disabled = _chosenCard < 0 || old == slot || full;
            _bookDestinations[i].Text = (focused ? "▶ " : "") + SwordManual.SlotName(slot);
            _bookDestinations[i].TooltipText = _chosenCard < 0 ? "" : InkCards.SlotHint(_chosenCard, slot);
        }
        _bookReserve.Disabled = !old.HasValue;
        if (_chosenCard >= 0)
        {
            string position = old is ActionSlot current ? "已装于 " + SwordManual.SlotName(current) + " "
                + (m.EquippedCards(current).TakeWhile(id => id != _chosenCard).Count() + 1) + "/" + m.EquippedCards(current).Count
                : "未装入";
            string pending = _bookKeyboard.Target is ActionSlot next
                ? " · 待装 " + SwordManual.SlotName(next)
                  + (old==next ? "（已装）" : m.EquippedCards(next).Count>=InkCards.Capacity ? "（已满）" : "")
                : "";
            _bookDetail.Text = position + pending + " · " + InkCards.ShortText(_chosenCard)
                + "\n" + InkCards.EvolutionHint(_chosenCard);
        }
        else _bookDetail.Text = "选一张已习得的剑诀，再选动作槽。";
        UpdateLanternTrialControls(sim);
    }
}
