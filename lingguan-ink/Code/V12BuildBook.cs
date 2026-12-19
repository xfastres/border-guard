using System;
using System.Collections.Generic;
using System.Linq;

namespace LingguanInk;

public sealed record V12BuildSnapshot(int Version, int[] Ranks, int[][] Slots, int LastSchool,
    int[] UsedLinks, int Bursts);

public sealed partial class SwordManual
{
    // Snapshot offers were checked when generated. Removing an equipped card does
    // not unlearn it or make an already-earned offer vanish. This query is NOT the
    // catalog prerequisite; it is only for IDs in the active frozen offer.
    internal bool V12CanClaimFrozenLink(int id)
    {
        if(!CardsActive || id is <9 or >11 || RankOf(id)>0) return false;
        int mask=id switch {9=>3,10=>5,_=>6};
        int owned=0;
        for(int i=0;i<InkCards.CardCount;i++) if(_ranks[i]>0) owned|=1<<(i/3);
        return (owned&mask)==mask;
    }

    internal bool V12ClaimFrozenLink(int id)
    {
        if(!V12CanClaimFrozenLink(id)) return false;
        _ranks[id]=1;
        return true;
    }

    public V12BuildSnapshot V12CaptureBuild() => new(1, Array.ConvertAll(_ranks, v => (int)v),
        Array.ConvertAll(_equipped, v=>v.ToArray()), _lastSchool, (int[])_usedLinks.Clone(), CardBursts);

    // Validate the entire payload before touching live state. Moving a card into reserve
    // does not unlearn it. Never "helpfully" re-equip it or regenerate the player's order.
    public bool V12RestoreBuild(V12BuildSnapshot? saved)
    {
        if (saved is not { Version:1, Ranks.Length:InkCards.RewardCount, Slots.Length:InkCards.SlotCount, UsedLinks.Length:3 }
            || saved.LastSchool is < -1 or > 2 || saved.Bursts<0) return false;
        int seen=0; bool hasCard=false;
        for (int i=0; i<saved.Ranks.Length; ++i)
        {
            if (saved.Ranks[i]<0 || saved.Ranks[i]>(InkCards.IsCard(i)?InkCards.MaxRank:1)) return false;
            if (InkCards.IsCard(i) && saved.Ranks[i]>0) hasCard=true;
        }
        if (!hasCard || Array.Exists(saved.UsedLinks,n=>n<0)) return false;
        foreach (var row in saved.Slots)
        {
            if (row==null || row.Length>InkCards.Capacity) return false;
            foreach(int id in row)
            {
                if (!InkCards.IsCard(id) || saved.Ranks[id]==0 || (seen & (1<<id))!=0) return false;
                seen |= 1<<id;
            }
        }
        EndCards(); CardsActive=true;
        for(int i=0;i<_ranks.Length;i++) _ranks[i]=(byte)saved.Ranks[i];
        for(int i=0;i<_equipped.Length;i++) _equipped[i].AddRange(saved.Slots[i]);
        Array.Copy(saved.UsedLinks,_usedLinks,3); _lastSchool=saved.LastSchool; CardBursts=saved.Bursts;
        RefreshSockets(); return true;
    }
}

public static class V12BuildBook
{
    public static ActionSlot PreferredSlot(int id) => InkCards.IsCard(id)
        ? (id%3) switch { 0=>ActionSlot.Light, 1=>ActionSlot.Flying, _=>ActionSlot.Heavy }
        : throw new ArgumentOutOfRangeException(nameof(id));

    public static bool Acquire(SwordManual manual, int id)
    {
        bool first = InkCards.IsCard(id) && manual.RankOf(id)==0;
        if (!manual.Acquire(id)) return false;
        if (!first) return true;
        var recommended=PreferredSlot(id);
        if (manual.EquippedSlot(id)==recommended) return true;
        if (!manual.MoveCard(id,recommended)) manual.MoveCard(id,null); // Never bump a card for a new reward.
        return true;
    }

    internal static bool CanAcquireOffered(SwordManual manual,int id) =>
        manual.CanAcquire(id) || manual.V12CanClaimFrozenLink(id);

    // Only call after V12GrowthRun.Choose has verified the current displayed ID.
    internal static bool AcquireOffered(SwordManual manual,int id) =>
        Acquire(manual,id) || manual.V12ClaimFrozenLink(id);

