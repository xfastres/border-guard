using System;
using Godot;

namespace LingguanInk.NodeGame;

public partial class SlashArcNode : Node2D
{
    // World radius of the crescent's outer edge at scale 1 (256px texture).
    private const float TextureRadius = 118f;

    public bool Active { get; private set; }
    private ShaderMaterial _mat = null!;
    private float _age, _dur, _scale, _aspectX = 1f, _spinRate;
    private Vector2 _moveVel;

    public override void _Ready()
    {
        var sprite = GetNode<Sprite2D>("ArcSprite");
        _mat = (ShaderMaterial)sprite.Material.Duplicate();
        sprite.Material = _mat;
        Deactivate();
    }

    public void Play(Vector2 pos, float angle, float radius, float dur, Color col, int flipSign, Vector2 moveVel = default, float aspectX = 1f, float spinRate = 0f)
    {
        Active = true;
        Visible = true;
        GlobalPosition = pos;
        Rotation = angle;
        _dur = MathF.Max(.05f, dur);
        _age = 0f;
        _moveVel = moveVel;
        _aspectX = aspectX;
        _spinRate = spinRate * flipSign * 0.35f;
        _scale = radius / TextureRadius;
        Scale = new Vector2(_scale * _aspectX, _scale);
        _mat.SetShaderParameter("tint", col);
        // Travelling waves are already "drawn"; only the swing itself is painted along its arc.
        _mat.SetShaderParameter("sweep", moveVel.LengthSquared() > 1f ? 0f : flipSign);
        _mat.SetShaderParameter("progress", 0f);
        _mat.SetShaderParameter("opacity", 0.75f);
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
        GlobalPosition += _moveVel * dt;
        Rotation += _spinRate * dt;
        float sc = _scale * (1f + t * 0.08f);
        Scale = new Vector2(sc * _aspectX, sc);
        _mat.SetShaderParameter("progress", t);
        _mat.SetShaderParameter("opacity", 0.75f * (1f - t * t * t));
    }
}