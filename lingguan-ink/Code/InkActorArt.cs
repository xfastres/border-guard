using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

// Implement this contract to replace the art while retaining timing, hit response and depth order.
internal interface IActorArt
{
    void DrawHero(in HeroPose h, ReadOnlySpan<Vector2> hair, ReadOnlySpan<Vector2> ribbonA, ReadOnlySpan<Vector2> ribbonB);
    void DrawEnemy(in EnemyPose e);
    void DrawDissolvingCorpse(in DeathPose c);
    void DrawGhostSilhouette(Vector2 pos, Color tint, ReadOnlySpan<Vector2> ribbon);
}

internal sealed class InkActorArt : IActorArt
{
    private readonly CanvasItem _canvas;
    internal InkActorArt(CanvasItem canvas) => _canvas = canvas;

    private static Vector2[] Outline(EnemyKind kind, Vector2 p, float sx, float sy, float sway = 0f)
    {
        if (kind == EnemyKind.Wisp) return new Vector2[]
            {
                p + new Vector2(-15f * sx, -27f * sy),
                p + new Vector2(-4f * sx, -21f * sy),
                p + new Vector2(4f * sx, -21f * sy),
                p + new Vector2(15f * sx, -27f * sy),
                p + new Vector2(12f * sx, -11f * sy),
                p + new Vector2(15f * sx + sway * 0.4f, 3f),
                p + new Vector2(4f * sx + sway, 2f),
                p + new Vector2(sway, 9f),
                p + new Vector2(-4f * sx + sway * 0.7f, 2f),
                p + new Vector2(-14f * sx + sway * 0.4f, 5f),
                p + new Vector2(-13f * sx, -13f * sy)
            };
        if (kind == EnemyKind.Charger) return new Vector2[]
            {
                p + new Vector2(-13f * sx, 4f),
                p + new Vector2(-15f * sx, -18f * sy),
                p + new Vector2(-8f * sx, -30f * sy),
                p + new Vector2(0f, -24f * sy),
                p + new Vector2(8f * sx, -30f * sy),
                p + new Vector2(15f * sx, -18f * sy),
                p + new Vector2(13f * sx, 4f)
            };
        if (kind == EnemyKind.Brute) return new Vector2[]
            {
                p + new Vector2(-26f * sx, 6f),
                p + new Vector2(-31f * sx, -26f * sy),
                p + new Vector2(-18f * sx, -46f * sy),
                p + new Vector2(-24f * sx, -56f * sy),
                p + new Vector2(-8f * sx, -44f * sy),
                p + new Vector2(8f * sx, -44f * sy),
                p + new Vector2(24f * sx, -56f * sy),
                p + new Vector2(18f * sx, -46f * sy),
                p + new Vector2(31f * sx, -26f * sy),
                p + new Vector2(26f * sx, 6f)
            };
        return new Vector2[]
            {
                p + new Vector2(-34f * sx, 8f),
                p + new Vector2(-42f * sx, -34f * sy),
                p + new Vector2(-24f * sx, -64f * sy),
                p + new Vector2(-36f * sx, -84f * sy),
                p + new Vector2(-12f * sx, -64f * sy),
                p + new Vector2(0f, -74f * sy),
                p + new Vector2(12f * sx, -64f * sy),
                p + new Vector2(36f * sx, -84f * sy),
                p + new Vector2(24f * sx, -64f * sy),
                p + new Vector2(42f * sx, -34f * sy),
                p + new Vector2(34f * sx, 8f)
            };
    }

    // 16 orientations per silhouette. Clip once per orientation, never per corpse per frame.
    private readonly Dictionary<(EnemyKind, int), List<Vector2[]>> _halves = new();

    private List<Vector2[]> Half(EnemyKind kind, int sector, Vector2 pivot)
    {
        if (_halves.TryGetValue((kind, sector), out var cached)) return cached;
        var normal = Vector2.FromAngle(sector * Mathf.Tau / 16f) * 160f;
        var tangent = new Vector2(-normal.Y, normal.X);
        Vector2[] mask = { -tangent, tangent, tangent + normal, normal - tangent };
        var pieces = new List<Vector2[]>();
        foreach (var poly in Geometry2D.IntersectPolygons(Outline(kind, -pivot, 1f, 1f), mask))
            if (poly.Length >= 3) pieces.Add(poly);
        _halves[(kind, sector)] = pieces;
        return pieces;
    }

