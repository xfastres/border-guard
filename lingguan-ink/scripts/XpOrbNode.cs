using Godot;

namespace LingguanInk.NodeGame;

public partial class XpOrbNode : Node2D
{
    public bool Active { get; private set; }
    public float Value;
    public bool IsHeal;
    public bool Magnetized;
    public Vector2 Vel;
    public float Age;

    private Sprite2D _sprite = null!;

    public override void _Ready()
    {
        _sprite = GetNode<Sprite2D>("OrbSprite");
        Deactivate();
    }

    public void Spawn(Vector2 pos, Vector2 vel, float val, bool big, bool heal)
    {
        Active = true;
        Visible = true;
        GlobalPosition = pos;
        Vel = vel;
        Value = val;
        IsHeal = heal;
        Magnetized = false;
        Age = 0f;
        float sc = heal ? 0.44f : big ? 0.46f : 0.30f;
        Scale = Vector2.One * sc;
        _sprite.Modulate = heal ? new Color(.45f, 1f, .58f) : big ? new Color(1f, .86f, .38f) : new Color(.44f, .96f, .88f);
    }

    public void Deactivate()
    {
        Active = false;
        Visible = false;
    }
}
