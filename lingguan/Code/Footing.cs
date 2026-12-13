using Godot;

// Project each sole onto the paving through the active camera. A lean, hit or flip
// changes screen-space foot positions without moving the combat collision root.
public partial class Footing : Node3D
{
    [Export] public Sprite3D Figure { get; set; } = null!;
    [Export] public Sprite3D Mirror { get; set; } = null!;
    [Export] public MeshInstance3D Contact { get; set; } = null!;
    Texture2D? atlas;
    ShaderMaterial wash = null!;
    MeshInstance3D? left, right;
    public override void _Ready()
    {
        left = GetNodeOrNull<MeshInstance3D>("Heel0");
        right = GetNodeOrNull<MeshInstance3D>("Heel1");
        wash = (ShaderMaterial)Figure.MaterialOverride;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        if (atlas != Figure.Texture)
        {
            atlas = Figure.Texture;
            Mirror.Texture = atlas;
            wash.SetShaderParameter("atlas", atlas);
            ((ShaderMaterial)Mirror.MaterialOverride).SetShaderParameter("atlas", atlas);
        }
        var tint = Figure.Modulate;
        tint.A *= 1 - Figure.Transparency;
        wash.SetShaderParameter("tint", tint);
        wash.RenderPriority = Figure.RenderPriority;
        Mirror.RegionRect = Figure.RegionRect;
        Mirror.PixelSize = Figure.PixelSize;
        Mirror.Offset = Figure.Offset;
        Mirror.FlipH = Figure.FlipH;
        Mirror.Scale = Figure.Scale;
        Mirror.Position = new Vector3(Figure.Position.X, 0, Figure.Position.Z);
        Contact.Position = Mirror.Position + new Vector3(.035f, .022f, .045f);
        Contact.Transparency = Figure.Transparency;
        Mirror.Visible = Figure.Transparency < .55f;
        if (left == null || right == null)
        {
            wash.SetShaderParameter("gust", Figure.RegionRect.Position.X == 512 && Figure.RegionRect.Position.Y > 0 ? 1f : 0f);
            return;
        }
        var region = Figure.RegionRect;
        // Offsets along the atlas, relative to the start of the active pose.
        var (a, b) = (int)region.Position.X switch
        {
            5 => (new Vector2(185,563), new Vector2(417,553)),
            606 => (new Vector2(127,524), new Vector2(127,524)),
            488 => (new Vector2(90,519), new Vector2(504,471)),
            690 => (new Vector2(163,486), new Vector2(494,465)),
            620 => (default(Vector2), default(Vector2)),
            0 when region.Position.Y < 100 => (new Vector2(84,559), new Vector2(514,576)),
            0 when region.Position.Y > 700 => (new Vector2(120,432), new Vector2(555,421)),
            _ => (new Vector2(86,582), new Vector2(435,571))
        };
        var camera = GetViewport().GetCamera3D();
        if (camera == null) return;
        Place(left, a, camera);
        Place(right, b == a ? Vector2.Zero : b, camera);
    }

    void Place(MeshInstance3D mesh, Vector2 uv, Camera3D camera)
    {
        mesh.Visible = uv != Vector2.Zero;
        if (!mesh.Visible) return;
        var local = uv - Figure.RegionRect.Size * .5f;
        local.Y *= -1;
        local += Figure.Offset;
        if (Figure.FlipH) local.X = -local.X;
        Vector3 foot = Figure.ToGlobal(new Vector3(local.X, local.Y, 0) * Figure.PixelSize);
        var origin = camera.GlobalPosition;
        Vector3 ray = foot - origin;
        mesh.GlobalPosition = origin + ray * ((.03f - origin.Y) / ray.Y);
        mesh.Scale = Vector3.One * (Figure.PixelSize * 203);
        mesh.Transparency = Figure.Transparency;
    }
}
