using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Godot;

namespace LingguanInk;

// Headless measurement. Not a playtest and not a balance change.
internal static class InkBench
{
    private const float Dt = 1f / 60f;
    private const int ObserveFrames = 720;
    private const int Schema = 3;
    private static readonly int[] Counts = { 50, 100, 200, 400, 600 };

    // fixture marks a lab layout, not a new official enemy.
    private static readonly (string Id, int Kind, int Count, string Success, bool Fixture)[] Scenes =
    {
        ("dense", 0, 100, "clear", false),
        ("spread", 1, 80, "clear", false),
        ("tough", 2, 24, "clear", false),
        ("mixed", 3, 100, "clear", false),
        ("trickle", 4, 40, "survive", false),
        ("boss", 5, 30, "boss", false),
        ("surround", 6, 72, "clear", true),
        ("column", 7, 36, "clear", true),
        ("ranged", 8, 28, "clear", true),
        ("elite", 9, 80, "clear", true)
    };

    // Each row names the one change from its baseline. heavy is an ablation, not a one-variable pair.
    private static readonly Strategy[] Strategies =
    {
        new("slash", "none", "baseline auto slash, assist off, no manual cast", "auto", false, true, false, false, false),
        new("assist", "slash", "assist on", "auto", true, true, false, false, false),
        new("cast", "slash", "manual heavy and flying, assist stays off", "facing", false, true, true, false, false),
        new("preempt", "assist", "manual heavy and flying while assist stays on", "nearest", true, true, true, false, false),
        new("face", "preempt", "aim along the current facing instead of the nearest enemy", "facing", true, true, true, false, false),
        new("dense", "preempt", "aim at the local density instead of the nearest enemy", "density", true, true, true, false, false),
        new("gather", "assist", "move toward the local density, no extra manual casts", "density", true, true, false, true, false),
        new("dodge", "assist", "dash away from a close or telegraphing enemy", "auto", true, true, false, false, true),
        new("heavy", "slash", "ablation: no light attacks, only heavy and flying", "coverage", false, false, true, false, false)
    };

    private readonly struct Strategy
    {
        public readonly string Id, Baseline, Changes, Aim;
        public readonly bool Assist, Auto, Manual, Move, Dodge;
        public Strategy(string id, string baseline, string changes, string aim, bool assist, bool auto, bool manual, bool move, bool dodge)
        {
            Id = id; Baseline = baseline; Changes = changes; Aim = aim;
            Assist = assist; Auto = auto; Manual = manual; Move = move; Dodge = dodge;
        }
    }

    private sealed class FightRow
    {
        public string Id = "", Scene = "", Strategy = "", Aim = "", End = "", Success = "";
        public int Seed, Preset, Frames, Kills, Peak, ProjPeak, FxPeak;
        public int LightCasts, HeavyCasts, FlyingCasts, LightAuto, HeavyAuto, FlyingAuto, Formations, FormationGaps;
        public float Combat, Hitstop, Damage, Taken;
        public readonly float[] Channels = new float[HitSources.Count];
        public readonly float[] AutoChannels = new float[HitSources.Count];
        public float? LightWhiff, HeavyWhiff, FlyingWhiff, HeavyIdle, FlyingIdle, FirstFormation, FormationGap;
        public bool Fixture, Clear, Death, Timeout;
    }

    public static void Benchmark()
    {
        var dir = OutputDir();
        var records = new List<string>();
        const int frames = 180;
        const int batches = 3;
        for (int batch = 0; batch < batches; batch++)
        foreach (int count in Counts)
        {
            records.Add(Sample("clear", count, batch, frames, sim =>
            {
                sim.Invincible = true;
                sim.Assist = true;
                sim.AutoSlash = true;
                sim.Reset();
                sim.ApplyPreset(4);
                sim.PracticePack(count, 20261217 + batch);
                sim.World.ManualOpen = false;
            }, null));
            records.Add(Sample("pressure", count, batch, frames, sim =>
            {
                sim.Invincible = true;
                sim.Assist = true;
                sim.AutoSlash = true;
                sim.Reset();
                sim.ApplyPreset(4);
                sim.PracticePack(0, 20261217 + batch);
                sim.World.ManualOpen = false;
                sim.MaintainCrowd(count);
            }, sim => sim.MaintainCrowd(count)));
            records.Add(Sample("extreme", count, batch, frames, sim =>
            {
                sim.Invincible = true;
                sim.Assist = true;
                sim.AutoSlash = true;
                sim.Reset();
                sim.ApplyPreset(6);
                sim.World.Manual.AddSchool(ActionSlot.Flying, SwordSchool.ReturnEdge);
                sim.PracticePack(0, 20261217 + batch);
                sim.World.ManualOpen = false;
                sim.World.Hero.Intent = sim.World.Hero.MaxIntent;
                sim.MaintainCrowd(count);
                for (int i = 0; i < sim.World.Enemies.Count; i++)
                {
                    var enemy = sim.World.Enemies[i];
                    enemy.Hp = Math.Min(enemy.Hp, 16f);
                    if ((i & 1) == 0) enemy.BurnTimer = 2.4f;
                }
            }, sim =>
            {
                sim.MaintainCrowd(count);
                sim.World.Hero.Intent = sim.World.Hero.MaxIntent;
            }));
        }
        var sb = new StringBuilder();
        sb.Append("[\n");
        for (int i = 0; i < records.Count; i++)
        {
            if (i > 0) sb.Append(",\n");
            sb.Append(records[i]);
        }
        sb.Append("\n]\n");
        string body = sb.ToString();
        File.WriteAllText(Path.Combine(dir, "benchmark.json"), body);
        File.WriteAllText(Path.Combine(dir, "benchmark-summary.json"), BenchSummary(body));
        GD.Print($"INK BENCH rows={records.Count} {dir}");
    }

