using Godot;

namespace LingguanInk;

/// 断岳 has no deployed objects or ammunition. A charge is an input lifetime, not a
/// queued attack: only its matching release can cut. A guard is a one-use hit window.
internal sealed partial class V13Duanyue(V13Arena arena) : V13Form(arena)
{
    private const float Windup = .72f;
    private const float GuardWindow = .30f;
    private bool _charging;
    private float _wind, _guard;
    private Vector2 _facing = Vector2.Right;

    internal float ChargeRatio => _charging ? Mathf.Clamp(_wind / Windup, 0f, 1f) : 0f;
    internal bool Charging => _charging;
    internal bool Guarding => _guard > 0f;
    internal float WalkScale => _charging ? .32f : Guarding ? .60f : 1f;
    internal int ChargesReleased { get; private set; }
    internal int Parries { get; private set; }

    internal override bool Act(ActionSlot slot, V13Gesture edge, Vector2 dir)
    {
        var aim = dir.LengthSquared() > .0001f ? dir.Normalized() : _facing;
        if (slot == ActionSlot.Light)
        {
            if (edge == V13Gesture.Held)
            {
                if (_charging) _facing = aim;
                return false; // Held can never start or release an old charge.
            }
            if (edge == V13Gesture.Release)
            {
                if (!_charging) return false;
                var power = ChargeRatio;
                StopCharge();
                _facing = aim;
                float range = 100f + 118f * power, half = .80f + .62f * power;
                A.Lock(slot, .18f + .14f * power);
                var origin = A.Hero.Pos;
                A.Pose(aim, .11f + power * .10f);
                A.Cut(origin, aim, range, half, 35f + power * 95f, slot);
                SweepOutline(origin, aim, range, half, 3f + power * 5f, .13f + power * .07f);
                ChargesReleased++;
                return true;
            }
            if (edge != V13Gesture.Press || _charging || Guarding || !A.Ready(slot)) return false;
            _charging = true;
            _wind = 0;
            _facing = aim;
            return true;
        }

        if (edge != V13Gesture.Press) return false;
        if (slot == ActionSlot.Heavy)
        {
            if (!A.Ready(slot) || Guarding) return false;
            StopCharge();
            _guard = GuardWindow;
            _facing = aim;
            A.Lock(slot, .72f);
            A.Pose(aim, .13f);
            return true;
        }
        if (slot == ActionSlot.Dash)
        {
            // Dispatch has already granted the shared, free base dash; never move,
            // spend, or arm a second dodge here. An evade always breaks the stance.
            BreakStance();
            if (!A.ModeB) BeginDashTrace();
            return !A.ModeB;
        }
        return !A.ModeB && Advanced(slot, aim);
    }

    internal override void Tick(float dt)
    {
        // Simulation time only. Replayed software stalls cannot advance a charge by
        // wall time (input loss/focus/pause use Cancel instead of forged Release).
        dt = Mathf.Clamp(dt, 0f, 1f / 60f);
        _guard = Mathf.Max(0f, _guard - dt);
        if (_charging) _wind = Mathf.Min(Windup, _wind + dt);
        if (!A.ModeB) AdvanceDashTrace();
    }

    internal override void Draw(CanvasItem canvas, bool mono)
    {
        var pos = A.Hero.Pos;
        var blade = mono ? Colors.White : new Color(1f, .84f, .64f);
        if (Guarding)
        {
            // The live outline follows the body and vanishes immediately on a
            // parry, cancellation or expiry (not a stale independently timed ring).
            canvas.DrawArc(pos, 32f, 0f, Mathf.Tau, 26, blade, 2.4f, true);
            var side = _facing.Orthogonal() * 15f;
            var grip = pos + _facing * 16f;
            canvas.DrawLine(grip - side, grip + side, blade, 4f, true);
        }
        else if (_charging)
        {
            var back = _facing.Rotated(-.95f - 1.65f * ChargeRatio);
            var hand = pos + _facing * 10f;
            canvas.DrawLine(hand, hand + back * (27f + 22f * ChargeRatio), blade, 4f, true);
        }
    }

    internal override bool Block(V12Hazard hazard, Vector2 push, float amount)
    {
        if (!Guarding || !(amount > 0f) || !IsCommitted(hazard)) return false;
        _guard = 0f; // Claim this window before any hit or secondary callback.
        Parries++;
        A.Guard(.22f); // Only after actual contact; one charging body can sweep consecutive ticks.
        var toward = push.LengthSquared() > .0001f ? -push.Normalized() : _facing;
        const float reach = 158f;
        A.Pose(toward, .17f);
        A.Cut(A.Hero.Pos, toward, reach, Mathf.Pi, 88f, ActionSlot.Heavy);
        A.Ring(A.Hero.Pos, reach, .20f, V13School.Duanyue);
        return true;
    }

    private static bool IsCommitted(V12Hazard hazard) =>
        hazard is V12Hazard.Charge or V12Hazard.GroundSlam or V12Hazard.Volley or V12Hazard.Archer;

    private void StopCharge() { _charging = false; _wind = 0f; }

    private void SweepOutline(Vector2 origin, Vector2 dir, float range, float half, float width, float life)
    {
        var from = origin + dir.Rotated(-half) * range;
        A.Stroke(origin, from, 2.5f, life);
        for (int i = 1; i <= 10; i++)
        {
            var to = origin + dir.Rotated(-half + i * (2f * half / 10f)) * range;
            A.Stroke(from, to, width, life);
            from = to;
        }
        A.Stroke(from, origin, 2.5f, life);
    }

    internal void BreakStance()
    {
        StopCharge();
        _guard = 0f;
    }

    internal override void Cancel()
    {
        BreakStance();
        EndDashTrace();
    }

    internal override void Remove(ActionSlot slot)
    {
        if (slot == ActionSlot.Light) StopCharge();
        if (slot == ActionSlot.Heavy) _guard = 0f;
        if (slot == ActionSlot.Dash) EndDashTrace();
    }
}
