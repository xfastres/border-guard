using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk.NodeGame;

public partial class FlyingSwordNode : Node2D
{
    public bool Active { get; private set; }
    public Vector2 Dir;
    public float Speed;
    public float DistLeft;
    public float Power;
    public bool Returning;
    public bool Recalled;
    public bool ThunderInfused;
    public bool FrostInfused;
    public bool FireInfused;
    /// <summary>Picked up fire by flying over a burning lotus; spent on the next hit.</summary>
    public bool Kindled;
    public Color Tint = Colors.White;
    public float Life;
    public readonly HashSet<int> HitIds = new();

    private Sprite2D _blade = null!;
    private Line2D _trail = null!;

    public override void _Ready()
    {
        _blade = GetNode<Sprite2D>("Blade");
        _trail = GetNode<Line2D>("Trail");
        Deactivate();
    }

    public void Launch(Vector2 start, Vector2 dir, float speed, float dist, float power, float scale, Color tint, bool recalled = false)
    {
        Active = true;
        Visible = true;
        GlobalPosition = start;
        Dir = dir.Normalized();
        Speed = speed;
        DistLeft = dist;
        Power = power;
        Returning = recalled;
        Recalled = recalled;
        Tint = tint;
        Life = 3.2f;
        ThunderInfused = FrostInfused = FireInfused = Kindled = false;
        HitIds.Clear();

        Rotation = Dir.Angle();
        Scale = Vector2.One * scale;
        _blade.Modulate = tint.Lerp(Colors.White, 0.35f);
        _trail.DefaultColor = new Color(tint.R, tint.G, tint.B, recalled ? .80f : .48f);
        _trail.SetPointPosition(0, new Vector2(recalled ? -78f : -46f, 0));
        ResetPhysicsInterpolation();
    }

    public void RecallNow()
    {
        if (!Active) return;
        Returning = true;
        Recalled = true;
        Speed = MathF.Max(Speed, 1360f);
        Power *= 1.55f;
        HitIds.Clear();
        _trail.DefaultColor = new Color(Tint.R, Tint.G, Tint.B, .86f);
        _trail.SetPointPosition(0, new Vector2(-84f, 0));
    }

    public void Kindle()
    {
        Kindled = true;
        _trail.DefaultColor = new Color(1f, .58f, .24f, .9f);
    }

    public void Deactivate()
    {
        Active = false;
        Visible = false;
        GlobalPosition = new Vector2(-99999f, -99999f);
    }

    public bool StepSword(float dt, Vector2 heroPos)
    {
        if (!Active) return false;
        Life -= dt;
        if (!Returning)
        {
            float step = MathF.Min(DistLeft, Speed * dt);
            GlobalPosition += Dir * step;
            DistLeft -= step;
            if (DistLeft <= 0f)
            {
                Returning = true;
                HitIds.Clear();
            }
        }
        else
        {
            Vector2 toHero = heroPos - GlobalPosition;
            float d = toHero.Length();
            if (d < 30f || Life <= 0f)
            {
                Deactivate();
                return false;
            }
            Dir = toHero / d;
            GlobalPosition += Dir * (MathF.Max(Speed * 1.15f, 1080f) * dt);
        }
        Rotation = Dir.Angle();
        return true;
    }
}
