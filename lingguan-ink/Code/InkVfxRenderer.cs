using System;
using Godot;

namespace LingguanInk;

public partial class InkVfxRenderer : Node2D
{
    private CombatWorld? _world;
    private readonly Vector2[] _cut = new Vector2[4];

    private readonly Vector2[] _lotusCenters = new Vector2[4];

    private void DrawLotus(ShockRingVfx ring, float radius, float alpha, ref int count, bool simple)
    {
        // Keep the center of every detonation. Only isolated blasts draw a full bloom.
        DrawCircle(ring.Pos, 4f + 7f * alpha, new Color(1f, .42f, .09f, alpha * .62f));
        if (count >= (simple ? 1 : _lotusCenters.Length)) return;
        for (int j = 0; j < count; j++)
            if (_lotusCenters[j].DistanceSquaredTo(ring.Pos) < ring.EndRadius * ring.EndRadius * 1.6f) return;
        _lotusCenters[count++] = ring.Pos;
        Color amber = new(1f, .48f, .08f, alpha * .72f);
        for (int k = 0; k < 6; k++)
        {
            float a = k * Mathf.Tau / 6f;
            DrawArc(ring.Pos, radius, a-.26f, a+.26f, 6, amber, 2.2f, true);
            if (simple) continue;
            var ray = Vector2.FromAngle(a) * radius;
            var wing = new Vector2(-ray.Y, ray.X) * .14f;
            var tip = ring.Pos + ray*.88f;
            var mid = ring.Pos + ray*.52f;
            DrawLine(mid-wing, tip, amber, 2f, true);
            DrawLine(mid+wing, tip, amber, 2f, true);
            DrawLine(ring.Pos + ray*.22f, mid, new Color(1f,.74f,.25f,alpha*.65f), 3f, true);
        }
    }

    public void Bind(CombatWorld world) => _world = world;

