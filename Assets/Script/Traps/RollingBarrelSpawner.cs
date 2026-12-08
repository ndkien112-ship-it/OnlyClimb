using System.Collections.Generic;
using UnityEngine;

public class RollingBarrelSpawner : MonoBehaviour
{
    public enum HitMode { Knockback, Kill }

    [Header("Spawn")]
    public float interval = 3f;
    public float intervalRandom = 1f;
    public float laneOffset = 2f;
    public float firstDelay = 1f;
    public float activateRange = 90f;
    public int maxAlive = 6;

    [Header("Roll")]
    public float startSpeed = 4f;
    public float mass = 80f;
    public float lifeTime = 15f;
    public float maxDrop = 120f;

    [Header("Hit")]
    public HitMode hitMode = HitMode.Knockback;
    public float minForce = 9f;
    public float maxForce = 20f;
    public float knockUp = 2f;
    public float hitCooldown = 0.6f;

    [Header("Stop When Passed")]
    public float passMargin = 2f;

    [Header("Debug")]
    [SerializeField] string status = "";

    [Header("Sound")]
    public AudioClip rollClip;
    public AudioClip hitClip;
    [Range(0f, 1f)] public float volume = 0.8f;

    class Barrel
    {
        public Rigidbody rb;
        public Collider col;
        public AudioSource audio;
        public float life;
        public float still;
        public float dying;
    }

    static bool cloning;
    static AudioClip rumble, thump;

    readonly List<Barrel> barrels = new List<Barrel>();
    GameObject template;
    Vector3 axisLocal;
    float radius;
    float halfLength;
    Vector3 centerLocal;
    Vector3 rollDir;
    Vector3 groundNormal = Vector3.up;
    Vector3 axisWorld;
    float timer;
    float nextHit;
    bool passed;
    bool seenInFront;
    ITrapTarget pc;
    CharacterController player;
    PhysicMaterial rollMat;

    void Awake()
    {
        if (cloning)
        {
            Destroy(this);
            return;
        }

        MeasureShape();

        cloning = true;
        template = Instantiate(gameObject, transform.position, transform.rotation);
        cloning = false;
        template.name = name + "_Template";
        template.SetActive(false);

        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        axisWorld = transform.TransformDirection(axisLocal).normalized;
        FindRollDirection();

        rollMat = new PhysicMaterial("BarrelRoll");
        rollMat.dynamicFriction = 0.9f;
        rollMat.staticFriction = 0.9f;
        rollMat.bounciness = 0.1f;
        rollMat.frictionCombine = PhysicMaterialCombine.Maximum;

        if (rumble == null) rumble = MakeRumble();
        if (thump == null) thump = MakeThump();

        timer = -firstDelay;
    }

    void MeasureShape()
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
        Vector3 e = b.extents;
        float dx = Mathf.Abs(e.y - e.z);
        float dy = Mathf.Abs(e.x - e.z);
        float dz = Mathf.Abs(e.x - e.y);

