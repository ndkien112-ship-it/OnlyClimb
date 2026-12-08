using System.Collections;
using UnityEngine;

// BẪY GAI: viết theo kiểu MÁY TRẠNG THÁI (state machine).
// Ẩn -> Cảnh báo -> Đâm lên -> Giữ -> Thu về -> Ẩn ... lặp lại.
public class SpikeTrap : MonoBehaviour
{
    // Timed: tự đâm theo chu kỳ; OnStep: đâm khi người chơi bước lên. Kill: giết; Launch: hất văng
    public enum TriggerMode { Timed, OnStep }
    public enum HitMode { Kill, Launch }

    [Header("Mode")]
    public TriggerMode triggerMode = TriggerMode.Timed;
    public HitMode hitMode = HitMode.Kill;

    [Header("Timing")]
    // Thời gian mỗi pha (giây), chỉnh được trong Inspector
    public float hiddenTime = 1.6f;
    public float warnTime = 0.5f;
    public float stabTime = 0.07f;
    public float holdTime = 0.9f;
    public float retractTime = 0.5f;
    public float startOffset = 0f;
    public bool randomOffset = true;

    [Header("Spike Height")]
    [Range(0.3f, 1.2f)] public float upRatio = 0.75f;
    public bool reverse;

    [Header("Launch Mode")]
    public float launchHeight = 4f;
    public float launchPush = 8f;

    [Header("Sound")]
    public AudioClip warnClip;
    public AudioClip stabClip;
    public AudioClip retractClip;
    [Range(0f, 1f)] public float volume = 0.8f;

    static AudioClip rattle, shing, scrape;

    // Các trạng thái của bẫy
    enum Phase { Hidden, Warn, Stab, Hold, Retract }

    Transform spikes;
    float spikeTop;
    float spikeH;
    float downY, peekY, upY, curOffset;
    Vector3 spikeUp;
    Quaternion frame = Quaternion.identity;
    Vector3 areaCenter;
    Vector3 areaExtents;
    float baseBottom;
    Vector3 spikeRest;
    Phase phase = Phase.Hidden;
    float phaseTime;
    bool armed;
    bool killed;
    float hitCooldown;

    ITrapTarget pc;
    CharacterController player;
    AudioSource audioSrc;

