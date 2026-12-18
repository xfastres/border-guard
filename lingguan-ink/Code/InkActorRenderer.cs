using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

public partial class InkActorRenderer : Node2D
{
    private CombatWorld? _world;
    private readonly List<EnemyState> _sortedEnemies = new(256);
    private static readonly Comparison<EnemyState> ByDepth = (a, b) => a.Pos.Y.CompareTo(b.Pos.Y);
    private readonly Rect2[] _numberBounds = new Rect2[12];
    private Font _calloutFont = null!;

    public void Bind(CombatWorld world) => _world = world;

    public override void _Ready()
    {
        var sf = new SystemFont();
        sf.FontNames = new[] { "KaiTi", "STKaiti", "FangSong", "Microsoft YaHei UI", "SimHei", "Noto Serif CJK SC" };
        sf.FontWeight = 700;
        _calloutFont = sf;
    }

    public override void _Draw()
    {
        if (_world == null) return;

        // 2. Ink-dissolving corpses (Warm Snow BloodDissolve inspired!)
        for (int i = 0; i < _world.Corpses.Count; i++)
            DrawDissolvingCorpse(_world.Corpses[i]);

        // 3. Dash afterimages
        for (int i = 0; i < _world.Afterimages.Count; i++)
        {
            var a = _world.Afterimages[i];
            float alpha = (1f - a.Age / a.Duration) * 0.45f;
            DrawGhostSilhouette(a.Pos, new Color(a.Tint.R, a.Tint.G, a.Tint.B, alpha), a.RibbonSnapshot);
        }

        // 4. Shadow echoes (ReturnEdge dash clones)
        for (int i = 0; i < _world.ShadowEchoes.Count; i++)
        {
            var sh = _world.ShadowEchoes[i];
            float alpha = sh.Triggered ? (1f - (sh.Age - sh.TriggerTime) / Mathf.Max(0.05f, sh.Duration - sh.TriggerTime)) * 0.65f : 0.78f;
            DrawGhostSilhouette(sh.Pos, new Color(0.58f, 0.98f, 0.95f, Mathf.Clamp(alpha, 0f, 0.85f)), null);
        }

        // 5. Depth-sorted actors (hero + enemies)
        _sortedEnemies.Clear();
        for (int i = 0; i < _world.Enemies.Count; i++)
            if (!_world.Enemies[i].Dead) _sortedEnemies.Add(_world.Enemies[i]);
        _sortedEnemies.Sort(ByDepth);

        bool heroDrawn = false;
        float heroY = _world.Hero.Pos.Y;

        for (int i = 0; i < _sortedEnemies.Count; i++)
        {
            var e = _sortedEnemies[i];
            if (!heroDrawn && e.Pos.Y > heroY)
            {
                DrawHero(_world.Hero);
                heroDrawn = true;
            }
            DrawEnemy(e);
        }
        if (!heroDrawn) DrawHero(_world.Hero);

        // 7. Non-additive ink splatter droplets
        for (int i = 0; i < _world.Particles.Count; i++)
        {
            var p = _world.Particles[i];
            if (p.Additive) continue;
            float life = 1f - p.Age / p.Duration;
            DrawCircle(p.Pos, p.Size * life, new Color(p.Color.R, p.Color.G, p.Color.B, p.Color.A * life));
        }

        // In a crowd give fresh criticals and heavy hits first pick of unobstructed space.
        int used = 0;
        var heroBounds = new Rect2(_world.Hero.Pos - new Vector2(32, 60), new Vector2(64, 76));
        bool compact = !_world.DetailedNumbers;
        int limit = _world.LowVfx ? 6 : _numberBounds.Length;
        for (int pass = 0; _world.ShowNumbers && pass < (compact ? 2 : 1); pass++)
        for (int i = _world.DamageNumbers.Count - 1; i >= 0; i--)
        {
            if (compact && used >= limit) break;
            var dn = _world.DamageNumbers[i];
            if (compact && ((dn.IsCrit || dn.Meaty) != (pass == 0))) continue;
            float t = dn.Age / dn.Duration;
            float alpha = 1f - Mathf.SmoothStep(dn.IsCrit ? 0.45f : 0.28f, 1f, t);
            float pop = t < 0.1f ? Mathf.Lerp(dn.IsCrit ? 1.35f : 1.12f, 1.0f, t / 0.1f) : 1.0f;
            int fontSize = Mathf.RoundToInt((dn.IsCrit ? 18f : dn.Meaty ? 14f : 12f) * dn.Scale * pop);
            Vector2 sz = _calloutFont.GetStringSize(dn.Text, HorizontalAlignment.Center, -1, fontSize);
            Vector2 pos = dn.Pos - new Vector2(sz.X * 0.5f, 0f);
            if (compact)
            {
                var bounds = new Rect2(pos - new Vector2(3, sz.Y), sz + new Vector2(6, 5));
                if (bounds.Intersects(heroBounds)) continue;
                bool overlaps = false;
                for (int j = 0; j < used; j++)
                    if (_numberBounds[j].Intersects(bounds)) { overlaps = true; break; }
                if (overlaps) continue;
                _numberBounds[used++] = bounds;
            }
            DrawString(_calloutFont, pos + new Vector2(1.5f, 1.5f), dn.Text, HorizontalAlignment.Left, -1, fontSize, new Color(0.02f, 0.02f, 0.04f, alpha * 0.9f));
            DrawString(_calloutFont, pos, dn.Text, HorizontalAlignment.Left, -1, fontSize, new Color(dn.Color.R, dn.Color.G, dn.Color.B, alpha));
        }

        // 9. Crisp floating callouts
        for (int i = 0; i < _world.Callouts.Count; i++)
        {
            var c = _world.Callouts[i];
            float life = 1f - c.Age / c.Duration;
            float alpha = Mathf.Min(1f, life * 1.8f);
            int fontSize = Mathf.RoundToInt(22 * c.Scale);
            Vector2 sz = _calloutFont.GetStringSize(c.Text, HorizontalAlignment.Center, -1, fontSize);
            Vector2 pos = c.Pos - new Vector2(sz.X * 0.5f, 0f);
            DrawString(_calloutFont, pos + new Vector2(2, 2), c.Text, HorizontalAlignment.Left, -1, fontSize, new Color(0.03f, 0.03f, 0.05f, alpha * 0.85f));
            DrawString(_calloutFont, pos, c.Text, HorizontalAlignment.Left, -1, fontSize, new Color(c.Color.R, c.Color.G, c.Color.B, alpha));
        }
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

    private void DrawDissolvingCorpse(DissolvingCorpse c)
    {
        float t = Mathf.Clamp(c.Age / c.Duration, 0f, 1f);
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
            DrawSetTransform(center + Vector2.Up * (ease * 10f), 0f, Vector2.One * (1f - t * 0.8f));
            DrawColoredPolygon(Outline(c.Kind, -pivot, 1f, 1f),
                new Color(0.16f + 0.63f * t, 0.06f + 0.2f * t, 0.03f, fade));
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            for (int i = -2; i <= 2; i++)
            {
                var drift = new Vector2(i * c.Radius * 0.26f + Mathf.Sin(6f*t+i)*4f, -t*(46f-6f*Mathf.Abs(i)));
                DrawCircle(center + drift, 2.3f - 1.6f*t, new Color(1f, 0.64f, 0.18f, fade));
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
            DrawSetTransform(center + offset, sign * t * 0.45f * weight, Vector2.One * (1f - t*t*0.64f));
            foreach (var poly in Half(c.Kind, (axis + 8*i) & 15, pivot))
            {
                DrawColoredPolygon(poly, ink);
                if (!_world!.LowVfx) DrawPolyline(poly, edge, 1.4f, true);
            }
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (t < 0.42f)
        {
            var line = tangent * c.Radius * (0.8f + t);
            DrawLine(center - line, center + line, new Color(1f, 0.94f, 0.77f, 1f - t / 0.42f), 2.3f, true);
        }
    }

    private void DrawHero(HeroState h)
    {
        bool swinging = h.AttackAnimTimer > 0f;
        float dur = Mathf.Max(0.01f, h.AttackAnimDuration);
        float p = swinging ? 1f - h.AttackAnimTimer / dur : 1f;
        int kind = h.SwingKind;
        int sign = h.LastSwingSign >= 0 ? 1 : -1;
        bool heavy = swinging && kind == 4;
        bool finisher = swinging && kind == 3;
        float amp = heavy ? 1.35f : finisher ? 1.22f : kind == 2 ? 1.08f : kind == 1 ? 0.96f : 0.82f;

        // Use the resolved attack, including buffered aim. Turning stays smooth between swings.
        var arc = swinging ? h.ActiveSwing : null;
        float facing = arc?.CenterAngle ?? h.FacingAngle;
        float follow = (arc?.ArcSpan ?? 2f) * 0.5f * sign;
        float chamber = (heavy ? -1.25f : -0.95f) * sign;
        float split = arc == null ? 0.4f : Mathf.Clamp(arc.Duration / (2.6f * dur), 0.25f, 0.65f);
        float blade;
        float torque;
        if (!swinging)
        {
            blade = chamber * 0.82f;
            torque = blade * 0.22f;
        }
        else if (p < split)
        {
            float u = p / split;
            blade = arc?.HeadOffset ?? follow;
            torque = Mathf.Lerp(0.62f, 0.2f, u) * sign * amp;
        }
        else
        {
            float u = (p - split) / (1f - split);
            facing = Mathf.LerpAngle(facing, h.FacingAngle, u * u);
            blade = Mathf.LerpAngle(follow, chamber * 0.82f, u * u);
            torque = Mathf.Lerp(0.2f, -0.28f, u) * sign * amp;
        }

        float bob = Mathf.Sin(h.WalkPhase * 2f) * (h.Vel.Length() > 25f ? 2.2f : 0f)
                  + Mathf.Sin(h.BreathPhase) * 0.8f;
        bool hurtFlash = h.HurtFlashTimer > 0f;
        float faceX = Mathf.Cos(facing) >= 0f ? 1f : -1f;
        Color aura = SwordManual.SchoolPrimary(_world!.Manual.Primary(ActionSlot.Light));
        Color robeMain = hurtFlash ? new Color(1f, 0.55f, 0.55f) : new Color(0.95f, 0.96f, 0.98f);
        Color robeShade = hurtFlash ? new Color(0.85f, 0.32f, 0.32f) : new Color(0.62f, 0.7f, 0.82f);
        Color ink = new Color(0.08f, 0.1f, 0.15f);
        Color lining = new Color(0.16f, 0.18f, 0.26f);

        DrawSetTransform(h.Pos + new Vector2(heavy && swinging ? 2f : 0f, 6f), 0f, new Vector2(1.2f, 0.48f));
        DrawCircle(Vector2.Zero, heavy ? 18f : 15f, new Color(0.01f, 0.01f, 0.02f, 0.58f));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        float plant = swinging && p < split ? (1f - p / split) : 0f;
        Vector2 aim = Vector2.FromAngle(facing);
        Vector2 travel = h.Vel.Normalized();
        float run = Mathf.Clamp(h.Vel.Length() / 270f, 0f, 1f);
        float stride = Mathf.Sin(h.WalkPhase) * run;
        Vector2 hip = h.Pos + aim * (plant * (heavy ? 9f : finisher ? 7f : 4f))
            + new Vector2(stride * 1.8f, -19f + h.CrouchOffset * 0.55f - bob * 0.5f);
        for (int leg = -1; leg <= 1; leg += 2)
        {
            float lift = Mathf.Max(0, leg * Mathf.Cos(h.WalkPhase)) * run;
            Vector2 boot = h.Pos + new Vector2(leg * (6f + plant * 3f), 1f - lift * 6f)
                + travel * (stride * leg * 11f) + aim * (leg * plant * 7f);
            Vector2 knee = hip.Lerp(boot, 0.48f) + travel * (lift * 6f) + new Vector2(leg*2, -2);
            DrawLine(hip, knee, lining, 7f, true);
            DrawLine(knee, boot, ink, 5f, true);
            DrawLine(boot, boot + new Vector2(faceX*4f, 1f), lining, 4f, true);
        }

        // Rotate the shoulder line across the hips; the free arm counters the blade.
        float bodyRot = torque * 0.44f;
        Vector2 shoulder = hip + new Vector2(0, -19f + plant*4f)
            + aim * (plant * 7f) + travel * (run * 5f) + new Vector2(torque*5f, 0);
        Vector2 head = shoulder + new Vector2(aim.X*2f, -10f);
        Vector2 tie = head + new Vector2(-aim.X*5f, -6f);
        Vector2 hemLag = (-h.Vel * 0.036f - aim * plant * 11f).LimitLength(17f);
        hemLag.Y *= 0.4f;
        Color red = new(0.9f, 0.12f, 0.17f);
        Color gold = new(0.92f, 0.71f, 0.38f);
        DrawSetTransform(tie - h.Ponytail.Points[0], 0f, Vector2.One);
        DrawTaperedRibbon(h.Ponytail.Points, 9f, 1.5f, ink, new Color(.19f,.2f,.31f));
        DrawTaperedRibbon(h.RibbonA.Points, 5.2f, 0.7f, red, new Color(1f, 0.46f, 0.36f, 0.9f));
        DrawTaperedRibbon(h.RibbonB.Points, 3.8f, 0.5f, new Color(0.72f, 0.1f, 0.16f), red);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        var freeHand = shoulder + new Vector2(-faceX * (14f + plant*9f), 12f - plant*8f)
            - travel * (stride * 8f);
        DrawLine(shoulder, freeHand, robeShade, 8f, true);
        DrawCircle(freeHand, 3.2f, lining);

        Vector2 hem = hip + new Vector2(-torque*10f, 14f) + hemLag;
        for (int panel = -1; panel <= 1; panel += 2)
        {
            var edge = hem + new Vector2(panel*(16f + plant*5f), panel*stride*3f);
            var corner = hip + new Vector2(panel*8f, -2);
            var fold = hem + new Vector2(panel*3f, 3f);
            DrawColoredPolygon(new[] { hip + Vector2.Up * 2, corner, edge, fold }, panel < 0 ? robeShade : robeMain);
            DrawLine(corner, edge, lining, 1.7f, true);
            DrawLine(edge, fold, gold, 1.4f, true);
        }
        Vector2 collar = Rot(Vector2.Right * 10, bodyRot);
        DrawColoredPolygon(new[] { shoulder-collar, shoulder+collar, hip+Vector2.Right*8, hip-Vector2.Right*8 }, robeMain);
        DrawLine(shoulder-collar, hip+new Vector2(4,-2), robeShade, 3f, true);
        DrawLine(shoulder+collar, hip-new Vector2(5,1), lining, 2f, true);
        DrawLine(hip-Vector2.Right*9, hip+Vector2.Right*9, lining, 5f, true);
        DrawLine(hip, hem + new Vector2(4, 5), red, 3f, true);
        DrawCircle(hip, 2.5f, gold);
        DrawCircle(head, 10f, ink);
        if (aim.Y > -0.55f)
            DrawCircle(head + new Vector2(aim.X * 4f, 3f), 6f, new Color(.98f,.87f,.78f));
        DrawCircle(head + Vector2.Up*3f, 8f, new Color(.11f,.12f,.19f));
        DrawArc(head, 10f, 3.15f, 5.7f, 14, robeShade, 1.5f, true);
        DrawCircle(tie + Vector2.Up*4f, 5f, ink);
        DrawLine(tie-Vector2.Right*5, tie+Vector2.Right*4, red, 3.6f, true);

        float swordAngle = facing + blade;
        float reach = heavy ? 52f : finisher ? 48f : 42f;
        Vector2 hand = shoulder + Vector2.FromAngle(swordAngle) * (16f + plant * 7f) + new Vector2(0f, 2f);
        if (swinging)
        {
            for (int g = 3; g >= 1; g--)
            {
                float back = blade - sign * (0.22f + plant * 0.18f) * g;
                Vector2 ghost = shoulder + Vector2.FromAngle(facing + back) * 12f;
                DrawLine(ghost, ghost + Vector2.FromAngle(facing + back) * (reach * 0.82f),
                    new Color(aura.R, aura.G, aura.B, 0.16f * g), 2.2f, true);
            }
        }
        Vector2 elbow = shoulder.Lerp(hand, 0.52f) + Vector2.Down * (5f - plant * 4f);
        DrawLine(shoulder, elbow, robeShade, 10f, true);
        DrawLine(elbow, hand, robeMain, 7f, true);
        DrawCircle(hand, 3.5f, gold);
        Vector2 grip = hand - Vector2.FromAngle(swordAngle) * 7f;
        Vector2 tip = hand + Vector2.FromAngle(swordAngle) * reach;
        Vector2 guard = Vector2.FromAngle(swordAngle + Mathf.Pi * 0.5f);
        DrawLine(grip, hand, new Color(0.14f, 0.15f, 0.18f), 3.1f, true);
        DrawLine(hand - guard * (heavy ? 7f : 5.5f), hand + guard * (heavy ? 7f : 5.5f), new Color(0.9f, 0.74f, 0.36f), heavy ? 3f : 2.2f, true);
        float steel = heavy ? 4.2f : finisher ? 3.4f : 2.5f;
        DrawLine(hand, tip, new Color(aura.R, aura.G, aura.B, 0.95f), steel, true);
        DrawLine(hand, tip, new Color(0.97f, 0.98f, 1f), 1.35f, true);
    }

    private static Vector2 Rot(Vector2 v, float a)
    {
        float c = Mathf.Cos(a);
        float s = Mathf.Sin(a);
        return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    private void DrawGhostSilhouette(Vector2 pos, Color tint, Vector2[]? ribbon)
    {
        if (ribbon != null && ribbon.Length >= 2)
            DrawTaperedRibbon(ribbon, 4.2f, 0.6f, new Color(0.95f, 0.25f, 0.30f, tint.A * 0.9f), new Color(1f, 0.5f, 0.4f, tint.A * 0.5f));

        Vector2[] body =
        {
            pos + new Vector2(-10, -24),
            pos + new Vector2(10, -24),
            pos + new Vector2(15, 4),
            pos + new Vector2(-15, 4)
        };
        DrawColoredPolygon(body, tint);
        DrawCircle(pos + new Vector2(0, -29), 8f, tint);
    }

    private void DrawEnemy(EnemyState e)
    {
        bool flash = e.HitFlashTimer > 0.012f;
        float hop = Mathf.Abs(Mathf.Sin(e.WalkPhase)) * (e.Kind == EnemyKind.Brute || e.Kind == EnemyKind.Boss ? 2.2f : 3.4f);
        float sx = 1f;
        float sy = Mathf.Lerp(1f, 0.94f, e.HitReact * (e.Kind == EnemyKind.Brute ? 0.4f : 0.7f));
        float weight = e.Kind == EnemyKind.Boss ? 0.28f : e.Kind == EnemyKind.Brute ? 0.45f : 1f;
        float lean = Mathf.Clamp(e.HitDir.X * e.HitReact * 0.32f * weight, -0.36f, 0.36f);
        if (e.TelegraphTimer > 0f || e.ChargeTimer > 0f) lean *= 0.2f;

        DrawSetTransform(e.Pos + new Vector2(0, 5), 0f, new Vector2(1.15f, 0.46f));
        DrawCircle(Vector2.Zero, e.Radius * 0.82f, new Color(0.01f, 0.01f, 0.02f, 0.5f));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        if (e.Kind != EnemyKind.Wisp)
        {
            Vector2 step = e.Vel.Normalized() * (Mathf.Sin(e.WalkPhase)*e.Radius*0.26f);
            for (int leg = -1; leg <= 1; leg += 2)
            {
                var ankle = e.Pos + new Vector2(e.Radius*leg*0.45f, 9f) + step*leg;
                DrawLine(e.Pos + new Vector2(leg*5, -6), ankle, new Color(.12f,.1f,.16f), e.Radius*0.38f, true);
                DrawLine(ankle, ankle + new Vector2(e.FacingX*5,1), new Color(.23f,.18f,.22f), 5f, true);
            }
        }
        DrawSetTransform(e.Pos, lean, Vector2.One);
        Vector2 p = new Vector2(e.HitOffset.X, -hop + e.HitOffset.Y * 0.2f);
        Color bodyInk = e.Kind switch
        {
            EnemyKind.Boss => new Color(0.09f, 0.05f, 0.11f, 1f),
            EnemyKind.Brute => new Color(0.11f, 0.08f, 0.14f, 1f),
            EnemyKind.Charger => new Color(0.16f, 0.07f, 0.13f, 1f),
            _ => new Color(0.12f, 0.1f, 0.14f, 1f)
        };
        Color inkFill = flash ? bodyInk.Lerp(Colors.White, e.HitReact > 0.7f ? 0.42f : 0.18f) : bodyInk;
        Color rim = flash ? new Color(1f, 0.96f, 0.9f) : (e.BurnTimer > 0f
            ? new Color(1.0f, 0.46f, 0.16f, 0.95f)
            : (e.ThunderMarked ? new Color(0.72f, 0.54f, 1.0f, 0.95f) : new Color(0.45f, 0.18f, 0.28f, 0.72f)));

        if (e.Kind == EnemyKind.Wisp)
        {
            float sway = Mathf.Sin(e.WalkPhase * 1.4f) * 4f;
            var body = Outline(e.Kind, p, sx, sy, sway);
            DrawColoredPolygon(body, inkFill);
            DrawPolyline(body, rim, 2.0f, true);
            if (!flash)
            {
                var mask = p + new Vector2(e.FacingX*2, -13f*sy);
                DrawColoredPolygon(new[] { mask+new Vector2(-11,-5), mask+new Vector2(0,-2),
                    mask+new Vector2(11,-5), mask+new Vector2(0,10) }, new Color(.42f,.32f,.37f));
                for (int side = -1; side <= 1; side += 2)
                    DrawLine(mask+new Vector2(side*8,-1), mask+new Vector2(side*2,2),
                        new Color(1f,.26f,.15f), 2.5f, true);
            }
        }
        else if (e.Kind == EnemyKind.Charger)
        {
            var body = Outline(e.Kind, p, sx, sy);
            DrawColoredPolygon(body, inkFill);
            DrawPolyline(body, rim, 2.2f, true);
            Vector2 spearDir = e.TelegraphTimer > 0f ? (e.TelegraphTarget - e.Pos).Normalized() : new Vector2(e.FacingX, 0.1f).Normalized();
            DrawLine(p + new Vector2(0, -12f) - spearDir * 14f, p + new Vector2(0, -12f) + spearDir * 32f, new Color(0.88f, 0.22f, 0.28f, 1f), 3.0f, true);
            if (!flash) DrawCircle(p + new Vector2(e.FacingX * 4f, -17f * sy), 3.0f, new Color(1f, 0.32f, 0.35f));
        }
        else if (e.Kind == EnemyKind.Brute)
        {
            var body = Outline(e.Kind, p, sx, sy);
            DrawColoredPolygon(body, inkFill);
            DrawPolyline(body, flash ? Colors.White : new Color(0.88f, 0.34f, 0.26f, 0.92f), 2.8f, true);
            if (!flash)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var pauldron = p + new Vector2(20*side, -27);
                    DrawColoredPolygon(new[] {pauldron + new Vector2(-11*side,-4), pauldron + new Vector2(6*side,-10),
                        pauldron + new Vector2(12*side,6), pauldron + new Vector2(-6*side,10)}, new Color(.33f,.2f,.21f));
                    DrawLine(pauldron + new Vector2(-8*side,0), pauldron + new Vector2(8*side,-5), new Color(.73f,.45f,.29f),2f,true);
                    DrawLine(p+new Vector2(6*side,-10), p+new Vector2(20*side,-14), new Color(.48f,.31f,.25f),3f,true);
                }
                DrawCircle(p + new Vector2(0, -21f * sy), 6.5f, new Color(0.95f, 0.28f, 0.22f, 0.85f));
                DrawCircle(p + new Vector2(-7f, -35f * sy), 3.4f, new Color(1.0f, 0.55f, 0.25f));
                DrawCircle(p + new Vector2(7f, -35f * sy), 3.4f, new Color(1.0f, 0.55f, 0.25f));
            }
            float pct = Mathf.Clamp(e.Hp / e.MaxHp, 0f, 1f);
            var bg = new Rect2(p.X - 30f, p.Y - 64f, 60f, 6f);
            DrawRect(bg, new Color(0.04f, 0.04f, 0.07f, 0.85f), true);
            DrawRect(new Rect2(bg.Position.X + 1, bg.Position.Y + 1, (bg.Size.X - 2) * pct, bg.Size.Y - 2), new Color(0.92f, 0.26f, 0.28f, 1f), true);
        }
        else // Boss: 墨渊镇关将
        {
            bool enraged = e.Hp < e.MaxHp * 0.5f;
            float capeSway = Mathf.Sin(_world!.ElapsedTime * 4.5f) * 9f;
            // Flowing crimson-black battle cloak behind boss
            Vector2[] cloak =
            {
                p + new Vector2(-32f, -52f),
                p + new Vector2(32f, -52f),
                p + new Vector2(46f + capeSway, 12f),
                p + new Vector2(0f + capeSway * 0.7f, 18f),
                p + new Vector2(-46f + capeSway, 12f)
            };
            DrawColoredPolygon(cloak, flash ? Colors.White : new Color(0.28f, 0.06f, 0.11f, 0.92f));

            // Armored towering ink warlord body + horned war crown
            var armor = Outline(e.Kind, p, sx, sy);
            DrawColoredPolygon(armor, inkFill);
            DrawPolyline(armor, flash ? Colors.White : (enraged ? new Color(1f, 0.42f, 0.22f) : new Color(0.95f, 0.24f, 0.30f)), 3.5f, true);

            // Giant crimson-bronze halberd
            Vector2 hBase = p + new Vector2(e.FacingX * 26f, 8f);
            Vector2 hTop = p + new Vector2(e.FacingX * 42f, -86f);
            DrawLine(hBase, hTop, new Color(0.22f, 0.18f, 0.22f), 5.5f, true);
            Vector2[] blade =
            {
                hTop + new Vector2(0, -14f),
                hTop + new Vector2(e.FacingX * 26f, 10f),
                hTop + new Vector2(e.FacingX * 8f, 28f),
                hTop + new Vector2(0, 14f)
            };
            DrawColoredPolygon(blade, new Color(0.95f, 0.22f, 0.26f, 0.95f));

            if (!flash)
            {
                DrawCircle(p + new Vector2(0, -32f * sy), 10f, enraged ? new Color(1f, 0.55f, 0.18f) : new Color(0.96f, 0.22f, 0.26f));
                DrawCircle(p + new Vector2(-10f, -52f * sy), 4.5f, new Color(1.0f, 0.72f, 0.28f));
                DrawCircle(p + new Vector2(10f, -52f * sy), 4.5f, new Color(1.0f, 0.72f, 0.28f));
            }
        }

        if (e.BurnTimer > 0f && !flash)
        {
            float heat = 0.35f + 0.18f * Mathf.Sin(_world!.ElapsedTime * 16f + e.Id);
            DrawCircle(p + new Vector2(0f, -10f * sy), e.Radius * 0.22f, new Color(1f, 0.42f, 0.1f, heat));
        }
        if (e.ThunderMarked && e.HitReact < 0.2f)
            DrawLine(p + new Vector2(-e.Radius * 0.2f, -e.Radius * 0.8f), p + new Vector2(e.Radius * 0.15f, -e.Radius * 0.2f),
                new Color(0.75f, 0.62f, 1f, 0.55f), 1.3f, true);

        if (e.HitReact > 0.18f)
        {
            Vector2 n = new(-e.HitDir.Y, e.HitDir.X);
            Vector2 cut = p - e.HitDir * (e.Radius * 0.35f);
            float len = e.Radius * (0.45f + e.HitReact * 0.35f);
            Color cutCol = e.HitReact > 0.75f ? new Color(1f, 0.94f, 0.72f, e.HitReact) : new Color(0.95f, 0.96f, 1f, e.HitReact * 0.8f);
            DrawLine(cut - n * len, cut + n * len, cutCol, e.Kind == EnemyKind.Brute ? 2.4f : 1.6f, true);
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawTaperedRibbon(Vector2[] pts, float startWidth, float endWidth, Color baseCol, Color tipCol)
    {
        if (pts.Length < 2) return;
        for (int i = 0; i < pts.Length - 1; i++)
        {
            float t0 = (float)i / (pts.Length - 1);
            float t1 = (float)(i + 1) / (pts.Length - 1);
            float w = Mathf.Lerp(startWidth, endWidth, (t0 + t1) * 0.5f);
            DrawLine(pts[i], pts[i + 1], baseCol.Lerp(tipCol, t0), w, true);
        }
    }
}
