using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

// 燃灯: live in the same space as the oil. No cursor targets, remote detonations,
// off-map teleports, reserve tank, or invulnerable practice refill.
internal sealed partial class V13Randeng(V13Arena arena) : V13Form(arena)
{
    private sealed class Field(ActionSlot source, Vector2 p, Vector2 q, float radius,
                              float lifetime, float kindle, float damage)
    {
        internal readonly ActionSlot Source = source;
        internal readonly Vector2 From = p;
        internal Vector2 To = q;
        internal readonly float Radius = radius;
        internal float Life = lifetime, Wick = kindle;
        internal readonly float Damage = damage;
        internal float Age;
        internal float Heat;
    }

    private const int Capacity = 6;
    private const float Beat = .36f;
    private readonly List<Field> _fields = new(Capacity);
    private Field? _trail;
    private float _beatClock;
    internal override int Objects => _fields.Count;
    internal int BurnTicks { get; private set; }
    internal int Absorbed { get; private set; }
    internal int Crossings { get; private set; }
    internal float CrossingDamage { get; private set; }
    internal float RestoredHp { get; private set; }

    internal override bool Act(ActionSlot slot, V13Gesture edge, Vector2 dir)
    {
        var heldLight = slot == ActionSlot.Light && edge == V13Gesture.Held;
        if (edge != V13Gesture.Press && !heldLight) return false;
        // Dash has already passed the free, shared move+iframes gate before this hook.
        if (slot == ActionSlot.Dash)
        {
            if (A.ModeB) return false;
            _trail = Plant(slot, A.Hero.Pos, A.Hero.Pos, 28f, 3.35f, .08f, 10f);
            return true;
        }
        if (!A.Ready(slot)) return false;
        var origin = A.Hero.Pos;
        var aim = dir.LengthSquared() > .001f ? dir.Normalized() : A.Hero.AimDir.Normalized();
        if (aim.LengthSquared() < .001f) aim = Vector2.Right;
        switch (slot)
        {
            case ActionSlot.Light:
                // A hand-thrown wick and a short directional splash, never a mouse-position field.
                var hand = origin + aim * 22f;
                var tip = origin + aim * 101f;
                Plant(slot, origin + aim * 51f, tip, 36f, 2.95f, .14f, 14f);
                A.Pose(aim, .15f);
                A.Stroke(hand, tip, 20f, .14f, V13School.Randeng);
                // Direct contact (unlike the lingering burn) can generate sword intent.
                A.Line(hand, tip, 10f, 19f, slot);
                A.Lock(slot, .44f);
                return true;

            case ActionSlot.Heavy:
                return Absorb();

            case ActionSlot.Flying when !A.ModeB:
                var lamp = origin + aim * 84f;
                Plant(slot, lamp, lamp, 54f, 3.25f, .10f, 14f);
                A.Pose(aim, .22f);
                A.Lock(slot, 3.25f);
                return true;

            case ActionSlot.Ultimate when !A.ModeB:
                if (!A.Spend(55f)) return false;
                Plant(slot, origin, origin, 126f, 6.2f, .10f, 25f);
                A.Pose(aim, .29f);
                A.Lock(slot, 5.4f);
                return true;

            default:
                return false;
        }
    }

    private Field Plant(ActionSlot slot, Vector2 p, Vector2 q, float radius, float life, float wick, float damage)
    {
        // Holding LMB never depends on the number or location of old pools.
        if (_fields.Count == Capacity) Drop(_fields[0]);
        var f = new Field(slot, p, q, radius, life, wick, damage);
        _fields.Add(f);
        return f;
    }

    private void Drop(Field f)
    {
        _fields.Remove(f);
        if (ReferenceEquals(f, _trail)) _trail = null;
    }

    private bool Absorb()
    {
        var hero = A.Hero;
        if (hero.Hp <= 0f || hero.Hp >= hero.MaxHp) return false;
        Field? selected = null;
        var nearest = float.MaxValue;
        foreach (var f in _fields)
        {
            if (f.Wick > 0f) continue; // Fresh oil is not a free health potion.
            var d = Mathf.Max(0f, PointDistance(hero.Pos, f.From, f.To) - f.Radius);
            if (d > 82f || d >= nearest) continue;
            selected = f;
            nearest = d;
        }
        if (selected is null) return false;
        // Cash in *one* nearby control zone. More fuel left means a higher price for
        // yielding it now, and letting the enemy linger makes the later heal worth more.
        var at = Closest(hero.Pos, selected.From, selected.To);
        float heal = MathF.Min(3f + selected.Heat, hero.MaxHp - hero.Hp);
        Drop(selected);
        hero.Hp += heal;
        Absorbed++;
        RestoredHp += heal;
        A.Stroke(at, hero.Pos, 5f, .21f, V13School.Randeng);
        A.Ring(hero.Pos, 20f, .19f, V13School.Randeng);
        A.Lock(ActionSlot.Heavy, 1.15f);
        return true;
    }

    internal override void Tick(float dt)
    {
        if (dt <= 0f) return;
        if (_trail is { } trail)
        {
            // Called after shared movement. Record where the hero actually got to,
            // including the clamped final step; do not paint through a blocked wall.
            trail.To = A.Hero.Pos;
            if (A.Hero.DashTimer <= 0f) _trail = null;
        }
        for (int i = _fields.Count - 1; i >= 0; i--)
        {
            var f = _fields[i];
            f.Age += dt;
            f.Wick -= dt;
            f.Life -= dt;
            if (f.Life <= 0f) Drop(f);
        }
        _beatClock += dt;
        bool pulse = _beatClock >= Beat;
        if (pulse) _beatClock %= Beat;
        if (_fields.Count == 0) return;
        foreach (var enemy in A.World.Enemies)
        {
            if (enemy.Dead || enemy.Hp <= 0f) continue;
            // A hanging lamp draws from beyond the pool, but cannot shift a committed
            // red-zone origin, a charge in flight, or a boss.
            if (enemy.Kind != EnemyKind.Boss && enemy.TelegraphTimer <= 0f && enemy.ChargeTimer <= 0f)
                PullTowardLamp(enemy, dt);

            Field? contact = null;
            foreach (var f in _fields)
            {
                if (f.Wick > 0f || !Touches(enemy, f)) continue;
                if (contact is null || f.Damage > contact.Damage) contact = f;
            }
            if (contact is null) continue;
            A.Slow(enemy, dt * 1.05f, enemy.Kind == EnemyKind.Boss ? .84f : .49f);
            if (!pulse) continue;
            // Once per enemy per beat even if six overlapping flames cover it. No
            // bonus meter and no legacy burn flags/extra fire packets.
            if (A.Hit(enemy, contact.Damage, Vector2.Zero, contact.Source, false))
            {
                contact.Heat = MathF.Min(9f, contact.Heat + 3f);
                BurnTicks++;
            }
        }
    }

    private void PullTowardLamp(EnemyState enemy, float dt)
    {
        for (int i = _fields.Count - 1; i >= 0; i--)
        {
            var f = _fields[i];
            if (f.Source != ActionSlot.Flying || f.Age > .95f || f.Wick > 0f) continue;
            var v = f.To - enemy.Pos;
            var len = v.Length();
            if (len <= 20f || len > 173f + enemy.Radius) continue;
            enemy.Pos += (v / len) * MathF.Min(len - 20f, dt * 153f);
            return;
        }
    }

    internal override void Cancel() => _trail = null; // transient input, never an implicit detonation

    internal override void Remove(ActionSlot slot)
    {
        for (int i = _fields.Count - 1; i >= 0; i--)
            if (_fields[i].Source == slot) Drop(_fields[i]);
    }
}
