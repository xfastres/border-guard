using Godot;
using V = Godot.Vector3;

public partial class Game
{
    static readonly Color Cyan = new("8dc7dc"), Red = new("c44531");
    static Color Hue(Tower k) => k switch { Tower.Thunder => Cyan, Tower.Echo => new("ce98ff"), Tower.Ember => new("ff7c31"), _ => new("cbac73") };
    static V Flat(float angle) => new(MathF.Cos(angle), 0, MathF.Sin(angle));
    sealed class Effect(Node3D node, float duration, Action<float> step)
    {
        public Node3D Node = node;
        public float Length = duration, Age;
        public bool LooseInk;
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
    // GeometryInstance3D.Transparency only works in Forward+. These gestures
    // each own a fresh ImmediateMesh and one Ink material across its bands.
    // Cache that paint on spawn. Never opt shared actor art or omens in.
    readonly struct TransientFade(MeshInstance3D geometry, StandardMaterial3D? paint)
    {
        readonly Color tint = paint?.AlbedoColor ?? Colors.White;
        public void Set(float amount)
        {
            if (paint == null) geometry.Transparency = amount;
            else paint.AlbedoColor = new Color(tint, tint.A * (1 - Math.Clamp(amount, 0, 1)));
        }
    }
    TransientFade FadeTransient(MeshInstance3D node) => new(node,
        SnowSlice && node.Mesh is ImmediateMesh mesh ? mesh.SurfaceGetMaterial(0) as StandardMaterial3D : null);

