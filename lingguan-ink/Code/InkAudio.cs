using System;
using System.Collections.Generic;
using Godot;

namespace LingguanInk;

public partial class InkAudio : Node
{
    private const int SampleRate = 22050;
    private readonly Dictionary<string, AudioStreamWav> _streams = new();
    private readonly List<AudioStreamPlayer> _pool = new();
    private readonly Random _rng = new(9917);
    private int _cursor;

    public override void _Ready()
    {
        for (int i = 0; i < 16; i++)
        {
            var p = new AudioStreamPlayer { VolumeDb = -9.5f };
            AddChild(p);
            _pool.Add(p);
        }

        _streams["slash"] = BuildWhoosh(0.14f, 680f, 190f, 0.55f);
        _streams["slash_heavy"] = BuildWhoosh(0.22f, 520f, 110f, 0.82f);
        _streams["heavy"] = BuildHeavyBoom(0.30f);
        _streams["hit"] = BuildHitCrisp(0.09f);
        _streams["dash"] = BuildWhoosh(0.16f, 920f, 340f, 0.45f);
        _streams["flying"] = BuildChime(0.24f, 980f, 1480f);
        _streams["thunder"] = BuildThunder(0.22f);
        _streams["fire"] = BuildWhoosh(0.20f, 340f, 95f, 0.70f);
        _streams["ult"] = BuildUltBell(0.65f);
        _streams["hurt"] = BuildHeavyBoom(0.18f);
        _streams["chime"] = BuildChime(0.22f, 660f, 990f);
        _streams["step"] = BuildFootstep(0.055f);
        _streams["xp"] = BuildChime(0.10f, 1180f, 1560f);
        _streams["levelup"] = BuildLevelUpGong(0.55f);
        _streams["array"] = BuildChime(.42f, 740f, 1108f);
        _streams["net"] = BuildThunder(.44f);
        _streams["garden"] = BuildWhoosh(.62f, 620f, 92f, .74f);
        _streams["fault"] = BuildHeavyBoom(.24f);
        _streams["boss"] = BuildBossHorn(0.85f);
    }

    public void Play(string cue)
    {
        if (!_streams.TryGetValue(cue, out var stream) || _pool.Count == 0)
            return;

        var player = _pool[_cursor];
        _cursor = (_cursor + 1) % _pool.Count;
        player.Stream = stream;
        player.PitchScale = cue == "xp"
            ? 0.96f + (float)_rng.NextDouble() * 0.22f
            : 0.93f + (float)_rng.NextDouble() * 0.14f;
        player.VolumeDb = cue switch
        {
            "ult" or "boss" or "levelup" => -5.5f,
            "step" => -19.5f,
            "xp" => -16.0f,
            "hit" => -11.5f,
            _ => -9.0f
        };
        player.Play();
    }

