using System.Collections.Generic;
using UnityEngine;

public class SeaSerpent : MonoBehaviour
{
    public Transform target;
    public float baseSpeed = 24f;
    public float turnRate = 55f;
    public bool Caught;
    public bool Chomp;
    public bool dismissed;
    public bool frozen;
    public float Rise;
    public System.Action<string, float, float> Sfx;

    public const float Sc = 3.4f;
    const int N = 30;
    const float Gap = 3.1f * Sc;
    const float TS = 2f;

    Material mat, glow;
    Texture2D soft;
    float seaY;
    Transform head, jaw, tailFin;
    Transform jawBone, jawEndBone;
    Vector3 jawAxis = Vector3.right;
    float jawSign = 1f, jawDeg, nearCd;
    bool jawCal, jawHave;
    Quaternion jawLastSet, jawLastBase;
    Transform[] segs = new Transform[N];
    List<Vector3> trail = new List<Vector3>();
    Vector3 pos;
    float yaw, speed, surgeT = 6f, surgeLeft, lungeCd = 4f, lungeLeft, sink, jawOpen;
    ParticleSystem wake;
    GameObject model;
    Animation modelAnim;
    float modelPitch;

    const float ModelLength = 210f;
    float modelScale = 1f;

    public Vector3 HeadPos { get { return pos; } }
    public bool FinishHit { get; private set; }
    public Vector3 FinHead { get; private set; }

    bool finishing;
    float finT;
    const float FinPre = 0.9f;
    const float FinDur = 2.3f;
    Vector3 finA, finP0, finP1, finP2, finDir, headLocal;
    Quaternion finRot = Quaternion.identity;

    public void BeginFinisher(Vector3 victim)
    {
        Vector3 dir = victim - pos;
        dir.y = 0f;
        if (dir.sqrMagnitude < 1f) dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        dir.Normalize();
        finDir = dir;
        Transform hr = jawBone != null ? jawBone : (model != null ? model.transform : head);
        finA = hr != null ? hr.position : pos;
        headLocal = model != null ? model.transform.InverseTransformPoint(finA) : Vector3.zero;
        finRot = model != null ? model.transform.rotation : Quaternion.LookRotation(dir);
        finP0 = new Vector3(victim.x, seaY - 40f, victim.z) - dir * 170f;
        finP1 = new Vector3(victim.x, seaY + 125f, victim.z) - dir * 90f;
        finP2 = new Vector3(victim.x, seaY - 2f, victim.z) + dir * 4f;
        finT = 0f;
        FinishHit = false;
        FinHead = finA;
        finishing = true;
        speed = 0f;
    }

    void FinisherTick(float dt)
    {
        finT += dt;
        Vector3 hp;
        Quaternion want;
        if (finT < FinPre)
        {
            float k = Mathf.SmoothStep(0f, 1f, finT / FinPre);
            hp = Vector3.Lerp(finA, finP0, k);
            want = Quaternion.LookRotation(finDir + Vector3.down * 0.4f);
        }
        else
        {
            float u = Mathf.Min((finT - FinPre) / FinDur, 1.7f);
            float v = 1f - u;
            hp = v * v * finP0 + 2f * v * u * finP1 + u * u * finP2;
            Vector3 tan = 2f * v * (finP1 - finP0) + 2f * u * (finP2 - finP1);
            want = Quaternion.LookRotation(tan.normalized);
            if (u >= 1f) FinishHit = true;
        }
        finRot = Quaternion.Slerp(finRot, want, 1f - Mathf.Exp(-dt * 8f));
        FinHead = hp;
        jawDeg = Mathf.Lerp(jawDeg, finT < FinPre ? 4f : 48f, dt * 6f);
        if (model != null) model.transform.SetPositionAndRotation(hp - finRot * (headLocal * modelScale), finRot);
        else if (head != null) head.SetPositionAndRotation(hp, finRot);
        if (wake != null)
        {
            ParticleSystem.EmissionModule em = wake.emission;
            em.rateOverTime = 0f;
        }
    }

    public void Init(Material m, Material g, Texture2D s, float sea, Vector3 spawn, Vector3 dir)
    {
        mat = m;
        glow = g;
        soft = s;
        seaY = sea;
        pos = spawn;
        dir.y = 0f;
        dir.Normalize();
        yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        for (int i = 0; i < 430; i++) trail.Add(spawn - dir * i * TS);
        if (!BuildModel()) BuildBody();
        BuildWake();
    }

