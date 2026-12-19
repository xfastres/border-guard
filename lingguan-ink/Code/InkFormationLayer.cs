using Godot;

namespace LingguanInk;

// Below actors, above the ground. Animation samples combat time, never wall time or combat RNG.
public partial class InkFormationLayer : Node2D
{
    public CombatWorld World { get; set; } = null!;
    private static readonly Color Ice = new(.38f, .94f, .99f);
    private static readonly Color Iris = new(.67f, .47f, 1f);
    private static readonly Color Gold = new(1f, .76f, .28f);
    private static readonly Color Flame = new(1f, .32f, .065f);
    private static readonly Color Pearl = new(.97f, 1f, 1f);

    private static float Unit(float t) => Mathf.Clamp(t, 0, 1);
    private static Color Tint(Color c, float a) => new(c.R, c.G, c.B, Unit(a));
    private static Vector2 Side(Vector2 v) => new(-v.Y, v.X);
    private void Ring(Vector2 p, float size, Color color, float a, float width = 2)
    {
        if (size > 1 && a > 0) DrawArc(p, size, 0, Mathf.Tau, 56, Tint(color, a), width, true);
    }

    public override void _Draw()
    {
        DrawCounterTrace(World.Counter);
        if (World.Form is not Formation f) return;
        float fade = Unit((f.End - f.Age) / .34f);
        if (f.Kind == Technique.Net) DrawNet(f, fade);
        else if (f.Kind == Technique.Garden) DrawGarden(f, fade);
        else DrawFault(f);
    }

    private void Blade(Vector2 tip, Vector2 dir, float length, Color color, float alpha)
    {
        Vector2 n = Side(dir);
        Vector2 guard = tip - dir * length;
        if (!World.LowVfx) DrawLine(tip, guard, Tint(color, .22f * alpha), 16, true);
        DrawColoredPolygon(new[] { tip, guard + dir * 9 + n * 5, guard, guard + dir * 9 - n * 5 },
            Tint(color, alpha));
        DrawLine(tip, guard, Tint(Pearl, alpha), 1.9f, true);
        DrawLine(guard + n * 11, guard - n * 11, Tint(Gold, alpha), 3, true);
        DrawLine(guard, guard - dir * 14, Tint(color, alpha), 4, true);
        DrawCircle(guard - dir * 15, 2.6f, Tint(Pearl, alpha));
    }

    private void ArcBolt(Vector2 start, Vector2 end, float clock, float a, float width)
    {
        if (start.DistanceSquaredTo(end) < 4) return;
        int count = World.LowVfx ? 4 : 10;
        Vector2 n = Side((end - start).Normalized());
        Vector2 last = start;
        for (int i = 1; i <= count; ++i)
        {
            var p = start.Lerp(end, i / (float)count);
            if (i < count) p += n * (Mathf.Sin(i * 19.37f + Mathf.Floor(clock * 26f) * 7.1f) * width * 2.7f);
            if (!World.LowVfx) DrawLine(last, p, Tint(Iris, .28f * a), width * 4.8f, true);
            DrawLine(last, p, Tint(Iris, a), width * 1.8f, true);
            DrawLine(last, p, Tint(Pearl, a), width * .7f, true);
            last = p;
        }
    }

    private void DrawNet(Formation f, float fade)
    {
        float launch = Unit(f.Age / Formation.Cast);
        float close = 1 - f.NetRadius / f.Radius;
        var center = f.Center;
        float spin = f.Aim.Angle() + close * .86f;
        if (close >= 1)
        {
            Ring(center, (1 - fade) * 80 + 9, Ice, fade, 3);
            for (int i = 0; i < 6; i++)
                DrawLine(center, center + Vector2.FromAngle(spin + i * Mathf.Tau / 6) * (40 + 44 * fade),
                    Tint(Pearl, fade), 2 * fade + .2f, true);
            return;
        }
        Ring(center, f.NetRadius, Ice, launch * .85f, 2.6f);
        for (int i = 0; i < 6; i++)
        {
            Vector2 dir = Vector2.FromAngle(spin + i * Mathf.Tau / 6);
            Vector2 to = center + dir * f.NetRadius;
            Vector2 pos = f.Origin.Lerp(to, launch) + Side(dir) * (Mathf.Sin(launch * Mathf.Pi) * 70);
            if (launch < 1)
                DrawLine(pos, pos.Lerp(f.Origin, .36f), Tint(Ice, .55f), 3, true);
            else
            {
                ArcBolt(pos, center + dir.Rotated(Mathf.Tau / 6) * f.NetRadius, f.Age + i, 1, 2.8f);
                if (!World.LowVfx)
                    DrawLine(pos, center + dir.Rotated(Mathf.Tau / 3) * f.NetRadius, Tint(Iris, .38f), 1.5f, true);
            }
            Blade(pos, -dir, 48, Ice, 1);
        }
    }

