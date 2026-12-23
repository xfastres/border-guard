using System;
using Godot;

namespace LingguanInk.NodeGame;

public partial class ProcCalloutNode : Node2D
{
    public bool Active { get; private set; }
    private TextureRect _stamp = null!;
    private Label _text = null!;
    private float _age, _dur;

    public override void _Ready()
    {
        _stamp = GetNode<TextureRect>("Row/Stamp");
        _text = GetNode<Label>("Row/Text");
        Deactivate();
    }

    public void Pop(Vector2 worldPos, string text, Color accent, Texture2D? icon = null)
    {
        Active = true;
        Visible = true;
        GlobalPosition = worldPos + new Vector2(0f, -54f);
        _text.Text = text;
        _text.Modulate = accent.Lerp(Colors.White, 0.42f);
        if (icon != null) _stamp.Texture = icon;
        _age = 0f;
        _dur = 0.58f;
        Scale = new Vector2(1.22f, 1.22f);
        Modulate = Colors.White;
        ResetPhysicsInterpolation();
    }

    public void Deactivate()
    {
        Active = false;
        Visible = false;
    }

    public void StepCallout(float dt)
    {
        if (!Active) return;
        _age += dt;
        if (_age >= _dur) { Deactivate(); return; }
        float t = _age / _dur;
        GlobalPosition += new Vector2(0f, -44f * dt * (1f - t * 0.5f));
        float sc = t < 0.16f ? Mathf.Lerp(1.24f, 1.0f, t / 0.16f) : 1.0f;
        Scale = Vector2.One * sc;
        float alpha = t < 0.62f ? 1f : 1f - (t - 0.62f) / 0.38f;
        Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(alpha, 0f, 1f));
    }
}
