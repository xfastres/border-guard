using Godot;
using System;

namespace LingguanInk;

// Coordinates are foot anchors on the same ground plane as the character, not UI hit targets.
internal sealed record V12HomeSite(string Key, string Title, string Use, Vector2 Foot, Color Ink)
{
    public Vector2 Approach => Foot + Vector2.Down * 34;
}

internal sealed class V12HomeWalk
{
    internal static readonly V12HomeSite[] Sites = [
        new("library","藏经阁","给实战中发现的剑法命名，收入自己的剑谱",new(198,218),new("afc8a0")),
        new("dao","悟道台","研读真实战迹，从剑法中获得领悟",new(508,206),new("a4cbd5")),
        new("retreat","闭关室","修行或剑道各自突破；选择下次历练境域",new(823,218),new("b5a3c5")),
        new("forge","铸剑炉","给本命剑命名、淬炼，铭刻一种倾向",new(188,414),new("f4ae72")),
        new("pool","万剑池","调换辅剑，改变下次历练可唤醒的剑群",new(510,408),new("76c6bc")),
        new("arena","演武场","在实战规则的演武场练习回剑、改向与联动",new(832,414),new("c8ad83")),
        new("gate","山门","携带有限的出发配置，下山历练",new(510,576),new("d8bd7c"))
    ];
    public Vector2 Feet { get; private set; } = new(510,500);
    public Vector2 Velocity { get; private set; }
    public float WalkPhase { get; private set; }
    public float Facing { get; private set; } = -Mathf.Pi / 2f;
    public bool Walking => Velocity.LengthSquared() > 36;
    public V12HomeSite? Near()
    {
        V12HomeSite? best=null; float d=70*70;
        foreach(var s in Sites)
        {
            // The gate opens inward onto the court; it can be reached from the northern steps.
            Vector2 p = s.Key=="gate" ? s.Foot+Vector2.Up*12 : s.Approach;
            float v = Feet.DistanceSquaredTo(p);
            if(v<=d){best=s; d=v;}
        }
        return best;
    }
    public void Stop() => Velocity=Vector2.Zero;
    internal static bool Walkable(Vector2 p)
    {
        if(p.X < 65 || p.X>950 || p.Y < 145 || p.Y>590) return false;
        foreach(var site in Sites)
        {
            if(site.Key=="gate") continue;
            var d=(p-(site.Foot+Vector2.Up*21))/new Vector2(65,34);
            if(d.LengthSquared()<1) return false;
        }
        return true;
    }
    public void Advance(Vector2 input,float dt)
    {
        if(!float.IsFinite(dt) || !input.IsFinite() || dt<=0) return;
        dt=Mathf.Min(dt,.15f); // UI/OS returning from suspension cannot tunnel through a structure.
        int steps=Math.Max(1,Mathf.CeilToInt(dt*60)); float slice=dt/steps;
        for(int i=0;i<steps;i++)
        {
            var intent=input.LimitLength(); var delta=Velocity.MoveToward(intent*245f,(intent.LengthSquared()>.01f?1200f:1550f)*slice)*slice;
            var before=Feet;
            if(Walkable(Feet+new Vector2(delta.X,0))) Feet+=new Vector2(delta.X,0);
            if(Walkable(Feet+new Vector2(0,delta.Y))) Feet+=new Vector2(0,delta.Y);
            Velocity=(Feet-before)/slice;
            if(Walking){ WalkPhase+=Feet.DistanceTo(before)*.047f; Facing=Mathf.LerpAngle(Facing,Velocity.Angle(),Mathf.Min(1,13*slice)); }
        }
    }
}
