using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk.NodeGame;

/// <summary>One painted impact: a burst, swirl or flame lotus. Drawn on the ground layer so it never hides an enemy.</summary>
public partial class InkVfxNode : Node2D
{
    private enum Stroke { Burst, Vortex, Lotus, Stain }
    private readonly record struct Look(Stroke Stroke, Color Tint, float Dur = 0.30f, float Spin = 0f, float Opacity = 0.68f);

    private static readonly Dictionary<string, Look> Looks = new()
    {
        ["fx_cleave_slam"] = new(Stroke.Burst, new(.95f, .78f, .42f)),
        ["fx_detonate"] = new(Stroke.Burst, new(.98f, .60f, .28f), 0.34f),
        ["fx_execute"] = new(Stroke.Burst, new(.90f, .28f, .24f)),
        ["fx_finisher"] = new(Stroke.Burst, new(.94f, .86f, .62f), 0.26f),
        ["fx_fire_burst"] = new(Stroke.Lotus, new(1f, .62f, .30f), 0.36f, 0.8f, 0.85f),
        ["fx_frost_burst"] = new(Stroke.Burst, new(.50f, .82f, .96f)),
        ["fx_graze"] = new(Stroke.Vortex, new(.60f, .94f, .88f), 0.28f, 5f),
        ["fx_steam_lotus"] = new(Stroke.Lotus, new(.96f, .86f, .80f), 0.42f, 1.2f, 0.85f),
        ["fx_sword_bloom"] = new(Stroke.Vortex, new(.56f, .88f, .84f), 0.28f, 4f, 0.5f),
        ["fx_thunder_pillar"] = new(Stroke.Burst, new(.74f, .58f, .98f), 0.24f),
        ["fx_vortex"] = new(Stroke.Vortex, new(.58f, .88f, .86f), 0.55f, -7f),
        ["fx_stain"] = new(Stroke.Stain, new(.05f, .07f, .09f), 5.0f, 0f, 0.46f),
        ["fx_ink"] = new(Stroke.Stain, new(.04f, .05f, .07f), 0.5f, 0f, 0.85f),
    };

    public bool Active { get; private set; }
    private Sprite2D _sprite = null!;
    private ShaderMaterial _brush = null!;
    private Texture2D _burst = null!, _vortex = null!, _lotus = null!, _stain = null!;
    private Look _look;
    private float _age, _scale;

    public override void _Ready()
    {
        _sprite = GetNode<Sprite2D>("Sprite");
        _brush = (ShaderMaterial)_sprite.Material.Duplicate();
        _burst = GD.Load<Texture2D>("res://assets/vfx/brush_burst.png");
        _vortex = GD.Load<Texture2D>("res://assets/vfx/brush_vortex.png");
        _lotus = GD.Load<Texture2D>("res://assets/vfx/fire_lotus.png");
        _stain = GD.Load<Texture2D>("res://assets/vfx/ink_stain.png");
        Deactivate();
    }

    public void Play(string name, Vector2 pos, float radius, float angle = 0f)
    {
        _look = Looks[name];
        bool lotus = _look.Stroke == Stroke.Lotus;
        Active = true;
        Visible = true;
        GlobalPosition = pos;
        Rotation = angle + pos.X * 0.011f;
        _age = 0f;
        _sprite.Texture = _look.Stroke switch { Stroke.Lotus => _lotus, Stroke.Vortex => _vortex, Stroke.Stain => _stain, _ => _burst };
        _sprite.Material = lotus ? null : _brush;
        _scale = MathF.Max(34f, radius) / (_look.Stroke switch { Stroke.Lotus => 164f, Stroke.Stain => 100f, _ => 232f });
        _brush.SetShaderParameter("tint", _look.Tint);
        _brush.SetShaderParameter("core", _look.Stroke == Stroke.Stain ? 0f : 0.7f);
        ApplyAge();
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
        if (_age >= _look.Dur) { Deactivate(); return; }
        Rotation += _look.Spin * dt;
        ApplyAge();
    }

    private void ApplyAge()
    {
        float t = _age / _look.Dur;
        Scale = Vector2.One * (_scale * Mathf.Lerp(0.55f, 1f, Mathf.Ease(MathF.Min(1f, _age / 0.3f), 0.3f)));
        float a = _look.Opacity * (1f - t * t);
        _brush.SetShaderParameter("opacity", a);
        _sprite.Modulate = _look.Stroke == Stroke.Lotus ? new Color(1f, 1f, 1f, a) : Colors.White;
    }
}