    public void DrawDissolvingCorpse(in DeathPose c)
    {
        float t = c.Progress;
        float fade = 1f - t * t;
        float weight = c.Kind == EnemyKind.Boss ? 0.45f : c.Kind == EnemyKind.Brute ? 0.62f : 1f;
        var pivot = new Vector2(0, c.Kind switch
        {
            EnemyKind.Boss => -34, EnemyKind.Brute => -22, EnemyKind.Charger => -12, _ => -9
        });
        var center = c.Pos + pivot;
        float ease = 1f - (1f - t) * (1f - t);
        if (c.Burned)
        {
            _canvas.DrawSetTransform(center + Vector2.Up * (ease * 10f), 0f, Vector2.One * (1f - t * 0.8f));
            _canvas.DrawColoredPolygon(Outline(c.Kind, -pivot, 1f, 1f),
                new Color(0.16f + 0.63f * t, 0.06f + 0.2f * t, 0.03f, fade));
            _canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            for (int i = -2; i <= 2; i++)
            {
                var drift = new Vector2(i * c.Radius * 0.26f + Mathf.Sin(6f*t+i)*4f, -t*(46f-6f*Mathf.Abs(i)));
                _canvas.DrawCircle(center + drift, 2.3f - 1.6f*t, new Color(1f, 0.64f, 0.18f, fade));
            }
            return;
        }

        int axis = Mathf.RoundToInt(c.KnockDir.Angle() * 16f / Mathf.Tau) & 15;
        var normal = Vector2.FromAngle(axis * Mathf.Tau / 16f);
        var tangent = new Vector2(-normal.Y, normal.X);
        var ink = new Color(0.08f, 0.06f, 0.12f, fade);
        var edge = new Color(c.RimColor.R, c.RimColor.G, c.RimColor.B, fade * 0.8f);
        for (int i = 0; i < 2; i++)
        {
            int sign = i == 0 ? 1 : -1;
            var offset = normal * (ease * weight * sign * 13f) + tangent * (sign * 7f * t);
            _canvas.DrawSetTransform(center + offset, sign * t * 0.45f * weight, Vector2.One * (1f - t*t*0.64f));
            foreach (var poly in Half(c.Kind, (axis + 8*i) & 15, pivot))
            {
                _canvas.DrawColoredPolygon(poly, ink);
                if (!c.LowVfx) _canvas.DrawPolyline(poly, edge, 1.4f, true);
            }
        }
        _canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (t < 0.42f)
        {
            var line = tangent * c.Radius * (0.8f + t);
            _canvas.DrawLine(center - line, center + line, new Color(1f, 0.94f, 0.77f, 1f - t / 0.42f), 2.3f, true);
        }
    }

