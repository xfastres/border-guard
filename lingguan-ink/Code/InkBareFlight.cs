using System;
using Godot;

namespace LingguanInk;

public sealed partial class CombatSimulation
{
    private const int BareFlightPaidBudget = 2;
    private const float BareFlightHalfWidth = 12f;

    // One swept blade holds its release direction. Attempted IDs dedupe contacts;
    // only HP actually removed spends one of the two paid contacts.
    private bool StepBareFlight(FlyingSwordState sw, float dt)
    {
        sw.Age += dt;
        Vector2 from = sw.Pos;
        float step = sw.Vel.Length() * dt;
        Vector2 axis = Vector2.FromAngle(sw.Angle);
        sw.Pos += sw.Vel * dt;
        for (int i = sw.Trail.Length - 1; i >= 1; i--) sw.Trail[i] = sw.Trail[i - 1];
        sw.Trail[0] = sw.Pos;

        while (sw.PiercesLeft > 0)
        {
            EnemyState? next = null;
            float first = float.PositiveInfinity;
            foreach (var enemy in World.Enemies)
            {
                if (enemy.Dead || enemy.Hp <= 0f || sw.HitIds.Contains(enemy.Id)) continue;
                Vector2 offset = enemy.Pos - from;
                float along = offset.Dot(axis);
                float side = offset.Cross(axis);
                float radius = BareFlightHalfWidth + enemy.Radius;
                if (side * side > radius * radius) continue;
                float pad = MathF.Sqrt(MathF.Max(0f, radius * radius - side * side));
                float entry = along - pad;
                if (entry > step || along + pad < 0f) continue;
                float t = MathF.Max(0f, entry);
                // The first body along the swept segment wins, with a stable tie break.
                if (t < first || (t == first && next != null && enemy.Id < next.Id))
                {
                    next = enemy;
                    first = t;
                }
            }
            if (next == null) break;

            sw.HitIds.Add(next.Id);
            float hp = next.Hp;
            int oldBudget = sw.PiercesLeft;
            DamageEnemy(next, sw.Damage, axis * 170f, sw.Angle, EdgeCard, grantIntent: true,
                triggerChain: false, source: HitSource.Flying, automatic: sw.Automatic);
            if (next.Hp < hp)
            {
                sw.PiercesLeft--;
                if (oldBudget == BareFlightPaidBudget && !_presentationCrit) World.EmitAudio("hit");
            }
        }

        if (sw.PiercesLeft > 0 && sw.Age < sw.Duration) return false;
        sw.Volley.Finish(sw.PiercesLeft < BareFlightPaidBudget, Meter, HitSource.Flying);
        return true;
    }
}
