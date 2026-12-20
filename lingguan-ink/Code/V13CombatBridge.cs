using System;
using Godot;

namespace LingguanInk;

public sealed partial class CombatSimulation
{
    internal V13Arena? V13ProofArena;
    internal bool V13Dash(Vector2 ray)
    {
        var h=World.Hero;
        if(h.DashCooldown>0||h.DashTimer>0)return false;
        ArmCounterDodge();
        h.DashTimer=V12DashDuration;h.DashCooldown=h.DashMaxCooldown*h.CooldownMult;
        h.DashDir=ray.IsZeroApprox()?h.AimDir:ray.Normalized();
        h.AimDir=h.DashDir;
        h.InvulnTimer=Math.Max(h.InvulnTimer,V12DashInvulnerability);
        h.Squash=.76f;World.EmitAudio("dash");return true;
    }
    internal EnemyState V13Spawn(EnemyKind kind,Vector2 pos)
    {
        var e=CreateEnemy(kind,pos);World.Enemies.Add(e);return e;
    }
    internal void V13Pose(Vector2 dir,float seconds)
    {
        if(!dir.IsZeroApprox())World.Hero.AimDir=dir.Normalized();
        World.Hero.AttackAnimDuration=World.Hero.AttackAnimTimer=Math.Clamp(seconds,.04f,.65f);
        World.Hero.SwingKind=0;
    }
    internal void V13UseCounter(Vector2 dir)
    {
        World.Hero.AimDir=dir;
        UseCounterIfReady(false);
    }
    internal bool V13Hit(EnemyState e,float dmg,Vector2 dir,ActionSlot slot,bool gain)
    {
        if(!float.IsFinite(dmg)||dmg<=0)return false;
        var source=gain?(slot switch
        {
            ActionSlot.Light=>HitSource.Light,ActionSlot.Heavy=>HitSource.Heavy,ActionSlot.Dash=>HitSource.Step,
            ActionSlot.Flying=>HitSource.Flying,_=>HitSource.Ult
        }):slot==ActionSlot.Ultimate?HitSource.Ult:HitSource.Burn;
        float old=e.StaggerTimer, before=e.Hp, intent=World.Hero.Intent;
        var p=gain?dir*(slot==ActionSlot.Heavy?175f:90f):Vector2.Zero;
        DamageEnemy(e,dmg,p,dir.Angle(),Array.Empty<SwordSchool>(),gain,false,source);
        if(!gain&&!e.Dead)e.StaggerTimer=old;
        if(!gain)World.Hero.Intent=intent;
        return before>0 && e.Hp<before;
    }
}
