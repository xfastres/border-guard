using Godot;

public partial class Brazier : OmniLight3D
{
    [Export(PropertyHint.Range, "0,0.5")] public float Flicker { get; set; } = .13f;
    float energy, phase;
    public override void _Ready()
    {
        energy = LightEnergy;
        phase = (float)((ShaderMaterial)GetNode<MeshInstance3D>("../Glow").MaterialOverride)
            .GetShaderParameter("phase");
    }

    public override void _Process(double delta)
    {
        float t = Time.GetTicksMsec() * .001f + phase;
        LightEnergy = energy * (1 + Flicker * (Mathf.Sin(t * 10) + .45f * Mathf.Sin(t * 17)));
    }
}
