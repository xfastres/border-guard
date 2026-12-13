using Godot;
using V = Godot.Vector3;

public partial class Game
{
    static readonly Color Cyan = new("42cfff"), Red = new("ff2940");
    static Color Hue(Tower k) => k switch { Tower.Thunder => Cyan, Tower.Echo => new("ce98ff"), Tower.Ember => new("ff7c31"), _ => new("cbac73") };
    static V Flat(float angle) => new(MathF.Cos(angle), 0, MathF.Sin(angle));
    sealed class Effect(Node3D node, float duration, Action<float> step)
    {
        public Node3D Node = node;
        public float Length = duration, Age;
        public Action<float> Update = step;
    }
    readonly List<Effect> effects = new();
    readonly Random noise = new(513);
    float shake;
    void Animate(Node3D node, float duration, Action<float> update)
    {
        if (node.GetParent() == null) AddChild(node);
        effects.Add(new(node, duration, update));
    }
    void ClearFX()
    {
        foreach (var e in effects) e.Node.QueueFree();
        effects.Clear();
        shake = 0;
        camera.HOffset = camera.VOffset = 0;
    }
    void StepFX(float dt)
    {
        seal.GetNode<Node3D>("Core").RotateY(dt * 1.3f);
        foreach (var s in sites)
        {
            if (s.Level == 0 || phase != Phase.Battle) continue;
            var tower = s.Node.GetNode<Sprite3D>("Tower");
            tower.Transparency = s.Node.Position.DistanceTo(hero.Position) < 1.7f ? .65f : 0;
            s.Node.GetNode<MeshInstance3D>("Ring").Scale = V.One * (s.Level == 2 ? 1.2f : 1f);
        }
        shake = Math.Max(0, shake - dt * .96f);
        camera.HOffset = shake * MathF.Sin(elapsed * 127);
        camera.VOffset = shake * MathF.Cos(elapsed * 173) * .7f;
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            var e = effects[i];
            e.Age += dt;
            if (e.Age >= e.Length) { e.Node.QueueFree(); effects.RemoveAt(i); }
            else e.Update(e.Age / e.Length);
        }
    }

    static StandardMaterial3D Ink(Color color, bool glow = true) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = glow ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        AlbedoColor = color,
        VertexColorUseAsAlbedo = true
    };

    // Triangle strips lie on the actual XZ battle plane. Both telegraph and test use the same angle and radius.
    MeshInstance3D Band(V p, float radius, float start, float span, float inner, Color tint, bool sweep = false)
    {
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip, Ink(Colors.White, sweep));
        for (int i = 0; i <= 56; i++)
        {
            float t = i / 56f;
            V d = Flat(start + span * t);
            float w = sweep ? MathF.Sin(t * MathF.PI) : 1;
            mesh.SurfaceSetColor(tint);
            mesh.SurfaceAddVertex(d * radius);
            mesh.SurfaceSetColor(new Color(tint, sweep ? .01f : tint.A * .33f));
            mesh.SurfaceAddVertex(d * (radius - inner * w));
        }
        mesh.SurfaceEnd();
        return new MeshInstance3D { Mesh = mesh, Position = p, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    MeshInstance3D? Warn(Foe f)
    {
        if (simulating) return null;
        float a = Circle(f) ? MathF.PI : MathF.Acos(FanCos(f));
        var delta = f.Target - f.Position;
        float angle = MathF.Atan2(delta.Z, delta.X) - a;
        V p = (Circle(f) ? f.Target : f.Position) + V.Up * .072f;
        var fan = Band(p, Range(f), angle, 2 * a, Range(f), new Color(Red, .59f));
        fan.AddChild(Band(V.Up * .006f, Range(f), angle, 2 * a, .095f, Red));
        AddChild(fan);
        return fan;
    }

    void Slash(V p, V direction, float range, bool heavy, bool danger = false)
    {
        if (simulating) return;
        float angle = MathF.Atan2(direction.Z, direction.X);
        Color color = danger ? Red : Cyan;
        for (int i = 0; i < 4; i++)
        {
            float arc = (heavy ? 3.52f : 2.99f) - i * .25f;
            var band = Band(p + V.Up * (.46f + i * .14f), range - i * .18f, angle - arc * .5f, arc,
                i == 0 ? 1.55f : i == 1 ? .22f : .10f, i == 1 ? Colors.White : color, true);
            band.Scale = V.One * .73f;
            Animate(band, heavy ? .32f : .22f, t =>
            {
                band.Scale = V.One * (.73f + .4f * MathF.Sqrt(t));
                band.Rotation = new(0, .52f - t * 1.12f, 0);
                band.Transparency = t * t;
            });
        }
        Flash(p + direction * 1.65f, color, heavy ? 9 : 5);
    }

    void Pulse(V p, float r, Color c)
    {
        if (simulating) return;
        var ring = Band(p + V.Up * .10f, r, 0, Mathf.Tau, .52f, c, true);
        ring.Scale = V.One * .1f;
        Animate(ring, .43f, t => { ring.Scale = V.One * MathF.Sqrt(t); ring.Transparency = t; });
        Flash(p, c, 8);
    }
    void Flash(V p, Color c, float strength)
    {
        var lamp = new OmniLight3D { Position = p + V.Up * 1.3f, LightColor = c, LightEnergy = strength, OmniRange = 5.7f };
        Animate(lamp, .21f, t => lamp.LightEnergy = strength * (1 - t) * (1 - t));
    }
    void Bolt(V start, V end)
    {
        if (simulating) return;
        var mesh = new ImmediateMesh();
        var points = new V[13];
        for (int i = 0; i < 13; i++)
            points[i] = start.Lerp(end, i / 12f) + (i == 0 || i == 12 ? V.Zero : new V(noise.NextSingle() - .5f, noise.NextSingle() - .5f, noise.NextSingle() - .5f) * .6f);
        V side = (end - start).Cross(camera.GlobalBasis.Z).Normalized();
        foreach (float width in new[] { .18f, .063f, .022f })
        {
            mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip, Ink(width < .04f ? Colors.White : new Color(Cyan, width > .1f ? .25f : .94f)));
            foreach (var point in points) { mesh.SurfaceAddVertex(point + side * width); mesh.SurfaceAddVertex(point - side * width); }
            mesh.SurfaceEnd();
        }
        var bolt = new MeshInstance3D { Mesh = mesh };
        Animate(bolt, .29f, t => bolt.Transparency = t);
    }
    void ShowHit(HitEvent hit)
    {
        if (simulating || effects.Count > 94) return;
        bool heavy = hit.Attack == Heavy;
        var label = new Label3D
        {
            Text = Mathf.RoundToInt(hit.Damage).ToString(),
            Position = hit.Point + V.Up,
            FontSize = heavy ? 64 : 44,
            PixelSize = .009f,
            OutlineSize = 9,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Modulate = heavy ? new Color("ffcf59") : Colors.White,
            RenderPriority = 9,
            NoDepthTest = true
        };
        Animate(label, .48f, t => { label.Position = hit.Point + V.Up * (.7f + 1.6f * MathF.Sqrt(t)) + hit.Direction * t * .55f; label.Modulate = new Color(label.Modulate, 1 - t * t); });
        if (hit.Attack == null) return;
        for (int i = 0; i < (heavy ? 9 : 4); i++)
        {
            var velocity = new V(noise.NextSingle() - .5f, noise.NextSingle(), noise.NextSingle() - .5f) * 1.8f + hit.Direction;
            var spark = new MeshInstance3D { Position = hit.Point, Mesh = new BoxMesh { Size = new V(.045f, .22f, .045f) }, MaterialOverride = Ink(i % 2 == 0 ? Cyan : Colors.White) };
            Animate(spark, .26f, t => { spark.Position = hit.Point + velocity * t - V.Up * t * t; spark.Scale = V.One * (1 - t); spark.RotateZ(.23f); });
        }
    }
    void Trail()
    {
        var shade = new Sprite3D
        {
            Texture = body.Texture,
            RegionEnabled = true,
            RegionRect = body.RegionRect,
            Offset = body.Offset,
            FlipH = body.FlipH,
            Rotation = body.Rotation,
            PixelSize = body.PixelSize,
            Position = hero.Position,
            Modulate = new Color(Cyan, .56f)
        };
        Animate(shade, .25f, t => shade.Transparency = t);
    }
    void Fall(Foe f)
    {
        if (simulating) { f.Node.QueueFree(); return; }
        f.Body.MaterialOverlay = null;
        Animate(f.Node, .32f, t => { f.Body.Transparency = t; f.Body.Rotation = camera.Rotation + new V(0, 0, t * .92f); f.Body.Position = -V.Up * t; });
    }

    readonly AudioStreamPlayer[] players = new AudioStreamPlayer[4];
    bool muted;
    void PrepareSound()
    {
        if (simulating) return;
        for (int j = 0; j < players.Length; j++)
        {
            int rate = 24000;
            var data = new byte[2 * (j == 3 ? rate : rate / 3)];
            float low = 0;
            for (int i = 0; i < data.Length / 2; i++)
            {
                float t = (float)i / rate;
                low = .72f * low + .28f * (2 * noise.NextSingle() - 1);
                float sample = j switch
                {
                    0 => low * MathF.Sin(MathF.PI * Math.Min(1, t * 4.5f)) * .7f,
                    3 => (.36f * MathF.Sin(t * 2765) + .25f * MathF.Sin(t * 4147) + .19f * MathF.Sin(t * 6912)) * MathF.Exp(-5 * t),
                    _ => (.48f * MathF.Sin(t * (j == 2 ? 590 : 1070) / (1 + 3 * t)) + .48f * low) * MathF.Exp(-14 * t)
                       + .24f * MathF.Sin(t * 8390) * MathF.Exp(-25 * t)
                };
                short value = (short)(sample * 23000);
                data[i * 2] = (byte)value; data[i * 2 + 1] = (byte)(value >> 8);
            }
            players[j] = new AudioStreamPlayer
            {
                MaxPolyphony = 3,
                VolumeDb = -6,
                Stream = new AudioStreamWav { MixRate = rate, Format = AudioStreamWav.FormatEnum.Format16Bits, Data = data }
            };
            AddChild(players[j]);
        }
    }
    void Play(int index)
    {
        if (simulating || muted) return;
        players[index].PitchScale = .93f + noise.NextSingle() * .13f;
        players[index].Play();
    }
}
