using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Only --road-check invokes this harness. Neither recorded road nor
    // human movement can set a monster's position, health or release time.
    void CheckWolf()
    {
        const float dt=1/60f;
        ResetSword();
        ClearField();
        Spawn(Enemy.Wolf);
        var f=foes.Single();
        var clip=f.Coat ?? throw new InvalidOperationException("Missing wolf movement rig");
        f.Arrival=0;f.Life=1;f.Body.Show();f.Node.Show();
        var center=hero.Position;
        for(int d=0;d<16;d++)
        {
            var yaw=(4-d)*(MathF.PI/8);
            var axis=Flat(yaw);
            f.Angle=clip.Yaw=yaw;f.Position=center;
            clip.Heading=d;
            for(int k=0;k<16;k++)
            {
                Array.Clear(clip.Planted);
                clip.Cell=k;
                PaintWolf(f,clip);
                int q=(d&3)*36+k;
                var rect=f.Body.RegionRect;
                Demand(!f.Body.FlipH && f.Body.Texture==houndPages[d/4] &&
                    rect.Position==new Vector2(q%12*144,q/12*144),"wrong wolf heading or pose");
                var mark=WolfGlyphs.Poses[d][k];
                var next=WolfGlyphs.Poses[d][(k+1)%16];
                void Weight(Vector4 a,Vector4 b,int side,float start,float end)
                {
                    if(start>=.01f || end>=.01f)return;
                    var walked=new Vector2(b[side]-a[side],b[side+1]-a[side+1]);
                    var step=new Vector2(axis.X,axis.Z*RimePitch)*5.1f;
                    Demand((walked+step).Length()<.005f,"skidding wolf paw in "+d);
                }
                Weight(mark.Front,next.Front,0,mark.Lift.X,next.Lift.X);
                Weight(mark.Front,next.Front,2,mark.Lift.Y,next.Lift.Y);
                Weight(mark.Hind,next.Hind,0,mark.Lift.Z,next.Lift.Z);
                Weight(mark.Hind,next.Hind,2,mark.Lift.W,next.Lift.W);
            }

            // A transparent margin in the square tile must not redirect
            // a field press. The anatomical chest remains selectable.
            Vector2 Click(float x,float y)=>camera.UnprojectPosition(
                f.Body.ToGlobal(new V(x,-y,0)*WindPixel));
            Demand(Aim(Click(2,-14))==f.Position,"wolf torso missed");
            Demand(Aim(Click(42,-66)).DistanceTo(f.Position)>.5f,"empty wolf tile took focus");

            foreach(bool inside in new[]{false,true})
            {
                hp=PlayerHealth;invulnerable=0;
                protection=Protection.None;
                f.ReleaseTime=0;f.Pattern=0;f.Stun=0;f.Recoil=0;
                f.Angle=clip.Yaw=yaw;
                hero.Position=center+axis*1.14f;
                BeginThreat(f,hero.Position,.52f);
                var locked=f.Mark;
                if(!inside)hero.Position=center-axis*1.14f;
                int tick=0;
                bool prepared=false;
                while(f.Wind>0 && tick++<36)
                {
                    Advance(f,dt);
                    Demand(locked==f.Mark && f.Position==center,"wolf danger slid");
                    if(f.Wind>0)
                    {
                        Demand(hp==PlayerHealth && clip.Cell!=20,"early bite");
                        if(clip.Cell==34)prepared=true;
                    }
                }
                Demand(prepared && tick==32 && clip.Cell==20 &&
                    Flat(clip.Yaw).Dot(axis)>.999f,"takeoff and bite out of time");
                float expected=inside?PlayerHealth-16:PlayerHealth;
                Demand(hp==expected,"wolf warning lied");
                Advance(f,dt);
                Demand(hp==expected,"second bite from same warning");
            }
        }
        GD.Print("HOUND PASS 16 headings, support pairs, transparent aim, 32 inside/outside");
    }
}
