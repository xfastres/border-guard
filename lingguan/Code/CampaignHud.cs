using Godot;
using V=Godot.Vector3;

public partial class Game
{
    string CampaignTravel(V feet,bool near)
    {
        if(SnowForkText(feet,near) is {Length:>0} fork)return fork;
        string way=near?"已抵":$"向{RoadBearing(Waypoint-feet)}";
        var next=Pilgrimage[DestinationBattle-1];
        if(road==Road.Decision)
        {
            if(SnowSlice)return SnowRoadChoice();
            if(CampaignBattle==2)return "F  选诀    /    Enter  饮茶，不取诀";
            if(CampaignBattle==15)return "F  选诀   /   Enter  歇脚    ·    过楼选闸，决定双阙退路";
            if(CampaignBattle==16 && TideSign>0)return "赏银 +12    ·    F  选诀   /   Enter  歇脚赶路";
            string verb=OffersTorrent?"F  查看流泉":"F  选诀";
            return $"{verb}    ·    Enter  歇脚不取诀    /    {way}  {next.Title}";
        }
        if(road==Road.Crossing)
            return $"{way}过门  ·  {CampaignNames[CampaignRegion+1]}    /    落闸后无法折返";
        if(ChoosingCanal)
        {
            if(!near || roadAge<12 || campaignSignal>0)return "上 北闸断末援   /   下 南闸多战赏12银    ·    入闸按 F";
            return NearestBank(feet)<0?"F  开北闸    ·    截断末援，双阙退上岸":"F  开南闸    ·    多战五敌赏12银，双阙退下岸";
        }
        if(road==Road.Arch && CampaignBattle==20)
            return near && campaignSignal<=0?$"F  挑战镇潮将    ·    回潮可退{OpenBank}":$"{way}  双阙    ·    {OpenBank}踏印挑战";
        if(road==Road.Arch)return near?"F  /  Enter    挑战血狱鬼将":$"{way}  {next.Title}    ·    踏印后按 F 挑战";
        return near?"剑印已亮    ·    准备迎敌":$"{way}  {next.Title}    ·    踏印迎敌";
    }

    string CampaignVictory=>SnowSlice?"霜关雪霁":"三关雪霁";

    void CampaignReadout()
    {
        if(SnowSlice)InstallSnowBook();
        var here=Pilgrimage[CampaignBattle-1];
        bool end=phase==Phase.End;
        Text("Chapter").Text=end?(won?CampaignVictory:"剑折关前"):
            ResumingRoad?$"续行  ·  {CampaignTitle}":CampaignTitle;
        string status=DeparturePending?"启程":end?$"斩妖 {kills}":road switch {
            Road.Decision or Road.Bargain=>"战后",
            Road.Crossing=>"出关",
            Road.Approach or Road.Arch=>"前往",
            _=>LastBand>0?$"{band+1}/{LastBand+1} 阵  余{foes.Count}":
                foes.Count>0?$"余敌 {foes.Count}":"已破"
        };
        Text("WaveText").Text=$"{CampaignBattle:00} / {CampaignLength}  ·  {here.Title}  ·  {status}";
        if(road==Road.General)Text("BossName").Text=CampaignRegion switch {
            0=>"守门    ·    血狱鬼将",1=>"双阙    ·    镇潮将",_=>"王座    ·    血狱鬼将"
        };
        string guard=invulnerable>0 && protection!=Protection.Wound
            ?(protection==Protection.Dodge?"\n闪避":"\n万剑"):"";
        string bank=CampaignRegion==1 && TideSign!=0 && !end && road!=Road.Crossing
            ?$"\n双阙退路 · {OpenBank}":"";
        Text("Buffs").Text=BuildStatus+bank+guard+campaignSaveWarning;
        if(Travelling)TravelHint(hero.Position);
        else if(TideBreach)Text("Notice").Text="潮甲已破    ·    追身连斩";
        else if(TideRising)Text("Notice").Text=hero.Position.Z*TideSign>=CanalBankZ
            ?"已离回潮    ·    浪退后还击":$"回潮    ·    退至{OpenBank}，或迎浪闪避破甲";
        else Text("Notice").Text=phase==Phase.Battle?CombatNotice():"";
        // The prompt owns only the caption. Keep the foot target live while moving.
        if(restartDeadline>Godot.Time.GetTicksMsec() && (!SnowSlice || !ThreatAtFeet()))
            Text("Notice").Text="再按 R 放弃本局    ·    局外传承保留";
    }

