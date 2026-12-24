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
    private Random _filmChoice = null!;

    private static string Arg(string name, string fallback) =>
        OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--{name}=", StringComparison.Ordinal))?[(name.Length + 3)..] ?? fallback;

    private static readonly string Off = Arg("off", "");
    private static readonly string PickPolicy = Arg("picks", "random");
    private static readonly bool FreshProfiles = Arg("fresh", "0") == "1";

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

    private readonly record struct BalanceRun(SwordStyle Style, bool Win, float Time, float Boss, float Lost,
        float Crowd, int Peak, int Kills, int Picks, int Ults, int BossLevel);

    private Random StartPilotRun(SwordStyle style, int tier, int rep, int? seed = null)
    {
        // Use the same starting seeds across tiers and in recordings. Choices cannot advance combat RNG.
        _rng = new Random(seed ?? (rep * 7919 + (int)style * 101));
        _pilotMove = Vector2.Zero;
        _pilotThink = 0f;
        _pilotDash = false;
        _tier = tier;
        if (FreshProfiles) _record = ArenaRecord.Fresh();
        StartRun(style);
        return new Random(rep * 31 + (int)style);
    }

    private void PilotPick(Random choice)
    {
        if (Off == "cards" || PickPolicy == "none")
        {
            _choicePhase = ChoicePhase.None;
            _pendingJueId = null;
            _pendingUpgradeAfterExpand = false;
            _choicePaused = false;
            _modal.HideModal();
            return;
        }
        if (_choicePhase == ChoicePhase.UnlockSlotCap)
        {
            if (PickPolicy == "random")
            {
                OnModalOptionPicked(choice.Next(_currentOptions.Count));
                return;
            }
            string[] pref = ["expand_0", "expand_1", "expand_3", "expand_2", "expand_4"];
            foreach (string id in pref)
            {
                int idx = _currentOptions.FindIndex(o => o.Id == id);
                if (idx >= 0) { OnModalOptionPicked(idx); return; }
            }
            OnModalOptionPicked(0);
            return;
        }
        if (_choicePhase == ChoicePhase.PickSlot)
        {
            if (_pendingJueId != null)
            {
                if (PickPolicy == "random")
                {
                    var free = Enumerable.Range(0, _currentOptions.Count).Where(i => !_manual.GetSlot((ActionSlot)i).IsFull).ToList();
                    OnModalOptionPicked(free.Count > 0 ? free[choice.Next(free.Count)] : choice.Next(_currentOptions.Count));
                }
                else
                {
                    OnModalOptionPicked((int)_manual.RecommendSlot(_pendingJueId));
                }
            }
            return;
        }
        if (_choicePhase == ChoicePhase.ResolveFull)
        {
            var valid = Enumerable.Range(0, _currentOptions.Count)
                .Where(i => _currentOptions[i].Id != "back_to_slot")
                .ToList();
            if (PickPolicy == "random")
            {
                OnModalOptionPicked(valid[choice.Next(valid.Count)]);
                return;
            }
            int rep = valid.FirstOrDefault(i => _currentOptions[i].Id.StartsWith("replace_", StringComparison.Ordinal));
            OnModalOptionPicked(rep);
            return;
        }
        if (PickPolicy == "random")
        {
            OnModalOptionPicked(choice.Next(_currentOptions.Count));
            return;
        }

        int bestScore = int.MinValue;
        var best = new List<int>();
        for (int i = 0; i < _currentOptions.Count; i++)
        {
            int score = ScorePilotOption(_currentOptions[i]);
            if (score > bestScore) { bestScore = score; best.Clear(); }
            if (score == bestScore) best.Add(i);
        }
        OnModalOptionPicked(best[choice.Next(best.Count)]);
    }

    private int ScorePilotOption(UpgradeOption opt)
    {
        if (opt.Id == "keystone_decline") return -10000;
        var tags = opt.Tags ?? [];
        int score = opt.Id == "style_ascend" ? 18 : 0;
        if (_manual.TryFindOwned(opt.Id, out _, out _, out bool inBag, out var inst) && inst != null && !inBag)
            score += 14; // Upgrading an equipped Jue in place keeps slot economy strong.
        if (tags.Contains(Spec.PrimaryTag)) score += PickPolicy == "style" ? 40 : 8;
        if (PickPolicy != "synergy") return score;

        foreach (var recipe in RunCatalog.Recipes)
        {
            if (HasKeystone(recipe.KeystoneId)) continue;
            bool hasA = GetTagCount(recipe.TagA) > 0, hasB = GetTagCount(recipe.TagB) > 0;
            bool addsA = tags.Contains(recipe.TagA), addsB = tags.Contains(recipe.TagB);
            if (opt.Id == recipe.KeystoneId) score += (hasA ? 35 : 0) + (hasB ? 35 : 0);
            if (hasA && addsB && !hasB || hasB && addsA && !hasA) score += 70;
            else if (addsA && !hasA || addsB && !hasB) score += 12;
        }
        return score;
    }

    private void RunArenaBalance()
    {
        _balancing = true;
        int reps = int.Parse(Arg("reps", "8"), CultureInfo.InvariantCulture);
        int tier = int.Parse(Arg("tier", "0"), CultureInfo.InvariantCulture);
        foreach (char pilot in Arg("pilots", AllPilots))
        {
            var rows = new List<BalanceRun>();
            foreach (SwordStyle style in Enum.GetValues<SwordStyle>())
                for (int rep = 0; rep < reps; rep++) rows.Add(PlayOne(pilot, style, tier, rep));
            foreach (var g in rows.GroupBy(r => r.Style).Select(g => (Name: g.Key.ToString(), Rows: g.ToList())).Append((Name: "ALL", Rows: rows)))
            {
                var met = g.Rows.Where(r => r.Boss >= 0f).ToList();
                var won = g.Rows.Where(r => r.Win).ToList();
                GD.Print($"BALANCE tier={tier} pilot={pilot} off={Off} picksPolicy={PickPolicy} fresh={FreshProfiles} {g.Name,-8} win={won.Count}/{g.Rows.Count} met={met.Count} time={g.Rows.Average(r => r.Time):F0} bossFight={(won.Count > 0 ? won.Average(r => r.Boss) : 0):F0}s[{(won.Count > 0 ? won.Min(r => r.Boss) : 0):F0}-{(won.Count > 0 ? won.Max(r => r.Boss) : 0):F0}] lost={g.Rows.Average(r => r.Lost):F0} crowd={g.Rows.Average(r => r.Crowd):F0}/{g.Rows.Max(r => r.Peak)} kills={g.Rows.Average(r => r.Kills):F0} bossLevel={(met.Count == 0 ? 0 : met.Average(r => r.BossLevel)):F1} picks={g.Rows.Average(r => r.Picks):F1} ults={g.Rows.Average(r => r.Ults):F1}");
            }
        }
        GD.Print($"BALANCE picksPolicy={PickPolicy} fresh={FreshProfiles} insights seen: {string.Join(' ', _record.Insights)}");
        GetTree().Quit(0);
    }

    private BalanceRun PlayOne(char pilot, SwordStyle style, int tier, int rep)
    {
        var choice = StartPilotRun(style, tier, rep);
        int ticks = 0, peak = 0, picks = 0, ults = 0, bossLevel = 0;
        long crowd = 0;
        float last = _player.Hp, lost = 0f, bossAt = -1f;
        while (!_finished && ticks++ < 60 * 420)
        {
            if (IsChoosingBuild)
            {
                if ((_choosingUpgrade || _choosingFusion) && Off != "cards" && PickPolicy != "none") picks++;
                PilotPick(choice);
                continue;
            }
            float before = _intent;
            PilotStep(pilot);
            if (before >= 99f && _intent < 50f) ults++;
            if (_player.Hp < last - 0.01f) lost += last - _player.Hp;
            last = _player.Hp;
            int n = 0;
            foreach (var e in _enemies) if (e.Active) n++;
            crowd += n;
            peak = Math.Max(peak, n);
            if (_bossSpawned && bossAt < 0f) { bossAt = _elapsed; bossLevel = _level; }
        }
        GD.Print($"RUN tier={tier} pilot={pilot} style={(int)style} rep={rep} win={_finished && _victory} time={_elapsed:F2} kills={_kills} bossLevel={bossLevel} hp={_player.Hp:F1}");
        return new BalanceRun(style, _finished && _victory, _elapsed, bossAt < 0f ? -1f : _elapsed - bossAt, lost, crowd / (float)Math.Max(1, ticks), peak, _kills, picks, ults, bossLevel);
    }

    private void StartFilm()
    {
        _filmPilot = Arg("pilot", "M")[0];
        _tier = int.Parse(Arg("tier", "0"), CultureInfo.InvariantCulture);
        int style = int.Parse(Arg("style", "4"), CultureInfo.InvariantCulture);
        int rep = int.Parse(Arg("rep", "0"), CultureInfo.InvariantCulture);
        string seed = Arg("seed", "");
        _filmChoice = StartPilotRun((SwordStyle)style, _tier, rep, seed == "" ? null : int.Parse(seed, CultureInfo.InvariantCulture));
        float from = float.Parse(Arg("from", "0"), CultureInfo.InvariantCulture);
        var audio = _audio;
        _audio = null;
        while (_elapsed < from && !_finished)
        {
            if (IsChoosingBuild) PilotPick(_filmChoice);
            else PilotStep(_filmPilot);
        }
        _audio = audio;
        GD.Print($"FILM time={_elapsed:F2} kills={_kills} hp={_player.Hp:F1}");
        _camera.GlobalPosition = _camPos = _player.GlobalPosition;
        _camera.ResetPhysicsInterpolation();
    }

    private void StepFilm(float delta)
    {
        if (IsChoosingBuild)
        {
            _filmPick += delta;
            if (_filmPick > 1.1f) { _filmPick = 0f; PilotPick(_filmChoice); }
        }
        else if (!_finished) PilotStep(_filmPilot);
        _camPos = _camPos.Lerp(_player.GlobalPosition, 1f - MathF.Exp(-14f * delta));
        _camera.GlobalPosition = _camPos;
        SyncHud();
    }
}