using System.Collections.Generic;
using UnityEngine;

public class SpikeRoller : MonoBehaviour
{
    public enum Axis { Auto, X, Y, Z }
    public enum HitMode { Knockback, Kill }

    [Header("Spin")]
    public Axis axis = Axis.Auto;
    public float spinSpeed = 180f;
    public bool reverse = false;
    public bool randomPhase = true;

    [Header("Hit")]
    public HitMode hitMode = HitMode.Knockback;
    public float knockbackForce = 11f;
    public float knockbackUp = 1.5f;
    public float hitCooldown = 0.7f;
    [Range(0.5f, 1.2f)] public float hitRadiusScale = 0.9f;

    [Header("Sound")]
    public AudioClip hitClip;
    [Range(0f, 1f)] public float volume = 0.85f;

    static AudioClip clang;

    Transform pivot;
    Vector3 axisLocal;
    float halfLength;
    float radius;
    float angle;
    float nextHit;
    bool ready;

    ITrapTarget pc;
    CharacterController player;

    void Awake()
    {
        MeshFilter[] filters = GetComponentsInChildren<MeshFilter>();
        if (filters.Length == 0) { enabled = false; return; }

        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;

        Bounds b = new Bounds();
        bool first = true;
        foreach (MeshFilter mf in filters)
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
        if (first) { enabled = false; return; }

        Vector3 e = b.extents;
        Axis use = axis;
        if (use == Axis.Auto) use = e.x >= e.y && e.x >= e.z ? Axis.X : (e.z >= e.y ? Axis.Z : Axis.Y);

        if (use == Axis.X) { axisLocal = Vector3.right; halfLength = e.x; radius = new Vector2(e.y, e.z).magnitude; }
        else if (use == Axis.Y) { axisLocal = Vector3.up; halfLength = e.y; radius = new Vector2(e.x, e.z).magnitude; }
        else { axisLocal = Vector3.forward; halfLength = e.z; radius = new Vector2(e.x, e.y).magnitude; }

        pivot = new GameObject("SpinPivot").transform;
        pivot.SetParent(transform, false);
        pivot.localPosition = b.center;

        List<Transform> children = new List<Transform>();
        foreach (Transform c in transform) if (c != pivot) children.Add(c);
        foreach (Transform c in children) c.SetParent(pivot, true);

        MeshFilter rootMf = GetComponent<MeshFilter>();
        MeshRenderer rootMr = GetComponent<MeshRenderer>();
        if (rootMf != null && rootMr != null && rootMr.enabled)
        {
            GameObject v = new GameObject("Visual");
            v.layer = gameObject.layer;
            v.transform.SetParent(pivot, false);
            v.transform.localPosition = -b.center;
            v.AddComponent<MeshFilter>().sharedMesh = rootMf.sharedMesh;
            MeshRenderer r = v.AddComponent<MeshRenderer>();
            r.sharedMaterials = rootMr.sharedMaterials;
            r.shadowCastingMode = rootMr.shadowCastingMode;
            r.receiveShadows = rootMr.receiveShadows;
            rootMr.enabled = false;
        }

        foreach (Collider c in pivot.GetComponentsInChildren<Collider>()) c.enabled = false;

        angle = randomPhase ? Random.Range(0f, 360f) : 0f;
        if (clang == null) clang = MakeClang();
        ready = true;
    }

    void Update()
    {
        if (hitMode == HitMode.Kill) TrapDanger.MarkObject(transform, 0.25f, Vector3.zero);
        if (!ready) return;

        angle = Mathf.Repeat(angle + (reverse ? -1f : 1f) * spinSpeed * Time.deltaTime, 360f);
        pivot.localRotation = Quaternion.AngleAxis(angle, axisLocal);

        CheckHit();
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
        if (!TrapTargets.Ready(this, pc)) return;
        if (player == null || !player.enabled) return;

        Vector3 s = transform.lossyScale;
        Vector3 axisWorld = transform.TransformDirection(axisLocal);
        float lenScale = Mathf.Abs(Vector3.Dot(s, axisLocal));
        float radScale = Mathf.Max(Mathf.Abs(s.x * (1f - Mathf.Abs(axisLocal.x))), Mathf.Abs(s.y * (1f - Mathf.Abs(axisLocal.y))), Mathf.Abs(s.z * (1f - Mathf.Abs(axisLocal.z))));

        Vector3 center = pivot.position;
        Vector3 a1 = center - axisWorld * halfLength * lenScale;
        Vector3 a2 = center + axisWorld * halfLength * lenScale;

        Transform t = player.transform;
        Vector3 ps = t.lossyScale;
        float pr = player.radius * Mathf.Max(Mathf.Abs(ps.x), Mathf.Abs(ps.z));
        float half = Mathf.Max(0f, player.height * Mathf.Abs(ps.y) * 0.5f - pr);
        Vector3 pcen = t.TransformPoint(player.center);
        Vector3 p1 = pcen + t.up * half;
        Vector3 p2 = pcen - t.up * half;

        Vector3 onAxis, onPlayer;
        float dist = ClosestPoints(a1, a2, p1, p2, out onAxis, out onPlayer);
        if (dist > radius * radScale * hitRadiusScale + pr) return;

        TrapTargets.Cooldown(this, pc, hitCooldown);
        TrapAudio.PlayAt(hitClip != null ? hitClip : clang, onPlayer, volume);

        if (hitMode == HitMode.Kill)
        {
            pc.Kill();
            return;
        }

        Vector3 away = onPlayer - onAxis;
        away.y = 0f;
        if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
        pc.Knockback(away.normalized * knockbackForce, knockbackUp);
    }

    static float ClosestPoints(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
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

    static AudioClip MakeClang()
    {
        AudioClip clip = SoundBank.Load("roller_clang");
        return clip != null ? clip : TrapSounds.RollerClang();
    }

    void OnDrawGizmosSelected()
    {
        MeshFilter mf = GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        Gizmos.matrix = mf.transform.localToWorldMatrix;
        Gizmos.DrawWireCube(mf.sharedMesh.bounds.center, mf.sharedMesh.bounds.size);
    }
}
