using UnityEngine;

public static class MenuSounds
{
    public static AudioClip MenuWhoosh()
    {
        const int rate = 44100;
        int cnt = (int)(rate * 0.8f);
        float[] d = new float[cnt];
        System.Random rng = new System.Random(5);
        float lp = 0f;
        for (int i = 0; i < cnt; i++)
        {
            float t = i / (float)rate;
            float k = t / 0.8f;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * Mathf.Lerp(0.02f, 0.25f, Mathf.Sin(k * Mathf.PI));
            float low = Mathf.Sin(2f * Mathf.PI * (70f + 40f * k) * t) * 0.35f;
            d[i] = (lp * 1.8f + low) * Mathf.Sin(k * Mathf.PI) * 0.6f;
        }
        AudioClip c = AudioClip.Create("menu_whoosh", cnt, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }
}
