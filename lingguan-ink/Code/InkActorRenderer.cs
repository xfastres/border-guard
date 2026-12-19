using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

public partial class InkActorRenderer : Node2D
{
    private IActorArt _art = null!;
    private CombatWorld? _world;
    private readonly List<EnemyState> _sortedEnemies = new(256);
    private static readonly Comparison<EnemyState> ByDepth = (a, b) => a.Pos.Y.CompareTo(b.Pos.Y);
    private readonly Rect2[] _numberBounds = new Rect2[12];
    private Font _calloutFont = null!;
    private ImageTexture? _dotTex;

    public void Bind(CombatWorld world) => _world = world;

    public override void _Ready()
    {
        _art = new InkActorArt(this);
        var sf = new SystemFont();
        sf.FontNames = new[] { "KaiTi", "STKaiti", "FangSong", "Microsoft YaHei UI", "SimHei", "Noto Serif CJK SC" };
        sf.FontWeight = 700;
        _calloutFont = sf;
        _dotTex = BakeDotTexture(16);
    }

    private static ImageTexture BakeDotTexture(int sz)
    {
        var rgba = new byte[sz * sz * 4];
        float half = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        for (int x = 0; x < sz; x++)
        {
            float dx = (x - half) / half;
            float dy = (y - half) / half;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = r >= 1f ? 0f : Mathf.SmoothStep(1f, 0.75f, r);
            int idx = (y * sz + x) * 4;
            rgba[idx] = 255;
            rgba[idx + 1] = 255;
            rgba[idx + 2] = 255;
            rgba[idx + 3] = (byte)Mathf.RoundToInt(a * 255f);
        }
        using var img = Image.CreateFromData(sz, sz, false, Image.Format.Rgba8, rgba);
        return ImageTexture.CreateFromImage(img);
    }

    public override void _Draw()
    {
        if (_world == null) return;

        Vector2 cam = _world.CameraPos;
        Vector2 halfView = GetViewportRect().Size * 0.5f + new Vector2(140f, 140f);
        float minX = cam.X - halfView.X, maxX = cam.X + halfView.X;
        float minY = cam.Y - halfView.Y, maxY = cam.Y + halfView.Y;

        // 2. Ink-dissolving corpses (Warm Snow BloodDissolve inspired!)
        for (int i = 0; i < _world.Corpses.Count; i++)
        {
            var c = _world.Corpses[i];
            if (c.Pos.X < minX || c.Pos.X > maxX || c.Pos.Y < minY || c.Pos.Y > maxY) continue;
            _art.DrawDissolvingCorpse(ActorPoses.Death(c, _world.LowVfx));
        }

        // 3. Dash afterimages
        for (int i = 0; i < _world.Afterimages.Count; i++)
        {
            var a = _world.Afterimages[i];
            if (a.Pos.X < minX || a.Pos.X > maxX || a.Pos.Y < minY || a.Pos.Y > maxY) continue;
            float alpha = (1f - a.Age / a.Duration) * 0.45f;
            _art.DrawGhostSilhouette(a.Pos, new Color(a.Tint.R, a.Tint.G, a.Tint.B, alpha), a.RibbonSnapshot);
        }

        // 4. Shadow echoes (ReturnEdge dash clones)
        for (int i = 0; i < _world.ShadowEchoes.Count; i++)
        {
            var sh = _world.ShadowEchoes[i];
            if (sh.Pos.X < minX || sh.Pos.X > maxX || sh.Pos.Y < minY || sh.Pos.Y > maxY) continue;
            float alpha = sh.Triggered ? (1f - (sh.Age - sh.TriggerTime) / Mathf.Max(0.05f, sh.Duration - sh.TriggerTime)) * 0.65f : 0.78f;
            _art.DrawGhostSilhouette(sh.Pos, new Color(0.58f, 0.98f, 0.95f, Mathf.Clamp(alpha, 0f, 0.85f)), null);
        }

        // 5. Depth-sorted actors (hero + visible enemies)
        _sortedEnemies.Clear();
        for (int i = 0; i < _world.Enemies.Count; i++)
        {
            var e = _world.Enemies[i];
            if (e.Dead) continue;
            if (e.Pos.X < minX || e.Pos.X > maxX || e.Pos.Y < minY || e.Pos.Y > maxY) continue;
            _sortedEnemies.Add(e);
        }
        _sortedEnemies.Sort(ByDepth);

        // Pass 5a: batch all enemy ground shadows in one contiguous textured draw pass.
        var shadowTex = _dotTex;
        var shadowCol = new Color(0.01f, 0.01f, 0.02f, 0.5f);
        if (shadowTex != null)
        {
            for (int i = 0; i < _sortedEnemies.Count; i++)
            {
                var e = _sortedEnemies[i];
                float shRx = e.Radius * 0.82f * 1.15f;
                float shRy = e.Radius * 0.82f * 0.46f;
                DrawTextureRect(shadowTex,
                    new Rect2(e.Pos.X - shRx, e.Pos.Y + 5f - shRy, shRx * 2f, shRy * 2f),
                    false, shadowCol);
            }
        }

        // Pass 5b: depth-sorted untextured bodies so Godot batches enemies together.
        bool heroDrawn = false;
        float heroY = _world.Hero.Pos.Y;

        for (int i = 0; i < _sortedEnemies.Count; i++)
        {
            var e = _sortedEnemies[i];
            if (!heroDrawn && e.Pos.Y > heroY)
            {
                DrawHero(_world);
                heroDrawn = true;
            }
            _art.DrawEnemy(ActorPoses.Enemy(e, _world.ElapsedTime));
        }
        if (!heroDrawn) DrawHero(_world);

        // 7. Non-additive ink splatter droplets (batched via dot texture)
        var dot = _dotTex;
        for (int i = 0; i < _world.Particles.Count; i++)
        {
            var p = _world.Particles[i];
            if (p.Additive) continue;
            if (p.Pos.X < minX || p.Pos.X > maxX || p.Pos.Y < minY || p.Pos.Y > maxY) continue;
            float life = 1f - p.Age / p.Duration;
            float r = p.Size * life;
            if (r <= 0.25f) continue;
            var col = new Color(p.Color.R, p.Color.G, p.Color.B, p.Color.A * life);
            if (dot != null) DrawTextureRect(dot, new Rect2(p.Pos.X - r, p.Pos.Y - r, r * 2f, r * 2f), false, col);
            else DrawCircle(p.Pos, r, col);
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

    private void DrawHero(CombatWorld world)
    {
        var hero = world.Hero;
        _art.DrawHero(ActorPoses.Hero(hero, world.Manual.Primary(ActionSlot.Light)),
            hero.Ponytail.Points, hero.RibbonA.Points, hero.RibbonB.Points);
    }
}
