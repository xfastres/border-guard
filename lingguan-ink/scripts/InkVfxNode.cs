using System;
using Godot;

namespace LingguanInk.NodeGame;

public partial class InkVfxNode : Node2D
{
    public bool Active { get; private set; }
    private AnimatedSprite2D _anim = null!;
    private float _age, _dur;

    public override void _Ready()
    {
        _anim = GetNode<AnimatedSprite2D>("Anim");
        Deactivate();
    }

    public void Play(string animName, Vector2 pos, float radius, float angle = 0f, float speedScale = 1f, Color? tint = null)
    {
        Active = true;
        Visible = true;
        GlobalPosition = pos;
        Rotation = angle;
        float sc = MathF.Max(0.45f, radius / 86f);
        Scale = Vector2.One * sc;
        _anim.Modulate = tint ?? Colors.White;
        _anim.SpeedScale = speedScale;
        _anim.Play(animName);
        _anim.Frame = 0;
        _anim.FrameProgress = 0f;
        _age = 0f;
        _dur = 0.38f / MathF.Max(0.4f, speedScale);
        ResetPhysicsInterpolation();
    }

    public void Deactivate()
    {
        Active = false;
        Visible = false;
        _anim?.Stop();
    }

    public void StepVfx(float dt)
    {
        if (!Active) return;
        _age += dt;
        if (_age >= _dur) Deactivate();
    }
}
