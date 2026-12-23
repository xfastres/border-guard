using System;
using Godot;

namespace LingguanInk.NodeGame;

/// <summary>Who arrives, when, and from where. Kept apart from combat so pacing can be tuned on its own.</summary>
public partial class ArenaGame
{
    public const float BossTime = 150f;

    // time (s) -> enemies the field is topped up to
    private static readonly (float At, float Count)[] Crowd =
        [(0f, 14f), (20f, 26f), (50f, 42f), (105f, 58f), (135f, 78f), (150f, 90f)];
    private static readonly (float At, int Count)[] Encirclements = [(32f, 20), (80f, 26), (124f, 32)];

    private int _tier;
    private int _encircleNext;
    private int _bossPhaseSeen;

    // Extra bodies should increase pressure without buying extra levels or healing.
    private float CrowdScale => _tier == 0 ? 1f : 1.12f + _tier * 0.06f;
    private int EliteCount => _tier >= 3 ? 2 : 1;

    private float EnemyHpMult(EnemyArchetype kind)
    {
        float m = MathF.Min(_elapsed, BossTime + 40f) / 60f;
        // Keep the duel short. Higher tiers already shorten tells and add attackers.
        float tierBonus = kind == EnemyArchetype.Boss ? 0.025f : 0.12f;
        return (1f + m * 0.55f + m * m * 0.22f) * (1f + _tier * tierBonus);
    }

    private float DamageTakenMult => (0.78f + MathF.Min(_elapsed, BossTime) / 60f * 0.13f) * (1f + 0.055f * _tier + (_tier >= 5 ? 0.35f : 0f));

    private void ResetDirector()
    {
        _spawnTimer = 0f;
        _encircleNext = 0;
        _bossPhaseSeen = 1;
        _elite1Spawned = _elite2Spawned = _bloodMoonAnnounced = _bossSpawned = false;
        EnemyActor.WindupScale = _tier >= 4 ? 0.82f : 1f;
    }

    private void UpdateTimelineSpawning(float dt)
    {
        if (!_elite1Spawned && _elapsed >= 50f)
        {
            _elite1Spawned = true;
            SpawnElites();
            ShowBanner("魔将现身 · 全歼得基石", new Color(1f, .86f, .38f), 2.4f);
        }
        if (!_elite2Spawned && _elapsed >= 105f)
        {
            _elite2Spawned = true;
            SpawnElites();
            ShowBanner("魔将再临", new Color(1f, .86f, .38f), 2.4f);
        }
        if (_encircleNext < Encirclements.Length && _elapsed >= Encirclements[_encircleNext].At)
        {
            SpawnEncirclement(Encirclements[_encircleNext++].Count);
            ShowBanner("合围 · 从缺口冲出去", new Color(1f, .50f, .40f), 2.2f);
            PlaySfx("boss");
        }
        if (!_bloodMoonAnnounced && _elapsed >= 135f)
        {
            _bloodMoonAnnounced = true;
            ShowBanner("血月 · 墨王将至", new Color(1f, .38f, .34f), 2.4f);
            PlaySfx("boss");
        }
        if (!_bossSpawned && _elapsed >= BossTime)
        {
            _bossSpawned = true;
            // Convert displaced minions to their normal XP drop instead of deleting earned progression.
            foreach (var e in _enemies)
                if (e.Active && e.IsMinion && e.GlobalPosition.DistanceTo(_player.GlobalPosition) > 260f)
                {
                    Vector2 pos = e.GlobalPosition;
                    SpawnInkVfx("fx_ink", pos, 60f);
                    e.Deactivate();
                    SpawnOrb(pos, Vector2.Zero, 1.4f / CrowdScale, false, false);
                }
            _activeBoss = SpawnSingleEnemy(ClampToCourt(_player.GlobalPosition + new Vector2(0, -400f)), EnemyArchetype.Boss);
            ShowBanner("镇关墨王", new Color(1f, .44f, .36f), 2.6f);
            Flash(new Color(.88f, .16f, .18f), 0.4f);
            AddJuice(0.05f, 9f);
            PlaySfx("boss");
        }
        if (_activeBoss is { Active: true } boss && boss.BossPhase > _bossPhaseSeen)
        {
            _bossPhaseSeen = boss.BossPhase;
            ShowBanner(_bossPhaseSeen == 2 ? "墨王动怒" : "墨王癫狂", new Color(1f, .40f, .34f), 1.8f);
            SpawnRing(boss.GlobalPosition, 40f, 420f, 0.5f, new Color(1f, .36f, .28f));
            PlaySfx("boss");
        }

        _spawnTimer -= dt;
        if (_spawnTimer > 0f) return;
        _spawnTimer = 0.5f;

        int active = 0;
        foreach (var e in _enemies) if (e.Active) active++;
        float target = _bossSpawned ? 12f + 6f * _bossPhaseSeen : Sample(Crowd, _elapsed);
        target *= CrowdScale;
        int missing = (int)target - active;
        if (missing <= 0) return;
        SpawnGroup(Math.Clamp((int)(missing * 0.35f), Math.Min(3, missing), 14));
    }

