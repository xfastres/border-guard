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

    // Let the W3 rear wolf spend its unsuccessful lunge in two or three
    // actual gait steps into the line it committed to. The hit footprint,
    // damage, rest and counter timer were already settled at release.
    bool MissedRiftStep(Foe f,float dt,out V stride)
    {
        stride=V.Zero;
        if(!f.Plan.RearCall || f.Pattern!=1 || f.Mark.RiftHalf<=0 || f.OpenTime<=0)return false;
        float spent=f.Intent.Rest-f.Delay;
        const float first=.11f,last=.54f;
        if(spent>=last)return false;
        float pace=5.31f*Mathf.SmoothStep(first,.20f,spent)*(1-Mathf.SmoothStep(.39f,last,spent));
        var direction=f.Mark.Forward;
        f.Angle=MathF.Atan2(direction.Z,direction.X);
        var before=f.Position;
        f.Position=Limits(before+direction*(pace*dt));
        stride=f.Position-before;
        return true;
    }

    void BreakRift(Danger m)
    {
        Note(Cue.Claw);
        if(swordVerifying)return;
        var stroke=FrostCrack(m);
        var fade=FadeTransient(stroke);
        Animate(stroke,.19f,t=>fade.Set(t*t));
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
