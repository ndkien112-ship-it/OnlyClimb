using UnityEngine;

public class SpikeBlockSpinner : MonoBehaviour
{
    public enum Axis { Up, Right, Forward, Tumble }
    public enum HitMode { Knockback, Kill }

    [Header("Spin")]
    public Axis axis = Axis.Up;
    public float speed = 180f;
    public bool reverse;
    public bool randomStartAngle = true;
    public float wobble = 0f;

    [Header("Pulse")]
    public bool pulse;
    public float pulseSpeedMultiplier = 3f;
    public float pulseEvery = 3f;
    public float pulseDuration = 0.8f;

    [Header("Hit")]
    public HitMode hitMode = HitMode.Knockback;
    public float pushForce = 10f;
    public float pushUp = 1.5f;
    public float stunTime = 0.4f;
    [Range(0.5f, 1.2f)] public float hitRadiusScale = 0.85f;
    public float hitCooldown = 0.6f;

    [Header("Sound")]
    public AudioClip hitClip;
    public bool humSound = true;
    [Range(0f, 1f)] public float volume = 0.8f;

    static AudioClip thunk, hum;

    Vector3 centerLocal;
    float radiusLocal;
    Vector3 tumbleAxis;
    float timer;
    AudioSource audioSrc;
    AudioSource humSrc;

    void Awake()
    {
        Bounds b = new Bounds();
        bool first = true;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = new Vector3(
                    (i & 1) == 0 ? mb.min.x : mb.max.x,
                    (i & 2) == 0 ? mb.min.y : mb.max.y,
                    (i & 4) == 0 ? mb.min.z : mb.max.z);
                Vector3 l = transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (first) { b = new Bounds(l, Vector3.zero); first = false; }
                else b.Encapsulate(l);
            }
        }
        if (first) b = new Bounds(Vector3.zero, Vector3.one);
        centerLocal = b.center;
        radiusLocal = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z));

        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;
        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;

        tumbleAxis = new Vector3(Random.Range(0.3f, 1f), Random.Range(0.6f, 1f), Random.Range(0.2f, 0.8f)).normalized;
        if (randomStartAngle) transform.RotateAround(Center(), AxisWorld(), Random.Range(0f, 360f));
        timer = Random.Range(0f, pulseEvery);

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 1f;
        audioSrc.minDistance = 3f;
        audioSrc.maxDistance = 35f;
        TrapAudio.Setup(audioSrc);
        audioSrc.rolloffMode = AudioRolloffMode.Linear;

        if (thunk == null) thunk = MakeThunk();
        if (humSound)
        {
            if (hum == null) hum = MakeHum();
            humSrc = gameObject.AddComponent<AudioSource>();
            humSrc.clip = hum;
            humSrc.loop = true;
            humSrc.spatialBlend = 1f;
            humSrc.minDistance = 2f;
            humSrc.maxDistance = 18f;
            TrapAudio.Setup(humSrc);
            humSrc.rolloffMode = AudioRolloffMode.Linear;
            humSrc.volume = (volume * 0.35f) * TrapAudio.Volume;
            humSrc.time = Random.Range(0f, hum.length);
            humSrc.Play();
        }
    }

    Vector3 Center()
    {
        return transform.TransformPoint(centerLocal);
    }

    Vector3 AxisWorld()
    {
        switch (axis)
        {
            case Axis.Right: return transform.right;
            case Axis.Forward: return transform.forward;
            case Axis.Tumble: return transform.TransformDirection(tumbleAxis);
            default: return transform.up;
        }
    }

    void Update()
    {
        if (hitMode == HitMode.Kill) TrapDanger.MarkObject(transform, 0.25f, Vector3.zero);
        float dt = Time.deltaTime;
        float mult = 1f;
        if (pulse)
        {
            timer += dt;
            float cycle = Mathf.Repeat(timer, Mathf.Max(0.1f, pulseEvery));
            if (cycle < pulseDuration) mult = Mathf.Lerp(1f, pulseSpeedMultiplier, Mathf.Sin(cycle / pulseDuration * Mathf.PI));
        }

        float step = speed * mult * dt * (reverse ? -1f : 1f);
        Vector3 c = Center();
        Vector3 ax = AxisWorld();
        if (axis == Axis.Tumble) ax = Quaternion.AngleAxis(Mathf.Sin(Time.time * 0.7f) * 25f, transform.up) * ax;
        if (wobble > 0f)
        {
            Vector3 side = Vector3.Cross(ax, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            ax = Quaternion.AngleAxis(Mathf.Sin(Time.time * 2.3f) * wobble, side.normalized) * ax;
        }
        transform.RotateAround(c, ax.normalized, step);

        if (humSrc != null) humSrc.pitch = Mathf.Lerp(0.8f, 1.4f, Mathf.InverseLerp(0f, 540f, Mathf.Abs(speed * mult)));

        CheckHits(c);
    }

    void CheckHits(Vector3 c)
    {
        Vector3 ls = transform.lossyScale;
        float r = radiusLocal * hitRadiusScale * (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f;

        foreach (ITrapTarget t in TrapTargets.Snapshot())
        {
            if (!t.Active || t.Body == null) continue;
            if (!TrapTargets.Ready(this, t)) continue;

            CharacterController body = t.Body;
            Transform bt = body.transform;
            float br = body.radius * Mathf.Max(Mathf.Abs(bt.lossyScale.x), Mathf.Abs(bt.lossyScale.z));
            float half = Mathf.Max(0f, body.height * Mathf.Abs(bt.lossyScale.y) * 0.5f - br);
            Vector3 bc = bt.TransformPoint(body.center);
            Vector3 a = bc + bt.up * half;
            Vector3 b = bc - bt.up * half;
            Vector3 ab = b - a;
            float k = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(c - a, ab) / ab.sqrMagnitude) : 0f;
            Vector3 p = a + ab * k;
            if ((p - c).sqrMagnitude > (r + br) * (r + br)) continue;

            TrapTargets.Cooldown(this, t, hitCooldown);
            if (hitClip != null || thunk != null)
            {
                audioSrc.pitch = Random.Range(0.9f, 1.1f);
                TrapAudio.OneShot(audioSrc, hitClip != null ? hitClip : thunk, volume);
            }

            if (hitMode == HitMode.Kill)
            {
                t.Kill();
                continue;
            }

            Vector3 away = p - c;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = -bt.forward;
            Vector3 tangent = Vector3.Cross(AxisWorld(), away.normalized) * (reverse ? -1f : 1f);
            tangent.y = 0f;
            Vector3 push = (away.normalized + tangent * 0.4f).normalized * pushForce;
            if (stunTime > 0f) t.Stun(stunTime);
            t.Knockback(push, pushUp);
        }
    }

    static AudioClip MakeThunk()
    {
        AudioClip clip = SoundBank.Load("spikeblock_hit");
        return clip != null ? clip : TrapSounds.SpikeblockHit();
    }

    static AudioClip MakeHum()
    {
        AudioClip clip = SoundBank.Load("spikeblock_hum");
        return clip != null ? clip : TrapSounds.SpikeblockHum();
    }

    void OnDrawGizmosSelected()
    {
        MeshFilter mf = GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        Bounds b = mf.sharedMesh.bounds;
        Vector3 c = mf.transform.TransformPoint(b.center);
        Vector3 ls = mf.transform.lossyScale;
        float r = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z)) * hitRadiusScale * (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f;
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(c, r);
    }
}
