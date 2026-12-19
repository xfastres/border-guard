using System;

namespace LingguanInk;

internal enum V12Phase { Ready, Fighting, Resting, Defeat, Victory }

// Single owner for the run state. Simulation and UI can request a transition, never set a phase.
internal sealed class V12SessionClock
{
    internal const int Hz = 60;
    internal const int RestDuration = 30 * Hz;
    internal V12Phase Phase { get; private set; } = V12Phase.Ready;
    internal int RestTicks { get; private set; }
    internal int CombatTicks { get; private set; }
    internal int CompletedWaves { get; private set; }
    internal bool CanSave => Phase == V12Phase.Resting;
    internal bool RestExpired => CanSave && RestTicks == 0;

    internal bool Begin()
    {
        if (Phase != V12Phase.Ready) return false;
        Phase = V12Phase.Fighting;
        return true;
    }

    internal void FixedCombatTick()
    {
        if (Phase == V12Phase.Fighting) CombatTicks++;
    }

    internal void FixedRestTick(bool researching)
    {
        if (CanSave && !researching && RestTicks > 0) RestTicks--;
    }

    internal bool FinishWave()
    {
        if (Phase != V12Phase.Fighting) return false;
        CompletedWaves++;
        Phase = V12Phase.Resting;
        RestTicks = RestDuration;
        return true;
    }

    internal bool Continue(bool researching)
    {
        if (!CanSave || researching) return false;
        Phase = V12Phase.Fighting;
        RestTicks = 0;
        return true;
    }

    internal bool Settle(bool won)
    {
        if (Phase != V12Phase.Fighting) return false;
        if (won) CompletedWaves++;
        Phase = won ? V12Phase.Victory : V12Phase.Defeat;
        return true;
    }

    internal static V12SessionClock Restore(int waves, int combatTicks, int restTicks)
    {
        if (waves < 1 || combatTicks < waves || restTicks < 0 || restTicks > RestDuration)
            throw new ArgumentOutOfRangeException(nameof(waves), "Invalid wave-boundary clock");
        return new V12SessionClock
        {
            Phase = V12Phase.Resting, CompletedWaves = waves, CombatTicks = combatTicks, RestTicks = restTicks
        };
    }
}
