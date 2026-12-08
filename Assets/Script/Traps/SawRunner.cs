using System.Collections.Generic;
using UnityEngine;

public class SawRunner : MonoBehaviour
{
    public enum RunMode { Spawn, PingPong }
    public enum HitMode { Knockback, Kill }

    [Header("Mode")]
    public RunMode mode = RunMode.Spawn;
    public bool reverse = false;

    [Header("Travel")]
    public float travelDistance = 14f;
    public float speed = 6f;
    public float interval = 2.5f;
    public float intervalRandom = 0.8f;
    public float activateRange = 90f;
    public bool followGround = true;

    [Header("Hit")]
    public HitMode hitMode = HitMode.Knockback;
    public float knockbackForce = 14f;
    public float knockbackUp = 2.5f;
    public float hitCooldown = 0.6f;

    [Header("Sound")]
    public AudioClip loopClip;
    public AudioClip hitClip;
    [Range(0f, 1f)] public float volume = 0.7f;

    [Header("Debug")]
    [SerializeField] string status = "";

    class Saw
    {
        public Transform t;
        public Transform spin;
        public float travelled;
        public float dir = 1f;
        public float dying;
        public float vy;
        public float fallen;
        public AudioSource audio;
    }

    static bool cloning;
    static AudioClip buzz, clang;

    readonly List<Saw> saws = new List<Saw>();
    GameObject template;
    Vector3 axisLocal;
    Vector3 centerLocal;
    float radius;
    float halfThick;
    Vector3 travelDir;
    float groundOffset;
    float timer;
    float nextHit;
    ITrapTarget pc;
    CharacterController player;

    void Awake()
    {
        if (cloning)
        {
            Destroy(this);
            return;
        }

        Measure(transform, out axisLocal, out centerLocal, out radius, out halfThick);
        travelDir = ComputeTravelDir();

        if (Physics.Raycast(transform.TransformPoint(centerLocal), Vector3.down, out RaycastHit hit, radius * 3f + 5f, ~0, QueryTriggerInteraction.Ignore))
            groundOffset = transform.position.y - hit.point.y;
        else
            followGround = false;

        cloning = true;
        template = Instantiate(gameObject, transform.position, transform.rotation);
        cloning = false;
        template.name = name + "_Template";
        foreach (Collider c in template.GetComponentsInChildren<Collider>()) Destroy(c);
        template.SetActive(false);

        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        if (buzz == null) buzz = MakeBuzz();
        if (clang == null) clang = MakeClang();

        if (mode == RunMode.PingPong) SpawnSaw();
    }

