using UnityEngine;

public static class BombSounds
{
    public static AudioClip MortarThoomp()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.5f);
        float[] d = new float[n];
        System.Random rng = new System.Random(4);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.06f;
            float low = Mathf.Sin(2f * Mathf.PI * (90f - 60f * t) * t) * Mathf.Exp(-t * 9f);
            d[i] = Mathf.Clamp(low * 1.1f + lp * 2f * Mathf.Exp(-t * 12f), -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("mortar_thoomp", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip MortarThud()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.25f);
        float[] d = new float[n];
        System.Random rng = new System.Random(8);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            d[i] = (Mathf.Sin(2f * Mathf.PI * 110f * t) * Mathf.Exp(-t * 20f) + noise * Mathf.Exp(-t * 50f) * 0.4f) * 0.9f;
        }
        AudioClip clip = AudioClip.Create("mortar_thud", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip BombBeep()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.07f);
        float[] d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Min(1f, t * 400f) * Mathf.Min(1f, (0.07f - t) * 200f);
            d[i] = Mathf.Sin(2f * Mathf.PI * 1250f * t) * env * 0.45f;
        }
        AudioClip clip = AudioClip.Create("bomb_beep", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip BombBoom()
    {
        const int rate = 44100;
        int n = (int)(rate * 1.4f);
        float[] d = new float[n];
        System.Random rng = new System.Random(23);
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.12f;
            lp2 += (noise - lp2) * 0.02f;
            float low = Mathf.Sin(2f * Mathf.PI * (60f - 25f * t) * t) * Mathf.Exp(-t * 3.5f);
            float crack = noise * Mathf.Exp(-t * 35f);
            d[i] = Mathf.Clamp(low * 1.2f + lp * 1.8f * Mathf.Exp(-t * 5f) + lp2 * 4f * Mathf.Exp(-t * 2.5f) + crack * 0.7f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("bomb_boom", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }
}
