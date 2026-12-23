using System;
using Godot;

namespace LingguanInk.NodeGame;

public partial class EnemySlashNode : Node2D
{
    private const float TextureRadius = 236f;

    public bool Active { get; private set; }
    public int ThreatId { get; private set; }
    public float Radius { get; private set; } = 88f;
    public float Damage { get; private set; } = 14f;
    public Vector2 Dir { get; private set; } = Vector2.Right;
    public bool HitDone { get; set; }

    private ShaderMaterial _mat = null!;
    private float _age, _dur;

    public bool IsHot => Active && _age <= _dur * 0.55f;

    public override void _Ready()
    {
        var arc = GetNode<Sprite2D>("Arc");
        _mat = (ShaderMaterial)arc.Material.Duplicate();
        arc.Material = _mat;
        Deactivate();
    }

    public void Play(int threatId, Vector2 pos, Vector2 dir, float radius, float dmg, float dur, Color col)
    {
        Active = true;
        Visible = true;
        ThreatId = threatId;
        GlobalPosition = pos;
        Dir = dir.LengthSquared() > .001f ? dir.Normalized() : Vector2.Right;
        Rotation = Dir.Angle();
        Radius = radius;
        Damage = dmg;
        _dur = MathF.Max(0.10f, dur);
        _age = 0f;
        HitDone = false;
        Scale = Vector2.One * (radius / TextureRadius);
        _mat.SetShaderParameter("tint", col);
        _mat.SetShaderParameter("sweep", 1f);
        _mat.SetShaderParameter("progress", 0f);
        _mat.SetShaderParameter("opacity", 1f);
        ResetPhysicsInterpolation();
    }

    public void Deactivate()
    {
        Active = false;
        Visible = false;
    }

    public void StepSlash(float dt)
    {
        if (!Active) return;
        _age += dt;
        if (_age >= _dur) { Deactivate(); return; }
        float t = _age / _dur;
        _mat.SetShaderParameter("progress", t);
        _mat.SetShaderParameter("opacity", 1f - t * t);
    }
}