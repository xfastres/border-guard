using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

internal sealed partial class FunSandboxRenderer : Node2D
{
    private FunSandboxSim? _sim;
    private InkActorArt _art = null!;
    private Font _font = null!;
    private readonly List<FunEnemy> _sorted = new(256);
    private static readonly Comparison<FunEnemy> ByY = (a, b) => a.Pos.Y.CompareTo(b.Pos.Y);

    internal void Bind(FunSandboxSim sim) => _sim = sim;

    public override void _Ready()
    {
        _art = new InkActorArt(this);
        _font = InkUiTheme.TitleFont();
    }

    public override void _Draw()
    {
        if (_sim == null) return;
        var sim = _sim;
        Vector2 cam = sim.HeroPos;
        Vector2 half = GetViewportRect().Size * .55f + new Vector2(180f, 180f);

        // 1. Dark ink flagstone ground (procedural infinite slate grid + subtle ink wash)
        DrawGround(cam, half);

        // 2. Fire pools (glowing embers & swirling lava rings!)
        foreach (var f in sim.FirePools)
        {
            float life = Mathf.Clamp(f.Life / MathF.Max(.01f, f.MaxLife), 0f, 1f);
            float pulse = 1f + Mathf.Sin(sim.Elapsed * 9f + f.Pos.X * .02f) * .06f;
            float r = f.Radius * pulse;
            DrawCircle(f.Pos, r, new Color(.96f, .32f, .10f, .24f * life));
            DrawCircle(f.Pos, r * .68f, new Color(1f, .54f, .16f, .30f * life));
            DrawArc(f.Pos, r, 0f, Mathf.Tau, 32, new Color(1f, .72f, .28f, .82f * life), f.PullsEnemies ? 4.5f : 2.6f, true);
            if (f.PullsEnemies)
            {
                float spin = sim.Elapsed * 3.5f;
                DrawArc(f.Pos, r * .55f, spin, spin + 4.2f, 20, new Color(1f, .90f, .50f, .85f * life), 3.2f, true);
                DrawCircle(f.Pos, 11f, new Color(1f, .92f, .64f, .92f * life));
            }
        }

        // 3. Shockwave rings
        foreach (var ring in sim.Rings)
        {
            float t = ring.Age / MathF.Max(.01f, ring.Duration);
            float r = Mathf.Lerp(ring.StartR, ring.MaxR, Mathf.Ease(t, .35f));
            float a = 1f - t;
            if (ring.Filled)
                DrawCircle(ring.Pos, r, new Color(ring.Color.R, ring.Color.G, ring.Color.B, a * .16f));
            DrawArc(ring.Pos, r, 0f, Mathf.Tau, 36, new Color(ring.Color.R, ring.Color.G, ring.Color.B, a * .92f), MathF.Max(1.5f, ring.Width * (1f - t * .55f)), true);
        }

        // 4. Dissolving ink corpses
        foreach (var c in sim.Corpses)
        {
            _art.DrawDissolvingCorpse(new DeathPose(c.Kind, c.Pos, c.Radius, c.KnockDir, c.Burned, Mathf.Clamp(c.Age / c.Duration, 0f, 1f), c.RimColor, false));
        }

        // 5. XP & Heal Orbs (bright juicy gems!)
        foreach (var o in sim.Orbs)
        {
            Color col = o.Heal ? new Color(.45f, 1f, .60f) : o.Big ? new Color(1f, .86f, .38f) : new Color(.48f, .96f, .88f);
            float r = o.Heal ? 8.5f : o.Big ? 8f : 5.2f;
            DrawCircle(o.Pos, r * 2.1f, new Color(col.R, col.G, col.B, .20f));
            DrawCircle(o.Pos, r, col);
            DrawCircle(o.Pos, r * .46f, Colors.White);
        }

        // 6. Dash afterimages
        foreach (var a in sim.Afterimages)
        {
            float alpha = (1f - a.Age / a.Duration) * .48f;
            _art.DrawGhostSilhouette(a.Pos, new Color(a.Tint.R, a.Tint.G, a.Tint.B, alpha), sim.RibbonA);
        }

        // 7. Depth-sorted actors (hero + enemies + frozen ice-statue shells!)
        _sorted.Clear();
        foreach (var e in sim.Enemies)
        {
            if (e.Dead) continue;
            if (MathF.Abs(e.Pos.X - cam.X) > half.X || MathF.Abs(e.Pos.Y - cam.Y) > half.Y) continue;
            _sorted.Add(e);
        }
        _sorted.Sort(ByY);

        bool heroDrawn = false;
        foreach (var e in _sorted)
        {
            if (!heroDrawn && e.Pos.Y > sim.HeroPos.Y)
            {
                DrawHeroActor(sim);
                heroDrawn = true;
            }
            DrawEnemyActor(e, sim.Elapsed);
        }
        if (!heroDrawn) DrawHeroActor(sim);

        // 8. Flying Jade Swords (36-sword torrent with luminous trails!)
        foreach (var s in sim.Swords)
        {
            Vector2 dir = s.Dir.LengthSquared() > .001f ? s.Dir.Normalized() : Vector2.Right;
            Vector2 side = dir.Orthogonal();
            float len = 26f * s.Scale;
            float tailLen = s.Recalled ? 88f : 52f;
            DrawLine(s.Pos - dir * tailLen, s.Pos, new Color(s.Tint.R, s.Tint.G, s.Tint.B, s.Recalled ? .58f : .34f), 5.5f * s.Scale, true);
            DrawLine(s.Pos - dir * (tailLen * .55f), s.Pos, new Color(1f, 1f, 1f, .62f), 2.2f * s.Scale, true);
            Vector2[] blade =
            [
                s.Pos + dir * (len * .75f),
                s.Pos + side * (4.4f * s.Scale) - dir * (len * .12f),
                s.Pos - dir * (len * .55f),
                s.Pos - side * (4.4f * s.Scale) - dir * (len * .12f)
            ];
            DrawColoredPolygon(blade, s.Tint.Lerp(Colors.White, .42f));
            DrawLine(s.Pos - dir * (len * .3f), s.Pos + dir * (len * .6f), Colors.White, 1.8f, true);
        }

        // 9. Giant Crescent Waves & Ice Shards
        foreach (var w in sim.Waves)
        {
            float alpha = Mathf.Clamp(w.Life / MathF.Max(.01f, w.MaxLife) * 1.4f, 0f, 1f);
            float ang = w.Dir.Angle();
            if (w.IsIceShard && w.Radius < 45f)
            {
                Vector2 d = w.Dir;
                Vector2 side = d.Orthogonal() * 7f;
                Vector2[] poly = [w.Pos + d * 24f, w.Pos + side, w.Pos - d * 18f, w.Pos - side];
                DrawColoredPolygon(poly, new Color(w.Tint.R, w.Tint.G, w.Tint.B, alpha));
                DrawLine(w.Pos - d * 12f, w.Pos + d * 20f, new Color(1f, 1f, 1f, alpha), 2f, true);
            }
            else
            {
                DrawArc(w.Pos - w.Dir * (w.Radius * .35f), w.Radius, ang - w.HalfSpan, ang + w.HalfSpan, 24,
                    new Color(w.Tint.R, w.Tint.G, w.Tint.B, alpha * .38f), 24f, true);
                DrawArc(w.Pos - w.Dir * (w.Radius * .35f), w.Radius, ang - w.HalfSpan * .92f, ang + w.HalfSpan * .92f, 24,
                    new Color(w.Tint.R, w.Tint.G, w.Tint.B, alpha * .92f), 11f, true);
                DrawArc(w.Pos - w.Dir * (w.Radius * .35f), w.Radius, ang - w.HalfSpan * .75f, ang + w.HalfSpan * .75f, 18,
                    new Color(1f, 1f, 1f, alpha * .95f), 4.2f, true);
            }
        }

        // 10. Thick luminous slash arcs
        foreach (var sl in sim.Slashes)
        {
            float t = sl.Age / MathF.Max(.01f, sl.Duration);
            float a = 1f - t * t;
            float r = sl.Radius * (.92f + t * .14f);
            float start = sl.Angle - sl.Span * .5f;
            float end = sl.Angle + sl.Span * .5f;
            DrawArc(sl.Pos, r, start, end, 28, new Color(sl.Color.R, sl.Color.G, sl.Color.B, a * .32f), sl.Thickness * 1.45f * (1f - t * .3f), true);
            DrawArc(sl.Pos, r, start, end, 28, new Color(sl.Color.R, sl.Color.G, sl.Color.B, a * .90f), sl.Thickness * .68f * (1f - t * .35f), true);
            DrawArc(sl.Pos, r, start + sl.Span * .12f, end - sl.Span * .12f, 20, new Color(sl.Core.R, sl.Core.G, sl.Core.B, a), MathF.Max(2.5f, sl.Thickness * .24f * (1f - t * .4f)), true);
        }

        // 11. Sky Pillars (thunder bolts & fire columns)
        foreach (var p in sim.Pillars)
        {
            float t = p.Age / MathF.Max(.01f, p.Duration);
            float a = 1f - t;
            float w = p.Width * (1f - t * .55f);
            DrawRect(new Rect2(p.Pos.X - w * .8f, p.Pos.Y - p.Height, w * 1.6f, p.Height), new Color(p.Color.R, p.Color.G, p.Color.B, a * .26f));
            DrawRect(new Rect2(p.Pos.X - w * .45f, p.Pos.Y - p.Height, w * .9f, p.Height), new Color(p.Color.R, p.Color.G, p.Color.B, a * .85f));
            DrawRect(new Rect2(p.Pos.X - w * .18f, p.Pos.Y - p.Height, w * .36f, p.Height), new Color(1f, 1f, 1f, a));
        }

        // 12. Sky-falling giant swords (万剑归宗)
        foreach (var sk in sim.SkySwords)
        {
            if (sk.Delay > 0f)
            {
                DrawArc(sk.Target, sk.Radius * .48f, 0f, Mathf.Tau, 20, new Color(sk.Color.R, sk.Color.G, sk.Color.B, .35f), 2f, true);
                continue;
            }
            float t = Mathf.Clamp(sk.Fall / MathF.Max(.01f, sk.Duration), 0f, 1f);
            float fade = sk.Fall > sk.Duration ? 1f - (sk.Fall - sk.Duration) / .28f : 1f;
            Vector2 offset = new Vector2(-140f, -520f) * (1f - Mathf.Min(1f, t * 2.2f));
            Vector2 tip = sk.Target + offset;
            Vector2 dir = new Vector2(140f, 520f).Normalized();
            Vector2 side = dir.Orthogonal();
            float len = 78f * sk.Scale;
            float wid = 11f * sk.Scale;
            Vector2[] blade =
            [
                tip,
                tip - dir * (len * .78f) + side * wid,
                tip - dir * len,
                tip - dir * (len * .78f) - side * wid
            ];
            DrawColoredPolygon(blade, new Color(sk.Color.R, sk.Color.G, sk.Color.B, fade * .94f));
            DrawLine(tip - dir * (len * .9f), tip, new Color(1f, 1f, 1f, fade), 3f * sk.Scale, true);
        }

        // 13. Jagged branching lightning bolts!
        foreach (var b in sim.Bolts)
        {
            float a = 1f - b.Age / MathF.Max(.01f, b.Duration);
            DrawJaggedBolt(b.From, b.To, b.Width, b.Color, a, b.Seed);
        }

        // 14. Explosive ink & elemental particles
        foreach (var p in sim.Particles)
        {
            float life = 1f - p.Age / MathF.Max(.01f, p.Duration);
            float r = p.Size * life;
            if (r <= .3f) continue;
            var col = new Color(p.Color.R, p.Color.G, p.Color.B, life * (p.Glow ? .95f : .78f));
            if (p.Shard)
            {
                Vector2 d = Vector2.FromAngle(p.Angle) * (r * 2.4f);
                Vector2 s = d.Orthogonal() * .38f;
                DrawColoredPolygon([p.Pos + d, p.Pos + s, p.Pos - d, p.Pos - s], col);
            }
            else DrawCircle(p.Pos, r, col);
        }

        // 15. Big crisp floating damage numbers & callouts
        foreach (var tx in sim.Texts)
        {
            float t = tx.Age / MathF.Max(.01f, tx.Duration);
            float a = 1f - Mathf.SmoothStep(.38f, 1f, t);
            float pop = t < .12f ? Mathf.Lerp(1.38f, 1f, t / .12f) : 1f;
            int sz = Mathf.RoundToInt((tx.Big ? 24f : 16f) * tx.Scale * pop);
            Vector2 m = _font.GetStringSize(tx.Text, HorizontalAlignment.Center, -1, sz);
            Vector2 p = tx.Pos - new Vector2(m.X * .5f, 0f);
            DrawString(_font, p + new Vector2(2f, 2f), tx.Text, HorizontalAlignment.Left, -1, sz, new Color(.02f, .02f, .04f, a * .9f));
            DrawString(_font, p, tx.Text, HorizontalAlignment.Left, -1, sz, new Color(tx.Color.R, tx.Color.G, tx.Color.B, a));
        }
    }

