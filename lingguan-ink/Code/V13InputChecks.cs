using System;
using System.Collections.Generic;
using Godot;
using static LingguanInk.ActionSlot;
using static LingguanInk.V13Gesture;

namespace LingguanInk;

internal static class V13InputChecks
{
    internal static void Run()
    {
        var p = new V13Inputs();
        var batch = new List<V13InputCommand>();
        var n = Vector2.Up; var s = Vector2.Down; var e = Vector2.Right; var w = Vector2.Left;
        const int j = 74, lmb = 1, k = 75, rmb = 2, space = 32, q = 81, keyE = 69;

        // Every drain reuses the same batch so stale commands cannot hide here.
        void Tick(string scenario, params V13InputCommand[] expected)
        {
            p.Drain(w, batch);
            if (batch.Count != expected.Length)
                throw new InvalidOperationException($"V13 input {scenario}: expected {expected.Length} commands, got [{string.Join(", ", batch)}]");
            for (int i = 0; i < batch.Count; i++)
                if (batch[i] != expected[i])
                    throw new InvalidOperationException($"V13 input {scenario} at {i}: expected {expected[i]}, got {batch[i]}");
        }

        p.Edge(Heavy, rmb, true, n);
        Tick("right responds on press", new(Heavy, Press, n), new(Heavy, Held, w));
        p.Edge(Heavy, rmb, true, e);     // key echo / duplicate notification
        p.Edge(Heavy, k, true, e);       // second alias does not recast
        p.Edge(Heavy, rmb, false, s);
        Tick("overlap transfers hold to K", new V13InputCommand(Heavy, Held, w));
        p.Edge(Heavy, k, false, s);
        p.Edge(Heavy, k, false, e);
        Tick("single final release", new V13InputCommand(Heavy, Release, s));
        Tick("no sticky or replayed command");

        // Two complete taps and an overlapping different slot within one tick.
        // The evolving event aim must not be overwritten by the sampled hold aim.
        p.Edge(Light, j, true, s); p.Edge(Dash, space, true, e);
        p.Edge(Light, j, false, n); p.Edge(Light, lmb, true, w);
        p.Edge(Light, lmb, false, e); p.Edge(Flying, keyE, true, n);
        Tick("cross-slot FIFO", new(Light, Press, s), new(Dash, Press, e),
            new(Light, Release, n), new(Light, Press, w), new(Light, Release, e),
            new(Flying, Press, n), new(Dash, Held, w), new(Flying, Held, w));
        Tick("catch-up step has no repeated edges", new(Dash, Held, w), new(Flying, Held, w));

        p.Edge(Ultimate, q, true, n); // observed but never simulated
        p.Boundary();
        Tick("boundary drops pending, held and implicit releases");
        p.Edge(Dash, space, true, e); p.Edge(Ultimate, q, false, s);
        p.Edge(Flying, keyE, false, s); p.Edge(Dash, space, false, s);
        Tick("key echo and releases of blocked bindings are inert");
        p.Edge(Ultimate, q, true, s); p.Edge(Ultimate, q, false, n);
        Tick("first intentional Q after suspension", new(Ultimate, Press, s), new(Ultimate, Release, n));

        // Poll a missed key-up while unfocused, and a different key first pressed
        // inside the paused menu. It must not fire on return to the playfield.
        p.Edge(Light, j, true, n); p.Boundary();
        p.SyncAtBoundary(Light, j, false);
        p.SyncAtBoundary(Heavy, k, true); p.Boundary();
        p.Edge(Heavy, k, true, n); p.Edge(Light, j, true, e);
        Tick("resume snapshot", new(Light, Press, e), new(Light, Held, w));
        // The blocked K must not swallow *new* RMB presses on its alias.
        p.Edge(Heavy, rmb, true, e); p.Edge(Heavy, k, false, n);
        Tick("fresh alias independent of stale binding", new(Heavy, Press, e), new(Light, Held, w), new(Heavy, Held, w));
        p.Edge(Light, j, false, s); p.Edge(Heavy, rmb, false, e);
        Tick("all aliases neutral", new(Light, Release, s), new(Heavy, Release, e));

        // A delayed physics tick may legitimately collect more than an old V1.2
        // batch limit. Never drop a closing edge, even in that synthetic burst.
        for (int i = 0; i < 90; i++) { p.Edge(Light, j, true, e); p.Edge(Light, j, false, n); }
        p.Drain(w, batch);
        if (batch.Count != 180) throw new InvalidOperationException("V13 input: fast taps truncated");
        for (int i = 0; i < batch.Count; i += 2)
            if (batch[i] != new V13InputCommand(Light, Press, e) || batch[i + 1] != new V13InputCommand(Light, Release, n))
                throw new InvalidOperationException($"V13 input fast tap at {i / 2}: edge lost or reordered");
        Tick("burst settling");
    }
}
