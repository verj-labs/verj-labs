using System;
using System.Threading.Tasks;
using Godot;
using Undermound.Core;

namespace Undermound.Game;

/// <summary>
/// Music, composed in code at start-up on a background thread: a calm loop for each season
/// (spring bright and plucked, summer warm and fuller, autumn in a minor key, winter sparse
/// bells) and a low tension layer that fades in during floods, spider attacks and danger to the
/// queen. Seasons crossfade.
/// </summary>
public partial class Music : Node
{
    private const int Rate = 22050;

    private AudioStreamPlayer _a = null!, _b = null!, _tension = null!;
    private AudioStreamWav?[] _seasons = new AudioStreamWav?[4];
    private Task<(float[][] Seasons, float[] Tension)>? _making;
    private int _playing = -1;
    private bool _aActive = true;

    public override void _Ready()
    {
        _a = Player();
        _b = Player();
        _tension = Player();
        _making = Task.Run(() =>
        {
            var seasons = new float[4][];
            for (int s = 0; s < 4; s++) seasons[s] = Composer.ForSeason((Season)s);
            return (seasons, Composer.Tension());
        });
    }

    private AudioStreamPlayer Player()
    {
        var p = new AudioStreamPlayer { Bus = "Music", VolumeDb = -80 };
        AddChild(p);
        return p;
    }

    public void Update(Sim sim, double delta, bool started)
    {
        if (_making != null)
        {
            if (!_making.IsCompleted) return;
            if (_making.IsFaulted) { GD.PushWarning($"Music could not be made: {_making.Exception?.Message}"); _making = null; return; }
            var (seasons, tension) = _making.Result;
            for (int s = 0; s < 4; s++) _seasons[s] = Wav(seasons[s]);
            _tension.Stream = Wav(tension);
            _tension.Play();
            _making = null;
        }
        if (_seasons[0] == null) return;

        int want = started ? (int)sim.Season : 0;
        if (want != _playing)
        {
            _playing = want;
            _aActive = !_aActive;
            var next = _aActive ? _a : _b;
            next.Stream = _seasons[want];
            next.VolumeDb = -60;
            next.Play();
        }
        float dt = (float)delta;
        var on = _aActive ? _a : _b;
        var off = _aActive ? _b : _a;
        float baseDb = started ? -9f : -12f;
        bool danger = started && (sim.SpiderAbout || sim.QueenInDanger || sim.Melting
                                  || sim.Raining && !sim.Snowing && sim.Season != Season.Winter);
        float musicDb = danger ? baseDb - 6f : baseDb;
        on.VolumeDb = Mathf.MoveToward(on.VolumeDb, musicDb, dt * 12f);
        off.VolumeDb = Mathf.MoveToward(off.VolumeDb, -80f, dt * 12f);
        if (off.VolumeDb <= -79f && off.Playing) off.Stop();
        bool acute = started && (sim.SpiderAbout || sim.QueenInDanger);
        float tensionDb = acute ? -8f : danger ? -16f : -80f;
        _tension.VolumeDb = Mathf.MoveToward(_tension.VolumeDb, tensionDb, dt * (tensionDb > _tension.VolumeDb ? 25f : 10f));
    }

