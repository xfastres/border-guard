using System.Collections.Generic;
using Godot;

namespace LingguanInk;

internal sealed partial class V13Duanyue
{
    private bool _tracing;
    private Vector2 _traceFrom;
    private readonly HashSet<int> _traceHits = new();
    internal int TraceHits { get; private set; }
    internal const float HeavenCost = 55f;

    private bool Advanced(ActionSlot slot, Vector2 aim)
    {
        if (slot is not (ActionSlot.Flying or ActionSlot.Ultimate) || !A.Ready(slot)) return false;
        var from = A.Hero.Pos;
        switch (slot)
        {
            case ActionSlot.Flying:
                // A distinct committed advance. Don't drag the free dash trace over
                // a geometry segment belonging to a different movement.
                if (A.Hero.DashTimer > 0f || _tracing) return false;
                A.Lunge(aim, 184f);
                var to = A.Hero.Pos;
                if (from.DistanceSquaredTo(to) > .0001f)
                {
                    const float radius = 25f;
                    A.Line(from, to, radius, 61f, slot);
                    CapsuleOutline(from, to, radius, .19f);
                }
                A.Pose(aim, .19f);
                A.Lock(slot, 1.70f);
                return true;
            case ActionSlot.Ultimate:
                if (!A.Spend(HeavenCost)) return false;
                // One directed, finite corridor, not an untelegraphed screen-wide hit.
                var end = from + aim * 550f;
                const float halfWidth = 63f;
                A.Line(from, end, halfWidth, 182f, slot);
                CapsuleOutline(from, end, halfWidth, .25f);
                A.Pose(aim, .28f);
                A.Lock(slot, 3f);
                return true;
        }
        return false;
    }

    private void CapsuleOutline(Vector2 a, Vector2 z, float radius, float seconds)
    {
        var side = (z - a).Normalized().Orthogonal() * radius;
        A.Stroke(a + side, z + side, 2.5f, seconds);
        A.Stroke(a - side, z - side, 2.5f, seconds);
        // Godot Orthogonal() is clockwise in Cartesian axes. Draw the semicircle
        // opposite the travel vector at the origin, along travel at the tip.
        var axis = (z-a).Normalized();
        for (int cap = 0; cap < 2; cap++)
        {
            var center = cap == 0 ? a : z;
            var nose = cap == 0 ? -axis : axis;
            var prev = center + nose.Rotated(-Mathf.Pi / 2f) * radius;
            for (int i = 1; i <= 6; i++)
            {
                var next = center + nose.Rotated(-Mathf.Pi / 2f + i * (Mathf.Pi / 6f)) * radius;
                A.Stroke(prev, next, 2.5f, seconds);
                prev = next;
            }
        }
        A.Stroke(a, z, 4f, seconds);
    }

    private void BeginDashTrace()
    {
        _tracing = true;
        _traceFrom = A.Hero.Pos;
        _traceHits.Clear();
    }

    private void AdvanceDashTrace()
    {
        if (!_tracing) return;
        var to = A.Hero.Pos;
        var path = to - _traceFrom;
        float lengthSq = path.LengthSquared();
        if (lengthSq > .0001f)
        {
            const float radius = 21f;
            var rail = path.Normalized().Orthogonal() * radius;
            A.Stroke(_traceFrom + rail, to + rail, 2f, .15f);
            A.Stroke(_traceFrom - rail, to - rail, 2f, .15f);
            foreach (var e in A.World.Enemies)
            {
                if (e.Dead || e.Hp <= 0 || _traceHits.Contains(e.Id)) continue;
                float fraction = Mathf.Clamp((e.Pos - _traceFrom).Dot(path) / lengthSq, 0f, 1f);
                float reach = radius + e.Radius;
                if (e.Pos.DistanceSquaredTo(_traceFrom + path * fraction) > reach * reach) continue;
                // Same enemy straddling several swept segments receives one hit.
                if (A.Hit(e, 38f, path.Normalized(), ActionSlot.Dash) && _traceHits.Add(e.Id))
                    TraceHits++;
            }
        }
        _traceFrom = to;
        if (A.Hero.DashTimer <= 0f) EndDashTrace();
    }

    private void EndDashTrace()
    {
        _tracing = false;
        _traceHits.Clear();
    }
}