    public override void _Draw()
    {
        if (_world == null) return;

        // 0. Glowing magnetized Spirit XP Orbs
        for (int i = 0; i < _world.XpOrbs.Count; i++)
        {
            var orb = _world.XpOrbs[i];
            float pulse = 0.85f + Mathf.Sin(_world.ElapsedTime * 11f + i) * 0.15f;
            DrawCircle(orb.Pos, 9.5f * pulse, new Color(0.45f, 0.96f, 0.86f, 0.30f));
            DrawCircle(orb.Pos, 4.5f * pulse, new Color(0.88f, 1.0f, 0.96f, 0.95f));
            if (orb.Magnetized && orb.Vel.LengthSquared() > 100f)
                DrawLine(orb.Pos, orb.Pos - orb.Vel.Normalized() * 18f, new Color(0.55f, 0.98f, 0.88f, 0.55f), 3.0f, true);
        }

        int blooms = 0;
        // 1. Shockwave rings
        for (int i = 0; i < _world.ShockRings.Count; i++)
        {
            var r = _world.ShockRings[i];
            float t = r.Age / r.Duration;
            float eased = 1f - (1f - t) * (1f - t);
            float rad = Mathf.Lerp(r.StartRadius, r.EndRadius, eased);
            float alpha = (1f - t) * 0.85f;
            if (r.Lotus)
            {
                DrawLotus(r, rad, alpha, ref blooms, _world.LowVfx);
                continue;
            }
            float a0 = r.ArcSpan > 0.2f ? r.ArcCenter - r.ArcSpan * 0.5f : 0f;
            float a1 = r.ArcSpan > 0.2f ? r.ArcCenter + r.ArcSpan * 0.5f : Mathf.Tau;
            DrawArc(r.Pos, rad, a0, a1, r.ArcSpan > 0.2f ? 22 : 40, new Color(r.Color.R, r.Color.G, r.Color.B, alpha), r.Width * (1f - t * 0.5f), true);
        }

        // 2. Multi-layered tapered sword slash crescents
        for (int i = 0; i < _world.Slashes.Count; i++)
            DrawSlashCrescent(_world.Slashes[i]);

        // 3. Directional impact slash-flashes (Warm Snow Attack_Hit / ImpactWhite inspired!)
        for (int i = 0; i < _world.HitFlashes.Count; i++)
        {
            var hf = _world.HitFlashes[i];
            float t = hf.Age / hf.Duration;
            float fade = 1f - t;
            float len = hf.Size * (0.75f + t * 0.65f);
            float thick = (hf.IsCrit ? 8.5f : 5.5f) * fade;
            if (fade <= 0.04f || thick < 0.8f || len < 2f) continue;
            Vector2 fwd = Vector2.FromAngle(hf.Angle);
            Vector2 side = new Vector2(-fwd.Y, fwd.X);

            // Main razor cut streak + subtle perpendicular star cross
            _cut[0] = hf.Pos + fwd * len;
            _cut[1] = hf.Pos + side * thick;
            _cut[2] = hf.Pos - fwd * len;
            _cut[3] = hf.Pos - side * thick;
            DrawColoredPolygon(_cut, new Color(hf.Tint.R, hf.Tint.G, hf.Tint.B, fade * 0.85f));
            DrawLine(hf.Pos - fwd * (len * 0.85f), hf.Pos + fwd * (len * 0.85f), new Color(1f, 1f, 1f, fade), Mathf.Max(1.5f, thick * 0.42f), true);
            DrawLine(hf.Pos - side * (len * 0.35f), hf.Pos + side * (len * 0.35f), new Color(1f, 1f, 1f, fade * 0.85f), 2.0f, true);
        }

        // 4. Heavy piercing crescent waves
        for (int i = 0; i < _world.Waves.Count; i++)
            DrawCrescentWave(_world.Waves[i]);

        // 5. Flying spirit swords + luminous trails
        for (int i = 0; i < _world.FlyingSwords.Count; i++)
            DrawFlyingSword(_world.FlyingSwords[i]);

        // 6. Branching lightning bolts
        for (int i = 0; i < _world.LightningBolts.Count; i++)
        {
            var b = _world.LightningBolts[i];
            if (b.Points.Length < 2) continue;
            float life = 1f - b.Age / b.Duration;
            DrawPolyline(b.Points, new Color(b.Tint.R, b.Tint.G, b.Tint.B, life * 0.72f), b.Width * 2.6f, true);
            DrawPolyline(b.Points, new Color(0.96f, 0.94f, 1.0f, life), b.Width * 0.9f, true);
        }

        // 7. Q Ultimate — 万剑归宗 descending spirit sword storm
        for (int i = 0; i < _world.UltDrops.Count; i++)
            DrawUltDrop(_world.UltDrops[i]);

        // 8. Additive sparks & spirit embers
        for (int i = 0; i < _world.Particles.Count; i++)
        {
            var p = _world.Particles[i];
            if (!p.Additive) continue;
            float life = 1f - p.Age / p.Duration;
            Color col = new Color(p.Color.R, p.Color.G, p.Color.B, life * 0.92f);
            if (p.Elongated && p.Vel.LengthSquared() > 25f)
            {
                Vector2 dir = p.Vel.Normalized();
                DrawLine(p.Pos - dir * (p.Size * 2.2f * life), p.Pos + dir * (p.Size * 1.1f), col, p.Size * 0.65f * life, true);
            }
            else
            {
                DrawCircle(p.Pos, p.Size * life, col);
            }
        }
    }

