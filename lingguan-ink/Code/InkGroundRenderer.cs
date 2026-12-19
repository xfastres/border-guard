using System;
using Godot;

namespace LingguanInk;

public partial class InkGroundRenderer : Node2D
{
    private CombatWorld? _world;

    public void Bind(CombatWorld world) => _world = world;

    // One seamless courtyard tile. All weathering is baked once, never sampled in the combat loop.
    private ImageTexture? _slate, _glowTex, _dotTex, _stainTex;
    private readonly Vector2[] _capScratch = new Vector2[3];
    private readonly Vector2[] _stoneScratch = new Vector2[5];
    private readonly Vector2[] _diamondScratch = new Vector2[4];

    private static ImageTexture BakeStainTexture()
    {
        const int w = 64, h = 40;
        var rgba = new byte[w * h * 4];
        for (int py = 0; py < h; py++)
        for (int px = 0; px < w; px++)
        {
            float lx = (px + 0.5f) / w * 2.4f - 1.0f;
            float ly = (py + 0.5f) / h * 1.4f - 0.7f;
            bool inside = false;
            for (int i = 0, j = Brush.Length - 1; i < Brush.Length; j = i++)
            {
                Vector2 a = Brush[i], b = Brush[j];
                if (((a.Y > ly) != (b.Y > ly)) && (lx < (b.X - a.X) * (ly - a.Y) / (b.Y - a.Y) + a.X))
                    inside = !inside;
            }
            if (!inside) continue;
            int idx = (py * w + px) * 4;
            rgba[idx] = 255;
            rgba[idx + 1] = 255;
            rgba[idx + 2] = 255;
            rgba[idx + 3] = 255;
        }
        using var img = Image.CreateFromData(w, h, false, Image.Format.Rgba8, rgba);
        return ImageTexture.CreateFromImage(img);
    }

