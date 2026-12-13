using Godot;

[GlobalClass]
public partial class Impact : Resource
{
    [Export] public float Windup { get; set; } = .09f;
    [Export] public float Recovery { get; set; } = .32f;
    [Export] public float Damage { get; set; } = 38;
    [Export] public float Radius { get; set; } = 3.6f;
    [Export] public float Knockback { get; set; } = 3.5f;
    [Export] public float HitStop { get; set; } = .025f;
    [Export] public float Shake { get; set; } = .06f;
}
