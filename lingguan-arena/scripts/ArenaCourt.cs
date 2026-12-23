using System;
using Godot;

namespace LingguanInk.NodeGame;

/// <summary>Dresses the courtyard: a clear fighting floor, thicker trees and rubble toward the edge, no blocking props.</summary>
public partial class ArenaCourt : Node2D
{
    public const float HalfSize = 1500f;

    public override void _Ready()
    {
        var pine = GD.Load<Texture2D>("res://assets/env/pine.png");
        var lantern = GD.Load<Texture2D>("res://assets/env/lantern.png");
        var rubble = GD.Load<Texture2D>("res://assets/env/rubble.png");
        var glow = GD.Load<Texture2D>("res://assets/vfx/glow_orb.png");
        var glowMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/glow.gdshader") };
        glowMat.SetShaderParameter("intensity", 0.5f);
        var rng = new Random(41);

        // Border: a broken wall of rock and pine just past the playable edge.
        for (float t = -HalfSize - 160f; t <= HalfSize + 160f; t += 215f)
        {
            foreach (var p in new[] { new Vector2(t, -HalfSize - 60f), new Vector2(t, HalfSize + 200f), new Vector2(-HalfSize - 150f, t), new Vector2(HalfSize + 150f, t) })
            {
                Vector2 at = p + new Vector2(Jitter(rng, 60f), Jitter(rng, 40f));
                if (rng.NextDouble() < 0.45) Place(pine, at, 1.05f + (float)rng.NextDouble() * 0.35f, rng.NextDouble() < 0.5);
                else Place(rubble, at, 0.62f + (float)rng.NextDouble() * 0.25f, rng.NextDouble() < 0.5);
            }
        }

        // Four lantern pillars mark the centre and give a sense of place while running.
        foreach (var at in new[] { new Vector2(-520, -330), new Vector2(520, -330), new Vector2(-520, 400), new Vector2(520, 400) })
        {
            Place(lantern, at, 0.5f, at.X > 0f);
            AddChild(new Sprite2D
            {
                Texture = glow, Material = glowMat, Modulate = new Color(.80f, .38f, .10f, .55f),
                Position = at + new Vector2(at.X > 0f ? -34f : 34f, -118f), Scale = Vector2.One * 5.5f
            });
        }
        foreach (var at in new[] { new Vector2(-980, -700), new Vector2(1010, -640), new Vector2(-900, 860), new Vector2(940, 900) })
            Place(pine, at, 0.95f, at.X > 0f);
        foreach (var at in new[] { new Vector2(-1080, 60), new Vector2(1060, 180), new Vector2(60, -960), new Vector2(-120, 1040) })
            Place(rubble, at, 0.55f, at.Y > 0f);
    }

    // Origin sits at the prop's foot so actors sort correctly in front of and behind it.
    private void Place(Texture2D tex, Vector2 foot, float scale, bool flip) => AddChild(new Sprite2D
    {
        Texture = tex, Position = foot, Scale = Vector2.One * scale, FlipH = flip,
        Offset = new Vector2(0f, -tex.GetHeight() * 0.46f), Modulate = new Color(.88f, .93f, .96f)
    });

    private static float Jitter(Random rng, float amount) => ((float)rng.NextDouble() - .5f) * 2f * amount;
}