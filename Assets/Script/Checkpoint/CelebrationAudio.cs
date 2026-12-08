using System.Threading;
using UnityEngine;

public static class CelebrationAudio
{
    static AudioClip fanfare, riser, sting;
    static float[] fanBuf, stingBuf, riserBuf;
    static Thread worker;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    public static void Warmup()
    {
        if (worker != null || fanfare != null) return;
        fanfare = SoundBank.Load("victory_fanfare");
        sting = SoundBank.Load("arrival_sting");
        riser = SoundBank.Load("ascent_riser");
        if (fanfare != null && sting != null && riser != null) return;
        fanfare = sting = riser = null;
        worker = new Thread(() =>
        {
            fanBuf = MusicSynth.Fanfare();
            stingBuf = MusicSynth.Sting();
            riserBuf = MusicSynth.Riser(6.5f);
        });
        worker.IsBackground = true;
        worker.Start();
    }

    static void Prepare()
    {
        if (fanfare != null) return;
        Warmup();
        if (fanfare != null) return;
        worker.Join();
        fanfare = Clip("victory_fanfare", fanBuf);
        sting = Clip("arrival_sting", stingBuf);
        riser = Clip("ascent_riser", riserBuf);
    }

    static AudioClip Clip(string name, float[] buf)
    {
        AudioClip c = AudioClip.Create(name, buf.Length, 1, MusicSynth.Rate, false);
        c.SetData(buf, 0);
        return c;
    }

    public static void PlayFanfare()
    {
        Prepare();
        Play(fanfare, 1f);
        AudioManager.Get().DuckMusic(0.2f, fanfare.length);
    }

    public static void PlayRiser()
    {
        Prepare();
        Play(riser, 0.7f);
    }

    public static void PlaySting()
    {
        Prepare();
        Play(sting, 0.9f);
        AudioManager.Get().DuckMusic(0.35f, sting.length);
    }

    static void Play(AudioClip c, float vol)
    {
        if (c == null) return;
        AudioSource s = AudioManager.Get().Play(c, vol);
        if (s != null) s.priority = 0;
    }
}
