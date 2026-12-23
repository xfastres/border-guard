using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace LingguanInk.NodeGame;

/// <summary>
/// Scripted players for tuning. They answer one question: does playing well beat standing still?
/// They say nothing about whether the game is fun; only a person can.
/// </summary>
public partial class ArenaGame
{
    // S stands and auto-attacks. A stands but uses every button. M also moves and dodges, reacting 0.2 s late.
    private const string AllPilots = "SAM";
    private const float Reaction = 0.2f;

    private Vector2 _pilotMove;
    private float _pilotThink;
    private bool _pilotDash;
    private char _filmPilot = '\0';
    private float _filmPick;

    private static string Arg(string name, string fallback) =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--{name}=", StringComparison.Ordinal))?[(name.Length + 3)..] ?? fallback;

    private static readonly string Off = Arg("off", "");

    private void PilotStep(char pilot)
    {
        const float dt = 1f / 60f;
        Vector2 hero = _player.GlobalPosition;
        var near = FindNearestEnemy(hero, 900f);
        Vector2 aim = near != null ? near.GlobalPosition - hero : Vector2.Right;
        _autoAttack = Off != "lmb";
        if (pilot == 'S') { StepSimulation(dt, Vector2.Zero, aim, false, false, false, false, false); return; }
        bool close = near != null && aim.Length() < 260f;
        if (pilot == 'A') { StepSimulation(dt, Vector2.Zero, aim, _autoAttack, close, false, close, true); return; }

        _pilotThink -= dt;
        bool dash = false;
        if (_pilotThink <= 0f)
        {
            _pilotThink = Reaction;
            dash = _pilotDash;
            (_pilotMove, _pilotDash) = PlanMove(hero);
        }
        StepSimulation(dt, Off == "move" ? Vector2.Zero : _pilotMove, aim, _autoAttack, close && Off != "rmb", dash && Off != "dash", close && Off != "e", Off != "q");
    }

    private (Vector2 Move, bool Dash) PlanMove(Vector2 hero)
    {
        Vector2 best = Vector2.Zero;
        float bestCost = float.MaxValue, stayCost = 0f;
        for (int i = -1; i < 16; i++)
        {
            Vector2 dir = i < 0 ? Vector2.Zero : Vector2.FromAngle(i * Mathf.Tau / 16f);
            Vector2 at = hero + dir * 110f;
            float cost = i < 0 ? 0.3f : 0f;
            float nearest = 900f;
            foreach (var e in _enemies)
            {
                if (!e.Active) continue;
                float d = e.GlobalPosition.DistanceTo(at) - e.Radius + 18f;
                nearest = MathF.Min(nearest, d);
                if (d < 95f) cost += (95f - d) / 40f;
                if (e.IsTelegraphing && Endangers(e, at)) cost += 6f;
                if (e.IsCharging && d < 130f) cost += 5f;
            }
            foreach (var b in _enemyBullets)
            {
                if (!b.Active) continue;
                Vector2 rel = at - b.GlobalPosition;
                Vector2 v = b.Velocity.Normalized();
                float along = rel.Dot(v);
                if (along > -10f && along < 170f && MathF.Abs(rel.Cross(v)) < 32f) cost += 2.5f;
            }
            // Hang around the edge of the crowd: close enough to hit, not inside it.
            cost += MathF.Abs(nearest - 105f) / 90f;
            float edge = MathF.Max(MathF.Abs(at.X), MathF.Abs(at.Y));
            if (edge > ArenaCourt.HalfSize - 260f) cost += (edge - ArenaCourt.HalfSize + 260f) / 60f;
            foreach (var o in _orbs) if (o.Active && !o.Magnetized && o.GlobalPosition.DistanceTo(at) < 230f) { cost -= 0.35f; break; }
            if (i < 0) stayCost = cost;
            if (cost < bestCost) { bestCost = cost; best = dir; }
        }
        return (best, stayCost > 6f);
    }

    private static bool Endangers(EnemyActor e, Vector2 at) => e.PendingAttack switch
    {
        EnemyAttackKind.BladeSlash or EnemyAttackKind.EliteSlash => e.GlobalPosition.DistanceTo(at) < e.SlamRadius + 12f && (at - e.GlobalPosition).Normalized().Dot(e.ActionDir) > 0.5f,
        EnemyAttackKind.BossRush => (at - e.GlobalPosition).Dot(e.ActionDir) is > -20f and < 430f && MathF.Abs((at - e.GlobalPosition).Cross(e.ActionDir)) < e.Radius + 26f,
        EnemyAttackKind.BossSlam => e.SlamPos.DistanceTo(at) < e.SlamRadius + 14f,
        EnemyAttackKind.BomberDetonate => e.GlobalPosition.DistanceTo(at) < e.SlamRadius + 14f,
        _ => false
    };

