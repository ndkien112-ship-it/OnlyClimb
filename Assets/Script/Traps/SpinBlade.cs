using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpinBlade : MonoBehaviour
{
    public enum HitMode { Kill, Knockback }

    [Header("Spin")]
    public float spinSpeed = 540f;
    public bool reverse = false;

    [Header("Hit")]
    public HitMode hitMode = HitMode.Kill;
    [Range(0.6f, 1.2f)] public float hitRadiusScale = 0.95f;
    public float heightMargin = 0.1f;
    public float knockbackForce = 14f;
    public float knockbackUp = 3f;

    [Header("Sound")]
    public AudioClip loopClip;
    public AudioClip hitClip;
    [Range(0f, 1f)] public float volume = 0.6f;

    static AudioClip whir, slice;

    Transform pivot;
    Vector3 axisLocal;
    float radius;
    float halfThick;
    float nextHit;
    bool busy;
    bool ready;
    ITrapTarget pc;
    CharacterController player;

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
        if (first) { enabled = false; return; }

        Vector3 e = b.extents;
        if (e.y <= e.x && e.y <= e.z) { axisLocal = Vector3.up; halfThick = e.y; radius = Mathf.Max(e.x, e.z); }
        else if (e.x <= e.z) { axisLocal = Vector3.right; halfThick = e.x; radius = Mathf.Max(e.y, e.z); }
        else { axisLocal = Vector3.forward; halfThick = e.z; radius = Mathf.Max(e.x, e.y); }

        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        pivot = new GameObject("SpinPivot").transform;
        pivot.SetParent(transform, false);
        pivot.localPosition = b.center;

        List<Transform> kids = new List<Transform>();
        foreach (Transform c in transform) if (c != pivot) kids.Add(c);
        foreach (Transform c in kids) c.SetParent(pivot, true);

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

        pivot.Rotate(axisLocal, Random.Range(0f, 360f), Space.Self);

        if (whir == null) whir = MakeWhir();
        if (slice == null) slice = MakeSlice();

        AudioSource a2 = gameObject.AddComponent<AudioSource>();
        a2.clip = loopClip != null ? loopClip : whir;
        a2.loop = true;
        a2.spatialBlend = 1f;
        a2.rolloffMode = AudioRolloffMode.Linear;
        a2.minDistance = 2f;
        a2.maxDistance = 20f;
        TrapAudio.Setup(a2);
        a2.volume = (volume) * TrapAudio.Volume;
        a2.time = Random.Range(0f, a2.clip.length * 0.9f);
        a2.Play();

        ready = true;
    }

    void Update()
    {
        if (hitMode == HitMode.Kill) TrapDanger.MarkObject(transform, 0.25f, Vector3.zero);
        if (!ready) return;

        pivot.Rotate(axisLocal, (reverse ? -1f : 1f) * spinSpeed * Time.deltaTime, Space.Self);

        foreach (ITrapTarget t in TrapTargets.Snapshot())
        {
            if (!t.Active || !TrapTargets.Ready(this, t)) continue;
            pc = t;
            player = t.Body;
            if (Touching()) Hit();
        }
    }

    bool Touching()
    {
        Vector3 s = transform.lossyScale;
        float rs = Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        Vector3 c = pivot.position;
        Vector3 ax = transform.TransformDirection(axisLocal).normalized;

        Transform t = player.transform;
        Vector3 ps = t.lossyScale;
        float pr = player.radius * Mathf.Max(Mathf.Abs(ps.x), Mathf.Abs(ps.z));
        float half = Mathf.Max(0f, player.height * Mathf.Abs(ps.y) * 0.5f - pr);
        Vector3 pcen = t.TransformPoint(player.center);
        Vector3 a = pcen - t.up * half;
        Vector3 ab = t.up * half * 2f;

        float k = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(c - a, ab) / ab.sqrMagnitude) : 0f;
        Vector3 off = a + ab * k - c;
        float axial = Mathf.Abs(Vector3.Dot(off, ax));
        float planar = (off - ax * Vector3.Dot(off, ax)).magnitude;

        return axial <= halfThick * rs + pr + heightMargin && planar <= radius * rs * hitRadiusScale + pr * 0.5f;
    }

    void Hit()
    {
        TrapTargets.Cooldown(this, pc, 0.8f);
        TrapAudio.PlayAt(hitClip != null ? hitClip : slice, player.transform.position, Mathf.Clamp01(volume + 0.3f));

        if (hitMode == HitMode.Knockback)
        {
            Vector3 away = player.transform.position - pivot.position;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = transform.forward;
            pc.Knockback(away.normalized * knockbackForce, knockbackUp);
            return;
        }

        pc.Kill();
    }

    IEnumerator KillFallback()
    {
        yield return new WaitForSeconds(0.8f);
        if (player != null && player.enabled)
        {
            GameObject k = new GameObject("Blade_Kill");
            k.tag = "Lava";
            k.transform.position = player.transform.position + Vector3.up;
            BoxCollider bc = k.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = Vector3.one * 3f;
            Destroy(k, 2f);
        }
        busy = false;
    }

    static AudioClip MakeWhir()
    {
        AudioClip clip = SoundBank.Load("spinblade_whir");
        return clip != null ? clip : TrapSounds.SpinbladeWhir();
    }

    static AudioClip MakeSlice()
    {
        AudioClip clip = SoundBank.Load("spinblade_slice");
        return clip != null ? clip : TrapSounds.SpinbladeSlice();
    }
}
