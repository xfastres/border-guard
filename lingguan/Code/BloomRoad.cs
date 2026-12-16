using Godot;
using Card=Bloom.Card;
using Lineage=Bloom.Lineage;

public partial class Game
{
    Bloom bloom=new();
    Lineage lineage=new(0,"");
    Card[] buildOffers=[];
    int offerBattle;
    bool OffersTorrent=>NightOffersActive?nightOffers.Contains(FlowIndex):buildOffers.Contains(Card.Torrent);
    bool lineageBlocked,checkedBloom;
    string LastBankedRunId=>lineage.Last;
    Lineage? bankedFrom; // The actual pre-credit balance, not the build tier from a restored road.
    bool LiveLineage=>!CampaignTesting && !Testing && !swordTape && !swordVerifying;
    string LineagePath=>ProjectSettings.GlobalizePath(SnowSlice?
        "user://lingguan-snow-lineage-v1.txt":"user://lingguan-lineage-v1.txt");

    void BeginBuildRun()
    {
        if(CampaignTesting && !checkedBloom)
        {
            BloomChecks.Run();
            checkedBloom=true;
        }
        if(LiveLineage)
        {
            lineageBlocked=false;
            try
            {
                lineage=new Lineage(0,"");
                if(System.IO.File.Exists(LineagePath))
                {
                    string? raw=CampaignJournal.Read(LineagePath);
                    // Early unwrapped v1 stores are short; migrate only strictly
                    // valid ones and never treat a failed checksum as a new save.
                    if(raw==null && new FileInfo(LineagePath).Length<66)
                        raw=System.IO.File.ReadAllText(LineagePath);
                    var stored=Lineage.Parse(raw ?? "");
                    if(stored.HasValue)lineage=stored.Value;
                    else lineageBlocked=true; // don't clobber a malformed or newer profile
                }
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){lineageBlocked=true;}
        }
        bloom=new Bloom(lineage.Tier);
        BindSchool();
        buildOffers=[];
        bankedFrom=null;
        if(bloom.Tier>=3)gold+=12;
    }

    void BankBuildRun(bool won)
    {
        if(LastBankedRunId==CampaignRunId)return;
        int cleared=won ? CampaignLength : CampaignBattle-1;
        var next=lineage.Bank(CampaignRunId,cleared);
        if(LiveLineage && !lineageBlocked && next!=lineage)
        {
            try
            {
                // The id and total share the same atomic commit. A stale run
                // checkpoint after a crash cannot bank the same run twice.
                CampaignJournal.Write(LineagePath,next.Encode());
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException){lineageBlocked=true;}
        }
        if(lineageBlocked || next==lineage)return;
        bankedFrom=lineage;
        lineage=next;
    }

    void WriteBuildCheckpoint(ConfigFile config)
    {
        config.SetValue("bloom","v",1);
        config.SetValue("bloom","state",bloom.Encode());
        // Neutral saves retain byte-compatible v1 payload fields. The choice
        // belongs to this route snapshot, never to the permanent purse.
        if(bloom.Opening!=Bloom.Vow.Plain)config.SetValue("bloom","opening_vow",(int)bloom.Opening);
        else if(config.HasSectionKey("bloom","opening_vow"))config.EraseSectionKey("bloom","opening_vow");
    }
    bool ReadBuildCheckpoint(ConfigFile config)
    {
        if(config.GetValue("bloom","v",0).AsInt32()!=1)return false;
        var opening=config.GetValue("bloom","opening_vow",(int)Bloom.Vow.Plain);
        if(opening.VariantType!=Variant.Type.Int || opening.AsInt64() is <0 or >2)return false;
        var restoredBloom=Bloom.Decode(config.GetValue("bloom","state","").AsString(),(Bloom.Vow)opening.AsInt32());
        if(restoredBloom==null || !RestoreNightManual(config,restoredBloom))return false;
        bloom=restoredBloom;
        BindSchool();
        return true;
    }
    void BindSchool()=>jade=bloom.School switch {0=>Jade.Echo,2=>Jade.Riposte,_=>Jade.None};

