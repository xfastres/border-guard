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
    public static bool V12IsValidBuild(V12BuildSnapshot? saved)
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
        return true;
    }

    public bool V12RestoreBuild(V12BuildSnapshot? saved)
    {
        if(saved==null || !V12IsValidBuild(saved))return false;
        EndCards(); CardsActive=true;
        for(int i=0;i<_ranks.Length;i++) _ranks[i]=(byte)saved.Ranks[i];
        for(int i=0;i<_equipped.Length;i++) _equipped[i].AddRange(saved.Slots[i]);
        Array.Copy(saved.UsedLinks,_usedLinks,3); _lastSchool=saved.LastSchool; CardBursts=saved.Bursts;
        RefreshSockets(); return true;
    }
}

public sealed record V12CardPreview(ActionSlot? Slot,string Action,string Link,string Formation,bool InReserve,
    bool CompletesAuto=false,bool BreaksAuto=false);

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
        // Moving the only opener off launch is an explicit player choice. The
        // support row can help their chosen action evolve instead of invariably
        // advertising the auto recipe. The two blind draws stay untouched.
        if(InkCards.IsCard(id) && !HasRole(m,ActionSlot.Light,0))
            for(int opener=0;opener<InkCards.CardCount;opener+=3)
            {
                var at=m.EquippedSlot(opener);
                if(!at.HasValue || at==ActionSlot.Light || m.IsEvolved(opener))continue;
                int rank=m.RankOf(opener), partner=InkCards.Partner(opener);
                int support=rank>=2 && m.RankOf(partner)==0 ? partner : opener;
                if(id==support)return 18;
            }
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

    // Pure read of the rule book. No trial acquire, RNG advance or socket mutation.
    // Without a destination this mirrors award behavior; a selected destination is
    // an intent to move a currently owned card, not an additional copy/rank.
    public static V12CardPreview Preview(SwordManual m,int id,ActionSlot? candidateSlot=null)
    {
        if(!InkCards.IsCard(id))
        {
            string link=id switch {
                9=>"雷影实际续接时才追加，不单独出招",
                10=>"影火实际续接时才留灯，不单独出招",
                11=>"雷火实际续接时才余震，不单独出招",
                _=>""};
            return new(null,Verb(id),link,"周天：不变",false);
        }
        int rank=m.RankOf(id);
        var before=m.EquippedSlot(id);
        if(candidateSlot.HasValue && (!m.CardsActive || rank==0 || (uint)candidateSlot.Value>=InkCards.SlotCount))
            return new(before,"无法装入此槽","未改变联动","周天：不变",before==null);
        var slot=candidateSlot ?? before ?? (rank==0 ? PreferredSlot(id) : (ActionSlot?)null);
        if(slot is {} to && slot!=before && m.EquippedCards(to).Count>=InkCards.Capacity)
            return candidateSlot.HasValue && before.HasValue
                ? new(before,"目标槽已满 · 留在原槽","未改变联动","周天：不变",false)
                : new(null,candidateSlot.HasValue?"目标槽已满 · 仍在备选":"目标槽已满 · 收入备选",
                    "未装，不触发联动","周天：不变",true);
        if(slot is not {} target)
            return new(null,"升阶后仍在备选","未装，不触发联动","周天：不变",true);

        int proposedRank=candidateSlot.HasValue ? rank : Math.Min(InkCards.MaxRank,rank+1);
        static int Mask(SwordManual book,int focus=-1,ActionSlot? where=null,int focusRank=0)
        {
            int state=0;
            for(int role=0;role<3;role++)
            {
                var s=PreferredSlot(role);int min=role==1 ? 2 : 1;
                if(where==s && focus%3==role && focusRank>=min){state|=1<<role;continue;}
                var equipped=book.EquippedCards(s);
                for(int i=0;i<equipped.Count;i++)
                {
                    int card=equipped[i];
                    if(card!=focus && card%3==role && book.RankOf(card)>=min){state|=1<<role;break;}
                }
            }
            return state;
        }

        static string Roles(int mask)
        {
            var labels=new List<string>(3);
            if((mask&1)!=0)labels.Add("发剑起式");
            if((mask&2)!=0)labels.Add("御剑二重追诀");
            if((mask&4)!=0)labels.Add("收剑守诀");
            return string.Join("、",labels);
        }
        int initial=Mask(m),projected=Mask(m,id,target,proposedRank);
        string formation=projected==7
            ? (initial==7?"周天：保持成阵":"周天：补齐"+Roles(projected&~initial)+"，成阵")
            : initial==7
                ? "周天：停转 · 缺"+Roles(7&~projected)
                : (initial==projected?"周天还缺"+Roles(7&~projected):
                    "周天"+( (projected&~initial)!=0?"补齐 "+Roles(projected&~initial)+" · ":" · ")+"仍缺 "+Roles(7&~projected));

        var school=InkCards.School(id);
        string linkHint="当前没有可接的异派诀";
        if(target==ActionSlot.Dash)
            linkHint="身法只布阵，不续接命中链";
        else
        {
            var page=m.EquippedCards(target);
            int prev=-1,next=-1;
            if(before==target)
            {
                for(int i=0;i<page.Count;i++) if(page[i]==id)
                {prev=i>0?page[i-1]:-1;next=i+1<page.Count?page[i+1]:-1;break;}
            }
            else if(page.Count>0) prev=page[^1]; // Real award/move appends to that page.
            int neighbor=prev>=0&&InkCards.School(prev)!=school ? prev :
                next>=0&&InkCards.School(next)!=school ? next : -1;
            if(neighbor>=0)linkHint="同槽相邻："+InkCards.Name(neighbor)+"，命中后可续接";
            else
            {
                var placed=CrossPageEdges(page,append:before==target?-1:id);
                ActionSlot[] combat=[ActionSlot.Light,ActionSlot.Heavy,ActionSlot.Flying,ActionSlot.Ultimate];
                foreach(var s in combat)
                {
                    if(s==target)continue;
                    // When moving a card, its old page cannot still contribute it.
                    var other=CrossPageEdges(m.EquippedCards(s),skip:id);
                    if(CrossPageSchoolsDiffer(other.LastStrike,placed.First))
                    {
                        linkHint=CrossPageHint(s,other.LastStrike,target,placed.First);
                        break;
                    }
                    if(CrossPageSchoolsDiffer(placed.LastStrike,other.First))
                    {
                        linkHint=CrossPageHint(target,placed.LastStrike,s,other.First);
                        break;
                    }
                }
                if(linkHint=="当前没有可接的异派诀")
                    for(int i=0;i<page.Count;i++)
                        if(page[i]!=id&&InkCards.School(page[i])!=school)
                        {linkHint="同槽异派尚未相邻，可调整顺序";break;}
            }
        }
        string action=RuleText(id,target);
        if(!candidateSlot.HasValue)
        {
            // Offer, not owned-card inspection: announce the change this particular
            // pick will cause. A first partner can evolve an already mastered card.
            if(rank==2)action+=m.RankOf(InkCards.Partner(id))>0
                ? (target==ActionSlot.Dash?"；进化：沿身法再布一处":"；进化：追加一击优先追邻敌")
                : (target==ActionSlot.Dash?"；三重：布阵增强":"；三重：追加一击");
            if(rank==0)
                for(int owner=0;owner<InkCards.CardCount;owner++)
                    if(InkCards.Partner(owner)==id && m.RankOf(owner)==InkCards.MaxRank)
                    {action+="；同时进化"+InkCards.Name(owner);break;}
        }
        return new(target,action,linkHint,formation,false,initial!=7 && projected==7,initial==7 && projected!=7);
    }

    // Predict the boundaries if each applicable card can pay in order. A guard
    // can receive the previous school but cannot seed the next command itself.
    private static (int First,int LastStrike) CrossPageEdges(IReadOnlyList<int> page,int skip=-1,int append=-1)
    {
        int first=-1,last=-1;
        for(int i=0;i<page.Count;i++)
        {
            int card=page[i];
            if(card==skip)continue;
            if(first<0)first=card;
            if(card%3!=2)last=card;
        }
        if(append>=0)
        {
            if(first<0)first=append;
            if(append%3!=2)last=append;
        }
        return(first,last);
    }

    private static bool CrossPageSchoolsDiffer(int previous,int next) =>
        previous>=0 && next>=0 && LinkIndex(InkCards.School(previous),InkCards.School(next))>=0;

    private static string CrossPageHint(ActionSlot from,int last,ActionSlot to,int first) =>
        PreviewSlotName(from)+" → "+PreviewSlotName(to)+"："+InkCards.Name(last)+" → "+InkCards.Name(first)+
        "；前招后 1.2 秒内近处命中可接";

    private static string PreviewSlotName(ActionSlot slot) => slot switch {
        ActionSlot.Light=>"发剑",ActionSlot.Heavy=>"收剑",ActionSlot.Flying=>"御剑",
        ActionSlot.Dash=>"身法",ActionSlot.Ultimate=>"爆发",_=>""};

    public static string Verb(int id) => id switch {
        0=>"令剑影复斩", 1=>"朝你追斩回剑路线上的近敌；无旁敌则斩原敌", 2=>"在接触点留守锋",
        3=>"以雷弧传邻敌，无邻敌则击原敌", 4=>"以追雷攻击附近血量比例最低的敌人", 5=>"在接触点埋雷",
        6=>"令敌燃烧", 7=>"点燃目标；若目标已燃，传火给最近未燃敌", 8=>"在接触点留下养息灯",
        9=>"令雷影相逢时再击一敌",10=>"令影火相逢时留下养息灯",
        11=>"令雷火相逢时震击近敌",12=>"余招威力提高四成；每招首次触发扣 2 气血，自动也扣，最低剩 1 气血",_=>""};
    public static string RuleText(int id,ActionSlot slot)
    {
        if (!InkCards.IsCard(id)) return Verb(id);
        var where=slot switch {ActionSlot.Light=>"发剑命中",ActionSlot.Heavy=>"收剑回程或接斩命中",
            ActionSlot.Flying=>"御剑改向命中",ActionSlot.Dash=>"身法起步",ActionSlot.Ultimate=>"爆发命中",_=>""};
        if(slot==ActionSlot.Dash) return where+"：于脚下"+(InkCards.School(id) switch {
            SwordSchool.ReturnEdge=>"留守锋伏击",SwordSchool.Thunder=>"布雷印拦截追兵",_=>"留下养息火灯"});
        return where+"："+Verb(id)+(id%3==2 && slot is ActionSlot.Light or ActionSlot.Flying ? "；命中钉驻，长按 K / 右键收回":"");
    }

    public static string Links(SwordManual m,int id)
    {
        if (!InkCards.IsCard(id)) return Verb(id);
        string badge=(id%3) switch {0=>"起式 → 发剑",1=>"二重追诀 → 御剑",_=>"守诀 → 收剑"};
        int rank=m.RankOf(id),partner=InkCards.Partner(id);
        string growth=m.IsEvolved(id)?"已进化":$"进化需本诀三重（现{rank}重）＋{InkCards.Name(partner)}（{(m.RankOf(partner)>0?"已得":"未得")}）";
        return badge+"；异派相邻可续接，跨槽须在1.2秒内近处命中。"+growth+
            "。三重追加一击，进化优先追邻敌；身法三重强化布阵，进化再布一处。";
    }

    internal static int LinkIndex(SwordSchool a,SwordSchool b) => a==b ? -1 :
        ( (1<<(int)a)|(1<<(int)b) ) switch {3=>0,5=>1,6=>2,_=>-1};
}