    private void RunArenaBalance()
    {
        int reps = int.Parse(Arg("reps", "8"), CultureInfo.InvariantCulture);
        int tier = int.Parse(Arg("tier", "0"), CultureInfo.InvariantCulture);
        foreach (char pilot in Arg("pilots", AllPilots))
        {
            var rows = new List<(SwordStyle Style, bool Win, float Time, float Boss, float Lost, float Crowd, int Peak, int Kills, int Picks, int Ults)>();
            foreach (SwordStyle style in Enum.GetValues<SwordStyle>())
                for (int rep = 0; rep < reps; rep++) rows.Add(PlayOne(pilot, style, tier, rep));
            foreach (var g in rows.GroupBy(r => r.Style).Select(g => (Name: g.Key.ToString(), Rows: g.ToList())).Append((Name: "ALL", Rows: rows)))
            {
                var met = g.Rows.Where(r => r.Boss >= 0f).ToList();
                var won = g.Rows.Where(r => r.Win).ToList();
                GD.Print($"BALANCE tier={tier} pilot={pilot} off={Off} {g.Name,-8} win={won.Count}/{g.Rows.Count} met={met.Count} time={g.Rows.Average(r => r.Time):F0} bossFight={(won.Count > 0 ? won.Average(r => r.Boss) : 0):F0}s[{(won.Count > 0 ? won.Min(r => r.Boss) : 0):F0}-{(won.Count > 0 ? won.Max(r => r.Boss) : 0):F0}] lost={g.Rows.Average(r => r.Lost):F0} crowd={g.Rows.Average(r => r.Crowd):F0}/{g.Rows.Max(r => r.Peak)} kills={g.Rows.Average(r => r.Kills):F0} picks={g.Rows.Average(r => r.Picks):F1} ults={g.Rows.Average(r => r.Ults):F1}");
            }
        }
        GD.Print($"BALANCE insights seen: {string.Join(' ', _record.Insights)}");
        GetTree().Quit(0);
    }

    private (SwordStyle, bool, float, float, float, float, int, int, int, int) PlayOne(char pilot, SwordStyle style, int tier, int rep)
    {
        _rng = new Random(rep * 7919 + (int)style * 101 + tier);
        var choice = new Random(rep * 31 + (int)style);
        _tier = tier;
        StartRun(style);
        int ticks = 0, peak = 0, picks = 0, ults = 0;
        long crowd = 0;
        float last = _player.Hp, lost = 0f, bossAt = -1f;
        while (!_finished && ticks++ < 60 * 420)
        {
            if ((_choosingUpgrade || _choosingFusion) && Off == "cards") { _choosingUpgrade = _choosingFusion = false; _modal.HideModal(); continue; }
            if (_choosingUpgrade || _choosingFusion) { picks++; OnModalOptionPicked(choice.Next(_currentOptions.Count)); continue; }
            float before = _intent;
            PilotStep(pilot);
            if (before >= 99f && _intent < 50f) ults++;
            if (_player.Hp < last - 0.01f) lost += last - _player.Hp;
            last = _player.Hp;
            int n = 0;
            foreach (var e in _enemies) if (e.Active) n++;
            crowd += n;
            peak = Math.Max(peak, n);
            if (_bossSpawned && bossAt < 0f) bossAt = _elapsed;
        }
        return (style, _finished && _victory, _elapsed, bossAt < 0f ? -1f : _elapsed - bossAt, lost, crowd / (float)Math.Max(1, ticks), peak, _kills, picks, ults);
    }

    private void StartFilm(string[] args)
    {
        _filmPilot = Arg("pilot", "M")[0];
        _tier = int.Parse(Arg("tier", "0"), CultureInfo.InvariantCulture);
        _rng = new Random(int.Parse(Arg("seed", "5"), CultureInfo.InvariantCulture));
        StartRun((SwordStyle)int.Parse(Arg("style", "4"), CultureInfo.InvariantCulture));
        float from = float.Parse(Arg("from", "0"), CultureInfo.InvariantCulture);
        while (_elapsed < from && !_finished)
        {
            if (_choosingUpgrade || _choosingFusion) OnModalOptionPicked(_rng.Next(_currentOptions.Count));
            else { _player.Hp = _player.MaxHp; PilotStep(_filmPilot); }
        }
    }

    public override void _Process(double delta)
    {
        if (_filmPilot == '\0') return;
        if (_choosingUpgrade || _choosingFusion)
        {
            _filmPick += (float)delta;
            if (_filmPick > 1.1f) { _filmPick = 0f; OnModalOptionPicked(0); }
        }
        else if (!_finished) PilotStep(_filmPilot);
        _camPos = _camPos.Lerp(_player.GlobalPosition, 1f - MathF.Exp(-14f * (float)delta));
        _camera.GlobalPosition = _camPos;
        SyncHud();
    }
}