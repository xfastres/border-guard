using Godot;
using V=Godot.Vector3;

public partial class Game
{
    ShaderMaterial? lane;
    // Set once on this HUD instance. The tower and SwordReview scenes keep
    // their own AtlasTexture; changing a shared subresource would leak across
    // instances or replace a live portrait with an unloaded legacy frame.
    void InstallPortrait()
    {
        var page=GD.Load<Texture2D>("res://art/Loom/Inkbrush/assets/Front.png")
            ?? throw new InvalidOperationException("Front page missing from release");
        var sealArt=GD.Load<Shader>("res://art/Loom/Medal.gdshader")
            ?? throw new InvalidOperationException("Hero portrait material missing");
        var image=Ui<TextureRect>("Portrait");
        var wash=new ShaderMaterial {Shader=sealArt};
        wash.SetShaderParameter("folio",page);
        image.Material=wash;
        image.Texture=page;
        Text("PlayerName").Text="云  澜";
    }

    void InstallTrade()
    {
        var emboss=GD.Load<Shader>("res://art/Loom/Locket.gdshader")
            ?? throw new InvalidOperationException("Locket ink missing");
        for(int i=0;i<3;i++)
        {
            var card=Btn("Draft"+i);
            const string theme="theme_override_styles/";
            var basis=(StyleBoxFlat)card.Get(theme+"normal").AsGodotObject()!;
            // After the first glance: rust for the offensive purchase,
            // cold jade for defence, and ink for keeping the purse.
            // These tones are categories, not an auto-selected purchase.
            var paper=new Color(i==0?"442b26":i==1?"253b3e":"242f36");
            var line=new Color(i==0?"b27954":i==1?"7aa5a1":"7d8990");
            StyleBoxFlat Coat(Color background,Color border)
            {
                var skin=(StyleBoxFlat)basis.Duplicate();
                skin.BgColor=background;
                skin.BorderColor=border;
                skin.ShadowColor=new Color("111719");
                skin.ShadowSize=7;
                return skin;
            }
            var lit=Coat(paper.Lightened(.13f),line.Lightened(.23f));
            card.Set(theme+"normal",Coat(paper,line));
            card.Set(theme+"hover",lit);
            card.Set(theme+"pressed",lit);
            card.Set(theme+"hover_pressed",lit);
            card.Set(theme+"disabled",Coat(paper.Darkened(.29f),line.Darkened(.37f)));
            if(i<2)Ui<TextureRect>("Rune"+i).Material=new ShaderMaterial { Shader=emboss };
        }
    }

