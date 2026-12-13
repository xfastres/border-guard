using Godot;
public partial class Game
{
    float initialFov;
    void FitCamera()
    {
        var size = GetViewport().GetVisibleRect().Size;
        if (size.Y < 1 || size.X < 1) return;
        // Keep the same visible width on narrower monitors and expose more scenery on wide ones.
        float aspect = size.X / size.Y;
        float adjust = Mathf.Max(1, 16f / 9 / aspect);
        camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(initialFov * .5f)) * adjust));
        camera.GetNode<Sprite3D>("FarRidge").PixelSize = .0455f * Mathf.Max(adjust, aspect * .56f);
    }
}
