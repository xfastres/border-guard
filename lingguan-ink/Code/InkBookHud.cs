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
        _bookDetail.Name = "SwordBookDetail";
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
            _bookDestinations[i].TooltipText = _chosenCard < 0 ? "" : SlotEffectForBook(_chosenCard, slot);
        }
        _bookReserve.Disabled = !old.HasValue;
        var pending = _bookKeyboard.Target;
        _bookDetail.Text = _chosenCard >= 0
            ? BookFocusDetail(m, _chosenCard, old, null)
            : "选一张已习得的剑诀，再选动作槽。";
        UpdateLanternTrialControls(sim);
        if (_chosenCard >= 0 && pending is ActionSlot next)
            _bookDetail.Text = BookFocusDetail(m, _chosenCard, old, next);
    }

    private static string BookSlotContents(SwordManual book, ActionSlot slot)
    {
        var cards = book.EquippedCards(slot);
        return cards.Count == 0 ? "无诀（基础动作）" : string.Join("、", cards.Select(InkCards.Name));
    }

    private static string BookFocusDetail(SwordManual book, int id, ActionSlot? current, ActionSlot? pending)
    {
        string name = InkCards.Name(id);
        string position = current is ActionSlot source
            ? SwordManual.SlotName(source) + " " + (book.EquippedCards(source)
                .TakeWhile(card => card != id).Count() + 1) + "/" + book.EquippedCards(source).Count
            : "未装入";
        if (pending is ActionSlot target)
        {
            string status = current == target ? "（本槽）"
                : book.EquippedCards(target).Count >= InkCards.Capacity ? "（已满）" : "（未确认）";
            return name + " · " + position + " → " + SwordManual.SlotName(target) + status
                + " · 槽内：" + BookSlotContents(book, target) + "\n" + SlotEffectForBook(id, target);
        }

        string evolve = book.IsEvolved(id) ? "已化境" : "化境：三重＋" + InkCards.Name(InkCards.Partner(id));
        return current is ActionSlot slot
            ? name + " · 已装于 " + position + " · 槽内：" + BookSlotContents(book, slot)
                + "\n" + SlotEffectForBook(id, slot) + " · " + evolve
            : name + " · 未装入 · 选槽预览效果\n" + evolve;
    }

    // Use the real school action and the verse's own extra, not a benefit from a different verse.
    internal static string SlotEffectForBook(int id, ActionSlot slot)
    {
        if (!InkCards.IsCard(id) || (uint)slot >= InkCards.SlotCount) return "";
        var school = InkCards.School(id);
        int verse = id % 3;
        if (school == SwordSchool.ReturnEdge && slot == ActionSlot.Ultimate)
            return verse switch
            {
                1 => "开大时以剑影追斩，倾向先追伤敌",
                2 => "开大时在目标附近留守剑",
                _ => "开大时另有剑影追斩近敌"
            };

        string effect = (school, slot) switch
        {
            (SwordSchool.ReturnEdge, ActionSlot.Light) => "普攻带延后的剑影补斩",
            (SwordSchool.ReturnEdge, ActionSlot.Heavy) => "重斩分出两道剑气",
            (SwordSchool.ReturnEdge, ActionSlot.Dash) => "闪避起步处附近留下追斩的剑影",
            (SwordSchool.Thunder, ActionSlot.Light) => id == InkCards.Starter(SwordSchool.Thunder)
                ? "普攻命中向邻敌传雷；连斩同一独敌三次可引雷"
                : "普攻命中向邻敌传雷",
            (SwordSchool.Thunder, ActionSlot.Heavy) => "剑气命中向邻敌传雷",
            _ => InkCards.SlotHint(InkCards.Starter(school), slot)
        };
        string extra = verse switch
        {
            1 => "；余招偏向追袭伤敌",
            2 => school switch
            {
                SwordSchool.ReturnEdge => "；另可在目标附近留守剑",
                SwordSchool.Thunder => "；另可在目标处种雷印",
                _ => "；另可在目标处留养息灯"
            },
            _ => ""
        };
        return effect + extra;
    }
}
