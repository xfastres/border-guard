using System;
using Godot;

namespace BorderGuard.Presentation;

/// <summary>Converts between the R3 battle plane and the existing screen-space camera.</summary>
public partial class FortressProjection : Node
{
    private const double Distance = 1050.0;
    private const double FocalLength = 1240.0;
    private static readonly Vector2 LookAt = new(480.0f, 300.0f);

    [Signal]
    public delegate void ProjectionConfiguredEventHandler();

    private Vector2 _lensCenter;
    private double _pitchSin;
    private double _pitchCos;

    public void Configure(Vector2 lensCenter, double pitchSin, double pitchCos)
    {
        _lensCenter = lensCenter;
        _pitchSin = pitchSin;
        _pitchCos = pitchCos;
        EmitSignal(SignalName.ProjectionConfigured);
    }

    public Vector2 Project(Vector2 world, double elevation)
    {
        Vector2 offset = world - LookAt;
        double depth = Distance - offset.Y * _pitchCos - elevation * _pitchSin;
        float scale = (float)(FocalLength / Math.Max(depth, Distance * 0.1));
        Vector2 cameraPlane = new(offset.X, (float)(offset.Y * _pitchSin - elevation * _pitchCos));
        return _lensCenter + cameraPlane * scale;
    }

    public Vector2 Unproject(Vector2 view)
    {
        Vector2 ray = (view - _lensCenter) / (float)FocalLength;
        double y = ray.Y * Distance / Math.Max(0.001, _pitchSin + ray.Y * _pitchCos);
        return LookAt + new Vector2((float)(ray.X * (Distance - y * _pitchCos)), (float)y);
    }

    public double ScaleAt(Vector2 world)
    {
        return FocalLength / (Distance - (world.Y - LookAt.Y) * _pitchCos);
    }
}
