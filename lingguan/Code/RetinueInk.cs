using Godot;

public partial class Game
{
    Texture2D? wardenFolio, lanternFolio, wardenWalk;
    void OpenRetinue()
    {
        wardenFolio=GD.Load<Texture2D>("res://art/Retinue/assets/gate_warden.png");
        lanternFolio=GD.Load<Texture2D>("res://art/Retinue/assets/lantern_bearer.png");
        wardenWalk=GD.Load<Texture2D>("res://art/Retinue/Gait/assets/warden-stride.png");
        Demand(wardenWalk!=null && wardenWalk.GetWidth()==1024 && wardenWalk.GetHeight()==800,
            "articulated General gait cards missing or moved");
        Demand(wardenFolio!=null && wardenFolio.GetWidth()==690 && wardenFolio.GetHeight()==588 &&
            lanternFolio!=null && lanternFolio.GetWidth()==634 && lanternFolio.GetHeight()==610,
            "original retinue folios missing or moved");
    }

    void RetinueInk(Foe f)
    {
        var folio=f.Boss ? wardenFolio:f.Kind==Enemy.Mage ? lanternFolio:null;
        if(folio==null)return;
        f.Body.Texture=folio;
        // Only the origin of the atlas cell changes. The source-local shader
        // geometry, contact anchors, silhouette bounds and workflow stay put.
        f.Body.RegionRect=new Rect2(Vector2.Zero,f.Body.RegionRect.Size);
    }
}