    private void DrawSlashCrescent(SlashArcVfx s)
    {
        float t = s.Age / s.Duration;
        float alpha = (1f - t * t) * (s.IsShadow ? 0.55f : 0.95f);
        if (alpha <= 0.01f) return;

        // The hit is already resolved, so the blade is on the contact arc at age 0
        // and the tail catches up afterward. Hitstop freezes this pose.
        float headT = s.HeadProgress;
        float tailT = s.IsBasicSlash
            ? Mathf.SmoothStep(0.16f, 0.96f, t) * 0.97f
            : Mathf.Lerp(0.2f, 0.9f, Mathf.Clamp(t * 1.35f, 0f, 1f));
        if (headT <= tailT + 0.03f) return;

        float startA = s.CenterAngle - s.ArcSpan * 0.5f * s.SwingSign;
        float a0 = startA + s.ArcSpan * tailT * s.SwingSign;
        float a1 = s.CenterAngle + s.HeadOffset;

        Color outer = SwordManual.SchoolPrimary(s.School);
        Color core = SwordManual.SchoolCore(s.School);
        if (s.IsBasicSlash)
        {
            DrawBasicSlash(s, a0, a1, t, alpha, outer, core);
            return;
        }
        float reach = s.IsHeavy ? 52f : s.IsShadow ? 40f : 44f;
        float band = s.IsShadow ? 8f : s.IsHeavy ? 18f : s.School == SwordSchool.ReturnEdge ? 9f : 12f;
        if (s.School == SwordSchool.Lantern) band += 3f;

        DrawTaperedArcPolygon(s.Pos, reach, band * 1.4f, a0, a1, new Color(outer.R, outer.G, outer.B, alpha * 0.22f), 6f);
        DrawTaperedArcPolygon(s.Pos, reach, band * 0.55f, a0, a1, new Color(outer.R, outer.G, outer.B, alpha * 0.75f), 10f);
        DrawTaperedArcPolygon(s.Pos, reach + 2f, s.School == SwordSchool.ReturnEdge ? 2.4f : 3.6f,
            Mathf.Lerp(a0, a1, 0.45f), a1, new Color(core.R, core.G, core.B, alpha), 14f);

        if (s.School == SwordSchool.Thunder && !s.IsShadow)
        {
            Vector2 prev = s.Pos + Vector2.FromAngle(a0) * reach;
            for (int i = 1; i <= 5; i++)
            {
                float u = Mathf.Lerp(0f, 1f, i / 5f);
                float ang = Mathf.Lerp(a0, a1, u);
                Vector2 p = s.Pos + Vector2.FromAngle(ang) * (reach + Mathf.Sin(i * 2.3f + s.CenterAngle) * 7f);
                DrawLine(prev, p, new Color(core.R, core.G, core.B, alpha * 0.85f), 1.6f, true);
                prev = p;
            }
        }

        Vector2 tip = s.Pos + Vector2.FromAngle(a1) * (reach + 2f);
        Vector2 tangent = Vector2.FromAngle(a1 + Mathf.Pi * 0.5f * s.SwingSign);
        DrawLine(tip, tip + tangent * (s.IsHeavy ? 16f : 9f), new Color(1f, 1f, 1f, alpha * 0.9f), s.IsHeavy ? 2.4f : 1.5f, true);
    }