    private void DrawGround(Vector2 cam, Vector2 half)
    {
        DrawRect(new Rect2(cam - half, half * 2f), new Color(.065f, .072f, .088f));
        const float tile = 112f;
        float sx = Mathf.Floor((cam.X - half.X) / tile) * tile;
        float sy = Mathf.Floor((cam.Y - half.Y) / tile) * tile;
        var seam = new Color(.11f, .125f, .152f, .55f);
        var stone = new Color(.082f, .092f, .112f, .65f);
        for (float x = sx; x < cam.X + half.X + tile; x += tile)
            DrawLine(new Vector2(x, cam.Y - half.Y), new Vector2(x, cam.Y + half.Y), seam, 1.5f);
        for (float y = sy; y < cam.Y + half.Y + tile; y += tile)
            DrawLine(new Vector2(cam.X - half.X, y), new Vector2(cam.X + half.X, y), seam, 1.5f);

        for (float x = sx; x < cam.X + half.X; x += tile)
        for (float y = sy; y < cam.Y + half.Y; y += tile)
        {
            int h = ((int)x * 73856093) ^ ((int)y * 19349663);
            if ((h & 3) == 0)
                DrawRect(new Rect2(x + 4, y + 4, tile - 8, tile - 8), stone);
        }
    }

    private void DrawHeroActor(FunSandboxSim sim)
    {
        // Diegetic Q-ready golden halo under feet!
        if (sim.Intent >= 100f)
        {
            float pulse = 1f + Mathf.Sin(sim.Elapsed * 8f) * .1f;
            DrawArc(sim.HeroPos + new Vector2(0, 6), 34f * pulse, 0f, Mathf.Tau, 28, new Color(1f, .86f, .40f, .85f), 3f, true);
        }
        // Style aura ring at hero's feet
        DrawArc(sim.HeroPos + new Vector2(0, 8), 24f, 0f, Mathf.Tau, 24, new Color(sim.StyleInfo.Primary.R, sim.StyleInfo.Primary.G, sim.StyleInfo.Primary.B, .48f), 2f, true);

        bool swinging = sim.AttackAnimTimer > 0f;
        float p = swinging ? 1f - sim.AttackAnimTimer / MathF.Max(.01f, sim.AttackAnimDur) : 1f;
        float facing = swinging ? sim.SlashAngle : sim.FacingAngle;
        int sign = sim.SwingSign;
        float blade = swinging ? Mathf.Lerp(-1.2f * sign, 1.35f * sign, Mathf.SmoothStep(0f, 1f, p)) : -.85f * sign;
        float run = Mathf.Clamp(sim.HeroVel.Length() / 280f, 0f, 1f);
        float stride = Mathf.Sin(sim.WalkPhase) * run;
        float bob = Mathf.Sin(sim.WalkPhase * 2f) * (run > .1f ? 2.4f : 0f) + Mathf.Sin(sim.BreathPhase) * .8f;
        Vector2 aim = Vector2.FromAngle(facing);
        Vector2 travel = sim.HeroVel.LengthSquared() > 1f ? sim.HeroVel.Normalized() : Vector2.Zero;
        float plant = swinging && p < .45f ? 1f - p / .45f : 0f;
        Vector2 hip = sim.HeroPos + aim * (plant * 6f) + new Vector2(stride * 1.8f, -19f - bob * .5f);
        Vector2 shoulder = hip + new Vector2(0, -19f + plant * 4f) + aim * (plant * 7f) + travel * (run * 5f);
        Vector2 head = shoulder + new Vector2(aim.X * 2f, -10f);
        Vector2 hand = shoulder + Vector2.FromAngle(facing + blade) * (17f + plant * 7f) + Vector2.Down * 2f;
        Vector2 elbow = shoulder.Lerp(hand, .52f) + Vector2.Down * 4f;
        Vector2 freeHand = shoulder + new Vector2(-aim.X * 15f, 10f - plant * 6f);
        Vector2 hem = hip + new Vector2(0, 14f) - sim.HeroVel * .03f;
        Vector2 footSpread = new Vector2(7f, 0) + travel * (stride * 11f);
        Vector2 left = sim.HeroPos - footSpread;
        Vector2 right = sim.HeroPos + footSpread;
        SwordSchool mapped = sim.Style switch
        {
            FunStyle.Thunder => SwordSchool.Thunder,
            FunStyle.Inferno => SwordSchool.Lantern,
            _ => SwordSchool.ReturnEdge
        };
        var pose = new HeroPose(sim.HeroPos, hip, shoulder, head, hand, elbow, freeHand, hem,
            left, right, hip.Lerp(left, .5f), hip.Lerp(right, .5f),
            facing, blade, blade * .22f, plant, stride, sign, swinging ? sim.SwingKind : -1, p,
            sim.HurtFlash > 0f, sim.DashTimer > 0f, mapped);
        _art.DrawHero(pose, sim.HairTrail, sim.RibbonA, sim.RibbonB);
    }