    public void DrawHero(in HeroPose h, ReadOnlySpan<Vector2> hair, ReadOnlySpan<Vector2> ribbonA, ReadOnlySpan<Vector2> ribbonB)
    {
        bool swinging = h.Swing >= 0, heavy = h.Swing == 4, finisher = h.Swing == 3, hurtFlash = h.Hurt;
        float facing = h.Facing, faceX = Mathf.Cos(facing) >= 0 ? 1f : -1f;
        float plant = h.Plant, blade = h.Blade, stride = h.Stride, bodyRot = h.Torque * .44f;
        int sign = h.Sign;
        Vector2 hip = h.Hip, shoulder = h.Shoulder, head = h.Head, aim = Vector2.FromAngle(facing);
        Vector2 freeHand = h.FreeHand, hem = h.Hem, hand = h.Hand, elbow = h.Elbow;
        Color aura = SwordManual.SchoolPrimary(h.School);
        Color robeMain = hurtFlash ? new Color(1f, 0.55f, 0.55f) : new Color(0.95f, 0.96f, 0.98f);
        Color robeShade = hurtFlash ? new Color(0.85f, 0.32f, 0.32f) : new Color(0.62f, 0.7f, 0.82f);
        Color ink = new Color(0.08f, 0.1f, 0.15f);
        Color lining = new Color(0.16f, 0.18f, 0.26f);

        _canvas.DrawSetTransform(h.Pos + new Vector2(heavy && swinging ? 2f : 0f, 6f), 0f, new Vector2(1.2f, 0.48f));
        _canvas.DrawCircle(Vector2.Zero, heavy ? 18f : 15f, new Color(0.01f, 0.01f, 0.02f, 0.58f));
        _canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        for (int leg = -1; leg <= 1; leg += 2)
        {
            Vector2 knee = leg < 0 ? h.LeftKnee : h.RightKnee;
            Vector2 boot = leg < 0 ? h.LeftFoot : h.RightFoot;
            _canvas.DrawLine(hip, knee, lining, 7f, true);
            _canvas.DrawLine(knee, boot, ink, 5f, true);
            _canvas.DrawLine(boot, boot + new Vector2(faceX*4f, 1f), lining, 4f, true);
        }

        Vector2 tie = head + new Vector2(-aim.X*5f, -6f);
        Color red = new(0.9f, 0.12f, 0.17f);
        Color gold = new(0.92f, 0.71f, 0.38f);
        _canvas.DrawSetTransform(tie - hair[0], 0f, Vector2.One);
        DrawTaperedRibbon(hair, 9f, 1.5f, ink, new Color(.19f,.2f,.31f));
        DrawTaperedRibbon(ribbonA, 5.2f, 0.7f, red, new Color(1f, 0.46f, 0.36f, 0.9f));
        DrawTaperedRibbon(ribbonB, 3.8f, 0.5f, new Color(0.72f, 0.1f, 0.16f), red);
        _canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        _canvas.DrawLine(shoulder, freeHand, robeShade, 8f, true);
        _canvas.DrawCircle(freeHand, 3.2f, lining);

        for (int panel = -1; panel <= 1; panel += 2)
        {
            var edge = hem + new Vector2(panel*(16f + plant*5f), panel*stride*3f);
            var corner = hip + new Vector2(panel*8f, -2);
            var fold = hem + new Vector2(panel*3f, 3f);
            _canvas.DrawColoredPolygon(new[] { hip + Vector2.Up * 2, corner, edge, fold }, panel < 0 ? robeShade : robeMain);
            _canvas.DrawLine(corner, edge, lining, 1.7f, true);
            _canvas.DrawLine(edge, fold, gold, 1.4f, true);
        }
        ProjectRobeCollar(shoulder, hip, bodyRot, out var collarLeft, out var collarRight);
        _canvas.DrawColoredPolygon(new[] { collarLeft, collarRight, hip+Vector2.Right*8, hip-Vector2.Right*8 }, robeMain);
        _canvas.DrawLine(collarLeft, hip+new Vector2(4,-2), robeShade, 3f, true);
        _canvas.DrawLine(collarRight, hip-new Vector2(5,1), lining, 2f, true);
        _canvas.DrawLine(hip-Vector2.Right*9, hip+Vector2.Right*9, lining, 5f, true);
        _canvas.DrawLine(hip, hem + new Vector2(4, 5), red, 3f, true);
        _canvas.DrawCircle(hip, 2.5f, gold);
        _canvas.DrawCircle(head, 10f, ink);
        if (aim.Y > -0.55f)
            _canvas.DrawCircle(head + new Vector2(aim.X * 4f, 3f), 6f, new Color(.98f,.87f,.78f));
        _canvas.DrawCircle(head + Vector2.Up*3f, 8f, new Color(.11f,.12f,.19f));
        _canvas.DrawArc(head, 10f, 3.15f, 5.7f, 14, robeShade, 1.5f, true);
        _canvas.DrawCircle(tie + Vector2.Up*4f, 5f, ink);
        _canvas.DrawLine(tie-Vector2.Right*5, tie+Vector2.Right*4, red, 3.6f, true);

        float swordAngle = facing + blade;
        float reach = heavy ? 52f : finisher ? 48f : 42f;
        if (swinging)
        {
            for (int g = 3; g >= 1; g--)
            {
                float back = blade - sign * (0.22f + plant * 0.18f) * g;
                Vector2 ghost = shoulder + Vector2.FromAngle(facing + back) * 12f;
                _canvas.DrawLine(ghost, ghost + Vector2.FromAngle(facing + back) * (reach * 0.82f),
                    new Color(aura.R, aura.G, aura.B, 0.16f * g), 2.2f, true);
            }
        }
        _canvas.DrawLine(shoulder, elbow, robeShade, 10f, true);
        _canvas.DrawLine(elbow, hand, robeMain, 7f, true);
        _canvas.DrawCircle(hand, 3.5f, gold);
        Vector2 grip = hand - Vector2.FromAngle(swordAngle) * 7f;
        Vector2 tip = hand + Vector2.FromAngle(swordAngle) * reach;
        Vector2 guard = Vector2.FromAngle(swordAngle + Mathf.Pi * 0.5f);
        _canvas.DrawLine(grip, hand, new Color(0.14f, 0.15f, 0.18f), 3.1f, true);
        _canvas.DrawLine(hand - guard * (heavy ? 7f : 5.5f), hand + guard * (heavy ? 7f : 5.5f), new Color(0.9f, 0.74f, 0.36f), heavy ? 3f : 2.2f, true);
        float steel = heavy ? 4.2f : finisher ? 3.4f : 2.5f;
        _canvas.DrawLine(hand, tip, new Color(aura.R, aura.G, aura.B, 0.95f), steel, true);
        _canvas.DrawLine(hand, tip, new Color(0.97f, 0.98f, 1f), 1.35f, true);
    }