    public static void Balance()
    {
        bool mini = Array.IndexOf(OS.GetCmdlineUserArgs(), "--mini") >= 0;
        int seedCount = mini ? 2 : 20;
        int presetCount = mini ? 2 : 6;
        int sceneCount = mini ? 2 : Scenes.Length;
        int strategyCount = mini ? 3 : Strategies.Length;
        var seeds = new int[seedCount];
        for (int i = 0; i < seedCount; i++) seeds[i] = 20261217 + i;
        ProveSeedsDiffer(seeds[0], seeds[1]);

        var dir = OutputDir();
        var rows = new List<FightRow>(seedCount * presetCount * sceneCount * strategyCount);
        var clock = Stopwatch.StartNew();
        for (int s = 0; s < seedCount; s++)
        for (int preset = 1; preset <= presetCount; preset++)
        for (int scene = 0; scene < sceneCount; scene++)
        for (int strategy = 0; strategy < strategyCount; strategy++)
            rows.Add(Fight(seeds[s], preset, scene, strategy));
        clock.Stop();

        string csvPath = Path.Combine(dir, "balance.csv");
        WriteCsv(csvPath, rows);
        var anomalies = Anomalies(rows);
        File.WriteAllText(Path.Combine(dir, "anomalies.json"), anomalies);
        File.WriteAllText(Path.Combine(dir, "balance-summary.json"), Summarize(rows));
        File.WriteAllText(Path.Combine(dir, "balance-summary.txt"), SummaryText(rows));
        File.WriteAllText(Path.Combine(dir, "balance-example.json"), Example(rows[0]));
        WriteManifest(dir, rows.Count, seeds, mini);
        GD.Print($"INK BALANCE rows={rows.Count} ms={clock.Elapsed.TotalMilliseconds:F0} per={clock.Elapsed.TotalMilliseconds / rows.Count:F1} {csvPath}");
        if (anomalies != "[]") throw new InvalidOperationException("balance anomalies: " + anomalies);
    }

    private static void ProveSeedsDiffer(int a, int b)
    {
        var left = new CombatSimulation(true);
        var right = new CombatSimulation(true);
        left.Reset();
        right.Reset();
        left.SpawnLab(0, 30, a);
        right.SpawnLab(0, 30, b);
        float delta = 0f;
        for (int i = 0; i < left.World.Enemies.Count; i++)
            delta += Mathf.Abs(left.World.Enemies[i].Pos.X - right.World.Enemies[i].Pos.X);
        if (delta < 5f)
            throw new InvalidOperationException("seed did not move the layout");
    }

