using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // A signed displacement from the base camera, not an accumulated offset.
    // The strike takes one frame to arrive and makes one small return. Both
    // are locked to contact time, not to an unrelated global oscillator.
    Vector2 kickVector;
    float kickAge,kickSpan;
    static float ImpulseEnvelope(float t)
    {
        if(t>=1)return 0;
        if(t<.16f)return .72f+.28f*Mathf.SmoothStep(0,.16f,t);
        if(t<.52f)return 1-1.16f*Mathf.SmoothStep(.16f,.52f,t);
        return -.16f*(1-Mathf.SmoothStep(.52f,1,t));
    }

    void StartImpulse(V direction,float pixels,float duration)
    {
        if(simple || swordVerifying)return;
        var basis=camera.GlobalBasis;
        var v=new Vector2(direction.Dot(basis.X),direction.Dot(basis.Y));
        if(v.LengthSquared()<.0001f)v=new Vector2(0,-1);
        kickVector=v.Normalized()*(Mathf.Clamp(pixels,0,3.8f)*14f/720f);
        kickAge=0;kickSpan=duration;
        DriveImpulse(0);
    }
    void DriveImpulse(float dt)
    {
        if(kickSpan==0)return;
        kickAge+=dt;
        if(simple || kickAge>=kickSpan)
        {
            camera.HOffset=camera.VOffset=kickSpan=0;
            return;
        }
        float w=ImpulseEnvelope(kickAge/kickSpan);
        camera.HOffset=kickVector.X*w;
        camera.VOffset=kickVector.Y*w;
    }
    void ContactImpulse()
    {
        var k=stroke;
        float power=k.Heavy?3.25f:k.Final?2.85f:k.Rank==2?1.47f:k.Rank==3?1.1f:1.30f;
        bool warned=ThreatNear(k.Point);
        float gain=warned?.45f:k.Armour?1.12f:k.Count>1?1.08f:1f;
        var ray=hero.Position.DirectionTo(k.Point);
        if(ray.LengthSquared()<.0001f)ray=facing;
        StartImpulse(ray,power*gain,k.Final?.115f:.078f);
    }

    // Replace a pile of bright box particles with one fading, tapered cut
    // and a few splinters on the far side of the contact. Don't add a halo
    // to a miss, obscure a warning, or put another sword in the hero's hand.
    void WriteContact(V point,V normal,int rank,bool heavy,bool armour,bool warned,int ordinal)
    {
        if(effects.Count>=92)return;
        var basis=camera.GlobalBasis;
        bool finish=rank==4;
        float side=normal.X<0?-1:1;
        float tilt=rank switch {1=>.16f,2=>.97f,3=>-.39f,_=>-1.31f};
        var trace=basis.X*(MathF.Cos(tilt)*side)+basis.Y*MathF.Sin(tilt);
        var across=trace.Cross(basis.Z);
        var ray=normal.Slide(basis.Z).Normalized();
        if(ray.LengthSquared()<.001f)ray=trace;
        float width=warned?.47f:heavy?1.33f:finish?1.17f:rank==3?.86f:1f;
        var pigment=new Color(finish?"ffc07c":armour?"e4d6b4":rank==2?"9ae0db":"c0ddd7");
        var flare=Ink(Colors.White);
        flare.RenderPriority=5;
        flare.NoDepthTest=true;
        var mesh=new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles,flare);
        void Pin(V spot,Color hue,float alpha)
        {
            mesh.SurfaceSetColor(new Color(hue,alpha*(warned?.63f:1)));
            mesh.SurfaceAddVertex(spot*width);
        }
        void Cut(V root,V tangent,V axis,float depth,float length,float alpha)
        {
            Pin(root-axis*depth,Colors.White,alpha);
            Pin(root+axis*depth,pigment,alpha*.75f);
            Pin(root+tangent*length,pigment,.01f);
        }
        Cut(V.Zero,trace,across,.056f,.59f,.91f);
        Cut(V.Zero,-trace,across,.056f,.39f,.91f);
        if(!warned)
        {
            Cut(V.Zero,across,trace,.035f,.23f,.68f);
            int shards=finish?7:armour?5:3;
            for(int j=0;j<shards;j++)
            {
                float jitter=.5f+.5f*MathF.Sin(ordinal*2.84f+rank*3.47f+j*11.73f);
                float angle=-1.07f+2.14f*(j+.4f*jitter)/shards;
                var tangent=ray.Rotated(basis.Z,angle);
                Cut(tangent*(.09f+.15f*jitter),tangent,tangent.Cross(basis.Z),
                    .012f+.019f*jitter,.095f+.28f*jitter,.78f);
            }
        }
        mesh.SurfaceEnd();
        var mark=new MeshInstance3D
        {
            Mesh=mesh,Position=point,Scale=V.One*.78f,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        };
        Animate(mark,warned?.064f:finish?.143f:.097f,t=>{
            mark.Scale=V.One*(.78f+.56f*(1-(1-t)*(1-t)));
            mark.Position=point+ray*(.105f*t);
            flare.AlbedoColor=new Color(1,1,1,(1-t)*(1-t));
        });
    }
}
