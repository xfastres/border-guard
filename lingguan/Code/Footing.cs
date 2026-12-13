using Godot;

// Follow the active atlas frame, keeping the reflection on the XZ plane even during hit recoil.
public partial class Footing : Node3D
{
    [Export] public Sprite3D Figure { get; set; } = null!;
    [Export] public Sprite3D Mirror { get; set; } = null!;
    [Export] public MeshInstance3D Contact { get; set; } = null!;
    [Export(PropertyHint.Range, "0,1")] public float FireBounce { get; set; } = .35f;

    ShaderMaterial water = null!;
    OmniLight3D[] lights = [];
    Texture2D? atlas;
    Color baseTint = Colors.White;
    Color lastTint;

    public override void _Ready()
    {
        lights = GetTree().GetNodesInGroup("beacon").OfType<OmniLight3D>().ToArray();
        water = (ShaderMaterial)Mirror.MaterialOverride;
    }

    public override void _Process(double delta)
    {
        if (atlas != Figure.Texture)
        {
            atlas = Figure.Texture;
            Mirror.Texture = atlas;
            water.SetShaderParameter("atlas", atlas);
        }
        Mirror.RegionRect = Figure.RegionRect;
        Mirror.PixelSize = Figure.PixelSize;
        Mirror.Offset = Figure.Offset;
        Mirror.FlipH = Figure.FlipH;
        Mirror.Scale = Figure.Scale;
        Mirror.Position = new Vector3(Figure.Position.X, 0, Figure.Position.Z);
        Contact.Position = Mirror.Position + Vector3.Up * .026f;
        Contact.Transparency = Figure.Transparency;
        Mirror.Visible = Figure.Transparency < .1f;
        // Combat can override the modulate between frames. Don't compound the lighting tint.
        if (Figure.Modulate != lastTint) baseTint = Figure.Modulate;
        var p = GlobalPosition;
        float fire = 0;
        foreach (var light in lights)
        {
            if (!IsInstanceValid(light) || !light.IsVisibleInTree()) continue;
            var to = p - light.GlobalPosition;
            float distance = new Vector2(to.X, to.Z).Length();
            fire = Math.Max(fire, FireBounce * (1 - Mathf.SmoothStep(0f, 4.4f, distance))
                * Math.Min(1.2f, light.LightEnergy / 3.5f));
        }
        lastTint = baseTint * new Color(1 + fire, 1 + fire * .19f, 1.04f - fire * .57f);
        Figure.Modulate = lastTint;
    }
}