    void OfferBuild(int battle)
    {
        offerBattle=battle;
        if(NightOffersActive)
        {
            buildOffers=[];
            OfferNightTechniques();
        }
        else buildOffers=bloom.Deal(CampaignSeed,battle);
    }
    bool BuildAvailable(int index)
    {
        if(NightOffersActive)return NightOfferAvailable(index);
        return (uint)index<(uint)buildOffers.Length &&
            gold>=bloom.Price(buildOffers[index],offerBattle);
    }
    bool ApplyBuild(int index)
    {
        if(NightOffersActive)return TakeNightTechnique(index);
        if(!BuildAvailable(index))return false;
        var card=buildOffers[index];
        int price=bloom.Price(card,offerBattle);
        buildOffers=[]; // a second click cannot pay or rest twice
        silverSpent+=price;gold-=price;
        if(price>0)purchases++;
        bloom.Take(card);
        BindSchool();
        if(card==Card.Tea && hp>=PlayerHealth)gold+=6;
        else if(card==Card.Tea)hp=Math.Min(PlayerHealth,hp+bloom.RestHealth);
        hp=Math.Min(PlayerHealth,hp+bloom.CampHealth);
        Note(card==Card.Tea ? Cue.Dodge : Cue.Veil);
        if(CampaignTesting)GD.Print($"BLOOM battle={offerBattle} choice={card} silver={gold} hp={hp:F0} state={bloom.Encode()}");
        return true;
    }
    string BuildDraftTitle=>offerBattle switch
    {
        1=>"结佩 · 定此行剑路",10=>"破境 · 踏雪",20=>"破境 · 穿云",_=>"松风驿 · 取一诀"
    };
    string BuildPrompt=>offerBattle switch
    {
        1=>"任选一佩 · 本局有效，重来可换",
        10 or 20=>"破境不耗银 · 三选一，此行常驻",
        _ when bloom.School==1 && buildOffers.Contains(Card.Resonance)
            =>$"持银 {gold}  ·  只取一项  ·  取诀放弃{(hp<PlayerHealth ? $"茶疗 {bloom.RestHealth}" : "茶钱 6 银")}",
        _=>$"持银 {gold}  ·  每进一阶多 10 银  ·  歇脚不耗银"
    };
    string BuildStatus
    {
        get
        {
            if(lineageBlocked)return "传承存档异常";
            if(DeparturePending)return $"余烬 {lineage.Ash} · 立誓";
            if(SnowSlice)return SnowSummary();
            string mark=bloom.Primed ? " · 蓄刃" : bloom.Charge>0 ? $" · 雨{bloom.Charge}" : "";
            return (bloom.School switch
            {
                0=>echoTarget!=null ? "回锋 · 待发" : "回锋 · 末式",
                1=>bloom.Sparks==2 ? (bloom[Card.Resonance]>0 ? "下剑引雷 · 可连三敌" : "鸣雷 · 下剑引雷") : $"鸣雷 {bloom.Sparks}/3",
                2=>"燃灯 · 闪反",
                _=>bloom.Opening!=Bloom.Vow.Plain ? $"{VowName(bloom.Opening)} · 万剑" : "素剑 · 破阵结佩"
            })+mark;
        }
    }

    string BuildCard(int index)
    {
        if(SnowSlice)return SnowCard(index);
        if((uint)index>=(uint)buildOffers.Length)return "";
        Card c=buildOffers[index];
        int r=bloom[c]+1,price=bloom.Price(c,offerBattle);
        var (title,a,b)=BuildCopy(c,r);
        string rank=r>1 ? $" · {r}阶" : "";
        string cost=price==0 ? "" : $"  {price}银"+(BuildAvailable(index) ? "" : $" 缺{price-gold}");
        string detail=c==Card.Resonance && bloom.School==1
            ? "\n连川：E 中两敌减冷却" : "";
        return $"{index+1}  {title}{rank}{cost}\n{a}\n{b}{detail}";
    }

