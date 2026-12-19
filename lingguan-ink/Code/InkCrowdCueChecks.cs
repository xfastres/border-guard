using System;
using System.Linq;
using Godot;

namespace LingguanInk;

internal static class InkCrowdCueChecks
{
    internal static void Run()
    {
        static void Need(bool ok, string detail)
        {
            if (!ok) throw new InvalidOperationException("INK CROWD AUDIO: " + detail);
        }
        var a = new CombatWorld();
        string[] scheduled = [ "boss", "thunder", "dash", "xp", "heavy", ..Enumerable.Repeat("swish", 21), "xp", "thunder" ];
        foreach (string sound in scheduled) a.EmitAudio(sound);
        a.EmitAudio("kill_heavy");
        a.EmitAudio("kill_heavy");  // Do not take a second slot for the same ending.
        Need(a.AudioEvents.Count==28 && a.AudioEvents.Take(27).SequenceEqual(scheduled.Take(27))
            && a.AudioEvents.Last()=="kill_heavy", "did not preserve one ending after rejecting redundant thunder");
        a.AudioEvents.Clear();
        foreach (string sound in Enumerable.Repeat("heavy", 26).Prepend("xp").Prepend("thunder")) a.EmitAudio(sound);
        a.EmitAudio("kill_heavy");
        Need(a.AudioEvents.Count==28 && !a.AudioEvents.Contains("kill_heavy"),
            "new ending evicted a primary sound despite no eligible duplicate");
        a.AudioEvents.Clear();
        foreach (string sound in new[] { "thunder", "boss", "thunder", "kill_heavy" }) a.EmitAudio(sound);
        Need(a.AudioEvents.SequenceEqual(["thunder","boss","thunder","kill_heavy"]),
            "unsaturated playback order changed");
        GD.Print("INK CROWD AUDIO PASS cap=28 ending=1 first-warning/order kept");
    }
}
