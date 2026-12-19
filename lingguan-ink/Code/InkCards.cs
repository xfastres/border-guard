// Pinned stable IDs, independent of RNG and of the keyboard slot a card occupies.
using System;
using System.Collections.Generic;

namespace LingguanInk;

public static class InkCards
{
    public const int CardCount=9, RewardCount=13, SlotCount=5, Capacity=5, MaxRank=3;
    private static readonly string[] Names =
        ["折影", "逐影", "留锋", "引雷", "追霆", "伏雷", "点灯", "传灯", "守烛",
         "雷网再鸣", "剑园余焰", "地火余震", "逆脉血契"];
    private static readonly string[] Verbs =
        ["以剑影复斩", "追斩负伤的妖", "在落点留下守剑",
         "使剑势导雷", "使雷弧追袭伤者", "在落点种下雷印",
         "使剑势引燃", "把火种传给伤者", "在落点留下养息灯"];
    // Index = slot * three schools + school. These are the abilities already
    // executed by the live actions, not new effects created for the tooltip.
    private static readonly string[] SlotEffects = [
        "剑影晚一拍复斩原扇面", "命中向邻敌传导；独敌连续三斩引雷", "灼杀绽开火莲，换位贴莲可回复气血",
        "重斩分出交叉的两道剑气", "剑气引爆沿途雷印并激起雷弧", "重斩划出烈焰剑气与灼烧径",
        "原地留下一道追斩的残影", "沿闪避路径布下三枚雷印", "起步处留火环，圈内可回气血",
        "八剑扇形穿透前敌", "飞剑命中后向邻敌传雷", "飞剑命中后绽开火莲",
        "落剑区追加剑影追击", "落剑带雷并向周围传导", "落剑引燃妖群"];
    private static readonly ActionSlot[] Preferred =
        [ActionSlot.Light, ActionSlot.Flying, ActionSlot.Heavy,
         ActionSlot.Light, ActionSlot.Flying, ActionSlot.Dash,
         ActionSlot.Light, ActionSlot.Flying, ActionSlot.Dash];
    public static bool IsCard(int id) => (uint)id < CardCount;
    public static bool IsSurprise(int id) => id is >= CardCount and < RewardCount;
    public static int Starter(SwordSchool school) => (int)school * 3;
    public static SwordSchool School(int id) => IsCard(id) ? (SwordSchool)(id/3) : throw new ArgumentOutOfRangeException(nameof(id));
    public static ActionSlot PreferredSlot(int id) => IsCard(id) ? Preferred[id] : throw new ArgumentOutOfRangeException(nameof(id));
    public static int Partner(int id) => IsCard(id) ? id/3*3 + (id+1)%3 : -1;
    public static string Name(int id) => (uint)id < RewardCount ? Names[id] : "";
    public static string ShortText(int id) => IsCard(id) ? Verbs[id] : id switch {
        9 => "雷网收拢后再向中心劈下一雷", 10 => "剑园收阵后留下一盏回血火灯",
        11 => "末柱过后在原地发动一次余震", 12 => "余招威力＋40%；触发消耗2气血，每次出手最多一次（不致死）", _ => "" };
    public static string SlotHint(int id, ActionSlot slot) => IsCard(id) && (uint)slot < SlotCount
        ? SlotEffects[(int)slot*3+(int)School(id)] + (id%3==0 ? "" : "；另" + Verbs[id]) : "";
    public static string EvolutionHint(int id) => IsCard(id) ? $"{Name(id)}三重＋持有{Name(Partner(id))}：余招扩及邻敌，独处时再击原目标" : "";
    public static string LinkName(int bitIndex) => bitIndex switch {
        0 => Formation.Name(Technique.Net), 1 => Formation.Name(Technique.Garden), 2 => Formation.Name(Technique.Fault), _ => "" };
}

public sealed partial class SwordManual
{
    // Card IDs are the only actual placements in a growth run. _slots is their
    // deduplicated projection for existing action code. No combat code iterates the inventory.
    private readonly List<int>[] _equipped = [new(),new(),new(),new(),new()];
    private readonly IReadOnlyList<int>?[] _cardViews = new IReadOnlyList<int>?[InkCards.SlotCount];
    private readonly byte[] _ranks = new byte[InkCards.RewardCount];
    private readonly int[] _usedLinks = new int[3];
    private int _lastSchool=-1, _loneId=-1, _loneHits;
    private float _lastLoneHit;
    internal bool ChargeLoneThunder(int target,float now)
    {
        if(target!=_loneId || now-_lastLoneHit>2.2f) _loneHits=0;
        _loneId=target; _lastLoneHit=now;
        if(++_loneHits<3) return false;
        _loneHits=0; return true;
    }
    public bool CardsActive { get; private set; }
    public int ActiveLinks { get; private set; }
    public int EquippedCardCount { get; private set; }
    public int CardBursts { get; private set; }
    public int TriggeredLinks(int kind) => (uint)kind<3 ? _usedLinks[kind] : 0;
    internal void CountLink(Technique kind) => _usedLinks[(int)kind]++;
    internal void CountBurst() => CardBursts++;

