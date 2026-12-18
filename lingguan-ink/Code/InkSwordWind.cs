using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

public sealed partial class CombatSimulation
{
    private float _windLastPaidLightUntil, _windPaidPairUntil, _windAutoHoldUntil;
    private bool _windAutoReservedThisCharge;

    private readonly Dictionary<WaveProjectile, float> _windRadii = new();
    private readonly Dictionary<DissolvingCorpse, Vector2> _windCorpseDrifts = new();
    private readonly Dictionary<int, (Vector2 Dir, float Until)> _windActorDrifts = new();

    // A read-only render seam; only tagged projectiles and actual world-space motion are visible here.
    internal bool IsSwordWind(WaveProjectile wave) => _windRadii.ContainsKey(wave);
    internal event Action<Vector2, Vector2>? WindActorFootMoved;
    internal event Action<Vector2, Vector2>? WindCorpseFootMoved;

    private bool HasReadyHeavyCharge =>
        !World.GameOver && !World.Victory && World.Hero.Hp > 0f && World.Hero.HeavyCooldown <= 0f;

    // A paid pair is evidence for the next legal manual K, not an extra resource.
    internal bool SwordWindReady => HasReadyHeavyCharge && _windPaidPairUntil > World.ElapsedTime;
    private bool SwordWindAutoProtected => HasReadyHeavyCharge && _windAutoHoldUntil > World.ElapsedTime;

    private bool CanAwaitSwordWindFourth(bool automatic) =>
        !automatic && !_windAutoReservedThisCharge && HasReadyHeavyCharge && _windLastPaidLightUntil > World.ElapsedTime;

    private void ObserveSwordWindLight(bool automatic, bool paid)
    {
        if (automatic || !paid)
        {
            _windLastPaidLightUntil = _windPaidPairUntil = 0f;
            return;
        }
        float now = World.ElapsedTime;
        float ends = now + World.Hero.ComboResetTimer;
        bool paidPair = _windLastPaidLightUntil > now;
        _windPaidPairUntil = paidPair ? ends : 0f;
        // Two paid Js can form while K cools. Protect auto-ownership only on a ready
        // charge, once until actually spent; continued manual J never renews that hold.
        if (paidPair && !_windAutoReservedThisCharge && HasReadyHeavyCharge)
        {
            _windAutoReservedThisCharge = true;
            _windAutoHoldUntil = ends;
        }
        _windLastPaidLightUntil = ends;
    }

    private void ClearSwordWindCharge()
    {
        _windLastPaidLightUntil = _windPaidPairUntil = _windAutoHoldUntil = 0f;
        _windAutoReservedThisCharge = false;
    }

    private void ResetSwordWind()
    {
        ClearSwordWindCharge();
        _windRadii.Clear();
        _windActorDrifts.Clear();
        _windCorpseDrifts.Clear();
    }

    private void TagSwordWind(Volley volley)
    {
        foreach (var wave in World.Waves)
        {
            if (!ReferenceEquals(wave.Volley, volley)) continue;
            wave.Pos += wave.Dir * 38f;
            wave.Speed = 630f;
            wave.Duration = .56f;
            _windRadii[wave] = wave.Radius;
            wave.Radius *= .88f;
        }
    }

    private void GrowSwordWind(WaveProjectile wave)
    {
        if (_windRadii.TryGetValue(wave, out float radius))
            wave.Radius = radius * Mathf.Lerp(.88f, 1.23f, Mathf.Clamp(wave.Age / .30f, 0f, 1f));
    }

    private static Vector2 SwordWindPush(WaveProjectile wave, EnemyState enemy)
    {
        if (enemy.Kind != EnemyKind.Wisp || enemy.TelegraphTimer > 0f || enemy.ChargeTimer > 0f) return wave.Dir;
        var offset = enemy.Pos - wave.Pos;
        var side = offset - wave.Dir * offset.Dot(wave.Dir);
        return (wave.Dir - side.Normalized() * .42f).Normalized();
    }

    private void TrackSwordWindHit(EnemyState enemy, float before, Vector2 dir)
    {
        if (enemy.Hp < before && enemy.Hp > 0f && !enemy.Dead && enemy.Kind == EnemyKind.Wisp &&
            enemy.TelegraphTimer <= 0f && enemy.ChargeTimer <= 0f)
            _windActorDrifts[enemy.Id] = (dir, World.ElapsedTime + .22f);
    }

    private void ReportWindActorStep(EnemyState enemy, Vector2 from)
    {
        if (!_windActorDrifts.TryGetValue(enemy.Id, out var drift)) return;
        if (World.ElapsedTime > drift.Until)
        {
            _windActorDrifts.Remove(enemy.Id);
            return;
        }
        var delta = enemy.Pos - from;
        if (delta.Dot(drift.Dir) > .8f) WindActorFootMoved?.Invoke(enemy.Pos, delta);
    }

    private void MoveWindCorpse(DissolvingCorpse corpse, Vector2 from, float dt)
    {
        if (!_windCorpseDrifts.TryGetValue(corpse, out var dir)) return;
        // This terminal body is presentation-only; do not claim it as a live pull.
        corpse.Pos += dir * (205f * dt * Mathf.Max(0f, 1f - corpse.Age / .22f));
        var delta = corpse.Pos - from;
        if (delta.Dot(dir) > .15f) WindCorpseFootMoved?.Invoke(corpse.Pos, delta);
    }
}
