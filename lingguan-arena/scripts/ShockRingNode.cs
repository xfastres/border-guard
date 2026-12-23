using System;
using Godot;

namespace LingguanInk.NodeGame;

public partial class ShockRingNode : Node2D
{
    private const float TextureRadius = 110f;

    public bool Active { get; private set; }
    private ShaderMaterial _mat = null!;
    private float _age, _dur, _startScale, _endScale;

    public override void _Ready()
    {
        var sprite = GetNode<Sprite2D>("RingSprite");
        _mat = (ShaderMaterial)sprite.Material.Duplicate();
        sprite.Material = _mat;
        Deactivate();
    }

    public void Play(Vector2 pos, float startR, float endR, float dur, Color col)
    {
        Active = true;
        Visible = true;
        GlobalPosition = pos;
        Rotation = pos.X * 0.013f + pos.Y * 0.007f;
        _age = 0f;
        _dur = MathF.Max(.05f, dur);
        _startScale = startR / TextureRadius;
        _endScale = endR / TextureRadius;
        Scale = Vector2.One * _startScale;
        _mat.SetShaderParameter("tint", col);
        _mat.SetShaderParameter("opacity", 0.6f);
        ResetPhysicsInterpolation();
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
        _mat.SetShaderParameter("opacity", 0.6f * (1f - t) * (1f - t * 0.4f));
    }
}