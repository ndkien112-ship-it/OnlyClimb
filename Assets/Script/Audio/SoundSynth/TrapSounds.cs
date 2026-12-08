using UnityEngine;

public static class TrapSounds
{
    public static AudioClip SawBuzz()
    {
        const int rate = 22050;
        int n = rate;
        float[] d = new float[n];
        System.Random rng = new System.Random(6);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.4f;
            float saw = 2f * ((t * 330f) % 1f) - 1f;
            float saw2 = 2f * ((t * 331.5f) % 1f) - 1f;
            float wob = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 9f * t);
            d[i] = Mathf.Clamp((saw * 0.18f + saw2 * 0.12f + lp * 0.25f) * wob, -1f, 1f);
        }
        int fade = rate / 50;
        for (int i = 0; i < fade; i++)
        {
            float f = i / (float)fade;
            d[i] *= f;
            d[n - 1 - i] *= f;
        }
        AudioClip clip = AudioClip.Create("saw_buzz", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip SawClang()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.45f);
        float[] d = new float[n];
        System.Random rng = new System.Random(27);
        float[] f = { 620f, 1490f, 2380f, 3410f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float s = 0f;
            for (int j = 0; j < f.Length; j++) s += Mathf.Sin(2f * Mathf.PI * f[j] * t) * Mathf.Exp(-t * (9f + j * 5f)) / (j + 1);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 50f);
            d[i] = Mathf.Clamp(s * 0.5f + noise * 0.5f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("saw_clang", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip BladeWhir()
    {
        const int rate = 22050;
        int n = rate;
        float[] d = new float[n];
        System.Random rng = new System.Random(3);
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.25f;
            lp2 += (lp - lp2) * 0.25f;
            float chop = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 5f * t);
            float hum = Mathf.Sin(2f * Mathf.PI * 90f * t) * 0.25f;
            d[i] = (lp2 * 1.6f * chop + hum * chop) * 0.6f;
        }
        int fade = rate / 50;
        for (int i = 0; i < fade; i++)
        {
            float k = i / (float)fade;
            d[i] *= k;
            d[n - 1 - i] *= k;
        }
        AudioClip clip = AudioClip.Create("blade_whir", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip BladeClang()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.6f);
        float[] d = new float[n];
        System.Random rng = new System.Random(11);
        float[] f = { 523f, 1347f, 2213f, 3170f };
        float[] k = { 7f, 10f, 14f, 18f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float s = 0f;
            for (int j = 0; j < f.Length; j++) s += Mathf.Sin(2f * Mathf.PI * f[j] * t) * Mathf.Exp(-t * k[j]) / (j + 1);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 60f);
            float thump = Mathf.Sin(2f * Mathf.PI * 80f * t) * Mathf.Exp(-t * 25f);
            d[i] = Mathf.Clamp(s * 0.45f + noise * 0.5f + thump * 0.5f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("blade_clang", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip SpinbladeWhir()
    {
        const int rate = 22050;
        int n = rate;
        float[] d = new float[n];
        System.Random rng = new System.Random(41);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.3f;
            float chop = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 24f * t);
            float tone = Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.2f + Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.08f;
            d[i] = Mathf.Clamp((lp * 0.5f + tone) * chop, -1f, 1f) * 0.7f;
        }
        int fade = rate / 50;
        for (int i = 0; i < fade; i++)
        {
            float f = i / (float)fade;
            d[i] *= f;
            d[n - 1 - i] *= f;
        }
        AudioClip clip = AudioClip.Create("spinblade_whir", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip SpinbladeSlice()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.5f);
        float[] d = new float[n];
        System.Random rng = new System.Random(57);
        float hp = 0f, prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            hp = 0.9f * (hp + noise - prev);
            prev = noise;
            float ring = Mathf.Sin(2f * Mathf.PI * 2400f * t) * Mathf.Exp(-t * 10f) + Mathf.Sin(2f * Mathf.PI * 3700f * t) * Mathf.Exp(-t * 14f) * 0.5f;
            d[i] = Mathf.Clamp(hp * Mathf.Exp(-t * 18f) * 0.6f + ring * 0.35f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("spinblade_slice", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip SpikeRattle()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.45f);
        float[] d = new float[n];
        System.Random rng = new System.Random(21);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float ct = t % 0.055f;
            float click = Mathf.Sin(2f * Mathf.PI * 2600f * ct) * Mathf.Exp(-ct * 140f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-ct * 220f) * 0.5f;
            d[i] = (click * 0.4f + noise * 0.3f) * (1f - t / 0.45f);
        }
        AudioClip clip = AudioClip.Create("spike_rattle", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip SpikeShing()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.6f);
        float[] d = new float[n];
        System.Random rng = new System.Random(33);
        float hp = 0f, prev = 0f;
        float[] f = { 1870f, 2950f, 4200f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            hp = 0.85f * (hp + noise - prev);
            prev = noise;
            float ring = 0f;
            for (int j = 0; j < f.Length; j++) ring += Mathf.Sin(2f * Mathf.PI * f[j] * t) * Mathf.Exp(-t * (7f + j * 4f)) / (j + 1);
            float thud = Mathf.Sin(2f * Mathf.PI * 70f * t) * Mathf.Exp(-t * 30f);
            d[i] = Mathf.Clamp(hp * Mathf.Exp(-t * 25f) * 0.5f + ring * 0.35f + thud * 0.6f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("spike_shing", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip SpikeScrape()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.5f);
        float[] d = new float[n];
        System.Random rng = new System.Random(44);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.08f;
            float env = Mathf.Sin(Mathf.PI * t / 0.5f);
            d[i] = lp * env * 1.4f;
        }
        AudioClip clip = AudioClip.Create("spike_scrape", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip SpikeblockHum()
    {
        const int rate = 22050;
        int n = rate * 2;
        float[] d = new float[n];
        System.Random rng = new System.Random(5);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.04f;
            float swish = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 4f * t);
            d[i] = (lp * 1.6f * swish + Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.15f) * 0.6f;
        }
        AudioClip clip = AudioClip.Create("spikeblock_hum", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip SpikeblockHit()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.35f);
        float[] d = new float[n];
        System.Random rng = new System.Random(11);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float body = Mathf.Sin(2f * Mathf.PI * 120f * t * (1f - t)) * Mathf.Exp(-t * 14f);
            float ting = Mathf.Sin(2f * Mathf.PI * 900f * t) * Mathf.Exp(-t * 25f) * 0.3f;
            d[i] = Mathf.Clamp(body + ting + noise * Mathf.Exp(-t * 60f) * 0.5f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("spikeblock_hit", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip RollerClang()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.5f);
        float[] d = new float[n];
        System.Random rng = new System.Random(17);
        float[] f = { 480f, 1210f, 2050f, 2980f };
        float[] k = { 8f, 11f, 15f, 20f };
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float s = 0f;
            for (int j = 0; j < f.Length; j++) s += Mathf.Sin(2f * Mathf.PI * f[j] * t) * Mathf.Exp(-t * k[j]) / (j + 1);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 55f);
            float thump = Mathf.Sin(2f * Mathf.PI * 75f * t) * Mathf.Exp(-t * 24f);
            d[i] = Mathf.Clamp(s * 0.45f + noise * 0.45f + thump * 0.55f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("roller_clang", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip HammerWhoosh()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.35f);
        float[] d = new float[n];
        System.Random rng = new System.Random(2);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cut = 0.05f + 0.35f * (t / 0.35f);
            lp += (noise - lp) * cut;
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.35f));
            d[i] = lp * env * 0.7f;
        }
        AudioClip clip = AudioClip.Create("hammer_whoosh", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip HammerBoom()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.8f);
        float[] d = new float[n];
        System.Random rng = new System.Random(31);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.08f;
            float low = Mathf.Sin(2f * Mathf.PI * 55f * t * (1f - 0.4f * t)) * Mathf.Exp(-t * 6f);
            float crack = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 60f);
            d[i] = Mathf.Clamp(low * 1.0f + lp * 2.5f * Mathf.Exp(-t * 8f) + crack * 0.5f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("hammer_boom", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip HammerTweet()
    {
        const int rate = 44100;
        int n = (int)(rate * 1.2f);
        float[] d = new float[n];
        float ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float seg = t % 0.3f;
            float f = 1800f + 900f * Mathf.Sin(seg / 0.3f * Mathf.PI);
            ph += 2f * Mathf.PI * f / rate;
            float env = Mathf.Sin(Mathf.PI * seg / 0.3f) * (1f - t / 1.2f);
            d[i] = Mathf.Sin(ph) * env * 0.25f;
        }
        AudioClip clip = AudioClip.Create("hammer_tweet", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip PunchBoing()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.5f);
        float[] d = new float[n];
        float ph = 0f;
        System.Random rng = new System.Random(4);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f = 140f + 420f * (1f - Mathf.Exp(-t * 12f)) + 35f * Mathf.Sin(2f * Mathf.PI * 18f * t) * Mathf.Exp(-t * 3f);
            ph += 2f * Mathf.PI * f / rate;
            float env = Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 7f);
            float click = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 90f);
            d[i] = Mathf.Clamp((Mathf.Sin(ph) + 0.3f * Mathf.Sin(ph * 2f)) * env * 0.45f + click * 0.5f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("punch_boing", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip PunchSmack()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.3f);
        float[] d = new float[n];
        System.Random rng = new System.Random(19);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.3f;
            float low = Mathf.Sin(2f * Mathf.PI * 110f * t * (1f - 0.6f * t)) * Mathf.Exp(-t * 22f);
            d[i] = Mathf.Clamp(lp * 1.4f * Mathf.Exp(-t * 40f) + low * 0.9f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("punch_smack", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip SpringRattle()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.4f);
        float[] d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float ct = t % 0.045f;
            float click = Mathf.Sin(2f * Mathf.PI * 1500f * ct) * Mathf.Exp(-ct * 120f);
            float creak = Mathf.Sin(2f * Mathf.PI * (300f + 400f * t) * t) * 0.3f;
            d[i] = (click * 0.35f + creak * 0.25f) * (t / 0.4f);
        }
        AudioClip clip = AudioClip.Create("spring_rattle", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip SpringBoing()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.6f);
        float[] d = new float[n];
        float ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f = 110f + 360f * (1f - Mathf.Exp(-t * 9f)) + 40f * Mathf.Sin(2f * Mathf.PI * 14f * t) * Mathf.Exp(-t * 2.5f);
            ph += 2f * Mathf.PI * f / rate;
            float env = Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 5f);
            float tone = Mathf.Sin(ph) + 0.35f * Mathf.Sin(ph * 2f) + 0.15f * Mathf.Sin(ph * 3f);
            float thump = Mathf.Sin(2f * Mathf.PI * 60f * t) * Mathf.Exp(-t * 25f);
            d[i] = Mathf.Clamp(tone * env * 0.45f + thump * 0.7f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("spring_boing", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip PadBoing()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.5f);
        float[] d = new float[n];
        float ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f = 150f + 330f * (1f - Mathf.Exp(-t * 11f)) + 30f * Mathf.Sin(2f * Mathf.PI * 17f * t) * Mathf.Exp(-t * 3f);
            ph += 2f * Mathf.PI * f / rate;
            float env = Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 6.5f);
            float tone = Mathf.Sin(ph) + 0.3f * Mathf.Sin(ph * 2f) + 0.12f * Mathf.Sin(ph * 3f);
            float thump = Mathf.Sin(2f * Mathf.PI * 68f * t) * Mathf.Exp(-t * 28f);
            d[i] = Mathf.Clamp(tone * env * 0.45f + thump * 0.6f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("pad_boing", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip PadChime()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.7f);
        float[] d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float a = Mathf.Sin(2f * Mathf.PI * 1318.5f * t) * Mathf.Exp(-t * 6f);
            float t2 = t - 0.07f;
            float b = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 1975.5f * t2) * Mathf.Exp(-t2 * 5f) : 0f;
            float att = Mathf.Clamp01(t / 0.003f);
            d[i] = (a * 0.4f + b * 0.35f) * att;
        }
        AudioClip clip = AudioClip.Create("pad_chime", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip WindGust()
    {
        const int rate = 22050;
        int n = rate * 2;
        float[] d = new float[n];
        System.Random rng = new System.Random(71);
        float lp = 0f, bp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cut = 0.08f + 0.06f * Mathf.Sin(2f * Mathf.PI * 0.5f * t) + 0.03f * Mathf.Sin(2f * Mathf.PI * 1.7f * t);
            lp += (noise - lp) * cut;
            bp += (lp - bp) * 0.5f;
            float swell = 0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 0.5f * t);
            d[i] = Mathf.Clamp((lp - bp * 0.5f) * 3f * swell, -1f, 1f);
        }
        int fade = rate / 20;
        for (int i = 0; i < fade; i++)
        {
            float f = i / (float)fade;
            d[i] *= f;
            d[n - 1 - i] *= f;
        }
        AudioClip clip = AudioClip.Create("wind_gust", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip OilSquelch()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.35f);
        float[] d = new float[n];
        System.Random rng = new System.Random(8);
        float lp = 0f, ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.06f;
            float f = 220f + 380f * Mathf.Exp(-t * 14f);
            ph += 2f * Mathf.PI * f / rate;
            float blub = Mathf.Sin(ph) * Mathf.Exp(-t * 12f);
            float env = Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * 9f);
            d[i] = Mathf.Clamp(lp * 2.2f * env + blub * 0.35f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("oil_squelch", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip BarrelRumble()
    {
        const int rate = 22050;
        int n = rate * 2;
        float[] d = new float[n];
        System.Random rng = new System.Random(13);
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.05f;
            lp2 += (lp - lp2) * 0.05f;
            float knock = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * 4f * t)), 12f);
            float hum = Mathf.Sin(2f * Mathf.PI * 48f * t) * 0.3f;
            d[i] = Mathf.Clamp((lp2 * 6f + hum) * (0.6f + 0.4f * knock), -1f, 1f) * 0.8f;
        }
        int fade = rate / 40;
        for (int i = 0; i < fade; i++)
        {
            float k = i / (float)fade;
            d[i] *= k;
            d[n - 1 - i] *= k;
        }
        AudioClip clip = AudioClip.Create("barrel_rumble", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip BarrelThump()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.4f);
        float[] d = new float[n];
        System.Random rng = new System.Random(29);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.15f;
            float body = Mathf.Sin(2f * Mathf.PI * 85f * t * (1f - 0.5f * t)) * Mathf.Exp(-t * 14f);
            float wood = Mathf.Sin(2f * Mathf.PI * 340f * t) * Mathf.Exp(-t * 30f);
            d[i] = Mathf.Clamp(body * 0.9f + wood * 0.4f + lp * 1.5f * Mathf.Exp(-t * 35f), -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("barrel_thump", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip GuillotineCreak()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.6f);
        float[] d = new float[n];
        System.Random rng = new System.Random(7);
        float ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f = 140f + 60f * Mathf.Sin(t * 9f) + (float)rng.NextDouble() * 30f;
            ph += 2f * Mathf.PI * f / rate;
            float saw = (ph / (2f * Mathf.PI)) % 1f * 2f - 1f;
            float env = Mathf.Sin(Mathf.PI * t / 0.6f);
            d[i] = saw * env * 0.25f * (0.6f + 0.4f * Mathf.Sin(t * 55f));
        }
        AudioClip clip = AudioClip.Create("guillotine_creak", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip GuillotineSlam()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.9f);
        float[] d = new float[n];
        System.Random rng = new System.Random(19);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.1f;
            float thud = Mathf.Sin(2f * Mathf.PI * 70f * t * (1f - 0.5f * t)) * Mathf.Exp(-t * 7f);
            float ring = (Mathf.Sin(2f * Mathf.PI * 1250f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 1870f * t)) * Mathf.Exp(-t * 9f) * 0.25f;
            float crack = noise * Mathf.Exp(-t * 70f);
            d[i] = Mathf.Clamp(thud + lp * 2f * Mathf.Exp(-t * 10f) + ring + crack * 0.5f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("guillotine_slam", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip GuillotineClick()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.06f);
        float[] d = new float[n];
        System.Random rng = new System.Random(3);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            d[i] = (noise * 0.6f + Mathf.Sin(2f * Mathf.PI * 2200f * t) * 0.4f) * Mathf.Exp(-t * 90f);
        }
        AudioClip clip = AudioClip.Create("guillotine_click", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip CrossbowTick()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.12f);
        float[] d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float a = Mathf.Sin(2f * Mathf.PI * 1800f * t) * Mathf.Exp(-t * 60f);
            float t2 = t - 0.05f;
            float b = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 2400f * t2) * Mathf.Exp(-t2 * 70f) : 0f;
            d[i] = (a + b) * 0.4f;
        }
        AudioClip clip = AudioClip.Create("crossbow_tick", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip CrossbowTwang()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.55f);
        float[] d = new float[n];
        System.Random rng = new System.Random(5);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float f = 150f * (1f + 0.25f * Mathf.Exp(-t * 40f));
            float s = 0f;
            for (int h = 1; h <= 5; h++) s += Mathf.Sin(2f * Mathf.PI * f * h * t) * Mathf.Exp(-t * (6f + h * 5f)) / h;
            float click = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 120f);
            d[i] = Mathf.Clamp(s * 0.5f + click * 0.6f, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("crossbow_twang", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip CrossbowThunk()
    {
        const int rate = 44100;
        int n = (int)(rate * 0.35f);
        float[] d = new float[n];
        System.Random rng = new System.Random(9);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (noise - lp) * 0.12f;
            float low = Mathf.Sin(2f * Mathf.PI * 95f * t * (1f - 0.6f * t)) * Mathf.Exp(-t * 18f);
            d[i] = Mathf.Clamp(low * 0.8f + lp * 1.8f * Mathf.Exp(-t * 30f), -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("crossbow_thunk", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static AudioClip FlameWhoosh()
    {
        int rate = 22050;
        int len = (int)(rate * 1.2f);
        float[] d = new float[len];
        System.Random rnd = new System.Random(7);
        float lp = 0f;
        for (int i = 0; i < len; i++)
        {
            float u = i / (float)len;
            float env = Mathf.Clamp01(u / 0.06f) * Mathf.Pow(1f - u, 1.4f);
            float n = (float)(rnd.NextDouble() * 2.0 - 1.0);
            lp += (n - lp) * 0.18f;
            d[i] = lp * env * 0.9f;
        }
        AudioClip clip = AudioClip.Create("FlameWhoosh", len, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }
}
