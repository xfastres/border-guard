using Godot;

namespace LingguanInk;

// A guide to where the next recall would travel *right now*. It never moves the
// blade or predicts an enemy's future position; manual footwork changes both
// this direction and the real swept return. Choose one blade, never a web.
internal readonly record struct V12SwordLane(Vector2 Hand, Vector2 Tip, V12BladePhase Phase,
    int BladeId, float Remaining, int Crossing, Vector2 CrossingPoint)
{
    internal static V12Blade? Nearest(V12SwordRack rack,Vector2 hand,bool includeAnchors)
    {
        V12Blade? best=null;float nearest=float.PositiveInfinity;
        for(int i=0;i<rack.Capacity;i++)
        {
            var b=rack.Blades[i];
            if(b.Phase is not (V12BladePhase.Hover or V12BladePhase.Outgoing) &&
                !(includeAnchors&&b.Phase==V12BladePhase.Anchored))continue;
            float d=b.Pos.DistanceSquaredTo(hand);
            if(d<nearest){nearest=d;best=b;}
        }
        return best;
    }

    internal static bool TryRead(CombatSimulation sim,out V12SwordLane lane)
    {
        lane=default;V12Blade? picked=null;float nearest=float.PositiveInfinity;int priority=4;
        var hand=sim.World.Hero.Pos;var rack=sim.V12Swords;
        for(int i=0;i<rack.Capacity;i++)
        {
            var b=rack.Blades[i];
            if(b.Automatic || b.Phase==V12BladePhase.Ready)continue;
            float d=b.Pos.DistanceSquaredTo(hand);
            if(d<54f*54f)continue; // up close the physical sword/catch arc is a better sign
            int p=b.Phase switch {V12BladePhase.Returning=>0,V12BladePhase.Anchored=>2,_=>1};
            if(p>priority || p==priority && d>=nearest)continue;
            nearest=d;picked=b;priority=p;
        }
        if(picked==null)return false;
        Vector2 start=picked.Pos,segment=hand-start;
        int crossing=-1;float soonest=2f;
        var enemies=sim.World.Enemies;
        for(int i=0;i<enemies.Count;i++)
        {
            var e=enemies[i];
            if(e.Dead||e.Hp<=0 || picked.Phase==V12BladePhase.Returning && picked.Paid.Contains(e.Id))continue;
            if(!CombatSimulation.V12BladeEntry(start,segment,nearest,e.Pos,e.Radius+CombatSimulation.V12BladeRadius,out float t))continue;
            if(t<soonest || t==soonest && e.Id<crossing){crossing=e.Id;soonest=t;}
        }
        lane=new(hand,start,picked.Phase,picked.Id,Mathf.Sqrt(nearest),crossing,crossing<0?default:start+segment*soonest);
        return true;
    }
}