    static bool HasRole(SwordManual m, ActionSlot slot, int role,int minRank=1)
    {
        var cards=m.EquippedCards(slot);
        for(int i=0;i<cards.Count;i++) if(cards[i]%3==role && m.RankOf(cards[i])>=minRank) return true;
        return false;
    }
    static bool OwnsRole(SwordManual m,int role)
    {
        for(int id=role;id<InkCards.CardCount;id+=3) if(m.RankOf(id)>0) return true;
        return false;
    }

    public static bool AutoReady(SwordManual m) => m.CardsActive && HasRole(m,ActionSlot.Light,0)
        && HasRole(m,ActionSlot.Flying,1,2) && HasRole(m,ActionSlot.Heavy,2);

    public static int Priority(SwordManual m,int id)
    {
        if(!m.CanAcquire(id)) return -1;
        // Preference influences the build-support slot alone. It neither forces a trio in
        // every hand nor makes pending duplicate/surprise draws depend on combat RNG.
        if(InkCards.IsCard(id) && id%3!=0 && !OwnsRole(m,id%3))
            return (id%3==1 ? 13 : 12) + (m.RankOf(InkCards.Starter(InkCards.School(id)))>0 ? 2:0);
        if(InkCards.IsCard(id) && id%3==1 && m.RankOf(id)==1 && m.EquippedSlot(id)==ActionSlot.Flying
            && !HasRole(m,ActionSlot.Flying,1,2)) return 13;
        return m.CardPriority(id);
    }

    public static string AutoHint(SwordManual m)
    {
        if (AutoReady(m)) return "周天剑阵已成：剑匣自发、游剑追敌、驻剑回阵，遇险可代闪。手动指令优先。";
        var missing=new List<string>(3);
        if (!HasRole(m,ActionSlot.Light,0)) missing.Add("发剑装起式");
        if (!HasRole(m,ActionSlot.Flying,1,2))
            missing.Add(HasRole(m,ActionSlot.Flying,1) ? "御剑追诀升到二重":"御剑装二重追诀");
        if (!HasRole(m,ActionSlot.Heavy,2)) missing.Add("收剑装守诀");
        return "周天剑阵 · "+string.Join("、",missing);
    }

    public static string Verb(int id) => id switch {
        0=>"令剑影复斩", 1=>"追斩伤敌", 2=>"在接触点留守锋",
        3=>"让雷弧传导", 4=>"以追雷锁住弱敌", 5=>"在接触点埋雷",
        6=>"令敌燃烧", 7=>"把灯火送向伤敌", 8=>"在接触点留下养息灯",
        9=>"令雷影相逢时再击一敌",10=>"令影火相逢时留下养息灯",
        11=>"令雷火相逢时震击近敌",12=>"余招威力提高四成；发动消耗两点气血，不致死",_=>""};
    public static string RuleText(int id,ActionSlot slot)
    {
        if (!InkCards.IsCard(id)) return Verb(id);
        var where=slot switch {ActionSlot.Light=>"发剑命中",ActionSlot.Heavy=>"回剑或接斩命中",
            ActionSlot.Flying=>"游剑改向命中",ActionSlot.Dash=>"身法起步",ActionSlot.Ultimate=>"爆发命中",_=>""};
        if(slot==ActionSlot.Dash) return where+"：于脚下"+(InkCards.School(id) switch {
            SwordSchool.ReturnEdge=>"留守锋伏击",SwordSchool.Thunder=>"布雷印拦截追兵",_=>"留下养息火灯"});
        return where+"："+Verb(id)+(id%3==2 && slot is ActionSlot.Light or ActionSlot.Flying ? "，可钉驻游剑":"");
    }

    public static string Links(SwordManual m,int id)
    {
        if (!InkCards.IsCard(id)) return Verb(id);
        string badge=(id%3) switch {0=>"起式 → 发剑",1=>"二重追诀 → 御剑",_=>"守诀 → 收剑"};
        return badge+"；命中槽的异派相邻可续接，前招1.2秒内近处命中也可接。命中槽三重追加一击，身法三重只强化布阵；持有"+
            InkCards.Name(InkCards.Partner(id))+"后，命中可续击邻敌，身法会多布一处。";
    }

    internal static int LinkIndex(SwordSchool a,SwordSchool b) => a==b ? -1 :
        ( (1<<(int)a)|(1<<(int)b) ) switch {3=>0,5=>1,6=>2,_=>-1};
}