    private AudioStreamWav MakeWav(float[] samples)
    {
        byte[] data = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short v = (short)(Mathf.Clamp(samples[i], -1f, 1f) * 32000f);
            data[i * 2] = (byte)(v & 0xFF);
            data[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
        }
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = data
        };
    }

    private AudioStreamWav BuildFootstep(float dur)
    {
        int n = (int)(SampleRate * dur);
        float[] s = new float[n];
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float env = Mathf.Exp(-t * 22f);
            float noise = (float)(_rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, noise, 0.24f);
            s[i] = (lp * 0.7f + Mathf.Sin(t * 22f) * 0.3f) * env * 0.65f;
        }
        return MakeWav(s);
    }

    private AudioStreamWav BuildWhoosh(float dur, float fStart, float fEnd, float gain)
    {
        int n = (int)(SampleRate * dur);
        float[] s = new float[n];
        float phase = 0f;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float env = Mathf.Sin(t * Mathf.Pi) * (1f - t * 0.35f);
            float freq = Mathf.Lerp(fStart, fEnd, t);
            phase += freq / SampleRate * Mathf.Tau;
            float noise = (float)(_rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, noise, 0.18f + (1f - t) * 0.3f);
            s[i] = (lp * 0.72f + Mathf.Sin(phase) * 0.28f) * env * gain;
        }
        return MakeWav(s);
    }

    private AudioStreamWav BuildHitCrisp(float dur)
    {
        int n = (int)(SampleRate * dur);
        float[] s = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float env = Mathf.Exp(-t * 16f);
            float freq = Mathf.Lerp(420f, 88f, t);
            phase += freq / SampleRate * Mathf.Tau;
            float crack = (float)(_rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 28f);
            s[i] = (Mathf.Sin(phase) * 0.65f + crack * 0.55f) * env * 0.85f;
        }
        return MakeWav(s);
    }

    private AudioStreamWav BuildHeavyBoom(float dur)
    {
        int n = (int)(SampleRate * dur);
        float[] s = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float env = Mathf.Exp(-t * 7.5f);
            float freq = Mathf.Lerp(210f, 52f, t);
            phase += freq / SampleRate * Mathf.Tau;
            float noise = (float)(_rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 11f);
            s[i] = (Mathf.Sin(phase) * 0.75f + noise * 0.35f) * env * 0.9f;
        }
        return MakeWav(s);
    }

    private AudioStreamWav BuildThunder(float dur)
    {
        int n = (int)(SampleRate * dur);
        float[] s = new float[n];
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float env = Mathf.Exp(-t * 9f);
            float raw = (float)(_rng.NextDouble() * 2.0 - 1.0);
            float crackle = _rng.NextDouble() < 0.08 ? raw * 1.4f : raw * 0.5f;
            lp = Mathf.Lerp(lp, crackle, 0.42f);
            s[i] = lp * env * 0.75f;
        }
        return MakeWav(s);
    }

    private AudioStreamWav BuildChime(float dur, float f1, float f2)
    {
        int n = (int)(SampleRate * dur);
        float[] s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float env = Mathf.Exp(-t * 8.5f);
            float sec = (float)i / SampleRate;
            s[i] = (Mathf.Sin(sec * f1 * Mathf.Tau) * 0.55f + Mathf.Sin(sec * f2 * Mathf.Tau) * 0.35f) * env * 0.65f;
        }
        return MakeWav(s);
    }

    private AudioStreamWav BuildUltBell(float dur)
    {
        int n = (int)(SampleRate * dur);
        float[] s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float sec = (float)i / SampleRate;
            float env = Mathf.Exp(-t * 4.2f);
            float bell = Mathf.Sin(sec * 293.6f * Mathf.Tau) * 0.45f
                       + Mathf.Sin(sec * 587.3f * Mathf.Tau) * 0.30f
                       + Mathf.Sin(sec * 880.0f * Mathf.Tau) * 0.18f;
            float sub = Mathf.Sin(sec * 98f * Mathf.Tau) * Mathf.Exp(-t * 7f) * 0.4f;
            s[i] = (bell * env + sub) * 0.85f;
        }
        return MakeWav(s);
    }

    private AudioStreamWav BuildLevelUpGong(float dur)
    {
        int n = (int)(SampleRate * dur);
        float[] s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float sec = (float)i / SampleRate;
            float env = Mathf.Sin(Mathf.Min(1f, t * 8f) * Mathf.Pi * 0.5f) * Mathf.Exp(-t * 4.0f);
            float chord = Mathf.Sin(sec * 440f * Mathf.Tau) * 0.35f
                        + Mathf.Sin(sec * 554.4f * Mathf.Tau) * 0.30f
                        + Mathf.Sin(sec * 659.3f * Mathf.Tau) * 0.28f;
            s[i] = chord * env * 0.8f;
        }
        return MakeWav(s);
    }

    private AudioStreamWav BuildBossHorn(float dur)
    {
        int n = (int)(SampleRate * dur);
        float[] s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float sec = (float)i / SampleRate;
            float env = Mathf.Sin(Mathf.Min(1f, t * 5f) * Mathf.Pi * 0.5f) * Mathf.Exp(-t * 2.6f);
            float f = Mathf.Lerp(118f, 92f, t);
            float wave = Mathf.Sin(sec * f * Mathf.Tau) * 0.5f + Mathf.Sin(sec * f * 2f * Mathf.Tau) * 0.25f + Mathf.Sin(sec * f * 3f * Mathf.Tau) * 0.15f;
            s[i] = wave * env * 0.88f;
        }
        return MakeWav(s);
    }
}
