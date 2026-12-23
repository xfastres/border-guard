using System;
using Godot;

namespace LingguanInk.NodeGame;

public partial class EnemyBulletNode : Node2D
{
    public bool Active { get; private set; }
    public int ThreatId { get; private set; }
    public float HitRadius { get; private set; } = 12f;
    public float GrazeRadius => HitRadius + 26f;
    public float Damage { get; private set; } = 12f;
    public bool CancelableBySlash { get; private set; } = true;

    private Sprite2D _orb = null!;
    private Vector2 _vel;
    private float _life, _age;

    public override void _Ready()
    {
        _orb = GetNode<Sprite2D>("Orb");
        Deactivate();
    }

    public void Fire(int threatId, Vector2 pos, Vector2 vel, float dmg, float life, Color tint, float radius = 12f)
    {
        Active = true;
        Visible = true;
        ThreatId = threatId;
        GlobalPosition = pos;
        _vel = vel;
        Damage = dmg;
        _life = life;
        _age = 0f;
        HitRadius = radius;
        CancelableBySlash = true;
        _orb.Modulate = tint;
        Rotation = vel.Angle();
        Scale = Vector2.One * (radius / 12f);
        ResetPhysicsInterpolation();
    }

    public Vector2 Velocity => _vel;

    public void Deactivate()
    {
        Active = false;
        Visible = false;
        GlobalPosition = new Vector2(-99999f, -99999f);
    }

    public bool StepBullet(float dt)
    {
        if (!Active) return false;
        _age += dt;
        if (_age >= _life) { Deactivate(); return false; }
        GlobalPosition += _vel * dt;
        float pulse = 1f + MathF.Sin(_age * 16f) * 0.05f;
        Scale = Vector2.One * ((HitRadius / 12f) * pulse);
        return true;
    }
}