    /// <summary>A pack arrives together from one side, more often from where the player is heading.</summary>
    private void SpawnGroup(int count)
    {
        float baseAng = (float)(_rng.NextDouble() * Math.Tau);
        if (_player.Velocity.LengthSquared() > 90f * 90f && _rng.NextDouble() < 0.55)
            baseAng = _player.Velocity.Angle() + ((float)_rng.NextDouble() - .5f) * 1.3f;
        for (int i = 0; i < count; i++)
        {
            float a = baseAng + ((float)_rng.NextDouble() - .5f) * 1.5f;
            float d = 470f + (float)_rng.NextDouble() * 200f;
            var kind = PickKind();
            int pack = kind == EnemyArchetype.IronCharger && _tier >= 2 ? 2 : 1;
            for (int j = 0; j < pack; j++)
            {
                float packAngle = a + ((float)_rng.NextDouble() - .5f) * 0.18f;
                float packDist = d + ((float)_rng.NextDouble() - .5f) * 36f;
                SpawnSingleEnemy(ClampToCourt(_player.GlobalPosition + Vector2.FromAngle(packAngle) * packDist), kind);
            }
        }
    }

    private EnemyArchetype PickKind()
    {
        double r = _rng.NextDouble();
        if (_elapsed >= 8f && r < 0.13) return EnemyArchetype.TalismanMage;
        if (_elapsed >= 45f && r > 0.89) return EnemyArchetype.LanternBomber;
        if (_elapsed >= 22f && r > 0.82 && r <= 0.89) return EnemyArchetype.IronCharger;
        return EnemyArchetype.BladeSoldier;
    }

    private void SpawnElites()
    {
        for (int i = 0; i < EliteCount; i++)
            SpawnSingleEnemy(ClampToCourt(_player.GlobalPosition + Vector2.FromAngle((float)(_rng.NextDouble() * Math.Tau)) * 470f), EnemyArchetype.Elite);
        PlaySfx("boss");
    }

    /// <summary>Soldiers close in on foot from every side but one. Standing still means taking all of them at once.</summary>
    private void SpawnEncirclement(int count)
    {
        float gap = (float)(_rng.NextDouble() * Math.Tau);
        const float gapHalf = 0.62f;
        Vector2 c = _player.GlobalPosition;
        for (int i = 0; i < count; i++)
        {
            float a = gap + gapHalf + (Mathf.Tau - gapHalf * 2f) * (i + 0.5f) / count;
            var e = SpawnSingleEnemy(ClampToCourt(c + Vector2.FromAngle(a) * 440f), EnemyArchetype.BladeSoldier, 2.2f);
            if (e != null) e.Marching = true;
        }
        SpawnRing(c, 460f, 330f, 0.7f, new Color(.95f, .34f, .28f));
    }

    private EnemyActor? SpawnSingleEnemy(Vector2 pos, EnemyArchetype kind, float toughness = 1f)
    {
        foreach (var e in _enemies)
        {
            if (e.Active) continue;
            e.Activate(_nextEnemyId++, kind, pos, EnemyHpMult(kind) * toughness);
            return e;
        }
        return null;
    }

    private static Vector2 ClampToCourt(Vector2 p) => p.Clamp(new Vector2(-ArenaCourt.HalfSize, -ArenaCourt.HalfSize), new Vector2(ArenaCourt.HalfSize, ArenaCourt.HalfSize));

    private static float Sample((float At, float Count)[] curve, float t)
    {
        for (int i = 1; i < curve.Length; i++)
            if (t < curve[i].At)
                return Mathf.Lerp(curve[i - 1].Count, curve[i].Count, (t - curve[i - 1].At) / (curve[i].At - curve[i - 1].At));
        return curve[^1].Count;
    }

    // Attack slots: a big crowd stays readable because only a few of them swing at the same moment.
    private bool MayAttack(EnemyActor who)
    {
        int busy = 0;
        foreach (var e in _enemies)
            if (e.Active && e.IsTelegraphing && e.Archetype == who.Archetype) busy++;
        int slots = who.Archetype switch
        {
            EnemyArchetype.BladeSoldier => 4 + (int)(_elapsed / 40f),
            EnemyArchetype.TalismanMage => 2 + (int)(_elapsed / 60f),
            _ => 1 + (int)(_elapsed / 70f) + (_tier >= 2 ? 1 : 0)
        };
        return busy < slots;
    }

    private readonly Vector2[] _crowdPos = new Vector2[EnemyPoolSize];
    private readonly EnemyActor[] _crowdRef = new EnemyActor[EnemyPoolSize];

    /// <summary>Keeps bodies from stacking into one blob, which would hide how many there are.</summary>
    private void SeparateCrowd(float dt)
    {
        int n = 0;
        foreach (var e in _enemies)
            if (e.Active && !e.IsCharging) { _crowdRef[n] = e; _crowdPos[n++] = e.GlobalPosition; }
        float ease = MathF.Min(1f, dt * 9f);
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                Vector2 d = _crowdPos[i] - _crowdPos[j];
                float want = (_crowdRef[i].Radius + _crowdRef[j].Radius) * 0.95f;
                float d2 = d.LengthSquared();
                if (d2 >= want * want || d2 < 0.01f) continue;
                float len = MathF.Sqrt(d2);
                Vector2 push = d / len * ((want - len) * 0.5f * ease);
                bool iHeavy = !_crowdRef[i].IsMinion, jHeavy = !_crowdRef[j].IsMinion;
                if (!iHeavy) _crowdPos[i] += jHeavy ? push * 2f : push;
                if (!jHeavy) _crowdPos[j] -= iHeavy ? push * 2f : push;
            }
        }
        for (int i = 0; i < n; i++)
            if (_crowdPos[i] != _crowdRef[i].GlobalPosition) _crowdRef[i].GlobalPosition = _crowdPos[i];
    }
}