    void DressRoad(ShaderMaterial paving)
    {
        lane=paving;
        var slate=GD.Load<Texture2D>("res://art/Citadel/Slate.png")
            ?? throw new InvalidOperationException("Road stone not exported");
        paving.Shader=GD.Load<Shader>("res://art/Sword16/Frontier.gdshader");
        var seals=GD.Load<Texture2D>("res://art/Frost/Runes.png")
            ?? throw new InvalidOperationException("Road seals missing from release");
        paving.SetShaderParameter("runes",seals);
        paving.SetShaderParameter("stall",new Vector2(Inn.X,Inn.Z));
        paving.SetShaderParameter("reach",RoadReach);
        paving.SetShaderParameter("court_half",CourtHalf);
        paving.SetShaderParameter("slate",slate);
        paving.SetShaderParameter("pine",GD.Load<Texture2D>("res://art/pine.png"));
        var patina=new ShaderMaterial {Shader=GD.Load<Shader>("res://art/Sword16/Weathered.gdshader")};
        patina.SetShaderParameter("slate",slate);
        roadRelief=patina;
        int checkedProps=0, drifts=0;
        void Set(string shape,float x,float z,float size=1f,float angle=0,float height=0)
        {
            var mesh=GD.Load<Mesh>("res://art/Citadel/"+shape+".res")
                ?? throw new InvalidOperationException("Missing court mesh "+shape);
            var prop=new MeshInstance3D {
                Mesh=mesh, MaterialOverride=patina, Position=new V(x,height,z),
                Rotation=new V(0,angle,0),
                // Fallen pigment sits above the stone and below the first
                // telegraph plane. A full-height leaf writes opaque depth
                // into both the warning edge and the moving foot shadows.
                Scale=shape=="RedMapleDrift"?new V(size,.07f,size):V.One*size
            };
            // Only exterior relief changes by district. Keep the visible
            // stone lip and the collision footprint at the same world seam.
            if(shape=="Balustrade")
            {
                if(x==-16f && z<0)brokenWall=prop;
                if(x==8f)sluiceBanks.Add(prop);
            }
            // Clear the old fixtures with their bank. A lamp or a scatter
            // card left in this interval would float directly on the canal.
            else if(x>=8f && x<16f)sluiceBanks.Add(prop);
            AddChild(prop);
            if(!swordVerifying)return;
            CheckRoadRelief(prop,shape);
            checkedProps++;
            if(shape=="RedMapleDrift")drifts++;
        }
        // The stone seam owns Limits(), even in the foreground. At 62°
        // a relief of height h projects .5317*h north of its footprint:
        // pull the near rail back so its caps never mask a playable tell.
        for(int side=-1;side<=1;side+=2)
        {
            float south=side>0 ? .62f : 0;
            for(int k=-4;k<4;k++)Set("Balustrade",k*8f,side*6.12f+south);
            Set("Balustrade",side*20.46f,-6.12f,1.6075f,-Mathf.Pi*.5f);
        }
        // Three scenes within one walkable shot. Group objects rather than
        // lining them up like an array; the path remains empty of collision.
        foreach(var (x,z,m) in new[]{
            (-17.75f,-6.61f,.88f),(-10.92f,7.23f,.94f),(-2.4f,-6.61f,1.07f),
            (.88f,-6.61f,.70f),(8.62f,7.23f,.66f),(14.74f,-6.61f,1.08f),
            (18.55f,7.23f,.84f)})Set("FestivalLamp",x,z,m);
        foreach(var (x,z,m) in new[]{
            (-17.1f,-6.27f,.87f),(-4.81f,-6.42f,.78f),(8.31f,-6.27f,.70f),
            (16.64f,-6.27f,.96f)})
        {Set("Standard",x,z,m);Set("Pennon",x,z,m);}
        foreach(var (x,z,m) in new[]{
            (-18.65f,-6.74f,.76f),(-16.96f,-6.81f,.61f),(-10.32f,-6.67f,.93f),
            (-3.12f,7.36f,.92f),(7.49f,-6.74f,.79f),(9.05f,-6.89f,.68f),
            (18.77f,-6.80f,.89f)})Set("Debris",x,z,m);
        Set("Censer",-2.4f,-6.63f,1.03f);
        Set("Censer",17.92f,-6.63f,1.13f);
        Set("Censer",18.55f,7.53f,.96f);
        Set("Ascent",-2.4f,-6.33f,.78f);
        Set("WatchHall",-2.4f,-10.77f,.89f,0,1.64f);
        Set("WatchHall",13.4f,-10.46f,.88f);
        Set("VermilionBough",-13.75f,-9.23f,1.04f,-.45f);
        Set("VermilionBough",6.81f,10.81f,.91f,Mathf.Pi);
        Set("VermilionBough",16.87f,-9.36f,.78f,-.23f);
        foreach(var (x,z,m,a) in new[]{
            (-15.48f,5.59f,.46f,-.13f),(-8.54f,-6.03f,.47f,0f),
            (4.42f,-5.82f,.43f,.18f),(14.4f,6.17f,.52f,Mathf.Pi)})
            Set("RedMapleDrift",x,z,m,a,.0016f);
        InstallRoadBeacons(patina);
        if(swordVerifying)
        {
            Demand(checkedProps==53 && drifts==4,"incomplete road relief check");
            GD.Print($"LOOM COURT relief={checkedProps} drifts={drifts}");
        }
    }

    // --road-check only. The camera is orthographic, so world points
    // projected along the view ray share a screen position. Check the
    // loaded triangles, not just the mesh pivot or a guessed box.
    void CheckRoadRelief(MeshInstance3D prop,string shape)
    {
        var ray=camera.GlobalBasis.Z;
        var limit=Limits(new V(100,0,100));
        var vertices=prop.Mesh.GetFaces();
        Demand(vertices.Length>0 && ray.Y>.8f,"missing relief or wrong road camera");
        float left=float.MaxValue, top=float.MaxValue, right=float.MinValue, bottom=float.MinValue;
        float low=float.MaxValue, high=float.MinValue;
        var transform=prop.Transform;
        foreach(var vertex in vertices)
        {
            var p=transform*vertex;
            low=Math.Min(low,p.Y);
            high=Math.Max(high,p.Y);
            // Feedback.Warn places the original footprint at Y=.010.
            p-=ray*((p.Y-.010f)/ray.Y);
            left=Math.Min(left,p.X);right=Math.Max(right,p.X);
            top=Math.Min(top,p.Z);bottom=Math.Max(bottom,p.Z);
        }
        if(shape=="RedMapleDrift")
            Demand(low>.002f && high<.008f,"fallen leaves cut through the road or the original warning");
        else
            Demand(left>limit.X+.015f || right< -limit.X-.015f ||
                top>limit.Z+.015f || bottom< -limit.Z-.015f,"scenery covers playable warning: "+shape);
    }

