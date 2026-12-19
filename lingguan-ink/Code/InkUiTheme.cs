using System;
using Godot;

namespace LingguanInk;

// Procedural dark-ink wuxia UI theme: xuan-paper ink wash, antique brass double-line corner frets,
// vermilion seal stamps, brush dividers, and crisp school emblems. Baked once; zero external assets.
internal static class InkUiTheme
{
    internal static readonly Color InkPaperBg = new(0.068f, 0.066f, 0.072f, 0.94f);
    internal static readonly Color InkCardBg = new(0.095f, 0.092f, 0.096f, 0.96f);
    internal static readonly Color InkCardHoverBg = new(0.145f, 0.132f, 0.118f, 0.98f);
    internal static readonly Color InkDeepBg = new(0.048f, 0.046f, 0.052f, 0.90f);
    internal static readonly Color BrassBright = new(0.86f, 0.72f, 0.45f, 0.96f);
    internal static readonly Color BrassMid = new(0.62f, 0.50f, 0.31f, 0.85f);
    internal static readonly Color BrassDim = new(0.36f, 0.30f, 0.21f, 0.70f);
    internal static readonly Color TitleGold = new(0.96f, 0.87f, 0.67f, 1f);
    internal static readonly Color XuanWhite = new(0.93f, 0.90f, 0.84f, 1f);
    internal static readonly Color MutedInk = new(0.66f, 0.63f, 0.58f, 1f);
    internal static readonly Color VermilionFill = new(0.66f, 0.17f, 0.14f, 0.96f);
    internal static readonly Color VermilionRim = new(0.90f, 0.42f, 0.32f, 0.95f);
    internal static readonly Color JadeAccent = new(0.46f, 0.84f, 0.76f, 0.95f);

    private static Font? _titleFont, _bodyFont;
    private static ImageTexture? _paperWash;
    private static readonly ImageTexture?[] _emblems = new ImageTexture?[5];

    internal static Font TitleFont()
    {
        if (_titleFont != null) return _titleFont;
        var sf = new SystemFont
        {
            FontNames = new[] { "KaiTi", "STKaiti", "FangSong", "Noto Serif CJK SC", "Microsoft YaHei UI", "SimHei" },
            FontWeight = 700
        };
        _titleFont = sf;
        return _titleFont;
    }

    internal static Font BodyFont()
    {
        if (_bodyFont != null) return _bodyFont;
        var sf = new SystemFont
        {
            FontNames = new[] { "Microsoft YaHei UI", "Noto Sans CJK SC", "PingFang SC", "SimHei" }
        };
        _bodyFont = sf;
        return _bodyFont;
    }

    internal static StyleBoxFlat MakeFlatBox(Color bg, Color border, int borderWidth = 1, int radius = 4, int padX = 12, int padY = 8) => new()
    {
        BgColor = bg,
        BorderColor = border,
        BorderWidthLeft = borderWidth,
        BorderWidthRight = borderWidth,
        BorderWidthTop = borderWidth,
        BorderWidthBottom = borderWidth,
        CornerRadiusTopLeft = radius,
        CornerRadiusTopRight = radius,
        CornerRadiusBottomLeft = radius,
        CornerRadiusBottomRight = radius,
        ContentMarginLeft = padX,
        ContentMarginRight = padX,
        ContentMarginTop = padY,
        ContentMarginBottom = padY
    };

