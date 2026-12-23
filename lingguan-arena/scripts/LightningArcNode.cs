using System;
using Godot;

namespace LingguanInk.NodeGame;

public partial class LightningArcNode : Node2D
{
    public bool Active { get; private set; }
    private Line2D _outer = null!;
    private Line2D _core = null!;
    private float _age, _dur, _restrikeCd;
    private Vector2 _from, _to;
    private Color _col;
    private int _seed;

    public override void _Ready()
    {
        _outer = GetNode<Line2D>("OuterBolt");
        _core = GetNode<Line2D>("CoreBolt");
        Deactivate();
    }

    public void Strike(Vector2 from, Vector2 to, float width, float dur, Color col, Random rng)
    {
        Active = true;
        Visible = true;
        _from = from;
        _to = to;
        _dur = MathF.Max(.06f, dur);
        _age = 0f;
        _restrikeCd = 0.045f;
        _col = col;
        _seed = rng.Next(1, 99999);

        _outer.Width = width * 2.1f;
        _core.Width = width * 0.72f;
        RebuildBolt();
    }

    private void RebuildBolt()
    {
        var rng = new Random(_seed++);
        const int segs = 7;
        var pts = new Vector2[segs + 1];
        Vector2 diff = _to - _from;
        Vector2 perp = diff.LengthSquared() > 1f ? diff.Normalized().Orthogonal() : Vector2.Up;
        for (int i = 0; i <= segs; i++)
        {
            float t = i / (float)segs;
            float jag = (i == 0 || i == segs) ? 0f : ((float)rng.NextDouble() - .5f) * 30f;
            pts[i] = _from.Lerp(_to, t) + perp * jag;
        }
        _outer.Points = pts;
        _core.Points = pts;
    }

    public void Deactivate()
    {
        Active = false;
        Visible = false;
    }

    public void StepVfx(float dt)
    {
        if (!Active) return;
        _age += dt;
        if (_age >= _dur) { Deactivate(); return; }
        // Pixelfx chain-lightning signature: re-jag bolt every ~2 frames so arcs crackle alive!
        _restrikeCd -= dt;
        if (_restrikeCd <= 0f)
        {
            _restrikeCd = 0.042f;
            RebuildBolt();
        }
        float a = 1f - (_age / _dur);
        _outer.DefaultColor = new Color(_col.R, _col.G, _col.B, a * 0.85f);
        _core.DefaultColor = new Color(1f, 0.97f, 0.90f, a);
    }
}
