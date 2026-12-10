using Godot;
using System;
using System.Collections.Generic;

namespace BreachProtocol;

/// <summary>
/// Autoload "Sfx". Every sound in the game is requested by id. If a file exists at
/// res://assets/sounds/&lt;id&gt;.ogg|.wav|.mp3 it is used, otherwise a procedural fallback is synthesized.
/// Drop real recordings in that folder with the same name to replace any sound.
/// </summary>
public partial class SoundBank : Node
{
    public static SoundBank I;
    const int Rate = 22050;
    readonly Dictionary<string, AudioStream> _cache = new();
    readonly RandomNumberGenerator _rng = new();
    AudioStreamPlayer _music;

    public override void _Ready()
    {
        I = this;
        ProcessMode = ProcessModeEnum.Always;
        EnsureBus("SFX"); EnsureBus("Music"); EnsureBus("Voice");
        ApplyVolumes();
    }

    static void EnsureBus(string name)
    {
        if (AudioServer.GetBusIndex(name) >= 0) return;
        AudioServer.AddBus();
        int idx = AudioServer.BusCount - 1;
        AudioServer.SetBusName(idx, name);
        AudioServer.SetBusSend(idx, "Master");
    }

    public static void ApplyVolumes()
    {
        var s = Profile.D.Settings;
        void set(string bus, float v)
        {
            int i = AudioServer.GetBusIndex(bus);
            if (i < 0) return;
            AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(Mathf.Max(v, 0.0001f)));
            AudioServer.SetBusMute(i, v <= 0.001f);
        }
        set("Master", s.Master); set("SFX", s.Sfx); set("Music", s.Music); set("Voice", s.Voice);
    }

    static readonly Dictionary<string, bool> _hasFile = new();
    /// <summary>True if a drop-in file exists at res://assets/sounds/&lt;id&gt;.ogg|wav|mp3.</summary>
    public static bool HasFile(string id)
    {
        if (_hasFile.TryGetValue(id, out var h)) return h;
        h = false;
        foreach (var ext in new[] { ".ogg", ".wav", ".mp3" })
            if (ResourceLoader.Exists($"res://assets/sounds/{id}{ext}")) { h = true; break; }
        return _hasFile[id] = h;
    }

    public AudioStream Get(string id)
    {
        if (_cache.TryGetValue(id, out var st)) return st;
        foreach (var ext in new[] { ".ogg", ".wav", ".mp3" })
        {
            var p = $"res://assets/sounds/{id}{ext}";
            if (ResourceLoader.Exists(p)) { st = GD.Load<AudioStream>(p); break; }
        }
        st ??= Synth(id);
        _cache[id] = st;
        return st;
    }

    public static void Play2D(string id, float volDb = 0, float pitch = 1, string bus = "SFX")
    {
        if (I == null) return;
        var p = new AudioStreamPlayer { Stream = I.Get(id), VolumeDb = volDb, PitchScale = pitch, Bus = bus };
        I.AddChild(p);
        p.Finished += p.QueueFree;
        p.Play();
    }

    public static AudioStreamPlayer3D Play3D(string id, Vector3 pos, float volDb = 0, float pitch = 1, float maxDist = 80, Node parent = null, string bus = "SFX")
    {
        if (I == null) return null;
        var p = new AudioStreamPlayer3D
        {
            Stream = I.Get(id), VolumeDb = volDb, PitchScale = pitch, MaxDistance = maxDist, Bus = bus,
            UnitSize = 6, AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
        };
        var host = parent ?? (I.GetTree().CurrentScene as Node) ?? I;
        host.AddChild(p);
        if (parent == null) p.GlobalPosition = pos;
        p.Finished += p.QueueFree;
        p.Play();
        return p;
    }

    public void PlayMusic(string id)
    {
        _music ??= new AudioStreamPlayer { Bus = "Music" };
        if (_music.GetParent() == null) AddChild(_music);
        var st = Get(id);
        if (_music.Stream == st && _music.Playing) return;
        _music.Stream = st;
        _music.VolumeDb = -8;
        _music.Play();
    }

    public void StopMusic() => _music?.Stop();

    // =====================================================================
    // Procedural synthesis
    // =====================================================================
    float N() => _rng.Randf() * 2f - 1f;

    AudioStream Synth(string id)
    {
        _rng.Seed = (ulong)id.GetHashCode() + 12345;
        float[] s = id switch
        {
            "shot_rifle" => Gun(0.32f, 1400, 0.85f, 90, 0.5f),
            "shot_smg" => Gun(0.22f, 1900, 0.75f, 120, 0.4f),
            "shot_pistol" => Gun(0.25f, 1700, 0.8f, 110, 0.45f),
            "shot_heavy" => Gun(0.55f, 900, 1f, 60, 0.75f),
            "shot_shotgun" => Gun(0.6f, 700, 1f, 55, 0.9f),
            "shot_suppressed" => Gun(0.14f, 3500, 0.35f, 200, 0.1f),
            "dry_fire" => Click(0.05f, 3000, 0.5f),
            "mag_out" => Concat(Click(0.04f, 2200, 0.6f), Silence(0.05f), Scrape(0.12f, 0.3f)),
            "mag_in" => Concat(Scrape(0.08f, 0.3f), Click(0.06f, 1600, 0.9f)),
            "bolt" => Concat(Click(0.05f, 2600, 0.8f), Silence(0.08f), Click(0.07f, 1800, 1f)),
            "pump" => Concat(Scrape(0.1f, 0.5f), Click(0.05f, 1500, 0.9f), Silence(0.06f), Scrape(0.08f, 0.4f), Click(0.06f, 1300, 1f)),
            "draw" => Concat(Scrape(0.1f, 0.35f), Click(0.04f, 2400, 0.6f)),
            "knife_draw" => Ring(0.35f, 2800, 0.3f, 6f),
            "knife_swing" => Whoosh(0.22f),
            "knife_hit" => Concat(Thud(0.12f, 90, 0.8f), Splat(0.15f)),
            "knife_flip" => Concat(Whoosh(0.12f), Click(0.03f, 3500, 0.5f), Whoosh(0.12f), Click(0.04f, 3000, 0.6f)),
            "footstep" => Step(),
            "jump" => Thud(0.15f, 70, 0.6f),
            "land" => Thud(0.2f, 55, 0.9f),
            "impact_wood" => Concat(Click(0.02f, 900, 0.7f), Thud(0.1f, 180, 0.5f)),
            "impact_concrete" => Concat(Click(0.03f, 4000, 0.6f), Noise(0.08f, 0.3f, 0.6f)),
            "impact_metal" => Ring(0.25f, 2100, 0.5f, 12f),
            "impact_flesh" => Splat(0.12f),
            "headshot" => Concat(Ring(0.06f, 3200, 0.5f, 30f), Splat(0.18f)),
            "hitmarker" => Click(0.03f, 5000, 0.5f),
            "wood_break" => WoodBreak(0.7f),
            "explosion" => Explosion(1.8f),
            "flashbang" => Concat(Explosion(0.5f), Ring(1.2f, 3600, 0.25f, 1.5f)),
            "tinnitus" => Ring(3.5f, 4200, 0.35f, 0.4f),
            "smoke_hiss" => Noise(3f, 0.25f, 0.15f, true),
            "fire_loop" => Fire(2f),
            "wire" => Concat(Click(0.04f, 2500, 0.5f), Ring(0.3f, 1800, 0.2f, 15f)),
            "beep" => Tone(0.08f, 1800, 0.5f),
            "bomb_beep" => Tone(0.1f, 2200, 0.6f),
            "plant" => Concat(Tone(0.08f, 1200, 0.4f), Silence(0.05f), Tone(0.08f, 1500, 0.4f)),
            "defused" => Concat(Tone(0.12f, 900, 0.5f), Tone(0.2f, 600, 0.5f)),
            "grunt_hurt" => Voice(0.28f, 150, 110, 1f),
            "grunt_hurt2" => Voice(0.22f, 175, 120, 1f),
            "grunt_death" => Voice(0.75f, 140, 70, 1.1f),
            "grunt_jump" => Voice(0.14f, 160, 150, 0.6f),
            "grunt_breath" => Noise(0.6f, 0.15f, 0.1f),
            "ui_click" => Tone(0.04f, 1100, 0.35f),
            "ui_hover" => Tone(0.025f, 1600, 0.15f),
            "ui_back" => Tone(0.05f, 700, 0.35f),
            "purchase" => Concat(Tone(0.07f, 900, 0.4f), Tone(0.07f, 1350, 0.4f), Tone(0.12f, 1800, 0.4f)),
            "case_tick" => Click(0.02f, 2800, 0.5f),
            "reveal_common" => Chord(0.6f, 440, 550),
            "reveal_rare" => Chord(0.8f, 523, 659, 784),
            "reveal_elite" => Chord(1f, 587, 740, 880, 1175),
            "reveal_legendary" => Chord(1.4f, 659, 830, 988, 1319, 1661),
            "reveal_knife" => Concat(Chord(0.4f, 523, 659), Chord(1.6f, 784, 988, 1175, 1568, 2093)),
            "round_win" => Concat(Chord(0.3f, 392, 494), Chord(0.8f, 523, 659, 784)),
            "round_lose" => Concat(Chord(0.3f, 392, 466), Chord(0.8f, 311, 370, 466)),
            "barbwire" => Concat(Scrape(0.2f, 0.4f), Ring(0.2f, 1200, 0.2f, 20f)),
            "throw" => Whoosh(0.18f),
            "bounce" => Click(0.04f, 1400, 0.6f),
            "music_menu" => MenuMusic(),
            _ => Click(0.05f, 1000, 0.4f),
        };
        bool loop = id is "fire_loop" or "smoke_hiss" or "music_menu";
        return ToWav(s, loop);
    }

    static AudioStreamWav ToWav(float[] s, bool loop)
    {
        var bytes = new byte[s.Length * 2];
        for (int i = 0; i < s.Length; i++)
        {
            short v = (short)Mathf.Clamp(s[i] * 32000f, -32767, 32767);
            bytes[i * 2] = (byte)(v & 0xff);
            bytes[i * 2 + 1] = (byte)((v >> 8) & 0xff);
        }
        var w = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Stereo = false, Data = bytes };
        if (loop) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopBegin = 0; w.LoopEnd = s.Length; }
        return w;
    }

    static int Len(float sec) => Mathf.Max(1, (int)(sec * Rate));
    static float[] Silence(float sec) => new float[Len(sec)];

    static float[] Concat(params float[][] parts)
    {
        int n = 0; foreach (var p in parts) n += p.Length;
        var r = new float[n]; int o = 0;
        foreach (var p in parts) { Array.Copy(p, 0, r, o, p.Length); o += p.Length; }
        return r;
    }

    float[] Gun(float dur, float cutoff, float amp, float boomHz, float boom)
    {
        var s = new float[Len(dur)];
        float lp = 0, lp2 = 0, a = Mathf.Clamp(cutoff / Rate * 6.28f, 0.01f, 0.99f);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Exp(-t * 18f / dur) * (t < 0.002f ? t / 0.002f : 1);
            float crack = N() * Mathf.Exp(-t * 90f);
            lp += a * (N() - lp);
            lp2 += 0.08f * (lp - lp2);
            float body = (lp * 0.7f + lp2 * 1.6f) * env;
            float thump = Mathf.Sin(6.28f * boomHz * t * (1f - t * 1.5f)) * Mathf.Exp(-t * 14f) * boom;
            float tail = lp2 * Mathf.Exp(-t * 4f / dur) * 0.6f;
            s[i] = Mathf.Clamp((crack * 0.8f + body + thump + tail) * amp, -1, 1);
        }
        return s;
    }

    float[] Click(float dur, float hz, float amp)
    {
        var s = new float[Len(dur)];
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            s[i] = (Mathf.Sin(6.28f * hz * t) * 0.6f + N() * 0.5f) * Mathf.Exp(-t * 120f) * amp;
        }
        return s;
    }

    float[] Scrape(float dur, float amp)
    {
        var s = new float[Len(dur)]; float lp = 0;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            lp += 0.3f * (N() - lp);
            s[i] = (N() - lp) * Mathf.Sin(Mathf.Pi * t / dur) * amp * (0.6f + 0.4f * Mathf.Sin(t * 300));
        }
        return s;
    }

    float[] Ring(float dur, float hz, float amp, float decay)
    {
        var s = new float[Len(dur)];
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            s[i] = (Mathf.Sin(6.28f * hz * t) + 0.3f * Mathf.Sin(6.28f * hz * 2.76f * t)) * Mathf.Exp(-t * decay) * amp * Mathf.Min(1, t * 400);
        }
        return s;
    }

    float[] Tone(float dur, float hz, float amp)
    {
        var s = new float[Len(dur)];
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float env = Mathf.Min(1, t * 300) * Mathf.Min(1, (dur - t) * 200);
            s[i] = Mathf.Sin(6.28f * hz * t) * env * amp;
        }
        return s;
    }

    float[] Chord(float dur, params float[] hz)
    {
        var s = new float[Len(dur)];
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate, v = 0;
            for (int k = 0; k < hz.Length; k++)
            {
                float st = k * 0.06f;
                if (t < st) continue;
                float tt = t - st;
                v += (Mathf.Sin(6.28f * hz[k] * tt) + 0.25f * Mathf.Sin(12.56f * hz[k] * tt)) * Mathf.Exp(-tt * 2.5f) * Mathf.Min(1, tt * 200);
            }
            s[i] = v * 0.35f / Mathf.Sqrt(hz.Length);
        }
        return s;
    }

    float[] Whoosh(float dur)
    {
        var s = new float[Len(dur)]; float lp = 0;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate, x = t / dur;
            float a = 0.05f + 0.4f * Mathf.Sin(Mathf.Pi * x);
            lp += a * (N() - lp);
            s[i] = lp * Mathf.Sin(Mathf.Pi * x) * 0.9f;
        }
        return s;
    }

    float[] Thud(float dur, float hz, float amp)
    {
        var s = new float[Len(dur)]; float lp = 0;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            lp += 0.05f * (N() - lp);
            s[i] = (Mathf.Sin(6.28f * hz * t * (1 - t)) * 0.8f + lp * 2f) * Mathf.Exp(-t * 25f) * amp;
        }
        return s;
    }

    float[] Splat(float dur)
    {
        var s = new float[Len(dur)]; float lp = 0;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            lp += 0.15f * (N() - lp);
            s[i] = (lp * 1.5f + Mathf.Sin(6.28f * 140 * t) * 0.3f) * Mathf.Exp(-t * 30f) * 0.9f;
        }
        return s;
    }

    float[] Step()
    {
        var s = new float[Len(0.12f)]; float lp = 0;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            lp += 0.12f * (N() - lp);
            s[i] = (lp * 1.6f + N() * 0.15f * Mathf.Exp(-t * 200)) * Mathf.Exp(-t * 40f) * 0.7f;
        }
        return s;
    }

    float[] Noise(float dur, float amp, float lpA, bool smooth = false)
    {
        var s = new float[Len(dur)]; float lp = 0;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            lp += lpA * (N() - lp);
            float env = smooth ? 1f : Mathf.Exp(-t * 6f / dur);
            s[i] = lp * env * amp * 2f;
        }
        return s;
    }

    float[] WoodBreak(float dur)
    {
        var s = new float[Len(dur)]; float lp = 0;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            lp += 0.2f * (N() - lp);
            float crack = (_rng.Randf() < 0.004f * Mathf.Exp(-t * 4) ? 1f : 0f) * N();
            s[i] = Mathf.Clamp(lp * Mathf.Exp(-t * 5f) * 1.2f + crack + Mathf.Sin(6.28f * 120 * t) * Mathf.Exp(-t * 20) * 0.6f, -1, 1);
        }
        // smear the sparse cracks
        for (int i = 1; i < s.Length; i++) s[i] = s[i] * 0.7f + s[i - 1] * 0.3f;
        return s;
    }

    float[] Explosion(float dur)
    {
        var s = new float[Len(dur)]; float lp = 0, lp2 = 0;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            lp += 0.15f * (N() - lp);
            lp2 += 0.02f * (lp - lp2);
            float boom = Mathf.Sin(6.28f * 45 * t * (1 - t * 0.3f)) * Mathf.Exp(-t * 3f);
            s[i] = Mathf.Clamp((N() * Mathf.Exp(-t * 30) + lp * Mathf.Exp(-t * 4) + lp2 * 4f * Mathf.Exp(-t * 1.5f) + boom) * 0.9f, -1, 1);
        }
        return s;
    }

    float[] Fire(float dur)
    {
        var s = new float[Len(dur)]; float lp = 0;
        for (int i = 0; i < s.Length; i++)
        {
            lp += 0.06f * (N() - lp);
            float pop = _rng.Randf() < 0.0015f ? N() * 0.8f : 0;
            s[i] = lp * 1.2f + pop;
        }
        return s;
    }

    float[] Voice(float dur, float f0, float f1, float amp)
    {
        // crude vocal: glottal saw through two formant resonators + breath noise
        var s = new float[Len(dur)];
        float ph = 0; float y1 = 0, y2 = 0, z1 = 0, z2 = 0;
        float F1 = 650 + _rng.Randf() * 150, F2 = 1100 + _rng.Randf() * 200;
        float r = 0.985f;
        float c1 = 2 * r * Mathf.Cos(6.28f * F1 / Rate), c2 = 2 * r * Mathf.Cos(6.28f * F2 / Rate);
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate, x = t / dur;
            float f = Mathf.Lerp(f0, f1, x) * (1 + 0.03f * Mathf.Sin(t * 35));
            ph += f / Rate; if (ph > 1) ph -= 1;
            float src = (ph * 2 - 1) * 0.6f + N() * 0.25f;
            float o1 = src + c1 * y1 - r * r * y2; y2 = y1; y1 = o1;
            float o2 = src + c2 * z1 - r * r * z2; z2 = z1; z1 = o2;
            float env = Mathf.Min(1, t * 30) * Mathf.Pow(1 - x, 1.3f);
            s[i] = Mathf.Clamp((o1 * 0.02f + o2 * 0.012f) * env * amp, -1, 1);
        }
        return s;
    }

    float[] MenuMusic()
    {
        // 16 second ambient pad loop
        float dur = 16f;
        var s = new float[Len(dur)];
        float[][] chords = { new[] { 110f, 164.8f, 220f, 261.6f }, new[] { 87.3f, 130.8f, 174.6f, 220f }, new[] { 98f, 146.8f, 196f, 246.9f }, new[] { 82.4f, 123.5f, 164.8f, 207.6f } };
        float lp = 0;
        for (int i = 0; i < s.Length; i++)
        {
            float t = i / (float)Rate;
            int ci = (int)(t / 4f) % 4; float ct = t % 4f;
            float env = Mathf.Min(1, ct * 1.5f) * Mathf.Min(1, (4f - ct) * 1.5f);
            float v = 0;
            foreach (var hz in chords[ci]) v += Mathf.Sin(6.28f * hz * t) * 0.5f + Mathf.Sin(6.28f * hz * 1.003f * t) * 0.5f;
            lp += 0.02f * (N() - lp);
            float pulse = Mathf.Sin(6.28f * 55f * t) * Mathf.Exp(-(t % 0.5f) * 8f) * 0.5f;
            s[i] = (v * 0.06f * env + lp * 0.3f + pulse * 0.35f) * 0.8f;
        }
        return s;
    }
}