    private void Petals(Vector2 center, float radius, int count, float rotation, float opacity)
    {
        if (radius < 2 || opacity <= 0) return;
        for (int i = 0; i < count; i++)
        {
            Vector2 d = Vector2.FromAngle(rotation + i * Mathf.Tau / count) * radius;
            Vector2 n = Side(d);
            Vector2 root = center + d * .06f;
            Vector2 left = center + d * .44f - n * .21f;
            Vector2 right = center + d * .44f + n * .21f;
            DrawColoredPolygon(new[] { root, left, center + d, right }, Tint(Flame, .32f * opacity));
            DrawPolyline(new[] { left, center + d, right }, Tint(Gold, opacity), 2, true);
        }
    }

    private void DrawGarden(Formation f, float fade)
    {
        float rise = Unit(f.Age / Formation.Cast);
        float t = Mathf.Max(0, f.Age - Formation.Cast);
        float wave = (t / Formation.Ember) % 1;
        DrawCircle(f.Center, f.Radius, Tint(Flame, .055f * fade * rise));
        Ring(f.Center, f.Radius, Gold, fade * rise, 3);
        if (rise >= 1)
        {
            Petals(f.Center, f.Radius * (.68f + .26f * wave), 8, t * .24f, fade * (.96f - wave * .58f));
            if (!World.LowVfx)
            {
                Petals(f.Center, f.Radius * (.44f + .16f * wave), 8, -t * .34f, fade * .88f);
                Ring(f.Center, f.Radius * Mathf.Sqrt(wave), Flame, (1 - wave) * fade, 5);
            }
        }
        for (int i = 0; i < 8; i++)
        {
            Vector2 dir = Vector2.FromAngle(i * Mathf.Tau / 8);
            Vector2 point = f.Center + dir * f.Radius;
            float fall = Unit(rise * 2 - i / 7f);
            if (fall <= 0) continue;
            Vector2 pos = point + Vector2.Up * (175 * (1 - fall));
            Blade(pos, Vector2.Down.Rotated(.22f * dir.X), 54, Gold, fade * fall);
            if (fall >= 1 && !World.LowVfx)
            {
                float drift = (f.Age * 1.55f + i * .37f) % 1;
                DrawCircle(point + Vector2.Up * drift * 105 + dir * (13 * drift), 3, Tint(Gold, (1 - drift) * fade));
            }
        }
    }

    private void DrawFault(Formation f)
    {
        for (int i = 0; i < Formation.Pillars; i++)
        {
            var pos = f.Pillar(i);
            float t = f.Age - Formation.Cast - i * Formation.Beat;
            if (t < -.38f || t >= .38f) continue;
            if (t < 0f)
            {
                float a = Unit(1 + t / Formation.Cast);
                Ring(pos, f.Radius, Iris, a);
                Ring(pos, f.Radius * (1 - a), Gold, a);
                Vector2 arm = f.Aim * (f.Radius * .32f);
                DrawLine(pos - arm, pos + arm, Tint(Pearl, a), 2);
                DrawLine(pos - Side(arm), pos + Side(arm), Tint(Gold, a), 2);
                continue;
            }
            float fade = 1 - t / .38f;
            float plume = Mathf.Sin((1 - fade) * Mathf.Pi);
            ArcBolt(pos + Vector2.Up * 295 + f.Aim * 22, pos, f.Age + i, Unit(fade * 2 - 1), 5);
            Ring(pos, f.Radius, Flame, fade, 4);
            Petals(pos, f.Radius * (.8f + .2f * plume), 6, i * .42f, fade);
            for (int k = -2; k <= 2; k++)
            {
                if (World.LowVfx && Mathf.Abs(k) == 2) continue;
                Vector2 root = pos + Vector2.Right * (k * 13);
                Vector2 tip = root + new Vector2(k * 12, -(180 - Mathf.Abs(k) * 47) * plume);
                if (plume < .01f) continue;
                DrawColoredPolygon(new[] { root - Vector2.Right * 13, tip, root + Vector2.Right * 13 },
                    Tint(k == 0 ? Gold : Flame, fade * .94f));
                DrawLine(root, root.Lerp(tip, .68f), Tint(Pearl, fade), 2, true);
            }
        }
    }
}