    private static FightRow Fight(int seed, int preset, int sceneIndex, int strategyIndex)
    {
        var scene = Scenes[sceneIndex];
        var strategy = Strategies[strategyIndex];
        var sim = new CombatSimulation(true)
        {
            Invincible = false,
            Assist = strategy.Assist,
            AutoSlash = strategy.Auto
        };
        sim.Reset();
        sim.ApplyPreset(preset);
        sim.SpawnLab(scene.Kind, scene.Count, seed);
        var world = sim.World;
        var row = new FightRow
        {
            Id = seed + ":" + preset + ":" + scene.Id + ":" + strategy.Id,
            Seed = seed,
            Preset = preset,
            Scene = scene.Id,
            Strategy = strategy.Id,
            Aim = strategy.Aim,
            Fixture = scene.Fixture,
            Success = scene.Success
        };
        int frame = 0;
        for (; frame < ObserveFrames; frame++)
        {
            if (world.GameOver || world.Victory) break;
            if (scene.Success == "clear" && sim.Meter.ClearTime > 0) break;
            sim.Step(Dt, Steer(sim, strategy));
            world.AudioEvents.Clear();
            int proj = world.Waves.Count + world.FlyingSwords.Count + world.EnemyShots.Count;
            int fx = world.Particles.Count + world.LightningBolts.Count + world.FireRings.Count + world.ShadowEchoes.Count;
            if (proj > row.ProjPeak) row.ProjPeak = proj;
            if (fx > row.FxPeak) row.FxPeak = fx;
        }
        var meter = sim.Meter;
        row.Frames = frame;
        row.Combat = world.ElapsedTime;
        row.Hitstop = (float)sim.HitstopTime;
        row.Kills = world.KillCount;
        row.Peak = meter.Peak;
        row.Damage = meter.Total;
        row.Taken = meter.Taken;
        for (int i = 0; i < HitSources.Count; i++)
        {
            row.Channels[i] = meter.Damage[i];
            row.AutoChannels[i] = meter.AutoDamage[i];
        }
        if (Math.Abs(meter.ChannelSum() - meter.Total) > 0.05f)
            throw new InvalidOperationException($"damage channels {meter.ChannelSum():F2} != total {meter.Total:F2}");
        row.LightCasts = meter.Casts[0];
        row.HeavyCasts = meter.Casts[1];
        row.FlyingCasts = meter.Casts[3];
        row.LightAuto = meter.Automatic[0];
        row.HeavyAuto = meter.Automatic[1];
        row.FlyingAuto = meter.Automatic[3];
        row.Formations = meter.Casts[5] + meter.Casts[6] + meter.Casts[7];
        row.FormationGaps = meter.FormationGaps;
        row.LightWhiff = meter.Casts[0] == 0 ? null : (float)meter.LightMisses / meter.Casts[0];
        row.HeavyWhiff = meter.Finished[1] == 0 ? null : (float)meter.Misses[1] / meter.Finished[1];
        row.FlyingWhiff = meter.Finished[3] == 0 ? null : (float)meter.Misses[3] / meter.Finished[3];
        row.HeavyIdle = meter.HeavyReady;
        row.FlyingIdle = meter.FlyingReady;
        row.FirstFormation = meter.FirstFormation < 0 ? null : meter.FirstFormation;
        row.FormationGap = meter.FormationGaps == 0 ? null : meter.FormationGapSum / meter.FormationGaps;
        bool dead = world.GameOver || world.Hero.Hp <= 0f;
        row.Death = dead;
        row.Clear = scene.Success == "clear" && meter.ClearTime > 0 && !dead;
        bool bossWin = world.Victory && !dead;
        row.Timeout = !dead && !row.Clear && !bossWin && frame >= ObserveFrames;
        row.End = dead ? "death" : bossWin ? "boss" : row.Clear ? "clear" : scene.Success == "survive" && frame >= ObserveFrames ? "survived" : "timeout";
        return row;
    }

    private static InputFrame Steer(CombatSimulation sim, Strategy strategy)
    {
        var world = sim.World;
        Vector2 aim = strategy.Aim switch
        {
            "nearest" => AimNearest(world),
            "density" => AimDensity(world),
            "coverage" => AimCoverage(world),
            "facing" => world.Hero.AimDir,
            _ => world.Hero.AimDir
        };
        if (aim.LengthSquared() < 0.01f) aim = world.Hero.AimDir;
        bool heavy = strategy.Manual && world.Hero.HeavyCooldown <= 0f && world.HitstopTimer <= 0f && EnemyWithin(world, 240f);
        bool flying = strategy.Manual && world.Hero.FlyingCooldown <= 0f && world.HitstopTimer <= 0f && EnemyWithin(world, 520f);
        Vector2 move = Vector2.Zero;
        if (strategy.Move) move = Gather(world);
        bool dash = false;
        if (strategy.Dodge && world.Hero.DashCooldown <= 0f && world.Hero.DashTimer <= 0f && world.HitstopTimer <= 0f && Threat(world, out Vector2 away))
        {
            dash = true;
            move = away;
        }
        return new InputFrame
        {
            Move = move,
            AimDir = aim,
            HeavyPressed = heavy,
            FlyingPressed = flying,
            DashPressed = dash
        };
    }

    private static bool EnemyWithin(CombatWorld world, float reach)
    {
        float reachSq = reach * reach;
        foreach (var enemy in world.Enemies)
        {
            if (!enemy.Dead && enemy.Pos.DistanceSquaredTo(world.Hero.Pos) <= reachSq) return true;
        }
        return false;
    }

    private static Vector2 AimNearest(CombatWorld world)
    {
        float best = float.MaxValue;
        Vector2 aim = world.Hero.AimDir;
        foreach (var enemy in world.Enemies)
        {
            if (enemy.Dead) continue;
            float d = enemy.Pos.DistanceSquaredTo(world.Hero.Pos);
            if (d < best && d > 1f) { best = d; aim = (enemy.Pos - world.Hero.Pos).Normalized(); }
        }
        return aim;
    }

    private static Vector2 AimDensity(CombatWorld world)
    {
        Vector2 best = world.Hero.AimDir;
        float bestScore = float.MinValue;
        var origin = world.Hero.Pos;
        for (int i = 0; i < 16; i++)
        {
            Vector2 dir = Vector2.FromAngle(i * Mathf.Tau / 16f);
            float score = 0f;
            foreach (var enemy in world.Enemies)
            {
                if (enemy.Dead) continue;
                Vector2 offset = enemy.Pos - origin;
                float dist = offset.Length();
                if (dist < 40f || dist > 560f) continue;
                float align = offset.Dot(dir) / dist;
                if (align < 0.78f) continue;
                score += 1f / dist;
            }
            if (score > bestScore) { bestScore = score; best = dir; }
        }
        return bestScore > 0f ? best : AimNearest(world);
    }

