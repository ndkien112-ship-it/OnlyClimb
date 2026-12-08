using System.Collections.Generic;
using UnityEngine;

public static class MusicSynth
{
    public const int Rate = 44100;
    const float Bpm = 132f;

    static float[] brassBright, brassDark;

    struct Note
    {
        public float beat, len;
        public int midi;
        public int voice;
        public float vel;
        public Note(float b, float l, int m, int v, float vel) { beat = b; len = l; midi = m; voice = v; this.vel = vel; }
    }

    public static float[] Fanfare()
    {
        return Build("victory_fanfare", FanfareScore(), 10f, 1.8f, true, 6f);
    }

    public static float[] Sting()
    {
        return Build("arrival_sting", StingScore(), 3f, 1.4f, false, 0f);
    }

    public static float[] Riser(float seconds)
    {
        return BuildRiser(seconds);
    }

    static float Hz(int midi)
    {
        return 440f * Mathf.Pow(2f, (midi - 69) / 12f);
    }

    static float[] Table(int harmonics, float tilt)
    {
        const int n = 2048;
        float[] t = new float[n];
        float peak = 0f;
        for (int i = 0; i < n; i++)
        {
            float x = i / (float)n * Mathf.PI * 2f;
            float s = 0f;
            for (int h = 1; h <= harmonics; h++) s += Mathf.Sin(x * h) / Mathf.Pow(h, tilt);
            t[i] = s;
            peak = Mathf.Max(peak, Mathf.Abs(s));
        }
        for (int i = 0; i < n; i++) t[i] /= peak;
        return t;
    }

    static List<Note> FanfareScore()
    {
        List<Note> s = new List<Note>();
        float third = 1f / 3f;
        int[] lead = { 67, 67, 67 };
        for (int i = 0; i < 3; i++) s.Add(new Note(i * third, third * 0.9f, lead[i], 0, 0.8f));
        s.Add(new Note(1f, 1f, 72, 0, 1f));
        for (int i = 0; i < 3; i++) s.Add(new Note(2f + i * third, third * 0.9f, 76, 0, 0.85f));
        s.Add(new Note(3f, 1.5f, 79, 0, 1f));
        int[] run = { 76, 77, 79, 81, 83 };
        for (int i = 0; i < run.Length; i++) s.Add(new Note(4.5f + i * 0.5f, 0.45f, run[i], 0, 0.85f + i * 0.03f));
        s.Add(new Note(7f, 3f, 84, 0, 1.1f));

        foreach (int m in new[] { 60, 64, 67 }) s.Add(new Note(1f, 1f, m, 1, 0.45f));
        foreach (int m in new[] { 60, 64, 67, 72 }) s.Add(new Note(3f, 1.5f, m, 1, 0.45f));
        foreach (int m in new[] { 55, 59, 62, 65 }) s.Add(new Note(4.5f, 2.5f, m, 1, 0.42f));
        foreach (int m in new[] { 48, 60, 64, 67, 72, 76 }) s.Add(new Note(7f, 3f, m, 1, 0.55f));

        s.Add(new Note(1f, 1f, 36, 2, 0.9f));
        s.Add(new Note(3f, 1.5f, 36, 2, 0.9f));
        s.Add(new Note(4.5f, 2.5f, 31, 2, 0.9f));
        s.Add(new Note(7f, 3f, 24, 2, 1f));

        s.Add(new Note(1f, 1f, 36, 3, 0.8f));
        s.Add(new Note(3f, 1f, 36, 3, 0.8f));
        s.Add(new Note(4.5f, 1f, 31, 3, 0.85f));
        s.Add(new Note(7f, 1f, 36, 3, 1f));
        for (int i = 0; i < 8; i++) s.Add(new Note(6f + i * 0.125f, 0.1f, 31, 3, 0.25f + i * 0.06f));

        for (int i = 0; i < 16; i++) s.Add(new Note(6f + i / 16f, 0.06f, 0, 4, 0.15f + i * 0.04f));
        s.Add(new Note(7f, 3f, 0, 5, 1f));

        s.Add(new Note(1f, 1f, 84, 6, 0.5f));
        s.Add(new Note(3f, 1f, 91, 6, 0.5f));
        int[] sparkle = { 84, 88, 91, 96, 100, 103 };
        for (int i = 0; i < sparkle.Length; i++) s.Add(new Note(7f + i * 0.2f, 1.5f, sparkle[i], 6, 0.55f));
        return s;
    }

