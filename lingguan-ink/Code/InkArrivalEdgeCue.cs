using System;
using Godot;

namespace LingguanInk;

internal readonly record struct ArrivalEdgeGlyph(JourneyArrival Arrival, Vector2 Center, Vector2 Direction);

// Presentation only. No simulation or RNG writes; the existing lane and march marks stay.
internal static class InkArrivalEdgeCue
{
    internal const string Option = "--arrival-edge-cue";
    internal const float LaneRadius = 27f, DelayedRadius = 16f, DelayedStart = .22f;
    internal const int LanePoints = 24, DelayedPoints = 10;
    private const float GlyphRadius = 14f;

    internal static bool HasDelayedMark(JourneyArrival order, int tick) =>
        order.Due - tick >= 9 && order.Position.DistanceSquaredTo(order.Seam) <= 55 * 55;

    internal static ArrivalEdgeGlyph? Plan(CombatSimulation sim, Vector2 half, bool enabled)
    {
        if (!enabled || sim.Lab || sim.Journey is not { } journey || journey.BossBegun ||
            sim.World.ActiveBoss != null || sim.World.ManualOpen || sim.World.GameOver || sim.World.Victory ||
            half.X < 128 || half.Y < 140)
            return null;

        Vector2 camera = sim.World.CameraPos + sim.World.ShakeOffset;
        JourneyArrival? picked = null;
        float closestEdge = float.PositiveInfinity;
        foreach (var order in sim.JourneyMarch)
        {
            // During hitstop the order can be due while still queued; only its eventual
            // removal ends the cue. Zero lead alone does not make an enemy appear.
            if (order.Due - journey.Ticks > 18 || order.Kind != EnemyKind.Wisp || order.Guard || order.Beacon)
                continue;
            Vector2 p = (order.Position - camera).Abs();
            if (MathF.Min(half.X - p.X, half.Y - p.Y) > 24f)
                continue; // Nothing in the interior needs a supplemental border cue.
            float outside = new Vector2(MathF.Max(0, p.X-half.X), MathF.Max(0, p.Y-half.Y)).LengthSquared();
            if (outside > 100 * 100 || (picked is { } previous &&
                (order.Due > previous.Due || (order.Due == previous.Due && outside >= closestEdge))) ||
                OwnMarkVisible(sim, order.Seam, camera, half, journey.Ticks))
                continue;
            picked = order;
            closestEdge = outside;
        }

        if (picked is not { } arrival)
            return null;
        Vector2 at = arrival.Position - camera;
        // There is one muted directional notch, not another marked damage area.
        // Incl. its stroke, keep it below bars, above the action row and off the side trim.
        Vector2 center = camera + new Vector2(
            Mathf.Clamp(at.X, -half.X + 34, half.X - 34),
            Mathf.Clamp(at.Y, -half.Y + 106, half.Y - 94));
        if (NearDanger(sim, center))
            return null;
        return new(arrival, center, (arrival.Position - center).Normalized());
    }

    private static bool OwnMarkVisible(CombatSimulation sim, Vector2 seam, Vector2 camera, Vector2 half, int tick)
    {
        if (sim.HasJourneyArrival)
            for (int i = 0; i < sim.JourneyLaneCount; i++)
                if (sim.JourneyLane(i) == seam && ArcVisible(seam-camera, half, LaneRadius, 0, Mathf.Tau, LanePoints, 1.5f))
                    return true;
        if (!ArcVisible(seam-camera, half, DelayedRadius, DelayedStart, Mathf.Pi-DelayedStart, DelayedPoints, .8f))
            return false;
        foreach (var sibling in sim.JourneyMarch)
            if (sibling.Seam == seam && HasDelayedMark(sibling, tick))
                return true; // All old delayed strokes at a seam are equivalent.
        return false;
    }

