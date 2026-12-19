using Godot;

namespace LingguanInk;

public sealed partial class CombatSimulation
{
    // Reviewer opt-in. Never on by default, never used by damage volume or actor sorting.
    internal bool WardBodyContactTrial { get; set; }
    // The ink cloak is wide and the boots are low in this projection. This footprint
    // is separate from EnemyState.Radius: attack and counter reach keep their old rules.
    private static readonly Vector2 WardFootprint = new(56f,31f);

    private bool TryWardBodySlide(Vector2 from,Vector2 step,out Vector2 slid,out Vector2 outward)
    {
        slid=step;outward=default;
        if(!WardActive || World.ActiveBoss is not { Kind:EnemyKind.Boss, Dead:false } boss ||
           boss.ChargeTimer>0f || boss.TelegraphTimer>0f ||
           World.Hero.HurtFlashTimer>0f || World.Counter.Age>=0f)
            return false;
        // Sweep the proposed voluntary step in ellipse coordinates. No acceleration
        // change until the segment actually enters the footprint; tangent/away is free.
        var p=(from-boss.Pos)/WardFootprint;
        var v=step/WardFootprint;
        float c=p.LengthSquared()-1f, a=v.LengthSquared(), along=p.Dot(v);
        // Already inside from an intentional dash, recovery impulse, or just-locked
        // boss: don't eject or trap the hero. Once out, ordinary input cannot re-enter.
        if(c<-.004f || a<.00000001f || along>=0f)return false;
        float disc=along*along-a*c;
        if(disc<=0f)return false;
        float enter=Mathf.Max(0f,(-along-Mathf.Sqrt(disc))/a);
        if(enter>=1f)return false;
        outward=((p+v*enter)/WardFootprint).Normalized();
        float inward=Mathf.Min(0f,outward.Dot(step));
        if(inward>=0f){outward=default;return false;}
        // Keep motion before contact and remove only the inward part of what remains.
        slid=step-outward*(inward*(1f-enter));
        return true;
    }
}