    private static AudioStreamWav Wav(float[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        for (int i = 0; i < samples.Length; i++)
        {
            short v = (short)Math.Clamp(samples[i] * 32767f, -32768f, 32767f);
            bytes[i * 2] = (byte)(v & 0xFF);
            bytes[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
        }
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = Rate,
            Stereo = false,
            Data = bytes,
            LoopMode = AudioStreamWav.LoopModeEnum.Forward,
            LoopBegin = 0,
            LoopEnd = samples.Length,
        };
    }

    /// <summary>The composer: plain maths, no engine types, so it can run on any thread.</summary>
    public static class Composer
    {
        private sealed record Style(int Root, int[] Chords, bool Minor, float Bpm, float Pluck, float Pad, float Bell, int ArpEvery, int Seed);

        // Chords are scale degrees (0 = I). Root is a MIDI note.
        private static Style StyleFor(Season s) => s switch
        {
            Season.Spring => new(62, new[] { 0, 5, 3, 4 }, false, 76, 0.30f, 0.10f, 0.10f, 1, 11),
            Season.Summer => new(60, new[] { 0, 4, 5, 3 }, false, 84, 0.30f, 0.13f, 0.14f, 1, 23),
            Season.Autumn => new(57, new[] { 0, 5, 2, 6 }, true, 70, 0.26f, 0.14f, 0.08f, 2, 37),
            _ => new(52, new[] { 0, 5, 2, 6 }, true, 56, 0.0f, 0.12f, 0.20f, 4, 41),
        };

        private static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 };
        private static readonly int[] Minor = { 0, 2, 3, 5, 7, 8, 10 };

        private static float Freq(int midi) => 440f * MathF.Pow(2f, (midi - 69) / 12f);

        private static int Degree(Style st, int degree, int octave = 0)
        {
            var scale = st.Minor ? Minor : Major;
            int d = ((degree % 7) + 7) % 7;
            int o = (int)MathF.Floor(degree / 7f) + octave;
            return st.Root + scale[d] + 12 * o;
        }

        public static float[] ForSeason(Season season)
        {
            var st = StyleFor(season);
            var rng = new Random(st.Seed);
            float beat = 60f / st.Bpm;
            int bars = 16;
            int len = (int)(bars * 4 * beat * Rate);
            var buf = new float[len + Rate * 5];

            for (int bar = 0; bar < bars; bar++)
            {
                int chord = st.Chords[bar / 2 % st.Chords.Length];
                float t0 = bar * 4 * beat;
                int[] triad = { Degree(st, chord), Degree(st, chord + 2), Degree(st, chord + 4) };

                // Pad: the chord, held for two bars.
                if (bar % 2 == 0)
                    foreach (int n in triad) Pad(buf, t0, beat * 8, Freq(n - 12), st.Pad);
                // Bass on beats 1 and 3.
                Bass(buf, t0, beat * 1.8f, Freq(triad[0] - 24), 0.22f);
                Bass(buf, t0 + 2 * beat, beat * 1.8f, Freq(triad[0] - 24), 0.16f);

                // Arpeggio: up and down the chord.
                if (st.Pluck > 0)
                {
                    int[] pattern = { 0, 1, 2, 1, 0, 2, 1, 2 };
                    for (int k = 0; k < 8; k += st.ArpEvery)
                    {
                        int n = triad[pattern[k]] + (k >= 4 && bar % 4 >= 2 ? 12 : 0);
                        Pluck(buf, t0 + k * beat / 2, Freq(n), st.Pluck * (k == 0 ? 1f : 0.75f), rng);
                    }
                }

                // A sparse melody of bells from the pentatonic, thicker in the second half.
                int notes = bar >= 8 ? 3 : 2;
                for (int k = 0; k < notes; k++)
                {
                    if (rng.NextDouble() < 0.35) continue;
                    int[] penta = { 0, 1, 2, 4, 5 };
                    int deg = chord + penta[rng.Next(penta.Length)];
                    float when = t0 + (k * 4f / notes + (rng.Next(2) * 0.5f)) * beat;
                    Bell(buf, when, Freq(Degree(st, deg, 1)), st.Bell);
                }
            }
            return Finish(buf, len, season == Undermound.Core.Season.Winter ? 0.5f : 0.35f);
        }

        public static float[] Tension()
        {
            float beat = 60f / 66f;
            int len = (int)(16 * beat * Rate);
            var buf = new float[len + Rate * 3];
            var rng = new Random(3);
            // A low drone: two detuned tones, slowly breathing. Each frequency is nudged so a whole
            // number of cycles fits the loop, so it repeats without a click.
            float seconds = len / (float)Rate;
            float Fit(float f) => MathF.Round(f * seconds) / seconds;
            float f1 = Fit(55f), f2 = Fit(55.7f), f3 = Fit(82.4f);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)Rate;
                float breathe = 0.6f + 0.4f * MathF.Sin(MathF.Tau * t / seconds * 2);
                float v = MathF.Sin(MathF.Tau * f1 * t) + 0.6f * MathF.Sin(MathF.Tau * f2 * t)
                          + 0.25f * MathF.Sin(MathF.Tau * f3 * t);
                buf[i] += v * 0.09f * breathe;
            }
            // A heartbeat: lub-dub on every beat.
            for (int k = 0; k < 16; k++)
            {
                Thump(buf, k * beat, 0.5f);
                Thump(buf, k * beat + 0.22f, 0.3f);
            }
            // Now and then, a high scratchy tremolo.
            for (int k = 0; k < 4; k++)
                Scratch(buf, (k * 4 + 2) * beat, beat * 1.5f, rng);
            return Finish(buf, len, 0.25f);
        }

        // ---------- instruments ----------

        private static void Pad(float[] buf, float start, float dur, float f, float amp)
        {
            int s0 = (int)(start * Rate), n = (int)((dur + 1.6f) * Rate);
            float[] detune = { 1f, 1.003f, 0.997f, 2.001f };
            float[] gain = { 1f, 0.7f, 0.7f, 0.18f };
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                float env = MathF.Min(1f, t / 1.2f) * (t > dur ? MathF.Exp(-(t - dur) * 2.2f) : 1f);
                float v = 0;
                for (int k = 0; k < 4; k++) v += gain[k] * MathF.Sin(MathF.Tau * f * detune[k] * t);
                buf[s0 + i] += v * env * amp * 0.3f * (1f + 0.08f * MathF.Sin(t * 4.1f));
            }
        }

        private static void Bass(float[] buf, float start, float dur, float f, float amp)
        {
            int s0 = (int)(start * Rate), n = (int)((dur + 0.4f) * Rate);
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                float env = MathF.Min(1f, t / 0.03f) * MathF.Exp(-t * 2.4f);
                buf[s0 + i] += (MathF.Sin(MathF.Tau * f * t) + 0.25f * MathF.Sin(MathF.Tau * 2 * f * t)) * env * amp;
            }
        }

        /// <summary>A plucked string (Karplus-Strong), like a soft guitar or lute.</summary>
        private static void Pluck(float[] buf, float start, float f, float amp, Random rng)
        {
            int period = Math.Max(2, (int)(Rate / f));
            var ring = new float[period];
            for (int i = 0; i < period; i++) ring[i] = (float)(rng.NextDouble() * 2 - 1);
            // Soften the attack.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 1; i < period; i++) ring[i] = 0.5f * (ring[i] + ring[i - 1]);
            int s0 = (int)(start * Rate), n = Rate * 2;
            int idx = 0;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                int next = (idx + 1) % period;
                float v = ring[idx];
                ring[idx] = 0.4985f * (ring[idx] + ring[next]);
                idx = next;
                buf[s0 + i] += v * amp * MathF.Min(1f, i / 40f);
            }
        }

        /// <summary>A glassy bell (FM synthesis) for melody notes.</summary>
        private static void Bell(float[] buf, float start, float f, float amp)
        {
            if (amp <= 0) return;
            int s0 = (int)(start * Rate), n = (int)(2.8f * Rate);
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                float idx = 2.2f * MathF.Exp(-t * 3f);
                float env = MathF.Min(1f, t / 0.005f) * MathF.Exp(-t * 1.7f);
                buf[s0 + i] += MathF.Sin(MathF.Tau * f * t + idx * MathF.Sin(MathF.Tau * f * 3.5f * t)) * env * amp;
            }
        }

        private static void Thump(float[] buf, float start, float amp)
        {
            int s0 = (int)(start * Rate), n = (int)(0.25f * Rate);
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 48f + 50f * MathF.Exp(-t * 30f);
                buf[s0 + i] += MathF.Sin(MathF.Tau * f * t) * MathF.Exp(-t * 14f) * amp;
            }
        }

        private static void Scratch(float[] buf, float start, float dur, Random rng)
        {
            int s0 = (int)(start * Rate), n = (int)(dur * Rate);
            float lp = 0;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float t = i / (float)Rate;
                lp += 0.25f * ((float)(rng.NextDouble() * 2 - 1) - lp);
                float env = MathF.Sin(MathF.PI * t / dur) * (0.5f + 0.5f * MathF.Sin(MathF.Tau * 9f * t));
                buf[s0 + i] += lp * env * 0.05f;
            }
        }

        // ---------- mixing ----------

        /// <summary>Fold the tail into the start (a seamless loop), add reverb, and level it.</summary>
        private static float[] Finish(float[] buf, int len, float wet)
        {
            var loop = new float[len];
            for (int i = 0; i < buf.Length; i++) loop[i % len] += buf[i];
            var outBuf = Reverb(loop, wet);
            float peak = 1e-6f;
            foreach (float v in outBuf) peak = MathF.Max(peak, MathF.Abs(v));
            float g = 0.8f / peak;
            for (int i = 0; i < outBuf.Length; i++) outBuf[i] = MathF.Tanh(outBuf[i] * g * 1.1f) * 0.9f;
            return outBuf;
        }

        /// <summary>A small Schroeder reverb, run twice around the loop so its tail wraps seamlessly.</summary>
        private static float[] Reverb(float[] dry, float wet)
        {
            int[] combs = { 1116, 1188, 1277, 1356 };
            int[] alls = { 556, 441 };
            var cb = new float[combs.Length][];
            for (int k = 0; k < combs.Length; k++) cb[k] = new float[combs[k] / 2];
            var ab = new float[alls.Length][];
            for (int k = 0; k < alls.Length; k++) ab[k] = new float[alls[k] / 2];
            var ci = new int[combs.Length];
            var ai = new int[alls.Length];
            var lpState = new float[combs.Length];
            int n = dry.Length;
            var result = new float[n];
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < n; i++)
            {
                float x = dry[i];
                float acc = 0;
                for (int k = 0; k < combs.Length; k++)
                {
                    float y = cb[k][ci[k]];
                    lpState[k] = y * 0.7f + lpState[k] * 0.3f;
                    cb[k][ci[k]] = x + lpState[k] * 0.8f;
                    ci[k] = (ci[k] + 1) % cb[k].Length;
                    acc += y;
                }
                acc *= 0.25f;
                for (int k = 0; k < alls.Length; k++)
                {
                    float y = ab[k][ai[k]];
                    float v = acc + y * 0.5f;
                    ab[k][ai[k]] = v;
                    ai[k] = (ai[k] + 1) % ab[k].Length;
                    acc = y - v * 0.5f;
                }
                if (pass == 1) result[i] = x * (1 - wet * 0.5f) + acc * wet;
            }
            return result;
        }
    }
}
