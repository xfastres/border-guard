using Godot;
using Vow=Bloom.Vow;
using V=Godot.Vector3;

public partial class Game
{
    Vow? pilotOpening;
    bool DeparturePending=>CampaignActive && phase==Phase.Departure;
    bool CanOfferDeparture=>bloom.Tier>=1 && (LiveLineage || campaignTape && pilotOpening.HasValue);

    static string VowName(Vow vow)=>vow switch
    {
        Vow.Focus=>"收锋",Vow.Spread=>"散锋",_=>"素行"
    };
    static string VowExchange(Vow vow)=>vow switch
    {
        Vow.Focus=>"近身重创",Vow.Spread=>"远扫群敌",_=>"不改变万剑"
    };
    string DepartureCard(int index)
    {
        var style=new Bloom(bloom.Tier,(Vow)index);
        string effect=style.Opening switch
        {
            Vow.Focus=>"贴近强敌再放剑",Vow.Spread=>"拉开距离，一剑扫群",_=>"直接启程，不立誓"
        };
        return $"{index+1}  {VowName(style.Opening)}\n万剑 {style.RainDamage} 伤 · 范围 {style.RainRadius:0.0}\n{effect}";
    }
    string DepartureTip=>bloom.Opening switch
    {
        Vow.Focus=>"收锋    ·    贴近再按 E    ·    万剑更重，扫不到远敌",
        Vow.Spread=>"散锋    ·    敌群分散时按 E    ·    万剑扫得更远，单敌更难击倒",
        _=>"WASD  移动    J  连斩    K  重击    Space  闪避    E  万剑"
    };

    bool DepartureInput(Key key)
    {
        int index=key==Key.Enter?(int)Vow.Plain:(int)key-(int)Key.Key1;
        ChooseDeparture(index);
        return true; // no fighting, confirmation echo or silent reroll here
    }
    void ChooseDeparture(int index)
    {
        if(!DeparturePending || paused || (uint)index>2 ||
           !Bloom.AllowsVow(bloom.Tier,(Vow)index))return;
        bloom=new Bloom(bloom.Tier,(Vow)index);
        CampaignRecord("vow-"+bloom.Opening.ToString().ToLowerInvariant());
        DepartCampaign(); // the first committed snapshot includes this choice
    }

    void VowBrushRim(V center)
    {
        if(bloom.Opening==Vow.Plain)return;
        float radius=bloom.RainRadius;
        bool Contested()=>foes.Any(f=>f.Hp>0 && f.Wind>0 && f.Mark.Center.DistanceSquaredTo(center)<
            (radius+f.Mark.Radius)*(radius+f.Mark.Radius));
        if(Contested())return;
        bool focused=bloom.Opening==Vow.Focus;
        float size=focused?.36f:.43f;
        Color frost=focused?new Color(.74f,.87f,.78f,.58f):new Color(.54f,.76f,.87f,.55f);
        // Broken ink strokes mark the paid radius immediately on contact.
        // Leave the banks bare and let hostile shapes own a contested floor.
        bool Inside(float angle)
        {
            V p=center+Flat(angle)*radius;
            return p.DistanceSquaredTo(Limits(p))<.00001f;
        }
        for(int i=0;i<12;i++)
        {
            float heading=Mathf.Tau*i/12;
            if(!Inside(heading) || !Inside(heading+size*.5f) || !Inside(heading+size))continue;
            var rim=Band(center+V.Up*.022f,radius,heading,size,focused?.105f:.070f,frost);
            rim.Name="VowBrush";
            if(rim.Mesh.SurfaceGetMaterial(0) is BaseMaterial3D material)material.RenderPriority=-2;
            var fade=FadeTransient(rim);
            Animate(rim,.19f,t=>
            {
                fade.Set(Mathf.SmoothStep(.04f,1f,t));
                if(rim.Visible && Contested())rim.Hide();
            });
        }
    }
}
