using UnityEngine;

public class PunchTrap : MonoBehaviour
{
    public enum HitMode { Knockback, Kill }

    [Header("Animation")]
    public AnimationClip punchClip;
    [Range(0.1f, 1f)] public float peakTime = 0.467f;
    [Range(0.1f, 1f)] public float holdEndTime = 0.633f;

    [Header("Timing")]
    public float idleTime = 2f;
    public float warnTime = 0.4f;
    public float punchTime = 0.12f;
    public float holdTime = 0.35f;
    public float retractTime = 0.6f;
    public bool randomOffset = true;
    public float startOffset = 0f;

    [Header("Trigger")]
    public bool triggerOnApproach = false;
    public float approachRange = 4f;

    [Header("Hit")]
    public HitMode hitMode = HitMode.Knockback;
    public float knockbackForce = 16f;
    public float knockbackUp = 2.5f;
    public float hitPadding = 0.25f;

    [Header("Sound")]
    public AudioClip punchClipSound;
    public AudioClip hitClip;
    [Range(0f, 1f)] public float volume = 0.9f;

    static AudioClip boing, smack;

    enum Phase { Idle, Warn, Punch, Hold, Retract }

    GameObject animRoot;
    ClipSampler sampler;
    Transform glove;
    Transform box;
    Vector3 boxRestLocal;
    Vector3 punchDirLocal;
    Phase phase = Phase.Idle;
    float phaseTime;
    float clipLength;
    readonly System.Collections.Generic.HashSet<ITrapTarget> hitSet = new System.Collections.Generic.HashSet<ITrapTarget>();
    bool ready;

    ITrapTarget pc;
    CharacterController player;
    AudioSource audioSrc;

    void Awake()
    {
        Animator anim = GetComponentInChildren<Animator>();
        if (punchClip == null && anim != null && anim.runtimeAnimatorController != null && anim.runtimeAnimatorController.animationClips.Length > 0)
            punchClip = anim.runtimeAnimatorController.animationClips[0];

        foreach (Transform t in GetComponentsInChildren<Transform>())
        {
            string n = t.name.ToLower();
            if (n == "nurbscurve.001") glove = t;
            else if (n.Contains("puncher box")) box = t;
            else if (animRoot == null && n.Contains("front cover")) animRoot = t.parent.gameObject;
        }

        if (anim != null)
        {
            animRoot = anim.gameObject;
            anim.enabled = false;
        }
        if (animRoot == null) animRoot = gameObject;

        if (punchClip == null || glove == null)
        {
            Debug.LogWarning("PunchTrap: thieu animation (keo punchat.anim vao o Punch Clip) hoac khong tim thay gang dam.", this);
            enabled = false;
            return;
        }

        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        foreach (Collider c in glove.GetComponentsInChildren<Collider>()) c.enabled = false;

        clipLength = punchClip.length;

        sampler = ClipSampler.For(animRoot);
        sampler.Sample(punchClip, 0f);
        Vector3 rest = transform.InverseTransformPoint(GloveCenter());
        sampler.Sample(punchClip, peakTime * clipLength);
        Vector3 peak = transform.InverseTransformPoint(GloveCenter());
        punchDirLocal = (peak - rest).sqrMagnitude > 1e-6f ? (peak - rest).normalized : Vector3.left;
        sampler.Sample(punchClip, 0f);

        if (box != null) boxRestLocal = box.localPosition;

        phaseTime = randomOffset ? Random.Range(0f, idleTime) : -startOffset;

        if (boing == null) boing = MakeBoing();
        if (smack == null) smack = MakeSmack();

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 1f;
        audioSrc.rolloffMode = AudioRolloffMode.Linear;
        audioSrc.minDistance = 3f;
        audioSrc.maxDistance = 30f;
        TrapAudio.Setup(audioSrc);

        ready = true;
    }

    Vector3 GloveCenter()
    {
        Renderer r = glove.GetComponentInChildren<Renderer>();
        return r != null ? r.bounds.center : glove.position;
    }