    internal static ImageTexture PaperWashTexture()
    {
        if (_paperWash != null) return _paperWash;
        const int sz = 192;
        var rgba = new byte[sz * sz * 4];
        static uint H(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float nx = (x / (float)(sz - 1)) * 2f - 1f;
            float ny = (y / (float)(sz - 1)) * 2f - 1f;
            float edge = Mathf.Clamp(nx * nx * 0.55f + ny * ny * 0.55f, 0f, 1f);
            float grain = (H(x, y) & 255) / 255f;
            float fiber = (H(x / 6, y) & 63) / 63f * 0.5f + (H(x, y / 8) & 63) / 63f * 0.5f;
            float cloud = 0.5f + 0.5f * Mathf.Sin(x * 0.045f + Mathf.Cos(y * 0.038f) * 1.4f) * Mathf.Cos(y * 0.042f);
            float lum = 0.085f + cloud * 0.042f + (grain - 0.5f) * 0.025f + (fiber - 0.5f) * 0.022f - edge * 0.048f;
            int idx = (y * sz + x) * 4;
            rgba[idx] = (byte)Mathf.Clamp(Mathf.RoundToInt((lum * 1.06f) * 255f), 0, 255);
            rgba[idx + 1] = (byte)Mathf.Clamp(Mathf.RoundToInt((lum * 1.00f) * 255f), 0, 255);
            rgba[idx + 2] = (byte)Mathf.Clamp(Mathf.RoundToInt((lum * 0.94f) * 255f), 0, 255);
            rgba[idx + 3] = (byte)Mathf.Clamp(Mathf.RoundToInt((0.36f + edge * 0.24f) * 255f), 0, 255);
        }
        using var img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, rgba);
        _paperWash = ImageTexture.CreateFromImage(img);
        return _paperWash;
    }

    // 0 = ReturnEdge (twin blades), 1 = Thunder (lightning talisman), 2 = Lantern (lotus flame),
    // 3 = Attribute/Jade crest, 4 = Rare/Evolution golden seal.
    internal static ImageTexture Emblem(int kind)
    {
        int k = Math.Clamp(kind, 0, _emblems.Length - 1);
        if (_emblems[k] != null) return _emblems[k]!;
        const int sz = 40;
        var rgba = new byte[sz * sz * 4];
        float c = (sz - 1) * 0.5f;

        static void Plot(byte[] buf, int stride, int px, int py, Color col, float cov)
        {
            if ((uint)px >= (uint)stride || (uint)py >= (uint)stride) return;
            float a = Mathf.Clamp(col.A * cov, 0f, 1f);
            if (a <= 0.002f) return;
            int idx = (py * stride + px) * 4;
            float da = buf[idx + 3] / 255f;
            float oa = a + da * (1f - a);
            if (oa <= 0.002f) return;
            float inv = 1f / oa;
            buf[idx] = (byte)Mathf.RoundToInt(Mathf.Clamp((col.R * a + (buf[idx] / 255f) * da * (1f - a)) * inv, 0f, 1f) * 255f);
            buf[idx + 1] = (byte)Mathf.RoundToInt(Mathf.Clamp((col.G * a + (buf[idx + 1] / 255f) * da * (1f - a)) * inv, 0f, 1f) * 255f);
            buf[idx + 2] = (byte)Mathf.RoundToInt(Mathf.Clamp((col.B * a + (buf[idx + 2] / 255f) * da * (1f - a)) * inv, 0f, 1f) * 255f);
            buf[idx + 3] = (byte)Mathf.RoundToInt(Mathf.Clamp(oa, 0f, 1f) * 255f);
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float l2 = ab.LengthSquared();
            float t = l2 > 1e-5f ? Mathf.Clamp((p - a).Dot(ab) / l2, 0f, 1f) : 0f;
            return p.DistanceTo(a + ab * t);
        }

        Color primary = k switch
        {
            0 => SwordManual.SchoolPrimary(SwordSchool.ReturnEdge),
            1 => SwordManual.SchoolPrimary(SwordSchool.Thunder),
            2 => SwordManual.SchoolPrimary(SwordSchool.Lantern),
            4 => new Color(0.98f, 0.78f, 0.34f, 1f),
            _ => new Color(0.76f, 0.84f, 0.64f, 1f)
        };
        Color core = k switch
        {
            0 => SwordManual.SchoolCore(SwordSchool.ReturnEdge),
            1 => SwordManual.SchoolCore(SwordSchool.Thunder),
            2 => SwordManual.SchoolCore(SwordSchool.Lantern),
            4 => new Color(1f, 0.95f, 0.78f, 1f),
            _ => new Color(0.96f, 0.94f, 0.86f, 1f)
        };

        for (int py = 0; py < sz; py++)
        for (int px = 0; px < sz; px++)
        {
            Vector2 p = new(px - c, py - c);
            float r = p.Length();
            // Subtle ink-ring medallion backing
            if (r < 18.5f)
            {
                float fillA = Mathf.SmoothStep(18.5f, 16.5f, r) * 0.42f;
                Plot(rgba, sz, px, py, new Color(0.05f, 0.05f, 0.06f, 1f), fillA);
                float ringD = Mathf.Abs(r - 17.2f);
                if (ringD < 1.35f) Plot(rgba, sz, px, py, primary, (1.35f - ringD) * 0.62f);
            }

            if (k == 0) // ReturnEdge: sleek diagonal sword + crescent echo arc
            {
                float blade = Seg(p, new(-9.5f, 9.5f), new(10.5f, -10.5f));
                float guard = Seg(p, new(-8.5f, 2.5f), new(-2.5f, 8.5f));
                float arcDist = Mathf.Abs(p.DistanceTo(new Vector2(-2f, -2f)) - 11.5f);
                bool inArc = p.X + p.Y < 4f && p.X - p.Y < 10f;
                if (blade < 2.2f) Plot(rgba, sz, px, py, core, Mathf.Clamp((2.2f - blade) * 0.95f, 0f, 1f));
                if (guard < 1.8f) Plot(rgba, sz, px, py, BrassBright, Mathf.Clamp(1.8f - guard, 0f, 1f));
                if (inArc && arcDist < 1.9f) Plot(rgba, sz, px, py, primary, Mathf.Clamp((1.9f - arcDist) * 0.85f, 0f, 1f));
            }
            else if (k == 1) // Thunder: jagged lightning bolt + talisman spark
            {
                float s1 = Seg(p, new(3.5f, -12.5f), new(-5.0f, 0.5f));
                float s2 = Seg(p, new(-5.0f, 0.5f), new(4.5f, 0.5f));
                float s3 = Seg(p, new(4.5f, 0.5f), new(-3.5f, 12.5f));
                float d = Mathf.Min(s1, Mathf.Min(s2, s3));
                if (d < 3.4f) Plot(rgba, sz, px, py, primary, Mathf.Clamp((3.4f - d) * 0.52f, 0f, 1f));
                if (d < 1.75f) Plot(rgba, sz, px, py, core, Mathf.Clamp((1.75f - d) * 0.95f, 0f, 1f));
            }
            else if (k == 2) // Lantern: 3-petal lotus flame over shallow dish
            {
                float dish = Seg(p, new(-8.5f, 9.5f), new(8.5f, 9.5f));
                float mid = Seg(p, new(0f, 7.5f), new(0f, -11.0f));
                float left = Seg(p, new(-2.5f, 6.5f), new(-8.5f, -3.5f));
                float right = Seg(p, new(2.5f, 6.5f), new(8.5f, -3.5f));
                float petalW = Mathf.Min(mid, Mathf.Min(left, right) + 0.4f);
                if (dish < 1.9f) Plot(rgba, sz, px, py, BrassBright, Mathf.Clamp(1.9f - dish, 0f, 1f));
                if (petalW < 3.8f) Plot(rgba, sz, px, py, primary, Mathf.Clamp((3.8f - petalW) * 0.52f, 0f, 1f));
                if (mid < 1.9f) Plot(rgba, sz, px, py, core, Mathf.Clamp((1.9f - mid) * 0.95f, 0f, 1f));
            }
            else if (k == 4) // Rare/Evolution: 4-point radiant star + inner diamond
            {
                float man = Mathf.Abs(p.X) + Mathf.Abs(p.Y);
                float cross = Mathf.Min(Seg(p, new(0, -12.5f), new(0, 12.5f)), Seg(p, new(-12.5f, 0), new(12.5f, 0)));
                if (man < 7.5f) Plot(rgba, sz, px, py, primary, Mathf.Clamp((7.5f - man) * 0.25f, 0f, 1f));
                if (cross < 2.2f) Plot(rgba, sz, px, py, core, Mathf.Clamp((2.2f - cross) * 0.85f, 0f, 1f));
            }
            else // Attribute/Jade: faceted jade rhomboid
            {
                float man = Mathf.Abs(p.X) * 1.15f + Mathf.Abs(p.Y) * 0.85f;
                if (man < 10.5f) Plot(rgba, sz, px, py, primary, Mathf.Clamp((10.5f - man) * 0.32f, 0f, 1f));
                if (Mathf.Abs(man - 9.8f) < 1.4f) Plot(rgba, sz, px, py, core, Mathf.Clamp(1.4f - Mathf.Abs(man - 9.8f), 0f, 1f));
            }
        }
        using var img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, rgba);
        _emblems[k] = ImageTexture.CreateFromImage(img);
        return _emblems[k]!;
    }

    internal static Control CreateDivider(Color? tint = null) => new InkBrushDivider(tint ?? BrassMid);

    internal static InkFrameOrnament AttachOrnament(Control host, Color accent, bool showPaper = true, float cornerSize = 11f, float inset = 5f)
    {
        var orn = new InkFrameOrnament
        {
            Accent = accent,
            ShowPaper = showPaper,
            CornerSize = cornerSize,
            Inset = inset,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ShowBehindParent = false
        };
        host.AddChild(orn);
        orn.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return orn;
    }

    internal static Label StyleTitle(Label l, int size, Color? color = null)
    {
        l.AddThemeFontOverride("font", TitleFont());
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? TitleGold);
        l.AddThemeColorOverride("font_outline_color", new Color(0.03f, 0.025f, 0.02f, 0.92f));
        l.AddThemeConstantOverride("outline_size", 3);
        return l;
    }
}

