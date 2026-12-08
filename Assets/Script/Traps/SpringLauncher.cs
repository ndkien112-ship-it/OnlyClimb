using System.Collections.Generic;
using UnityEngine;

public class SpringLauncher : MonoBehaviour
{
    public enum LaunchDirection { AwayFromCenter, SpringForward }

    [Header("Timing")]
    public float idleTime = 1.8f;
    public float warnTime = 0.45f;
    public float fireTime = 0.08f;
    public float holdTime = 0.35f;
    public float retractTime = 0.8f;
    public bool randomOffset = true;
    public float startOffset = 0f;

    [Header("Motion")]
    [Range(0.1f, 1f)] public float compressRatio = 0.35f;
    public float extendHeight = 2.5f;

    [Header("Launch")]
    public LaunchDirection direction = LaunchDirection.AwayFromCenter;
    public float launchForce = 18f;
    public float launchHeight = 7f;
    public float hitCooldown = 0.6f;

    [Header("Sound")]
    public AudioClip fireClip;
    public AudioClip warnClip;
    [Range(0f, 1f)] public float volume = 0.9f;

    static AudioClip boing, rattle;

    enum Phase { Idle, Warn, Fire, Hold, Retract }

    Transform platform;
    Vector3 platformRest;
    Vector3 platformUp;
    Transform coilPart;
    float coilBottom;
    float coilLength = 1f;
    float gap;
    float lowD, highD, curD;
    Vector3 padCenter;
    float padTop;
    float radiusLocal;
    Phase phase = Phase.Idle;
    float phaseTime;
    float prevTopWorld;
    float nextHit;
    bool ready;

    ITrapTarget pc;
    CharacterController player;
    AudioSource audioSrc;

