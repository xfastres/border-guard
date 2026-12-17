using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

public partial class InkActorRenderer : Node2D
{
    private CombatWorld? _world;
    private readonly List<EnemyState> _sortedEnemies = new(256);
    private Font _calloutFont = null!;

    public void Bind(CombatWorld world) => _world = world;

    public override void _Ready()
    {
        var sf = new SystemFont();
        sf.FontNames = new[] { "KaiTi", "STKaiti", "FangSong", "Microsoft YaHei UI", "SimHei" };
        sf.FontWeight = 700;
        _calloutFont = sf;
    }

    public override void _Draw()
    {
        if (_world == null) return;

        // 1. Ground-level enemy & Boss danger telegraphs FIRST (always crystal-clear!)
        for (int i = 0; i < _world.Enemies.Count; i++)
        {
            var e = _world.Enemies[i];
            if (e.Dead || e.TelegraphTimer <= 0f) continue;
            float progress = 1f - e.TelegraphTimer / Mathf.Max(0.01f, e.TelegraphDuration);

            if (e.Kind == EnemyKind.Charger)
            {
                DrawChargeLane(e.Pos, (e.TelegraphTarget - e.Pos).Normalized(), 240f, 18f, progress);
            }
            else if (e.Kind == EnemyKind.Brute)
            {
                DrawSlamCircle(e.Pos, 128f, progress);
            }
            else if (e.Kind == EnemyKind.Boss)
            {
                if (e.BossPattern == 0)
                    DrawChargeLane(e.Pos, (e.TelegraphTarget - e.Pos).Normalized(), 360f, 34f, progress);
                else if (e.BossPattern == 1)
                    DrawSlamCircle(e.Pos, 195f, progress);
                else
                {
                    Vector2 aim = (e.TelegraphTarget - e.Pos).Normalized();
                    int cnt = e.Hp < e.MaxHp * 0.5f ? 5 : 3;
                    for (int k = 0; k < cnt; k++)
                    {
                        float off = (k - (cnt - 1) * 0.5f) * 0.28f;
                        DrawChargeLane(e.Pos, aim.Rotated(off), 340f, 13f, progress);
                    }
                }
            }
        }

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
        _sortedEnemies.Sort((a, b) => a.Pos.Y.CompareTo(b.Pos.Y));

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

        // 6. Boss crimson blade projectiles
        for (int i = 0; i < _world.EnemyShots.Count; i++)
        {
            var s = _world.EnemyShots[i];
            Vector2 fwd = s.Dir;
            Vector2 side = new Vector2(-fwd.Y, fwd.X);
            Vector2[] crescent =
            {
                s.Pos + fwd * 22f,
                s.Pos + side * 26f - fwd * 12f,
                s.Pos - fwd * 4f,
                s.Pos - side * 26f - fwd * 12f
            };
            DrawColoredPolygon(crescent, new Color(0.96f, 0.16f, 0.26f, 0.92f));
            DrawPolyline(crescent, new Color(1f, 0.78f, 0.74f, 0.95f), 2.5f, true);
        }

        // 7. Non-additive ink splatter droplets
        for (int i = 0; i < _world.Particles.Count; i++)
        {
            var p = _world.Particles[i];
            if (p.Additive) continue;
            float life = 1f - p.Age / p.Duration;
            DrawCircle(p.Pos, p.Size * life, new Color(p.Color.R, p.Color.G, p.Color.B, p.Color.A * life));
        }

        // 8. Bouncing damage numbers (pop-in scale punch + shadow!)
        for (int i = 0; i < _world.DamageNumbers.Count; i++)
        {
            var dn = _world.DamageNumbers[i];
            float t = dn.Age / dn.Duration;
            float alpha = 1f - Mathf.SmoothStep(0.55f, 1f, t);
            float pop = t < 0.14f ? Mathf.Lerp(1.45f, 1.0f, t / 0.14f) : 1.0f;
            int fontSize = Mathf.RoundToInt((dn.IsCrit ? 22f : 16f) * dn.Scale * pop);
            Vector2 sz = _calloutFont.GetStringSize(dn.Text, HorizontalAlignment.Center, -1, fontSize);
            Vector2 pos = dn.Pos - new Vector2(sz.X * 0.5f, 0f);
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

    private void DrawChargeLane(Vector2 origin, Vector2 dir, float len, float halfW, float progress)
    {
        Vector2 end = origin + dir * len;
        Vector2 perp = new Vector2(-dir.Y, dir.X) * halfW;
        Vector2[] lane = { origin - perp, origin + perp, end + perp, end - perp };
        DrawColoredPolygon(lane, new Color(0.95f, 0.16f, 0.24f, 0.14f + progress * 0.22f));
        DrawLine(origin, origin.Lerp(end, progress), new Color(1.0f, 0.34f, 0.38f, 0.92f), 3.0f, true);
        DrawPolyline(new[] { lane[0], lane[1], lane[2], lane[3], lane[0] },
            new Color(1.0f, 0.26f, 0.32f, 0.72f), 1.8f, true);
    }

    private void DrawSlamCircle(Vector2 center, float slamR, float progress)
    {
        DrawCircle(center, slamR, new Color(0.92f, 0.12f, 0.22f, 0.12f));
        DrawCircle(center, slamR * progress, new Color(0.98f, 0.18f, 0.26f, 0.25f));
        DrawArc(center, slamR, 0f, Mathf.Tau, 40, new Color(1.0f, 0.28f, 0.34f, 0.92f), 3.2f, true);
    }

    private void DrawDissolvingCorpse(DissolvingCorpse c)
    {
        float t = c.Age / c.Duration;
        float fade = 1f - t;
        float lift = t * 24f;
        // 1st frame pure-white split flash, then dissolving dark-ink ash rising upward!
        Color bodyCol = t < 0.16f
            ? new Color(1f, 1f, 1f, fade)
            : new Color(0.05f, 0.04f, 0.08f, fade * 0.85f);
        Color rim = new Color(c.RimColor.R, c.RimColor.G, c.RimColor.B, fade * 0.9f);

        float r = c.Radius * (1f + t * 0.28f);
        Vector2 p = c.Pos + new Vector2(0, -lift * 0.45f);
        // Dissolve into 5 separating ink fragments rising into mist
        for (int k = 0; k < 5; k++)
        {
            float a = k * 1.25f + t * 1.4f;
            Vector2 off = new Vector2(Mathf.Cos(a) * r * (0.25f + t * 0.85f), -lift * (0.4f + k * 0.22f));
            float sz = r * (0.58f - k * 0.07f) * (1f - t * 0.72f);
            if (sz > 1.2f)
            {
                DrawCircle(p + off, sz, bodyCol);
                DrawArc(p + off, sz, 0f, Mathf.Tau, 12, rim, 1.5f, true);
            }
        }
    }

    private void DrawHero(HeroState h)
    {
        float bob = Mathf.Sin(h.WalkPhase * 2f) * (h.Vel.Length() > 25f ? 2.8f : 0f)
                  + Mathf.Sin(h.BreathPhase) * 1.0f
                  - h.CrouchOffset; // Warm-Snow-style low athletic crouch while sprinting/slashing!
        float sx = 1f / Mathf.Sqrt(h.Squash);
        float sy = h.Squash;
        bool hurtFlash = h.HurtFlashTimer > 0f;

        // Ground contact shadow
        DrawSetTransform(h.Pos + new Vector2(0f, 5f), 0f, new Vector2(1.25f, 0.62f));
        DrawCircle(Vector2.Zero, 19f, new Color(0.01f, 0.01f, 0.02f, 0.62f));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // Subtle aura ring showing Light slot school
        Color aura = SwordManual.SchoolPrimary(_world!.Manual.Primary(ActionSlot.Light));
        DrawSetTransform(h.Pos + new Vector2(0f, 4f), 0f, new Vector2(1.25f, 0.62f));
        DrawArc(Vector2.Zero, 22f, 0f, Mathf.Tau, 28, new Color(aura.R, aura.G, aura.B, 0.34f), 2.0f, true);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        // Ponytail & twin iconic VERMILION RED HAIR RIBBONS
        DrawTaperedRibbon(h.Ponytail.Points, 6.2f, 1.4f, new Color(0.08f, 0.09f, 0.13f, 1f), new Color(0.18f, 0.21f, 0.29f, 0.85f));
        DrawTaperedRibbon(h.RibbonA.Points, 5.4f, 0.8f, new Color(0.90f, 0.18f, 0.22f, 1f), new Color(1.00f, 0.48f, 0.38f, 0.95f));
        DrawTaperedRibbon(h.RibbonB.Points, 4.4f, 0.6f, new Color(0.78f, 0.12f, 0.18f, 0.96f), new Color(0.98f, 0.38f, 0.32f, 0.90f));

        Vector2 lean = (h.Vel * 0.017f).LimitLength(8f);
        Vector2 basePos = h.Pos + new Vector2(0f, -bob);
        float faceX = Mathf.Cos(h.FacingAngle) >= 0f ? 1f : -1f;

        Color robeMain = hurtFlash ? new Color(1f, 0.55f, 0.55f) : new Color(0.92f, 0.95f, 0.99f, 1f);
        Color robeShade = hurtFlash ? new Color(0.9f, 0.3f, 0.3f) : new Color(0.68f, 0.76f, 0.88f, 1f);
        Color inkOutline = new Color(0.09f, 0.11f, 0.17f, 1f);

        Vector2 hemLag = (-h.Vel * 0.026f).LimitLength(12f);
        Vector2[] skirt =
        {
            basePos + new Vector2(-9f * sx, -14f * sy),
            basePos + new Vector2(9f * sx, -14f * sy),
            basePos + new Vector2(15f * sx, 3f) + hemLag,
            basePos + new Vector2(3f * sx, 6f) + hemLag * 1.15f,
            basePos + new Vector2(-15f * sx, 3f) + hemLag
        };
        DrawColoredPolygon(skirt, robeShade);

        Vector2[] tunic =
        {
            basePos + lean + new Vector2(-10f * sx, -23f * sy),
            basePos + lean + new Vector2(10f * sx, -23f * sy),
            basePos + new Vector2(12f * sx, -7f * sy),
            basePos + new Vector2(-12f * sx, -7f * sy)
        };
        DrawColoredPolygon(tunic, robeMain);
        DrawPolyline(new[] { skirt[0], skirt[4], skirt[3], skirt[2], skirt[1], tunic[1], tunic[0], skirt[0] }, inkOutline, 2.2f, true);

        DrawLine(basePos + new Vector2(-9f * sx, -11f * sy), basePos + new Vector2(9f * sx, -11f * sy), new Color(0.14f, 0.16f, 0.24f, 1f), 4.0f);
        DrawLine(basePos + new Vector2(faceX * 4f, -10f * sy), basePos + new Vector2(faceX * 7f, -1f) + hemLag * 0.6f, new Color(0.92f, 0.20f, 0.24f, 1f), 2.6f);

        Vector2 headPos = basePos + lean + new Vector2(0f, -28f * sy);
        DrawCircle(headPos, 8.8f, new Color(0.08f, 0.09f, 0.14f, 1f));
        DrawCircle(headPos + new Vector2(faceX * 2.2f, 1.4f), 5.6f, new Color(0.97f, 0.94f, 0.92f, 1f));
        DrawArc(headPos, 8.8f, 0f, Mathf.Tau, 18, inkOutline, 1.8f, true);
        DrawCircle(headPos + new Vector2(-faceX * 4.5f, -5.5f), 3.5f, new Color(0.95f, 0.22f, 0.26f, 1f));

        // Spirit Sword with crisp 2-frame whip lag at attack peak!
        float swordAngle = h.FacingAngle + 1.05f * h.LastSwingSign;
        if (h.AttackAnimTimer > 0f)
        {
            float p = 1f - h.AttackAnimTimer / Mathf.Max(0.01f, h.AttackAnimDuration);
            float sweep = Mathf.Lerp(-1.42f, 1.52f, Mathf.Ease(p, 0.28f));
            swordAngle = h.FacingAngle + sweep * h.LastSwingSign;
        }

        Vector2 hand = basePos + lean + new Vector2(Mathf.Cos(swordAngle) * 10f, -16f + Mathf.Sin(swordAngle) * 7f);
        Vector2 tip = hand + Vector2.FromAngle(swordAngle) * 46f;
        Vector2 guardDir = Vector2.FromAngle(swordAngle + Mathf.Pi * 0.5f);

        DrawLine(hand - Vector2.FromAngle(swordAngle) * 8f, hand, new Color(0.16f, 0.17f, 0.22f, 1f), 3.4f);
        DrawLine(hand - guardDir * 6.5f, hand + guardDir * 6.5f, new Color(0.88f, 0.72f, 0.36f, 1f), 2.8f);
        DrawLine(hand, tip, new Color(aura.R, aura.G, aura.B, 0.85f), 5.2f, true);
        DrawLine(hand, tip, Colors.White, 2.3f, true);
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
        bool flash = e.HitFlashTimer > 0f;
        float hop = Mathf.Abs(Mathf.Sin(e.WalkPhase)) * (e.Kind == EnemyKind.Brute || e.Kind == EnemyKind.Boss ? 3.5f : 5.5f);
        float sx = 1f / Mathf.Sqrt(e.Squash);
        float sy = e.Squash;

        DrawSetTransform(e.Pos + new Vector2(0, 6), 0f, new Vector2(1.25f, 0.58f));
        DrawCircle(Vector2.Zero, e.Radius * 0.95f, new Color(0.01f, 0.01f, 0.02f, 0.58f));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        Vector2 p = e.Pos + new Vector2(0, -hop);
        Color inkFill = flash ? Colors.White : (e.Kind switch
        {
            EnemyKind.Boss => new Color(0.09f, 0.05f, 0.11f, 1f),
            EnemyKind.Brute => new Color(0.11f, 0.08f, 0.14f, 1f),
            EnemyKind.Charger => new Color(0.16f, 0.07f, 0.13f, 1f),
            _ => new Color(0.09f, 0.08f, 0.13f, 1f)
        });
        Color rim = flash ? Colors.White : (e.BurnTimer > 0f
            ? new Color(1.0f, 0.46f, 0.16f, 0.95f)
            : (e.ThunderMarked ? new Color(0.72f, 0.54f, 1.0f, 0.95f) : new Color(0.45f, 0.18f, 0.28f, 0.72f)));

        if (e.Kind == EnemyKind.Wisp)
        {
            float sway = Mathf.Sin(e.WalkPhase * 1.4f) * 4f;
            Vector2[] body =
            {
                p + new Vector2(0f, -24f * sy),
                p + new Vector2(13f * sx, -13f * sy),
                p + new Vector2(15f * sx + sway * 0.4f, 3f),
                p + new Vector2(5f * sx + sway, 7f),
                p + new Vector2(-4f * sx + sway * 0.7f, 2f),
                p + new Vector2(-14f * sx + sway * 0.4f, 5f),
                p + new Vector2(-13f * sx, -13f * sy)
            };
            DrawColoredPolygon(body, inkFill);
            DrawPolyline(body, rim, 2.0f, true);
            if (!flash)
            {
                DrawCircle(p + new Vector2(e.FacingX * 4f - 3f, -13f * sy), 2.4f, new Color(1f, 0.24f, 0.34f));
                DrawCircle(p + new Vector2(e.FacingX * 4f + 3f, -13f * sy), 2.4f, new Color(1f, 0.24f, 0.34f));
            }
        }
        else if (e.Kind == EnemyKind.Charger)
        {
            Vector2[] body =
            {
                p + new Vector2(-13f * sx, 4f),
                p + new Vector2(-15f * sx, -18f * sy),
                p + new Vector2(-8f * sx, -30f * sy),
                p + new Vector2(0f, -24f * sy),
                p + new Vector2(8f * sx, -30f * sy),
                p + new Vector2(15f * sx, -18f * sy),
                p + new Vector2(13f * sx, 4f)
            };
            DrawColoredPolygon(body, inkFill);
            DrawPolyline(body, rim, 2.2f, true);
            Vector2 spearDir = e.TelegraphTimer > 0f ? (e.TelegraphTarget - e.Pos).Normalized() : new Vector2(e.FacingX, 0.1f).Normalized();
            DrawLine(p + new Vector2(0, -12f) - spearDir * 14f, p + new Vector2(0, -12f) + spearDir * 32f, new Color(0.88f, 0.22f, 0.28f, 1f), 3.0f, true);
            if (!flash) DrawCircle(p + new Vector2(e.FacingX * 4f, -17f * sy), 3.0f, new Color(1f, 0.32f, 0.35f));
        }
        else if (e.Kind == EnemyKind.Brute)
        {
            Vector2[] body =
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
            DrawColoredPolygon(body, inkFill);
            DrawPolyline(body, flash ? Colors.White : new Color(0.88f, 0.34f, 0.26f, 0.92f), 2.8f, true);
            if (!flash)
            {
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
            Vector2[] armor =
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
