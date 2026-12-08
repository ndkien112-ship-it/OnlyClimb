using UnityEngine;

public static class FireworkSounds
{
    public static AudioClip FwWhoosh()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.7f);
        float[] d = new float[n];
        System.Random rng = new System.Random(11);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * Mathf.Lerp(0.04f, 0.4f, u); // tần số tăng dần -> tiếng vút lên
            float env = Mathf.Sin(Mathf.PI * u);
            d[i] = lp * env * 0.9f;
        }
        AudioClip clip = AudioClip.Create("fw_whoosh", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip FwBoom()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.9f);
        float[] d = new float[n];
        System.Random rng = new System.Random(7);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.07f; // lọc thấp -> tiếng ầm
            float env = Mathf.Exp(-t * 5.5f);
            float thump = Mathf.Sin(2f * Mathf.PI * 52f * t * (1f - 0.5f * t)) * Mathf.Exp(-t * 7f);
            d[i] = Mathf.Clamp((lp * 2.4f + thump * 0.7f) * env, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("fw_boom", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip FwCrackle()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.8f);
        float[] d = new float[n];
        System.Random rng = new System.Random(23);
        float amp = 0f;
        for (int i = 0; i < n; i++)
        {
            float u = i / (float)n;
            float env = 1f - u;
            if (rng.NextDouble() < 0.0022 * env) amp = (float)(rng.NextDouble() * 0.9 + 0.1);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            d[i] = noise * amp;
            amp *= 0.86f; // mỗi tiếng "tách" tắt rất nhanh
        }
        AudioClip clip = AudioClip.Create("fw_crackle", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }
}