    private static Vector2 AimCoverage(CombatWorld world)
    {
        Vector2 best = world.Hero.AimDir;
        int bestHits = -1;
        var origin = world.Hero.Pos;
        for (int i = 0; i < 16; i++)
        {
            Vector2 dir = Vector2.FromAngle(i * Mathf.Tau / 16f);
            int hits = 0;
            foreach (var enemy in world.Enemies)
            {
                if (enemy.Dead) continue;
                Vector2 offset = enemy.Pos - origin;
                float dist = offset.Length();
                if (dist > 210f) continue;
                float align = dist < 1f ? 1f : offset.Dot(dir) / dist;
                if (align > 0.2f) hits++;
            }
            if (hits > bestHits) { bestHits = hits; best = dir; }
        }
        return bestHits > 0 ? best : AimNearest(world);
    }

    private static Vector2 Gather(CombatWorld world)
    {
        Vector2 dir = AimDensity(world);
        float nearest = float.MaxValue;
        foreach (var enemy in world.Enemies)
        {
            if (enemy.Dead) continue;
            float d = enemy.Pos.DistanceSquaredTo(world.Hero.Pos);
            if (d < nearest) nearest = d;
        }
        if (nearest < 180f * 180f) return new Vector2(-dir.Y, dir.X);
        return dir;
    }

    private static bool Threat(CombatWorld world, out Vector2 away)
    {
        away = Vector2.Zero;
        float nearest = float.MaxValue;
        foreach (var enemy in world.Enemies)
        {
            if (enemy.Dead) continue;
            float d = enemy.Pos.DistanceSquaredTo(world.Hero.Pos);
            bool close = d < 130f * 130f;
            bool telegraph = enemy.TelegraphTimer > 0f && d < 300f * 300f;
            if ((close || telegraph) && d < nearest && d > 1f)
            {
                nearest = d;
                away = (world.Hero.Pos - enemy.Pos).Normalized();
            }
        }
        return nearest < float.MaxValue;
    }

