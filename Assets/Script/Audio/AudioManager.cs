using System.Collections.Generic;
using UnityEngine;

// AUDIO MANAGER: phát mọi âm thanh hiệu ứng trong game.
// Dùng OBJECT POOLING: tạo sẵn 10 nguồn 2D + 16 nguồn 3D, dùng lại liên tục, không tạo/huỷ AudioSource mỗi lần phát.
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Volume (0 - 1)")]
    [Range(0f, 1f)] public float masterVolume = 1f;
    [Range(0f, 1f)] public float musicVolume = 1f;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    [Header("Pool")]
    // Số nguồn âm 2D (giao diện, tiếng nhân vật) và 3D (bẫy, quái: nghe to nhỏ theo khoảng cách)
    public int voices2D = 10;
    public int voices3D = 16;
    public float maxDistance3D = 35f;

    [Header("Debug")]
    [SerializeField] int playingNow;
    [SerializeField] string lastSound;
    [SerializeField] List<string> recentSounds = new List<string>();
    [SerializeField] List<string> soundGroups = new List<string>();

    readonly List<AudioSource> pool2D = new List<AudioSource>();
    readonly List<AudioSource> pool3D = new List<AudioSource>();
    int next2D, next3D;
    bool paused;

    // Tự tạo AudioManager trước khi scene đầu tiên load
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        if (FindObjectOfType<AudioManager>() != null) return;
        new GameObject("AudioManager").AddComponent<AudioManager>();
    }

    // Cách gọi chung từ mọi script: AudioManager.Get().Play(...)
    public static AudioManager Get()
    {
        if (Instance == null) new GameObject("AudioManager").AddComponent<AudioManager>();
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        // Sống qua các lần đổi scene, âm thanh không bị cắt
        DontDestroyOnLoad(gameObject);
        // Tạo 2 hồ nguồn âm: spatialBlend 0 = 2D, 1 = 3D
        BuildPool(pool2D, voices2D, "SFX 2D", 0f);
        BuildPool(pool3D, voices3D, "SFX 3D", 1f);
        masterVolume = GameSettings.Master;
        musicVolume = GameSettings.Music;
        sfxVolume = GameSettings.Sfx;
        soundGroups.Clear();
        foreach (string[] g in SoundBank.Groups) soundGroups.Add(g[0] + "  (" + (g.Length - 1) + ")");
    }

    // Tạo sẵn count AudioSource, mỗi cái là một object con
    void BuildPool(List<AudioSource> pool, int count, string label, float spatial)
    {
        Transform holder = new GameObject(label).transform;
        holder.SetParent(transform, false);
        for (int i = 0; i < count; i++)
        {
            GameObject voice = new GameObject("Voice " + (i + 1));
            voice.transform.SetParent(holder, false);
            AudioSource s = voice.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = spatial;
            // Âm 3D nhỏ dần tuyến tính từ 3 m tới maxDistance3D (35 m) thì tắt hẳn
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 3f;
            s.maxDistance = maxDistance3D;
            s.dopplerLevel = 0f;
            pool.Add(s);
        }
    }

    // Lấy một nguồn âm đang rảnh, tìm vòng tròn từ vị trí con trỏ
    AudioSource Take(List<AudioSource> pool, ref int cursor)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            int k = (cursor + i) % pool.Count;
            if (!pool[k].isPlaying)
            {
                cursor = (k + 1) % pool.Count;
                return pool[k];
            }
        }
        // Hết nguồn rảnh thì lấy nguồn cũ nhất để phát đè
        AudioSource oldest = pool[cursor];
        cursor = (cursor + 1) % pool.Count;
        return oldest;
    }

    // Phát âm 2D theo tên file (SoundBank tự tìm file MP3)
    public AudioSource Play(string name, float volume = 1f, float pitch = 1f)
    {
        return Play(SoundBank.Load(name), volume, pitch);
    }

    public AudioSource Play(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null) return null;
        AudioSource s = Take(pool2D, ref next2D);
        s.transform.localPosition = Vector3.zero;
        return Fire(s, clip, volume, pitch);
    }

    // Phát âm 3D tại một vị trí trong thế giới
    public AudioSource PlayAt(string name, Vector3 position, float volume = 1f, float pitch = 1f)
    {
        return PlayAt(SoundBank.Load(name), position, volume, pitch);
    }

    public AudioSource PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f)
    {
        if (clip == null) return null;
        AudioSource s = Take(pool3D, ref next3D);
        // Đặt nguồn âm tại vị trí phát ra tiếng
        s.transform.position = position;
        return Fire(s, clip, volume, pitch);
    }

    // Gán clip, âm lượng, cao độ rồi phát
    AudioSource Fire(AudioSource s, AudioClip clip, float volume, float pitch)
    {
        s.clip = clip;
        s.volume = Mathf.Clamp01(volume);
        s.pitch = pitch;
        s.priority = 128;
        s.Play();
        Report(clip.name, s.spatialBlend > 0.5f ? "3D" : "2D");
        return s;
    }

    // Ghi lại 15 âm thanh gần nhất để xem trong Inspector khi debug
    public static void Report(string sound, string channel)
    {
        if (Instance == null) return;
        Instance.lastSound = sound;
        Instance.recentSounds.Insert(0, Time.time.ToString("0.00") + "s  " + sound + "  [" + channel + "]");
        if (Instance.recentSounds.Count > 15) Instance.recentSounds.RemoveAt(Instance.recentSounds.Count - 1);
    }

    // Chỉnh âm lượng tổng, nhạc, hiệu ứng từ Settings
    public void SetVolumes(float master, float music, float sfx)
    {
        masterVolume = GameSettings.Master = Mathf.Clamp01(master);
        musicVolume = GameSettings.Music = Mathf.Clamp01(music);
        sfxVolume = GameSettings.Sfx = Mathf.Clamp01(sfx);
        GameSettings.ApplyAudio();
    }

    public void DuckMusic(float amount, float seconds)
    {
        DontDestroyAudio.Duck(amount, seconds);
    }

    // Tạm dừng toàn bộ âm thanh (AudioListener.pause) khi pause game hoặc xem quảng cáo
    public void PauseAll()
    {
        paused = true;
        AudioListener.pause = true;
    }

    public void ResumeAll()
    {
        paused = false;
        AudioListener.pause = false;
    }

    public bool IsPaused { get { return paused; } }

    void Update()
    {
        int n = 0;
        foreach (AudioSource s in pool2D) if (s.isPlaying) n++;
        foreach (AudioSource s in pool3D) if (s.isPlaying) n++;
        playingNow = n;
        masterVolume = GameSettings.Master;
        musicVolume = GameSettings.Music;
        sfxVolume = GameSettings.Sfx;
    }

    void OnValidate()
    {
        if (Application.isPlaying && Instance == this) SetVolumes(masterVolume, musicVolume, sfxVolume);
    }
}
