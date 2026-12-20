using Godot;

namespace LingguanInk;

// Keep incoming danger above additive light. Actor sorting stays in the original layer.
public partial class InkDangerLayer : Node2D
{
    public CombatWorld World { get; set; } = null!;

    public override void _Draw()
    {
        DrawJourneyDanger();
        bool v12 = JourneySim?.V12Enabled == true;
        if (v12 && JourneySim is {} tide) DrawV12ArcherWarnings(tide);
        var marker = World.Hero.Pos + Vector2.Up * 83;
        DrawPolyline(new[] { marker + new Vector2(-7, -5), marker, marker + new Vector2(7, -5) },
            new Color(1f, .91f, .64f, .96f), 2.6f, true);
        for (int i = 0; i < World.Enemies.Count; i++)
        {
            var e = World.Enemies[i];
            if (e.Dead || e.TelegraphTimer <= 0f) continue;
            float progress = 1f - e.TelegraphTimer / Mathf.Max(0.01f, e.TelegraphDuration);

            if (e.Kind == EnemyKind.Charger)
            {
                if (v12) DrawV12ChargeLane(e.Pos, (e.TelegraphTarget - e.Pos).Normalized(), 680f * .28f, e.Radius + 22f, progress);
                else DrawChargeLane(e.Pos, (e.TelegraphTarget - e.Pos).Normalized(), 240f, 18f, progress);
            }
            else if (e.Kind == EnemyKind.Brute)
            {
                DrawSlamCircle(e.Pos, 128f, progress);
            }
            else if (e.Kind == EnemyKind.Boss)
            {
                if (e.BossPattern == 0)
                {
                    if (v12) DrawV12ChargeLane(e.Pos, (e.TelegraphTarget - e.Pos).Normalized(), 820f * .36f, e.Radius + 22f, progress);
                    else DrawChargeLane(e.Pos, (e.TelegraphTarget - e.Pos).Normalized(), 360f, 34f, progress);
                }
                else if (e.BossPattern == 1)
                    DrawSlamCircle(e.Pos, 195f, progress);
                else
                {
                    Vector2 aim = (e.TelegraphTarget - e.Pos).Normalized();
                    int cnt = v12 && e.V12VolleyCount > 0 ? e.V12VolleyCount : e.Hp < e.MaxHp * 0.5f ? 5 : 3;
                    for (int k = 0; k < cnt; k++)
                    {
                        float off = (k - (cnt - 1) * 0.5f) * 0.28f;
                        var dir = aim.Rotated(off);
                        if (v12) DrawV12ChargeLane(e.Pos + dir * 34, dir, 490f * 1.6f, 42f, progress);
                        else DrawChargeLane(e.Pos, dir, 340f, 13f, progress);
                    }
                }
            }
        }

        // 6. Boss crimson blade projectiles
        for (int i = 0; i < World.EnemyShots.Count; i++)
        {
            var s = World.EnemyShots[i];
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

    private void DrawV12ChargeLane(Vector2 origin, Vector2 dir, float length, float radius, float progress)
    {
        // Swept reach of the circular contact/shots. Low FX still uses this exact geometry.
        DrawChargeLane(origin, dir, length, radius, progress);
        Color rim = new(1f, .26f, .32f, .72f);
        float angle = dir.Angle();
        DrawArc(origin, radius, angle + Mathf.Pi / 2, angle + Mathf.Pi * 1.5f, 14, rim, 1.8f, true);
        DrawArc(origin + dir * length, radius, angle - Mathf.Pi / 2, angle + Mathf.Pi / 2, 14, rim, 1.8f, true);
    }

    private void DrawSlamCircle(Vector2 center, float slamR, float progress)
    {
        DrawCircle(center, slamR, new Color(0.92f, 0.12f, 0.22f, 0.12f));
        DrawCircle(center, slamR * progress, new Color(0.98f, 0.18f, 0.26f, 0.25f));
        DrawArc(center, slamR, 0f, Mathf.Tau, 40, new Color(1.0f, 0.28f, 0.34f, 0.92f), 3.2f, true);
    }

}
