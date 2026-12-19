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
    private static ImageTexture? _shadowTex;
    private static ImageTexture? _wispAtlas;
    private const int WispCell = 48;
    private const float WispPivotX = 24f, WispPivotY = 34f;
    private readonly Vector2[] _wispPoly = new Vector2[11];
    private readonly Vector2[] _chargerPoly = new Vector2[7];
    private readonly Vector2[] _brutePoly = new Vector2[10];
    private readonly Vector2[] _bossPoly = new Vector2[11];
    private readonly Vector2[] _quadPoly = new Vector2[4];
    private readonly Vector2[] _cloakPoly = new Vector2[5];
    private readonly Dictionary<int, Vector2[]> _corpseScratch = new();

    internal InkActorArt(CanvasItem canvas) => _canvas = canvas;

    // Pre-bake Wisp variants once: cols = 0 normal, 1 burning, 2 thunder, 3 flashLight, 4 flashHeavy; rows = 0 right, 1 left.
    private static ImageTexture WispAtlas()
    {
        if (_wispAtlas != null) return _wispAtlas;
        const int cols = 5, rows = 2;
        int w = cols * WispCell, h = rows * WispCell;
        var rgba = new byte[w * h * 4];
        Vector2[] body = Outline(EnemyKind.Wisp, Vector2.Zero, 1f, 1f, 0f);
        var bodyInk = new Color(0.12f, 0.1f, 0.14f, 1f);
        Color[] fills =
        {
            bodyInk, bodyInk, bodyInk,
            bodyInk.Lerp(Colors.White, 0.18f),
            bodyInk.Lerp(Colors.White, 0.42f)
        };
        Color[] rims =
        {
            new Color(0.45f, 0.18f, 0.28f, 0.72f),
            new Color(1.0f, 0.46f, 0.16f, 0.95f),
            new Color(0.72f, 0.54f, 1.0f, 0.95f),
            new Color(1f, 0.96f, 0.9f, 1f),
            new Color(1f, 0.96f, 0.9f, 1f)
        };
        var maskCol = new Color(.42f, .32f, .37f, 1f);
        var eyeCol = new Color(1f, .26f, .15f, 1f);

        static void BlendPixel(byte[] buf, int stride, int px, int py, Color c, float cov)
        {
            if ((uint)px >= (uint)stride || py < 0 || py * stride * 4 >= buf.Length) return;
            float a = Mathf.Clamp(c.A * cov, 0f, 1f);
            if (a <= 0.001f) return;
            int idx = (py * stride + px) * 4;
            float dstA = buf[idx + 3] / 255f;
            float outA = a + dstA * (1f - a);
            if (outA <= 0.001f) return;
            float inv = 1f / outA;
            buf[idx] = (byte)Mathf.RoundToInt(Mathf.Clamp((c.R * a + (buf[idx] / 255f) * dstA * (1f - a)) * inv, 0f, 1f) * 255f);
            buf[idx + 1] = (byte)Mathf.RoundToInt(Mathf.Clamp((c.G * a + (buf[idx + 1] / 255f) * dstA * (1f - a)) * inv, 0f, 1f) * 255f);
            buf[idx + 2] = (byte)Mathf.RoundToInt(Mathf.Clamp((c.B * a + (buf[idx + 2] / 255f) * dstA * (1f - a)) * inv, 0f, 1f) * 255f);
            buf[idx + 3] = (byte)Mathf.RoundToInt(Mathf.Clamp(outA, 0f, 1f) * 255f);
        }

        static bool PointInPoly(Vector2 pt, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[i], b = poly[j];
                if (((a.Y > pt.Y) != (b.Y > pt.Y)) && (pt.X < (b.X - a.X) * (pt.Y - a.Y) / (b.Y - a.Y) + a.X))
                    inside = !inside;
            }
            return inside;
        }

        static float SegDist(Vector2 pt, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.LengthSquared();
            float t = lenSq > 1e-5f ? Mathf.Clamp((pt - a).Dot(ab) / lenSq, 0f, 1f) : 0f;
            return pt.DistanceTo(a + ab * t);
        }

        for (int row = 0; row < rows; row++)
        {
            float facing = row == 0 ? 1f : -1f;
            Vector2 mask = new(facing * 2f, -13f);
            Vector2[] maskPoly =
            {
                mask + new Vector2(-11f, -5f), mask + new Vector2(0f, -2f),
                mask + new Vector2(11f, -5f), mask + new Vector2(0f, 10f)
            };
            Vector2 e1a = mask + new Vector2(-8f, -1f), e1b = mask + new Vector2(-2f, 2f);
            Vector2 e2a = mask + new Vector2(8f, -1f), e2b = mask + new Vector2(2f, 2f);

            for (int col = 0; col < cols; col++)
            {
                bool flash = col >= 3;
                int ox = col * WispCell, oy = row * WispCell;
                for (int py = 0; py < WispCell; py++)
                for (int px = 0; px < WispCell; px++)
                {
                    var pt = new Vector2(px + 0.5f - WispPivotX, py + 0.5f - WispPivotY);
                    if (PointInPoly(pt, body))
                        BlendPixel(rgba, w, ox + px, oy + py, fills[col], 1f);
                    float rimD = float.MaxValue;
                    for (int k = 0; k < body.Length - 1; k++)
                        rimD = Mathf.Min(rimD, SegDist(pt, body[k], body[k + 1]));
                    if (rimD < 1.55f)
                        BlendPixel(rgba, w, ox + px, oy + py, rims[col], Mathf.Clamp(1.55f - rimD, 0f, 1f));
                    if (!flash)
                    {
                        if (PointInPoly(pt, maskPoly))
                            BlendPixel(rgba, w, ox + px, oy + py, maskCol, 1f);
                        float eyeD = Mathf.Min(SegDist(pt, e1a, e1b), SegDist(pt, e2a, e2b));
                        if (eyeD < 1.65f)
                            BlendPixel(rgba, w, ox + px, oy + py, eyeCol, Mathf.Clamp(1.65f - eyeD, 0f, 1f));
                    }
                }
            }
        }
        using var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, rgba);
        _wispAtlas = ImageTexture.CreateFromImage(img);
        return _wispAtlas;
    }

    private static ImageTexture ShadowTexture()
    {
        if (_shadowTex != null) return _shadowTex;
        const int sz = 32;
        var rgba = new byte[sz * sz * 4];
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float dx = (x - half) / half;
            float dy = (y - half) / half;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = r >= 1f ? 0f : Mathf.SmoothStep(1f, 0.72f, r);
            int idx = (y * sz + x) * 4;
            rgba[idx] = 255;
            rgba[idx + 1] = 255;
            rgba[idx + 2] = 255;
            rgba[idx + 3] = (byte)Mathf.RoundToInt(a * 255f);
        }
        using var img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, rgba);
        _shadowTex = ImageTexture.CreateFromImage(img);
        return _shadowTex;
    }

    private static Vector2 Xform(Vector2 origin, float cos, float sin, Vector2 local) =>
        new(origin.X + local.X * cos - local.Y * sin, origin.Y + local.X * sin + local.Y * cos);

    private Vector2[] FillOutline(EnemyKind kind, Vector2 origin, float cos, float sin, Vector2 p, float sx, float sy, float sway = 0f)
    {
        if (kind == EnemyKind.Wisp)
        {
            var o = _wispPoly;
            o[0] = Xform(origin, cos, sin, p + new Vector2(-15f * sx, -27f * sy));
            o[1] = Xform(origin, cos, sin, p + new Vector2(-4f * sx, -21f * sy));
            o[2] = Xform(origin, cos, sin, p + new Vector2(4f * sx, -21f * sy));
            o[3] = Xform(origin, cos, sin, p + new Vector2(15f * sx, -27f * sy));
            o[4] = Xform(origin, cos, sin, p + new Vector2(12f * sx, -11f * sy));
            o[5] = Xform(origin, cos, sin, p + new Vector2(15f * sx + sway * 0.4f, 3f));
            o[6] = Xform(origin, cos, sin, p + new Vector2(4f * sx + sway, 2f));
            o[7] = Xform(origin, cos, sin, p + new Vector2(sway, 9f));
            o[8] = Xform(origin, cos, sin, p + new Vector2(-4f * sx + sway * 0.7f, 2f));
            o[9] = Xform(origin, cos, sin, p + new Vector2(-14f * sx + sway * 0.4f, 5f));
            o[10] = Xform(origin, cos, sin, p + new Vector2(-13f * sx, -13f * sy));
            return o;
        }
        if (kind == EnemyKind.Charger)
        {
            var o = _chargerPoly;
            o[0] = Xform(origin, cos, sin, p + new Vector2(-13f * sx, 4f));
            o[1] = Xform(origin, cos, sin, p + new Vector2(-15f * sx, -18f * sy));
            o[2] = Xform(origin, cos, sin, p + new Vector2(-8f * sx, -30f * sy));
            o[3] = Xform(origin, cos, sin, p + new Vector2(0f, -24f * sy));
            o[4] = Xform(origin, cos, sin, p + new Vector2(8f * sx, -30f * sy));
            o[5] = Xform(origin, cos, sin, p + new Vector2(15f * sx, -18f * sy));
            o[6] = Xform(origin, cos, sin, p + new Vector2(13f * sx, 4f));
            return o;
        }
        if (kind == EnemyKind.Brute)
        {
            var o = _brutePoly;
            o[0] = Xform(origin, cos, sin, p + new Vector2(-26f * sx, 6f));
            o[1] = Xform(origin, cos, sin, p + new Vector2(-31f * sx, -26f * sy));
            o[2] = Xform(origin, cos, sin, p + new Vector2(-18f * sx, -46f * sy));
            o[3] = Xform(origin, cos, sin, p + new Vector2(-24f * sx, -56f * sy));
            o[4] = Xform(origin, cos, sin, p + new Vector2(-8f * sx, -44f * sy));
            o[5] = Xform(origin, cos, sin, p + new Vector2(8f * sx, -44f * sy));
            o[6] = Xform(origin, cos, sin, p + new Vector2(24f * sx, -56f * sy));
            o[7] = Xform(origin, cos, sin, p + new Vector2(18f * sx, -46f * sy));
            o[8] = Xform(origin, cos, sin, p + new Vector2(31f * sx, -26f * sy));
            o[9] = Xform(origin, cos, sin, p + new Vector2(26f * sx, 6f));
            return o;
        }
        var b = _bossPoly;
        b[0] = Xform(origin, cos, sin, p + new Vector2(-34f * sx, 8f));
        b[1] = Xform(origin, cos, sin, p + new Vector2(-42f * sx, -34f * sy));
        b[2] = Xform(origin, cos, sin, p + new Vector2(-24f * sx, -64f * sy));
        b[3] = Xform(origin, cos, sin, p + new Vector2(-36f * sx, -84f * sy));
        b[4] = Xform(origin, cos, sin, p + new Vector2(-12f * sx, -64f * sy));
        b[5] = Xform(origin, cos, sin, p + new Vector2(0f, -74f * sy));
        b[6] = Xform(origin, cos, sin, p + new Vector2(12f * sx, -64f * sy));
        b[7] = Xform(origin, cos, sin, p + new Vector2(36f * sx, -84f * sy));
        b[8] = Xform(origin, cos, sin, p + new Vector2(24f * sx, -64f * sy));
        b[9] = Xform(origin, cos, sin, p + new Vector2(42f * sx, -34f * sy));
        b[10] = Xform(origin, cos, sin, p + new Vector2(34f * sx, 8f));
        return b;
    }

    private Vector2[] CorpseBuffer(int len)
    {
        if (!_corpseScratch.TryGetValue(len, out var buf))
        {
            buf = new Vector2[len];
            _corpseScratch[len] = buf;
        }
        return buf;
    }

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
            float scale = 1f - t * 0.8f;
            var origin = center + Vector2.Up * (ease * 10f);
            var poly = FillOutline(c.Kind, origin, scale, 0f, -pivot, 1f, 1f);
            _canvas.DrawColoredPolygon(poly, new Color(0.16f + 0.63f * t, 0.06f + 0.2f * t, 0.03f, fade));
            var dot = ShadowTexture();
            for (int i = -2; i <= 2; i++)
            {
                var drift = center + new Vector2(i * c.Radius * 0.26f + Mathf.Sin(6f * t + i) * 4f, -t * (46f - 6f * Mathf.Abs(i)));
                float r = 2.3f - 1.6f * t;
                if (r > 0.2f)
                    _canvas.DrawTextureRect(dot, new Rect2(drift.X - r, drift.Y - r, r * 2f, r * 2f), false, new Color(1f, 0.64f, 0.18f, fade));
            }
            return;
        }

        int axis = Mathf.RoundToInt(c.KnockDir.Angle() * 16f / Mathf.Tau) & 15;
        var normal = Vector2.FromAngle(axis * Mathf.Tau / 16f);
        var tangent = new Vector2(-normal.Y, normal.X);
        var ink = new Color(0.08f, 0.06f, 0.12f, fade);
        var edge = new Color(c.RimColor.R, c.RimColor.G, c.RimColor.B, fade * 0.8f);
        float sc = 1f - t * t * 0.64f;
        for (int i = 0; i < 2; i++)
        {
            int sign = i == 0 ? 1 : -1;
            var origin = center + normal * (ease * weight * sign * 13f) + tangent * (sign * 7f * t);
            float ang = sign * t * 0.45f * weight;
            float cs = Mathf.Cos(ang) * sc;
            float sn = Mathf.Sin(ang) * sc;
            foreach (var poly in Half(c.Kind, (axis + 8 * i) & 15, pivot))
            {
                var dst = CorpseBuffer(poly.Length);
                for (int k = 0; k < poly.Length; k++)
                    dst[k] = Xform(origin, cs, sn, poly[k]);
                _canvas.DrawColoredPolygon(dst, ink);
                if (!c.LowVfx) _canvas.DrawPolyline(dst, edge, 1.4f, false);
            }
        }
        if (t < 0.42f)
        {
            var line = tangent * c.Radius * (0.8f + t);
            _canvas.DrawLine(center - line, center + line, new Color(1f, 0.94f, 0.77f, 1f - t / 0.42f), 2.3f, false);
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

        bool bladeInHand = _canvas is not InkActorRenderer actor || actor.V12BladeInHand;
        float swordAngle = facing + blade;
        float reach = heavy ? 52f : finisher ? 48f : 42f;
        if (swinging && bladeInHand)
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
        if (!bladeInHand)
        {
            // Empty hand commands the deployed weapon with a two-finger seal. No phantom sword or ghost arc.
            Vector2 fingers = (hand - elbow).Normalized();
            if (fingers.IsZeroApprox()) fingers = aim;
            Vector2 knuckle = fingers.Orthogonal() * 1.4f;
            Color skin = new(.98f,.87f,.78f);
            _canvas.DrawLine(hand+knuckle, hand+knuckle+fingers*7, skin, 2, true);
            _canvas.DrawLine(hand-knuckle, hand-knuckle+fingers*5, skin, 1.7f, true);
            return;
        }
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

        _quadPoly[0] = pos + new Vector2(-10, -24);
        _quadPoly[1] = pos + new Vector2(10, -24);
        _quadPoly[2] = pos + new Vector2(15, 4);
        _quadPoly[3] = pos + new Vector2(-15, 4);
        _canvas.DrawColoredPolygon(_quadPoly, tint);
        _canvas.DrawTextureRect(ShadowTexture(), new Rect2(pos.X - 8f, pos.Y - 37f, 16f, 16f), false, tint);
    }

    private void DrawDotQuad(Vector2 c, float r, Color col)
    {
        _quadPoly[0] = new Vector2(c.X, c.Y - r);
        _quadPoly[1] = new Vector2(c.X + r, c.Y);
        _quadPoly[2] = new Vector2(c.X, c.Y + r);
        _quadPoly[3] = new Vector2(c.X - r, c.Y);
        _canvas.DrawColoredPolygon(_quadPoly, col);
    }

    public void DrawEnemy(in EnemyPose e)
    {
        bool flash = e.Flash;
        float sx = 1f, sy = e.ScaleY, lean = e.Lean;

        if (e.Kind != EnemyKind.Wisp)
        {
            Vector2 step = e.Step;
            for (int leg = -1; leg <= 1; leg += 2)
            {
                var ankle = e.Pos + new Vector2(e.Radius * leg * 0.45f, 9f) + step * leg;
                _canvas.DrawLine(e.Pos + new Vector2(leg * 5, -6), ankle, new Color(.12f, .1f, .16f), e.Radius * 0.38f, false);
                _canvas.DrawLine(ankle, ankle + new Vector2(e.FacingX * 5, 1), new Color(.23f, .18f, .22f), 5f, false);
            }
        }

        float cos = Mathf.Abs(lean) < 0.0001f ? 1f : Mathf.Cos(lean);
        float sin = Mathf.Abs(lean) < 0.0001f ? 0f : Mathf.Sin(lean);
        Vector2 origin = e.Pos;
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
            int col = flash ? (e.HitReact > 0.7f ? 4 : 3) : (e.Burning ? 1 : e.ThunderMarked ? 2 : 0);
            int row = e.FacingX < 0f ? 1 : 0;
            Vector2 pos = origin + p;
            float drawW = WispCell * sx;
            float drawH = WispCell * sy;
            var dst = new Rect2(pos.X - WispPivotX * sx, pos.Y - WispPivotY * sy, drawW, drawH);
            var src = new Rect2(col * WispCell, row * WispCell, WispCell, WispCell);
            _canvas.DrawTextureRectRegion(WispAtlas(), dst, src);
        }
        else if (e.Kind == EnemyKind.Charger)
        {
            var body = FillOutline(e.Kind, origin, cos, sin, p, sx, sy);
            _canvas.DrawColoredPolygon(body, inkFill);
            _canvas.DrawPolyline(body, rim, 2.2f, false);
            Vector2 spearDir = e.AttackDir.Rotated(-lean);
            Vector2 spearBase = p + new Vector2(0, -12f);
            _canvas.DrawLine(
                Xform(origin, cos, sin, spearBase - spearDir * 14f),
                Xform(origin, cos, sin, spearBase + spearDir * (e.Charging ? 44f : 32f - 7f * e.Windup)),
                new Color(0.88f, 0.22f, 0.28f, 1f), 3.0f, false);
            if (!flash)
            {
                var eye = Xform(origin, cos, sin, p + new Vector2(e.FacingX * 4f, -17f * sy));
                DrawDotQuad(eye, 3.2f, new Color(1f, 0.32f, 0.35f));
            }
        }
        else if (e.Kind == EnemyKind.Brute)
        {
            var body = FillOutline(e.Kind, origin, cos, sin, p, sx, sy);
            _canvas.DrawColoredPolygon(body, inkFill);
            _canvas.DrawPolyline(body, flash ? Colors.White : new Color(0.88f, 0.34f, 0.26f, 0.92f), 2.8f, false);
            if (!flash)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var pauldron = p + new Vector2((20 + 4 * e.Windup) * side, -27 - 11 * e.Windup + 8 * e.Slam);
                    _quadPoly[0] = Xform(origin, cos, sin, pauldron + new Vector2(-11 * side, -4));
                    _quadPoly[1] = Xform(origin, cos, sin, pauldron + new Vector2(6 * side, -10));
                    _quadPoly[2] = Xform(origin, cos, sin, pauldron + new Vector2(12 * side, 6));
                    _quadPoly[3] = Xform(origin, cos, sin, pauldron + new Vector2(-6 * side, 10));
                    _canvas.DrawColoredPolygon(_quadPoly, new Color(.33f, .2f, .21f));
                    _canvas.DrawLine(Xform(origin, cos, sin, pauldron + new Vector2(-8 * side, 0)),
                        Xform(origin, cos, sin, pauldron + new Vector2(8 * side, -5)), new Color(.73f, .45f, .29f), 2f, false);
                    _canvas.DrawLine(Xform(origin, cos, sin, p + new Vector2(6 * side, -10)),
                        Xform(origin, cos, sin, p + new Vector2(20 * side, -14)), new Color(.48f, .31f, .25f), 3f, false);
                }
                var core = Xform(origin, cos, sin, p + new Vector2(0, -21f * sy));
                DrawDotQuad(core, 7f, new Color(0.95f, 0.28f, 0.22f, 0.85f));
                var eyeL = Xform(origin, cos, sin, p + new Vector2(-7f, -35f * sy));
                var eyeR = Xform(origin, cos, sin, p + new Vector2(7f, -35f * sy));
                DrawDotQuad(eyeL, 3.6f, new Color(1.0f, 0.55f, 0.25f));
                DrawDotQuad(eyeR, 3.6f, new Color(1.0f, 0.55f, 0.25f));
            }
            float pct = e.Health;
            var barPos = Xform(origin, cos, sin, new Vector2(p.X - 30f, p.Y - 64f));
            _canvas.DrawRect(new Rect2(barPos.X, barPos.Y, 60f, 6f), new Color(0.04f, 0.04f, 0.07f, 0.85f), true);
            _canvas.DrawRect(new Rect2(barPos.X + 1f, barPos.Y + 1f, 58f * pct, 4f), new Color(0.92f, 0.26f, 0.28f, 1f), true);
        }
        else // Boss: 墨渊镇关将
        {
            bool enraged = e.Health < .5f;
            float capeSway = Mathf.Sin(e.Time * 4.5f) * 9f;
            _cloakPoly[0] = Xform(origin, cos, sin, p + new Vector2(-32f, -52f));
            _cloakPoly[1] = Xform(origin, cos, sin, p + new Vector2(32f, -52f));
            _cloakPoly[2] = Xform(origin, cos, sin, p + new Vector2(46f + capeSway, 12f));
            _cloakPoly[3] = Xform(origin, cos, sin, p + new Vector2(capeSway * 0.7f, 18f));
            _cloakPoly[4] = Xform(origin, cos, sin, p + new Vector2(-46f + capeSway, 12f));
            _canvas.DrawColoredPolygon(_cloakPoly, flash ? Colors.White : new Color(0.28f, 0.06f, 0.11f, 0.92f));

            var armor = FillOutline(e.Kind, origin, cos, sin, p, sx, sy);
            _canvas.DrawColoredPolygon(armor, inkFill);
            _canvas.DrawPolyline(armor, flash ? Colors.White : (enraged ? new Color(1f, 0.42f, 0.22f) : new Color(0.95f, 0.24f, 0.30f)), 3.5f, true);

            Vector2 hBase = p + new Vector2(e.FacingX * 26f, 8f);
            Vector2 hTop = p + new Vector2(e.FacingX * 42f, -86f - e.Windup * 18f + e.Slam * 24f);
            _canvas.DrawLine(Xform(origin, cos, sin, hBase), Xform(origin, cos, sin, hTop), new Color(0.22f, 0.18f, 0.22f), 5.5f, true);
            _quadPoly[0] = Xform(origin, cos, sin, hTop + new Vector2(0, -14f));
            _quadPoly[1] = Xform(origin, cos, sin, hTop + new Vector2(e.FacingX * 26f, 10f));
            _quadPoly[2] = Xform(origin, cos, sin, hTop + new Vector2(e.FacingX * 8f, 28f));
            _quadPoly[3] = Xform(origin, cos, sin, hTop + new Vector2(0, 14f));
            _canvas.DrawColoredPolygon(_quadPoly, new Color(0.95f, 0.22f, 0.26f, 0.95f));

            if (!flash)
            {
                var core = Xform(origin, cos, sin, p + new Vector2(0, -32f * sy));
                DrawDotQuad(core, 10.5f, enraged ? new Color(1f, 0.55f, 0.18f) : new Color(0.96f, 0.22f, 0.26f));
                var eyeL = Xform(origin, cos, sin, p + new Vector2(-10f, -52f * sy));
                var eyeR = Xform(origin, cos, sin, p + new Vector2(10f, -52f * sy));
                DrawDotQuad(eyeL, 4.8f, new Color(1.0f, 0.72f, 0.28f));
                DrawDotQuad(eyeR, 4.8f, new Color(1.0f, 0.72f, 0.28f));
            }
        }

        if (e.Burning && !flash)
        {
            float heat = 0.35f + 0.18f * Mathf.Sin(e.Time * 16f + e.Id);
            float r = e.Radius * 0.24f;
            var bp = Xform(origin, cos, sin, p + new Vector2(0f, -10f * sy));
            DrawDotQuad(bp, r, new Color(1f, 0.42f, 0.1f, heat));
        }
        if (e.ThunderMarked && e.HitReact < 0.2f)
            _canvas.DrawLine(
                Xform(origin, cos, sin, p + new Vector2(-e.Radius * 0.2f, -e.Radius * 0.8f)),
                Xform(origin, cos, sin, p + new Vector2(e.Radius * 0.15f, -e.Radius * 0.2f)),
                new Color(0.75f, 0.62f, 1f, 0.55f), 1.3f, false);

        if (e.HitReact > 0.18f)
        {
            Vector2 n = new(-e.HitDir.Y, e.HitDir.X);
            Vector2 cut = p - e.HitDir * (e.Radius * 0.35f);
            float len = e.Radius * (0.45f + e.HitReact * 0.35f);
            Color cutCol = e.HitReact > 0.75f ? new Color(1f, 0.94f, 0.72f, e.HitReact) : new Color(0.95f, 0.96f, 1f, e.HitReact * 0.8f);
            _canvas.DrawLine(
                Xform(origin, cos, sin, cut - n * len),
                Xform(origin, cos, sin, cut + n * len),
                cutCol, e.Kind == EnemyKind.Brute ? 2.4f : 1.6f, false);
        }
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