    bool BuildModel()
    {
        GameObject prefab = Resources.Load<GameObject>("Leviathan/Reaper");
        if (prefab == null) return false;
        model = Instantiate(prefab, transform);
        model.name = "Leviathan Model";
        model.transform.localScale = Vector3.one;
        model.transform.rotation = Quaternion.identity;

        Material skin = new Material(Shader.Find("Standard"));
        Texture2D albedo = Resources.Load<Texture2D>("Leviathan/Reaper_Leviathan");
        Texture2D normal = Resources.Load<Texture2D>("Leviathan/Reaper_Leviathan_normal");
        Texture2D illum = Resources.Load<Texture2D>("Leviathan/Reaper_Leviathan_illum");
        if (albedo != null) skin.mainTexture = albedo;
        if (normal != null)
        {
            skin.EnableKeyword("_NORMALMAP");
            skin.SetTexture("_BumpMap", normal);
            skin.SetFloat("_BumpScale", 1.2f);
        }
        if (illum != null)
        {
            skin.EnableKeyword("_EMISSION");
            skin.SetTexture("_EmissionMap", illum);
            skin.SetColor("_EmissionColor", Color.white * 1.6f);
        }
        skin.SetFloat("_Glossiness", 0.35f);
        skin.SetFloat("_Metallic", 0f);

        Renderer[] rs = model.GetComponentsInChildren<Renderer>(true);
        Bounds bb = new Bounds(model.transform.position, Vector3.zero);
        bool any = false;
        for (int i = 0; i < rs.Length; i++)
        {
            if (!any) { bb = rs[i].bounds; any = true; }
            else bb.Encapsulate(rs[i].bounds);
        }
        float ln = Mathf.Max(bb.size.x, bb.size.z);
        if (ln > 0.001f) modelScale = ModelLength / ln;
        model.transform.localScale = Vector3.one * modelScale;
        for (int i = 0; i < rs.Length; i++)
        {
            Material[] ms = new Material[Mathf.Max(1, rs[i].sharedMaterials.Length)];
            for (int k = 0; k < ms.Length; k++) ms[k] = skin;
            rs[i].sharedMaterials = ms;
            SkinnedMeshRenderer sk = rs[i] as SkinnedMeshRenderer;
            if (sk != null) sk.updateWhenOffscreen = true;
        }

        foreach (Transform tf in model.GetComponentsInChildren<Transform>(true))
        {
            if (tf.name == "jaw") jawBone = tf;
            else if (tf.name == "jaw_end") jawEndBone = tf;
        }
        AnimationClip use = null;
        AnimationClip[] clips = Resources.LoadAll<AnimationClip>("Leviathan/Reaper");
        for (int i = 0; i < clips.Length; i++)
            if (!clips[i].name.StartsWith("__preview")) { use = clips[i]; break; }
        if (use != null)
        {
            modelAnim = model.GetComponentInChildren<Animation>();
            if (modelAnim == null) modelAnim = model.AddComponent<Animation>();
            use.legacy = true;
            use.wrapMode = WrapMode.Loop;
            modelAnim.AddClip(use, "swim");
            modelAnim.wrapMode = WrapMode.Loop;
            modelAnim.Play("swim");
        }
        return true;
    }

