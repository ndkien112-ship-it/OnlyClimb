using System.Collections.Generic;
using UnityEngine;

public class BladeSpinner : MonoBehaviour
{
    public enum HitMode { Knockback, Kill }

    [Header("Spin")]
    public float spinSpeed = 220f;
    public bool clockwise = true;

    [Header("Hit")]
    public HitMode hitMode = HitMode.Knockback;
    public float knockbackForce = 13f;
    public float knockbackUp = 1.6f;
    public float hitCooldown = 0.6f;

    [Header("Sound")]
    public AudioClip whirClip;
    public AudioClip hitClip;
    [Range(0f, 1f)] public float whirVolume = 0.35f;
    [Range(0f, 1f)] public float hitVolume = 0.9f;

    static AudioClip whir, clang;

    Transform meshRoot;
    Transform pivot;
    Transform blades;
    Vector3 centerLocal;
    float hubRadius, outerRadius, bladeMinY, bladeMaxY;
    readonly bool[] mask = new bool[360];

    CharacterController player;
    PlayerController pc;
    float nextHit;
    float angle;
    AudioSource loopSrc;
    AudioSource hitSrc;
    bool ready;

    void Awake()
    {
        MeshFilter mf = GetComponentInChildren<MeshFilter>();
        MeshRenderer mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
        if (mf == null || mr == null || mf.sharedMesh == null) { enabled = false; return; }

        Mesh src = mf.sharedMesh;
        if (!src.isReadable)
        {
            Debug.LogWarning("BladeSpinner: bat Read/Write cho model " + src.name + " trong Import Settings.", this);
            enabled = false;
            return;
        }

        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;
        foreach (Rigidbody rb in GetComponentsInParent<Rigidbody>()) rb.isKinematic = true;
        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        meshRoot = mf.transform;
        Split(src, mr);
        BuildAudio();
        ready = true;
    }

    void Split(Mesh src, MeshRenderer mr)
    {
        Vector3[] v = src.vertices;
        Material[] mats = mr.sharedMaterials;
        int subCount = src.subMeshCount;

        List<int> hubTris = new List<int>();
        List<int> bladeTris = new List<int>();
        int hubSub = -1;
        int bladeSub = 0;

        if (subCount >= 2)
        {
            float[] maxR = new float[subCount];
            for (int s = 0; s < subCount; s++)
            {
                foreach (int i in src.GetTriangles(s)) maxR[s] = Mathf.Max(maxR[s], Flat(v[i]).magnitude);
            }

            int lo = 0, hi = 0;
            for (int s = 1; s < subCount; s++)
            {
                if (maxR[s] < maxR[lo]) lo = s;
                if (maxR[s] > maxR[hi]) hi = s;
            }

            if (maxR[lo] < maxR[hi] * 0.85f)
            {
                hubSub = lo;
                bladeSub = hi;
                for (int s = 0; s < subCount; s++)
                {
                    if (s == hubSub) hubTris.AddRange(src.GetTriangles(s));
                    else bladeTris.AddRange(src.GetTriangles(s));
                }
            }
        }

        if (hubSub < 0)
        {
            int[] all = src.triangles;
            float maxR = 0f;
            foreach (Vector3 p in v) maxR = Mathf.Max(maxR, Flat(p).magnitude);
            float cut = maxR * 0.62f;
            for (int t = 0; t < all.Length; t += 3)
            {
                Vector3 c = (v[all[t]] + v[all[t + 1]] + v[all[t + 2]]) / 3f;
                List<int> dst = Flat(c).magnitude < cut ? hubTris : bladeTris;
                dst.Add(all[t]);
                dst.Add(all[t + 1]);
                dst.Add(all[t + 2]);
            }
        }

        Vector3 sum = Vector3.zero;
        foreach (int i in hubTris) sum += v[i];
        centerLocal = hubTris.Count > 0 ? sum / hubTris.Count : Vector3.zero;
        centerLocal.y = 0f;

        hubRadius = 0f;
        foreach (int i in hubTris) hubRadius = Mathf.Max(hubRadius, Flat(v[i] - centerLocal).magnitude);

        outerRadius = 0f;
        bladeMinY = float.MaxValue;
        bladeMaxY = float.MinValue;
        foreach (int i in bladeTris)
        {
            outerRadius = Mathf.Max(outerRadius, Flat(v[i] - centerLocal).magnitude);
            bladeMinY = Mathf.Min(bladeMinY, v[i].y);
            bladeMaxY = Mathf.Max(bladeMaxY, v[i].y);
        }

        BuildMask(v, bladeTris);

        Material hubMat = mats.Length > 0 ? mats[Mathf.Clamp(hubSub < 0 ? 0 : hubSub, 0, mats.Length - 1)] : null;
        Material bladeMat = mats.Length > 0 ? mats[Mathf.Clamp(bladeSub, 0, mats.Length - 1)] : null;

        Mesh hubMesh = CopyMesh(src, hubTris, src.name + "_Hub");
        Mesh bladeMesh = CopyMesh(src, bladeTris, src.name + "_Blades");

        GameObject hub = MakePart("Hub", meshRoot, hubMesh, hubMat, mr);
        hub.AddComponent<MeshCollider>().sharedMesh = hubMesh;

        pivot = new GameObject("BladePivot").transform;
        pivot.SetParent(meshRoot, false);
        pivot.localPosition = centerLocal;

        GameObject b = MakePart("Blades", pivot, bladeMesh, bladeMat, mr);
        b.transform.localPosition = -centerLocal;
        blades = b.transform;

        mr.enabled = false;
    }

