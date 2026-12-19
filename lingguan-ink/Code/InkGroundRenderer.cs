using System;
using Godot;

namespace LingguanInk;

public partial class InkGroundRenderer : Node2D
{
    private CombatWorld? _world;

    public void Bind(CombatWorld world) => _world = world;

    // One seamless courtyard tile. All weathering is baked once, never sampled in the combat loop.
    private ImageTexture? _slate;
    private static readonly Vector2[] Brush =
    {
        new(-.72f,.12f), new(-.58f,-.36f), new(-.18f,-.59f), new(.37f,-.37f),
        new(1.15f,-.28f), new(.52f,-.08f), new(.82f,.04f), new(.2f,.18f),
        new(.49f,.35f), new(-.16f,.43f)
    };
    private static ImageTexture BakeSlate()
    {
        const int size = 1024;
        var rgb = new byte[size * size * 3];
        var wash = new float[size * size];
        for (int step = 256; step >= 2; step /= 2)
        {
            int mask = size / step - 1;
            float Sample(int x, int y) => (Hash2((x & mask) + step, (y & mask) - step) & 255) / 255f - 0.5f;
            for (int y = 0; y < size; y++)
            {
                int iy = y / step;
                float v = (y % step) / (float)step;
                v *= v * (3 - 2 * v);
                for (int x = 0; x < size; x += step)
                {
                    int ix = x / step;
                    float left = Mathf.Lerp(Sample(ix, iy), Sample(ix, iy + 1), v);
                    float right = Mathf.Lerp(Sample(ix + 1, iy), Sample(ix + 1, iy + 1), v);
                    for (int j = 0; j < step; j++)
                    {
                        float u = j / (float)step;
                        wash[y * size + x + j] += Mathf.Lerp(left, right, u*u*(3-2*u)) * (step >= 64 ? 9f : 4f);
                    }
                }
            }
        }
        for (int i = 0; i < wash.Length; i++)
        {
            int y = i / size, row = y / 128, x = (i % size + (row % 2) * 128) % size;
            float grain = (Hash2(x, y) & 255) / 255f;
            float stone = (Hash2(x / 256, row) & 7) * 0.7f;
            float edge = Math.Min(x % 256, y % 128);
            float seam = edge < 2 ? -9f + grain * 4f : edge < 4 ? 5f * grain : 0f;
            float value = 28f + wash[i] + stone + seam + grain * 3f;
            rgb[3*i] = (byte)Math.Max(10f, value * 0.79f);
            rgb[3*i+1] = (byte)Math.Max(13f, value * 1.06f);
            rgb[3*i+2] = (byte)Math.Max(18f, value * 1.36f);
        }
        using var image = Image.CreateFromData(size, size, false, Image.Format.Rgb8, rgb);
        return ImageTexture.CreateFromImage(image);
    }