    void RoadMarker()
    {
        if(lane==null)return;
        PaintBloodPassage();
        // A setting toast has its own lifetime. Never let the interaction
        // text replacing it survive into the next pack or the shop.
        noticeTicks=0;
        Text("Notice").Text="";
        lane.SetShaderParameter("waypoint",new Vector2(Waypoint.X,Waypoint.Z));
        lane.SetShaderParameter("guided",Travelling?1f:0f);
        if(CampaignActive)
        {
            lane.SetShaderParameter("reach",MarkerReach);
            SetCanalChoice(ChoosingCanal);
            PaintSnowFork();
            if(ChoosingSnow)lane.SetShaderParameter("guided",0f);
            ResetCanalGuide();
        }
        lane.SetShaderParameter("seal_id",CampaignActive?CampaignSeal:road==Road.Stall?1f:road==Road.Approach?2f:road==Road.Arch?3f:0f);
        lane.SetShaderParameter("touching",0f);
    }

    static string RoadBearing(V delta)
    {
        float x=Math.Abs(delta.X), z=Math.Abs(delta.Z);
        const float diagonal=.41421356f; // tan(pi/8)
        string row=delta.X<0?"左":"右", col=delta.Z<0?"上":"下";
        return z<=x*diagonal?row:x<=z*diagonal?col:row+col;
    }

    void TravelHint(V feet)
    {
        if(!Travelling || lane==null)return;
        bool near=AtStop(feet);
        if(ChoosingCanal)lane.SetShaderParameter("waypoint",new Vector2(Waypoint.X,Waypoint.Z));
        lane.SetShaderParameter("walker",new Vector2(feet.X,feet.Z));
        lane.SetShaderParameter("touching",near?1f:0f);
        if(CampaignActive){Text("Notice").Text=CampaignTravel(feet,near);return;}
        string verb=road==Road.Stall?"选购玉佩":road==Road.Approach?"石径开战":"问剑鬼将";
        Text("Notice").Text=near?$"F   /   Enter      {verb}":$"向{RoadBearing(Waypoint-feet)}    ·    {verb}";
    }

    void FrostPanel()
    {
        Text("OptionsSub").Text="F2  剑影    F3  数字    F  交互    R  重开    F11  全屏";
        hud.GetNode<Control>("Screen/Wealth/Cash").Show();
        var menu=Ui<Control>("Draft");
        menu.Visible=!paused && (DeparturePending || phase is Phase.Draft or Phase.End);
        if(!menu.Visible)return;
        if(CampaignActive){CampaignPanel();return;}
        bool end=phase==Phase.End;
        Text("DraftTitle").Text=end?(won?"霜关雪霁":"剑修力竭"):"松风商队";
        Text("DraftSub").Text=end
            ?$"斩妖  {kills}     ·     {JewelName}     ·     触发  {jadeHits} 次     ·     余银  {gold} 两"
            :$"银两  {gold}     ·     只可系一枚玉佩    /    过关不再折返";
        Text("DraftHint").Text=end?"点击归途或按 Enter 再行一局":"数字键或点击选择   ·   购入即佩戴，余银计入结算";
        for(int i=0;i<3;i++)
        {
            var card=Btn("Draft"+i);
            card.Visible=!end||i==1;
            card.Disabled=!end && gold<(i==0?EchoCost:i==1?CounterCost:0);
            card.Modulate=card.Disabled?new Color(.65f,.68f,.67f):Colors.White;
            Rune(i,end?4:i==0?1:i==1?3:6);
            card.Text=end?$"归  途\n{Math.Max(0,hp):0} 气血   ·   {roadClock:0} 秒\n重新出发":i switch {
                0=>$"1   回锋佩    {EchoCost} 两\nK 重击或末斩命中\n{EchoDelay:0.00} 秒追斩  ·  {EchoHit}",
                1=>$"2   惊雪佩    {CounterCost} 两\nSpace 闪进敌招\n反击一次  ·  {CounterHit}",
                _=>$"3   素剑    不买\n不附加招式\n余银 {gold} 两计入结算" };
        }
    }
    void FrostReadout()
    {
        Text("Money").Text=$"{gold}  两";
        if(CampaignActive){CampaignReadout();return;}
        Text("Chapter").Text=road switch{
            Road.Watch=>"边关初雪", Road.Stall or Road.Bargain=>"松风驿",
            Road.Approach or Road.Escort=>"落枫石径", Road.Arch or Road.General=>"霜关残照",
            _=>won?"鬼将已破":"饮恨关前" };
        Text("WaveText").Text=phase==Phase.End?$"斩妖   {kills}":road==Road.General?"血狱鬼将":
            Travelling?StopName:phase==Phase.Draft?"行商":"余敌   "+foes.Count;
        string guard=invulnerable>0 && protection!=Protection.Wound
            ?(protection==Protection.Dodge?"闪避":"万剑"):"";
        Text("Buffs").Text=(jade!=Jade.None?JewelName+"    ":"")+guard;
        if(Travelling)TravelHint(hero.Position);
        else if(phase!=Phase.Battle || noticeTicks<=0)Text("Notice").Text="";
    }
}