    private static string Sample(string mode, int count, int batch, int frames, Action<CombatSimulation> setup, Action<CombatSimulation>? refill)
    {
        var sim = new CombatSimulation(true);
        setup(sim);
        InputFrame Aim() => mode == "extreme"
            ? new InputFrame { LightHeld = true, AimDir = Vector2.Right, HeavyPressed = sim.World.Hero.HeavyCooldown <= 0f, FlyingPressed = sim.World.Hero.FlyingCooldown <= 0f, UltPressed = sim.World.Hero.Intent >= sim.World.Hero.MaxIntent }
            : default;
        for (int i = 0; i < 40; i++)
        {
            sim.Step(Dt, Aim());
            refill?.Invoke(sim);
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        long before = GC.GetTotalAllocatedBytes(false);
        int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
        var samples = new double[frames];
        int aliveMin = int.MaxValue, aliveMax = 0, projPeak = 0, fxPeak = 0;
        long aliveSum = 0;
        long memoryPeak = GC.GetTotalMemory(false);
        for (int i = 0; i < frames; i++)
        {
            long t0 = Stopwatch.GetTimestamp();
            sim.Step(Dt, Aim());
            samples[i] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
            refill?.Invoke(sim);
            int alive = 0;
            foreach (var enemy in sim.World.Enemies)
                if (!enemy.Dead) alive++;
            aliveSum += alive;
            if (alive < aliveMin) aliveMin = alive;
            if (alive > aliveMax) aliveMax = alive;
            var world = sim.World;
            int proj = world.Waves.Count + world.FlyingSwords.Count + world.EnemyShots.Count;
            int fx = world.Particles.Count + world.LightningBolts.Count + world.FireRings.Count + world.Slashes.Count + world.DamageNumbers.Count;
            if (proj > projPeak) projPeak = proj;
            if (fx > fxPeak) fxPeak = fx;
            long memory = GC.GetTotalMemory(false);
            if (memory > memoryPeak) memoryPeak = memory;
        }
        long alloc = GC.GetTotalAllocatedBytes(false) - before;
        Array.Sort(samples);
        double sum = 0;
        foreach (double sample in samples) sum += sample;
        double seconds = frames / 60.0;
        return "  {\"mode\":\"" + mode + "\",\"batch\":" + batch + ",\"enemies\":" + count
            + ",\"seed\":" + (20261217 + batch)
            + ",\"frames\":" + frames
            + ",\"logic_ticks\":" + frames
            + ",\"config\":\"Debug\""
            + ",\"mean_ms\":" + (sum / frames).ToString("F4", CultureInfo.InvariantCulture)
            + ",\"p50_ms\":" + samples[frames / 2].ToString("F4", CultureInfo.InvariantCulture)
            + ",\"p95_ms\":" + samples[(int)(frames * 0.95)].ToString("F4", CultureInfo.InvariantCulture)
            + ",\"p99_ms\":" + samples[(int)(frames * 0.99)].ToString("F4", CultureInfo.InvariantCulture)
            + ",\"max_ms\":" + samples[frames - 1].ToString("F4", CultureInfo.InvariantCulture)
            + ",\"alloc_bytes\":" + alloc
            + ",\"alloc_per_frame\":" + (alloc / frames)
            + ",\"alloc_per_second\":" + ((long)(alloc / seconds))
            + ",\"gc0\":" + (GC.CollectionCount(0) - gc0)
            + ",\"gc1\":" + (GC.CollectionCount(1) - gc1)
            + ",\"gc2\":" + (GC.CollectionCount(2) - gc2)
            + ",\"memory_peak\":" + memoryPeak
            + ",\"alive_min\":" + aliveMin
            + ",\"alive_mean\":" + (aliveSum / (double)frames).ToString("F1", CultureInfo.InvariantCulture)
            + ",\"alive_max\":" + aliveMax
            + ",\"projectiles\":" + projPeak
            + ",\"effects\":" + fxPeak
            + ",\"particle_pool\":" + sim.PooledParticles
            + ",\"number_pool\":" + sim.PooledNumbers + "}";
    }

    private static string BenchSummary(string body)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(body);
        var groups = new Dictionary<string, List<System.Text.Json.JsonElement>>();
        foreach (var row in doc.RootElement.EnumerateArray())
        {
            string key = row.GetProperty("mode").GetString() + ":" + row.GetProperty("enemies").GetInt32();
            if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<System.Text.Json.JsonElement>();
            list.Add(row);
        }
        var sb = new StringBuilder();
        sb.Append("{\"schema_version\":2,\"note\":\"Headless combat step time. It is not a rendered frame time and does not imply a frame rate.\"");
        sb.Append(",\"godot\":\"4.7.2\",\"dotnet\":\"").Append(System.Environment.Version).Append("\",\"os\":\"").Append(System.Environment.OSVersion).Append('"');
        sb.Append(",\"config\":\"Debug\",\"batches\":3,\"warmup_frames\":40,\"sample_frames\":180,\"gpu_ms\":null,\"groups\":[");
        bool first = true;
        foreach (var pair in groups)
        {
            if (!first) sb.Append(',');
            first = false;
            double mean = 0, p95 = 0, alive = 0;
            int aliveMin = int.MaxValue, aliveMax = 0;
            long alloc = 0;
            foreach (var row in pair.Value)
            {
                mean += row.GetProperty("mean_ms").GetDouble();
                p95 += row.GetProperty("p95_ms").GetDouble();
                alive += row.GetProperty("alive_mean").GetDouble();
                aliveMin = Math.Min(aliveMin, row.GetProperty("alive_min").GetInt32());
                aliveMax = Math.Max(aliveMax, row.GetProperty("alive_max").GetInt32());
                alloc += row.GetProperty("alloc_bytes").GetInt64();
            }
            int n = pair.Value.Count;
            var sample = pair.Value[0];
            sb.Append("{\"mode\":\"").Append(sample.GetProperty("mode").GetString())
                .Append("\",\"enemies\":").Append(sample.GetProperty("enemies").GetInt32())
                .Append(",\"batches\":").Append(n)
                .Append(",\"mean_ms\":").Append((mean / n).ToString("F4", CultureInfo.InvariantCulture))
                .Append(",\"p95_ms\":").Append((p95 / n).ToString("F4", CultureInfo.InvariantCulture))
                .Append(",\"alive_min\":").Append(aliveMin)
                .Append(",\"alive_mean\":").Append((alive / n).ToString("F1", CultureInfo.InvariantCulture))
                .Append(",\"alive_max\":").Append(aliveMax)
                .Append(",\"alloc_bytes\":").Append(alloc / n)
                .Append('}');
        }
        sb.Append("]}");
        return sb.ToString();
    }

    private static void WriteCsv(string path, List<FightRow> rows)
    {
        using var csv = new StreamWriter(path, false, new UTF8Encoding(false));
        csv.WriteLine("schema,id,seed,preset,scene,fixture,strategy,aim,success,frames,combat_s,hitstop_s,end,kills,peak,damage,taken,damage_light,damage_heavy,damage_dash,damage_flying,damage_ult,damage_net,damage_garden,damage_fault,damage_chain,damage_echo,damage_burn,damage_ring,damage_lotus,auto_light,auto_heavy,auto_flying,light_casts,heavy_casts,flying_casts,light_auto,heavy_auto,flying_auto,light_whiff,heavy_whiff,flying_whiff,heavy_idle_s,flying_idle_s,formation_casts,first_formation_s,formation_gap_s,formation_gaps,proj_peak,fx_peak");
        foreach (var row in rows)
        {
            csv.WriteLine(string.Join(",",
                Schema, Csv(row.Id), row.Seed, row.Preset, row.Scene, row.Fixture ? 1 : 0, row.Strategy, row.Aim, row.Success,
                row.Frames, F(row.Combat), F(row.Hitstop), row.End, row.Kills, row.Peak, F(row.Damage), F(row.Taken),
                F(row.Channels[0]), F(row.Channels[1]), F(row.Channels[2]), F(row.Channels[3]), F(row.Channels[4]),
                F(row.Channels[5]), F(row.Channels[6]), F(row.Channels[7]), F(row.Channels[8]), F(row.Channels[9]),
                F(row.Channels[10]), F(row.Channels[11]), F(row.Channels[12]),
                F(row.AutoChannels[0]), F(row.AutoChannels[1]), F(row.AutoChannels[3]),
                row.LightCasts, row.HeavyCasts, row.FlyingCasts, row.LightAuto, row.HeavyAuto, row.FlyingAuto,
                Opt(row.LightWhiff), Opt(row.HeavyWhiff), Opt(row.FlyingWhiff), Opt(row.HeavyIdle), Opt(row.FlyingIdle),
                row.Formations, Opt(row.FirstFormation), Opt(row.FormationGap), row.FormationGaps, row.ProjPeak, row.FxPeak));
        }
    }