    void ClearFX()
    {
        foreach (var e in effects) e.Node.QueueFree();
        effects.Clear();
        nightSuspension=0;
        shake = kickAge = kickSpan = 0;
        camera.HOffset = camera.VOffset = 0;
    }
    void StepFX(float dt)
    {
        foreach (var s in sites)
        {
            if (phase != Phase.Battle || s.Level == 0) continue;
            var tower = s.Node.GetNode<Sprite3D>("Tower");
            tower.Transparency = (1 - Mathf.SmoothStep(1.1f, 2.35f, s.Node.Position.DistanceTo(hero.Position))) * .65f;
        }
        shake = Math.Max(0, shake - dt * .96f);
        if(FrostRoad)DriveImpulse(dt);
        else
        {
            camera.HOffset = shake * MathF.Sin(elapsed * 127);
            camera.VOffset = shake * MathF.Cos(elapsed * 173) * .7f;
        }
        float inkDt=nightSuspension>0?dt*(1-.84f*Mathf.SmoothStep(0,.085f,nightSuspension)):dt;
        nightSuspension=Math.Max(0,nightSuspension-dt);
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            var e = effects[i];
            if(e.LooseInk && simple)e.Age=e.Length;
            else e.Age += e.LooseInk?inkDt:dt;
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

    Shader? warningShader;

    MeshInstance3D? Warn(Foe f)
    {
        if (simulating) return null;
        var direction=f.Mark.Forward;
        float r=f.Mark.Radius;
        var paint = new ShaderMaterial
        {
            Shader = warningShader ??= GD.Load<Shader>("res://art/Frost/Omen.gdshader"),
            // Above rain (9), school seals (10), damage labels (20) and
            // cut-ins. Same immutable polar support and low-alpha fill.
            RenderPriority = SnowSlice?NightDangerLayer:-1
        };
        paint.SetShaderParameter("heading", MathF.Atan2(direction.Z, direction.X));
        paint.SetShaderParameter("half_arc", f.Mark.HalfArc);
        paint.SetShaderParameter("radius", r);
        if(FrostRoad)paint.SetShaderParameter("legal_half",CourtHalf);
        var fan = new MeshInstance3D
        {
            Position = f.Mark.Center + V.Up * .010f,
            Mesh = new PlaneMesh { Size = Vector2.One * (2.04f * r), Material = paint },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(fan);
        return fan;
    }

    // One mesh per swing. The wisps taper independently, always inside the damage arc.
    MeshInstance3D SwordWake(float radius, float angle, float arc, Color hue)
    {
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles, Ink(Colors.White));
        for (int strand = 0; strand < 31; strand++)
        {
            float start = noise.NextSingle() * .86f;
            float length = (.07f + noise.NextSingle() * .23f) * (1 - start * .3f);
            float inset = noise.NextSingle() * .32f;
            float height = noise.NextSingle() * .83f;
            float width = .009f + .058f * noise.NextSingle();
            var tint = strand % 4 == 0 ? Colors.White : hue;
            V last = V.Zero, edge = V.Zero;
            for (int i = 0; i <= 10; i++)
            {
                float k = i * .1f;
                float t = start + length * k;
                var dir = Flat(angle + arc * (t - .5f));
                float r = radius * (1 - inset * (1 - k * .65f));
                V point = dir * r + V.Up * (height + k * .28f);
                V rim = point + (dir + V.Up) * (Mathf.Sin(k * Mathf.Pi) * width);
                if (i != 0)
                {
                    mesh.SurfaceSetColor(new Color(tint, .35f + k * .6f));
                    mesh.SurfaceAddVertex(last); mesh.SurfaceAddVertex(edge); mesh.SurfaceAddVertex(point);
                    mesh.SurfaceAddVertex(edge); mesh.SurfaceAddVertex(rim); mesh.SurfaceAddVertex(point);
                }
                last = point;
                edge = rim;
            }
        }
        mesh.SurfaceEnd();
        return new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }

    void Slash(V p, V direction, float range, bool heavy, bool danger = false)
    {
        if (simulating) return;
        float angle = MathF.Atan2(direction.Z, direction.X);
        Color color = danger ? Red : Cyan;
        for (int i = 0; i < 4; i++)
        {
            float arc = (heavy ? 3.52f : 2.99f) - i * .25f;
            var band = Band(p + V.Up * (.46f + i * .14f), range - i * .106f, angle - arc * .5f, arc,
                i == 0 ? .94f : i == 1 ? .097f : .047f, i == 1 ? Colors.White : color, true);
            var wake = i == 0 ? SwordWake(range, angle, arc, color) : null;
            if (wake != null) band.AddChild(wake);
            band.Scale = V.One * .73f;
            Animate(band, heavy ? .32f : .22f, t =>
            {
                band.Scale = V.One * (.73f + .4f * MathF.Sqrt(t));
                band.Rotation = new(0, .52f - t * 1.12f, 0);
                band.Transparency = t * t;
                if (wake != null) wake.Transparency = t;
            });
        }
        Flash(p + direction * 1.65f, color, heavy ? 9 : 5);
    }

    void Pulse(V p, float r, Color c)
    {
        if (simulating) return;
        // A few brush streaks, never a solid disc or permanent aura.
        for (int i = 0; i < 5; i++)
        {
            var stroke = Band(p + V.Up * .14f, r, i * 1.257f, .88f, .105f, new Color(c, .41f), true);
            Animate(stroke, .33f, t =>
            {
                stroke.Scale = V.One * (.4f + .6f * MathF.Sqrt(t));
                stroke.Transparency = t;
            });
        }
        Flash(p, c, 2);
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
        var points = new V[27];
        V Jitter() => new(noise.NextSingle() - .5f, noise.NextSingle() - .5f, noise.NextSingle() - .5f);
        V side = (end - start).Cross(camera.GlobalBasis.Z).Normalized();
        for (int i = 0; i < points.Length; i++)
        {
            float t = i / 26f;
            points[i] = start.Lerp(end, t) + Jitter() * (.67f * MathF.Sin(t * Mathf.Pi));
        }
        // A bright filament with a continuous falloff to transparent blue.
        // Keeping the same jagged spine across all strips avoids polygonal edges.
        void Filament(V[] path, float thickness, bool fork)
        {
            var widths = new float[path.Length];
            for (int j = 0; j < path.Length; j++)
            {
                float taper = fork ? 1 - j / (float)(path.Length - 1) : 1;
                widths[j] = thickness * taper * (.68f + noise.NextSingle() * .74f);
            }
            foreach (float sign in new[] { -1f, 1f })
            {
                foreach (var (inner, outer, core, edge) in new[]
                {
                    (0f, .025f, Colors.White, new Color(.57f, .88f, 1f, .82f)),
                    (.025f, .073f, new Color(.57f, .88f, 1f, .82f), new Color(.12f, .42f, 1f, .48f)),
                    (.073f, .32f, new Color(.12f, .42f, 1f, .48f), new Color(.07f, .23f, .81f, 0f))
                })
                {
                    mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip, Ink(Colors.White));
                    for (int j = 0; j < path.Length; j++)
                    {
                        V lateral = side * (sign * widths[j]);
                        mesh.SurfaceSetColor(core);
                        mesh.SurfaceAddVertex(path[j] + lateral * inner);
                        mesh.SurfaceSetColor(edge);
                        mesh.SurfaceAddVertex(path[j] + lateral * outer);
                    }
                    mesh.SurfaceEnd();
                }
            }
        }
        Filament(points, .90f, false);
        for (int i = 3; i <= 20; i += 3)
        {
            V a = points[i], b = points[i + 5] + Jitter() * 2.13f;
            var fork = new V[10];
            fork[0] = a;
            for (int k = 1; k < fork.Length; k++)
                fork[k] = a.Lerp(b, k / 9f) + Jitter() * .34f;
            Filament(fork, .48f, true);
        }
        var bolt = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        Animate(bolt, .29f, t => bolt.Transparency = t);
    }

