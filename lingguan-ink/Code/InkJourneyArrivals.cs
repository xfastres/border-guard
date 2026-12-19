using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;
public readonly record struct JourneyArrival(int Due, Vector2 Position, Vector2 Seam, EnemyKind Kind, bool Guard, bool Beacon);
internal readonly record struct JourneyMarchGuard(Vector2 Facing,int Until);

public sealed partial class CombatSimulation
{
    private readonly List<JourneyArrival> _march = new(48);
    private readonly Dictionary<int,JourneyMarchGuard> _guards = new();
    public IReadOnlyList<JourneyArrival> JourneyMarch => _march;

    private void TickJourneyMarch()
    {
        var j=Journey!;
        for(int i=_march.Count-1;i>=0;i--)
        {
            var item=_march[i]; if(j.Ticks<item.Due)continue;
            _march.RemoveAt(i);var e=CreateEnemy(item.Kind,item.Position);
            if(item.Beacon)_beaconEnemy=e.Id;
            World.Enemies.Add(e);Meter.Spawned++;
            if(item.Guard)
            {
                var f=(World.Hero.Pos-e.Pos).Normalized();if(f==Vector2.Zero)f=Vector2.Left;
                _guards[e.Id]=new(f,j.Ticks+(j.Phase==JourneyPhase.Crest?192:153));
            }
        }
    }

    // A screened front can be flanked from spawn, broken by personal sword range or a heavy
    // wave, or simply waited out. It has ordinary HP and ordinary collision throughout.
    // A long-range auto-chain cannot erase all incoming columns in the same initial lotus.
    public bool TryJourneyGuard(EnemyState e,out Vector2 face)
    {
        face=Vector2.Zero;
        if(Journey is not {} j || !_guards.TryGetValue(e.Id,out var g))return false;
        if(j.Ticks>=g.Until)return false;
        var v=World.Hero.Pos-e.Pos;
        if(v.LengthSquared()<=178*178 || (v.LengthSquared()>1 && v.Normalized().Dot(g.Facing)<.42f))return false;
        face=g.Facing;return true;
    }
    private float JudgeMarchGuard(EnemyState e,float raw,HitSource source)
    {
        if(!_guards.ContainsKey(e.Id))return raw;
        if(!TryJourneyGuard(e,out _) || source is HitSource.Heavy or HitSource.Step)
        {
            _guards.Remove(e.Id);
            return raw;
        }
        e.HitFlashTimer=Math.Max(e.HitFlashTimer,.025f);
        return 0f;
    }
}
