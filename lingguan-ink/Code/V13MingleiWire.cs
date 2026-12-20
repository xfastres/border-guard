using System.Collections.Generic;
using Godot;

namespace LingguanInk;

// An oriented finite segment, not a periodically damaging capsule. A body must
// pass from one side to the other. Both endpoints of a fast step can be far away.
internal sealed class V13MingleiWire
{
    internal bool Charged { get; set; }
    internal readonly record struct Stake(int Serial, Vector2 Pos, ActionSlot Source);
    internal readonly Stake From, To;
    private readonly Vector2 _axis;
    private readonly float _length;
    private readonly Dictionary<int, Track> _foes = new();
    private readonly List<int> _expired = new();
    private struct Track
    {
        internal Vector2 Previous;
        internal int ArmedSide, Seen;
        internal bool Touched;
    }

    internal V13MingleiWire(Stake from, Stake to)
    {
        From = from; To = to;
        Vector2 span = to.Pos - from.Pos;
        _length = span.Length();
        _axis = _length > .001f ? span / _length : Vector2.Zero;
    }

    internal bool Observe(int id, Vector2 current, int tick)
    {
        float y = _axis.Cross(current - From.Pos);
        int side = y > 3 ? 1 : y < -3 ? -1 : 0; // hysteresis for bodies resting on the wire
        if (!_foes.TryGetValue(id, out var t))
        {
            _foes[id] = new Track { Previous = current, ArmedSide = side, Seen = tick };
            return false; // spawning on the wire is not a crossing
        }
        float y0 = _axis.Cross(t.Previous - From.Pos);
        if (_length > 0 && ((y0 <= 0 && y >= 0) || (y0 >= 0 && y <= 0)))
        {
            float delta = y0 - y;
            if (Mathf.Abs(delta) > .00001f)
            {
                float along = _axis.Dot(t.Previous.Lerp(current, y0 / delta) - From.Pos);
                t.Touched |= along >= 0 && along <= _length;
            }
            else // travel along the actual finite segment before exiting on either side
            {
                float a = _axis.Dot(t.Previous - From.Pos), b = _axis.Dot(current - From.Pos);
                t.Touched |= Mathf.Max(a, b) >= 0 && Mathf.Min(a, b) <= _length;
            }
        }
        bool crossed = side != 0 && t.ArmedSide != 0 && side != t.ArmedSide && t.Touched;
        if (side != 0) { t.ArmedSide = side; t.Touched = false; }
        t.Previous = current; t.Seen = tick; _foes[id] = t;
        return crossed;
    }

    internal void Prune(int tick)
    {
        _expired.Clear();
        foreach (var pair in _foes)
            if (pair.Value.Seen != tick) _expired.Add(pair.Key);
        foreach (int id in _expired) _foes.Remove(id);
    }

    internal float DistanceSquared(Vector2 point)
    {
        float x = Mathf.Clamp(_axis.Dot(point - From.Pos), 0, _length);
        return (point - (From.Pos + _axis * x)).LengthSquared();
    }
}