// Draws crisp vector Chinese corner frets, inner antique-gold hairline, and subtle xuan-paper wash.
internal sealed partial class InkFrameOrnament : Control
{
    public Color Accent { get; set; } = InkUiTheme.BrassMid;
    public bool ShowPaper { get; set; } = true;
    public float CornerSize { get; set; } = 11f;
    public float Inset { get; set; } = 5f;

    public override void _Draw()
    {
        Vector2 s = Size;
        if (s.X < 24f || s.Y < 24f) return;

        if (ShowPaper)
            DrawTextureRect(InkUiTheme.PaperWashTexture(), new Rect2(Vector2.Zero, s), false, new Color(1f, 0.98f, 0.94f, 0.42f));

        float m = Inset;
        var inner = new Rect2(m, m, s.X - m * 2f, s.Y - m * 2f);
        DrawRect(inner, new Color(Accent.R, Accent.G, Accent.B, Accent.A * 0.34f), false, 1f);

        float L = Mathf.Min(CornerSize, Mathf.Min(inner.Size.X, inner.Size.Y) * 0.25f);
        float k = 3.5f;
        var col = new Color(Accent.R, Accent.G, Accent.B, Accent.A * 0.88f);
        // 4 antique L-brackets with small inner return ticks
        Vector2 tl = inner.Position;
        Vector2 tr = new(inner.End.X, inner.Position.Y);
        Vector2 bl = new(inner.Position.X, inner.End.Y);
        Vector2 br = inner.End;

        DrawLine(tl, tl + new Vector2(L, 0), col, 1.6f);
        DrawLine(tl, tl + new Vector2(0, L), col, 1.6f);
        DrawLine(tl + new Vector2(k, k), tl + new Vector2(k + L * 0.45f, k), new Color(col.R, col.G, col.B, col.A * 0.55f), 1f);

        DrawLine(tr, tr + new Vector2(-L, 0), col, 1.6f);
        DrawLine(tr, tr + new Vector2(0, L), col, 1.6f);
        DrawLine(tr + new Vector2(-k, k), tr + new Vector2(-k - L * 0.45f, k), new Color(col.R, col.G, col.B, col.A * 0.55f), 1f);

        DrawLine(bl, bl + new Vector2(L, 0), col, 1.6f);
        DrawLine(bl, bl + new Vector2(0, -L), col, 1.6f);

        DrawLine(br, br + new Vector2(-L, 0), col, 1.6f);
        DrawLine(br, br + new Vector2(0, -L), col, 1.6f);
    }
}