    private static ImageTexture BakeRadial(int sz, bool soft)
    {
        var rgba = new byte[sz * sz * 4];
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float dx = (x - half) / half;
            float dy = (y - half) / half;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = r >= 1f ? 0f : soft ? (1f - r) * (1f - r) : Mathf.SmoothStep(1f, 0.72f, r);
            int idx = (y * sz + x) * 4;
            rgba[idx] = 255;
            rgba[idx + 1] = 255;
            rgba[idx + 2] = 255;
            rgba[idx + 3] = (byte)Mathf.RoundToInt(a * 255f);
        }
        using var img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, rgba);
        return ImageTexture.CreateFromImage(img);
    }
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
        // Bake scattered cracks and autumn leaves once into the courtyard tile (zero per-frame polygons).
        for (int cy = 0; cy < 4; cy++)
        for (int cx = 0; cx < 4; cx++)
        {
            uint h = Hash2(cx + 117, cy - 41);
            float ox = cx * 256f + 30f + (h & 191);
            float oy = cy * 256f + 30f + ((h >> 8) & 191);
            var a = Vector2.FromAngle((h >> 16) * 0.013f);
            var b = new Vector2(-a.Y, a.X);
            for (int j = 0; j < 4; j++)
            {
                Vector2 p = new Vector2(ox, oy) + a * (j * j * 5f - 22f) + b * (j % 2 == 0 ? -8f : 12f);
                Vector2 stem = Vector2.FromAngle((h % 29) + j * 2.5f) * (6f + j);
                float cr = 0.55f, cg = 0.25f + j * 0.045f, cb = 0.12f, ca = 0.38f;
                int minX = Mathf.FloorToInt(p.X - 12f), maxX = Mathf.CeilToInt(p.X + 12f);
                int minY = Mathf.FloorToInt(p.Y - 12f), maxY = Mathf.CeilToInt(p.Y + 12f);
                float invLen = 1f / Mathf.Max(1f, stem.Length());
                Vector2 dir = stem * invLen;
                Vector2 perp = new(-dir.Y, dir.X);
                float halfL = stem.Length(), halfW = halfL * 0.36f;
                for (int py = minY; py <= maxY; py++)
                for (int px = minX; px <= maxX; px++)
                {
                    float dx = px - p.X, dy = py - p.Y;
                    float u = Mathf.Abs(dx * dir.X + dy * dir.Y) / halfL;
                    float v = Mathf.Abs(dx * perp.X + dy * perp.Y) / halfW;
                    if (u + v > 1f) continue;
                    int wx = ((px % size) + size) % size;
                    int wy = ((py % size) + size) % size;
                    int idx = (wy * size + wx) * 3;
                    rgb[idx] = (byte)Mathf.RoundToInt(Mathf.Lerp(rgb[idx], cr * 255f, ca));
                    rgb[idx + 1] = (byte)Mathf.RoundToInt(Mathf.Lerp(rgb[idx + 1], cg * 255f, ca));
                    rgb[idx + 2] = (byte)Mathf.RoundToInt(Mathf.Lerp(rgb[idx + 2], cb * 255f, ca));
                }
            }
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
        if (_journeySim is { V12Enabled: true } v12) DrawV12Tide(v12);

        // 3. Fallen enemy ink stains on stone (batched via pre-baked stain texture)
        _glowTex ??= BakeRadial(64, soft: true);
        _dotTex ??= BakeRadial(32, soft: false);
        _stainTex ??= BakeStainTexture();
        for (int i = 0; i < _world.Stains.Count; i++)
        {
            var s = _world.Stains[i];
            float fade = 1f - Mathf.SmoothStep(0.2f, s.MaxAge * 0.48f, s.Age);
            if (fade <= 0f || Mathf.Abs(s.Pos.X - cam.X) > halfW + 100 || Mathf.Abs(s.Pos.Y - cam.Y) > halfH + 100) continue;
            Color col = new(s.Color.R, s.Color.G, s.Color.B, s.Color.A * 0.58f * fade);
            float rx = s.Radius * 1.15f;
            float ry = s.Radius * (0.48f + (s.Seed % 11) * 0.024f);
            DrawTextureRect(_stainTex, new Rect2(s.Pos.X - rx, s.Pos.Y - ry, rx * 2f, ry * 2f), false, col);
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
        _glowTex ??= BakeRadial(64, soft: true);
        _dotTex ??= BakeRadial(32, soft: false);
        DrawTextureRect(_glowTex, new Rect2(pos.X - 144f, pos.Y - 104f, 288f, 208f), false, new Color(1f, 0.49f, 0.14f, 0.22f * flicker));
        DrawTextureRect(_dotTex, new Rect2(pos.X + 4f - 21.6f, pos.Y + 10f - 11.7f, 43.2f, 23.4f), false, new Color(0.01f, 0.01f, 0.02f, 0.55f));
        // Stone pedestal + lantern head
        DrawRect(new Rect2(pos.X - 10, pos.Y - 6, 20, 14), new Color(0.14f, 0.16f, 0.21f, 1f), true);
        DrawRect(new Rect2(pos.X - 6, pos.Y - 22, 12, 16), new Color(0.18f, 0.20f, 0.26f, 1f), true);
        // Glowing ember core
        float r = 4.5f * flicker;
        DrawTextureRect(_dotTex, new Rect2(pos.X - r, pos.Y - 18f - r, r * 2f, r * 2f), false, new Color(1.0f, 0.72f, 0.28f, 0.95f));
        // Eaves cap
        _capScratch[0] = pos + new Vector2(-14, -22);
        _capScratch[1] = pos + new Vector2(0, -32);
        _capScratch[2] = pos + new Vector2(14, -22);
        DrawColoredPolygon(_capScratch, new Color(0.12f, 0.14f, 0.19f, 1f));
        DrawPolyline(_capScratch, new Color(.45f, .48f, .53f), 1.8f, false);
        DrawLine(pos + new Vector2(-16, -23), pos + new Vector2(16, -23), new Color(.61f, .44f, .22f), 2f);
        DrawLine(pos + new Vector2(-10, -6), pos + new Vector2(10, -6), new Color(.41f, .38f, .32f), 2f);
    }

    private void DrawWeatheredStele(Vector2 pos)
    {
        _dotTex ??= BakeRadial(32, soft: false);
        DrawTextureRect(_dotTex, new Rect2(pos.X + 6f - 28.6f, pos.Y + 10f - 13.2f, 57.2f, 26.4f), false, new Color(0.01f, 0.01f, 0.02f, 0.48f));

        _stoneScratch[0] = pos + new Vector2(-14, 6);
        _stoneScratch[1] = pos + new Vector2(-11, -24);
        _stoneScratch[2] = pos + new Vector2(2, -32);
        _stoneScratch[3] = pos + new Vector2(13, -18);
        _stoneScratch[4] = pos + new Vector2(15, 6);
        DrawColoredPolygon(_stoneScratch, new Color(0.12f, 0.14f, 0.19f, 1f));
        DrawPolyline(_stoneScratch, new Color(0.24f, 0.28f, 0.36f, 0.55f), 1.5f, false);
    }

    private void DrawDiamond(Vector2 center, float r, Color col)
    {
        _diamondScratch[0] = center + new Vector2(0, -r);
        _diamondScratch[1] = center + new Vector2(r * 0.75f, 0);
        _diamondScratch[2] = center + new Vector2(0, r);
        _diamondScratch[3] = center + new Vector2(-r * 0.75f, 0);
        DrawColoredPolygon(_diamondScratch, col);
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
