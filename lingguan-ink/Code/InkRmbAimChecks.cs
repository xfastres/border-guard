using System;
using System.Linq;
using Godot;

namespace LingguanInk;

internal static class InkRmbAimChecks
{
    private const double Tick = 1.0 / 60.0;

    // RunBatch disables dispatch. Real Godot input levels still feed _Process,
    // and the callback arm also sends each actual InputEvent to the same _Input.
    public static void Run(InkGame game)
    {
        var sim = game.Sim;
        var original = (sim.AutoSlash, sim.AutoHeavy, sim.AutoFlying);
        static void Need(bool ok, string why)
        { if (!ok) throw new InvalidOperationException("INK RMB AIM: " + why); }

        void Send(InputEvent e, bool callback)
        {
            Input.ParseInputEvent(e);
            Input.FlushBufferedEvents();
            if (callback) game._Input(e);
        }
        void KeyLevel(Key key, bool down, bool callback = false)
        {
            using var e = new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down };
            Send(e, callback);
        }
        void RightClick(bool down, bool callback = false)
        {
            var position = game.GetViewport().GetMousePosition();
            using var e = new InputEventMouseButton { ButtonIndex = MouseButton.Right, Pressed = down,
                ButtonMask = down ? MouseButtonMask.Right : 0, Position = position, GlobalPosition = position };
            Send(e, callback);
        }
        void Release()
        {
            RightClick(false);
            foreach (var key in new[] { Key.D, Key.J, Key.K, Key.E }) KeyLevel(key, false);
            game._Process(0);
        }

        try
        {
            foreach (bool callback in new[] { true, false })
            foreach (bool keyboard in new[] { false, true })
            {
                sim.Reset();
                sim.AutoSlash = sim.AutoHeavy = sim.AutoFlying = false;
                sim.World.Enemies.Clear();
                Release();
                var h = sim.World.Hero;
                h.Pos = game.GetGlobalMousePosition() - Vector2.Down * 108f;
                int consumed = sim.ConsumedEdges;
                KeyLevel(Key.D, true);
                KeyLevel(Key.J, true, callback);
                if (keyboard) KeyLevel(Key.K, true, callback);
                else RightClick(true, callback);
                KeyLevel(Key.E, true, callback);
                Need(sim.PendingEdges == (callback ? 3 : 0), "unexpected event/poll capture");
                game._Process(Tick);
                var w = sim.World.Waves.Single(x => !x.Automatic);
                Need(w.Dir.Dot(keyboard ? Vector2.Right : Vector2.Down) > .995f, "J/WASD contaminated RMB, or keyboard K was redirected");
                Need(sim.ConsumedEdges - consumed == 3 && sim.Meter.Casts[(int)HitSource.Heavy] == 1,
                    "simultaneous J/E was lost, or event and poll duplicated heavy");
                Need(sim.World.FlyingSwords.Count > 0 &&
                    sim.World.FlyingSwords.Aggregate(Vector2.Zero, (sum, blade) => sum + blade.Vel.Normalized()).Normalized().Dot(Vector2.Right) > .98f,
                    "the simultaneous keyboard E no longer points along WASD");
            }
            GD.Print("INK RMB AIM PASS event + poll, cursor RMB, directional K/E, three independent edges");
        }
        finally
        {
            Release();
            (sim.AutoSlash, sim.AutoHeavy, sim.AutoFlying) = original;
        }
    }
}