    // Flush inlays use subdued, broken strokes to distinguish them from combat telegraphs.
    private void DrawInlay(Vector2 center)
    {
        DrawSetTransform(center, 0f, new Vector2(1f, 0.68f));
        Color brass = new(0.68f, 0.56f, 0.34f, 0.28f);
        Color cut = new(0.02f, 0.04f, 0.08f, 0.55f);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.Tau / 8;
            var dir = Vector2.FromAngle(a);
            var side = new Vector2(-dir.Y, dir.X);
            DrawArc(Vector2.Zero, 213, a+0.04f, a+0.75f, 16, cut, 5f, true);
            DrawArc(Vector2.Zero, 212, a+0.04f, a+0.75f, 16, brass, 1.7f, true);
            DrawArc(Vector2.Zero, 167, a+0.07f, a+0.72f, 16, brass, 1.3f, true);
            DrawLine(dir*167, dir*220, cut, 5f);
            for (int j = 0; j < 3; j++)
            {
                var p = dir * (178 + j * 10);
                var gap = side * ((i & (1 << j)) == 0 ? 0 : 5);
                DrawLine(p-side*22, p-gap, brass, 4f);
                DrawLine(p+gap, p+side*22, brass, 4f);
            }
            var tip = dir * (i % 2 == 0 ? 152 : 106);
            DrawColoredPolygon(new[] { tip, dir*53 + side*19, dir*24 }, cut);
            DrawPolyline(new[] { dir*53 + side*19, tip, dir*53 - side*19 }, brass, 1.8f, true);
        }
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawCourt(Vector2 cam, Vector2 extent, bool simple)
    {
        _slate ??= BakeSlate();
        for (float y = Mathf.Floor((cam.Y - extent.Y)/704f)*704; y < cam.Y + extent.Y; y += 704)
            for (float x = Mathf.Floor((cam.X - extent.X)/1024f)*1024; x < cam.X + extent.X; x += 1024)
                DrawTextureRect(_slate, new Rect2(x, y, 1024, 704), false);

        var origin = new Vector2(Mathf.Round(cam.X/2048)*2048, Mathf.Round(cam.Y/1408)*1408);
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            Vector2 center = origin + new Vector2(x*2048, y*1408);
            if (Mathf.Abs(center.X-cam.X) < extent.X+224 && Mathf.Abs(center.Y-cam.Y) < extent.Y+160)
                DrawInlay(center);
        }
        if (simple) return;
        for (int y = Mathf.FloorToInt((cam.Y-extent.Y)/240); y <= (cam.Y+extent.Y)/240; y++)
        for (int x = Mathf.FloorToInt((cam.X-extent.X)/320); x <= (cam.X+extent.X)/320; x++)
        {
            uint h = Hash2(x+117, y-41);
            Vector2 c = new(x*320 + 30 + (h & 255), y*240 + 40 + ((h >> 8) & 127));
            var a = Vector2.FromAngle((h >> 16) * 0.013f);
            var b = new Vector2(-a.Y, a.X);
            DrawPolyline(new[] { c-a*38, c-a*8+b*4, c, c+a*16+b*5, c+a*27+b*3 },
                new Color(0.02f,0.04f,0.07f,0.45f),1.3f,true);
            for (int j = 0; j < 4; j++)
            {
                Vector2 p = c + a*(j*j*5-22) + b*(j%2==0 ? -8 : 12);
                Vector2 stem = Vector2.FromAngle((h%29)+j*2.5f) * (5+j);
                var cross = new Vector2(-stem.Y, stem.X)*0.36f;
                DrawColoredPolygon(new[] {p-stem, p+cross, p+stem, p-cross},
                    new Color(0.55f,0.25f+j*0.045f,0.12f,0.38f));
            }
        }
    }

    public override void _Draw()
    {
        if (_world == null) return;

        Vector2 cam = _world.CameraPos;
        Vector2 viewSize = GetViewportRect().Size;
        float halfW = viewSize.X * 0.62f;
        float halfH = viewSize.Y * 0.62f;

        DrawCourt(cam, new Vector2(halfW, halfH), _world.LowVfx);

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

        DrawJourneyMarks();

        // 3. Fallen enemy ink stains on stone
        for (int i = 0; i < _world.Stains.Count; i++)
        {
            var s = _world.Stains[i];
            float fade = 1f - Mathf.SmoothStep(0.2f, s.MaxAge * 0.48f, s.Age);
            if (fade <= 0f || Mathf.Abs(s.Pos.X-cam.X) > halfW+100 || Mathf.Abs(s.Pos.Y-cam.Y) > halfH+100) continue;
            Color col = new(s.Color.R, s.Color.G, s.Color.B, s.Color.A * 0.58f * fade);
            float width = 0.48f + (s.Seed % 11)*0.024f;
            DrawSetTransform(s.Pos, s.Angle, new Vector2(s.Radius, s.Radius * width));
            DrawColoredPolygon(Brush, col);
            if (!_world.LowVfx)
            {
                DrawCircle(new Vector2(1.13f, .08f * (s.Seed % 7)), .105f, col);
                DrawCircle(new Vector2(.78f, -.61f), .16f, col);
            }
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
        DrawSetTransform(pos, 0f, new Vector2(1f, 0.72f));
        for (int i = 1; i <= 12; i++)
            DrawCircle(Vector2.Zero, i*12, new Color(1f, 0.49f, 0.14f, (13-i)*0.003f*flicker));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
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
        DrawPolyline(cap, new Color(.45f,.48f,.53f), 1.8f, true);
        DrawLine(pos+new Vector2(-16,-23), pos+new Vector2(16,-23), new Color(.61f,.44f,.22f), 2f);
        DrawLine(pos+new Vector2(-10,-6), pos+new Vector2(10,-6), new Color(.41f,.38f,.32f), 2f);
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