    string CombatNotice()
    {
        string threat=OpeningDanger();
        if(threat.Length>0)return threat;
        if(CampaignBattle==2 && contractOpen && courier is { } lamp)
        {
            if(noticeTicks>0)return noticeLine; // preserve a setting or a reward after higher-priority danger
            return ThreatAtFeet()?"":$"可选：向{RoadBearing(lamp.Position-hero.Position)}先斩灯使，赏银 8";
        }
        if(contractOpen && ContractText() is {Length:>0} pact)return pact;
        return noticeTicks>0?noticeLine:OpeningAction();
    }

    void ShowSettlement()
    {
        string outcome=won?CampaignVictory:"剑折"+Pilgrimage[CampaignBattle-1].Title;
        string fork=SnowRouteLabel.Length>0?" · "+SnowRouteLabel:"";
        Text("DraftHint").Text=$"{CampaignTitle}{fork}   ·   第 {CampaignBattle} 战    /    斩妖 {kills}    /    余银 {gold}    /    {roadClock:0} 秒";
        if(bankedFrom is not { } before)
        {
            Text("DraftTitle").Text=outcome+"    ·    传承未保存";
            Text("DraftSub").Text="请检查存档或存储权限";
            return;
        }

        // Use the committed delta (including the cap); tapes never write a profile.
        string transient=LiveLineage?"":"    ·    未保存";
        Text("DraftTitle").Text=$"{outcome}    ·    余烬 +{lineage.Ash-before.Ash}   /   共 {lineage.Ash}{transient}";
        // A single victory can cross several thresholds. Show each just once.
        string[] benefits=["可立誓，第二战可选流泉","歇脚恢复 55","起行多 12 银","万剑回转加快"];
        Text("DraftSub").Text=before.Tier==lineage.Tier?lineage.Next:
            "新传承    ·    "+string.Join("   /   ",benefits[before.Tier..lineage.Tier]);
    }

    void CampaignPanel()
    {
        bool end=phase==Phase.End, opening=DeparturePending;
        Text("DraftSub").AddThemeFontSizeOverride("font_size",end?24:20);
        Text("DraftHint").AddThemeFontSizeOverride("font_size",end?20:18);
        if(end)ShowSettlement();
        else
        {
            string passage=AtThrone(CampaignBattle)?"  ·  已调息，步行过门":"";
            string at=ResumingRoad && phase==Phase.Draft?$"续行  ·  {Pilgrimage[CampaignBattle-1].Title}战后    /    ":"";
            Text("DraftTitle").Text=opening?"雪径启程 · 临关立誓":at+(NightOffersActive?NightNodeName:BuildDraftTitle);
            Text("DraftSub").Text=opening?$"传承余烬 {lineage.Ash}    ·    只改变本局万剑，不耗余烬":
                SnowSlice?SnowDraftPrompt():BuildPrompt+passage;
            Text("DraftHint").Text=opening?"数字键或点击立誓    ·    Enter  素行，无需立誓":CampaignBattle==1
                ?"数字键或点击选佩    ·    之后 F 选诀 / Enter  饮茶不取诀"
                :SnowSlice && CampaignBattle+1==SnowForkBattle
                    ?$"下战分路    ·    上 绕池三阵   /   下 破阵四阵，裂霜狼额外 +{SnowBounty} 银"
                :$"数字键或点击选择    ·    下战   {Pilgrimage[CampaignBattle].Title}   /   {Pilgrimage[CampaignBattle].Hint}";
        }
        for(int i=0;i<3;i++)
        {
            var card=Btn("Draft"+i);
            card.Visible=!end || i==1;
            card.Disabled=!end && !opening && !BuildAvailable(i);
            card.Modulate=card.Disabled?new Color(.73f,.75f,.74f):Colors.White;
            // 16 full-width glyphs fit the printed section without scaling
            // the directional seal or letting text move the button hit box.
            card.OffsetLeft=320*i;card.OffsetRight=320*i+304;
            card.AddThemeFontSizeOverride("font_size",end?20:17);
            var rune=Ui<TextureRect>("Rune"+i);
            if(SnowSlice)rune.Modulate=Colors.White;
            rune.OffsetLeft=91;rune.OffsetRight=213;
            var rule=card.GetNode<Control>("Rule");
            rule.OffsetLeft=47;rule.OffsetRight=257;
            Rune(i,end?4:opening?i==0?0:i==1?3:4:i==0?1:i==1?3:6);
            card.Text=opening?DepartureCard(i):end?$"重踏雪径   /   Enter\n{BuildStatus}\n行路印   {CampaignSeed}":BuildCard(i);
            if(SnowSlice && !end && !opening)SnowDraft(i,card);
        }
    }
}
