using System;
using Godot;

namespace LingguanInk;

public partial class InkVfxRenderer : Node2D
{
    private CombatWorld? _world;
    internal InkWindAshLayer? WindAsh;
    private readonly Vector2[] _cut = new Vector2[4];

    private readonly Vector2[] _lotusCenters = new Vector2[4];
    private ImageTexture? _orbTex;

    private static ImageTexture BakeOrbTexture()
    {
        const int sz = 32;
        var rgba = new byte[sz * sz * 4];
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float dx = (x - half) / half;
            float dy = (y - half) / half;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float halo = r >= 1f ? 0f : (1f - r) * (1f - r) * 0.45f;
            float core = r >= 0.52f ? 0f : Mathf.SmoothStep(0.52f, 0.22f, r);
            float a = Mathf.Clamp(halo + core, 0f, 1f);
            byte c = (byte)Mathf.RoundToInt(Mathf.Lerp(200f, 255f, core));
            int idx = (y * sz + x) * 4;
            rgba[idx] = c;
            rgba[idx + 1] = 255;
            rgba[idx + 2] = 250;
            rgba[idx + 3] = (byte)Mathf.RoundToInt(a * 255f);
        }
        using var img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, rgba);
        return ImageTexture.CreateFromImage(img);
    }

    // Directional flare adapted from PixelFX's Hit spark. See THIRD-PARTY-NOTICES.md.
    // Draw only an existing contact; leave particles, hitstop and timing to the game.
    private void DrawHitSpark(HitFlashVfx hit, bool lowFx, SlashArcVfx? swing)
    {
        if (hit.Duration <= 0f || hit.Age >= hit.Duration) return;
        float progress = Mathf.Clamp(hit.Age / hit.Duration, 0f, 1f);
        float fade = 1f - progress;
        float snap = Mathf.SmoothStep(0f, .045f, hit.Age);
        Vector2 forward = Vector2.FromAngle(hit.Angle);
        Vector2 side = forward.Orthogonal();
        float reach = hit.Size * Mathf.Lerp(.91f, 1.16f, snap);
        float width = (hit.IsCrit ? 4.2f : 3.1f) * Mathf.Lerp(1f, .31f, snap);
        Color chalk = new(.94f, .90f, .81f);
        Color ink = chalk.Lerp(hit.Tint, .24f + .48f * snap);

        // A supporting sword gets a small directional glint at the actual contact.
        // Keep the full PixelFX flare for the player's strike and distant contacts.
        float focus = hit.AutoFlight ? MeleeOverlap(swing, hit.Pos) : 0f;
        if (focus > .01f)
        {
            reach *= 1f - .36f * focus;
            width *= 1f - .32f * focus;
            fade *= 1f - .24f * focus;
            lowFx = true;
        }

        // The forward ray lengthens as the short rear edge burns away.
        float heel = hit.Size * Mathf.Lerp(.28f, -.28f, snap);
        Vector2 shoulder = hit.Pos + forward * Mathf.Max(0f, -heel);
        _cut[0] = hit.Pos + forward * reach;
        _cut[1] = shoulder + side * width;
        _cut[2] = hit.Pos - forward * heel;
        _cut[3] = shoulder - side * width;
        // For a spent heel, move both shoulders forward into the taper, not onto its start.
        if (heel <= 0f)
        {
            Vector2 row = shoulder + forward * (reach + heel) * .16f;
            _cut[1] = row + side * width;
            _cut[3] = row - side * width;
        }
        DrawColoredPolygon(_cut, new Color(ink.R, ink.G, ink.B, fade * (.90f - .22f * snap)));

        float split = 1f - Mathf.SmoothStep(.014f, .043f, hit.Age);
        if (split <= .01f) return;
        // Normal detail gets the short unequal arms in one sliver, not a second white cross.
        if (!lowFx)
        {
            Vector2 skew = (forward * .38f + side).Normalized();
            DrawSparkDiamond(hit.Pos, skew, hit.Size * .39f * split, hit.Size * .18f * split,
                width * .47f, new Color(ink.R, ink.G, ink.B, .60f * split));
        }
        float core = (hit.IsCrit ? 4.1f : 2.9f) * (.51f + .49f * split);
        DrawSparkDiamond(hit.Pos, forward, core * 1.16f, core, core * .74f,
            new Color(chalk.R, chalk.G, chalk.B, .96f * split));
    }

    private void DrawSparkDiamond(Vector2 at, Vector2 forward, float front, float back,
        float width, Color color)
    {
        Vector2 side = forward.Orthogonal() * width;
        _cut[0] = at + forward * front;
        _cut[1] = at + side;
        _cut[2] = at - forward * back;
        _cut[3] = at - side;
        DrawColoredPolygon(_cut, color);
    }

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
        _orbTex ??= BakeOrbTexture();

        Vector2 cam = _world.CameraPos;
        Vector2 halfView = GetViewportRect().Size * 0.5f + new Vector2(160f, 160f);
        float minX = cam.X - halfView.X, maxX = cam.X + halfView.X;
        float minY = cam.Y - halfView.Y, maxY = cam.Y + halfView.Y;

        // 0. Glowing magnetized Spirit XP Orbs (batched texture quads)
        var orbCol = new Color(0.55f, 0.98f, 0.90f, 0.95f);
        for (int i = 0; i < _world.XpOrbs.Count; i++)
        {
            var orb = _world.XpOrbs[i];
            if (orb.Pos.X < minX || orb.Pos.X > maxX || orb.Pos.Y < minY || orb.Pos.Y > maxY) continue;
            float pulse = 0.85f + Mathf.Sin(_world.ElapsedTime * 11f + i) * 0.15f;
            float r = 10.5f * pulse;
            DrawTextureRect(_orbTex, new Rect2(orb.Pos.X - r, orb.Pos.Y - r, r * 2f, r * 2f), false, orbCol);
            if (orb.Magnetized && orb.Vel.LengthSquared() > 100f)
                DrawLine(orb.Pos, orb.Pos - orb.Vel.Normalized() * 18f, new Color(0.55f, 0.98f, 0.88f, 0.55f), 3.0f, false);
        }

        int blooms = 0;
        // 1. Shockwave rings
        for (int i = 0; i < _world.ShockRings.Count; i++)
        {
            var r = _world.ShockRings[i];
            if (r.Pos.X < minX - r.EndRadius || r.Pos.X > maxX + r.EndRadius || r.Pos.Y < minY - r.EndRadius || r.Pos.Y > maxY + r.EndRadius) continue;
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
            DrawArc(r.Pos, rad, a0, a1, r.ArcSpan > 0.2f ? 18 : 32, new Color(r.Color.R, r.Color.G, r.Color.B, alpha), r.Width * (1f - t * 0.5f), false);
        }

        // 2. Multi-layered tapered sword slash crescents
        for (int i = 0; i < _world.Slashes.Count; i++)
            DrawSlashCrescent(_world.Slashes[i]);

        // ActiveSwing may outlive its arc. Only a still-rendered primary light counts.
        var melee = _world.Hero.ActiveSwing;
        if (melee is not { IsBasicSlash: true, IsShadow: false } || !_world.Slashes.Contains(melee))
            melee = null;

        // 3. Resolved hit sparks, below actual danger ink.
        for (int i = 0; i < _world.HitFlashes.Count; i++)
        {
            var hf = _world.HitFlashes[i];
            if (hf.Pos.X < minX || hf.Pos.X > maxX || hf.Pos.Y < minY || hf.Pos.Y > maxY) continue;
            DrawHitSpark(hf, _world.LowVfx, melee);
        }

        // 4. Heavy piercing crescent waves
        for (int i = 0; i < _world.Waves.Count; i++)
            if (WindAsh?.Owns(_world.Waves[i]) != true) DrawCrescentWave(_world.Waves[i]);

        // 5. Flying spirit swords + luminous trails
        for (int i = 0; i < _world.FlyingSwords.Count; i++)
            DrawFlyingSword(_world.FlyingSwords[i], _world.LowVfx, melee);

        // 6. Branching lightning bolts
        for (int i = 0; i < _world.LightningBolts.Count; i++)
        {
            var b = _world.LightningBolts[i];
            if (b.Points.Length < 2) continue;
            float life = 1f - b.Age / b.Duration;
            DrawPolyline(b.Points, new Color(b.Tint.R, b.Tint.G, b.Tint.B, life * 0.72f), b.Width * 2.6f, false);
            DrawPolyline(b.Points, new Color(0.96f, 0.94f, 1.0f, life), b.Width * 0.9f, false);
        }

        // 7. Q Ultimate — 万剑归宗 descending spirit sword storm
        for (int i = 0; i < _world.UltDrops.Count; i++)
            DrawUltDrop(_world.UltDrops[i]);

        // 8. Additive sparks & spirit embers (culled & batched)
        for (int i = 0; i < _world.Particles.Count; i++)
        {
            var p = _world.Particles[i];
            if (!p.Additive) continue;
            if (p.Pos.X < minX || p.Pos.X > maxX || p.Pos.Y < minY || p.Pos.Y > maxY) continue;
            float life = 1f - p.Age / p.Duration;
            Color col = new Color(p.Color.R, p.Color.G, p.Color.B, life * 0.92f);
            if (p.Elongated && p.Vel.LengthSquared() > 25f)
            {
                Vector2 dir = p.Vel.Normalized();
                DrawLine(p.Pos - dir * (p.Size * 2.2f * life), p.Pos + dir * (p.Size * 1.1f), col, p.Size * 0.65f * life, false);
            }
            else
            {
                float r = p.Size * life * 1.4f;
                if (r > 0.25f) DrawTextureRect(_orbTex, new Rect2(p.Pos.X - r, p.Pos.Y - r, r * 2f, r * 2f), false, col);
            }
        }
    }

    private void DrawSlashCrescent(SlashArcVfx s)
    {
        float t = s.Age / s.Duration;
        float alpha = (1f - t * t) * (s.IsShadow ? 0.55f : 0.95f);
        if (alpha <= 0.01f) return;
        if (s.IsSwordCatch) { DrawSwordCatch(s,t,alpha); return; }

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
    internal static (float Radius,float From,float To) SwordCatchContour(SlashArcVfx s) =>
        (s.Radius,s.CenterAngle-s.ArcSpan*.5f,s.CenterAngle+s.ArcSpan*.5f);

    private void DrawSwordCatch(SlashArcVfx s,float t,float alpha)
    {
        var (reach,from,to)=SwordCatchContour(s);
        Color edge=SwordManual.SchoolPrimary(s.School),core=SwordManual.SchoolCore(s.School);
        float strength=alpha*(1f-Mathf.SmoothStep(.4f,1f,t));
        DrawArc(s.Pos,reach,from,to,27,new Color(core.R,core.G,core.B,strength*.88f),2f,true);
        if (_world!.LowVfx) return;
        float w=s.Thickness;
        DrawTaperedArcPolygon(s.Pos,reach-w*.66f,w*1.15f,from,to,new Color(edge.R,edge.G,edge.B,strength*.42f));
        float head=s.CenterAngle+s.HeadOffset,tail=Mathf.Clamp(head-.5f*s.SwingSign,from,to);
        if (Mathf.Abs(tail-head)>.02f)
            DrawArc(s.Pos,reach-2f,Mathf.Min(tail,head),Mathf.Max(tail,head),12,new Color(core.R,core.G,core.B,strength),2.4f,true);
    }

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
        float life = 1f - w.Age / w.Duration;
        float angle = w.Dir.Angle();
        Color outer = SwordManual.SchoolPrimary(w.School);
        Color core = SwordManual.SchoolCore(w.School);
        Vector2 origin = w.Pos - w.Dir * (w.Radius * 0.62f);

        DrawTaperedArcPolygon(origin, w.Radius * 0.9f, 16f, angle - 0.7f, angle + 0.7f, new Color(outer.R, outer.G, outer.B, life * 0.28f), w.Radius * 0.55f);
        DrawTaperedArcPolygon(origin, w.Radius * 0.94f, 7f, angle - 0.62f, angle + 0.62f, new Color(outer.R, outer.G, outer.B, life * 0.8f), w.Radius * 0.7f);
        DrawTaperedArcPolygon(origin, w.Radius * 0.97f, 2.6f, angle - 0.5f, angle + 0.5f, new Color(core.R, core.G, core.B, life), w.Radius * 0.82f);
    }

    internal static float MeleeOverlap(SlashArcVfx? swing, Vector2 point)
    {
        if (swing == null || swing.Duration <= 0f || swing.Radius <= 0f) return 0f;
        float time = 1f - Mathf.SmoothStep(.45f, .92f, swing.Age / swing.Duration);
        float r2 = swing.Radius * swing.Radius;
        return time * (1f - Mathf.SmoothStep(r2, 1.69f * r2, point.DistanceSquaredTo(swing.Pos)));
    }

    private void DrawFlyingSword(FlyingSwordState sw, bool lowFx, SlashArcVfx? melee)
    {
        Color outer = SwordManual.SchoolPrimary(sw.School);
        Color core = SwordManual.SchoolCore(sw.School);
        float focus = sw.Automatic ? MeleeOverlap(melee, sw.Pos) : 0f;
        int segments = sw.Trail.Length - 1;
        if (lowFx) segments = Math.Min(segments, 3);
        for (int i = 0; i < segments; i++)
        {
            // A blade can already be outside the melee circle while its tail crosses it.
            if (sw.Trail[i] == sw.Trail[i + 1]) break;
            float overlap = sw.Automatic ? MeleeOverlap(melee, sw.Trail[i + 1]) : 0f;
            float t = 1f - (float)i / (segments + 1);
            float alpha = .65f * t * (1f - .78f * overlap);
            if (alpha < .07f) continue;
            DrawLine(sw.Trail[i], sw.Trail[i + 1], new Color(outer.R, outer.G, outer.B, alpha),
                7f * t * (1f - .58f * overlap), true);
        }

        // Reuse the same four vertices as the spark diamonds. Keep the blade tip visible.
        Vector2 fwd = Vector2.FromAngle(sw.Angle);
        DrawSparkDiamond(sw.Pos, fwd, 22f, 14f, 4.5f - 1.6f * focus,
            new Color(outer.R, outer.G, outer.B, 1f - .38f * focus));
        DrawLine(sw.Pos - fwd * 10f, sw.Pos + fwd * 21f, core, 2.5f - focus, true);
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