    void Update()
    {
        if (hitMode == HitMode.Kill) TrapDanger.MarkObject(transform, 0.25f, Vector3.zero);
        if (!ready) return;

        if (player == null)
        {
            pc = FindObjectOfType<PlayerController>();
            if (pc != null) player = pc.Body;
        }

        phaseTime += Time.deltaTime;

        switch (phase)
        {
            case Phase.Idle:
                Sample(0f);
                bool go = triggerOnApproach ? PlayerNear() : phaseTime >= idleTime;
                if (go && phaseTime >= 0f) Enter(Phase.Warn);
                break;

            case Phase.Warn:
                Sample(0f);
                Shake(Mathf.Clamp01(phaseTime / warnTime));
                if (phaseTime >= warnTime)
                {
                    Shake(0f);
                    Enter(Phase.Punch);
                }
                break;

            case Phase.Punch:
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, punchTime));
                Sample(peakTime * (1f - (1f - k) * (1f - k)));
                CheckHit();
                if (phaseTime >= punchTime) Enter(Phase.Hold);
                break;
            }

            case Phase.Hold:
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, holdTime));
                Sample(Mathf.Lerp(peakTime, holdEndTime, k));
                CheckHit();
                if (phaseTime >= holdTime) Enter(Phase.Retract);
                break;
            }

            case Phase.Retract:
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, retractTime));
                Sample(Mathf.Lerp(holdEndTime, 1f, k * k * (3f - 2f * k)));
                if (phaseTime >= retractTime) Enter(Phase.Idle);
                break;
            }
        }
    }

    void Enter(Phase p)
    {
        phase = p;
        phaseTime = 0f;
        if (p == Phase.Punch)
        {
            hitSet.Clear();
            if (audioSrc != null)
            {
                audioSrc.pitch = Random.Range(0.95f, 1.05f);
                TrapAudio.OneShot(audioSrc, punchClipSound != null ? punchClipSound : boing, volume);
            }
        }
    }

    void Sample(float normalized)
    {
        sampler.Sample(punchClip, Mathf.Clamp01(normalized) * clipLength);
    }

    void Shake(float amount)
    {
        if (box == null) return;
        Vector3 jitter = new Vector3(Mathf.Sin(Time.time * 73f), Mathf.Sin(Time.time * 61f), 0f) * 0.004f * amount;
        box.localPosition = boxRestLocal + jitter;
    }

    bool PlayerNear()
    {
        if (player == null || !player.enabled) return false;
        Vector3 front = transform.TransformPoint(transform.InverseTransformPoint(GloveCenter()));
        return Vector3.Distance(player.transform.position, front) < approachRange;
    }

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

    void CheckHitOne()
    {
        if (hitSet.Contains(pc) || player == null || !player.enabled) return;

        Renderer r = glove.GetComponentInChildren<Renderer>();
        if (r == null) return;
        Bounds gb = r.bounds;
        gb.Expand(hitPadding * 2f);
        if (!gb.Intersects(player.bounds)) return;

        hitSet.Add(pc);
        TrapAudio.PlayAt(hitClip != null ? hitClip : smack, player.transform.position, volume);

        if (hitMode == HitMode.Kill)
        {
            pc.Kill();
            return;
        }

        Vector3 dir = transform.TransformDirection(punchDirLocal);
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-4f) dir = player.transform.position - transform.position;
        dir.y = 0f;
        pc.Knockback(dir.normalized * knockbackForce, knockbackUp);
    }

    static AudioClip MakeBoing()
    {
        AudioClip clip = SoundBank.Load("punch_boing");
        return clip != null ? clip : TrapSounds.PunchBoing();
    }

    static AudioClip MakeSmack()
    {
        AudioClip clip = SoundBank.Load("punch_smack");
        return clip != null ? clip : TrapSounds.PunchSmack();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
        Vector3 dir = Application.isPlaying ? transform.TransformDirection(punchDirLocal) : -transform.right;
        Gizmos.DrawLine(transform.position, transform.position + dir * 3f);
        Gizmos.DrawWireSphere(transform.position + dir * 3f, 0.25f);
    }
}