    // At the bottom of a down-screen lunge the projected shoulder can meet the
    // belt. Compress only the painted collar's tilt in that case. Keep both
    // collar tips above the belt and its extended line above both belt corners:
    // the four robe vertices then stay convex even while the body leans sideways.
    internal static void ProjectRobeCollar(Vector2 shoulder, Vector2 hip, float bodyRot,
        out Vector2 left, out Vector2 right)
    {
        Vector2 span = Rot(Vector2.Right * 10f, bodyRot);
        shoulder.Y = Mathf.Min(shoulder.Y, hip.Y - 1f);
        float rise = hip.Y - shoulder.Y - 1f;
        float reach = Mathf.Max(span.X, Mathf.Abs(hip.X - shoulder.X) + 8f);
        float tilt = rise * span.X / reach;
        span.Y = Mathf.Clamp(span.Y, -tilt, tilt);
        left = shoulder - span;
        right = shoulder + span;
    }

    private static Vector2 Rot(Vector2 v, float a)
    {
        float c = Mathf.Cos(a);
        float s = Mathf.Sin(a);
        return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    public void DrawGhostSilhouette(Vector2 pos, Color tint, ReadOnlySpan<Vector2> ribbon)
    {
        if (ribbon.Length >= 2)
            DrawTaperedRibbon(ribbon, 4.2f, 0.6f, new Color(0.95f, 0.25f, 0.30f, tint.A * 0.9f), new Color(1f, 0.5f, 0.4f, tint.A * 0.5f));

        Vector2[] body =
        {
            pos + new Vector2(-10, -24),
            pos + new Vector2(10, -24),
            pos + new Vector2(15, 4),
            pos + new Vector2(-15, 4)
        };
        _canvas.DrawColoredPolygon(body, tint);
        _canvas.DrawCircle(pos + new Vector2(0, -29), 8f, tint);
    }

    public void DrawEnemy(in EnemyPose e)
    {
        bool flash = e.Flash;
        float sx = 1f, sy = e.ScaleY, lean = e.Lean;
        _canvas.DrawSetTransform(e.Pos + new Vector2(0, 5), 0f, new Vector2(1.15f, 0.46f));
        _canvas.DrawCircle(Vector2.Zero, e.Radius * 0.82f, new Color(0.01f, 0.01f, 0.02f, 0.5f));
        _canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        if (e.Kind != EnemyKind.Wisp)
        {
            Vector2 step = e.Step;
            for (int leg = -1; leg <= 1; leg += 2)
            {
                var ankle = e.Pos + new Vector2(e.Radius*leg*0.45f, 9f) + step*leg;
                _canvas.DrawLine(e.Pos + new Vector2(leg*5, -6), ankle, new Color(.12f,.1f,.16f), e.Radius*0.38f, true);
                _canvas.DrawLine(ankle, ankle + new Vector2(e.FacingX*5,1), new Color(.23f,.18f,.22f), 5f, true);
            }
        }
        _canvas.DrawSetTransform(e.Pos, lean, Vector2.One);
        Vector2 p = e.Offset;
        Color bodyInk = e.Kind switch
        {
            EnemyKind.Boss => new Color(0.09f, 0.05f, 0.11f, 1f),
            EnemyKind.Brute => new Color(0.11f, 0.08f, 0.14f, 1f),
            EnemyKind.Charger => new Color(0.16f, 0.07f, 0.13f, 1f),
            _ => new Color(0.12f, 0.1f, 0.14f, 1f)
        };
        Color inkFill = flash ? bodyInk.Lerp(Colors.White, e.HitReact > 0.7f ? 0.42f : 0.18f) : bodyInk;
        Color rim = flash ? new Color(1f, 0.96f, 0.9f) : (e.Burning
            ? new Color(1.0f, 0.46f, 0.16f, 0.95f)
            : (e.ThunderMarked ? new Color(0.72f, 0.54f, 1.0f, 0.95f) : new Color(0.45f, 0.18f, 0.28f, 0.72f)));

        if (e.Kind == EnemyKind.Wisp)
        {
            float sway = e.Sway;
            var body = Outline(e.Kind, p, sx, sy, sway);
            _canvas.DrawColoredPolygon(body, inkFill);
            _canvas.DrawPolyline(body, rim, 2.0f, true);
            if (!flash)
            {
                var mask = p + new Vector2(e.FacingX*2, -13f*sy);
                _canvas.DrawColoredPolygon(new[] { mask+new Vector2(-11,-5), mask+new Vector2(0,-2),
                    mask+new Vector2(11,-5), mask+new Vector2(0,10) }, new Color(.42f,.32f,.37f));
                for (int side = -1; side <= 1; side += 2)
                    _canvas.DrawLine(mask+new Vector2(side*8,-1), mask+new Vector2(side*2,2),
                        new Color(1f,.26f,.15f), 2.5f, true);
            }
        }
        else if (e.Kind == EnemyKind.Charger)
        {
            var body = Outline(e.Kind, p, sx, sy);
            _canvas.DrawColoredPolygon(body, inkFill);
            _canvas.DrawPolyline(body, rim, 2.2f, true);
            Vector2 spearDir = e.AttackDir.Rotated(-lean);
            _canvas.DrawLine(p + new Vector2(0, -12f) - spearDir * 14f, p + new Vector2(0, -12f) + spearDir * (e.Charging ? 44f : 32f - 7f*e.Windup), new Color(0.88f, 0.22f, 0.28f, 1f), 3.0f, true);
            if (!flash) _canvas.DrawCircle(p + new Vector2(e.FacingX * 4f, -17f * sy), 3.0f, new Color(1f, 0.32f, 0.35f));
        }
        else if (e.Kind == EnemyKind.Brute)
        {
            var body = Outline(e.Kind, p, sx, sy);
            _canvas.DrawColoredPolygon(body, inkFill);
            _canvas.DrawPolyline(body, flash ? Colors.White : new Color(0.88f, 0.34f, 0.26f, 0.92f), 2.8f, true);
            if (!flash)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var pauldron = p + new Vector2((20 + 4*e.Windup)*side, -27 - 11*e.Windup + 8*e.Slam);
                    _canvas.DrawColoredPolygon(new[] {pauldron + new Vector2(-11*side,-4), pauldron + new Vector2(6*side,-10),
                        pauldron + new Vector2(12*side,6), pauldron + new Vector2(-6*side,10)}, new Color(.33f,.2f,.21f));
                    _canvas.DrawLine(pauldron + new Vector2(-8*side,0), pauldron + new Vector2(8*side,-5), new Color(.73f,.45f,.29f),2f,true);
                    _canvas.DrawLine(p+new Vector2(6*side,-10), p+new Vector2(20*side,-14), new Color(.48f,.31f,.25f),3f,true);
                }
                _canvas.DrawCircle(p + new Vector2(0, -21f * sy), 6.5f, new Color(0.95f, 0.28f, 0.22f, 0.85f));
                _canvas.DrawCircle(p + new Vector2(-7f, -35f * sy), 3.4f, new Color(1.0f, 0.55f, 0.25f));
                _canvas.DrawCircle(p + new Vector2(7f, -35f * sy), 3.4f, new Color(1.0f, 0.55f, 0.25f));
            }
            float pct = e.Health;
            var bg = new Rect2(p.X - 30f, p.Y - 64f, 60f, 6f);
            _canvas.DrawRect(bg, new Color(0.04f, 0.04f, 0.07f, 0.85f), true);
            _canvas.DrawRect(new Rect2(bg.Position.X + 1, bg.Position.Y + 1, (bg.Size.X - 2) * pct, bg.Size.Y - 2), new Color(0.92f, 0.26f, 0.28f, 1f), true);
        }
        else // Boss: 墨渊镇关将
        {
            bool enraged = e.Health < .5f;
            float capeSway = Mathf.Sin(e.Time * 4.5f) * 9f;
            // Flowing crimson-black battle cloak behind boss
            Vector2[] cloak =
            {
                p + new Vector2(-32f, -52f),
                p + new Vector2(32f, -52f),
                p + new Vector2(46f + capeSway, 12f),
                p + new Vector2(0f + capeSway * 0.7f, 18f),
                p + new Vector2(-46f + capeSway, 12f)
            };
            _canvas.DrawColoredPolygon(cloak, flash ? Colors.White : new Color(0.28f, 0.06f, 0.11f, 0.92f));

            // Armored towering ink warlord body + horned war crown
            var armor = Outline(e.Kind, p, sx, sy);
            _canvas.DrawColoredPolygon(armor, inkFill);
            _canvas.DrawPolyline(armor, flash ? Colors.White : (enraged ? new Color(1f, 0.42f, 0.22f) : new Color(0.95f, 0.24f, 0.30f)), 3.5f, true);

            // Giant crimson-bronze halberd
            Vector2 hBase = p + new Vector2(e.FacingX * 26f, 8f);
            Vector2 hTop = p + new Vector2(e.FacingX * 42f, -86f - e.Windup * 18f + e.Slam * 24f);
            _canvas.DrawLine(hBase, hTop, new Color(0.22f, 0.18f, 0.22f), 5.5f, true);
            Vector2[] blade =
            {
                hTop + new Vector2(0, -14f),
                hTop + new Vector2(e.FacingX * 26f, 10f),
                hTop + new Vector2(e.FacingX * 8f, 28f),
                hTop + new Vector2(0, 14f)
            };
            _canvas.DrawColoredPolygon(blade, new Color(0.95f, 0.22f, 0.26f, 0.95f));

            if (!flash)
            {
                _canvas.DrawCircle(p + new Vector2(0, -32f * sy), 10f, enraged ? new Color(1f, 0.55f, 0.18f) : new Color(0.96f, 0.22f, 0.26f));
                _canvas.DrawCircle(p + new Vector2(-10f, -52f * sy), 4.5f, new Color(1.0f, 0.72f, 0.28f));
                _canvas.DrawCircle(p + new Vector2(10f, -52f * sy), 4.5f, new Color(1.0f, 0.72f, 0.28f));
            }
        }

