using System;
using Godot;

namespace LingguanInk;

public sealed partial class CombatSimulation
{
    // An earned formation can spend the same real dash as the player. Avoid committed
    // volumes, not hidden cooldown rolls. Choose the safest reachable endpoint; never
    // grant health, teleport, extend i-frames, or choose a target from outside the arena.
    private bool V12BuildEvade(out Vector2 target)
    {
        var origin=World.Hero.Pos;
        target=origin;
        float danger=V12DangerAt(origin);
        if(danger<1) return false;
        float best=danger;
        for(int i=0;i<8;i++)
        {
            var candidate=origin+Vector2.FromAngle(i*Mathf.Tau/8)*114f;
            float cost=V12DangerAt(candidate);
            if(cost+0.03f<best){ best=cost; target=candidate; }
        }
        return target!=origin;
    }

    private float V12DangerAt(Vector2 pos)
    {
        float danger=0;
        foreach(var e in World.Enemies)
        {
            if(e.Dead || e.Hp<=0) continue;
            var off=pos-e.Pos; float d=off.Length();
            if(d>540)continue;
            // Bodies contribute a gradient used to choose real gaps. An ordinary wisp
            // only asks for a dash if nearly touching, not whenever enemies are visible.
            if(d<100) danger+=.15f*(1-d/100);
            if(e.Kind==EnemyKind.Wisp && d<e.Radius+21 && e.AttackCooldown<.22f) danger+=1.15f;
            if(e.TelegraphTimer is >0 and <=.36f || e.ChargeTimer>0)
            {
                bool circle=e.Kind==EnemyKind.Brute || e.Kind==EnemyKind.Boss && e.BossPattern==1;
                if(circle)
                {
                    float radius=e.Kind==EnemyKind.Boss?195f:128f;
                    if(d<radius+14) danger+=2+(radius+14-d)/100f;
                }
                else
                {
                    var dir=(e.ChargeTimer>0?e.ChargeDir:e.Pos.DirectionTo(e.TelegraphTarget));
                    float along=off.Dot(dir),side=Mathf.Abs(off.Cross(dir));
                    if(along>=-15 && along<330 && side<e.Radius+35) danger+=2;
                }
            }
        }
        foreach(var shot in World.EnemyShots)
        {
            if(shot.Age>=shot.Duration)continue;
            var delta=pos-shot.Pos;
            float ahead=delta.Dot(shot.Dir);
            if(ahead>=-shot.Radius && ahead<=shot.Speed*.30f+shot.Radius &&
                Mathf.Abs(delta.Cross(shot.Dir))<=shot.Radius+16) danger+=2;
        }
        return danger;
    }
}
