using Godot;

namespace LingguanInk;

internal enum LanternTrialForm { Legacy, Hold, Relay }

public sealed partial class CombatSimulation
{
    internal const int LanternTrialCard = 8;
    private const float LanternWardRadius = 76f;
    private const float LanternResonanceDelay = .45f;
    private const float RelayTravel = 72f;
    internal bool LanternTrialEnabled { get; private set; }
    internal LanternTrialForm SelectedLanternTrial { get; private set; }
    internal int LanternTrialPaidEchoes { get; private set; }
    internal int LanternTrialPaidChains { get; private set; }

    internal void EnableLanternEvolutionTrial() => LanternTrialEnabled = !Lab;

    internal bool CanSelectLanternTrial => LanternTrialEnabled && GrowthActive && World.ManualOpen
        && !World.GameOver && !World.Victory && World.Manual.IsEvolved(LanternTrialCard);

    internal bool TrySelectLanternTrial(LanternTrialForm form)
    {
        if (!CanSelectLanternTrial || form is not (LanternTrialForm.Hold or LanternTrialForm.Relay))
            return false;
        SelectedLanternTrial = form;
        return true;
    }

    private void ResetLanternTrialSelection()
    {
        SelectedLanternTrial = LanternTrialForm.Legacy;
        LanternTrialPaidEchoes = LanternTrialPaidChains = 0;
    }

    private void QueueWickEvolution(LanternTrialForm form, Vector2 lamp, float damageBudget, bool automatic)
    {
        Vector2 lightingStance = World.Hero.Pos;
        Schedule(LanternResonanceDelay, () =>
        {
            if (World.GameOver || World.Victory) return;
            Vector2 stance = World.Hero.Pos;
            bool inside = stance.DistanceSquaredTo(lamp) <= LanternWardRadius * LanternWardRadius;
            int paid = 0;
            if (form == LanternTrialForm.Hold)
            {
                if (!inside || AdjacentCardTarget(lamp, -1, LanternWardRadius) is not EnemyState foe)
                    return;
                PayHit(lamp, foe, damageBudget);
            }
            else
            {
                if (inside || stance.DistanceSquaredTo(lightingStance) < RelayTravel * RelayTravel ||
                    AdjacentCardTarget(stance, -1, 144f) is not EnemyState first)
                    return;
                Vector2 point = first.Pos;
                EnemyState? next = AdjacentCardTarget(point, first.Id, 112f);
                if (next == null) PayHit(stance, first, damageBudget);
                else
                {
                    // Two contacts share the same evolved follow-up budget as a single contact.
                    PayHit(stance, first, damageBudget * .6f);
                    PayHit(point, next, damageBudget * .4f);
                }
            }
            if (paid != 0) LanternTrialPaidEchoes++;
            if (paid == 2) LanternTrialPaidChains++;

            void PayHit(Vector2 origin, EnemyState target, float power)
            {
                if (World.GameOver || World.Victory || target.Dead) return; // earlier contact may have triggered a real burning death chain
                float hp = target.Hp;
                CardStrike(SwordSchool.Lantern, origin, target, power, automatic);
                if (target.Hp < hp) paid++;
            }
        });
    }
}
