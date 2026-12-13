using Godot;
using V = Godot.Vector3;

public partial class Game
{
    void Spawn(Enemy kind)
    {
        int lane = rng.Next(3);
        var node = actor.Instantiate<Node3D>();
        AddChild(node);
        node.Position = kind == Enemy.General ? new V(4, 0, -3) :
            lane == 0 ? new V(rng.Next(-8, 9), 0, -6) : new V(lane == 1 ? -9 : 9, 0, rng.Next(-5, 3));
        float health = kind switch { Enemy.General => BossHealth, Enemy.Mage => 105, Enemy.Wolf => 65, _ => 88 };
        var f = new Foe(node, kind, health, kind == Enemy.Soldier && rng.Next(3) == 0);
        foes.Add(f);
        f.Body.Texture = demons;
        // Atlas frames have different silhouettes. Offsets pin the contact point, not the image centre.
        (f.Body.RegionRect, f.Body.PixelSize, f.Body.Offset) = kind switch
        {
            Enemy.General => (new Rect2(0, 10, 690, 588), .0085f, new Vector2(60, 263)),
            Enemy.Soldier => (new Rect2(690, 80, 555, 510), .00448f, new Vector2(12, 223)),
            Enemy.Wolf => (new Rect2(0, 710, 618, 440), .00445f, new Vector2(0, 201)),
            _ => (new Rect2(620, 620, 634, 610), .00412f, new Vector2(74, 326))
        };
        node.GetNode<MeshInstance3D>("Shadow").Scale = V.One * (f.Boss ? 1.86f : .76f);
        f.Body.FlipH = node.Position.X < hero.Position.X;
        f.Body.RenderPriority = 2;
        if (f.Siege) f.Body.Modulate = new Color(1.09f, .86f, .72f);
    }

    void Pose(int frame, bool flip)
    {
        body.FlipH = flip;
        (body.RegionRect, body.Offset) = frame switch
        {
            1 => (new Rect2(606, 45, 620, 535), new Vector2(-9, 238)),
            2 => (new Rect2(0, 625, 488, 586), new Vector2(-45, 265)),
            3 => (new Rect2(488, 680, 766, 520), new Vector2(55, 231)),
            _ => (new Rect2(5, 10, 505, 575), new Vector2(-34, 266))
        };
    }

    void Swing(Impact attack)
    {
        bool heavy = attack == Heavy;
        var start = hero.Position;
        float radius = attack.Radius + (arts.Contains(Art.Edge) ? 1 : 0);
        float strength = attack.Damage;
        Slash(start, facing, radius, heavy);
        Play(0);
        var targets = foes.Where(f => f.Hp > 0 && f.Position.DistanceTo(start) <= radius + (f.Boss ? 1.1f : 0)
            && (start.DirectionTo(f.Position).Dot(facing) >= (heavy ? -.18f : .03f) || f.Position.DistanceTo(start) < 1.1f)).ToList();
        if (targets.Count == 0) return;
        stop = attack.HitStop;
        shake = attack.Shake;
        Play(heavy ? 2 : 1);
        foreach (var f in targets)
            Hurt(f, strength, start.DirectionTo(f.Position), attack);
        foreach (var s in sites)
        {
            if (s.Level == 0 || s.Cooldown > 0 || start.DistanceTo(s.Node.Position) > AuraRange) continue;
            var anchor = s.Node.Position + V.Up * 2;
            switch (s.Kind)
            {
                case Tower.Thunder when heavy || arts.Contains(Art.Conduct):
                    s.Cooldown = heavy ? .35f : 1;
                    foreach (var f in foes.Where(f => f.Hp > 0).OrderBy(f => f.Position.DistanceSquaredTo(start)).Take(s.Level + 1))
                    {
                        Bolt(anchor, f.Position + V.Up);
                        Hurt(f, 38 * s.Level, V.Zero);
                    }
                    break;
                case Tower.Echo:
                    s.Cooldown = s.Level == 2 ? .48f : 1.1f;
                    var target = Nearest(anchor);
                    if (target == null) continue;
                    Bolt(anchor, target.Position + V.Up);
                    Slash(target.Position, -facing, 2.2f, false);
                    Blast(target.Position, 2.5f, strength * (arts.Contains(Art.Twin) ? 1.15f : .58f), new Color("b19eff"));
                    break;
                case Tower.Ember:
                    foreach (var f in targets) f.Burn = 2.5f;
                    if (++s.Charge >= (arts.Contains(Art.Inferno) ? 2 : 3))
                    {
                        s.Charge = 0;
                        Blast(targets[0].Position, 3 + s.Level, 60 * s.Level, Hue(s.Kind));
                        Bolt(anchor, targets[0].Position);
                    }
                    break;
                default: continue;
            }
            Pulse(s.Node.Position, 1.55f, Hue(s.Kind));
            triggers++;
        }
    }
    int triggers;

    void Blast(V p, float r, float damage, Color tint)
    {
        Pulse(p, r, tint);
        foreach (var f in foes)
            if (f.Position.DistanceTo(p) <= r) Hurt(f, damage, p.DirectionTo(f.Position));
    }