    // The hand follows the contact angle. The sword energy extends to the attack radius.
    private void DrawBasicSlash(SlashArcVfx s, float tail, float head, float t, float alpha, Color outer, Color core)
    {
        bool simple = _world!.LowVfx;
        float r = s.Radius;
        float width = s.Thickness * (s.IsShadow ? .78f : 1f);
        float strength = alpha * (1f - Mathf.SmoothStep(.50f, .98f, t));
        if (strength < .025f) return;
        Color Tint(Color c, float opacity) => new(c.R, c.G, c.B, opacity * strength);

        // A translucent inside sweep, a saturated edge, then a short white-hot cutting line.
        if (!simple)
            DrawTaperedArcPolygon(s.Pos, r - width * .38f, width * 1.55f, tail, head, Tint(outer, .31f));
        DrawTaperedArcPolygon(s.Pos, r, width * .68f, tail, head, Tint(outer, .82f));
        DrawTaperedArcPolygon(s.Pos, r + 5f, width * .23f, Mathf.Lerp(tail, head, .22f), head, Tint(core, 1f));
        if (simple || s.IsShadow) return;

        DrawTaperedArcPolygon(s.Pos, r * .76f, width * .12f, Mathf.Lerp(tail, head, .12f),
            Mathf.Lerp(tail, head, .8f), Tint(outer, .58f));
        Vector2 dir = Vector2.FromAngle(head);
        Vector2 tangent = new Vector2(-dir.Y, dir.X) * s.SwingSign;
        Vector2 tip = s.Pos + dir * (r + 5f);
        float spark = Mathf.Max(0f, 1f - t / .55f) * (s.IsHeavy ? 24f : 15f);
        if (spark > 1f)
        {
            DrawLine(tip - tangent * spark, tip + tangent * spark, Tint(Colors.White, .96f), 2.5f, true);
            DrawLine(tip - dir * spark * .7f, tip + dir * spark * .7f, Tint(core, .88f), 1.9f, true);
        }
        if (s.School == SwordSchool.Thunder)
        {
            Vector2 last = s.Pos + Vector2.FromAngle(tail) * r;
            for (int i = 1; i <= 12; i++)
            {
                float angle = Mathf.Lerp(tail, head, i / 12f);
                Vector2 point = s.Pos + Vector2.FromAngle(angle) * (r - width * .66f + Mathf.Sin(i * 2.3f) * 8f);
                DrawLine(last, point, Tint(core, .78f), 1.8f, true);
                last = point;
            }
        }
    }

    private readonly Vector2[] _wideArc = new Vector2[74];
    private readonly Vector2[] _shortArc = new Vector2[30];

    private void DrawTaperedArcPolygon(Vector2 center, float radius, float maxWidth, float a0, float a1, Color color, float inner = 8f)
    {
        var poly = Mathf.Abs(a1 - a0) > 2f ? _wideArc : _shortArc;
        int steps = poly.Length / 2 - 1;
        for (int i = 0; i <= steps; i++)
        {
            float u = (float)i / steps;
            float angle = Mathf.Lerp(a0, a1, u);
            float profile = Mathf.Sin(Mathf.Pow(u, 0.65f) * Mathf.Pi);
            float halfW = maxWidth * 0.5f * profile;
            Vector2 dir = Vector2.FromAngle(angle);
            poly[i] = center + dir * (radius + halfW);
            poly[poly.Length - 1 - i] = center + dir * Mathf.Max(inner, radius - halfW);
        }
        DrawColoredPolygon(poly, color);
    }

    private void DrawCrescentWave(WaveProjectile w)
    {
        if (w.Cyclone)
        {
            float spin = w.Age * 12f + w.Dir.Angle();
            float opacity = Mathf.Clamp((w.Duration - w.Age) * 7f, 0f, 1f);
            Color ink = SwordManual.SchoolPrimary(w.School);
            for (int layer = 0; layer < (_world!.LowVfx ? 2 : 4); layer++)
            {
                float r = w.RotorRadius * (1f - .19f * layer);
                float start = spin - layer * 1.12f;
                var center = w.Pos + Vector2.FromAngle(start) * (r * .075f);
                for (int arm = 0; arm < 2; arm++, start += Mathf.Pi)
                {
                    DrawTaperedArcPolygon(center, r, 18f, start, start + 2.65f,
                        new Color(ink.R, ink.G, ink.B, opacity * .48f), r * .76f);
                    DrawArc(center, r, start + 1.05f, start + 2.6f, 24,
                        new Color(.88f, 1f, 1f, opacity * .85f), 2.6f, true);
                }
            }
            return;
        }
        float life = 1f - w.Age / w.Duration;
        float angle = w.Dir.Angle();
        Color outer = SwordManual.SchoolPrimary(w.School);
        Color core = SwordManual.SchoolCore(w.School);
        Vector2 origin = w.Pos - w.Dir * (w.Radius * 0.62f);

        DrawTaperedArcPolygon(origin, w.Radius * 0.9f, 16f, angle - 0.7f, angle + 0.7f, new Color(outer.R, outer.G, outer.B, life * 0.28f), w.Radius * 0.55f);
        DrawTaperedArcPolygon(origin, w.Radius * 0.94f, 7f, angle - 0.62f, angle + 0.62f, new Color(outer.R, outer.G, outer.B, life * 0.8f), w.Radius * 0.7f);
        DrawTaperedArcPolygon(origin, w.Radius * 0.97f, 2.6f, angle - 0.5f, angle + 0.5f, new Color(core.R, core.G, core.B, life), w.Radius * 0.82f);
    }

