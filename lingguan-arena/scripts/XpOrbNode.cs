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
        float sc = heal ? 0.44f : big ? 0.38f : 0.20f;
        Scale = Vector2.One * sc;
        _sprite.Modulate = heal ? new Color(.45f, 1f, .58f) : big ? new Color(1f, .86f, .38f) : new Color(.16f, .72f, .62f);
    }

    /// <summary>Full-pool fallback: combine XP instead of silently deleting the older drop.</summary>
    public void MergeXp(Vector2 pos, Vector2 vel, float extraValue, bool big)
    {
        if (!Active || IsHeal) { Spawn(pos, vel, extraValue, big, false); return; }
        Value += extraValue;
        if (big)
        {
            Scale = Vector2.One * 0.38f;
            _sprite.Modulate = new Color(1f, .86f, .38f);
        }
    }

    public void Deactivate()
    {
        Active = false;
        Visible = false;
    }
}
