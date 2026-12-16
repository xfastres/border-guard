using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // The dry bank was chosen by walking in W16. Both sides are true mirrors.
    // The officer can follow a first stroke with the tide even if the hero
    // dashes far away, but can't drag that second footprint after them.
    bool TideBreach=>FloodGate && foes.Any(f=>f.Breached && f.Hp>0);
    bool TideRising=>FloodGate && foes.Any(f=>ReturningTide(f) && f.Hp>0);
    static bool ReturningTide(Foe f)=>f.Plan.Bank!=0 && (f.Pattern&1)!=0;
    static EnemyIntent TwinIntent(Foe f)
    {
        bool pressed=f.Hp<=f.Max*.5f;
        if(ReturningTide(f))
            return new(0,4.55f,Mathf.Pi,pressed?.95f:1.09f,1.16f);
        // The second pair swaps the tight opening for a broader shoulder.
        bool broad=(f.Pattern&2)!=0;
        return new(3.72f,broad?4.47f:4.17f,broad?1.35f:.82f,
            (broad?.88f:.76f)-(pressed?.07f:0),.40f);
    }

    // Release geometry is not a generic entire disc. Both the arc and its
    // straight, dry boundary are the very same chord as the warning and hit.
    MeshInstance3D TideRipple(Danger area)
    {
        float r=area.Radius,b=CanalBankZ;
        float arc=MathF.Acos(-b/r);
        var hue=new Color("ed9c66");
        var rim=Band(area.Center+V.Up*.038f,r,-area.Bank*Mathf.Pi*.5f-arc,2*arc,.081f,hue);
        var mesh=(ImmediateMesh)rim.Mesh;
        float half=MathF.Sqrt(r*r-b*b);
        mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip,mesh.SurfaceGetMaterial(0));
        for(int side=-1;side<=1;side+=2)
        {
            mesh.SurfaceSetColor(hue);
            mesh.SurfaceAddVertex(new V(half*side,0,b*area.Bank));
            mesh.SurfaceSetColor(new Color(hue,.22f));
            mesh.SurfaceAddVertex(new V(half*side,0,(b-.075f)*area.Bank));
        }
        mesh.SurfaceEnd();
        return rim;
    }
}