    internal void EndCards()
    {
        if (CardsActive) foreach (var list in _slots) list.Clear();
        CardsActive=false; ActiveLinks=0; EquippedCardCount=CardBursts=0;
        _lastSchool=_loneId=-1; _loneHits=0; _lastLoneHit=0;
        foreach (var list in _equipped) list.Clear();
        Array.Clear(_ranks); Array.Clear(_usedLinks);
    }

    public void BeginCards(SwordSchool school)
    {
        if ((uint)school > 2) throw new ArgumentOutOfRangeException(nameof(school));
        EndCards(); CardsActive=true;
        RefreshSockets();
        Acquire(InkCards.Starter(school));
    }
    public int RankOf(int id) => (uint)id < _ranks.Length ? _ranks[id] : 0;
    public bool IsEvolved(int id) => InkCards.IsCard(id) && RankOf(id)==InkCards.MaxRank && RankOf(InkCards.Partner(id))>0;
    public IReadOnlyList<int> EquippedCards(ActionSlot slot)
    {
        int s = (int)slot;
        if ((uint)s >= InkCards.SlotCount) return Array.Empty<int>();
        return _cardViews[s] ??= _equipped[s].AsReadOnly();
    }
    public ActionSlot? EquippedSlot(int id)
    {
        if (!InkCards.IsCard(id)) return null;
        for (int i=0;i<_equipped.Length;i++) if (_equipped[i].Contains(id)) return (ActionSlot)i;
        return null;
    }
    public bool CanAcquire(int id)
    {
        if (!CardsActive) return false;
        if (InkCards.IsCard(id)) return RankOf(id) < InkCards.MaxRank;
        if (!InkCards.IsSurprise(id) || RankOf(id)>0) return false;
        if (id < 12) return (ActiveLinks & (1 << (id-9))) != 0;
        for (int i=0;i<InkCards.CardCount;i++) if (IsEvolved(i)) return true;
        return false;
    }
    public int CardPriority(int id)
    {
        if (!CanAcquire(id)) return -1;
        if (!InkCards.IsCard(id)) return 0;
        for (int other=0;other<InkCards.CardCount;other++)
            if (InkCards.Partner(other)==id && RankOf(other)>=2 && RankOf(id)==0) return 8;
        if (EquippedSlot(id)!=null) return 5 + (RankOf(id)==2 ? 2:0) + ((int)InkCards.School(id)==_lastSchool ? 1:0);
        return RankOf(id)>0 ? 4 : OwnsSchool(InkCards.School(id)) ? 2 : 1;
    }
    private bool OwnsSchool(SwordSchool school)
    {
        int start=InkCards.Starter(school);
        return RankOf(start)+RankOf(start+1)+RankOf(start+2)>0;
    }

    public bool Acquire(int id)
    {
        if (!CanAcquire(id)) return false;
        _ranks[id]++;
        if(InkCards.IsCard(id)) _lastSchool=(int)InkCards.School(id);
        // A duplicate is rank, never another socket. A full suggested page sends
        // the first copy to reserve rather than moving or displacing another card.
        if (InkCards.IsCard(id) && RankOf(id)==1)
            MoveCard(id, InkCards.PreferredSlot(id));
        return true;
    }

    public bool MoveCard(int id, ActionSlot? destination, int position=-1)
    {
        if (!CardsActive || !InkCards.IsCard(id) || RankOf(id)==0 ||
            (destination.HasValue && (uint)destination.Value>=InkCards.SlotCount) || position < -1) return false;
        var old = EquippedSlot(id);
        if (old==destination && (position<0 || destination==null)) return false;
        var target=destination.HasValue ? _equipped[(int)destination.Value] : null;
        if (old!=destination && target?.Count >= InkCards.Capacity) return false;
        int afterRemoval=(target?.Count??0) - (old.HasValue && old==destination ? 1:0);
        if (position>afterRemoval || (target==null && position!=-1)) return false;
        if (old.HasValue) _equipped[(int)old.Value].Remove(id);
        if (target!=null) target.Insert(position<0 ? target.Count : position, id);
        RefreshSockets();
        return true;
    }
    private void RefreshSockets()
    {
        int present=0; EquippedCardCount=0;
        for(int i=0;i<_equipped.Length;i++)
        {
            var schools=_slots[i];
            schools.Clear(); EquippedCardCount+=_equipped[i].Count;
            foreach (int id in _equipped[i])
            {
                var school=InkCards.School(id); present |= 1 << (int)school;
                if (!schools.Contains(school)) schools.Add(school);
            }
        }
        ActiveLinks= ((present&3)==3 ? 1:0) | ((present&5)==5 ? 2:0) | ((present&6)==6 ? 4:0);
    }
    internal Technique? CardFormation(int cycle)
    {
        if (ActiveLinks==7) return (Technique)(cycle%3);
        for(int bit=0;bit<3;bit++) if((ActiveLinks&(1<<bit))!=0) return (Technique)bit;
        return null;
    }
}
