using UnityEngine;

public static class MonsterSounds
{
    public static AudioClip MonsterHuh()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.45f);
        float[] d = new float[n];
        float ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f = 260f + 520f * (t / 0.45f) * (t / 0.45f);
            ph += 2f * Mathf.PI * f / rate;
            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((0.45f - t) / 0.08f);
            float voice = Mathf.Sin(ph) + 0.5f * Mathf.Sin(ph * 2f) + 0.25f * Mathf.Sin(ph * 3f);
            float vib = 1f + 0.15f * Mathf.Sin(2f * Mathf.PI * 22f * t);
            d[i] = voice * env * vib * 0.25f;
        }
        AudioClip clip = AudioClip.Create("monster_huh", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip MonsterChomp()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.35f);
        float[] d = new float[n];
        System.Random rng = new System.Random(81);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float s = 0f;
            float[] hitsT = { 0f, 0.12f };
            foreach (float h in hitsT)
            {
                float u = t - h;
                if (u < 0f) continue;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                s += noise * Mathf.Exp(-u * 70f) * 0.6f + Mathf.Sin(2f * Mathf.PI * 160f * u) * Mathf.Exp(-u * 30f) * 0.7f;
            }
            d[i] = Mathf.Clamp(s, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("monster_chomp", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip MonsterPoof()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.4f);
        float[] d = new float[n];
        System.Random rng = new System.Random(93);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.12f;
            float pop = Mathf.Sin(2f * Mathf.PI * (500f - 700f * t) * t) * Mathf.Exp(-t * 20f);
            d[i] = Mathf.Clamp(lp * 2f * Mathf.Exp(-t * 9f) + pop * 0.4f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("monster_poof", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }
}
