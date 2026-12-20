using System.Collections.Generic;
using Godot;

namespace LingguanInk;

internal enum V13Gesture { Press, Held, Release }

internal readonly record struct V13InputCommand(ActionSlot Slot, V13Gesture Gesture, Vector2 Direction);

// Isolated rehearsal input. Event callbacks never cast an action themselves.
// "Down" is per physical binding; the player sees their union as one slot.
internal sealed class V13Inputs
{
    private sealed class Bindings
    {
        internal readonly HashSet<int> Active = new();
        internal readonly HashSet<int> Blocked = new();
    }

    private readonly Bindings[] _slots = { new(), new(), new(), new(), new() };
    private readonly List<V13InputCommand> _edges = new(16);

    // Directions belong to the actual event, not whatever the pointer does before
    // the next physics tick. controlId must distinguish aliases of the same slot.
    internal void Edge(ActionSlot slot, int controlId, bool down, Vector2 direction)
    {
        var s = _slots[(int)slot];
        if (down)
        {
            if (s.Blocked.Contains(controlId) || !s.Active.Add(controlId)) return;
            if (s.Active.Count == 1) _edges.Add(new(slot, V13Gesture.Press, direction));
        }
        else
        {
            if (s.Blocked.Remove(controlId) || !s.Active.Remove(controlId)) return;
            if (s.Active.Count == 0) _edges.Add(new(slot, V13Gesture.Release, direction));
        }
    }

    // Replaces the caller's reusable batch. Call only on an actual gameplay tick.
    // A complete tap contributes both edges and no Held. Held is a per-tick
    // sample for form progression, not another Press or an extra charge payment.
    internal void Drain(Vector2 currentAim, List<V13InputCommand> output)
    {
        output.Clear();
        output.AddRange(_edges);
        _edges.Clear();
        for (int i = 0; i < _slots.Length; i++)
            if (_slots[i].Active.Count != 0)
                output.Add(new((ActionSlot)i, V13Gesture.Held, currentAim));
    }

    // A release would *cast* some forms. Stop progression without emitting it.
    // The caller also cancels any in-flight charge/guard owned by the form.
    internal void Boundary()
    {
        _edges.Clear();
        foreach (var s in _slots)
        {
            s.Blocked.UnionWith(s.Active);
            s.Active.Clear();
        }
    }

    // At entry/resume after Boundary(), sample each binding once. While inactive,
    // key/mouse events may use this instead of Edge. Only real up then fresh down
    // can arm the old binding; focus-lost releases need not have reached the app.
    internal void SyncAtBoundary(ActionSlot slot, int controlId, bool down)
    {
        var s = _slots[(int)slot];
        if (down) s.Blocked.Add(controlId);
        else s.Blocked.Remove(controlId);
    }
}