// Tapered ink-brush horizontal divider with a small centered antique-gold diamond.
internal sealed partial class InkBrushDivider : Control
{
    private readonly Color _color;
    public InkBrushDivider(Color color)
    {
        _color = color;
        CustomMinimumSize = new Vector2(0, 10);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        float w = Size.X;
        float y = Size.Y * 0.5f;
        if (w < 20f) return;
        float cx = w * 0.5f;
        DrawLine(new Vector2(8f, y), new Vector2(cx - 10f, y), new Color(_color.R, _color.G, _color.B, 0.25f), 1f);
        DrawLine(new Vector2(cx * 0.35f, y), new Vector2(cx - 10f, y), new Color(_color.R, _color.G, _color.B, 0.58f), 1.4f);
        DrawLine(new Vector2(cx + 10f, y), new Vector2(w - 8f, y), new Color(_color.R, _color.G, _color.B, 0.25f), 1f);
        DrawLine(new Vector2(cx + 10f, y), new Vector2(w - cx * 0.35f, y), new Color(_color.R, _color.G, _color.B, 0.58f), 1.4f);
        Vector2[] dia = { new(cx, y - 3.5f), new(cx + 4.5f, y), new(cx, y + 3.5f), new(cx - 4.5f, y) };
        DrawColoredPolygon(dia, new Color(_color.R, _color.G, _color.B, 0.85f));
    }
}
