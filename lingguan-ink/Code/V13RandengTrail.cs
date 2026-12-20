using Godot;

namespace LingguanInk;

internal sealed partial class V13Randeng
{
    private static Vector2 Closest(Vector2 p, Vector2 a, Vector2 b)
    {
        var d = b - a;
        var n = d.LengthSquared();
        return n < .00001f ? a : a + d * Mathf.Clamp((p - a).Dot(d) / n, 0f, 1f);
    }

    private static float PointDistance(Vector2 p, Vector2 a, Vector2 b) =>
        p.DistanceTo(Closest(p, a, b));

    private static float SegmentGap(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        var ab = b - a;
        var cd = d - c;
        var denom = ab.Cross(cd);
        if (Mathf.Abs(denom) > .00001f)
        {
            float u = (c - a).Cross(ab) / denom;
            float t = (c - a).Cross(cd) / denom;
            if (t >= 0f && t <= 1f && u >= 0f && u <= 1f) return 0f;
        }
        // Collinear, degenerate, or disjoint centerlines: endpoint distances
        // still catch rim/endpoint contact, without treating infinite rays as wires.
        return Mathf.Min(Mathf.Min(PointDistance(a,c,d), PointDistance(b,c,d)),
                         Mathf.Min(PointDistance(c,a,b), PointDistance(d,a,b)));
    }

    private static bool Touches(EnemyState enemy, Field field) =>
        PointDistance(enemy.Pos, field.From, field.To) <= field.Radius + enemy.Radius;

    // Called only by a REAL wire detonation and only with the fusion learned.
    // This is a centerline×capsule check, not a test against the trail's bounding box.
    internal bool BurnCrossing(Vector2 from, Vector2 to)
    {
        if (A.ModeB || from.DistanceSquaredTo(to) < .00001f) return false;
        Field? best = null;
        float gap = float.MaxValue;
        foreach (var f in _fields)
        {
            if (f.Source != ActionSlot.Dash || f.Wick > 0f || f.From.DistanceSquaredTo(f.To) < 4f) continue;
            float d = SegmentGap(from, to, f.From, f.To);
            if (d <= f.Radius && d < gap) { best = f; gap = d; }
        }
        if (best is null) return false;
        Drop(best); // claim once BEFORE any damage callback
        Crossings++;
        foreach (var enemy in A.World.Enemies)
            if (!enemy.Dead && enemy.Hp > 0f && Touches(enemy, best))
            {
                float hp=enemy.Hp;
                if(A.Hit(enemy,31f,Vector2.Zero,ActionSlot.Heavy,false))
                    CrossingDamage+=hp-System.Math.Max(0,enemy.Hp);
            }
        A.Stroke(best.From, best.To, best.Radius * 2f, .17f, V13School.Randeng);
        return true;
    }

    internal override void Draw(CanvasItem canvas, bool mono)
    {
        foreach (var f in _fields)
        {
            // Draw actual gameplay capsules at their unshifted world locations on
            // both palettes. Ash-grey liquid, bright ignition; outline stays visible.
            bool lit = f.Wick <= 0f;
            float alpha = .48f + .43f * Mathf.Clamp(f.Life / .45f, 0f, 1f);
            var edge = mono ? new Color(lit ? .90f : .58f, lit ? .90f : .58f, lit ? .90f : .58f, alpha)
                            : (lit ? new Color(1f,.58f,.25f,alpha) : new Color(.82f,.68f,.48f,alpha));
            var wash = new Color(edge, lit ? .115f : .07f);
            var d = f.To - f.From;
            if (f.Source == ActionSlot.Flying && f.Age <= .95f && lit)
                canvas.DrawArc(f.To, 173f, 0f, Mathf.Tau, 48, new Color(edge,.34f), 1.6f, true);
            if (d.LengthSquared() <= .002f)
            {
                canvas.DrawCircle(f.From, f.Radius, wash);
                canvas.DrawArc(f.From, f.Radius, 0, Mathf.Tau, 40, edge, lit ? 2.5f : 1.4f, true);
                continue;
            }
            var n = d.Normalized().Orthogonal() * f.Radius;
            float a = d.Angle();
            // The translucent core is only a fill; one continuous boundary shows
            // precisely where the slow/burn ends, including the rounded end caps.
            canvas.DrawLine(f.From, f.To, wash, f.Radius * 2f, true);
            canvas.DrawCircle(f.From, f.Radius, wash);
            canvas.DrawCircle(f.To, f.Radius, wash);
            canvas.DrawLine(f.From + n, f.To + n, edge, 2f, true);
            canvas.DrawLine(f.From - n, f.To - n, edge, 2f, true);
            canvas.DrawArc(f.From, f.Radius, a + Mathf.Pi * .5f, a + Mathf.Pi * 1.5f, 18, edge, 2f, true);
            canvas.DrawArc(f.To, f.Radius, a - Mathf.Pi * .5f, a + Mathf.Pi * .5f, 18, edge, 2f, true);
        }
    }
}
