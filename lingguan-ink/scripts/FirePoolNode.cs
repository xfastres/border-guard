using System;
using Godot;

namespace LingguanInk.NodeGame;

public partial class FirePoolNode : Node2D
{
    public bool Active { get; private set; }
    public float Radius;
    public float Life;
    public float MaxLife;
    public float TickTimer;
    public float Power;
    public bool PullsEnemies;

    private Sprite2D _lotus = null!;
    private CpuParticles2D _embers = null!;

    public override void _Ready()
    {
        _lotus = GetNode<Sprite2D>("LotusSprite");
        _embers = GetNode<CpuParticles2D>("EmberParticles");
        Deactivate();
    }

    public void Spawn(Vector2 pos, float radius, float life, float power, bool pulls = false)
    {
        Active = true;
        Visible = true;
        GlobalPosition = pos;
        Radius = radius;
        Life = MaxLife = life;
        Power = power;
        PullsEnemies = pulls;
        TickTimer = 0.08f;
        _lotus.Scale = Vector2.One * (radius / 108f);
        _lotus.Modulate = pulls ? new Color(1f, .88f, .42f, .95f) : new Color(1f, .62f, .28f, .88f);
        _embers.EmissionSphereRadius = radius * 0.72f;
        _embers.Emitting = true;
    }

    public void Deactivate()
    {
        Active = false;
        Visible = false;
        if (_embers != null) _embers.Emitting = false;
    }

    public bool StepPool(float dt, out bool tickDamage)
    {
        tickDamage = false;
        if (!Active) return false;
        Life -= dt;
        if (Life <= 0f) { Deactivate(); return false; }
        _lotus.Rotation += dt * (PullsEnemies ? 2.4f : 0.7f);
        float alpha = Mathf.Clamp(Life / MathF.Max(.01f, MaxLife) * 1.6f, 0f, 1f);
        _lotus.Modulate = new Color(_lotus.Modulate.R, _lotus.Modulate.G, _lotus.Modulate.B, alpha * .90f);
        TickTimer -= dt;
        if (TickTimer <= 0f)
        {
            TickTimer = 0.28f;
            tickDamage = true;
        }
        return true;
    }
}
