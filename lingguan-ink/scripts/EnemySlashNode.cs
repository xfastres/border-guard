using System;
using Godot;

namespace LingguanInk.NodeGame;

public partial class EnemySlashNode : Node2D
{
    public bool Active { get; private set; }
    public int ThreatId { get; private set; }
    public float Radius { get; private set; } = 88f;
    public float Damage { get; private set; } = 14f;
    public Vector2 Dir { get; private set; } = Vector2.Right;
    public bool HitDone { get; set; }

    private Sprite2D _arc = null!;
    private float _age, _dur, _startScale;
    private Color _col;

    public bool IsHot => Active && _age <= _dur * 0.55f;

    public override void _Ready()
    {
        _arc = GetNode<Sprite2D>("Arc");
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
        _col = col;
        HitDone = false;
        _startScale = radius / 112f;
        Scale = Vector2.One * _startScale;
        _arc.Modulate = col;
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
        Scale = Vector2.One * (_startScale * (1f + t * 0.22f));
        _arc.Modulate = new Color(_col.R, _col.G, _col.B, 1f - t * t);
    }
}