    (string title,string trigger,string payoff) BuildCopy(Card c,int r)=>c switch
        {
            Card.Jade=>("回锋佩","重击或第四剑命中","稍后回锋追斩 54"),
            Card.Storm=>("鸣雷佩","每命中三剑引雷","电弧穿两敌 · 各 24"),
            Card.Lantern=>("燃灯佩","闪过实击反击 84 回 10","重击或末剑蓄灯 · E 吸血"),
            Card.Gather=>("聚雨","重击或末剑命中蓄雨",$"每层 E 基础 +{8*r} · 三层"),
            Card.Return=>("还刃","E 命中后，下次挥剑",$"命中额外 +{18*r} 伤害"),
            Card.Cull=>("照影","敌血低于三分之一",$"刀剑伤害 +{12*r}%"),
            Card.Flare=>("碎星","每命中五剑飞出碎星",$"优先弹向旁敌 · {26*r}"),
            Card.Reed=>("沉锋","专擅破阵重击",$"K 伤害 +{16*r}"),
            Card.Ripple=>("连川","E 命中至少两敌",$"返还冷却 {r*.5f:0.0} 秒"),
            Card.Ferry=>("渡雪","重击或末剑命中",$"闪避冷却减 {r*.15f:0.00} 秒"),
            Card.Grace=>("花饮","重击或末剑命中",$"回 {3*r} 血 · 每战两次"),
            Card.Resonance when bloom.School==0=>("鸣玉","回锋追斩命中",$"万剑冷却减 {r*.35f:0.00} 秒"),
            Card.Resonance when bloom.School==1=>("霆裂","下剑引雷：K 或第四剑",$"每道 +{r*10} 伤 · 聚敌可接第三"),
            Card.Resonance=>("灯芯","强化燃灯佩",$"每层灯 E 基础 +{12*r}"),
            Card.Whet=>("磨锋","连剑四式",$"每式伤害 +{3*r}"),
            Card.Crane=>("鹤归","重击或末剑命中","霜羽再穿两敌 · 各 28"),
            Card.Moon=>("月涌","起手更快蓄满万剑","E 冷却缩短 1.6 秒"),
            Card.Breath=>("长生","每次取诀或歇脚","额外恢复 16 气血"),
            Card.Twin=>("双生","第四剑命中立刻重置 K","重击伤害 +48"),
            Card.Deluge=>("天倾","剑雨汇成瀑布","E 对每敌基础 +76"),
            Card.Ember=>("背水","自身气血低于一半","刀剑伤害 +30%"),
            Card.Torrent=>("流泉","每剑命中都能蓄雨","每层 E 基础 +8 · 三层"),
            _=>("歇脚",hp<PlayerHealth ? $"恢复 {bloom.RestHealth} 气血" : "气血已满 · 收下 6 银","不取剑诀 · 保留银两")
        };

    void ShowBloomRecap()
    {
        if(SnowSlice){SnowRecap();return;}
        string flow=bloom.School switch
        {
            0=>"回锋佩    ·    K 或第四剑命中后，留印追斩 54",
            1=>$"鸣雷佩    ·    每命中三剑引雷，两敌各受 {bloom.BoltDamage} 伤害",
            2=>"燃灯佩    ·    闪过实击反击 84，K 或第四剑蓄灯，E 耗灯回血",
            _=>"素剑    ·    赢下第一战，选择此行剑路"
        };
        var owned=Enum.GetValues<Card>()
            .Where(c=>(int)c>=(int)Card.Gather && bloom[c]>0)
            .Select(c=>BuildCopy(c,bloom[c]).title+(bloom[c]>1 ? bloom[c].ToString() : ""))
            .ToArray();
        string roster=owned.Length>0
            ? string.Join("\n",owned.Chunk(7).Select(line=>string.Join("    ·    ",line)))
            : "每战后按 F 选诀，或按 Enter 歇脚";
        Text("BloomRecap").Text=flow+"\n"+roster;
        Text("BloomLegacy").Text=$"万剑   {bloom.RainDamage} 伤害   /   {bloom.RainCooldown:0.##} 秒    ·    余烬 {lineage.Ash}    ·    {lineage.Next}\n"+
            $"{VowName(bloom.Opening)} · 范围 {bloom.RainRadius:0.0}    ·    {VowExchange(bloom.Opening)}";
    }
}