    void Hurt(Foe f, float amount, V direction, Impact? attack = null)
    {
        if (f.Hp <= 0) return;
        if (arts.Contains(Art.Pursuit) && f.Hp < .45f * f.Max) amount *= 1.6f;
        f.Hp -= amount;
        f.Flash = .11f;
        f.Push += direction * (attack?.Knockback ?? 1) * (f.Boss ? .09f : 1);
        Hit?.Invoke(new HitEvent(f, f.Position + V.Up * (f.Boss ? 2.4f : 1), direction, amount, attack));
    }

    static float Range(Foe f) => f.Kind switch { Enemy.General => 4.6f, Enemy.Wolf => 1.65f, Enemy.Mage => 1.95f, _ => 1.47f };
    static bool Circle(Foe f) => f.Kind == Enemy.Mage || (f.Boss && f.Pattern % 3 == 2);

    void Advance(Foe f, float dt)
    {
        f.Flash -= dt;
        if (f.Burn > 0 && (f.BurnTick -= dt) <= 0)
        {
            f.BurnTick = .5f;
            Hurt(f, 10, V.Zero);
            if (f.Hp <= 0) return;
        }
        f.Burn -= dt;
        f.Delay -= dt;
        bool mage = f.Kind == Enemy.Mage;
        var goal = f.Siege ? seal.Position : hero.Position;
        var dir = f.Position.DirectionTo(goal);
        if (f.Wind > 0)
        {
            f.Wind -= dt;
            if (f.Wind <= 0)
            {
                f.Warning?.QueueFree();
                f.Warning = null;
                var center = Circle(f) ? f.Target : f.Position;
                bool inside = center.DistanceTo(goal) <= Range(f) &&
                    (Circle(f) || (goal - center).Normalized().Dot((f.Target - center).Normalized()) >= FanCos(f));
                if (inside && (f.Siege || invulnerable <= 0))
                {
                    float harm = f.Boss ? 67 : mage ? 23 : 16;
                    if (f.Siege) gate -= harm;
                    else { hp -= harm; invulnerable = .32f; }
                    shake = .15f;
                    Play(2);
                }
                if (Circle(f)) Pulse(center, Range(f), Red);
                else Slash(center, center.DirectionTo(f.Target), Range(f), f.Boss, true);
                f.Delay = f.Boss ? 1.05f : mage ? 2.4f : .9f;
                f.Pattern++;
                if (f.Boss && f.Pattern % 3 == 1) f.Delay = .54f;
            }
        }
        else
        {
            f.Position = Clamp(f.Position + f.Push * dt);
            f.Push = f.Push.MoveToward(V.Zero, dt * 32);
            float reach = mage ? 9 : f.Boss ? 3.5f : 1.16f;
            f.Body.FlipH = dir.X > 0;
            if (f.Position.DistanceTo(goal) > reach)
            {
                float speed = f.Kind switch { Enemy.Wolf => 4.6f, Enemy.General => 2.05f, _ => 1.84f };
                V separation = V.Zero;
                foreach (var other in foes)
                {
                    if (other == f) continue;
                    V diff = f.Position - other.Position;
                    float dist = diff.Length();
                    if (dist < .95f) separation += diff.Normalized() * (.95f - dist);
                }
                f.Position = Clamp(f.Position + (dir * speed + separation * 3) * dt);
            }
            else if (f.Delay <= 0)
            {
                f.Wind = f.Boss ? (f.Hp < f.Max * .5f ? .66f : .94f) : mage ? 1.25f : .56f;
                f.Target = Circle(f) ? goal : f.Position + (dir == V.Zero ? V.Forward : dir);
                f.Warning = Warn(f);
            }
        }
        float step = MathF.Sin(elapsed * (mage ? 3 : 12) + f.Position.X);
        f.Body.Position = V.Up * (mage ? step * .15f : f.Wind > 0 ? 0 : .028f * Math.Abs(step));
        f.Body.Rotation = camera.Rotation + new V(0, 0, (f.Body.FlipH ? 1 : -1) * (f.Wind > 0 ? .077f : f.Flash > 0 ? .107f : step * .017f));
        f.Body.MaterialOverlay = f.Flash > .056f ? flashMaterial : null;
        f.Body.Modulate = f.Flash > 0 ? new Color(1.44f, 1.32f, 1.23f) : f.Wind > 0 ? new Color(1.3f, .85f, .79f) :
            f.Burn > 0 ? new Color(1.5f, .64f, .28f) : f.Siege ? new Color(1.09f, .86f, .72f) : Colors.White;
        // Compress into the anticipation pose, then lunge and settle without moving the hit shape.
        float recoil = Math.Clamp(f.Flash * 8, 0, 1);
        float anticipation = f.Wind > 0 ? .1f : 0;
        f.Body.Scale = new V(1 + anticipation - recoil * .13f, 1 - anticipation + recoil * .1f, 1);
        if (f.Delay > 0 && f.Wind <= 0)
        {
            float follow = Math.Max(0, 1 - ((f.Boss ? 1.05f : mage ? 2.4f : .9f) - f.Delay) * 4);
            f.Body.Position += dir * follow * (f.Boss ? .85f : .32f);
        }
    }
    static float FanCos(Foe f) => f.Boss ? .23f : -.1f;
}
