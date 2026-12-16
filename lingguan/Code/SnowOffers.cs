using Godot;

public partial class Game
{
    // An offer advertises one action. Its slot, cost, rank and paused
    // preview are read from the same offer the purchase will consume.
    string SnowTea()=>hp>=PlayerHealth?"+6 银":hp+bloom.RestHealth>=PlayerHealth?"回满":$"+{bloom.RestHealth} 气血";

    string SnowRoadChoice()
    {
        string next=CampaignBattle+1==SnowForkBattle?"    ·    下战分路":"";
        string verb=offerBattle switch {
            5=>"看行商",SnowShrineBattle=>"免费取诀",_=>"选诀"
        };
        return $"F  {verb}    /    Enter  饮茶{SnowTea()}，不取诀{next}";
    }

    string SnowBoon(int index)
    {
        if(!NightOffersActive)return NightOfferHint(index);
        int id=NightOfferIndex(index);
        if(id==-1)return "饮茶"+SnowTea();
        if(id==FlowIndex)return "每一剑都为 E 蓄雨";
        return (bloom.School,id) switch
        {
            (0,0)=>"追斩把印传给近敌",
            (0,1)=>"E 为近敌留印",
            (0,2)=>"K 震裂剑印",
            (1,0)=>"贯雷穿过更多敌人",
            (1,1)=>"E 命中两敌便蓄雷",
            (1,2)=>"E 唤来雷雨",
            (2,0)=>"K 点燃闪反过的敌人",
            (2,1)=>NightOfferRank(index)>1?"E 耗烬重置闪步":"E 耗烬加快闪步",
            (2,2)=>"E 耗满烬时回血更多",
            _=>""
        };
    }

    string SnowCard(int i)
    {
        if(!NightHasOffer(i))return "";
        int rank=NightOfferRank(i),cost=QuotedBuildCost(i);
        string level=rank switch {3=>" Ⅲ",2=>" Ⅱ",1=>" Ⅰ",_=>""};
        string price=cost<=0?"免费":cost<=gold?$"{cost} 银":$"{cost} 银，差 {cost-gold} 银";
        string slot=NightOfferSlot(i) is { } page ? (page==NightSlot.Ultimate?"绝技":NightSlotLabel((int)page))+"  ·  " : "";
        string foot=!NightOffersActive?"":rank==0?"\n不取剑诀":$"\n{slot}{price}";
        return $"{i+1}   {NightOfferTitle(i)}{level}\n{SnowBoon(i)}{foot}";
    }

    string SnowDraftPrompt()=>!NightOffersActive?"选一枚玉佩，改变本局出招方式":
        $"持银 {gold}    ·    任选一项    /    Esc 查看剑谱与数值";

    void SnowDraft(int i,Button card)
    {
        bool available=NightHasOffer(i);
        card.Visible=available;
        if(!available)return;
        // Keep the original shortcut and button for tea even at the
        // shrine, where only one eligible upgrade may remain.
        if(!NightHasOffer(1))
        {
            int x=NightHasOffer(0)?(i==0?160:480):320;
            card.OffsetLeft=x;card.OffsetRight=x+304;
        }
        card.AddThemeFontSizeOverride("font_size",20);
        int school=NightOffersActive?bloom.School:i;
        var ink=NightOffersActive && NightOfferRank(i)==0?new Color("e5cf9f"):SnowInk(school);
        var rune=Ui<TextureRect>("Rune"+i);
        rune.Modulate=ink;
        if(NightOffersActive && NightOfferSlot(i) is { } page)
            Rune(i,page switch {NightSlot.Light=>1,NightSlot.Heavy=>3,NightSlot.Flight=>0,NightSlot.Dash=>2,_=>5});
    }

    static Color SnowInk(int school)=>school switch {
        0=>new Color("87edd8"),1=>new Color("91c9ff"),2=>new Color("ffb064"),_=>new Color("e0d2ae")
    };
}
