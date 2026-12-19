using System;

namespace LingguanInk;

internal static class V12SessionChecks
{
    internal static void Run()
    {
        var clock = new V12SessionClock();
        Check(!clock.FinishWave() && !clock.Settle(false) && clock.Begin() && !clock.Begin(), "ready entry is one-shot");
        for (int i = 0; i < 600; i++) clock.FixedCombatTick();
        Check(clock.FinishWave() && !clock.FinishWave() && clock.CompletedWaves == 1, "wave credit is one-shot");
        Check(!clock.Settle(true) && !clock.Settle(false), "no withdrawal from safe phase");
        for (int i = 0; i < V12SessionClock.Hz * 40; i++) clock.FixedRestTick(true);
        Check(clock.RestTicks == V12SessionClock.RestDuration && !clock.Continue(true), "research freezes break clock");
        for (int i = 0; i < 137; i++) clock.FixedRestTick(false);
        var resumed = V12SessionClock.Restore(clock.CompletedWaves, clock.CombatTicks, clock.RestTicks);
        Check(resumed.CanSave && resumed.RestTicks == 1663 && resumed.CombatTicks == 600, "safe point restores remaining break");
        for (int i = 0; i < 1663; i++) resumed.FixedRestTick(false);
        Check(resumed.RestExpired && resumed.Continue(false) && !resumed.CanSave && !resumed.Continue(false), "expiry transition only once");
        Check(resumed.Settle(false) && resumed.CompletedWaves == 1 && !resumed.Settle(true), "defeat retains completed-wave count");
        Check(clock.Continue(false) && clock.Settle(true) && clock.CompletedWaves == 2, "victory credits final wave once");
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("V1.2 session: " + message);
    }
}