        if (e.Burning && !flash)
        {
            float heat = 0.35f + 0.18f * Mathf.Sin(e.Time * 16f + e.Id);
            _canvas.DrawCircle(p + new Vector2(0f, -10f * sy), e.Radius * 0.22f, new Color(1f, 0.42f, 0.1f, heat));
        }
        if (e.ThunderMarked && e.HitReact < 0.2f)
            _canvas.DrawLine(p + new Vector2(-e.Radius * 0.2f, -e.Radius * 0.8f), p + new Vector2(e.Radius * 0.15f, -e.Radius * 0.2f),
                new Color(0.75f, 0.62f, 1f, 0.55f), 1.3f, true);

        if (e.HitReact > 0.18f)
        {
            Vector2 n = new(-e.HitDir.Y, e.HitDir.X);
            Vector2 cut = p - e.HitDir * (e.Radius * 0.35f);
            float len = e.Radius * (0.45f + e.HitReact * 0.35f);
            Color cutCol = e.HitReact > 0.75f ? new Color(1f, 0.94f, 0.72f, e.HitReact) : new Color(0.95f, 0.96f, 1f, e.HitReact * 0.8f);
            _canvas.DrawLine(cut - n * len, cut + n * len, cutCol, e.Kind == EnemyKind.Brute ? 2.4f : 1.6f, true);
        }
        _canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawTaperedRibbon(ReadOnlySpan<Vector2> pts, float startWidth, float endWidth, Color baseCol, Color tipCol)
    {
        if (pts.Length < 2) return;
        for (int i = 0; i < pts.Length - 1; i++)
        {
            float t0 = (float)i / (pts.Length - 1);
            float t1 = (float)(i + 1) / (pts.Length - 1);
            float w = Mathf.Lerp(startWidth, endWidth, (t0 + t1) * 0.5f);
            _canvas.DrawLine(pts[i], pts[i + 1], baseCol.Lerp(tipCol, t0), w, true);
        }
    }
}
