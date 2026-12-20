using Godot;
using System.Collections.Generic;
using Stake = LingguanInk.V13MingleiWire.Stake;

namespace LingguanInk;

// Rehearsal only. Stakes are thrown in the character's current aim direction,
// never selected individually or recalled to recover ammo.
internal sealed partial class V13Minglei(V13Arena arena) : V13Form(arena)
{
    internal const int Capacity = 6;
    internal const float Reach = 150f, LinkReach = 255f;
    private const float ImpactRadius = 30f, BurstRadius = 44f, BurstWidth = 19f;
    private readonly List<Stake> _stakes = new(Capacity);
    private readonly List<V13MingleiWire> _wires = new(9);
    private int _serial, _steps;
    internal int StakeCount => _stakes.Count;
    internal int LinkCount => _wires.Count;
    internal override int Objects => StakeCount + LinkCount;
    internal int CrossHits { get; private set; }
    internal int PlacementHits { get; private set; }
    internal int DetachedDeployments { get; private set; }
    internal int DetachedImmediateHits { get; private set; }
    internal int BurstHits { get; private set; }
    internal int ReplacedOldest { get; private set; }
    internal int LastConsumedStakes { get; private set; }
    internal int LastConsumedLinks { get; private set; }
    internal int FireReactions { get; private set; }
    internal Vector2 LastStakePosition => StakeCount > 0 ? _stakes[^1].Pos : A.Hero.Pos;
    private const V13School School = V13School.Minglei;

    internal override bool Act(ActionSlot slot, V13Gesture edge, Vector2 dir)
    {
        dir = dir.LengthSquared() > .0001f ? dir.Normalized() : A.Hero.AimDir.Normalized();
        if (dir.IsZeroApprox()) dir = Vector2.Right;
        if (slot == ActionSlot.Light)
        {
            if (edge == V13Gesture.Release || !A.Ready(slot)) return false;
            Vector2 pos = A.Hero.Pos + dir * Reach;
            bool detached = StakeCount != 0;
            foreach (var s in _stakes)
                if (s.Pos.DistanceSquaredTo(pos) <= LinkReach * LinkReach) { detached = false; break; }
            if (detached) DetachedDeployments++;
            int before = PlacementHits;
            Plant(pos, slot);
            for (int i = A.World.Enemies.Count - 1; i >= 0; --i)
            {
                var e = A.World.Enemies[i];
                if (!e.Dead && InCircle(e, pos, ImpactRadius) && A.Hit(e, 19f, dir, slot)) PlacementHits++;
            }
            if (detached && PlacementHits > before) DetachedImmediateHits++;
            A.Pose(dir, .13f); A.Ring(pos, ImpactRadius, .13f, School);
            A.Lock(slot, .34f);
            return true;
        }
        if (edge != V13Gesture.Press) return false;
        if (slot == ActionSlot.Heavy)
        {
            if (StakeCount == 0 || !A.Ready(slot)) return false; // no source, no payment
            Burst(dir);
            return true;
        }
        return !A.ModeB && Advanced(slot, dir);
    }

    private Stake Plant(Vector2 pos, ActionSlot source)
    {
        // Refresh a near-identical location instead of manufacturing stacked
        // charges. In a dense net, the nearest old peg is replaced silently.
        int near = -1;
        float overlap = 20 * 20;
        for (int i = 0; i < StakeCount; i++)
        {
            float d = _stakes[i].Pos.DistanceSquaredTo(pos);
            if (d <= overlap) { near = i; overlap = d; }
        }
        if (near >= 0) Drop(near);
        else if (StakeCount >= Capacity) { Drop(0); ReplacedOldest++; }

        var s = new Stake(++_serial, pos, source);
        Stake? nearest = null;
        float max2 = LinkReach * LinkReach;
        foreach (var other in _stakes)
        {
            float d = other.Pos.DistanceSquaredTo(pos);
            if (d <= max2) { nearest = other; max2 = d; }
        }
        _stakes.Add(s);
        if (nearest.HasValue) Link(nearest.Value, s);
        return s;
    }

    private void Link(Stake a, Stake b)
    {
        foreach (var w in _wires)
            if ((w.From.Serial == a.Serial && w.To.Serial == b.Serial) ||
                (w.From.Serial == b.Serial && w.To.Serial == a.Serial)) return;
        var wire = new V13MingleiWire(a, b);
        // Seed at actual creation time: creating a wire under a motionless foe
        // is not a hit, but its movement during this first step must count.
        foreach (var foe in A.World.Enemies)
            if (!foe.Dead) wire.Observe(foe.Id, foe.Pos, _steps);
        _wires.Add(wire);
    }