    private void DrawFlyingSword(FlyingSwordState sw)
    {
        Color outer = SwordManual.SchoolPrimary(sw.School);
        Color core = SwordManual.SchoolCore(sw.School);

        for (int i = 0; i < sw.Trail.Length - 1; i++)
        {
            float t = 1f - (float)i / sw.Trail.Length;
            DrawLine(sw.Trail[i], sw.Trail[i + 1], new Color(outer.R, outer.G, outer.B, t * 0.65f), 7f * t, true);
        }

        Vector2 fwd = Vector2.FromAngle(sw.Angle);
        Vector2 side = new Vector2(-fwd.Y, fwd.X);
        Vector2[] blade = { sw.Pos + fwd * 22f, sw.Pos + side * 4.5f, sw.Pos - fwd * 14f, sw.Pos - side * 4.5f };
        DrawColoredPolygon(blade, outer);
        DrawLine(sw.Pos - fwd * 10f, sw.Pos + fwd * 21f, core, 2.5f, true);
    }

    private void DrawUltDrop(UltSwordDrop d)
    {
        Color outer = SwordManual.SchoolPrimary(d.School);
        Color core = SwordManual.SchoolCore(d.School);

        if (!d.Impacted)
        {
            float p = Mathf.Clamp(d.Age / d.FallTime, 0f, 1f);
            DrawArc(d.TargetPos, 32f * (1f - p * 0.4f), 0f, Mathf.Tau, 20, new Color(outer.R, outer.G, outer.B, 0.75f), 2.2f, true);
            float height = Mathf.Lerp(540f, 0f, p * p);
            Vector2 tip = d.TargetPos + new Vector2(d.Tilt * height, -height);
            DrawLine(tip + new Vector2(d.Tilt * 95f, -95f), tip, new Color(outer.R, outer.G, outer.B, 0.9f), 9f, true);
            DrawLine(tip + new Vector2(d.Tilt * 85f, -85f), tip, core, 3.5f, true);
        }
        else
        {
            float lingerT = (d.Age - d.FallTime) / d.LingerTime;
            float fade = 1f - lingerT;
            if (lingerT < 0.35f)
            {
                float beamA = (1f - lingerT / 0.35f) * 0.65f;
                DrawLine(d.TargetPos + new Vector2(0, -340f), d.TargetPos, new Color(outer.R, outer.G, outer.B, beamA), 26f * (1f - lingerT), true);
                DrawLine(d.TargetPos + new Vector2(0, -340f), d.TargetPos, new Color(core.R, core.G, core.B, beamA), 9f * (1f - lingerT), true);
            }

            Vector2 hilt = d.TargetPos + new Vector2(d.Tilt * 68f, -68f);
            Vector2 cross = new Vector2(12f, d.Tilt * 12f);
            DrawLine(d.TargetPos, hilt, new Color(outer.R, outer.G, outer.B, fade * 0.85f), 7f, true);
            DrawLine(d.TargetPos, hilt, new Color(core.R, core.G, core.B, fade), 2.8f, true);
            DrawLine(hilt - cross, hilt + cross, new Color(core.R, core.G, core.B, fade * 0.9f), 3.2f, true);
        }
    }
}