    void Awake()
    {
        Transform baseT = null;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.transform == transform) continue;
            string n = mf.name.ToLower();
            if (n.Contains("base")) baseT = mf.transform;
            else if (spikes == null && n.Contains("spike")) spikes = mf.transform;
        }
        if (baseT == null && GetComponent<MeshFilter>() != null) baseT = transform;

        if (spikes == null)
        {
            Debug.LogWarning("SpikeTrap: khong tim thay object dinh nhon.", this);
            enabled = false;
            return;
        }

        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;
        foreach (Animation a in GetComponentsInChildren<Animation>()) { a.Stop(); a.enabled = false; }
        foreach (Collider c in spikes.GetComponents<Collider>()) c.enabled = false;

        frame = Quaternion.FromToRotation(Vector3.up, DetectUp());
        Bounds sb = LocalBounds(spikes);
        spikeTop = sb.max.y;
        spikeH = Mathf.Max(0.01f, sb.size.y);
        spikeRest = spikes.localPosition;
        spikeUp = spikes.parent.InverseTransformVector(transform.TransformVector(frame * Vector3.up));

        Bounds area = LocalBounds(baseT != null ? baseT : spikes);
        areaCenter = area.center;
        areaExtents = area.extents;
        baseBottom = area.min.y;
        float baseTop = baseT != null ? area.max.y : sb.min.y;

        downY = baseTop - spikeH * 0.05f - spikeTop;
        peekY = baseTop + spikeH * 0.2f - spikeTop;
        upY = baseTop + spikeH * upRatio - spikeTop;

        if (baseT != null && baseT.GetComponent<Collider>() == null)
        {
            Bounds bb = baseT.GetComponent<MeshFilter>().sharedMesh.bounds;
            BoxCollider box = baseT.gameObject.AddComponent<BoxCollider>();
            box.center = bb.center;
            box.size = bb.size;
        }

        SetSpikeY(downY);

        phaseTime = randomOffset ? Random.Range(0f, hiddenTime + warnTime + holdTime) : startOffset;
        if (!randomOffset) phaseTime = -startOffset;

        BuildAudio();
    }

    Bounds LocalBounds(Transform t)
    {
        Bounds mb = t.GetComponent<MeshFilter>().sharedMesh.bounds;
        Bounds b = new Bounds();
        bool first = true;
        for (int i = 0; i < 8; i++)
        {
            Vector3 c = new Vector3(
                (i & 1) == 0 ? mb.min.x : mb.max.x,
                (i & 2) == 0 ? mb.min.y : mb.max.y,
                (i & 4) == 0 ? mb.min.z : mb.max.z);
            Vector3 l = Quaternion.Inverse(frame) * transform.InverseTransformPoint(t.TransformPoint(c));
            if (first) { b = new Bounds(l, Vector3.zero); first = false; }
            else b.Encapsulate(l);
        }
        return b;
    }

    Vector3 DetectUp()
    {
        return reverse ? Vector3.down : Vector3.up;
    }

    // Mỗi khung hình: tăng thời gian pha hiện tại, chạy logic của pha đó bằng switch
    void Update()
    {
        // Đánh dấu vùng nguy hiểm để quái biết né
        if (hitMode == HitMode.Kill) TrapDanger.MarkObject(transform, 0.25f, Vector3.zero);
        if (killed) return;

        if (player == null)
        {
            pc = FindObjectOfType<PlayerController>();
            if (pc != null) player = pc.Body;
        }

        if (hitCooldown > 0f) hitCooldown -= Time.deltaTime;

        phaseTime += Time.deltaTime;

        // Mỗi case là một trạng thái
        switch (phase)
        {
            // Ẩn dưới sàn: hết giờ (Timed) hoặc có người bước vào (OnStep) thì chuyển sang cảnh báo
            case Phase.Hidden:
                SetSpikeY(downY);
                if (triggerMode == TriggerMode.Timed)
                {
                    if (phaseTime >= hiddenTime) Enter(Phase.Warn);
                }
                else if (PlayerInside(out _))
                {
                    Enter(Phase.Warn);
                }
                break;

            // Cảnh báo: gai nhú lên một chút và rung để người chơi kịp né
            case Phase.Warn:
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, warnTime * 0.4f));
                // Rung bằng hàm sin tần số cao
                float shake = Mathf.Sin(Time.time * 70f) * spikeH * 0.02f;
                SetSpikeY(Mathf.Lerp(downY, peekY, k) + shake);
                if (phaseTime >= warnTime) Enter(Phase.Stab);
                break;
            }

            // Đâm lên rất nhanh (0.07 giây), k*k để tăng tốc dần, kiểm tra trúng ai
            case Phase.Stab:
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, stabTime));
                SetSpikeY(Mathf.Lerp(peekY, upY + spikeH * 0.1f, k * k));
                CheckHit();
                if (phaseTime >= stabTime) Enter(Phase.Hold);
                break;
            }

            // Giữ gai trên cao, hơi rung rồi dừng (dao động tắt dần exp * cos)
            case Phase.Hold:
            {
                float settle = Mathf.Exp(-phaseTime * 18f) * Mathf.Cos(phaseTime * 45f) * spikeH * 0.1f;
                SetSpikeY(upY + settle);
                CheckHit();
                if (phaseTime >= holdTime) Enter(Phase.Retract);
                break;
            }

            // Thu gai về bằng smoothstep, nửa đầu vẫn còn gây sát thương
            case Phase.Retract:
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, retractTime));
                float e = k * k * (3f - 2f * k);
                SetSpikeY(Mathf.Lerp(upY, downY, e));
                if (k < 0.5f) CheckHit();
                if (phaseTime >= retractTime) Enter(Phase.Hidden);
                break;
            }
        }
    }

    // Chuyển trạng thái: reset bộ đếm thời gian, phát âm thanh đúng pha
    void Enter(Phase p)
    {
        phase = p;
        phaseTime = 0f;

        if (p == Phase.Warn) Play(warnClip != null ? warnClip : rattle, 0.6f);
        else if (p == Phase.Stab) Play(stabClip != null ? stabClip : shing, 1f);
        else if (p == Phase.Retract) Play(retractClip != null ? retractClip : scrape, 0.45f);
    }

    // Dịch chuyển cụm gai lên xuống theo trục của bẫy
    void SetSpikeY(float y)
    {
        curOffset = y;
        spikes.localPosition = spikeRest + spikeUp * y;
    }

    Vector3 ToTrap(Vector3 world)
    {
        return Quaternion.Inverse(frame) * transform.InverseTransformPoint(world);
    }

    // Đổi vị trí chân người chơi sang toạ độ của bẫy, kiểm tra có đứng trên vùng gai không
    bool PlayerInside(out Vector3 feetLocal)
    {
        feetLocal = Vector3.zero;
        if (player == null || !player.enabled) return false;

        Transform pt = player.transform;
        float sy = Mathf.Abs(pt.lossyScale.y);
        float r = player.radius * Mathf.Max(Mathf.Abs(pt.lossyScale.x), Mathf.Abs(pt.lossyScale.z));
        float half = Mathf.Max(0f, player.height * sy * 0.5f - r);
        Vector3 c = pt.TransformPoint(player.center);
        Vector3 a = ToTrap(c + pt.up * half);
        Vector3 d = ToTrap(c - pt.up * half);
        Vector3 low = a.y < d.y ? a : d;
        Vector3 ls = transform.lossyScale;
        float rl = r / Mathf.Max(0.0001f, (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f);
        feetLocal = low - Vector3.up * rl;

        if (Mathf.Abs(low.x - areaCenter.x) > areaExtents.x * 0.85f + rl * 0.5f) return false;
        if (Mathf.Abs(low.z - areaCenter.z) > areaExtents.z * 0.85f + rl * 0.5f) return false;
        if (feetLocal.y < baseBottom - 0.5f) return false;
        return feetLocal.y < areaCenter.y + areaExtents.y + 1.2f;
    }

    // Duyệt mọi mục tiêu (người chơi và quái) qua TrapTargets, kiểm tra từng cái
    void CheckHit()
    {
        ITrapTarget keepPc = pc;
        CharacterController keepBody = player;
        foreach (ITrapTarget t in TrapTargets.Snapshot())
        {
            if (!t.Active) continue;
            pc = t;
            player = t.Body;
            CheckHitOne();
        }
        pc = keepPc;
        player = keepBody;
    }

    // Kiểm tra một mục tiêu: hết thời gian chờ chưa, có đứng trên gai không, mũi gai đã chạm chân chưa
    void CheckHitOne()
    {
        if (!TrapTargets.Ready(this, pc)) return;
        if (!PlayerInside(out Vector3 feet)) return;

        float tip = spikeTop + curOffset;
        if (feet.y > tip - 0.05f) return;

        // Đánh trúng rồi thì chờ 0.6 giây mới đánh lại được
        TrapTargets.Cooldown(this, pc, 0.6f);

        // Chế độ hất văng: đẩy mục tiêu ra xa tâm bẫy và nảy lên (gọi qua interface ITrapTarget)
        if (hitMode == HitMode.Launch)
        {
            Vector3 up = transform.TransformDirection(frame * Vector3.up).normalized;
            if (up.y > 0.7f)
            {
                Vector3 away = player.transform.position - transform.TransformPoint(frame * areaCenter);
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = transform.forward;
                pc.Knockback(away.normalized * launchPush, launchHeight);
            }
            else
            {
                Vector3 push = up;
                push.y = 0f;
                if (push.sqrMagnitude < 0.01f) push = transform.forward;
                pc.Knockback(push.normalized * launchPush * 1.3f, up.y < -0.7f ? 0f : launchHeight * 0.35f);
            }
            return;
        }

        // Chế độ giết: gọi Kill() qua interface
        pc.Kill();
    }

    IEnumerator KillFallback()
    {
        yield return new WaitForSeconds(0.8f);
        if (player != null && player.enabled)
        {
            GameObject k = new GameObject("Spike_Kill");
            k.tag = "Lava";
            k.transform.position = player.transform.position + Vector3.up;
            BoxCollider bc = k.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = Vector3.one * 3f;
            Destroy(k, 2f);
        }
        killed = false;
    }

    void BuildAudio()
    {
        if (rattle == null) rattle = MakeRattle();
        if (shing == null) shing = MakeShing();
        if (scrape == null) scrape = MakeScrape();

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 1f;
        audioSrc.rolloffMode = AudioRolloffMode.Linear;
        audioSrc.minDistance = 3f;
        audioSrc.maxDistance = 25f;
        TrapAudio.Setup(audioSrc);
        audioSrc.dopplerLevel = 0f;
    }

    void Play(AudioClip clip, float vol)
    {
        if (audioSrc == null || clip == null) return;
        audioSrc.pitch = Random.Range(0.94f, 1.06f);
        TrapAudio.OneShot(audioSrc, clip, vol * volume);
    }

    static AudioClip MakeRattle()
    {
        AudioClip clip = SoundBank.Load("spike_rattle");
        return clip != null ? clip : TrapSounds.SpikeRattle();
    }

    static AudioClip MakeShing()
    {
        AudioClip clip = SoundBank.Load("spike_shing");
        return clip != null ? clip : TrapSounds.SpikeShing();
    }

    static AudioClip MakeScrape()
    {
        AudioClip clip = SoundBank.Load("spike_scrape");
        return clip != null ? clip : TrapSounds.SpikeScrape();
    }
}