    void BuildMask(Vector3[] v, List<int> tris)
    {
        float inner = hubRadius * 0.95f;
        for (int t = 0; t < tris.Count; t += 3)
        {
            Vector3 a = Flat(v[tris[t]] - centerLocal);
            Vector3 b = Flat(v[tris[t + 1]] - centerLocal);
            Vector3 c = Flat(v[tris[t + 2]] - centerLocal);
            if (Mathf.Max(a.magnitude, b.magnitude, c.magnitude) < inner) continue;

            float a0 = Ang(a);
            float d1 = Mathf.DeltaAngle(a0, Ang(b));
            float d2 = Mathf.DeltaAngle(a0, Ang(c));
            int from = Mathf.FloorToInt(a0 + Mathf.Min(0f, d1, d2));
            int to = Mathf.CeilToInt(a0 + Mathf.Max(0f, d1, d2));
            for (int i = from; i <= to; i++) mask[((i % 360) + 360) % 360] = true;
        }
    }

    static Mesh CopyMesh(Mesh src, List<int> tris, string name)
    {
        Mesh m = new Mesh();
        m.name = name;
        m.indexFormat = src.indexFormat;
        m.vertices = src.vertices;
        m.normals = src.normals;
        if (src.tangents.Length > 0) m.tangents = src.tangents;
        if (src.uv.Length > 0) m.uv = src.uv;
        if (src.uv2.Length > 0) m.uv2 = src.uv2;
        if (src.colors.Length > 0) m.colors = src.colors;
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    static GameObject MakePart(string name, Transform parent, Mesh mesh, Material mat, MeshRenderer like)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.layer = like.gameObject.layer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = like.shadowCastingMode;
        r.receiveShadows = like.receiveShadows;
        return go;
    }

    static Vector3 Flat(Vector3 p)
    {
        return new Vector3(p.x, 0f, p.z);
    }

    static float Ang(Vector3 p)
    {
        return Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg;
    }

    void Update()
    {
        if (!ready) return;

        float dir = clockwise ? 1f : -1f;
        angle = Mathf.Repeat(angle + dir * spinSpeed * Time.deltaTime, 360f);
        pivot.localRotation = Quaternion.AngleAxis(angle, Vector3.up);

        if (loopSrc != null) loopSrc.pitch = Mathf.Clamp(spinSpeed / 220f, 0.5f, 2f);

        CheckHit(dir);
    }