    void LateUpdate()
    {
        if (jawBone == null || model == null) return;
        Quaternion cur = jawBone.localRotation;
        Quaternion basePose = (jawHave && Quaternion.Angle(cur, jawLastSet) < 0.01f) ? jawLastBase : cur;
        if (!jawCal && jawEndBone != null)
        {
            jawCal = true;
            Vector3 p0 = jawEndBone.position;
            float best = -1f;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int i = 0; i < 3; i++)
            {
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    jawBone.localRotation = basePose * Quaternion.AngleAxis(sg * 25f, axes[i]);
                    Vector3 diff = model.transform.InverseTransformVector(jawEndBone.position - p0);
                    float score = -diff.y;
                    if (score > best) { best = score; jawAxis = axes[i]; jawSign = sg; }
                }
            }
        }
        Quaternion set = basePose * Quaternion.AngleAxis(jawSign * jawDeg, jawAxis);
        jawBone.localRotation = set;
        jawLastSet = set;
        jawLastBase = basePose;
        jawHave = true;
    }

    void UpdateWake(float wy)
    {
        if (wake == null) return;
        wake.transform.position = new Vector3(pos.x, wy, pos.z);
        ParticleSystem.EmissionModule em = wake.emission;
        em.rateOverTime = dismissed ? 0f : Mathf.Clamp(speed * 3f, 12f, 110f);
    }

    static Vector3[] Ring(float z, float rx, float ry, float yc, int seg)
    {
        Vector3[] r = new Vector3[seg];
        for (int k = 0; k < seg; k++)
        {
            float a = k / (float)seg * Mathf.PI * 2f;
            r[k] = new Vector3(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry + yc, z);
        }
        return r;
    }

    static Vector3[] RingAt(Vector3 c, Vector3 t, float r, int seg)
    {
        Vector3 u = Vector3.Cross(t, Vector3.up);
        if (u.sqrMagnitude < 0.001f) u = Vector3.Cross(t, Vector3.right);
        u.Normalize();
        Vector3 v = Vector3.Cross(t, u).normalized;
        Vector3[] pts = new Vector3[seg];
        for (int k = 0; k < seg; k++)
        {
            float a = k / (float)seg * Mathf.PI * 2f;
            pts[k] = c + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r;
        }
        return pts;
    }

    static void Horn(SeaMesh m, Vector3 root, Vector3 dir, float len, float rad, Vector3 bend, Color a, Color b)
    {
        int rings = 7;
        Vector3[][] rr = new Vector3[rings][];
        Vector3 prev = root;
        for (int i = 0; i < rings; i++)
        {
            float k = i / (rings - 1f);
            Vector3 c = root + dir.normalized * len * k + bend * k * k;
            Vector3 t = (c - prev);
            if (t.sqrMagnitude < 0.0001f) t = dir;
            Vector3 tn = i == 0 ? dir.normalized : t.normalized;
            rr[i] = RingAt(c, tn, rad * (1f - k * 0.95f), 6);
            prev = c;
        }
        m.Loft(rr, (ri, k) => Color.Lerp(a, b, ri / (rings - 1f)), false, true);
    }

    static Color Skin(int ring, int k, int seg, bool head)
    {
        float a = (k + 0.5f) / seg * Mathf.PI * 2f;
        float s = Mathf.Sin(a);
        float side = Mathf.Abs(Mathf.Cos(a));
        Color dorsal = (ring % 2 == 0) ? new Color(0.07f, 0.2f, 0.23f) : new Color(0.05f, 0.16f, 0.2f);
        Color flank = (ring % 2 == 0) ? new Color(0.14f, 0.42f, 0.4f) : new Color(0.1f, 0.34f, 0.34f);
        Color belly = (ring % 2 == 0) ? new Color(0.9f, 0.82f, 0.55f) : new Color(0.78f, 0.68f, 0.42f);
        Color c = Color.Lerp(flank, dorsal, Mathf.Clamp01((s - 0.2f) / 0.6f));
        c = Color.Lerp(belly, c, Mathf.Clamp01((s + 0.35f) / 0.5f));
        if (side > 0.92f && s > -0.1f && s < 0.35f) c = Color.Lerp(c, new Color(0.9f, 0.4f, 0.15f), 0.55f);
        if (head) c *= 1.1f;
        c.a = 1f;
        return c;
    }

    GameObject Obj(string name, Mesh m, Material mt, Transform parent)
    {
        GameObject g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(parent, false);
        g.GetComponent<MeshFilter>().sharedMesh = m;
        g.GetComponent<MeshRenderer>().sharedMaterial = mt;
        return g;
    }

    void BuildBody()
    {
        int rings = 10, seg = 12;
        float rad = 2.3f;
        Vector3[][] r = new Vector3[rings][];
        for (int i = 0; i < rings; i++)
        {
            float k = i / (rings - 1f);
            float rr = rad * (0.88f + 0.12f * Mathf.Sin(k * Mathf.PI));
            r[i] = Ring(-1.92f + k * 3.84f, rr, rr * 0.92f, 0f, seg);
        }
        SeaMesh bm = new SeaMesh();
        bm.Loft(r, (ri, k) => Skin(ri, k, seg, false), false, false);
        Color crest = new Color(0.82f, 0.14f, 0.16f);
        Color crest2 = new Color(0.95f, 0.45f, 0.15f);
        bm.Fin(new Vector3(0f, rad * 0.92f, -1.8f), new Vector3(0f, rad * 0.92f, 0.1f), new Vector3(0f, rad + 3.2f, -0.9f), 0.1f, Vector3.right, crest);
        bm.Fin(new Vector3(0f, rad * 0.92f, 0.1f), new Vector3(0f, rad * 0.92f, 1.9f), new Vector3(0f, rad + 2.2f, 1.1f), 0.1f, Vector3.right, crest2);
        for (int s = -1; s <= 1; s += 2)
        {
            bm.Fin(new Vector3(s * rad * 0.94f, 0.3f, -1.4f), new Vector3(s * rad * 0.94f, 0.1f, 0.4f), new Vector3(s * (rad + 2.2f), 0.9f, -1.2f), 0.06f, Vector3.up, new Color(0.55f, 0.85f, 0.75f));
        }
        Mesh bodyMesh = bm.Build("Leviathan Body");
        SeaMesh gm = new SeaMesh();
        for (int s = -1; s <= 1; s += 2)
            for (int z = -1; z <= 1; z++)
                gm.Blob(new Vector3(s * rad * 0.99f, 0.55f, z * 1.2f), new Vector3(0.22f, 0.22f, 0.22f), new Color(0.3f, 1f, 0.9f, 1f), new Color(0.1f, 0.7f, 0.8f, 1f), 6, 4);
        Mesh glowMesh = gm.Build("Leviathan Lights");
        for (int i = 0; i < N; i++)
        {
            GameObject g = Obj("Seg " + i, bodyMesh, mat, transform);
            g.transform.localScale = Vector3.one * Sc * Mathf.Lerp(1.15f, 0.3f, i / (N - 1f));
            Obj("Lights", glowMesh, glow, g.transform);
            segs[i] = g.transform;
        }

        SeaMesh tm = new SeaMesh();
        Color tc = new Color(0.1f, 0.3f, 0.32f);
        tm.Fin(new Vector3(0f, 0f, 0.6f), new Vector3(0f, 0f, -0.6f), new Vector3(0f, 5f, -4.5f), 0.1f, Vector3.right, crest);
        tm.Fin(new Vector3(0f, 0f, 0.6f), new Vector3(0f, 0f, -0.6f), new Vector3(0f, -5f, -4.5f), 0.1f, Vector3.right, crest2);
        tm.Fin(new Vector3(0f, 0f, 0.6f), new Vector3(0f, 0f, -0.6f), new Vector3(5.5f, 0f, -3.5f), 0.1f, Vector3.up, tc);
        tm.Fin(new Vector3(0f, 0f, 0.6f), new Vector3(0f, 0f, -0.6f), new Vector3(-5.5f, 0f, -3.5f), 0.1f, Vector3.up, tc);
        tailFin = Obj("Tail Fin", tm.Build("Leviathan Tail"), mat, transform).transform;
        tailFin.localScale = Vector3.one * Sc * 0.55f;

        float[] hz = { -2f, -1f, 0.2f, 1.4f, 2.6f, 3.6f, 4.5f, 5.2f, 5.7f };
        float[] hx = { 1.9f, 2.5f, 2.7f, 2.4f, 1.9f, 1.5f, 1.2f, 0.9f, 0.5f };
        float[] hy = { 1.7f, 2.1f, 2.2f, 1.9f, 1.4f, 1f, 0.8f, 0.6f, 0.35f };
        float[] hc = { 0f, 0.1f, 0.15f, 0.05f, -0.1f, -0.25f, -0.3f, -0.3f, -0.3f };
        Vector3[][] hr = new Vector3[hz.Length][];
        for (int i = 0; i < hz.Length; i++) hr[i] = Ring(hz[i], hx[i], hy[i], hc[i], seg);
        SeaMesh hm = new SeaMesh();
        hm.Loft(hr, (ri, k) => Skin(ri, k, seg, true), false, true);
        Color red = new Color(0.85f, 0.15f, 0.15f);
        Color orange = new Color(0.95f, 0.5f, 0.15f);
        Color gold = new Color(1f, 0.78f, 0.3f);
        Color bone = new Color(0.9f, 0.85f, 0.7f);
        Color ivory = new Color(0.98f, 0.96f, 0.88f);
        for (int s = -1; s <= 1; s += 2)
        {
            hm.Fin(new Vector3(s * 2f, 0.9f, -0.5f), new Vector3(s * 2.3f, 0.3f, 1f), new Vector3(s * 8f, 3f, -3.8f), 0.08f, Vector3.up, red);
            hm.Fin(new Vector3(s * 2f, -0.2f, -0.2f), new Vector3(s * 2.2f, -0.6f, 1f), new Vector3(s * 7f, -1.3f, -3.2f), 0.08f, Vector3.up, orange);
            hm.Fin(new Vector3(s * 1.9f, 1.4f, -1f), new Vector3(s * 2f, 1.2f, 0.4f), new Vector3(s * 5.4f, 4.2f, -1.6f), 0.08f, Vector3.up, gold);
            hm.Fin(new Vector3(s * 1.0f, 1.8f, 0.5f), new Vector3(s * 1.6f, 1.5f, 2.3f), new Vector3(s * 1.5f, 2.7f, 1.4f), 0.22f, Vector3.right, new Color(0.1f, 0.3f, 0.3f));
            Horn(hm, new Vector3(s * 1.1f, 1.6f, -1.2f), new Vector3(s * 0.5f, 0.7f, -1f), 5.5f, 0.55f, new Vector3(s * 1.6f, 3.4f, 1f), bone, new Color(0.7f, 0.12f, 0.1f));
            Horn(hm, new Vector3(s * 0.6f, -0.4f, 4.5f), new Vector3(s * 0.4f, -0.6f, 0.9f), 5f, 0.09f, new Vector3(s * 1.4f, -3.2f, 0.5f), new Color(0.2f, 0.55f, 0.5f), new Color(1f, 0.6f, 0.2f));
            Horn(hm, new Vector3(s * 0.4f, -0.4f, 3.6f), new Vector3(s * 0.7f, -0.5f, 0.2f), 6.5f, 0.08f, new Vector3(s * 3.2f, -3f, -2f), new Color(0.2f, 0.55f, 0.5f), new Color(1f, 0.6f, 0.2f));
            for (int i = 0; i < 7; i++)
            {
                float x = s * (1.25f - i * 0.1f);
                float z = 2.0f + i * 0.5f;
                float len = (i == 0) ? 2.3f : 1.0f + (i % 2) * 0.35f;
                hm.Fin(new Vector3(x, -0.5f, z), new Vector3(x, -0.5f, z + 0.3f), new Vector3(x, -0.5f - len, z + 0.15f), 0.05f, Vector3.right, ivory);
            }
        }
        for (int k = 0; k < 5; k++)
        {
            float z = -1.8f + k * 0.85f;
            hm.Fin(new Vector3(0f, 2f, z), new Vector3(0f, 2.1f, z + 0.9f), new Vector3(0f, 3.8f + (4 - k) * 0.45f, z - 0.7f), 0.1f, Vector3.right, k % 2 == 0 ? red : orange);
        }
        hm.Fin(new Vector3(0f, 0.2f, 5.2f), new Vector3(0f, 0.1f, 5.7f), new Vector3(0f, 1.9f, 5f), 0.12f, Vector3.right, bone);
        head = Obj("Leviathan Head", hm.Build("Leviathan Head"), mat, transform).transform;
        head.localScale = Vector3.one * 1.1f * Sc;

        SeaMesh em = new SeaMesh();
        for (int s = -1; s <= 1; s += 2)
        {
            em.Blob(new Vector3(s * 1.82f, 0.9f, 1.5f), new Vector3(0.55f, 0.5f, 0.55f), new Color(1f, 0.85f, 0.2f, 1f), new Color(1f, 0.35f, 0.05f, 1f), 9, 6);
            em.Blob(new Vector3(s * 2.3f, 0.9f, 1.5f), new Vector3(0.1f, 0.42f, 0.14f), Color.black, Color.black, 6, 4);
            em.Blob(new Vector3(s * 0.3f, 0.2f, 5.55f), new Vector3(0.12f, 0.12f, 0.12f), new Color(1f, 0.3f, 0.1f, 1f), new Color(1f, 0.3f, 0.1f, 1f), 5, 3);
        }
        Obj("Eyes", em.Build("Leviathan Eyes"), glow, head);

        float[] jz = { 0f, 1f, 2.2f, 3.6f, 5f, 5.8f };
        float[] jx = { 1.3f, 1.7f, 1.5f, 1.1f, 0.8f, 0.4f };
        float[] jy = { 0.55f, 0.65f, 0.55f, 0.4f, 0.3f, 0.15f };
        float[] jc = { 0f, -0.1f, -0.05f, 0f, 0f, 0f };
        Vector3[][] jr = new Vector3[jz.Length][];
        for (int i = 0; i < jz.Length; i++) jr[i] = Ring(jz[i], jx[i], jy[i], jc[i], seg);
        SeaMesh jm = new SeaMesh();
        jm.Loft(jr, (ri, k) => Skin(ri + 1, k, seg, true), false, true);
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 6; i++)
            {
                float x = s * (1.0f - i * 0.1f);
                float z = 2.4f + i * 0.5f;
                float len = (i == 0) ? 2f : 0.9f + (i % 2) * 0.3f;
                jm.Fin(new Vector3(x, 0.3f, z), new Vector3(x, 0.3f, z + 0.3f), new Vector3(x, 0.3f + len, z + 0.15f), 0.05f, Vector3.right, ivory);
            }
        GameObject jg = new GameObject("Jaw");
        jg.transform.SetParent(head, false);
        jg.transform.localPosition = new Vector3(0f, -0.9f, 0.4f);
        jaw = jg.transform;
        Obj("Jaw Mesh", jm.Build("Leviathan Jaw"), mat, jaw);
    }

    void BuildWake()
    {
        GameObject g = new GameObject("Leviathan Wake");
        g.transform.SetParent(transform, false);
        wake = g.AddComponent<ParticleSystem>();
        wake.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = wake.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = 2f;
        main.startSpeed = 6f;
        main.startSize = new ParticleSystem.MinMaxCurve(7f, 16f);
        main.startColor = new Color(1f, 1f, 1f, 0.6f);
        main.gravityModifier = 0.25f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule em = wake.emission;
        em.rateOverTime = 50f;
        ParticleSystem.ShapeModule sh = wake.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 50f;
        sh.radius = 9f;
        ParticleSystem.ColorOverLifetimeModule cl = wake.colorOverLifetime;
        cl.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        cl.color = gr;
        Material mm = new Material(Shader.Find("Sprites/Default"));
        mm.mainTexture = soft;
        mm.renderQueue = 3100;
        g.GetComponent<ParticleSystemRenderer>().sharedMaterial = mm;
        g.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        wake.Play();
    }

    Vector3 PointAt(float dist)
    {
        float acc = 0f;
        for (int i = 0; i < trail.Count - 1; i++)
        {
            float l = Vector3.Distance(trail[i], trail[i + 1]);
            if (acc + l >= dist) return Vector3.Lerp(trail[i], trail[i + 1], (dist - acc) / Mathf.Max(0.001f, l));
            acc += l;
        }
        return trail[trail.Count - 1];
    }

    void Sound(string c, float v, float p)
    {
        if (Sfx != null) Sfx(c, v, p);
    }

    void Update()
    {
        if (head == null && model == null) return;
        float dt = Time.deltaTime;
        if (finishing)
        {
            FinisherTick(dt);
            return;
        }
        Vector3 tp = target != null ? target.position : pos + Vector3.forward;
        Vector3 to = tp - pos;
        to.y = 0f;
        float d = to.magnitude;
        if (dismissed)
        {
            sink += dt * 12f;
            speed = Mathf.MoveTowards(speed, 0f, 12f * dt);
            if (sink > 50f) { Destroy(gameObject); return; }
        }
        else if (frozen)
        {
            speed = 0f;
        }
        else if (Caught)
        {
            speed = 0f;
            pos = Vector3.MoveTowards(pos, new Vector3(tp.x, pos.y, tp.z), 50f * dt);
        }
        else
        {
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float tr = lungeLeft > 0f ? turnRate * 0.35f : turnRate;
            yaw = Mathf.MoveTowardsAngle(yaw, want, tr * dt);
            surgeT -= dt;
            if (surgeT <= 0f)
            {
                surgeT = Random.Range(9f, 12f);
                surgeLeft = 1.8f;
                Sound("leviathan_growl", 0.9f, 1f);
            }
            nearCd -= dt;
            if (d < 95f && nearCd <= 0f)
            {
                nearCd = Random.Range(6f, 9f);
                Sound("leviathan_snarl", 0.9f, Random.Range(0.9f, 1.1f));
            }
            float sp = baseSpeed;
            if (d > 200f) sp += 16f;
            else if (d > 130f) sp += 7f;
            if (surgeLeft > 0f) { surgeLeft -= dt; sp += 11f; }
            lungeCd -= dt;
            if (lungeLeft > 0f) { lungeLeft -= dt; sp = 50f; }
            else if (d < 55f && lungeCd <= 0f)
            {
                lungeLeft = 0.9f;
                lungeCd = 5.5f;
                Sound("leviathan_roar", 1f, 1f);
                Sound("monster_chomp", 1f, 0.5f);
            }
            speed = Mathf.MoveTowards(speed, sp, 30f * dt);
            pos += Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * speed * dt;
            if (d < 15f && !Caught) { Caught = true; Sound("leviathan_roar", 1f, 0.9f); }
        }
        if (trail.Count > 0)
        {
            trail[0] = pos;
            if (trail.Count < 2 || Vector3.Distance(trail[0], trail[1]) > TS) trail.Insert(0, pos);
            while (trail.Count > 440) trail.RemoveAt(trail.Count - 1);
        }
        float t = Time.time;
        Vector3 hp = new Vector3(pos.x, 0f, pos.z);
        float wy = OceanSurface.Height(hp);
        if (model != null)
        {
            float my = wy + 0.0257f * ModelLength + 3f + Mathf.Sin(t * 2f) * 1.2f + (lungeLeft > 0f ? 6f : 0f) + (Caught ? -4f : 0f) - sink - Rise * 0.8f;
            float tp2 = frozen ? -8f : (lungeLeft > 0f ? 12f : (Caught ? 18f : 3f));
            modelPitch = Mathf.Lerp(modelPitch, tp2, dt * 3f);
            float jt2 = (Caught || frozen || lungeLeft > 0f) ? 38f : (!dismissed && d < 95f ? 20f + Mathf.Sin(t * 5f) * 6f : 3f);
            jawDeg = Mathf.Lerp(jawDeg, jt2, dt * (lungeLeft > 0f ? 14f : 5f));
            model.transform.SetPositionAndRotation(new Vector3(pos.x, my, pos.z), Quaternion.Euler(modelPitch, yaw, Mathf.Sin(t * 0.8f) * 3f));
            UpdateWake(wy);
            return;
        }
        float hy = wy + 3.4f * Sc + Mathf.Sin(t * 2f) * 1.2f + (lungeLeft > 0f ? 6f : 0f) + (Caught ? -4f : 0f) - sink - Rise;
        head.position = new Vector3(pos.x, hy, pos.z);
        float pitch = frozen ? -24f : (lungeLeft > 0f ? 18f : (Caught ? 25f : 6f));
        head.rotation = Quaternion.Euler(pitch, yaw, 0f);
        float jt = Chomp ? 0f : (Caught || frozen || lungeLeft > 0f ? 50f : 8f + Mathf.Sin(t * 3f) * 3f);
        jawOpen = Mathf.Lerp(jawOpen, jt, dt * (Chomp ? 18f : 8f));
        jaw.localRotation = Quaternion.Euler(jawOpen, 0f, 0f);
        Vector3 prev = head.position;
        Vector3 last = prev;
        Vector3 lastDir = Vector3.forward;
        for (int i = 0; i < N; i++)
        {
            Vector3 p = PointAt((i + 1) * Gap);
            float w = OceanSurface.Height(new Vector3(p.x, 0f, p.z));
            float hump = (Mathf.Sin(i * 0.5f - t * 2.6f) * 3f + 0.4f - i * 0.04f) * Sc;
            float y = w + Mathf.Max(hump, -4f * Sc) - sink - Rise;
            y = Mathf.Lerp(y, hy - 1.5f, Mathf.Clamp01(1f - i / 5f));
            Vector3 cur = new Vector3(p.x, y, p.z);
            Vector3 f = prev - cur;
            if (f.sqrMagnitude > 0.0001f)
            {
                segs[i].rotation = Quaternion.LookRotation(f.normalized);
                lastDir = f.normalized;
            }
            segs[i].position = cur;
            prev = cur;
            last = cur;
        }
        if (tailFin != null)
        {
            tailFin.position = last - lastDir * Gap * 0.6f;
            tailFin.rotation = Quaternion.LookRotation(lastDir);
        }
        UpdateWake(wy);
    }
}