    internal static void CheckAggregates()
    {
        var rows = new List<FightRow>
        {
            SampleRow("clear", "clear", 2f), SampleRow("clear", "clear", 4f), SampleRow("clear", "timeout", 12f),
            SampleRow("boss", "boss", 5f), SampleRow("boss", "timeout", 12f),
            SampleRow("survive", "survived", 12f), SampleRow("survive", "death", 3f)
        };
        using var doc = System.Text.Json.JsonDocument.Parse(Summarize(rows));
        var goals = doc.RootElement.GetProperty("goals");
        var clear = goals.GetProperty("clear").GetProperty("all");
        var boss = goals.GetProperty("boss").GetProperty("all");
        var live = goals.GetProperty("survive").GetProperty("all");
        if (clear.GetProperty("n").GetInt32() != 3 || Math.Abs(clear.GetProperty("clear_rate").GetDouble() - 2.0 / 3.0) > 1e-4)
            throw new InvalidOperationException("clear rate used the wrong denominator");
        if (Math.Abs(clear.GetProperty("clear_mean_s").GetDouble() - 3.0) > 1e-3)
            throw new InvalidOperationException("failed fights entered the clear-time mean");
        if (boss.GetProperty("n").GetInt32() != 2 || Math.Abs(boss.GetProperty("kill_rate").GetDouble() - 0.5) > 1e-4)
            throw new InvalidOperationException("boss rate used the wrong denominator");
        if (live.GetProperty("n").GetInt32() != 2 || Math.Abs(live.GetProperty("survival_rate").GetDouble() - 0.5) > 1e-4)
            throw new InvalidOperationException("survival rate used the wrong denominator");
    }

    private static FightRow SampleRow(string success, string end, float combat) => new()
    {
        Success = success, End = end, Combat = combat, Damage = 10f, Taken = 1f, Kills = 2, Peak = 4, Id = success + end
    };

    private static string Summarize(List<FightRow> rows)
    {
        var sb = new StringBuilder();
        sb.Append("{\"schema_version\":").Append(Schema).Append(",\"rows\":").Append(rows.Count).Append(",\"goals\":{");
        WriteGoal(sb, "clear", rows, "clear");
        sb.Append(',');
        WriteGoal(sb, "boss", rows, "boss");
        sb.Append(',');
        WriteGoal(sb, "survive", rows, "survive");
        sb.Append("}}");
        return sb.ToString();
    }

    private static void WriteGoal(StringBuilder sb, string name, List<FightRow> rows, string success)
    {
        sb.Append('"').Append(name).Append("\":{");
        bool first = true;
        void One(string label, Predicate<FightRow> match)
        {
            var set = new List<FightRow>();
            foreach (var row in rows)
                if (row.Success == success && match(row)) set.Add(row);
            if (!first) sb.Append(',');
            first = false;
            sb.Append('"').Append(label).Append("\":");
            AppendGoal(sb, label, set, success);
        }
        One("all", _ => true);
        foreach (var strategy in Strategies)
        {
            string id = strategy.Id;
            One(id, row => row.Strategy == id);
        }
        sb.Append('}');
    }