    void CheckHit(float dir)
    {
        if (Time.time < nextHit) return;

        if (player == null)
        {
            pc = FindObjectOfType<PlayerController>();
            if (pc == null) return;
            player = pc.GetComponent<CharacterController>();
            if (player == null) return;
        }
        if (!player.enabled) return;

        Vector3 axis = meshRoot.up;
        Vector3 center = meshRoot.TransformPoint(centerLocal);
        Vector3 s = meshRoot.lossyScale;
        float sxz = Mathf.Abs(s.x);
        float sy = Mathf.Abs(s.y);

        Vector3 ps = player.transform.lossyScale;
        float pr = player.radius * Mathf.Max(Mathf.Abs(ps.x), Mathf.Abs(ps.z));
        float ph = Mathf.Max(player.height * Mathf.Abs(ps.y) * 0.5f, pr);

        Vector3 d = player.transform.TransformPoint(player.center) - center;
        float along = Vector3.Dot(d, axis);
        if (along + ph < bladeMinY * sy || along - ph > bladeMaxY * sy) return;

        Vector3 rad = d - axis * along;
        float r = rad.magnitude;
        if (r - pr > outerRadius * sxz || r + pr < hubRadius * sxz) return;

        Vector3 lr = blades.InverseTransformDirection(rad);
        float a = Ang(lr);
        float half = Mathf.Asin(Mathf.Clamp01(pr / Mathf.Max(r, 0.01f))) * Mathf.Rad2Deg + 2f;
        int from = Mathf.FloorToInt(a - half);
        int to = Mathf.CeilToInt(a + half);
        bool hit = false;
        for (int i = from; i <= to && !hit; i++) hit = mask[((i % 360) + 360) % 360];
        if (!hit) return;

        nextHit = Time.time + hitCooldown;

        Vector3 outDir = r > 0.001f ? rad / r : meshRoot.forward;
        Vector3 tangent = Vector3.Cross(axis, outDir) * dir;
        Vector3 push = (outDir * 0.8f + tangent * 0.6f).normalized * knockbackForce;

        if (hitSrc != null)
        {
            hitSrc.transform.position = player.transform.position;
            hitSrc.pitch = Random.Range(0.92f, 1.08f);
            TrapAudio.OneShot(hitSrc, hitClip != null ? hitClip : clang, hitVolume);
        }

        if (hitMode == HitMode.Kill) Kill();
        else pc.Knockback(push, knockbackUp);
    }

    void Kill()
    {
        GameObject k = new GameObject("Blade_Kill");
        k.tag = "Lava";
        k.transform.position = player.transform.position + Vector3.up;
        BoxCollider b = k.AddComponent<BoxCollider>();
        b.isTrigger = true;
        b.size = Vector3.one * 3f;
        Destroy(k, 2f);
    }

    void BuildAudio()
    {
        if (whir == null) whir = MakeWhir();
        if (clang == null) clang = MakeClang();

        loopSrc = gameObject.AddComponent<AudioSource>();
        loopSrc.clip = whirClip != null ? whirClip : whir;
        loopSrc.loop = true;
        loopSrc.volume = (whirVolume) * TrapAudio.Volume;
        loopSrc.spatialBlend = 1f;
        loopSrc.rolloffMode = AudioRolloffMode.Linear;
        loopSrc.minDistance = 2f;
        loopSrc.maxDistance = 22f;
        TrapAudio.Setup(loopSrc);
        loopSrc.dopplerLevel = 0f;
        loopSrc.Play();

        GameObject h = new GameObject("BladeHitAudio");
        h.transform.SetParent(transform, false);
        hitSrc = h.AddComponent<AudioSource>();
        hitSrc.playOnAwake = false;
        hitSrc.spatialBlend = 0.5f;
        hitSrc.minDistance = 4f;
        hitSrc.maxDistance = 40f;
        TrapAudio.Setup(hitSrc);
    }

    static AudioClip MakeWhir()
    {
        AudioClip clip = SoundBank.Load("blade_whir");
        return clip != null ? clip : TrapSounds.BladeWhir();
    }

    static AudioClip MakeClang()
    {
        AudioClip clip = SoundBank.Load("blade_clang");
        return clip != null ? clip : TrapSounds.BladeClang();
    }

    void OnDrawGizmosSelected()
    {
        MeshFilter mf = GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;

        Bounds b = mf.sharedMesh.bounds;
        float outer = Mathf.Max(b.extents.x, b.extents.z);
        float inner = ready ? hubRadius : outer * 0.62f;
        if (ready) outer = outerRadius;

        DrawRing(mf.transform, centerLocal, inner, new Color(0.2f, 1f, 0.3f));
        DrawRing(mf.transform, centerLocal, outer, new Color(1f, 0.25f, 0.2f));
    }

    static void DrawRing(Transform t, Vector3 c, float r, Color col)
    {
        Gizmos.color = col;
        Vector3 prev = t.TransformPoint(c + new Vector3(r, 0f, 0f));
        for (int i = 1; i <= 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;
            Vector3 p = t.TransformPoint(c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            Gizmos.DrawLine(prev, p);
            prev = p;
        }
    }
}