    void Awake()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>())
        {
            if (t != transform && t.name.ToLower().Contains("platform")) { platform = t; break; }
        }

        if (platform == null)
        {
            Debug.LogWarning("SpringLauncher: khong tim thay object 'platform'.", this);
            enabled = false;
            return;
        }

        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;
        foreach (Collider c in platform.GetComponentsInChildren<Collider>()) c.enabled = false;

        Bounds pb = LocalBounds(platform);
        padCenter = pb.center;
        padTop = pb.max.y;
        radiusLocal = Mathf.Max(pb.extents.x, pb.extents.z);

        platformRest = platform.localPosition;
        platformUp = platform.parent.InverseTransformVector(transform.TransformVector(Vector3.up));

        BuildCoil(pb);

        lowD = -gap * (1f - compressRatio);
        highD = extendHeight / Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));

        SetD(lowD);
        prevTopWorld = TopWorld();

        phaseTime = randomOffset ? Random.Range(0f, idleTime) : -startOffset;

        if (boing == null) boing = MakeBoing();
        if (rattle == null) rattle = MakeRattle();

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 1f;
        audioSrc.rolloffMode = AudioRolloffMode.Linear;
        audioSrc.minDistance = 4f;
        audioSrc.maxDistance = 35f;
        TrapAudio.Setup(audioSrc);
        audioSrc.dopplerLevel = 0f;

        ready = true;
    }

    void BuildCoil(Bounds pad)
    {
        float threshold = radiusLocal * 0.78f;
        Vector2 c2 = new Vector2(pad.center.x, pad.center.z);

        List<Vector3> verts = new List<Vector3>();
        List<Vector3> norms = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();
        Material mat = null;
        float minY = float.MaxValue;
        float maxY = float.MinValue;

        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.transform.IsChildOf(platform) || mf.sharedMesh == null) continue;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled) continue;
            Mesh m = mf.sharedMesh;
            if (!m.isReadable)
            {
                Debug.LogWarning("SpringLauncher: bat Read/Write cho model " + m.name + " de lo xo co gian duoc.", this);
                continue;
            }

            Vector3[] v = m.vertices;
            Vector3[] n = m.normals;
            Vector2[] uv = m.uv;
            Vector3[] lv = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) lv[i] = transform.InverseTransformPoint(mf.transform.TransformPoint(v[i]));

            List<int> keep = new List<int>();
            List<int> moved = new List<int>();
            int[] all = m.triangles;
            for (int t = 0; t < all.Length; t += 3)
            {
                bool isBase = false;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = lv[all[t + k]];
                    if ((new Vector2(p.x, p.z) - c2).magnitude > threshold) isBase = true;
                }
                List<int> dst = isBase ? keep : moved;
                dst.Add(all[t]);
                dst.Add(all[t + 1]);
                dst.Add(all[t + 2]);
            }
            if (moved.Count == 0) continue;

            int offset = verts.Count;
            for (int i = 0; i < v.Length; i++)
            {
                verts.Add(lv[i]);
                norms.Add(n.Length == v.Length ? transform.InverseTransformDirection(mf.transform.TransformDirection(n[i])) : Vector3.up);
                uvs.Add(uv.Length == v.Length ? uv[i] : Vector2.zero);
            }
            foreach (int i in moved)
            {
                tris.Add(i + offset);
                minY = Mathf.Min(minY, lv[i].y);
                maxY = Mathf.Max(maxY, lv[i].y);
            }
            if (mat == null) mat = mr.sharedMaterial;

            if (keep.Count > 0)
            {
                Mesh baseMesh = new Mesh();
                baseMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                baseMesh.vertices = v;
                if (n.Length == v.Length) baseMesh.normals = n;
                if (uv.Length == v.Length) baseMesh.uv = uv;
                baseMesh.SetTriangles(keep, 0);
                baseMesh.RecalculateBounds();
                mf.sharedMesh = baseMesh;
                mr.sharedMaterials = new[] { mr.sharedMaterial };
            }
            else
            {
                mr.enabled = false;
            }
        }

        if (tris.Count == 0)
        {
            gap = Mathf.Max(0.05f, pad.size.y * 1.5f);
            return;
        }

        Mesh coilMesh = new Mesh();
        coilMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        coilMesh.SetVertices(verts);
        coilMesh.SetNormals(norms);
        coilMesh.SetUVs(0, uvs);
        coilMesh.SetTriangles(tris, 0);
        coilMesh.RecalculateBounds();

        GameObject go = new GameObject("CoilPart");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = coilMesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        coilPart = go.transform;

        coilBottom = minY;
        coilLength = Mathf.Max(0.01f, maxY - minY);
        gap = Mathf.Max(0.05f, pad.min.y - coilBottom);
    }

    Bounds LocalBounds(Transform t)
    {
        Bounds b = new Bounds();
        bool first = true;
        foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>())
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
        if (first) b = new Bounds(transform.InverseTransformPoint(t.position), Vector3.one * 0.5f);
        return b;
    }

    void Update()
    {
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
                SetD(lowD);
                if (phaseTime >= idleTime) Enter(Phase.Warn);
                break;

            case Phase.Warn:
                SetD(lowD - gap * 0.08f * Mathf.Clamp01(phaseTime / warnTime) + Mathf.Sin(Time.time * 60f) * gap * 0.02f);
                if (phaseTime >= warnTime) Enter(Phase.Fire);
                break;

            case Phase.Fire:
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, fireTime));
                SetD(Mathf.Lerp(lowD, highD, 1f - (1f - k) * (1f - k)));
                CheckHit();
                if (phaseTime >= fireTime) Enter(Phase.Hold);
                break;
            }

            case Phase.Hold:
            {
                float wobble = Mathf.Exp(-phaseTime * 10f) * Mathf.Sin(phaseTime * 40f) * (highD - lowD) * 0.08f;
                SetD(highD + wobble);
                if (phaseTime < 0.06f) CheckHit();
                if (phaseTime >= holdTime) Enter(Phase.Retract);
                break;
            }

            case Phase.Retract:
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, retractTime));
                float e = k * k * (3f - 2f * k);
                SetD(Mathf.Lerp(highD, lowD, e));
                if (phaseTime >= retractTime) Enter(Phase.Idle);
                break;
            }
        }

        prevTopWorld = TopWorld();
    }

    void Enter(Phase p)
    {
        phase = p;
        phaseTime = 0f;
        if (p == Phase.Warn) Play(warnClip != null ? warnClip : rattle, 0.5f, 1f);
        else if (p == Phase.Fire) Play(fireClip != null ? fireClip : boing, 1f, Random.Range(0.95f, 1.05f));
    }

    void SetD(float d)
    {
        curD = d;
        platform.localPosition = platformRest + platformUp * d;

        if (coilPart != null)
        {
            float sc = Mathf.Max(0.05f, 1f + d / coilLength);
            coilPart.localScale = new Vector3(1f, sc, 1f);
            coilPart.localPosition = new Vector3(0f, coilBottom * (1f - sc), 0f);
        }
    }

    float TopWorld()
    {
        return transform.TransformPoint(new Vector3(padCenter.x, padTop + curD, padCenter.z)).y;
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
        if (player == null || !player.enabled || !TrapTargets.Ready(this, pc)) return;

        Bounds pbnd = player.bounds;
        Vector3 center = transform.TransformPoint(new Vector3(padCenter.x, padTop + curD, padCenter.z));
        Vector3 flat = pbnd.center - center;
        flat.y = 0f;

        Vector3 s = transform.lossyScale;
        float r = radiusLocal * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z));
        if (flat.magnitude > r + player.radius * Mathf.Abs(player.transform.lossyScale.x)) return;

        float top = TopWorld();
        float low = Mathf.Min(prevTopWorld, top) - 0.3f;
        if (pbnd.min.y > top + 0.35f || pbnd.max.y < low) return;

        TrapTargets.Cooldown(this, pc, hitCooldown);

        Vector3 dir;
        if (direction == LaunchDirection.SpringForward || flat.sqrMagnitude < 0.04f)
        {
            dir = transform.forward;
            dir.y = 0f;
        }
        else dir = flat;
        if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;

        pc.Knockback(dir.normalized * launchForce, launchHeight);
    }

    void Play(AudioClip clip, float vol, float pitch)
    {
        if (audioSrc == null || clip == null) return;
        audioSrc.pitch = pitch;
        TrapAudio.OneShot(audioSrc, clip, vol * volume);
    }

    static AudioClip MakeBoing()
    {
        AudioClip clip = SoundBank.Load("spring_boing");
        return clip != null ? clip : TrapSounds.SpringBoing();
    }

    static AudioClip MakeRattle()
    {
        AudioClip clip = SoundBank.Load("spring_rattle");
        return clip != null ? clip : TrapSounds.SpringRattle();
    }
}