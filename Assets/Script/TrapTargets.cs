using System.Collections.Generic;
using UnityEngine;

// INTERFACE ITrapTarget: "hợp đồng" mà mọi đối tượng bị bẫy tác động phải có.
// PlayerController và ChaserMonster đều cài interface này, nên một bẫy dùng được cho cả người lẫn quái.
public interface ITrapTarget
{
    CharacterController Body { get; }
    bool IsPlayer { get; }
    bool Active { get; }
    float VerticalVelocity { get; }
    float SurfaceTraction { get; set; }
    float SurfaceSpeedMultiplier { get; set; }
    float SurfaceJumpMultiplier { get; set; }
    Vector3 WindVelocity { get; set; }
    // Các hành động bẫy có thể làm: bắn lên cao, đẩy lùi, làm choáng, giết
    void Launch(float height);
    void Knockback(Vector3 push, float upHeight);
    void Stun(float seconds);
    void Kill();
}

// Danh sách toàn cục các mục tiêu đang sống, bẫy duyệt danh sách này thay vì tìm từng object
public static class TrapTargets
{
    public static readonly List<ITrapTarget> All = new List<ITrapTarget>();
    static readonly Dictionary<long, float> cooldowns = new Dictionary<long, float>();

    // Thêm vào danh sách (gọi trong OnEnable)
    public static void Register(ITrapTarget t)
    {
        if (!All.Contains(t)) All.Add(t);
    }

    public static void Unregister(ITrapTarget t)
    {
        All.Remove(t);
    }

    // Ghép id bẫy và id mục tiêu thành một khoá 64-bit
    static long Key(Object trap, ITrapTarget t)
    {
        int a = trap.GetInstanceID();
        int b = (t as Object) != null ? ((Object)t).GetInstanceID() : t.GetHashCode();
        return ((long)a << 32) ^ (uint)b;
    }

    // Bẫy đã hết thời gian chờ với mục tiêu này chưa (tránh trúng liên tục mỗi khung hình)
    public static bool Ready(Object trap, ITrapTarget t)
    {
        float until;
        return !cooldowns.TryGetValue(Key(trap, t), out until) || Time.time >= until;
    }

    // Đặt thời gian chờ sau khi bẫy vừa đánh trúng
    public static void Cooldown(Object trap, ITrapTarget t, float seconds)
    {
        cooldowns[Key(trap, t)] = Time.time + seconds;
    }

    // Lấy bản sao danh sách, bỏ các object đã bị huỷ
    public static ITrapTarget[] Snapshot()
    {
        for (int i = All.Count - 1; i >= 0; i--)
            if ((All[i] as Object) == null) All.RemoveAt(i);
        return All.ToArray();
    }
}

// TrapDanger: mỗi khung hình các bẫy đánh dấu vùng nguy hiểm, quái dùng để né bẫy
public static class TrapDanger
{
    static readonly List<Bounds> zones = new List<Bounds>();
    static readonly Dictionary<int, Renderer[]> cache = new Dictionary<int, Renderer[]>();
    static int frame = -1;

    static void Fresh()
    {
        if (frame == Time.frameCount) return;
        frame = Time.frameCount;
        zones.Clear();
        if (cache.Count > 300) cache.Clear();
    }

    public static void Mark(Bounds b)
    {
        Fresh();
        zones.Add(b);
    }

    public static void MarkObject(Transform t, float pad, Vector3 sweep)
    {
        if (t == null) return;
        Renderer[] rs;
        int id = t.GetInstanceID();
        if (!cache.TryGetValue(id, out rs) || rs == null)
        {
            rs = t.GetComponentsInChildren<Renderer>();
            cache[id] = rs;
        }
        bool first = true;
        Bounds b = new Bounds();
        foreach (Renderer r in rs)
        {
            if (r == null || !r.enabled || r is ParticleSystemRenderer || r is LineRenderer) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        if (first) return;
        b.Expand(pad * 2f);
        if (sweep.sqrMagnitude > 0.0001f)
        {
            Bounds s = b;
            s.center += sweep;
            b.Encapsulate(s);
        }
        Mark(b);
    }

    // Kiểm tra một điểm có nằm trong vùng nguy hiểm không
    public static bool At(Vector3 p, float r)
    {
        if (frame != Time.frameCount) return false;
        float rr = r * r;
        for (int i = 0; i < zones.Count; i++)
            if (zones[i].SqrDistance(p) <= rr) return true;
        return false;
    }
}

// TrapAudio: cấu hình chung âm thanh 3D của bẫy (âm lượng, khoảng nghe, chống phát chồng)
public static class TrapAudio
{
    public static float Volume = 0.4f;
    public static float HitVolume = 0.75f;
    public static float Range = 0.6f;
    public static float RepeatGap = 0.07f;

    static readonly Dictionary<int, float> lastPlay = new Dictionary<int, float>();

    public static void Setup(AudioSource a)
    {
        if (a == null) return;
        a.maxDistance *= Range;
        a.minDistance = Mathf.Min(a.minDistance, a.maxDistance * 0.25f);
        a.rolloffMode = AudioRolloffMode.Linear;
        a.dopplerLevel = 0f;
        a.priority = 180;
    }

    static bool Allow(AudioClip c)
    {
        if (c == null) return false;
        int id = c.GetInstanceID();
        float now = Time.time;
        float t;
        if (lastPlay.TryGetValue(id, out t) && now - t < RepeatGap && now >= t) return false;
        lastPlay[id] = now;
        if (lastPlay.Count > 200) lastPlay.Clear();
        return true;
    }

    public static void OneShot(AudioSource src, AudioClip clip, float vol)
    {
        if (src == null || !Allow(clip)) return;
        src.PlayOneShot(clip, vol * Volume);
    }

    public static void PlayAt(AudioClip clip, Vector3 pos, float vol)
    {
        if (!Allow(clip)) return;
        GameObject g = new GameObject("TrapSound");
        g.transform.position = pos;
        AudioSource a = g.AddComponent<AudioSource>();
        a.clip = clip;
        a.spatialBlend = 1f;
        a.minDistance = 3f;
        a.maxDistance = 40f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.dopplerLevel = 0f;
        a.volume = Mathf.Clamp01(vol * HitVolume);
        a.Play();
        Object.Destroy(g, clip.length + 0.1f);
    }
}
