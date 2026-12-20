using System;
using Godot;

namespace LingguanInk.NodeGame;

public partial class ShockRingNode : Node2D
{
    public bool Active { get; private set; }
    private Sprite2D _sprite = null!;
    private float _age, _dur, _startScale, _endScale;
    private Color _col;

    public override void _Ready()
    {
        _sprite = GetNode<Sprite2D>("RingSprite");
        Deactivate();
    }

    public void Play(Vector2 pos, float startR, float endR, float dur, Color col)
    {
        Active = true;
        Visible = true;
        GlobalPosition = pos;
        _age = 0f;
        _dur = MathF.Max(.05f, dur);
        _startScale = startR / 110f;
        _endScale = endR / 110f;
        _col = col;
        Scale = Vector2.One * _startScale;
        _sprite.Modulate = col;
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
        float t = _age / _dur;
        Scale = Vector2.One * Mathf.Lerp(_startScale, _endScale, Mathf.Ease(t, .35f));
        _sprite.Modulate = new Color(_col.R, _col.G, _col.B, 1f - t);
    }
}