    private static bool NearDanger(CombatSimulation sim, Vector2 cue)
    {
        // This sits on the ground below danger ink, but also abstains where the glyph
        // footprint could visually compete with a red warning (including its outline).
        const float pad = GlyphRadius + 4f;
        foreach (var danger in sim.JourneyDanger)
        {
            var v = cue - danger.Center;
            if (danger.Shape == JourneyStrikeShape.Ring)
            {
                float d = v.Length();
                if (d + pad >= danger.Width && d - pad <= danger.Length)
                    return true;
            }
            else if (MathF.Abs(v.Dot(danger.Axis)) <= danger.Length + pad &&
                MathF.Abs(v.Dot(danger.Axis.Orthogonal())) <= danger.Width + pad)
                return true;
        }
        foreach (var foe in sim.World.Enemies)
        {
            if (foe.Dead || foe.TelegraphTimer <= 0) continue;
            var v = cue - foe.Pos;
            if (foe.Kind == EnemyKind.Brute && v.LengthSquared() <= (128 + pad) * (128 + pad))
                return true;
            if (foe.Kind != EnemyKind.Charger) continue;
            Vector2 axis = (foe.TelegraphTarget - foe.Pos).Normalized();
            if (axis == Vector2.Zero) continue;
            float forward = v.Dot(axis);
            if (forward >= -pad && forward <= 240 + pad && MathF.Abs(v.Dot(axis.Orthogonal())) <= 18 + pad)
                return true;
        }
        foreach (var blade in sim.World.EnemyShots)
            if (blade.Pos.DistanceSquaredTo(cue) <= (34 + pad) * (34 + pad))
                return true;
        return false;
    }

    // Use the same segment count as DrawArc and a half-stroke margin at the clip.
    private static bool ArcVisible(Vector2 center, Vector2 half, float radius, float from, float to, int points, float stroke)
    {
        var abs = center.Abs();
        if (abs.X > half.X + radius + stroke || abs.Y > half.Y + radius + stroke)
            return false;
        if (abs.X < half.X - radius - stroke && abs.Y < half.Y - radius - stroke)
            return true;
        Vector2 a = center + Vector2.FromAngle(from) * radius;
        for (int i = 1; i < points; i++)
        {
            var b = center + Vector2.FromAngle(Mathf.Lerp(from, to, i/(float)(points-1))) * radius;
            float first = 0f, last = 1f;
            if (ClipAxis(a.X, b.X-a.X, half.X+stroke, ref first, ref last) &&
                ClipAxis(a.Y, b.Y-a.Y, half.Y+stroke, ref first, ref last))
                return true;
            a = b;
        }
        return false;
    }

    private static bool ClipAxis(float start, float step, float half, ref float first, ref float last)
    {
        if (MathF.Abs(step) < 1e-5f) return MathF.Abs(start) <= half;
        float a = (-half-start)/step, b = (half-start)/step;
        first = MathF.Max(first, MathF.Min(a,b));
        last = MathF.Min(last, MathF.Max(a,b));
        return first <= last;
    }
}

public partial class InkGroundRenderer
{
    private bool? _arrivalEdgeCueOptIn;

    private void DrawArrivalEdgeCue(CombatSimulation sim)
    {
        _arrivalEdgeCueOptIn ??= Array.IndexOf(OS.GetCmdlineUserArgs(), InkArrivalEdgeCue.Option) >= 0;
        if (_arrivalEdgeCueOptIn != true || InkArrivalEdgeCue.Plan(sim, GetViewportRect().Size*.5f, true) is not { } glyph)
            return;

        Vector2 axis = glyph.Direction, side = axis.Orthogonal();
        Vector2 tip = glyph.Center + axis * 9f, tail = glyph.Center - axis * 6f;
        Vector2 a = tail + side * 6f, b = tail - side * 6f;
        Color cut = new(.055f, .075f, .105f, .90f);
        Color bronze = new(.86f, .73f, .54f, .92f);
        DrawLine(a, tip, cut, 5.2f, true);
        DrawLine(b, tip, cut, 5.2f, true);
        DrawLine(a, tip, bronze, 2.1f, true);
        DrawLine(b, tip, bronze, 2.1f, true);
    }
}
