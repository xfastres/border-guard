using System;
using Godot;

namespace LingguanInk;

public sealed partial class CombatSimulation
{
    internal const float V12DashDuration=.16f, V12DashInvulnerability=.24f, V12DashSpeed=1140f;
    internal const float V12WalkSpeed=385f;
    internal static float V12MoveBlend(float dt,bool moving) => 1f-Mathf.Exp(-(moving?19f:15f)*dt);

    // The same 60 Hz motor the blade command invokes. Forecast the complete dash
    // and the exposed coast, not the direction marker sent to the input dispatcher.
    private bool V12BuildEvade(Vector2 requestedMove,out Vector2 target)
    {
        var h=World.Hero;var origin=h.Pos;
        target=origin;
        float danger=V12DangerAt(origin);
        if(danger<1) return false;
        float best=danger;
        const float dt=1f/V12SessionClock.Hz;
        int dashSteps=Mathf.CeilToInt(V12DashDuration/dt);
        int firstExposed=Mathf.CeilToInt(V12DashInvulnerability/dt);
        int lastSample=firstExposed+9;
        bool moving=requestedMove.IsFinite()&&requestedMove.LengthSquared()>.01f;
        var desired=moving?requestedMove.Normalized()*V12WalkSpeed*h.MoveSpeedMult:Vector2.Zero;
        float blend=V12MoveBlend(dt,moving);
        for(int i=0;i<8;i++)
        {
            var dir=Vector2.FromAngle(i*Mathf.Tau/8);
            var velocity=dir*(V12DashSpeed*h.MoveSpeedMult);
            var pos=origin+velocity*(dashSteps*dt);
            float cost=0;
            for(int tick=dashSteps+1;tick<=lastSample;tick++)
            {
                var want=h.AttackAnimTimer-tick*dt>.04f ? desired*.62f : desired;
                velocity=velocity.Lerp(want,blend);
                pos+=velocity*dt;
                // The first tick with expired i-frames, then during braking. Catch
                // landing into a queued other attack while outrunning the first one.
                if(tick==firstExposed || tick==firstExposed+4 || tick==lastSample)
                    cost=Mathf.Max(cost,V12DangerAt(pos,tick*dt));
            }
            if(cost+.03f<best){best=cost;target=origin+dir*(V12DashSpeed*V12DashDuration*h.MoveSpeedMult);}
        }
        return target!=origin;
    }

    private float V12DangerAt(Vector2 pos,float horizon=0f)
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
            if(e.TelegraphTimer>0 && e.TelegraphTimer <= (horizon>0?horizon+.10f:.36f) || e.ChargeTimer>0)
            {
                bool circle=e.Kind==EnemyKind.Brute || e.Kind==EnemyKind.Boss && e.BossPattern==1;
                if(circle)
                {
                    // Prefer genuinely exiting a shown circle even when a very
                    // close attack might be survived with i-frames alone.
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
            if(shot.Age+horizon>=shot.Duration)continue;
            var delta=pos-(shot.Pos+shot.Dir*(shot.Speed*horizon));
            float ahead=delta.Dot(shot.Dir);
            if(ahead>=-shot.Radius && ahead<=shot.Speed*.30f+shot.Radius &&
                Mathf.Abs(delta.Cross(shot.Dir))<=shot.Radius+16) danger+=2;
        }
        return danger;
    }
}