    static void Measure(Transform root, out Vector3 axis, out Vector3 center, out float r, out float half)
    {
        Bounds b = new Bounds();
        bool first = true;
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = new Vector3(
                    (i & 1) == 0 ? mb.min.x : mb.max.x,
                    (i & 2) == 0 ? mb.min.y : mb.max.y,
                    (i & 4) == 0 ? mb.min.z : mb.max.z);
                Vector3 l = root.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (first) { b = new Bounds(l, Vector3.zero); first = false; }
                else b.Encapsulate(l);
            }
        }
        if (first) b = new Bounds(Vector3.zero, Vector3.one);

        center = b.center;
        Vector3 e = b.extents;
        if (e.x <= e.y && e.x <= e.z) { axis = Vector3.right; half = e.x; r = Mathf.Max(e.y, e.z); }
        else if (e.y <= e.z) { axis = Vector3.up; half = e.y; r = Mathf.Max(e.x, e.z); }
        else { axis = Vector3.forward; half = e.z; r = Mathf.Max(e.x, e.y); }
    }

    Vector3 ComputeTravelDir()
    {
        Vector3 ax = transform.TransformDirection(axisLocal);
        Vector3 d = Vector3.Cross(ax, Vector3.up);
        d.y = 0f;
        if (d.sqrMagnitude < 1e-4f) d = transform.forward;
        d.Normalize();
        return reverse ? -d : d;
    }

    void Update()
    {
        if (player == null)
        {
            pc = FindObjectOfType<PlayerController>();
            if (pc != null) player = pc.Body;
        }

        UpdateSaws();

        if (mode == RunMode.PingPong) { status = "Ping-pong"; return; }
        if (player == null) { status = "Khong tim thay PlayerController"; return; }

        float dist = Vector3.Distance(player.transform.position, transform.position);
        if (dist > activateRange)
        {
            status = "Cho nguoi choi lai gan (" + dist.ToString("0") + "m > " + activateRange.ToString("0") + "m)";
            return;
        }
        status = "Dang chay (" + saws.Count + " cua)";

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            SpawnSaw();
            timer = interval + Random.Range(-intervalRandom, intervalRandom);
        }
    }

    void SpawnSaw()
    {
        GameObject g = Instantiate(template, transform.position, transform.rotation);
        g.name = name + "_Running";

        GameObject pivotGo = new GameObject("SpinPivot");
        Transform pivot = pivotGo.transform;
        pivot.SetParent(g.transform, false);
        pivot.localPosition = centerLocal;

        List<Transform> kids = new List<Transform>();
        foreach (Transform c in g.transform) if (c != pivot) kids.Add(c);
        foreach (Transform c in kids) c.SetParent(pivot, true);

        MeshFilter rootMf = g.GetComponent<MeshFilter>();
        MeshRenderer rootMr = g.GetComponent<MeshRenderer>();
        if (rootMf != null && rootMr != null)
        {
            GameObject v = new GameObject("Visual");
            v.layer = g.layer;
            v.transform.SetParent(pivot, false);
            v.transform.localPosition = -centerLocal;
            v.AddComponent<MeshFilter>().sharedMesh = rootMf.sharedMesh;
            MeshRenderer mr = v.AddComponent<MeshRenderer>();
            mr.sharedMaterials = rootMr.sharedMaterials;
            mr.shadowCastingMode = rootMr.shadowCastingMode;
            rootMr.enabled = false;
        }

        g.SetActive(true);

        AudioSource a = g.AddComponent<AudioSource>();
        a.clip = loopClip != null ? loopClip : buzz;
        a.loop = true;
        a.spatialBlend = 1f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = 2f;
        a.maxDistance = 25f;
        TrapAudio.Setup(a);
        a.volume = (volume) * TrapAudio.Volume;
        a.time = Random.Range(0f, a.clip.length * 0.9f);
        a.Play();

        saws.Add(new Saw { t = g.transform, spin = pivot, audio = a });
    }

    void UpdateSaws()
    {
        float dt = Time.deltaTime;
        for (int i = saws.Count - 1; i >= 0; i--)
        {
            Saw s = saws[i];
            if (s.t == null) { saws.RemoveAt(i); continue; }

            if (s.dying > 0f)
            {
                s.dying += dt;
                float k = 1f - Mathf.Clamp01(s.dying / 0.35f);
                s.t.localScale = transform.lossyScale * Mathf.Max(0.01f, k);
                if (k <= 0f) { Destroy(s.t.gameObject); saws.RemoveAt(i); }
                continue;
            }

            float step = speed * dt;
            s.travelled += step;
            Vector3 p = s.t.position + travelDir * step * s.dir;

            if (followGround)
            {
                Vector3 probe = new Vector3(p.x, p.y + radius * 2f + 1f, p.z);
                int count = Physics.RaycastNonAlloc(probe, Vector3.down, rayHits, radius * 6f + 4f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                float groundY = float.MinValue;
                for (int h = 0; h < count; h++)
                {
                    if (rayHits[h].collider.transform.IsChildOf(s.t)) continue;
                    if (rayHits[h].collider.GetComponentInParent<ITrapTarget>() != null) continue;
                    if (rayHits[h].distance < best) { best = rayHits[h].distance; groundY = rayHits[h].point.y; }
                }
                float want = groundY + groundOffset;
                if (groundY > float.MinValue && p.y - want < 0.6f && s.fallen <= 0f)
                {
                    s.vy = 0f;
                    p.y = Mathf.Lerp(p.y, want, 1f - Mathf.Exp(-dt * 12f));
                }
                else
                {
                    s.vy -= 20f * dt;
                    p.y += s.vy * dt;
                    if (groundY > float.MinValue && p.y < want)
                    {
                        p.y = want;
                        s.vy = 0f;
                        s.fallen = 0f;
                    }
                    else
                    {
                        s.fallen += dt;
                        s.spin.Rotate(travelDir, 220f * dt * s.dir, Space.World);
                    }
                }
                if (s.fallen > 2.5f) s.dying = 0.0001f;
            }
            s.t.position = p;
            if (hitMode == HitMode.Kill) TrapDanger.MarkObject(s.t, 0.25f, travelDir * speed * s.dir * 0.5f);

            float worldR = radius * Mathf.Max(Mathf.Abs(s.t.lossyScale.x), Mathf.Abs(s.t.lossyScale.y), Mathf.Abs(s.t.lossyScale.z));
            float deg = step / Mathf.Max(0.05f, worldR) * Mathf.Rad2Deg;
            Vector3 ax = s.t.TransformDirection(axisLocal);
            float sign = Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, travelDir * s.dir), ax));
            s.spin.Rotate(axisLocal, deg * sign, Space.Self);

            CheckHit(s);

            if (s.travelled >= travelDistance)
            {
                if (mode == RunMode.PingPong)
                {
                    s.travelled = 0f;
                    s.dir = -s.dir;
                }
                else s.dying = 0.0001f;
            }
        }
    }

    readonly RaycastHit[] rayHits = new RaycastHit[12];

    void CheckHit(Saw s)
    {
        ITrapTarget keepPc = pc;
        CharacterController keepBody = player;
        foreach (ITrapTarget t in TrapTargets.Snapshot())
        {
            if (!t.Active) continue;
            pc = t;
            player = t.Body;
            CheckHitOne(s);
        }
        pc = keepPc;
        player = keepBody;
    }

    void CheckHitOne(Saw s)
    {
        if (player == null || !player.enabled || !TrapTargets.Ready(this, pc)) return;

        Vector3 scale = s.t.lossyScale;
        float sc = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        Vector3 c = s.t.TransformPoint(centerLocal);
        Vector3 ax = s.t.TransformDirection(axisLocal).normalized;

        Transform t = player.transform;
        Vector3 ps = t.lossyScale;
        float pr = player.radius * Mathf.Max(Mathf.Abs(ps.x), Mathf.Abs(ps.z));
        float half = Mathf.Max(0f, player.height * Mathf.Abs(ps.y) * 0.5f - pr);
        Vector3 pcen = t.TransformPoint(player.center);
        Vector3 a = pcen - t.up * half;
        Vector3 b = pcen + t.up * half;

        Vector3 ab = b - a;
        float k = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(c - a, ab) / ab.sqrMagnitude) : 0f;
        Vector3 closest = a + ab * k;
        Vector3 off = closest - c;
        float axial = Mathf.Abs(Vector3.Dot(off, ax));
        float planar = (off - ax * Vector3.Dot(off, ax)).magnitude;

        if (axial > halfThick * sc + pr || planar > radius * sc + pr * 0.6f) return;

        TrapTargets.Cooldown(this, pc, hitCooldown);
        TrapAudio.PlayAt(hitClip != null ? hitClip : clang, closest, volume);

        if (hitMode == HitMode.Kill)
        {
            pc.Kill();
            return;
        }

        Vector3 push = travelDir * s.dir;
        pc.Knockback(push * knockbackForce, knockbackUp);
    }

    static AudioClip MakeBuzz()
    {
        AudioClip clip = SoundBank.Load("saw_buzz");
        return clip != null ? clip : TrapSounds.SawBuzz();
    }

    static AudioClip MakeClang()
    {
        AudioClip clip = SoundBank.Load("saw_clang");
        return clip != null ? clip : TrapSounds.SawClang();
    }

    void OnDestroy()
    {
        foreach (Saw s in saws)
            if (s.t != null) Destroy(s.t.gameObject);
        if (template != null) Destroy(template);
    }

    void OnDrawGizmosSelected()
    {
        Vector3 ax, ctr;
        float r, h;
        Measure(transform, out ax, out ctr, out r, out h);
        Vector3 w = transform.TransformDirection(ax);
        Vector3 d = Vector3.Cross(w, Vector3.up);
        d.y = 0f;
        if (d.sqrMagnitude < 1e-4f) d = transform.forward;
        d.Normalize();
        if (reverse) d = -d;

        Vector3 start = transform.position;
        Vector3 end = start + d * travelDistance;
        Gizmos.color = new Color(1f, 0.3f, 0.1f, 0.9f);
        Gizmos.DrawLine(start, end);
        Gizmos.DrawWireSphere(end, 0.4f);
    }
}
