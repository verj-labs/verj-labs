using System;
using System.Collections.Generic;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>
/// Sound, all made in code: wind and birds by day, crickets at night, the horn at dusk, bows,
/// catapult thuds, ballista thunks (bows click dry when a tower is out of ammo), hammering
/// while sites go up, alert pings and the end-of-map chord. Read from the sim's counters.
/// </summary>
public partial class Sfx : Node
{
    private const int Rate = 22050;
    private readonly Random _rng = new(9);
    private AudioStreamPlayer _day = null!, _night = null!;
    private AudioStreamPlayer[] _bow = null!, _thud = null!, _thunk = null!, _hammer = null!;
    private AudioStreamPlayer _horn = null!, _dawn = null!, _ping = null!, _click = null!, _crash = null!, _win = null!, _lose = null!;
    private int _bowI, _thudI, _thunkI, _hammerI;
    private int _arrows, _stones, _bolts, _pours, _dry, _waves, _dawns, _alerts, _lost;
    private float _hammerCd, _bowCd;
    private Outcome _outcome = Outcome.Playing;

    public override void _Ready()
    {
        _day = Loop(Wind(6f, true), -18);
        _night = Loop(Crickets(4f), -60);
        _bow = Pool(Twang(), -20, 6);
        _thud = Pool(Thud(0.5f, 70), -10, 3);
        _thunk = Pool(Thud(0.25f, 160), -12, 3);
        _hammer = Pool(Knock(), -22, 3);
        _horn = Player(Horn(2.6f), -6);
        _dawn = Player(Tones(new[] { 523f, 659f, 784f }, 0.25f, 1.4f), -14);
        _ping = Player(Tones(new[] { 988f, 740f }, 0.09f, 0.3f), -18);
        _click = Player(Knock(0.4f), -18);
        _crash = Player(Thud(0.9f, 45, noise: 0.8f), -8);
        _win = Player(Tones(new[] { 392f, 523f, 659f, 784f, 1047f }, 0.18f, 2.2f), -8);
        _lose = Player(Tones(new[] { 330f, 311f, 262f, 196f }, 0.35f, 2f), -8);
    }

    public void Update(Sim sim, double delta, bool active)
    {
        float dt = (float)delta;
        float night = sim.IsNight ? 1 : 0;
        float music = Mathf.LinearToDb(Mathf.Max(0.001f, Data.Settings.Music));
        Fade(_day, sim.IsNight ? -60 : -18 + music, dt);
        Fade(_night, sim.IsNight ? -20 + music : -60, dt);
        float fx = Mathf.LinearToDb(Mathf.Max(0.001f, Data.Settings.Effects));
        foreach (var p in _effects) p.VolumeDb = p.GetMeta("db").AsSingle() + fx;
        _hammerCd -= dt;
        _bowCd -= dt;
        if (!active) { Sync(sim); return; }
        if (Shots(sim, "arrow") > _arrows && _bowCd <= 0) { Play(_bow, ref _bowI, 0.85f, 1.2f); _bowCd = 0.07f; }
        if (Shots(sim, "arc") > _stones) Play(_thud, ref _thudI, 0.8f, 1.1f);
        if (Shots(sim, "pour") > _pours) Play(_thud, ref _thudI, 0.5f, 0.6f);
        if (Shots(sim, "bolt") > _bolts) Play(_thunk, ref _thunkI, 0.9f, 1.1f);
        if (sim.DryShots > _dry && !_click.Playing) _click.Play();
        if (sim.WavesStarted > _waves) _horn.Play();
        if (sim.DawnsSeen > _dawns) _dawn.Play();
        if (sim.StatOf("buildingsLost") > _lost) _crash.Play();
        if (sim.Alerts.Count > 0 && sim.Alerts[^1].Severity == Severity.Danger && sim.Alerts.Count != _alerts && !_ping.Playing) _ping.Play();
        bool building = false;
        foreach (var c in sim.Carriers)
            if (c.State == CarrierState.Building && !c.Moving) { building = true; break; }
        if (building && _hammerCd <= 0) { Play(_hammer, ref _hammerI, 0.8f, 1.3f); _hammerCd = 0.35f + (float)_rng.NextDouble() * 0.3f; }
        if (sim.Outcome != _outcome)
        {
            if (sim.Outcome == Outcome.Victory) _win.Play();
            else if (sim.Outcome == Outcome.Defeat) _lose.Play();
        }
        Sync(sim);
        _ = night;
    }

    private void Sync(Sim sim)
    {
        _arrows = Shots(sim, "arrow");
        _stones = Shots(sim, "arc");
        _bolts = Shots(sim, "bolt");
        _pours = Shots(sim, "pour");
        _dry = sim.DryShots;
        _waves = sim.WavesStarted;
        _dawns = sim.DawnsSeen;
        _alerts = sim.Alerts.Count;
        _lost = (int)sim.StatOf("buildingsLost");
        _outcome = sim.Outcome;
    }

    private void Play(AudioStreamPlayer[] pool, ref int i, float lo, float hi)
    {
        var p = pool[i++ % pool.Length];
        p.PitchScale = lo + (float)_rng.NextDouble() * (hi - lo);
        p.Play();
    }

    private static void Fade(AudioStreamPlayer p, float target, float dt) => p.VolumeDb = Mathf.MoveToward(p.VolumeDb, target, dt * 15);

    private static int Shots(Sim sim, string shot) => sim.ShotsFired.GetValueOrDefault(shot);

    private readonly System.Collections.Generic.List<AudioStreamPlayer> _effects = new();

