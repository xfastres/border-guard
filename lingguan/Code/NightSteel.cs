using Godot;
using V=Godot.Vector3;

public partial class Game
{
    // Count the paid contact tick. These holds are local: no Engine.TimeScale,
    // no input freeze, no delay to a committed warning or its opening window.
    static int SnowHold(bool finish)=>finish?6:3;

    void SnowPaid(Foe f,Impact? attack)
    {
        if(attack!=null)
        {
            bool finish=attack==Heavy || sword.Rank==LastStroke;
            f.BraceRemaining=SnowHold(finish);
            TellSnow(finish?NightCue.Heavy:NightCue.Light,f);
        }
        if(f.Hp<=0)TellSnow(NightCue.Kill,f);
    }

    void ReleaseSnowBrace()
    {
        if(impactTicks>0)impactTicks--;
        foreach(var f in foes)if(f.BraceRemaining>0)f.BraceRemaining--;
    }

    V BladeCursor(Vector2 point)
    {
        V direct=hero.Position.DirectionTo(Aim(point));
        if(!SnowSlice)return direct;
        // Clicking a tall boss's head must not turn a retreating player
        // around. Honour the ground ray outside a small assistance cone.
        V ground=Ground(point)-hero.Position;
        ground.Y=0;
        return ground.LengthSquared()<=.0025f?look:SnowBearing(ground.Normalized(),direct);
    }

    static V SnowBearing(V intended,V selected)
        =>intended.Dot(selected)>=.9781476f?selected:intended; // 12 degrees

    // The root rides the weapon's *actual* draw-to-contact time, including
    // fractional carry into a linked cut. This does not extend the hitbox.
    void SnowDrive(LoomClock cut,float dt,V move)
    {
        if(!cut.Winding && !cut.Contact || move.Dot(facing)<-.15f)return;
        double at=loom!.Marks[cut.Rank-1].Contact;
        float length=cut.Heavy?.58f:cut.Rank switch {1=>.34f,2=>.39f,3=>.32f,_=>.52f};
        float Ease(double age)=>Mathf.SmoothStep(0,1,(float)(age/at));
        float step=length*(Ease(cut.Age)-(cut.Started?0:Ease(cut.Age-dt)));
        if(step<=0)return;
        var from=hero.Position;
        foreach(var f in foes)
        {
            if(f.Hp<=0 || f.Post.HasValue || f.Arrival>0)continue;
            V offset=f.Position-from;
            float along=offset.Dot(facing);
            if(along<=0)continue;
            float radius=Pad(f)+.39f;
            float chord=radius*radius-(offset.LengthSquared()-along*along);
            if(chord>0)step=Math.Min(step,along-MathF.Sqrt(chord));
            if(step<=0)return;
        }
        V to=Limits(from+facing*step);
        // Never drag a stationary player over a visible danger edge. A
        // deliberate movement command still moves normally before this.
        foreach(var f in foes)
            if(f.Hp>0 && f.Wind>0 && !f.Mark.Contains(from) && f.Mark.Contains(to))return;
        hero.Position=to;
    }
}