    private static void AppendGoal(StringBuilder sb, string name, List<FightRow> rows, string success)
    {
        int n = rows.Count;
        int clears = 0, deaths = 0, timeouts = 0, survived = 0, bosses = 0;
        double damage = 0, taken = 0, combat = 0, kills = 0, peak = 0;
        var successTimes = new List<float>();
        var channels = new double[HitSources.Count];
        foreach (var row in rows)
        {
            if (row.End == "clear") { clears++; if (success == "clear") successTimes.Add(row.Combat); }
            if (row.End == "death") deaths++;
            if (row.End == "timeout") timeouts++;
            if (row.End == "survived") { survived++; if (success == "survive") successTimes.Add(row.Combat); }
            if (row.End == "boss") { bosses++; if (success == "boss") successTimes.Add(row.Combat); }
            damage += row.Damage; taken += row.Taken; combat += row.Combat; kills += row.Kills; peak += row.Peak;
            for (int i = 0; i < HitSources.Count; i++) channels[i] += row.Channels[i];
        }
        string Rate(int count) => n == 0 ? "null" : Num(count / (double)n);
        sb.Append("{\"name\":\"").Append(name).Append("\",\"n\":").Append(n)
            .Append(",\"deaths\":").Append(deaths).Append(",\"death_rate\":").Append(Rate(deaths))
            .Append(",\"timeouts\":").Append(timeouts).Append(",\"timeout_rate\":").Append(Rate(timeouts))
            .Append(",\"damage_mean\":").Append(n == 0 ? "null" : Num(damage / n))
            .Append(",\"taken_mean\":").Append(n == 0 ? "null" : Num(taken / n));
        if (success == "clear")
            sb.Append(",\"clears\":").Append(clears).Append(",\"clear_rate\":").Append(Rate(clears))
                .Append(",\"clear_mean_s\":").Append(successTimes.Count == 0 ? "null" : Num(Mean(successTimes)))
                .Append(",\"clear_median_s\":").Append(successTimes.Count == 0 ? "null" : Num(Percentile(successTimes, 0.5)))
                .Append(",\"clear_p90_s\":").Append(successTimes.Count == 0 ? "null" : Num(Percentile(successTimes, 0.9)))
                .Append(",\"clear_p95_s\":").Append(successTimes.Count == 0 ? "null" : Num(Percentile(successTimes, 0.95)));
        if (success == "boss")
            sb.Append(",\"kills\":").Append(bosses).Append(",\"kill_rate\":").Append(Rate(bosses))
                .Append(",\"kill_mean_s\":").Append(successTimes.Count == 0 ? "null" : Num(Mean(successTimes)));
        if (success == "survive")
        {
            double seconds = Math.Max(0.001, combat);
            sb.Append(",\"survived\":").Append(survived).Append(",\"survival_rate\":").Append(Rate(survived))
                .Append(",\"combat_mean_s\":").Append(successTimes.Count == 0 ? "null" : Num(Mean(successTimes)))
                .Append(",\"kills_per_s\":").Append(n == 0 ? "null" : Num(kills / seconds))
                .Append(",\"taken_per_s\":").Append(n == 0 ? "null" : Num(taken / seconds))
                .Append(",\"peak_mean\":").Append(n == 0 ? "null" : Num(peak / n));
        }
        sb.Append(",\"channels\":{");
        for (int i = 0; i < HitSources.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append('"').Append(HitSources.Names[i]).Append("\":").Append(n == 0 ? "null" : Num(channels[i] / n));
        }
        sb.Append("}}");
    }