    private AudioStreamPlayer Player(AudioStream s, float db)
    {
        var p = new AudioStreamPlayer { Stream = s, VolumeDb = db };
        p.SetMeta("db", db);
        AddChild(p);
        if (s is not AudioStreamWav { LoopMode: AudioStreamWav.LoopModeEnum.Forward }) _effects.Add(p);
        return p;
    }

    private AudioStreamPlayer[] Pool(AudioStream s, float db, int n)
    {
        var a = new AudioStreamPlayer[n];
        for (int k = 0; k < n; k++) a[k] = Player(s, db);
        return a;
    }

    private AudioStreamPlayer Loop(AudioStreamWav s, float db)
    {
        var p = Player(s, db);
        p.Autoplay = true;
        p.Play();
        return p;
    }

    // ---------- synthesis ----------

    private static AudioStreamWav Wav(float[] s, bool loop)
    {
        var bytes = new byte[s.Length * 2];
        for (int i = 0; i < s.Length; i++)
        {
            short v = (short)(Math.Clamp(s[i], -1f, 1f) * 32000);
            bytes[i * 2] = (byte)(v & 0xFF);
            bytes[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
        }
        var w = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = bytes };
        if (loop) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopEnd = s.Length; }
        return w;
    }

    private float Noise() => (float)_rng.NextDouble() * 2 - 1;

    private AudioStreamWav Wind(float seconds, bool birds)
    {
        int n = (int)(seconds * Rate);
        var s = new float[n];
        float lp = 0;
        for (int i = 0; i < n; i++)
        {
            lp += (Noise() - lp) * 0.015f;
            s[i] = lp * (0.7f + 0.3f * MathF.Sin(MathF.Tau * i / n * 2)) * 1.2f;
        }
        if (birds)
            for (int call = 0; call < 3; call++)
            {
                int start = _rng.Next(0, n - Rate);
                float f0 = 2200 + _rng.Next(0, 1500);
                for (int ch = 0; ch < 3; ch++)
                for (int i = 0; i < Rate / 12 && start + ch * Rate / 7 + i < n; i++)
                {
                    float t = i / (float)Rate;
                    s[start + ch * Rate / 7 + i] += MathF.Sin(MathF.Tau * (f0 + 12000 * t) * t) * MathF.Sin(MathF.PI * i / (Rate / 12f)) * 0.1f;
                }
            }
        Smooth(s);
        return Wav(s, true);
    }

    private AudioStreamWav Crickets(float seconds)
    {
        int n = (int)(seconds * Rate);
        var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float chirp = MathF.Max(0, MathF.Sin(MathF.Tau * 2.3f * t)) > 0.75f ? 1 : 0;
            float pulse = MathF.Max(0, MathF.Sin(MathF.Tau * 30 * t));
            s[i] = MathF.Sin(MathF.Tau * 4300 * t) * chirp * pulse * 0.08f + Noise() * 0.006f;
        }
        Smooth(s);
        return Wav(s, true);
    }

    private AudioStreamWav Twang()
    {
        int n = Rate / 5;
        var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float env = MathF.Exp(-t * 22);
            s[i] = (MathF.Sin(MathF.Tau * 180 * t * (1 - t)) * 0.6f + Noise() * 0.4f * MathF.Exp(-t * 80)) * env * 0.7f;
        }
        return Wav(s, false);
    }

    private AudioStreamWav Thud(float len, float f, float noise = 0.3f)
    {
        int n = (int)(Rate * len);
        var s = new float[n];
        float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            lp += (Noise() - lp) * 0.08f;
            s[i] = (MathF.Sin(MathF.Tau * f * t * (1 - t * 0.5f)) * (1 - noise) + lp * noise * 3) * MathF.Exp(-t * 9 / len);
        }
        return Wav(s, false);
    }

    private AudioStreamWav Knock(float vol = 1)
    {
        int n = Rate / 10;
        var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            s[i] = (MathF.Sin(MathF.Tau * 420 * t) * 0.6f + Noise() * 0.5f) * MathF.Exp(-t * 60) * vol;
        }
        return Wav(s, false);
    }

    private static AudioStreamWav Horn(float len)
    {
        int n = (int)(Rate * len);
        var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f = t < 0.9f ? 146.8f : 196f;
            float env = MathF.Min(1, t * 4) * MathF.Min(1, (len - t) * 2);
            float v = 0;
            for (int h = 1; h <= 6; h++) v += MathF.Sin(MathF.Tau * f * h * t + MathF.Sin(t * 5) * 0.2f) / h;
            s[i] = v * env * 0.28f;
        }
        return Wav(s, false);
    }

    private static AudioStreamWav Tones(float[] notes, float each, float tail)
    {
        int n = (int)((notes.Length * each + tail) * Rate);
        var s = new float[n];
        for (int k = 0; k < notes.Length; k++)
        {
            int start = (int)(k * each * Rate);
            for (int i = 0; start + i < n; i++)
            {
                float t = i / (float)Rate;
                float env = MathF.Exp(-t * 2.5f) * MathF.Min(1, t * 200);
                s[start + i] += (MathF.Sin(MathF.Tau * notes[k] * t) + 0.3f * MathF.Sin(MathF.Tau * notes[k] * 2 * t)) * env * 0.22f;
            }
        }
        return Wav(s, false);
    }

    private static void Smooth(float[] s)
    {
        int fade = Math.Min(2000, s.Length / 4);
        for (int i = 0; i < fade; i++)
        {
            float t = i / (float)fade;
            s[i] = s[i] * t + s[s.Length - fade + i] * (1 - t);
        }
    }
}
