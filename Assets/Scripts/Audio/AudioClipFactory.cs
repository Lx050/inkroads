using UnityEngine;

namespace InkRoads
{
    internal static class AudioClipFactory
    {
        public const int SampleRate = 22050;
        private const int Seed = 20241171;

        public static AudioClip CreateEngineLoop()
        {
            int len = SampleRate * 2;
            float[] d = new float[len];
            var rng = new System.Random(Seed);
            float f0 = 50f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float s = 0.55f * Mathf.Sin(2f * Mathf.PI * f0 * t)
                        + 0.25f * Mathf.Sin(2f * Mathf.PI * f0 * 1.5f * t)
                        + 0.12f * Mathf.Sin(2f * Mathf.PI * f0 * 2f * t)
                        + 0.06f * Mathf.Sin(2f * Mathf.PI * f0 * 3f * t);
                float wob = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 4f * t);
                s = s * wob + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.03f;
                d[i] = s;
            }
            return Finish("ink_engine_loop", d);
        }

        public static AudioClip CreateWindLoop()
        {
            int len = (int)(SampleRate * 2.4f);
            float[] d = new float[len];
            var rng = new System.Random(Seed + 7);
            float last = 0f;
            for (int i = 0; i < len; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                last = (last + 0.02f * white) / 1.02f;
                float t = (float)i / SampleRate;
                float lfo = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 0.13f * t)
                                * Mathf.Sin(2f * Mathf.PI * 0.07f * t);
                d[i] = last * 6f * lfo;
            }
            int fade = SampleRate / 20;
            for (int i = 0; i < fade; i++)
            {
                float a = (float)i / fade;
                float x = d[i];
                float y = d[len - fade + i];
                d[i] = x * (1f - a) + y * a;
                d[len - fade + i] = y * (1f - a) + x * a;
            }
            return Finish("ink_wind_loop", d);
        }

        public static AudioClip CreateOneShot(string id)
        {
            switch (id)
            {
                case "ui":
                    return Blip(0.09f, 720f, 940f, 0.9f);
                case "enter":
                    return TwoNote(0.3f, 220f, 330f, 0.55f);
                case "exit":
                    return TwoNote(0.3f, 330f, 220f, 0.5f);
                case "complete":
                    return Arpeggio();
                case "discover":
                    return Bell(0.7f, 587.33f);
                case "impact":
                    return Thud();
                default:
                    return Blip(0.08f, 660f, 660f, 0.8f);
            }
        }

        private static AudioClip Blip(float dur, float f0, float f1, float gain)
        {
            int len = (int)(dur * SampleRate);
            float[] d = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float f = Mathf.Lerp(f0, f1, t / dur);
                float env = Mathf.Exp(-16f * t);
                d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * gain;
            }
            return Finish("ink_sfx_blip", d);
        }

        private static AudioClip TwoNote(float dur, float fa, float fb, float gain)
        {
            int len = (int)(dur * SampleRate);
            float[] d = new float[len];
            float half = dur * 0.5f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                bool first = t < half;
                float f = first ? fa : fb;
                float local = first ? t : t - half;
                float env = Mathf.Exp(-10f * local);
                d[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * gain;
            }
            return Finish("ink_sfx_two", d);
        }

        private static AudioClip Arpeggio()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f };
            float onset = 0.12f;
            float dur = onset * notes.Length + 0.35f;
            int len = (int)(dur * SampleRate);
            float[] d = new float[len];
            for (int n = 0; n < notes.Length; n++)
            {
                float t0 = n * onset;
                for (int i = 0; i < len; i++)
                {
                    float t = (float)i / SampleRate;
                    float local = t - t0;
                    if (local < 0f)
                    {
                        continue;
                    }
                    float env = Mathf.Exp(-7f * local);
                    d[i] += Mathf.Sin(2f * Mathf.PI * notes[n] * t) * env * 0.4f;
                }
            }
            return Finish("ink_sfx_complete", d);
        }

        private static AudioClip Bell(float dur, float freq)
        {
            int len = (int)(dur * SampleRate);
            float[] d = new float[len];
            float[] ratio = { 1f, 2.01f, 2.99f };
            float[] amp = { 0.6f, 0.25f, 0.12f };
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-4.5f * t);
                float s = 0f;
                for (int h = 0; h < ratio.Length; h++)
                {
                    s += Mathf.Sin(2f * Mathf.PI * freq * ratio[h] * t) * amp[h];
                }
                d[i] = s * env * 0.7f;
            }
            return Finish("ink_sfx_bell", d);
        }

        private static AudioClip Thud()
        {
            float dur = 0.2f;
            int len = (int)(dur * SampleRate);
            float[] d = new float[len];
            var rng = new System.Random(Seed + 3);
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / SampleRate;
                float f = Mathf.Lerp(70f, 45f, t / dur);
                float env = Mathf.Exp(-22f * t);
                float noise = t < 0.06f ? (float)(rng.NextDouble() * 2.0 - 1.0) : 0f;
                d[i] = (Mathf.Sin(2f * Mathf.PI * f * t) * 0.7f + noise * 0.4f) * env;
            }
            return Finish("ink_sfx_impact", d);
        }

        private static AudioClip Finish(string name, float[] d)
        {
            float peak = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float a = Mathf.Abs(d[i]);
                if (a > peak)
                {
                    peak = a;
                }
            }
            if (peak > 1e-5f)
            {
                float k = 0.75f / peak;
                for (int i = 0; i < d.Length; i++)
                {
                    d[i] *= k;
                }
            }
            for (int i = 0; i < d.Length; i++)
            {
                d[i] = (float)System.Math.Tanh(d[i] * 1.1f) / 1.1f;
            }
            var clip = AudioClip.Create(name, d.Length, 1, SampleRate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
