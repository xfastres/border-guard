using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Executed only by --road-check. The scripted and the human route both
    // use normal input, materialization, damage, and naturally spawned foes.
    void CheckGuard()
    {
        const float dt=1f/60;
        ResetSword();
        ClearField();
        Spawn(Enemy.Soldier);
        var f=foes.Single();
        var c=f.Blade ?? throw new InvalidOperationException("Missing soldier movement");
        f.Arrival=0;f.Life=1;f.Body.Show();f.Node.Show();
        var center=hero.Position;
        for(int d=0;d<16;d++)
        {
            float yaw=(4-d)*Mathf.Pi/8;
            var along=Flat(yaw);
            f.Angle=c.Yaw=yaw;f.Position=center;
            c.Heading=d;
            for(int k=0;k<16;k++)
            {
                c.Cell=k;
                Array.Clear(c.Planted);
                PaintGuard(f,c);
                var step=RaggedInk.Pose(d,k);
                var next=RaggedInk.Pose(d,(k+1)&15);
                Demand(!f.Body.FlipH && f.Body.Texture==soldiers[d/4] &&
                    f.Body.RegionRect==step.Tile,"wrong shoulder or cropped tile");
                for(int j=0;j<2;j++)
                {
                    if(step.Air[j]>.01f || next.Air[j]>.01f)continue;
                    var start=new Vector2(step.Feet[j*2],step.Feet[j*2+1]);
                    var finish=new Vector2(next.Feet[j*2],next.Feet[j*2+1]);
                    Demand((finish-start+new Vector2(along.X,along.Z*RimePitch)*4.1f).Length()<.032f,
                        "soldier planted foot stepped with ground");
                }
            }
            c.Cell=29;
            PaintGuard(f,c);
            var idle=RaggedInk.Pose(d,c.Cell);
            Vector2 Click(Vector2 at)=>camera.UnprojectPosition(
                f.Body.ToGlobal(new V(at.X,-at.Y,0)*WindPixel));
            Demand(Aim(Click(idle.Heart))==f.Position,"guard chest not clickable");
            var margin=Click(Vector2.One-idle.Anchor);
            Demand(Aim(margin).DistanceTo(f.Position)>.42f,"empty guard tile attracted click");

            foreach(float bias in new[]{-.19f,.19f})
            foreach(bool inside in new[]{false,true})
            {
                hp=PlayerHealth;invulnerable=0;
                protection=Protection.None;
                f.ReleaseTime=f.Stun=f.Recoil=0;
                f.Angle=c.Yaw=yaw+bias;
                c.Cell=29;
                var forward=Flat(c.Yaw);
                hero.Position=center+forward*1.12f;
                BeginThreat(f,hero.Position,.52f);
                var original=f.Mark;
                if(!inside)hero.Position=center-forward*1.12f;
                int tick=0;
                bool held=false;
                while(f.Wind>0 && tick++<36)
                {
                    Advance(f,dt);
                    Demand(original==f.Mark && f.Position==center,"soldier shifted warning");
                    if(f.Wind>0)
                    {
                        Demand(c.Cell!=20 && hp==PlayerHealth,"early soldier strike");
                        held|=c.Cell==19;
                    }
                }
                PaintGuard(f,c);
                Demand(tick==32 && held && c.Cell==20 && c.Heading==d,"wrong soldier release");
                var mark=RaggedInk.Pose(c.Heading,c.Cell);
                var point=mark.Edge+mark.Anchor-mark.Tile.Size*.5f;
                var shifted=new V(point.X+f.Body.Offset.X,-point.Y+f.Body.Offset.Y,0)*WindPixel;
                var visible=camera.UnprojectPosition(f.Body.ToGlobal(shifted));
                var contact=original.Center+original.Forward*original.Radius+V.Up*(mark.Height*WindPixel);
                Demand(camera.UnprojectPosition(contact).DistanceTo(visible)<.002f*GetViewport().GetVisibleRect().Size.Y+.05f,
                    "soldier edge and radial contact disagree");
                float expected=inside?PlayerHealth-16:PlayerHealth;
                Demand(hp==expected,"soldier attack disagrees with floor");
                Advance(f,dt);
                Demand(hp==expected && c.Cell!=20,"double wound or held release");
            }
            foreach(int interrupted in new[]{19,41,44,20,45})
            {
                int dropped=GuardDrop(interrupted);
                for(int i=0;i<8;i++)
                {
                    Demand(dropped!=20,"interruption should not finish a live swing");
                    dropped=GuardDrop(dropped);
                }
                Demand(dropped==24,"unbounded interruption");
            }
        }
        GD.Print("GUARD PASS 16 headings, directional edge, click, 64 inside/outside, interrupted draw");
    }
}
