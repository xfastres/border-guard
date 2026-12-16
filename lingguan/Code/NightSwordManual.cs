using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // A new sword manual owns the snow techniques. Bloom still owns vows,
    // school selection and lineage; its old technique pool remains intact.
    enum NightSlot { Light, Heavy, Dash, Flight, Ultimate }
    readonly record struct NightArtEvent(NightSlot Slot,int School,V Origin,V Target,int TargetCount,float Paid);
    event Action<NightArtEvent>? OnNightArt;
    static readonly string[] NightSchoolNames=["回锋佩","鸣雷佩","燃灯佩"];
    static readonly string[][] NightNames=[
        ["双印","飞印","裂印"],["霆裂","连川","雷雨"],["引火","渡火","回灯"]
    ];
    // A learned page is attached to the action it changes, not a second
    // inventory. Cross-school swapping is intentionally not part of the slice.
    static readonly NightSlot[][] NightTechniquePages=[
        [NightSlot.Light,NightSlot.Flight,NightSlot.Ultimate],
        [NightSlot.Heavy,NightSlot.Flight,NightSlot.Ultimate],
        [NightSlot.Heavy,NightSlot.Dash,NightSlot.Ultimate]
    ];
    static readonly string[] NightFirst=["K 收力留印，J 追斩","J 蓄雷，K 或末剑引雷","Space 闪反，E 引燃回血"];
    readonly int[] nightRanks=new int[4];
    int[] nightOffers=[];
    const int SnowShrineBattle=8, FlowIndex=3;
    bool NightOffersActive=>SnowSlice && offerBattle>1;
    string NightNodeName=>offerBattle==SnowShrineBattle?"松风石印":offerBattle==5?"松风行商":"雪径剑诀";

    string NightUltimateHint=>bloom.School switch {
        0=>"追斩两次后 K",1=>"贯雷两次后 E",2=>"蓄满三烬后 E",_=>"选佩后可解锁"
    };
    string NightSlotLabel(int slot)=>slot switch
    {
        0=>"连斩",1=>"重击",2=>"闪步",3=>"飞剑",4=>bloom.School switch {
            0=>"裂印",1=>"雷雨",2=>"回灯",_=>"绝技"
        },_=>""
    };
    bool NightSlotArmed(int slot)=>SnowSlice && phase==Phase.Battle && !Travelling && (slot switch
    {
        0=>NightLiveMark!=null,
        1=>heavyCd<=0 && (bloom.School==0 && NightUltimateReady || nightSparks==3 ||
            bloom.School==2 && NightRankAt(NightSlot.Heavy)>0 && nightHeat is { } f && BloomTarget(f)),
        2=>bloom.School==2 && jadeCharges>0 && protection==Protection.Dodge && invulnerable>0,
        3=>skillCd<=0 && (nightCinders>0 || nightFlow>0 || bloom.School==1 && NightUltimateReady),
        4=>NightUltimateReady,
        _=>false
    });

    int NightPageId(NightSlot page)=>bloom.School is >=0 and <3 ?
        Array.IndexOf(NightTechniquePages[bloom.School],page):-1;
    int NightRankAt(NightSlot page)
    {
        int id=NightPageId(page);
        return id<0?0:nightRanks[id];
    }
    NightSlot? NightOfferSlot(int index)
    {
        if(!NightOffersActive)return null;
        int id=NightOfferIndex(index);
        if(id==FlowIndex)return NightSlot.Flight;
        return id>=0 && bloom.School is >=0 and <3?NightTechniquePages[bloom.School][id]:null;
    }
    string NightInstalledLabel(int slot)
    {
        int id=NightPageId((NightSlot)slot);
        string name=id>=0 && nightRanks[id]>0?NightNames[bloom.School][id]+
            (nightRanks[id] switch {3=>"Ⅲ",2=>"Ⅱ",_=>"Ⅰ"}):"";
        if(slot==(int)NightSlot.Flight && nightRanks[FlowIndex]>0)name=name.Length>0?name+" · 流泉":"流泉";
        return name;
    }
    string NightSlotState(int slot)
    {
        if(!SnowSlice)return "";
        string Sec(float cd)=>cd>0?(cd<.1f?"0.1":cd.ToString("0.0"))+"秒":"就绪";
        return slot switch
        {
            0 when bloom.School==1=>$"{nightSparks}/3",
            0=>NightLiveMark!=null?"已留印":"",
            1=>nightSparks==3&&heavyCd<=0?"引雷":Sec(heavyCd),
            2=>Sec(dashCd),
            3=>skillCd>0?Sec(skillCd):nightCinders>0?$"{nightCinders}烬":"就绪",
            4 when bloom.School<0 || nightRanks[2]==0=>"未学",
            4=>NightUltimateReady?"待发":bloom.School==2?$"{nightCinders}/3":$"{nightFeats}/2",
            _=>""
        };
    }
    string NightSlotDetail(int slot)=>slot switch
    {
        0 when bloom.School==0=>$"K 留印 {NightMarkDuration:0.##} 秒，J 追斩 {RecallDamage}\n印敌倒下，转向 {NightSpillReach:0.##} 内近敌",
        0 when bloom.School==1=>"J 每次实中蓄 1 雷\nK 或末剑耗 3 雷贯雷",
        0=>"J 四式连斩，末剑最重",
        1 when bloom.School==2 && NightRankAt(NightSlot.Heavy)>0=>$"K 命中受闪反的敌人引火\n{NightFireRadius:0.##} 范围再伤 {NightFireDamage}",
        1 when bloom.School==0=>$"K 少 {NightJadeWithhold} 伤，留印\nJ 实中印敌，追斩 {RecallDamage}",
        1 when bloom.School==1=>$"满雷时 K 贯敌 {NightChainLimit} 个\n每敌 {NightBoltDamage}，空挥不耗",
        1=>"K 重击，认准敌人收势",
        2 when bloom.School==2=>$"Space 闪过敌招：反击 {NightCounterDamage}\n回 {NightCounterHeal} 气血，蓄 1 烬",
        2=>"Space 闪步避开红区",
        3 when bloom.School==2=>$"E 实中耗烬，每烬伤 +{PerCinderDamage}\n每烬回 {PerCinderHeal} 气血",
        3=>$"E 飞剑 {NightRainBase} 伤\n范围 {bloom.RainRadius:0.##}，回转 {bloom.RainCooldown:0.##} 秒",
        4 when nightRanks[2]==0=>"未学绝技，可在歇脚处选诀",
        4 when bloom.School==0=>$"{NightUltimateHint}，再伤 {NightUltDamage}\n印裂 {NightRuptureRadius:0.##} 范围，最多 3 敌",
        4 when bloom.School==1=>$"{NightUltimateHint}，再伤 {NightUltDamage}\n飞剑打空不消耗",
        4 when bloom.School==2=>$"{NightUltimateHint}，再伤 {NightUltDamage}\n额外恢复 {NightUltHeal} 气血",
        _=>""
    };
    string NightProcLabel(NightArtEvent art)=>art.Slot switch {
        NightSlot.Light when art.School==0=>"追斩",
        NightSlot.Heavy when art.School==0=>"留印",
        NightSlot.Heavy when art.School==1=>"贯雷",
        NightSlot.Heavy=>"引火",
        NightSlot.Dash=>"闪反",
        NightSlot.Flight when art.School==2 && nightFlightCinders>0=>"引燃",
        NightSlot.Flight=>"飞剑",
        _=>NightSlotLabel(4)
    };

    int NightOfferIndex(int index)=>(uint)index<(uint)nightOffers.Length?nightOffers[index]:-2;
    int NightOfferRank(int index)=>NightOfferIndex(index)>=0?nightRanks[NightOfferIndex(index)]+1:0;
    int QuotedBuildCost(int index)
    {
        if(!NightOffersActive)return (uint)index<(uint)buildOffers.Length?bloom.Price(buildOffers[index],offerBattle):0;
        int slot=NightOfferIndex(index);
        return slot<0 || offerBattle==SnowShrineBattle?0:12+7*nightRanks[slot];
    }
    bool NightOfferAvailable(int index)=>NightOfferIndex(index)>=-1 && gold>=QuotedBuildCost(index);
    bool NightHasOffer(int index)=>!NightOffersActive?(uint)index<(uint)buildOffers.Length:NightOfferIndex(index)>=-1;
    string NightOfferTitle(int index)
    {
        if(!NightOffersActive)return (uint)index<3?NightSchoolNames[index]:"";
        int id=NightOfferIndex(index);
        return id switch {-2=>"", -1=>"歇脚", FlowIndex=>"流泉",_=>NightNames[bloom.School][id]};
    }

    string NightOfferHint(int index)
    {
        if(!NightOffersActive)return (uint)index<3?NightFirst[index]:"";
        int id=NightOfferIndex(index);
        if(id==-2)return "";
        if(id==-1)return hp<PlayerHealth?$"恢复 {bloom.RestHealth} 气血":"收下 6 银，不取诀";
        return NightTechniqueDetail(id,NightOfferRank(index));
    }

    string NightTechniqueDetail(int id,int rank)
    {
        if(id==FlowIndex)return "每一剑实中都蓄雨\n每层 E 加伤 8";
        return (bloom.School,id) switch
        {
            (0,0)=>$"追斩实中，近敌接印\n追印范围 {NightJumpRange(rank):0.##}",
            (0,1)=>$"E 命中，为近敌留印\n留印 {NightMarkTime(rank):0.##} 秒",
            (0,2)=>$"两次追斩蓄势\nK 裂印，{NightPower(0,rank)} 伤",
            (1,0)=>$"贯雷最多中 {2+rank} 敌\n每敌 {20+6*rank} 伤",
            (1,1)=>"E 中两敌\n立即蓄 "+Math.Min(3,1+rank)+" 雷",
            (1,2)=>$"两次贯雷蓄势\nE 落雷，{NightPower(1,rank)} 伤",
            (2,0)=>$"K 命中受闪反的敌人\n引火再伤 {NightFirePower(rank)}",
            (2,1)=>rank>=2?"E 耗烬\n闪步立即就绪":"E 耗烬\n闪步提前 0.8 秒",
            (2,2)=>$"三烬 E 触发回灯\n额外恢复 {NightRecover(rank)}",
            _=>""
        };
    }

    void OfferNightTechniques()
    {
        int[] order=offerBattle switch {
            2=>[0,1,2],3=>[2,0,1],4 or 7=>[1,2,0],5 or 9=>[2,1,0],_=>[0,2,1]
        };
        int[] available=order.Where(i=>nightRanks[i]<(i==1 && bloom.School is 1 or 2?2:3)).ToArray();
        if(offerBattle==SnowShrineBattle)
        {
            int[] known=available.Where(i=>nightRanks[i]>0).ToArray();
            available=known.Length>0?known:available;
        }
        nightOffers=[available.Length>0?available[0]:-2,available.Length>1?available[1]:-2,-1];
        if(offerBattle==2 && bloom.Tier>=1)nightOffers[0]=FlowIndex;
    }

    bool TakeNightTechnique(int index)
    {
        if(!NightOfferAvailable(index))return false;
        int id=NightOfferIndex(index),price=QuotedBuildCost(index);
        nightOffers=[];
        if(id>=0)nightRanks[id]++;
        gold-=price;silverSpent+=price;
        if(price>0)purchases++;
        if(id==-1 && hp>=PlayerHealth)gold+=6;
        else if(id==-1)hp=Math.Min(PlayerHealth,hp+bloom.RestHealth);
        Note(id==-1?Cue.Dodge:Cue.Veil);
        CampaignRecord(id==-1?"snow-tea":$"snow-technique-{bloom.School}-{id}-{nightRanks[id]}");
        return true;
    }

    void WriteNightManual(ConfigFile state)
    {
        if(SnowSlice)state.SetValue("road","manual",string.Join(",",nightRanks));
    }

    bool RestoreNightManual(ConfigFile state,Bloom restored)
    {
        if(!SnowSlice)return !state.HasSectionKey("road","manual");
        int battle=state.GetValue("road","battle",0).AsInt32();
        if((battle>=2)!=(restored.School>=0))return false; // the first paid stop must choose a school
        var raw=state.GetValue("road","manual","0,0,0,0");
        if(raw.VariantType!=Variant.Type.String)return false;
        string[] values=raw.AsString().Split(',');
        if(values.Length!=nightRanks.Length)return false;
        var restoredRanks=new int[nightRanks.Length];
        for(int i=0;i<restoredRanks.Length;i++)
        {
            int max=i==FlowIndex?(restored.Tier>=1?1:0):i==1&&restored.School is 1 or 2?2:3;
            if(!int.TryParse(values[i],out int count) || count<0 || count>max || restored.School<0 && count!=0)return false;
            restoredRanks[i]=count;
        }
        if(restoredRanks.Sum()>Math.Max(0,battle-2))return false; // at most one choice at each completed stop
        restoredRanks.CopyTo(nightRanks,0);
        return true;
    }
}
