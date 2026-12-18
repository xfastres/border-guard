using System;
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
    private static readonly int[] Counts = { 50, 100, 200, 400, 600 };
    private static readonly (string Name, int Preset, bool Assist)[] Profiles =
    {
        ("light", 1, false),
        ("thunder", 2, true),
        ("lantern", 3, true),
        ("formation", 4, true),
        ("sustained", 6, true)
    };

    private static readonly string[] Scenes = { "dense", "spread", "tough", "mixed", "trickle", "boss" };
    private static readonly string[] Strategies = { "auto", "assist", "cast", "gather", "dash", "face" };
    private static readonly int[] Seeds = { 20261217, 20261218, 20261219 };

    public static void Benchmark()
    {
        var dir = OutputDir();
        var path = Path.Combine(dir, "benchmark.json");
        var sb = new StringBuilder();
        sb.Append("[\n");
        bool first = true;
        const int frames = 240;
        foreach (int count in Counts)
        foreach (var profile in Profiles)
        {
            if (!first) sb.Append(",\n");
            first = false;
            sb.Append(Measure(profile.Name, count, profile.Preset, profile.Assist, frames));
        }
        sb.Append("\n]\n");
        File.WriteAllText(path, sb.ToString());
        GD.Print($"INK BENCH {path}");
    }

    public static void Balance()
    {
        var dir = OutputDir();
        var path = Path.Combine(dir, "balance.csv");
        var summary = Path.Combine(dir, "balance-summary.txt");
        int rows = 0;
        using (var csv = new StreamWriter(path, false, new UTF8Encoding(false)))
        {
            csv.WriteLine("seed,preset,scene,strategy,frames,seconds,clear,kills,per_minute,dps,light_share,heavy_miss,flying_miss,taken,death,survived,peak,heavy_idle,flying_idle,formation_casts,first_formation,light,heavy,flying,chain,net,garden,fault,proj_peak,fx_peak");
            foreach (int seed in Seeds)
            for (int preset = 1; preset <= 6; preset++)
            for (int scene = 0; scene < Scenes.Length; scene++)
            for (int strategy = 0; strategy < Strategies.Length; strategy++)
            {
                csv.WriteLine(Fight(seed, preset, scene, strategy).ToString(CultureInfo.InvariantCulture));
                rows++;
            }
        }
        var lines = new StringBuilder();
        lines.Append("rows=").Append(rows).Append('\n');
        lines.Append(Summarize(path));
        File.WriteAllText(summary, lines.ToString());
        GD.Print($"INK BALANCE rows={rows} {path}");
    }

    private static string Measure(string name, int count, int preset, bool assist, int frames)
    {
        var sim = new CombatSimulation(true) { Invincible = true, Assist = assist, AutoSlash = true };
        sim.Reset();
        sim.ApplyPreset(preset);
        sim.PracticePack(count, 20261217);
        sim.World.ManualOpen = false;
        for (int i = 0; i < 30; i++) sim.Step(Dt, default);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        long before = GC.GetTotalAllocatedBytes(false);
        int gc0 = GC.CollectionCount(0);
        var samples = new double[frames];
        for (int i = 0; i < frames; i++)
        {
            long t0 = Stopwatch.GetTimestamp();
            sim.Step(Dt, default);
            samples[i] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        }
        long alloc = GC.GetTotalAllocatedBytes(false) - before;
        int collections = GC.CollectionCount(0) - gc0;
        Array.Sort(samples);
        double sum = 0;
        foreach (double sample in samples) sum += sample;
        var world = sim.World;
        int projectiles = world.Waves.Count + world.FlyingSwords.Count + world.EnemyShots.Count;
        int effects = world.Particles.Count + world.LightningBolts.Count + world.FireRings.Count + world.Slashes.Count;
        return "  {\"profile\":\"" + name + "\",\"enemies\":" + count
            + ",\"frames\":" + frames
            + ",\"mean_ms\":" + (sum / frames).ToString("F4", CultureInfo.InvariantCulture)
            + ",\"p50_ms\":" + samples[frames / 2].ToString("F4", CultureInfo.InvariantCulture)
            + ",\"p95_ms\":" + samples[(int)(frames * 0.95)].ToString("F4", CultureInfo.InvariantCulture)
            + ",\"p99_ms\":" + samples[(int)(frames * 0.99)].ToString("F4", CultureInfo.InvariantCulture)
            + ",\"max_ms\":" + samples[frames - 1].ToString("F4", CultureInfo.InvariantCulture)
            + ",\"alloc_bytes\":" + alloc
            + ",\"gc0\":" + collections
            + ",\"alive\":" + world.Enemies.Count
            + ",\"projectiles\":" + projectiles
            + ",\"effects\":" + effects + "}";
    }

    private readonly struct Row
    {
        public readonly int Seed, Preset, Scene, Strategy, Frames, Kills, Survived, Peak, Formations, ProjPeak, FxPeak;
        public readonly float Seconds, Clear, PerMinute, Dps, LightShare, HeavyMiss, FlyingMiss, Taken, Death, HeavyIdle, FlyingIdle, FirstFormation;
        public readonly float Light, Heavy, Flying, Chain, Net, Garden, Fault;
        public Row(int seed, int preset, int scene, int strategy, int frames, int kills, int survived, int peak, int formations, int projPeak, int fxPeak,
            float seconds, float clear, float perMinute, float dps, float lightShare, float heavyMiss, float flyingMiss, float taken, float death, float heavyIdle, float flyingIdle, float firstFormation,
            float light, float heavy, float flying, float chain, float net, float garden, float fault)
        {
            Seed = seed; Preset = preset; Scene = scene; Strategy = strategy; Frames = frames; Kills = kills; Survived = survived; Peak = peak; Formations = formations; ProjPeak = projPeak; FxPeak = fxPeak;
            Seconds = seconds; Clear = clear; PerMinute = perMinute; Dps = dps; LightShare = lightShare; HeavyMiss = heavyMiss; FlyingMiss = flyingMiss; Taken = taken; Death = death; HeavyIdle = heavyIdle; FlyingIdle = flyingIdle; FirstFormation = firstFormation;
            Light = light; Heavy = heavy; Flying = flying; Chain = chain; Net = net; Garden = garden; Fault = fault;
        }
        public string ToString(IFormatProvider culture) =>
            string.Join(",",
                Seed, Preset, Scenes[Scene], Strategies[Strategy], Frames,
                Seconds.ToString("F2", culture), Clear.ToString("F2", culture), Kills,
                PerMinute.ToString("F1", culture), Dps.ToString("F1", culture), LightShare.ToString("F3", culture),
                HeavyMiss.ToString("F3", culture), FlyingMiss.ToString("F3", culture), Taken.ToString("F1", culture),
                Death.ToString("F2", culture), Survived, Peak,
                HeavyIdle.ToString("F2", culture), FlyingIdle.ToString("F2", culture), Formations,
                FirstFormation.ToString("F2", culture),
                Light.ToString("F1", culture), Heavy.ToString("F1", culture), Flying.ToString("F1", culture), Chain.ToString("F1", culture),
                Net.ToString("F1", culture), Garden.ToString("F1", culture), Fault.ToString("F1", culture),
                ProjPeak, FxPeak);
    }

    private static Row Fight(int seed, int preset, int scene, int strategy)
    {
        int count = scene switch { 2 => 24, 4 => 40, 5 => 30, 1 => 80, _ => 100 };
        bool assist = strategy == 1;
        var sim = new CombatSimulation(true)
        {
            Invincible = false,
            Assist = assist,
            AutoSlash = strategy != 2
        };
        sim.Reset();
        sim.ApplyPreset(preset);
        sim.SpawnLab(scene, count, seed);
        var world = sim.World;
        int cap = scene == 4 ? 600 : 900;
        int projPeak = 0, fxPeak = 0;
        float firstFormation = -1f;
        int frame = 0;
        for (; frame < cap; frame++)
        {
            if (world.GameOver || world.Victory) break;
            if (sim.Meter.PackSize > 0 && sim.Meter.ClearTime > 0) break;
            var input = Steer(sim, strategy);
            sim.Step(Dt, input);
            world.AudioEvents.Clear();
            int proj = world.Waves.Count + world.FlyingSwords.Count + world.EnemyShots.Count;
            int fx = world.Particles.Count + world.LightningBolts.Count + world.FireRings.Count + world.ShadowEchoes.Count;
            if (proj > projPeak) projPeak = proj;
            if (fx > fxPeak) fxPeak = fx;
            if (firstFormation < 0 && sim.Meter.Casts[5] + sim.Meter.Casts[6] + sim.Meter.Casts[7] > 0)
                firstFormation = world.ElapsedTime;
        }
        var meter = sim.Meter;
        float seconds = world.ElapsedTime;
        float share = meter.Total <= 0 ? 0 : meter.Damage[0] / meter.Total;
        float heavyMiss = meter.Finished[1] == 0 ? 0 : (float)meter.Misses[1] / meter.Finished[1];
        float flyingMiss = meter.Finished[3] == 0 ? 0 : (float)meter.Misses[3] / meter.Finished[3];
        float perMinute = seconds <= 0 ? 0 : world.KillCount / seconds * 60f;
        float dps = seconds <= 0 ? 0 : meter.Total / seconds;
        return new Row(seed, preset, scene, strategy, frame, world.KillCount, world.Hero.Hp > 0 ? 1 : 0, meter.Peak,
            meter.Casts[5] + meter.Casts[6] + meter.Casts[7], projPeak, fxPeak,
            seconds, meter.ClearTime, perMinute, dps, share, heavyMiss, flyingMiss, meter.Taken,
            world.Hero.Hp > 0 ? -1f : seconds, meter.HeavyReady, meter.FlyingReady, firstFormation,
            meter.Damage[0], meter.Damage[1], meter.Damage[3], meter.Damage[8],
            meter.Damage[5], meter.Damage[6], meter.Damage[7]);
    }

    private static InputFrame Steer(CombatSimulation sim, int strategy)
    {
        var world = sim.World;
        Vector2 centroid = Vector2.Zero;
        int alive = 0;
        float nearest = float.MaxValue;
        foreach (var enemy in world.Enemies)
        {
            if (enemy.Dead) continue;
            centroid += enemy.Pos;
            alive++;
            float distance = enemy.Pos.DistanceSquaredTo(world.Hero.Pos);
            if (distance < nearest) nearest = distance;
        }
        if (alive > 0) centroid /= alive;
        Vector2 toPack = centroid - world.Hero.Pos;
        Vector2 aim = toPack.LengthSquared() > 1f ? toPack.Normalized() : world.Hero.AimDir;
        bool readyHeavy = world.Hero.HeavyCooldown <= 0f && world.HitstopTimer <= 0f;
        bool readyFlying = world.Hero.FlyingCooldown <= 0f && world.HitstopTimer <= 0f;
        bool readyDash = world.Hero.DashCooldown <= 0f && world.Hero.DashTimer <= 0f && world.HitstopTimer <= 0f;
        return strategy switch
        {
            2 => new InputFrame { AimDir = aim, HeavyPressed = readyHeavy && alive > 0, FlyingPressed = readyFlying && alive > 0 },
            3 => new InputFrame { Move = aim, AimDir = aim },
            4 => new InputFrame { Move = nearest < 180f * 180f ? -aim : aim, AimDir = aim, DashPressed = readyDash && nearest < 150f * 150f },
            5 => new InputFrame { AimDir = aim, HeavyPressed = readyHeavy && alive > 0, FlyingPressed = readyFlying && alive > 0 },
            _ => default
        };
    }

    private static string Summarize(string csvPath)
    {
        var text = File.ReadAllLines(csvPath);
        var sb = new StringBuilder();
        sb.AppendLine("group,rows,survival,mean_clear,mean_kpm,mean_dps,mean_light_share,mean_taken,mean_death");
        void Group(string title, Func<string[], bool> match)
        {
            int rows = 0, survived = 0, clears = 0, deaths = 0;
            double clear = 0, kpm = 0, dps = 0, share = 0, taken = 0, death = 0;
            for (int i = 1; i < text.Length; i++)
            {
                var col = text[i].Split(',');
                if (!match(col)) continue;
                rows++;
                survived += int.Parse(col[15], CultureInfo.InvariantCulture);
                float clearValue = float.Parse(col[6], CultureInfo.InvariantCulture);
                if (clearValue > 0) { clears++; clear += clearValue; }
                kpm += float.Parse(col[8], CultureInfo.InvariantCulture);
                dps += float.Parse(col[9], CultureInfo.InvariantCulture);
                share += float.Parse(col[10], CultureInfo.InvariantCulture);
                taken += float.Parse(col[13], CultureInfo.InvariantCulture);
                float deathValue = float.Parse(col[14], CultureInfo.InvariantCulture);
                if (deathValue >= 0) { deaths++; death += deathValue; }
            }
            if (rows == 0) return;
            sb.Append(title).Append(',').Append(rows).Append(',')
                .Append((survived / (double)rows).ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                .Append(clears == 0 ? "-" : (clear / clears).ToString("F2", CultureInfo.InvariantCulture)).Append(',')
                .Append((kpm / rows).ToString("F1", CultureInfo.InvariantCulture)).Append(',')
                .Append((dps / rows).ToString("F1", CultureInfo.InvariantCulture)).Append(',')
                .Append((share / rows).ToString("F3", CultureInfo.InvariantCulture)).Append(',')
                .Append((taken / rows).ToString("F1", CultureInfo.InvariantCulture)).Append(',')
                .Append(deaths == 0 ? "-" : (death / deaths).ToString("F2", CultureInfo.InvariantCulture))
                .AppendLine();
        }
        Group("all", _ => true);
        for (int preset = 1; preset <= 6; preset++)
        {
            int p = preset;
            Group("preset-" + p, col => col[1] == p.ToString(CultureInfo.InvariantCulture));
        }
        foreach (string scene in Scenes)
            Group("scene-" + scene, col => col[2] == scene);
        foreach (string strategy in Strategies)
            Group("strategy-" + strategy, col => col[3] == strategy);
        return sb.ToString();
    }

    private static string OutputDir()
    {
        string project = ProjectSettings.GlobalizePath("res://").TrimEnd('\\', '/');
        string root = Directory.GetParent(project)?.FullName ?? project;
        string dir = Path.Combine(root, "ink-out");
        Directory.CreateDirectory(dir);
        return dir;
    }
}
