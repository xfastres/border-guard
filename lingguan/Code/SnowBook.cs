using Godot;

public partial class Game
{
    // A read-only desk over the live manual. The fifth tile is a finisher
    // released by K/E, not a fifth input. T remains a separate switch.
    readonly Label[] snowState=new Label[5],snowName=new Label[5],
        snowRank=new Label[5],snowRules=new Label[5],snowUpgrade=new Label[5];
    Label snowStamp=null!,snowTrigger=null!,snowSeal=null!;
    static readonly string[] SnowKeys=["左键 / J","右键 / K","Space","E","绝技"];
    static readonly string[] SnowPages=["普攻","重击","闪避","飞剑技","绝技"];
    static readonly Color SnowChalk=new("efdfb9");
    int snowStampSchool=-2;
    bool learnedSchool;
    int receiptBattle;
    float receiptEnd;
    string receipt="";

    // No child consumes mouse events. Action commands still come only from
    // the four original controls. Even the read-only tile blocks a field cut.
    static Label SnowLabel(Control root,string name,int x,int y,int w,int h,int points)
    {
        var label=new Label { Name=name, MouseFilter=Control.MouseFilterEnum.Ignore,
            HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center,
            Position=new Vector2(x,y), Size=new Vector2(w,h) };
        label.AddThemeFontSizeOverride("font_size",points);
        root.AddChild(label);
        return label;
    }

    static Button SnowPassive(Control root,string name,int x,int y,int w,int h)
    {
        var tile=new Button { Name=name, Disabled=true, FocusMode=Control.FocusModeEnum.None,
            MouseFilter=Control.MouseFilterEnum.Stop, Position=new Vector2(x,y), Size=new Vector2(w,h) };
        tile.AddThemeStyleboxOverride("disabled",new StyleBoxEmpty());
        root.AddChild(tile);
        return tile;
    }

    void InstallSnowBook()
    {
        if(snowSeal!=null)return;
        snowSeal=Text("BloomSeal");
        OnNightArt+=ReadNightArt;
        var fight=Ui<Control>("Fight");
        var options=Ui<Control>("OptionsBox");
        Btn("Act4").Position=new Vector2(358,-40);
        Btn("Act4").Size=new Vector2(94,37);
        var caption=SnowPassive(fight,"SnowHint",14,-40,344,37);
        snowTrigger=SnowLabel(caption,"Trigger",0,0,344,37,19);
        var ultimate=SnowPassive(fight,"SnowUltimate",361,0,86,113);
        ultimate.AddChild(new TextureRect { Name="Stamp",Texture=Ui<TextureRect>("Setting").Texture,
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,MouseFilter=Control.MouseFilterEnum.Ignore,
            Position=new Vector2(2,0),Size=new Vector2(82,82) });
        snowStamp=SnowLabel(ultimate,"School",0,1,86,52,30);
        SnowLabel(ultimate,"Key",0,78,86,29,17).Text=SnowKeys[4];
        for(int i=0;i<5;i++)
        {
            var key=i==4?ultimate:Btn("Act"+i);
            key.Position=new Vector2(5+i*89,0);
            if(i<4)Text("Key"+i).Text=SnowKeys[i];
            snowState[i]=SnowLabel(key,"State",0,46,86,32,18);
            int x=-273+300*i;
            snowName[i]=SnowLabel(options,"Page"+i,x,-166,290,38,22);
            snowRank[i]=SnowLabel(options,"Rank"+i,x,-126,290,34,20);
            snowRules[i]=SnowLabel(options,"Rule"+i,x,-86,290,65,19);
            snowUpgrade[i]=SnowLabel(options,"Boon"+i,x,-17,290,93,18);
        }
        Text("BloomRecap").Position=new Vector2(0,-222);
        Text("BloomRecap").Size=new Vector2(944,49);
        Text("BloomRecap").AddThemeFontSizeOverride("font_size",26);
        Text("OptionsTitle").Position=new Vector2(0,79);
        Text("OptionsTitle").Size=new Vector2(944,40);
        Text("OptionsTitle").AddThemeFontSizeOverride("font_size",23);
        Text("OptionsSub").Position=new Vector2(0,122);
        Text("OptionsSub").Size=new Vector2(944,39);
    }

    string SnowSummary()
    {
        if(bloom.School<0)return phase==Phase.End?"素剑":"首战后选佩  ·  Esc 剑谱";
        string school=NightSchoolNames[bloom.School];
        if(phase==Phase.End)return school+"  ·  "+nightRanks.Sum()+" 阶";
        // Teach one input sequence up to the first paid signature only.
        // It never competes with the lower danger caption or repeats on reload.
        if(!learnedSchool && CampaignBattle==2 && resumedBattle<2 && phase==Phase.Battle && !Travelling)
            return school+"  ·  Esc 剑谱\n"+NightFirst[bloom.School];
        return school+"  ·  Esc 剑谱";
    }

    void ReadNightArt(NightArtEvent art)
    {
        if(art.Paid<=0 || art.TargetCount<=0 || art.School!=bloom.School || art.School<0)return;
        string action=NightProcLabel(art);
        if(action is "飞剑" or "留印")return;
        learnedSchool=true;
        receipt="◆ "+action+(art.TargetCount>1?$"{art.TargetCount}敌":"命中");
        receiptBattle=CampaignBattle;
        receiptEnd=roadClock+.65f;
    }