        if (dy <= dx && dy <= dz) { axisLocal = Vector3.up; halfLength = e.y; radius = (e.x + e.z) * 0.5f; }
        else if (dx <= dz) { axisLocal = Vector3.right; halfLength = e.x; radius = (e.y + e.z) * 0.5f; }
        else { axisLocal = Vector3.forward; halfLength = e.z; radius = (e.x + e.y) * 0.5f; }
    }

    void FindRollDirection()
    {
        Vector3 origin = transform.TransformPoint(centerLocal);
        if (Physics.Raycast(origin + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 50f, ~0, QueryTriggerInteraction.Ignore))
            groundNormal = hit.normal;

        Vector3 down = Vector3.ProjectOnPlane(Vector3.down, groundNormal);
        Vector3 across = Vector3.ProjectOnPlane(down, axisWorld);
        if (across.sqrMagnitude < 1e-4f)
        {
            across = Vector3.Cross(axisWorld, Vector3.up);
            if (across.sqrMagnitude < 1e-4f) across = transform.forward;
        }
        rollDir = across.normalized;
    }

    void Update()
    {
        if (player == null)
        {
            pc = FindObjectOfType<PlayerController>();
            if (pc != null) player = pc.Body;
        }

        UpdateBarrels();

        if (player == null) { status = "Khong tim thay PlayerController"; return; }
        if (!player.enabled) { status = "Player dang chet"; return; }
        if (passed) { status = "Da vuot qua - ngung sinh thung"; return; }

        Vector3 to = player.transform.position - transform.position;
        Vector3 flatRoll = new Vector3(rollDir.x, 0f, rollDir.z).normalized;
        float side = Vector3.Dot(new Vector3(to.x, 0f, to.z), flatRoll);
        if (side > passMargin) seenInFront = true;
        if (seenInFront && side < -passMargin)
        {
            passed = true;
            status = "Da vuot qua - ngung sinh thung";
            return;
        }

        if (to.magnitude > activateRange)
        {
            status = "Cho nguoi choi lai gan (" + to.magnitude.ToString("0") + "m > " + activateRange.ToString("0") + "m)";
            return;
        }
        status = "Dang sinh thung (" + barrels.Count + " thung dang lan)";

        timer += Time.deltaTime;
        if (timer >= 0f && barrels.Count < maxAlive)
        {
            Spawn();
            timer = -(interval + Random.Range(-intervalRandom, intervalRandom));
        }
    }

    void Spawn()
    {
        Vector3 offset = axisWorld * Random.Range(-laneOffset, laneOffset);
        GameObject g = Instantiate(template, transform.position + offset, transform.rotation);
        g.name = name + "_Rolling";
        g.SetActive(true);

        foreach (Collider c in g.GetComponentsInChildren<Collider>()) Destroy(c);

        CapsuleCollider cap = g.AddComponent<CapsuleCollider>();
        cap.center = centerLocal;
        cap.direction = axisLocal == Vector3.right ? 0 : (axisLocal == Vector3.up ? 1 : 2);
        cap.radius = radius;
        cap.height = Mathf.Max(halfLength * 2f, radius * 2f);
        cap.sharedMaterial = rollMat;

        Rigidbody rb = g.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.angularDrag = 0.05f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.maxAngularVelocity = 60f;

        float worldRadius = radius * MaxPerpScale(g.transform);
        rb.velocity = rollDir * startSpeed;
        rb.angularVelocity = Vector3.Cross(groundNormal, rollDir * startSpeed) / Mathf.Max(0.05f, worldRadius);

        foreach (ITrapTarget tt in TrapTargets.Snapshot())
            if (tt.Body != null) Physics.IgnoreCollision(cap, tt.Body);

        AudioSource a = g.AddComponent<AudioSource>();
        a.clip = rollClip != null ? rollClip : rumble;
        a.loop = true;
        a.spatialBlend = 1f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = 3f;
        a.maxDistance = 35f;
        TrapAudio.Setup(a);
        a.dopplerLevel = 0.4f;
        a.volume = 0f;
        a.time = Random.Range(0f, a.clip.length * 0.9f);
        a.Play();

        barrels.Add(new Barrel { rb = rb, col = cap, audio = a });
    }

    float MaxPerpScale(Transform t)
    {
        Vector3 s = t.lossyScale;
        if (axisLocal == Vector3.right) return Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z));
        if (axisLocal == Vector3.up) return Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
        return Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));
    }

    void UpdateBarrels()
    {
        float dt = Time.deltaTime;
        for (int i = barrels.Count - 1; i >= 0; i--)
        {
            Barrel b = barrels[i];
            if (b.rb == null) { barrels.RemoveAt(i); continue; }

            b.life += dt;
            if (hitMode == HitMode.Kill) TrapDanger.MarkObject(b.rb.transform, 0.3f, b.rb.velocity * 0.5f);
            float speed = b.rb.velocity.magnitude;
            b.still = speed < 0.4f ? b.still + dt : 0f;

            if (b.audio != null)
            {
                b.audio.volume = (Mathf.Clamp01(speed / 10f) * volume) * TrapAudio.Volume;
                b.audio.pitch = Mathf.Lerp(0.7f, 1.3f, Mathf.Clamp01(speed / 15f));
            }

            bool expire = b.life > lifeTime || b.still > 1.5f || b.rb.position.y < transform.position.y - maxDrop;
            if (expire && b.dying <= 0f) b.dying = 0.0001f;

            if (b.dying > 0f)
            {
                b.dying += dt;
                float k = 1f - Mathf.Clamp01(b.dying / 0.5f);
                b.rb.transform.localScale = transform.lossyScale * Mathf.Max(0.01f, k);
                if (k <= 0f)
                {
                    Destroy(b.rb.gameObject);
                    barrels.RemoveAt(i);
                    continue;
                }
            }
            else
            {
                CheckHit(b);
            }
        }
    }

    void CheckHit(Barrel b)
    {
        ITrapTarget keepPc = pc;
        CharacterController keepBody = player;
        foreach (ITrapTarget t in TrapTargets.Snapshot())
        {
            if (!t.Active) continue;
            pc = t;
            player = t.Body;
            CheckHitOne(b);
        }
        pc = keepPc;
        player = keepBody;
    }

    void CheckHitOne(Barrel b)
    {
        if (player == null || !player.enabled || !TrapTargets.Ready(this, pc)) return;

        Transform bt = b.rb.transform;
        Vector3 ax = bt.TransformDirection(axisLocal).normalized;
        float len = halfLength * Mathf.Abs(Vector3.Dot(bt.lossyScale, axisLocal));
        float r = radius * MaxPerpScale(bt);
        Vector3 c = bt.TransformPoint(centerLocal);

        Transform t = player.transform;
        Vector3 ps = t.lossyScale;
        float pr = player.radius * Mathf.Max(Mathf.Abs(ps.x), Mathf.Abs(ps.z));
        float half = Mathf.Max(0f, player.height * Mathf.Abs(ps.y) * 0.5f - pr);
        Vector3 pc0 = t.TransformPoint(player.center);

        Vector3 onBarrel, onPlayer;
        float d = SegmentDistance(c - ax * len, c + ax * len, pc0 - t.up * half, pc0 + t.up * half, out onBarrel, out onPlayer);
        if (d > r + pr) return;

        TrapTargets.Cooldown(this, pc, hitCooldown);
        TrapAudio.PlayAt(hitClip != null ? hitClip : thump, onPlayer, volume);

        if (hitMode == HitMode.Kill)
        {
            pc.Kill();
            return;
        }

        Vector3 v = b.rb.velocity;
        Vector3 push = new Vector3(v.x, 0f, v.z);
        if (push.sqrMagnitude < 0.5f) push = onPlayer - onBarrel;
        push.y = 0f;
        if (push.sqrMagnitude < 1e-4f) push = new Vector3(rollDir.x, 0f, rollDir.z);

        float force = Mathf.Clamp(v.magnitude * 1.4f, minForce, maxForce);
        pc.Knockback(push.normalized * force, knockUp);
    }

    static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= 1e-6f && e <= 1e-6f) { s = 0f; t = 0f; }
        else if (a <= 1e-6f) { s = 0f; t = Mathf.Clamp01(f / e); }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-6f) { t = 0f; s = Mathf.Clamp01(-c / a); }
            else
            {
                float b = Vector3.Dot(d1, d2);
                float den = a * e - b * b;
                s = den != 0f ? Mathf.Clamp01((b * f - c * e) / den) : 0f;
                t = (b * s + f) / e;
                if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
            }
        }
        c1 = p1 + d1 * s;
        c2 = p2 + d2 * t;
        return (c1 - c2).magnitude;
    }

    static AudioClip MakeRumble()
    {
        AudioClip clip = SoundBank.Load("barrel_rumble");
        return clip != null ? clip : TrapSounds.BarrelRumble();
    }

    static AudioClip MakeThump()
    {
        AudioClip clip = SoundBank.Load("barrel_thump");
        return clip != null ? clip : TrapSounds.BarrelThump();
    }

    void OnDestroy()
    {
        foreach (Barrel b in barrels)
            if (b.rb != null) Destroy(b.rb.gameObject);
        if (template != null) Destroy(template);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
        Vector3 p = transform.position;
        Vector3 dir = Application.isPlaying ? rollDir : transform.forward;
        Gizmos.DrawLine(p, p + dir * 6f);
        Gizmos.DrawWireSphere(p + dir * 6f, 0.3f);
    }
}
