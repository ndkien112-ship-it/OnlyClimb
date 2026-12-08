using UnityEngine;

public static class SynthTools
{
    public static AudioClip Tone(string name, float len, float[] freqs, float decay, float vol)
    {
        const int rate = 44100;
        int n = (int)(rate * len);
        float[] d = new float[n];
        float step = len / Mathf.Max(1, freqs.Length);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float s = 0f;
            for (int k = 0; k < freqs.Length; k++)
            {
                float st = t - k * step * 0.5f;
                if (st < 0f) continue;
                float env = Mathf.Min(1f, st * 300f) * Mathf.Exp(-st * decay);
                s += (Mathf.Sin(2f * Mathf.PI * freqs[k] * st) + 0.3f * Mathf.Sin(4f * Mathf.PI * freqs[k] * st)) * env;
            }
            d[i] = Mathf.Clamp(s * vol, -1f, 1f);
        }
        AudioClip c = AudioClip.Create(name, n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }

    public static AudioClip Noise(string name, float len, float lowpass, float f0, float f1, float vol, float attack)
    {
        const int rate = 44100;
        int n = (int)(rate * len);
        float[] d = new float[n];
        System.Random rng = new System.Random(name.Length * 7);
        float lp = 0f, ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float k = t / len;
            lp += ((float)(rng.NextDouble() * 2.0 - 1.0) - lp) * lowpass;
            ph += 2f * Mathf.PI * Mathf.Lerp(f0, f1, k) / rate;
            float env = Mathf.Min(1f, t / Mathf.Max(0.001f, attack)) * (1f - k);
            d[i] = Mathf.Clamp((lp * 2f + Mathf.Sin(ph) * 0.4f * (0.6f + 0.4f * Mathf.Sin(t * 37f))) * env * vol, -1f, 1f);
        }
        AudioClip c = AudioClip.Create(name, n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }

    public static AudioClip Sweep(string n, float len, float f0, float f1, float vol, bool noise)
    {
        const int rate = 44100;
        int cnt = (int)(rate * len);
        float[] d = new float[cnt];
        System.Random rng = new System.Random(n.Length);
        float ph = 0f;
        for (int i = 0; i < cnt; i++)
        {
            float t = i / (float)rate;
            float k = t / len;
            float f = Mathf.Lerp(f0, f1, k);
            ph += 2f * Mathf.PI * f / rate;
            float env = Mathf.Min(1f, t * 300f) * Mathf.Pow(1f - k, 2f);
            float s = Mathf.Sin(ph) * 0.7f + Mathf.Sin(ph * 2f) * 0.2f;
            if (noise) s += (float)(rng.NextDouble() * 2.0 - 1.0) * 0.25f * Mathf.Exp(-t * 40f);
            d[i] = s * env * vol;
        }
        AudioClip c = AudioClip.Create(n, cnt, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }
}
