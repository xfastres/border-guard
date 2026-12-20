using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

// Rehearsal only. One moving collision capsule per visible sheaf, never per
// illustrated blade. There is no remote cursor, anchor or finite light magazine.
internal sealed partial class V13Huifeng(V13Arena arena) : V13Form(arena)
{
    private sealed class Bundle
    {
        internal Vector2 P, Dir;
        internal float Left, HalfAxis, Radius, Power;
        internal int Blades;
        internal ActionSlot Source;
        internal bool Back, Recalled, Earned;
        internal readonly HashSet<int> Paid = new();
    }

    private readonly List<Bundle> _live = new(32);
    private readonly Stack<Bundle> _pool = new(32);
    private bool _firing;
    private const float Cadence = .23f, OutSpeed = 650f, BackSpeed = 850f;
    // Accepted-hit and physical trajectory counters; display count is deliberately distinct.
    internal int FlightsSent { get; private set; }
    internal int OutHits { get; private set; }
    internal int BackHits { get; private set; }
    internal int ActiveBundles => _live.Count;
    internal int DrawnBlades
    {
        get { int n=0; foreach (var b in _live) n += b.Blades; return n; }
    }
    internal override int Objects => _live.Count + (_tail.Count > 1 ? 1 : 0);

    internal override bool Act(ActionSlot slot, V13Gesture edge, Vector2 dir)
    {
        Vector2 aim = dir.LengthSquared() > .001f ? dir.Normalized() : A.Hero.AimDir;
        if (aim.LengthSquared() < .001f) aim = Vector2.Right;
        if (slot == ActionSlot.Light)
        {
            if (edge == V13Gesture.Release) { _firing=false; return false; }
            if (edge == V13Gesture.Press) _firing=true;
            if (!_firing || !A.Ready(slot)) return false;
            // Held samples current aim. It can neither duplicate a press nor
            // latch at zero, because only the shared slot timer gates this shot.
            int count = A.Mature ? 4 : 1;
            for (int i=0; i<count; i++)
            {
                float lane=i-(count-1)*.5f;
                Send(slot, aim.Rotated(lane*.103f), lane * 6f, 360f, A.Mature ? 9 : 2,
                     A.Mature ? 19f : 31f);
            }
            A.Lock(slot, Cadence);
            A.Pose(aim, .095f);
            FlightsSent++;
            return true;
        }
        if (edge != V13Gesture.Press) return false;
        if (slot == ActionSlot.Heavy)
        {
            if (!A.Ready(slot)) return false;
            bool recalled = false;
            foreach (var b in _live)
            {
                if (b.Back) continue; // Never reset a returning leg's receipt.
                Turn(b, true);
                recalled = true;
            }
            if (!recalled) return false; // no invisible parry, cost or timer
            // Recall also stops an active burst's remaining launch packets.
            _burstRemaining = 0;
            A.Lock(slot, .92f);
            A.Guard(.19f);
            A.Ring(A.Hero.Pos, 28f, .19f, V13School.Huifeng);
            return true;
        }
        return !A.ModeB && Advanced(slot, aim);
    }

    private void Send(ActionSlot source, Vector2 aim, float offset, float reach, int blades, float power)
    {
        var b = _pool.Count > 0 ? _pool.Pop() : new Bundle();
        b.Dir = aim;
        b.P = A.Hero.Pos + aim*14f + aim.Orthogonal()*offset;
        b.Left = reach; b.Blades = blades; b.Power = power; b.Source = source;
        b.HalfAxis = blades >= 5 ? 13f : 10f;
        b.Radius = blades >= 5 ? 11f : 6f;
        b.Back = b.Recalled = b.Earned = false;
        b.Paid.Clear();
        _live.Add(b);
    }

    private static void Turn(Bundle b, bool manual)
    {
        b.Back = true;
        b.Recalled = manual;
        b.Paid.Clear(); // exactly one new receipt per enemy for the entire return
    }

    internal override void Tick(float dt)
    {
        if (!(dt>0)) return;
        if (!A.ModeB) AdvanceAdvanced(dt);
        for (int i=_live.Count-1; i>=0; --i)
        {
            var b=_live[i];
            Vector2 start=b.P;
            float step;
            if (!b.Back)
            {
                step=Mathf.Min(b.Left, dt*(b.Source==ActionSlot.Ultimate ? 790f : OutSpeed));
                b.Left-=step;
            }
            else
            {
                // The destination is the *present* body every tick. Sidestepping
                // after the turnaround changes collision, not just the ribbon.
                var toHero=A.Hero.Pos-start;
                float distance=toHero.Length();
                if (distance>.001f) b.Dir=toHero/distance;
                step=Mathf.Min(distance, dt*(b.Recalled ? 1190f : BackSpeed));
            }
            b.P=start+b.Dir*step;
            if (step>.0001f)
            {
                var a=start-b.Dir*b.HalfAxis;
                var z=b.P+b.Dir*b.HalfAxis;
                foreach (var e in A.World.Enemies)
                {
                    if (e.Dead || e.Hp<=0 || b.Paid.Contains(e.Id) || !Touches(a,z,e.Pos,b.Radius+e.Radius))
                        continue;
                    var slot=b.Recalled ? ActionSlot.Heavy : b.Source;
                    float power=b.Recalled ? b.Power*1.25f : b.Power;
                    if (A.Hit(e,power,b.Dir,slot, b.Source!=ActionSlot.Ultimate))
                    {
                        b.Paid.Add(e.Id);
                        b.Earned=true;
                        if (b.Back) BackHits++; else OutHits++;
                    }
                }
            }
            if (!b.Back && b.Left<=.001f) Turn(b,false);
            else if (b.Back && b.P.DistanceSquaredTo(A.Hero.Pos)<.001f)
            {
                if (!A.ModeB && A.Form(ActionSlot.Ultimate)==V13School.Huifeng && b.Earned && b.Source!=ActionSlot.Ultimate && _stock.Count<MaxStock)
                    _stock.Add(new Charge(b.Source,b.Blades));
                Retire(i);
            }
        }
    }

    // A capsule swept forward by its axis. Draw() uses these identical endcaps
    // and radius; enemy body radius is the sole expansion of the drawn outline.
    private static bool Touches(Vector2 a, Vector2 z, Vector2 p, float r)
    {
        var line=z-a;
        float len=line.LengthSquared();
        float t=len>.0001f ? Mathf.Clamp((p-a).Dot(line)/len,0f,1f) : 0f;
        return p.DistanceSquaredTo(a+line*t)<=r*r;
    }

    private void Retire(int index)
    {
        var b=_live[index]; _live.RemoveAt(index); b.Paid.Clear(); _pool.Push(b);
    }

    // Focus/pause cancels buffered follow-up launch/input, not damage already
    // in flight. A new rehearsal gets a new arena; unmount cleans source objects.
    internal override void Cancel() { _burstRemaining=0; _firing=false; }
    internal override void Remove(ActionSlot slot)
    {
        if (slot==ActionSlot.Light) _firing=false;
        for (int i=_live.Count-1; i>=0; i--) if (_live[i].Source==slot) Retire(i);
        _stock.RemoveAll(charge=>charge.Source==slot);
        _burstRemaining=Math.Min(_burstRemaining,_stock.Count);
        if (slot==ActionSlot.Ultimate) { _burstRemaining=0; _stock.Clear(); }
        if (slot==ActionSlot.Dash) ClearTail();
    }
}