    private static string SummaryText(List<FightRow> rows)
    {
        var sb = new StringBuilder();
        sb.Append("rows=").Append(rows.Count).Append('\n');
        sb.AppendLine("goal,group,n,success_rate,death_rate,timeout_rate");
        void Line(string goal, string success, string name, Predicate<FightRow> match)
        {
            int n = 0, ok = 0, deaths = 0, timeouts = 0;
            foreach (var row in rows)
            {
                if (row.Success != success || !match(row)) continue;
                n++;
                if (row.End == goal) ok++;
                if (row.End == "death") deaths++;
                if (row.End == "timeout") timeouts++;
            }
            if (n == 0) return;
            sb.Append(success).Append(',').Append(name).Append(',').Append(n).Append(',')
                .Append((ok / (double)n).ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                .Append((deaths / (double)n).ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                .Append((timeouts / (double)n).ToString("F3", CultureInfo.InvariantCulture)).AppendLine();
        }
        foreach (var strategy in Strategies)
        {
            string id = strategy.Id;
            Line("clear", "clear", id, row => row.Strategy == id);
            Line("boss", "boss", id, row => row.Strategy == id);
            Line("survived", "survive", id, row => row.Strategy == id);
        }
        Line("clear", "clear", "all", _ => true);
        Line("boss", "boss", "all", _ => true);
        Line("survived", "survive", "all", _ => true);
        return sb.ToString();
    }

    private static string Anomalies(List<FightRow> rows)
    {
        var seen = new HashSet<string>();
        var sb = new StringBuilder();
        sb.Append('[');
        bool first = true;
        void Add(string kind, string id, string detail)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append("{\"kind\":\"").Append(kind).Append("\",\"id\":\"").Append(id).Append("\",\"detail\":\"").Append(detail).Append("\"}");
        }
        foreach (var row in rows)
        {
            if (!seen.Add(row.Id)) Add("duplicate-id", row.Id, "repeated");
            if (!float.IsFinite(row.Combat) || !float.IsFinite(row.Damage) || !float.IsFinite(row.Taken))
                Add("non-finite", row.Id, "combat or damage");
            if (row.LightWhiff is float lw && !float.IsFinite(lw)) Add("non-finite", row.Id, "light whiff");
            if (row.Frames < 0 || row.Kills < 0) Add("negative", row.Id, "counts");
        }
        int expected = rows.Count;
        if (seen.Count != expected) Add("count", "all", seen.Count + "/" + expected);
        sb.Append(']');
        return sb.ToString();
    }

    private static string Example(FightRow row)
    {
        return "{\"schema_version\":" + Schema + ",\"id\":\"" + row.Id + "\",\"seed\":" + row.Seed
            + ",\"preset\":" + row.Preset + ",\"scene\":\"" + row.Scene + "\",\"fixture\":" + (row.Fixture ? "true" : "false")
            + ",\"strategy\":\"" + row.Strategy + "\",\"aim\":\"" + row.Aim + "\",\"success\":\"" + row.Success
            + "\",\"frames\":" + row.Frames + ",\"observe_frames\":" + ObserveFrames
            + ",\"combat_s\":" + F(row.Combat) + ",\"hitstop_s\":" + F(row.Hitstop)
            + ",\"end\":\"" + row.End + "\",\"kills\":" + row.Kills + ",\"damage\":" + F(row.Damage)
            + ",\"taken\":" + F(row.Taken) + ",\"heavy_whiff\":" + (row.HeavyWhiff is float hw ? F(hw) : "null")
            + ",\"first_formation_s\":" + (row.FirstFormation is float ff ? F(ff) : "null") + "}";
    }

    private static void WriteManifest(string dir, int samples, int[] seeds, bool mini)
    {
        var seedList = new StringBuilder();
        var sceneList = new StringBuilder();
        var strategyList = new StringBuilder();
        for (int i = 0; i < seeds.Length; i++)
        {
            if (i > 0) seedList.Append(',');
            seedList.Append(seeds[i]);
        }
        int scenes = mini ? 2 : Scenes.Length;
        int strategies = mini ? 3 : Strategies.Length;
        for (int i = 0; i < scenes; i++)
        {
            if (i > 0) sceneList.Append(',');
            sceneList.Append('"').Append(Scenes[i].Id).Append('"');
        }
        for (int i = 0; i < strategies; i++)
        {
            if (i > 0) strategyList.Append(',');
            strategyList.Append('"').Append(Strategies[i].Id).Append('"');
        }
        string godot = "4.7.2";
        try
        {
            var info = Engine.GetVersionInfo();
            godot = info["major"] + "." + info["minor"] + "." + info["patch"];
        }
        catch (Exception) { }
        string json = "{\"schema_version\":" + Schema
            + ",\"git_commit\":\"" + ReadCommit() + "\""
            + ",\"run_id\":\"" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture) + "\""
            + ",\"created_at\":\"" + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) + "\""
            + ",\"godot_version\":\"" + godot + "\""
            + ",\"dotnet_version\":\"" + System.Environment.Version + "\""
            + ",\"platform\":\"" + System.Environment.OSVersion.Platform + " " + System.Environment.OSVersion.Version + "\""
            + ",\"simulation_rate\":60"
            + ",\"observe_frames\":" + ObserveFrames
            + ",\"mini\":" + (mini ? "true" : "false")
            + ",\"seed_list\":[" + seedList + "]"
            + ",\"scenario_list\":[" + sceneList + "]"
            + ",\"strategy_list\":[" + strategyList + "]"
            + ",\"sample_count\":" + samples + "}";
        File.WriteAllText(Path.Combine(dir, "run-manifest.json"), json);
    }

    private static string ReadCommit()
    {
        try
        {
            string project = ProjectSettings.GlobalizePath("res://").TrimEnd('\\', '/');
            string root = Directory.GetParent(project)?.FullName ?? project;
            string head = File.ReadAllText(Path.Combine(root, ".git", "HEAD")).Trim();
            if (head.StartsWith("ref:", StringComparison.Ordinal))
            {
                string rel = head.Substring(4).Trim().Replace('/', Path.DirectorySeparatorChar);
                return File.ReadAllText(Path.Combine(root, ".git", rel)).Trim();
            }
            return head;
        }
        catch (Exception)
        {
            return "unknown";
        }
    }

    private static double Mean(List<float> values)
    {
        double sum = 0;
        foreach (float value in values) sum += value;
        return sum / values.Count;
    }

    private static double Percentile(List<float> values, double p)
    {
        values.Sort();
        int index = (int)Math.Clamp(Math.Ceiling(p * values.Count) - 1, 0, values.Count - 1);
        return values[index];
    }

    private static string F(float value) => value.ToString("F3", CultureInfo.InvariantCulture);
    private static string Num(double value) => value.ToString("F4", CultureInfo.InvariantCulture);
    private static string Opt(float? value) => value is float number ? F(number) : "";
    private static string Csv(string value) => value.Replace(",", "");

    private static string OutputDir()
    {
        string project = ProjectSettings.GlobalizePath("res://").TrimEnd('\\', '/');
        // An embedded PCK does not have a physical res:// folder. In a source
        // checkout keep the historical sibling ink-out; exported diagnostics belong
        // to this user's writable data directory, never the installation directory.
        string dir = Path.IsPathFullyQualified(project) && File.Exists(Path.Combine(project, "project.godot"))
            ? Path.Combine(Directory.GetParent(project)?.FullName ?? project, "ink-out")
            : Path.Combine(OS.GetUserDataDir(), "ink-out");
        Directory.CreateDirectory(dir);
        return dir;
    }
}
