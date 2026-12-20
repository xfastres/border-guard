using System;
using Godot;

namespace LingguanInk.NodeGame;

public partial class SlashArcNode : Node2D
{
    public bool Active { get; private set; }
    private Sprite2D _sprite = null!;
    private float _age, _dur, _startScale, _endScale, _aspectX = 1f, _spinRate;
    private Color _col;
    private Vector2 _moveVel;

    public override void _Ready()
    {
        _sprite = GetNode<Sprite2D>("ArcSprite");
        Deactivate();
    }

    public void Play(Vector2 pos, float angle, float radius, float dur, Color col, int flipSign, Vector2 moveVel = default, float aspectX = 1f, float spinRate = 0f)
    {
        Active = true;
        Visible = true;
        GlobalPosition = pos;
        Rotation = angle;
        _dur = MathF.Max(.05f, dur);
        _age = 0f;
        _col = col;
        _moveVel = moveVel;
        _aspectX = aspectX;
        _spinRate = spinRate * flipSign;
        _startScale = radius / 115f;
        _endScale = _startScale * 1.26f;
        _sprite.FlipV = flipSign < 0;
        Scale = new Vector2(_startScale * _aspectX, _startScale);
        _sprite.Modulate = col;
    }

    public void Deactivate()
    {
        Active = false;
        Visible = false;
    }

    public void StepVfx(float dt)
    {
        if (!Active) return;
        _age += dt;
        if (_age >= _dur) { Deactivate(); return; }
        GlobalPosition += _moveVel * dt;
        Rotation += _spinRate * dt;
        float t = _age / _dur;
        float sc = Mathf.Lerp(_startScale, _endScale, t);
        Scale = new Vector2(sc * _aspectX, sc);
        _sprite.Modulate = new Color(_col.R, _col.G, _col.B, 1f - t * t);
    }
}
