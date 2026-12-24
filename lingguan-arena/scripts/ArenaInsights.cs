using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace LingguanInk.NodeGame;

/// <summary>Unexplained interactions between moves, cards and enemies. Each one is recorded the first time it happens.</summary>
public partial class ArenaGame
{
    private ArenaRecord _record = null!;
    private readonly List<string> _newInsights = new();
    private Vector2 _vortexPos;
    private float _vortexTimer, _echoTimer;
    private Vector2 _echoDir;
    private float _echoRadius;
    private int _swingHits;

    private void ResetInsights()
    {
        _newInsights.Clear();
        _vortexTimer = _echoTimer = 0f;
    }

    private void Discover(string id)
    {
        if (!_record.Insights.Add(id)) return;
        _newInsights.Add(id);
        _record.Save();
        ShowBanner($"悟 · {InsightBook.Get(id).Name}", new Color(.72f, .96f, .88f), 2.4f);
        PlaySfx("chime");
    }

    /// <summary>Lining enemies up is the main way to earn the ultimate, so where you stand decides how often it comes.</summary>
    private void OnSwingLanded(Vector2 dir)
    {
        if (_swingHits >= 2) _intent = MathF.Min(100f, _intent + MathF.Min(4f, (_swingHits - 1) * 0.45f));
        if (_swingHits >= 8)
        {
            _intent = MathF.Min(100f, _intent + 2f);
            AddJuice(0.05f, 5f);
            Discover("pierce");
        }
    }

    private void UpdateInsightTimers(float dt)
    {
        _vortexTimer = MathF.Max(0f, _vortexTimer - dt);
        if (_echoTimer <= 0f) return;
        _echoTimer -= dt;
        if (_echoTimer > 0f) return;
        SpawnSlash(_player.GlobalPosition + _echoDir * 30f, _echoDir.Angle(), _echoRadius, 0.26f, Spec.Glow, -_swingSign, aspectX: 1.2f);
        HitArc(_player.GlobalPosition, _echoDir, _echoRadius, 1.3f, 34f + _level * 4f, Spec.Glow, 180f, null, poiseDmg: 2.6f);
        Discover("echo");
    }

    private void FinisherInsights(Vector2 dir, float radius)
    {
        if (_manual.BaseFormRank >= 2 && _manual.EffectiveRank("finisher_burst") > 0)
        {
            _echoTimer = 0.24f;
            _echoDir = dir;
            _echoRadius = radius * 1.2f;
        }
        if (_manual.EffectiveRank("finisher_burst") > 0 && _manual.EffectiveRank("eng_thunder_arc") > 0)
        {
            int strikes = 0;
            foreach (var e in _enemies)
            {
                if (!e.Active || e.ThunderTimer <= 0f || strikes >= 3) continue;
                if (e.GlobalPosition.DistanceTo(_player.GlobalPosition) > radius + 60f) continue;
                strikes++;
                StrikeSkyLightning(e.GlobalPosition, 92f, 44f + _level * 5f);
            }
            if (strikes > 0) Discover("thunder_end");
        }
    }

    private void GrazeInsights()
    {
        if (_manual.EffectiveRank("graze_riposte") <= 0) return;
        if (_manual.EffectiveRank("eng_frost_shatter") > 0)
        {
            HitCircle(_player.GlobalPosition, 170f, 12f + _level * 2f, new Color(.70f, .94f, 1f), 60f, false, onHit: e => e.ApplyFrost(1.2f));
            SpawnInkVfx("fx_frost_burst", _player.GlobalPosition, 170f);
            Discover("frost_step");
        }
        if (_manual.EffectiveRank("eng_sword_orbit") > 0)
        {
            int called = 0;
            foreach (var s in _swords) if (s.Active && !s.Recalled) { s.RecallNow(); called++; }
            if (called > 0) Discover("sword_heart");
        }
    }

    private void TryCollapse()
    {
        if (_vortexTimer <= 0f || (_manual.EffectiveRank("skill_e_vortex") <= 0 && _vortexSlotRank <= 0) || _manual.EffectiveRank("detonate_chain") <= 0) return;
        _vortexTimer = 0f;
        float r = 250f * SizeMult;
        foreach (var e in _enemies)
            if (e.Active && e.IsMinion && e.GlobalPosition.DistanceTo(_vortexPos) <= r) e.GlobalPosition = e.GlobalPosition.Lerp(_vortexPos, 0.7f);
        SpawnInkVfx("fx_vortex", _vortexPos, r);
        SpawnInkVfx("fx_detonate", _vortexPos, r);
        HitCircle(_vortexPos, r, 150f + _level * 14f, new Color(1f, .80f, .50f), 60f, true, poiseDmg: 5f);
        AddJuice(0.05f, 8f);
        Discover("collapse");
    }

    private void LanternInsight(Vector2 pos)
    {
        if (_manual.EffectiveRank("execute_bloom") <= 0 || _manual.EffectiveRank("eng_fire_sea") <= 0) return;
        SpawnFirePool(pos, 120f, 4.5f, 24f + _level * 3f, pulls: true);
        Discover("ghost_fire");
    }

    private void ShatterInsight(Vector2 pos)
    {
        if (_manual.EffectiveRank("eng_cleave_wave") <= 0 || _manual.EffectiveRank("eng_frost_shatter") <= 0) return;
        for (int i = 0; i < 4; i++)
            SpawnSingleSword(pos, Vector2.FromAngle(i * Mathf.Pi * 0.5f + pos.X), 900f, 300f, 30f + _level * 3f, 0.8f, new Color(.66f, .90f, 1f));
        Discover("ice_blade");
    }

    /// <summary>A charging ox general tramples whatever stands in the way.</summary>
    private void RamThroughCrowd(EnemyActor rammer)
    {
        foreach (var e in _enemies)
        {
            if (!e.Active || !e.IsMinion || e.EnemyId == rammer.EnemyId || e.Archetype == EnemyArchetype.IronCharger) continue;
            if (e.GlobalPosition.DistanceTo(rammer.GlobalPosition) > rammer.Radius + e.Radius + 6f) continue;
            DamageEnemy(e, 260f, rammer.ActionDir.Orthogonal(), 300f, new Color(1f, .52f, .36f), true, null);
            if (!e.Active) Discover("ram");
        }
    }

    private Insight? PickRumor()
    {
        var hidden = InsightBook.All.Where(i => !_record.Insights.Contains(i.Id)).ToList();
        // Prefer something the player can actually try with the swords already unlocked.
        var open = hidden.Where(i => i.Needs.All(CardUnlocked)).ToList();
        if (open.Count == 0) return hidden.Count > 0 ? hidden[0] : null;
        return open[_rng.Next(Math.Min(3, open.Count))];
    }

    private string CodexText()
    {
        var lines = InsightBook.All.Select(i => _record.Insights.Contains(i.Id) ? $"◆ {i.Name}　{i.Truth}" : $"◇ ？？？　传闻：{i.Rumor}");
        return string.Join("\n", lines);
    }

    private bool CardUnlocked(string id) => id switch
    {
        "eng_thunder_arc" or "ks_thunder_swords" => _record.Has(SwordStyle.Thunder),
        "eng_fire_sea" => _record.Has(SwordStyle.Inferno),
        "eng_frost_shatter" or "ks_steam_lotus" or "ks_absolute_zero" => _record.Has(SwordStyle.Frost),
        _ => true
    };
}