    void SwordRain(V target)
    {
        if (simulating) return;
        // The flash marks the damage frame. Fading blades keep the impact readable after hit stop.
        Bolt(target + V.Up * 6, target + V.Up);
        if (effects.Count > 80) return;
        var mesh = new ImmediateMesh();
        V along = new V(.37f, 1, .08f).Normalized();
        V side = along.Cross(camera.GlobalBasis.Z).Normalized();
        void Ribbon(Color tint, params (float height, float width)[] sections)
        {
            mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip, Ink(tint));
            foreach (var (h,w) in sections)
            {
                mesh.SurfaceAddVertex(along * h + side * w);
                mesh.SurfaceAddVertex(along * h - side * w);
            }
            mesh.SurfaceEnd();
        }
        Ribbon(new Color(.09f,.36f,1,.32f), (0,0),(.4f,.23f),(1.46f,.21f),(4.8f,0));
        Ribbon(Cyan, (0,0),(.35f,.092f),(1.47f,.064f),(2.5f,0));
        Ribbon(Colors.White, (.06f,0),(.32f,.036f),(1.54f,.016f));
        Ribbon(new Color("ffe59b"),(1.33f,.065f),(1.46f,.24f),(1.51f,.032f),(1.83f,.037f),(1.92f,.091f),(1.97f,0));
        var blade = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        Animate(blade, .39f, t =>
        {
            blade.Position = target + along * (2.8f * Mathf.Pow(1 - t, 4));
            blade.Transparency = t * t;
        });
    }
    void ShowHit(HitEvent hit)
    {
        if(SwordReview) { PaintHit(hit); return; }
        if (simulating || effects.Count > 94) return;
        bool heavy = hit.Attack == Heavy;
        var label = new Label3D
        {
            Text = Mathf.RoundToInt(hit.Damage).ToString(),
            Position = hit.Point + V.Up,
            Font = Text("LifeText").GetThemeDefaultFont(),
            FontSize = heavy ? 68 : 49,
            PixelSize = .009f,
            OutlineSize = 9,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Modulate = heavy ? new Color("ffcf59") : Colors.White,
            RenderPriority = 9,
            NoDepthTest = true
        };
        int lane = hit.Victim.HitLane++ % 3;
        float side = hit.Victim.Position.X > 6 ? -1 : 1;
        float inset = hit.Victim.Boss ? 1.68f : .38f;
        V offset = new(side * (inset + lane * .35f), lane * -.78f, 0);
        Animate(label, .48f, t =>
        {
            label.Position = hit.Point + offset + V.Up * (.7f + 1.6f * MathF.Sqrt(t)) + hit.Direction * t * .55f;
            label.Modulate = new Color(label.Modulate, 1 - t * t);
        });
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
        if(SwordReview) { Collapse(f);return; }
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
        if(SwordReview)
        {
            if(swordVerifying)throw new InvalidOperationException("Unmapped legacy audio event "+index);
            GD.PushWarning("Unmapped legacy audio event "+index);
            return;
        }
        if (simulating || muted) return;
        players[index].PitchScale = .93f + noise.NextSingle() * .13f;
        players[index].Play();
    }
}