    string SnowReady()
    {
        if(NightSlotArmed(4))
        {
            int key=bloom.School==0?1:3;
            return NightSlotArmed(key)?(key==1?"◇ K ":"◇ E ")+NightSlotLabel(4):"◇ 绝技蓄满";
        }
        if(NightSlotArmed(0))return "◇ J 追斩";
        if(NightSlotArmed(1))return bloom.School==1?"◇ K 贯雷":"◇ K 引火";
        if(NightSlotArmed(2))return "◇ 闪反待发";
        if(NightSlotArmed(3))return nightCinders>0?"◇ E 引燃":"◇ E 蓄雨";
        if(bloom.School==1 && nightSparks==3)return "◇ 末剑贯雷";
        return "";
    }

    void ReadSnowSlots()
    {
        bool show=phase==Phase.Battle && !paused && !Travelling;
        bool paid=receiptBattle==CampaignBattle && roadClock<receiptEnd;
        string cue=!show?"":paid?receipt:SnowReady();
        int school=bloom.School;
        Color ink=SnowInk(school);
        if(snowSeal.Text!=cue)
        {
            snowSeal.Text=cue;
            snowSeal.Visible=cue.Length>0;
            snowSeal.AddThemeColorOverride("font_color",paid?ink:SnowChalk);
        }
        if(paused || phase!=Phase.Battle)return;
        if(snowStampSchool!=school)
        {
            snowStampSchool=school;
            snowStamp.Text=school switch {0=>"印",1=>"雷",2=>"灯",_=>"封"};
            snowStamp.AddThemeColorOverride("font_color",ink);
        }
        for(int i=0;i<5;i++)
        {
            var label=snowState[i];
            string value=NightSlotState(i);
            if(value is "" or "就绪")value=NightSlotLabel(i);
            bool hot=NightSlotArmed(i);
            if(label.Text!=value)label.Text=value;
            label.SelfModulate=hot?ink:Colors.White;
        }
        bool locked=NightRankAt(NightSlot.Ultimate)==0;
        snowTrigger.Text=school<0?"选佩后可习绝技":
            $"{(locked?"待学":"绝技")}  ·  {NightSlotLabel(4)}    {NightUltimateHint}";
        snowTrigger.SelfModulate=NightSlotArmed(4)?ink:Colors.White;
    }

    // Installed effects and next-rank previews use the system's numerical
    // formatter; a preview is always explicitly marked, never shown as owned.
    void SnowRecap()
    {
        InstallSnowBook();
        int school=bloom.School;
        string name=school<0?"素剑":NightSchoolNames[school];
        bool preview=phase==Phase.Draft && NightOffersActive;
        Text("BloomRecap").Text=$"剑谱   ·   {name}    /    第 {CampaignBattle} 战";
        for(int i=0;i<5;i++)
        {
            string key=i==4?NightSlotLabel(i):SnowKeys[i];
            snowName[i].Text=key==SnowPages[i]?key:$"{key}   ·   {SnowPages[i]}";
            string rank=NightInstalledLabel(i),state=NightSlotState(i);
            snowRank[i].Text=string.IsNullOrEmpty(rank)?state:string.IsNullOrEmpty(state)?rank:rank+" · "+state;
            snowRank[i].AddThemeColorOverride("font_color",SnowInk(school));
            snowRules[i].Text=NightSlotDetail(i);
            int id=NightPageId((NightSlot)i);
            string learned=id>=0 && nightRanks[id]>0 && i!=4?NightTechniqueDetail(id,nightRanks[id]):"";
            string next="";
            if(preview)
                for(int j=0;j<2;j++)
                    if(NightHasOffer(j) && NightOfferIndex(j)!=FlowIndex && NightOfferSlot(j)==(NightSlot)i)
                        next=$"待选 {j+1}  ·  {NightOfferTitle(j)} {NightOfferRank(j)} 阶\n{NightOfferHint(j)}";
            snowUpgrade[i].Text=next.Length>0?next:learned;
            snowUpgrade[i].AddThemeColorOverride("font_color",next.Length>0?SnowChalk:SnowInk(school));
        }
        string flow=nightRanks[FlowIndex]>0?"   ·   流泉：每层 E 加伤 8":"";
        // Flow is a legacy inset. Both offers can modify E on a return run;
        // keep that inset in the footer so it cannot erase the other preview.
        if(preview && OffersTorrent)
        {
            int j=Array.IndexOf(nightOffers,FlowIndex);
            flow=$"   ·   待选 {j+1}  流泉："+NightOfferHint(j).Replace('\n','，');
        }
        Text("BloomLegacy").Text=$"飞剑   {NightRainBase} 伤害    /    {bloom.RainCooldown:0.##} 秒    /    范围 {bloom.RainRadius:0.0}{flow}\n"+
            $"{VowName(bloom.Opening)}   ·   余烬 {lineage.Ash}    ·    {lineage.Next}";
    }
}
