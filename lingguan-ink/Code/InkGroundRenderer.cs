using System;
using Godot;

namespace LingguanInk;

public partial class InkGroundRenderer : Node2D
{
    private CombatWorld? _world;

    public void Bind(CombatWorld world) => _world = world;

    public override void _Draw()
    {
        if (_world == null) return;

        Vector2 cam = _world.CameraPos;
        Vector2 viewSize = GetViewportRect().Size;
        float halfW = viewSize.X * 0.62f;
        float halfH = viewSize.Y * 0.62f;

        // 1. Base dark ink-slate flagstones tiled infinitely
        const float tileW = 148f;
        const float tileH = 104f;
        int minX = Mathf.FloorToInt((cam.X - halfW) / tileW) - 1;
        int maxX = Mathf.CeilToInt((cam.X + halfW) / tileW) + 1;
        int minY = Mathf.FloorToInt((cam.Y - halfH) / tileH) - 1;
        int maxY = Mathf.CeilToInt((cam.Y + halfH) / tileH) + 1;

        var groutColor = new Color(0.032f, 0.038f, 0.058f, 1f);
        var edgeHi = new Color(0.145f, 0.170f, 0.235f, 0.24f);

        for (int ty = minY; ty <= maxY; ty++)
        {
            float rowOffset = (ty & 1) == 0 ? 0f : tileW * 0.5f;
            for (int tx = minX; tx <= maxX; tx++)
            {
                uint h = Hash2(tx, ty);
                float tone = (h & 255) / 255f;
                var rect = new Rect2(tx * tileW + rowOffset, ty * tileH, tileW - 3f, tileH - 3f);

                // Subtle cool ink-stone tonal shifts
                Color stone = new Color(
                    0.068f + tone * 0.022f,
                    0.078f + tone * 0.026f,
                    0.108f + tone * 0.034f,
                    1f);

                DrawRect(rect, stone, true);
                DrawLine(new Vector2(rect.Position.X + 3, rect.Position.Y + 2),
                         new Vector2(rect.End.X - 3, rect.Position.Y + 2), edgeHi, 1.5f);
                DrawRect(new Rect2(rect.Position, rect.Size), groutColor, false, 1.5f);

                // Occasional weathered ink crack or frost patch
                if ((h & 15) == 0)
                {
                    Vector2 c = rect.GetCenter();
                    DrawLine(c + new Vector2(-24, -10), c + new Vector2(4, 3), groutColor, 1.8f);
                    DrawLine(c + new Vector2(4, 3), c + new Vector2(22, -6), groutColor, 1.2f);
                }
                else if ((h & 31) == 7)
                {
                    // Subtle pale snow-wash drift on flagstone corner
                    DrawCircle(rect.Position + new Vector2(28f, 24f), 26f, new Color(0.62f, 0.72f, 0.86f, 0.045f));
                }
            }
        }

        // 2. Sparse ancient stone lanterns / broken border steles as spatial landmarks
        const float cell = 560f;
        int cMinX = Mathf.FloorToInt((cam.X - halfW) / cell) - 1;
        int cMaxX = Mathf.CeilToInt((cam.X + halfW) / cell) + 1;
        int cMinY = Mathf.FloorToInt((cam.Y - halfH) / cell) - 1;
        int cMaxY = Mathf.CeilToInt((cam.Y + halfH) / cell) + 1;

        for (int cy = cMinY; cy <= cMaxY; cy++)
        {
            for (int cx = cMinX; cx <= cMaxX; cx++)
            {
                uint h = Hash2(cx * 17 + 3, cy * 31 + 11);
                float ox = ((h & 255) / 255f - 0.5f) * 280f;
                float oy = (((h >> 8) & 255) / 255f - 0.5f) * 280f;
                Vector2 pos = new Vector2(cx * cell + ox, cy * cell + oy);

                if ((h & 3) == 0)
                    DrawStoneLantern(pos, _world.ElapsedTime + (h & 63) * 0.1f);
                else if ((h & 3) == 1)
                    DrawWeatheredStele(pos);
            }
        }

        // 3. Fallen enemy ink stains on stone
        for (int i = 0; i < _world.Stains.Count; i++)
        {
            var s = _world.Stains[i];
            float fade = 1f - Mathf.SmoothStep(s.MaxAge * 0.65f, s.MaxAge, s.Age);
            Color col = new Color(s.Color.R, s.Color.G, s.Color.B, s.Color.A * fade);
            DrawSetTransform(s.Pos, s.Angle, new Vector2(1.15f, 0.78f));
            DrawCircle(Vector2.Zero, s.Radius, col);
            DrawCircle(new Vector2(s.Radius * 0.55f, s.Radius * 0.2f), s.Radius * 0.52f, col);
            DrawCircle(new Vector2(-s.Radius * 0.48f, -s.Radius * 0.25f), s.Radius * 0.38f, col);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        // 4. Fire rings (Lantern school) on ground
        for (int i = 0; i < _world.FireRings.Count; i++)
        {
            var r = _world.FireRings[i];
            float life = 1f - r.Age / r.Duration;
            float pulse = 0.94f + Mathf.Sin(_world.ElapsedTime * 8f + i) * 0.06f;
            float rad = r.Radius * pulse;
            DrawCircle(r.Pos, rad, new Color(0.95f, 0.28f, 0.08f, 0.14f * life));
            DrawArc(r.Pos, rad, 0f, Mathf.Tau, 40, new Color(1.0f, 0.54f, 0.20f, 0.72f * life), 3.2f, true);
            DrawArc(r.Pos, rad * 0.68f, _world.ElapsedTime * 1.4f, _world.ElapsedTime * 1.4f + Mathf.Tau * 0.8f, 24,
                new Color(1.0f, 0.78f, 0.35f, 0.45f * life), 2.0f, true);
        }

        // 5. Thunder mines (Thunder school) seals on ground
        for (int i = 0; i < _world.ThunderMines.Count; i++)
        {
            var m = _world.ThunderMines[i];
            float pulse = 0.85f + Mathf.Sin(_world.ElapsedTime * 14f + i) * 0.15f;
            Color c = SwordManual.SchoolPrimary(SwordSchool.Thunder);
            DrawCircle(m.Pos, 28f * pulse, new Color(c.R, c.G, c.B, 0.18f));
            DrawArc(m.Pos, 30f * pulse, 0f, Mathf.Tau, 24, new Color(c.R, c.G, c.B, 0.85f), 2.4f, true);
            DrawDiamond(m.Pos, 13f * pulse, new Color(0.95f, 0.90f, 1.0f, 0.92f));
        }

        // 6. Drifting cold snow / ash motes for dark pass atmosphere
        if (!_world.LowVfx)
        {
            float t = _world.ElapsedTime;
            for (int i = 0; i < 42; i++)
            {
                float sx = Mathf.PosMod(i * 197.3f - t * (62f + (i % 5) * 14f) - cam.X, viewSize.X + 180f) + cam.X - (viewSize.X * 0.5f + 90f);
                float sy = Mathf.PosMod(i * 113.7f + t * (28f + (i % 4) * 9f) - cam.Y, viewSize.Y + 140f) + cam.Y - (viewSize.Y * 0.5f + 70f);
                float alpha = 0.14f + (i % 4) * 0.05f;
                DrawCircle(new Vector2(sx, sy), 1.6f + (i % 3) * 0.7f, new Color(0.82f, 0.88f, 0.98f, alpha));
            }
        }
    }

    private void DrawStoneLantern(Vector2 pos, float t)
    {
        float flicker = 0.92f + Mathf.Sin(t * 7.3f) * 0.08f;
        // Warm amber pool on dark flagstones
        DrawCircle(pos, 118f * flicker, new Color(0.95f, 0.48f, 0.16f, 0.05f));
        DrawCircle(pos, 64f * flicker, new Color(1.00f, 0.58f, 0.22f, 0.09f));
        // Shadow
        DrawSetTransform(pos + new Vector2(4, 10), 0f, new Vector2(1.2f, 0.65f));
        DrawCircle(Vector2.Zero, 18f, new Color(0.01f, 0.01f, 0.02f, 0.55f));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        // Stone pedestal + lantern head
        DrawRect(new Rect2(pos.X - 10, pos.Y - 6, 20, 14), new Color(0.14f, 0.16f, 0.21f, 1f), true);
        DrawRect(new Rect2(pos.X - 6, pos.Y - 22, 12, 16), new Color(0.18f, 0.20f, 0.26f, 1f), true);
        // Glowing ember core
        DrawCircle(pos + new Vector2(0, -18), 4.5f * flicker, new Color(1.0f, 0.72f, 0.28f, 0.95f));
        // Eaves cap
        Vector2[] cap =
        {
            pos + new Vector2(-14, -22),
            pos + new Vector2(0, -32),
            pos + new Vector2(14, -22)
        };
        DrawColoredPolygon(cap, new Color(0.12f, 0.14f, 0.19f, 1f));
    }

    private void DrawWeatheredStele(Vector2 pos)
    {
        DrawSetTransform(pos + new Vector2(6, 10), 0f, new Vector2(1.3f, 0.6f));
        DrawCircle(Vector2.Zero, 22f, new Color(0.01f, 0.01f, 0.02f, 0.48f));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        Vector2[] stone =
        {
            pos + new Vector2(-14, 6),
            pos + new Vector2(-11, -24),
            pos + new Vector2(2, -32),
            pos + new Vector2(13, -18),
            pos + new Vector2(15, 6)
        };
        DrawColoredPolygon(stone, new Color(0.12f, 0.14f, 0.19f, 1f));
        DrawPolyline(stone, new Color(0.24f, 0.28f, 0.36f, 0.55f), 1.5f, true);
    }

    private void DrawDiamond(Vector2 center, float r, Color col)
    {
        Vector2[] pts =
        {
            center + new Vector2(0, -r),
            center + new Vector2(r * 0.75f, 0),
            center + new Vector2(0, r),
            center + new Vector2(-r * 0.75f, 0)
        };
        DrawColoredPolygon(pts, col);
    }

    private static uint Hash2(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }
}
