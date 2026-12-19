using Godot;
namespace LingguanInk;

internal sealed record V12LanternSave(float? StanceX, float? StanceY, float NextBreath)
{
    internal bool ValidAt(float elapsed) =>
        StanceX.HasValue == StanceY.HasValue &&
        (!StanceX.HasValue || (float.IsFinite(StanceX.Value) && float.IsFinite(StanceY!.Value))) &&
        float.IsFinite(NextBreath) && NextBreath >= 0 && NextBreath <= elapsed + .361f;
}

public sealed partial class CombatSimulation
{
    // Recovery is earned by meeting the visible bloom, not by the kill's ownership.
    // Hold one lamp for steady healing, or cross into the next group for burst healing.
    // Neither condition queries a key, FX, RNG, damage dealt or the number of enemies.
    private Vector2? _lastBloomStance;
    private float _nextLampBreath;
    private const float NewStanceDistance = 72f;

    internal V12LanternSave V12CaptureLanternSustain() =>
        new(_lastBloomStance?.X, _lastBloomStance?.Y, _nextLampBreath);

    internal void V12RestoreLanternSustain(V12LanternSave? state)
    {
        _lastBloomStance = state is { StanceX:float x, StanceY:float y } ? new Vector2(x,y) : null;
        _nextLampBreath = state?.NextBreath ?? 0;
    }

    private void ResetLanternSustain()
    {
        _lastBloomStance = null;
        _nextLampBreath = 0f;
        ResetLanternTrialSelection();
    }

    private void ClaimLanternBloom(Vector2 center, float radius)
    {
        var hero = World.Hero;
        if (hero.Hp <= 0 || hero.Hp >= hero.MaxHp ||
            hero.Pos.DistanceSquaredTo(center) > radius * radius) return;
        if (_lastBloomStance is Vector2 stance &&
            hero.Pos.DistanceSquaredTo(stance) < NewStanceDistance * NewStanceDistance) return;
        _lastBloomStance = hero.Pos;
        hero.Hp = Mathf.Min(hero.MaxHp, hero.Hp + 4f);
    }

    private void BreatheInsideLamp(FireRingState lamp)
    {
        var hero = World.Hero;
        if (!lamp.HealHeroInside || hero.Hp <= 0 || hero.Hp >= hero.MaxHp ||
            World.ElapsedTime < _nextLampBreath ||
            hero.Pos.DistanceSquaredTo(lamp.Pos) > lamp.Radius * lamp.Radius) return;
        // One normal lamp pulse even when several independent damaging fields overlap.
        // ElapsedTime advances only with active combat, not while paused or in hitstop.
        _nextLampBreath = World.ElapsedTime + .36f;
        hero.Hp = Mathf.Min(hero.MaxHp, hero.Hp + 2.5f);
    }
}