    private void Drop(int i)
    {
        int serial = _stakes[i].Serial;
        for (int j = LinkCount - 1; j >= 0; j--)
            if (_wires[j].From.Serial == serial || _wires[j].To.Serial == serial) _wires.RemoveAt(j);
        _stakes.RemoveAt(i);
    }

    internal override void Remove(ActionSlot slot)
    {
        for (int i = StakeCount - 1; i >= 0; i--)
            if (_stakes[i].Source == slot) Drop(i);
    }

    internal override void Tick(float dt)
    {
        if (dt <= 0 || LinkCount == 0) return;
        _steps++;
        for (int i = A.World.Enemies.Count - 1; i >= 0; i--)
        {
            var e = A.World.Enemies[i];
            if (e.Dead) continue;
            V13MingleiWire? first = null;
            foreach (var wire in _wires)
                if (wire.Observe(e.Id, e.Pos, _steps)) first ??= wire;
            if (first == null) continue;
            var dir = (first.To.Pos-first.From.Pos).Normalized().Orthogonal();
            if (dir.Dot(e.Vel) < 0) dir = -dir;
            if (A.Hit(e, 37, dir, first.To.Source, false))
            {
                e.StaggerTimer = Mathf.Max(e.StaggerTimer, .14f);
                first.Charged=true;
                CrossHits++;
                A.Stroke(first.From.Pos, first.To.Pos, 4, .12f, School);
            }
        }
        if ((_steps & 31) == 0)
            foreach (var wire in _wires) wire.Prune(_steps);
    }

    private static bool InCircle(EnemyState e, Vector2 pos, float radius)
    {
        float r = radius + e.Radius;
        return e.Pos.DistanceSquaredTo(pos) <= r * r;
    }

    private void Burst(Vector2 dir)
    {
        // One primary hit per target for this release even if several wires
        // overlap. A lone peg can burst locally; empty air cannot burst.
        LastConsumedStakes = StakeCount; LastConsumedLinks = LinkCount;
        int paidLinks=0;foreach(var w in _wires)if(w.Charged)paidLinks++;
        float power=LinkCount==0?26f:47f+17f*System.Math.Min(2,paidLinks);
        for (int i = A.World.Enemies.Count - 1; i >= 0; i--)
        {
            var e = A.World.Enemies[i];
            if (e.Dead) continue;
            bool inNet = false;
            foreach (var s in _stakes) if (InCircle(e, s.Pos, BurstRadius)) { inNet = true; break; }
            if (!inNet)
            {
                float r = e.Radius + BurstWidth;
                foreach (var w in _wires) if (w.DistanceSquared(e.Pos) <= r*r) { inNet = true; break; }
            }
            if (inNet && A.Hit(e, power, dir, ActionSlot.Heavy)) BurstHits++;
        }
        bool bridged = false;
        foreach (var w in _wires)
        {
            A.Stroke(w.From.Pos, w.To.Pos, BurstWidth*2, .18f, School);
            if (!bridged && A.BurnCrossing(w.From.Pos, w.To.Pos)) { bridged = true; FireReactions++; }
        }
        foreach (var s in _stakes) A.Ring(s.Pos, BurstRadius, .18f, School);
        _stakes.Clear(); _wires.Clear();
        A.Lock(ActionSlot.Heavy, .55f);
        A.Pose(dir, .16f);
    }

    internal override void Draw(CanvasItem canvas, bool mono)
    {
        Color wire = mono ? new Color(.77f,.77f,.77f,.66f) : new Color(.72f,.65f,.97f,.74f);
        Color peg = mono ? Colors.White : new Color(.91f,.86f,1);
        foreach (var w in _wires)
            canvas.DrawLine(w.From.Pos,w.To.Pos,w.Charged?(mono?new Color(.92f,.92f,.92f,.85f):new Color(.82f,.88f,1f,.88f)):wire,w.Charged?3.4f:2f,true);
        foreach (var s in _stakes)
        {
            var tip = s.Pos + new Vector2(0,-13);
            canvas.DrawLine(s.Pos+new Vector2(-4,-5), s.Pos, peg, 2f, true);
            canvas.DrawLine(s.Pos, tip, peg, 2.5f, true);
            canvas.DrawLine(s.Pos+new Vector2(4,-5), s.Pos, peg, 2f, true);
        }
    }
}