    private void DrawEnemyActor(FunEnemy e, float time)
    {
        float windup = e.Telegraph > 0f ? 1f - e.Telegraph / MathF.Max(.01f, e.TelegraphDur) : 0f;
        // Charger danger telegraph line
        if (e.Telegraph > 0f)
            DrawLine(e.Pos, e.Pos + e.ChargeDir * 240f, new Color(1f, .24f, .20f, .45f + windup * .4f), 4f, true);

        float hop = MathF.Abs(Mathf.Sin(e.WalkPhase)) * (e.Elite ? 2.4f : 3.4f);
        var pose = new EnemyPose(e.Id, e.Kind, e.Pos, e.Radius, e.FacingX,
            Mathf.Clamp(e.Hp / MathF.Max(1f, e.MaxHp), 0f, 1f),
            Vector2.Zero, new Vector2(0, -hop), e.HitDir.X * e.HitReact * .28f,
            1f - .08f * e.HitReact, Mathf.Sin(e.WalkPhase * 1.4f) * 3.5f, e.HitReact, e.HitDir,
            e.HitFlash > 0f, e.BurnTimer > 0f, e.ThunderTimer > 0f, windup, e.ChargeTimer > 0f, e.ChargeDir, 0f, time);
        _art.DrawEnemy(pose);

        // Frozen crystalline ice statue shell!
        if (e.FreezeTimer > 0f)
        {
            float r = e.Radius * 1.38f;
            Vector2 c = e.Pos + new Vector2(0, -e.Radius * .75f);
            Vector2[] hex =
            [
                c + new Vector2(0, -r * 1.25f),
                c + new Vector2(r * .95f, -r * .45f),
                c + new Vector2(r * .82f, r * .92f),
                c + new Vector2(-r * .82f, r * .92f),
                c + new Vector2(-r * .95f, -r * .45f)
            ];
            DrawColoredPolygon(hex, new Color(.56f, .92f, 1f, .44f));
            for (int k = 0; k < hex.Length; k++)
                DrawLine(hex[k], hex[(k + 1) % hex.Length], new Color(.90f, .98f, 1f, .92f), 2.4f, true);
        }
        // Thunder mark crown
        if (e.ThunderTimer > 0f)
            DrawArc(e.Pos + new Vector2(0, -e.Radius * 1.7f), 9f, 0f, Mathf.Tau, 12, new Color(.84f, .68f, 1f, .90f), 2.2f, true);
    }

    private void DrawJaggedBolt(Vector2 a, Vector2 b, float width, Color col, float alpha, int seed)
    {
        const int segs = 6;
        Vector2 dir = b - a;
        Vector2 perp = dir.LengthSquared() > 1f ? dir.Normalized().Orthogonal() : Vector2.Up;
        Vector2 prev = a;
        uint s = (uint)seed;
        for (int i = 1; i <= segs; i++)
        {
            float t = i / (float)segs;
            Vector2 next = a.Lerp(b, t);
            if (i < segs)
            {
                s = s * 1664525u + 1013904223u;
                float j = ((s & 0xFFFF) / 32768f - 1f) * 26f;
                next += perp * j;
            }
            DrawLine(prev, next, new Color(col.R, col.G, col.B, alpha * .35f), width * 2.8f, true);
            DrawLine(prev, next, new Color(col.R, col.G, col.B, alpha * .95f), width, true);
            DrawLine(prev, next, new Color(1f, 1f, 1f, alpha), MathF.Max(1.2f, width * .42f), true);
            prev = next;
        }
    }
}
