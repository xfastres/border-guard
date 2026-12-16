using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Only the first pair on Hunt Slope. The nearer wolf keeps its ordinary
    // bite. The farther one commits once, then rejoins the melee. Neither
    // has extra health, a second actor, a charge shield or a reserved hit.
    void ArmHunt()
    {
        var rear=foes.Where(f=>f.Ordinal<2 && f.Plan.Role==EnemyRole.Rime)
            .MaxBy(f=>f.Home.DistanceSquaredTo(hero.Position));
        if(rear==null)return;
        rear.Plan=rear.Plan with {RearCall=true};
        rear.Delay=.033f;
    }

    void BreakRift(Danger m)
    {
        Note(Cue.Claw);
        if(swordVerifying)return;
        var stroke=FrostCrack(m);
        Animate(stroke,.19f,t=>stroke.Transparency=t*t);
        if(!simple)
            Scatter(m.Center+m.Forward*(m.Radius*.58f),m.Forward,4,new Color("b5cad5"));
    }

    // One jagged line, on the contact frame only. Even with reduced FX the
    // fracture has a start at the wolf's feet and ends inside the locked tip.
    static MeshInstance3D FrostCrack(Danger m)
    {
        var mesh=new ImmediateMesh();
        var side=new V(-m.Forward.Z,0,m.Forward.X);
        mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip,Ink(Colors.White,false));
        for(int i=0;i<=24;i++)
        {
            float progress=i/24f;
            float weight=MathF.Sin(MathF.PI*progress);
            float width=(i%4==0?.115f:.044f)*weight;
            float bend=(MathF.Sin(i*2.52f)+MathF.Cos(i*1.16f))*.13f*weight;
            V axis=m.Forward*(.015f+(m.Radius-.03f)*progress)+V.Up*.033f;
            mesh.SurfaceSetColor(new Color("f0dec1"));
            mesh.SurfaceAddVertex(axis+side*(bend-width));
            mesh.SurfaceSetColor(new Color("a6d1df"));
            mesh.SurfaceAddVertex(axis+side*(bend+width));
        }
        mesh.SurfaceEnd();
        return new MeshInstance3D {Mesh=mesh, Position=m.Center, CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
    }
}