    static List<Note> StingScore()
    {
        List<Note> s = new List<Note>();
        foreach (int m in new[] { 67, 71, 74 }) s.Add(new Note(0f, 0.45f, m, 1, 0.55f));
        s.Add(new Note(0f, 0.45f, 79, 0, 0.8f));
        foreach (int m in new[] { 60, 64, 67, 72 }) s.Add(new Note(0.5f, 2f, m, 1, 0.6f));
        s.Add(new Note(0.5f, 2f, 84, 0, 1f));
        s.Add(new Note(0.5f, 2f, 36, 2, 0.8f));
        s.Add(new Note(0.5f, 1f, 36, 3, 0.8f));
        s.Add(new Note(0.5f, 2f, 0, 5, 0.55f));
        int[] sparkle = { 96, 100, 103, 108 };
        for (int i = 0; i < sparkle.Length; i++) s.Add(new Note(0.5f + i * 0.12f, 1.2f, sparkle[i], 6, 0.45f));
        return s;
    }

    static float[] Build(string name, List<Note> score, float beats, float tail, bool applause, float clapFrom)
    {
        if (brassBright == null) { brassBright = Table(14, 1.05f); brassDark = Table(5, 1.4f); }
        float spb = 60f / Bpm;
        int len = (int)((beats * spb + tail) * Rate);
        float[] buf = new float[len];
        System.Random rng = new System.Random(name.Length * 977);

        foreach (Note n in score)
        {
            int start = (int)(n.beat * spb * Rate);
            float dur = n.len * spb;
            float rel = n.voice == 0 || n.voice == 1 ? 0.18f : 0.05f;
            int count = Mathf.Min(len - start, (int)((dur + rel + (n.voice >= 3 ? 2f : 0.6f)) * Rate));
            float f = Hz(n.midi);
            float ph = 0f, ph2 = 0f;
            float lp = 0f, prev = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float v = 0f;
                switch (n.voice)
                {
                    case 0:
                    case 1:
                        {
                            float env = Mathf.Min(1f, t / 0.035f);
                            env *= t < dur ? Mathf.Lerp(1f, 0.82f, Mathf.Clamp01((t - 0.04f) / 0.15f)) : 0.82f * Mathf.Max(0f, 1f - (t - dur) / rel);
                            if (env <= 0f && t > dur) { i = count; break; }
                            float vib = t > 0.25f ? 1f + 0.004f * Mathf.Sin(t * 2f * Mathf.PI * 5.5f) : 1f;
                            ph += f * vib / Rate;
                            ph -= Mathf.Floor(ph);
                            int idx = (int)(ph * 2047f);
                            float bright = n.voice == 0 ? Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(t / 0.4f)) : 0.3f;
                            v = Mathf.Lerp(brassDark[idx], brassBright[idx], bright) * env * (n.voice == 0 ? 0.32f : 0.16f);
                            break;
                        }
                    case 2:
                        {
                            float env = Mathf.Min(1f, t / 0.02f) * (t < dur ? 1f : Mathf.Max(0f, 1f - (t - dur) / 0.15f));
                            if (env <= 0f && t > dur) { i = count; break; }
                            ph += f / Rate;
                            ph -= Mathf.Floor(ph);
                            v = (Mathf.Sin(ph * Mathf.PI * 2f) + 0.3f * (1f - 4f * Mathf.Abs(ph - 0.5f))) * env * 0.3f;
                            break;
                        }
                    case 3:
                        {
                            float env = Mathf.Exp(-t * 3.2f);
                            if (env < 0.002f) { i = count; break; }
                            float pf = f * 2f * (1f + 0.35f * Mathf.Exp(-t * 25f));
                            ph += pf / Rate;
                            float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 40f);
                            v = (Mathf.Sin(ph * Mathf.PI * 2f) * env + noise * 0.4f) * 0.45f;
                            break;
                        }
                    case 4:
                        {
                            float env = Mathf.Exp(-t * 28f);
                            if (env < 0.002f) { i = count; break; }
                            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                            lp += (w - lp) * 0.5f;
                            v = (lp + Mathf.Sin(t * 2f * Mathf.PI * 190f) * 0.3f) * env * 0.3f;
                            break;
                        }
                    case 5:
                        {
                            float env = Mathf.Exp(-t * 1.6f) * Mathf.Min(1f, t / 0.003f);
                            if (env < 0.002f) { i = count; break; }
                            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                            float hp = w - prev;
                            prev = w;
                            v = hp * env * 0.16f;
                            break;
                        }
                    default:
                        {
                            float env = Mathf.Exp(-t * 4.5f) * Mathf.Min(1f, t / 0.002f);
                            if (env < 0.002f) { i = count; break; }
                            ph += f / Rate;
                            ph2 += f * 2.76f / Rate;
                            v = (Mathf.Sin(ph * Mathf.PI * 2f) + 0.35f * Mathf.Sin(ph2 * Mathf.PI * 2f) * Mathf.Exp(-t * 10f)) * env * 0.12f;
                            break;
                        }
                }
                if (i < count) buf[start + i] += v * n.vel;
            }
        }

        if (applause)
        {
            int from = (int)(clapFrom * spb * Rate);
            float lp = 0f;
            for (int c = 0; c < 260; c++)
            {
                int at = from + (int)(rng.NextDouble() * (len - from - Rate * 0.4f));
                float k = (at - from) / (float)(len - from);
                float amp = Mathf.Sin(Mathf.Clamp01(k * 1.3f) * Mathf.PI * 0.5f) * (1f - k * 0.6f) * (0.04f + (float)rng.NextDouble() * 0.05f);
                int cl = (int)(Rate * 0.018f);
                for (int i = 0; i < cl && at + i < len; i++)
                {
                    float w = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp += (w - lp) * 0.6f;
                    buf[at + i] += (w - lp) * amp * Mathf.Exp(-i / (Rate * 0.004f));
                }
            }
        }

        Reverb(buf, 0.22f);
        Normalize(buf, 0.9f);
        return buf;
    }

    static float[] BuildRiser(float seconds)
    {
        int len = (int)(seconds * Rate);
        float[] buf = new float[len];
        System.Random rng = new System.Random(77);
        float lp = 0f, ph = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)Rate;
            float k = t / seconds;
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (w - lp) * Mathf.Lerp(0.02f, 0.25f, k);
            float swell = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 1.5f)) * (1f - Mathf.Pow(k, 6f));
            ph += Mathf.Lerp(110f, 440f, k * k) / Rate;
            buf[i] = (lp * 0.5f + Mathf.Sin(ph * Mathf.PI * 2f) * 0.12f) * swell;
        }
        int[] scale = { 72, 76, 79, 84, 88, 91, 96, 100 };
        int notes = 22;
        for (int n = 0; n < notes; n++)
        {
            float k = n / (float)notes;
            int start = (int)(Mathf.Pow(k, 0.8f) * (seconds - 0.8f) * Rate);
            float f = Hz(scale[n % scale.Length]);
            float p1 = 0f, p2 = 0f;
            for (int i = 0; i < Rate && start + i < len; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-t * 5f) * Mathf.Min(1f, t / 0.002f);
                p1 += f / Rate;
                p2 += f * 2.76f / Rate;
                buf[start + i] += (Mathf.Sin(p1 * Mathf.PI * 2f) + 0.3f * Mathf.Sin(p2 * Mathf.PI * 2f)) * env * (0.05f + 0.07f * k);
            }
        }
        Reverb(buf, 0.3f);
        Normalize(buf, 0.6f);
        return buf;
    }

    static void Reverb(float[] buf, float mix)
    {
        int[] combs = { 1557, 1617, 1491, 1422 };
        int[] alls = { 225, 556 };
        float[] wet = new float[buf.Length];
        foreach (int d in combs)
        {
            float[] line = new float[d];
            int p = 0;
            float store = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float o = line[p];
                store = o * 0.75f + store * 0.25f;
                line[p] = buf[i] + store * 0.8f;
                p = (p + 1) % d;
                wet[i] += o * 0.25f;
            }
        }
        foreach (int d in alls)
        {
            float[] line = new float[d];
            int p = 0;
            for (int i = 0; i < buf.Length; i++)
            {
                float o = line[p];
                float x = wet[i];
                line[p] = x + o * 0.5f;
                wet[i] = o - x * 0.5f;
                p = (p + 1) % d;
            }
        }
        for (int i = 0; i < buf.Length; i++) buf[i] = buf[i] * (1f - mix * 0.5f) + wet[i] * mix;
    }

    static void Normalize(float[] buf, float peak)
    {
        float m = 0f;
        for (int i = 0; i < buf.Length; i++) m = Mathf.Max(m, Mathf.Abs(buf[i]));
        if (m < 1e-5f) return;
        float k = peak / m;
        for (int i = 0; i < buf.Length; i++) buf[i] *= k;
    }
}
