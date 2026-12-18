using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

[ExecuteAlways]
[DefaultExecutionOrder(-500)]
public class Zipline : MonoBehaviour
{
    public enum TestStart { Off, ZiplineTop, GraveyardLanding, CrowsNest }
    public TestStart testStart = TestStart.Off;

    public Vector3 start;
    public Vector3 end;
    public float breakAt = 0.58f;
    public float drop = 3.2f;
    public float sag = 0.035f;
    public float maxSpeed = 24f;
    public float accel = 7f;
    public float hang = 1.85f;
    public int seed = 11;
    public int startOrder = 400;
    public int landOrder = 401;
    public float gapMeters = 24f;
    public float sideShift = 3.5f;
    public float jumpWindow = 34f;

    enum Kind { Block, Tuck }
    struct Obstacle
    {
        public Kind kind;
        public float u;
        public bool[] blocked;
        public int free;
        public Transform tr;
        public Material glow;
    }

    const float LaneGap = 2.3f;
    int lane = 1;
    Obstacle? next;
    float nextTime;

    enum Mode { Idle, Ride, Jump, Fall, Done }
    Mode mode;
    readonly List<Obstacle> obstacles = new List<Obstacle>();
    Transform built;
    Material mat, cloth;
    PlayerController player;
    ZipHangIK ik;
    Transform trolley;
    float u, speed, lat, latVel, tuck, rideTime;
    bool onB;
    AudioSource wind;
    string prompt;
    string warnText;
    float jumpFlash;
    Font font;
    float baseFov = -1f;

    public static bool Landed { get; private set; }

    float LengthA { get { return Vector3.Distance(start, end); } }
    float B0 { get { return breakAt + gapMeters / Mathf.Max(1f, LengthA); } }
    Transform snapEnd;
    Material warnRed, warnGreen;
    ParticleSystem sparks;
    float sparkTimer;

    Vector3 Side
    {
        get
        {
            Vector3 d = end - start;
            d.y = 0f;
            return Vector3.Cross(Vector3.up, d.normalized);
        }
    }

    public Vector3 CablePoint(float t, bool b)
    {
        float L = LengthA;
        Vector3 p = Vector3.Lerp(start, end, t) + Vector3.down * (sag * L * 4f * t * (1f - t));
        if (b)
        {
            float b0 = B0;
            float k = Mathf.Clamp01((t - b0) / (1f - b0));
            p += Vector3.down * drop * (1f - k * k) + Side * sideShift * (1f - k) * (1f - k);
        }
        return p;
    }

    void OnEnable()
    {
        Build();
    }

    void Awake()
    {
        if (!Application.isPlaying || !Application.isEditor || testStart == TestStart.Off) return;
        PlayerController pc = FindObjectOfType<PlayerController>();
        if (pc == null) return;
        Vector3 f = end - start;
        f.y = 0f;
        f.Normalize();
        float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        Vector3 pos = start + Vector3.down * 3.4f;
        int order = startOrder;
        ShipGraveyard yard = FindObjectOfType<ShipGraveyard>();
        if (testStart != TestStart.ZiplineTop)
        {
            if (yard == null) return;
            yard.Build();
            if (testStart == TestStart.GraveyardLanding)
            {
                pos = yard.landing + Vector3.up * 0.4f;
                order = landOrder;
            }
            else
            {
                pos = yard.NestPoint + Vector3.up * 0.4f + Vector3.right * 2.2f;
                order = 450;
            }
        }
        BoatRower br = FindObjectOfType<BoatRower>();
        if (br != null) br.startOnDeck = true;
        CheckpointManager.Reach(order, SceneManager.GetActiveScene().name, pos, yaw);
        CharacterController cc = pc.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        pc.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        if (cc != null) cc.enabled = true;
        Physics.SyncTransforms();
    }

    void OnValidate()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall += () => { if (this != null && isActiveAndEnabled) Build(); };
#endif
    }

    void OnDisable()
    {
        if (built != null) DestroyImmediate(built.gameObject);
    }

    public void Build()
    {
        Transform old = transform.Find("Zipline Built");
        if (old != null) DestroyImmediate(old.gameObject);
        if ((end - start).sqrMagnitude < 1f) return;
        GameObject root = new GameObject("Zipline Built");
        root.hideFlags = HideFlags.DontSave;
        root.transform.SetParent(transform, false);
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        built = root.transform;
        Shader vc = Shader.Find("OnlyClimb/VertexColor");
        mat = new Material(vc != null ? vc : Shader.Find("Standard")) { hideFlags = HideFlags.DontSave };
        mat.SetFloat("_Glossiness", 0.35f);
        mat.SetColor("_Emission", Color.black);
        cloth = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
        Random.State keep = Random.state;
        Random.InitState(seed);

        Color steel = new Color(0.25f, 0.26f, 0.28f);
        int n = 220;
        SeaMesh cm = new SeaMesh();
        Cable(cm, t => CablePoint(t, false), 0f, breakAt, n, 0.07f, steel);
        Cable(cm, t => CablePoint(t, true), B0, 1f, n, 0.07f, steel);
        Part("Cables", cm.Build("Cables"));
        BreakMarkers(steel);

        Frame(start, true);
        Frame(end, false);
        Stack();
        Obstacles();
        Random.state = keep;
    }

    void Cable(SeaMesh m, System.Func<float, Vector3> f, float a, float b, int n, float r, Color c)
    {
        int sides = 6;
        Vector3[][] rings = new Vector3[n + 1][];
        for (int i = 0; i <= n; i++)
        {
            float t = Mathf.Lerp(a, b, i / (float)n);
            Vector3 p = f(t);
            Vector3 tg = f(Mathf.Min(b, t + (b - a) / n)) - f(Mathf.Max(a, t - (b - a) / n));
            if (tg.sqrMagnitude < 1e-6f) tg = Vector3.forward;
            tg.Normalize();
            Vector3 nr = Vector3.Cross(tg, Vector3.up);
            if (nr.sqrMagnitude < 1e-4f) nr = Vector3.right;
            nr.Normalize();
            Vector3 bn = Vector3.Cross(nr, tg);
            rings[i] = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float ang = k / (float)sides * Mathf.PI * 2f;
                rings[i][k] = p + (nr * Mathf.Cos(ang) + bn * Mathf.Sin(ang)) * r;
            }
        }
        m.Loft(rings, (x, y) => c, false, false);
    }

    GameObject Part(string name, Mesh m)
    {
        GameObject g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.hideFlags = HideFlags.DontSave;
        g.transform.SetParent(built, false);
        g.GetComponent<MeshFilter>().sharedMesh = m;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return g;
    }

    void Frame(Vector3 top, bool isStart)
    {
        SeaMesh m = new SeaMesh();
        Color iron = new Color(0.2f, 0.21f, 0.23f);
        Color rust = new Color(0.45f, 0.22f, 0.12f);
        Vector3 f = end - start;
        f.y = 0f;
        f.Normalize();
        Vector3 s = Side;
        float h = 4.2f;
        Vector3 baseC = top + Vector3.down * h + (isStart ? -f : f) * 0.6f;
        for (int k = -1; k <= 1; k += 2)
        {
            Vector3 foot = baseC + s * k * 1.6f;
            m.Fin(foot - f * 0.12f, foot + f * 0.12f, top + s * k * 0.15f, 0.12f, s, iron);
            m.Box(foot - new Vector3(0.3f, 0f, 0.3f), foot + new Vector3(0.3f, 0.2f, 0.3f), rust);
        }
        m.Box(top - new Vector3(0.35f, 0.35f, 0.35f), top + new Vector3(0.35f, 0.25f, 0.35f), rust);
        m.Blob(top, new Vector3(0.28f, 0.28f, 0.1f), iron, iron, 12, 6);
        Part(isStart ? "Start Frame" : "End Frame", m.Build("Frame"));
    }

    void BreakMarkers(Color steel)
    {
        float L = LengthA;
        Vector3 f = end - start;
        f.y = 0f;
        f.Normalize();
        Vector3 a = CablePoint(breakAt, false);
        SeaMesh snap = new SeaMesh();
        Cable(snap, t => Vector3.down * t * 9f + f * Mathf.Sin(t * 2.5f) * 0.8f, 0f, 1f, 16, 0.07f, steel);
        Color copper = new Color(0.85f, 0.5f, 0.2f);
        for (int i = 0; i < 7; i++)
        {
            float ang = i / 7f * Mathf.PI * 2f;
            Vector3 d = new Vector3(Mathf.Cos(ang), -1.5f, Mathf.Sin(ang)).normalized;
            snap.Fin(Vector3.down * 9f - Vector3.right * 0.03f, Vector3.down * 9f + Vector3.right * 0.03f, Vector3.down * 9f + d * 0.7f, 0.02f, Vector3.forward, copper);
        }
        GameObject sg = Part("Snapped Cable", snap.Build("Snapped Cable"));
        sg.transform.position = a;
        snapEnd = sg.transform;

        SeaMesh clamp = new SeaMesh();
        Color red = new Color(0.8f, 0.1f, 0.08f);
        clamp.Blob(a, new Vector3(0.35f, 0.35f, 0.5f), red, red, 10, 6);
        Part("Snap Clamp", clamp.Build("Snap Clamp"));

        warnRed = NewGlow();
        warnGreen = NewGlow();
        SeaMesh reds = new SeaMesh();
        for (float d = 6f; d < 150f; d += 6f)
        {
            Vector3 p = CablePoint(breakAt - d / L, false);
            reds.Blob(p, Vector3.one * (d < jumpWindow ? 0.28f : 0.2f), new Color(1f, 0.1f, 0.05f, 1f), new Color(1f, 0.1f, 0.05f, 1f), 8, 5);
        }
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = CablePoint(breakAt - (20f + i * 6f) / L, false) + Vector3.down * 1.2f + Side * 1.6f;
            Vector3 dir = (Side * sideShift + Vector3.down * drop).normalized;
            Vector3 tip = p + dir * 0.9f;
            Bar(reds, p - f * 0.5f, tip, Vector3.up, 0.08f, new Color(1f, 0.55f, 0.1f, 1f));
            Bar(reds, p + f * 0.5f, tip, Vector3.up, 0.08f, new Color(1f, 0.55f, 0.1f, 1f));
        }
        GlowPart("Break Warning", reds.Build("Break Warning"), warnRed);

        SeaMesh greens = new SeaMesh();
        float b0 = B0;
        for (float d = 0f; d < 60f; d += 5f)
        {
            Vector3 p = CablePoint(b0 + d / L, true);
            greens.Blob(p, Vector3.one * 0.22f, new Color(0.2f, 1f, 0.35f, 1f), new Color(0.2f, 1f, 0.35f, 1f), 8, 5);
        }
        Vector3 catchP = CablePoint(b0 + 4f / L, true);
        Vector3 cf = (CablePoint(b0 + 6f / L, true) - catchP).normalized;
        Ring(greens, catchP + Vector3.down * 1.4f, cf, Vector3.Cross(Vector3.up, cf).normalized, 1.9f, 0.12f, new Color(0.2f, 1f, 0.35f, 1f));
        GlowPart("Catch Marker", greens.Build("Catch Marker"), warnGreen);
    }

    void AnimateBreak(float dt)
    {
        if (snapEnd != null)
        {
            float tt = Time.time;
            snapEnd.rotation = Quaternion.Euler(Mathf.Sin(tt * 2.1f) * 14f, tt * 25f, Mathf.Sin(tt * 1.7f) * 12f);
        }
        float near = mode == Mode.Ride && !onB ? Mathf.Clamp01(1f - ((breakAt - u) * LengthA - jumpWindow) / 120f) : 0f;
        if (warnRed != null)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(4f, 18f, near));
            warnRed.color = Color.Lerp(new Color(0.6f, 0.6f, 0.6f), new Color(2.2f, 2.2f, 2.2f), k);
        }
        if (warnGreen != null) warnGreen.color = Color.Lerp(Color.white, new Color(2f, 2f, 2f), 0.5f + 0.5f * Mathf.Sin(Time.time * 6f));
        if (!Application.isPlaying || snapEnd == null) return;
        if (sparks == null)
        {
            GameObject g = new GameObject("Snap Sparks");
            g.transform.SetParent(snapEnd, false);
            g.transform.localPosition = Vector3.down * 9f;
            sparks = g.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 0.7f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = new Color(1f, 0.8f, 0.3f);
            main.gravityModifier = 1.5f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = sparks.emission;
            em.rateOverTime = 0f;
            var sh = sparks.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.1f;
            ParticleSystemRenderer pr = g.GetComponent<ParticleSystemRenderer>();
            pr.material = NewGlow();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.lengthScale = 3f;
        }
        sparkTimer -= dt;
        if (sparkTimer <= 0f)
        {
            sparkTimer = Random.Range(0.25f, 0.7f);
            sparks.Emit(Random.Range(10, 22));
        }
    }

    void Stack()
    {
        Vector3 a = CablePoint(breakAt, false);
        Vector3 bpt = CablePoint(B0, true);
        Vector3 f = end - start;
        f.y = 0f;
        f.Normalize();
        Vector3 c = new Vector3(bpt.x, 0f, bpt.z) - f * 2f + Side * 7f;
        float top = bpt.y + 2.5f;
        SeaMesh m = new SeaMesh();
        int rings = 26, seg = 14;
        Color rockA = new Color(0.36f, 0.34f, 0.32f), rockB = new Color(0.24f, 0.24f, 0.23f);
        Vector3[][] rr = new Vector3[rings + 1][];
        for (int i = 0; i <= rings; i++)
        {
            float k = i / (float)rings;
            float y = Mathf.Lerp(-8f, top, k);
            float r = Mathf.Lerp(11f, 3.2f, Mathf.Pow(k, 0.7f)) * (0.85f + 0.3f * Mathf.PerlinNoise(k * 6f, seed));
            rr[i] = new Vector3[seg];
            for (int j = 0; j < seg; j++)
            {
                float ang = j / (float)seg * Mathf.PI * 2f;
                float jr = r * (0.85f + 0.3f * Mathf.PerlinNoise(j * 0.7f, k * 9f));
                rr[i][j] = c + new Vector3(Mathf.Cos(ang) * jr, y, Mathf.Sin(ang) * jr);
            }
        }
        for (int i = 0; i < rings; i++)
            for (int j = 0; j < seg; j++)
            {
                int j2 = (j + 1) % seg;
                Color col = Color.Lerp(rockB, rockA, Mathf.PerlinNoise(i * 0.4f, j * 0.6f));
                m.Quad(rr[i][j], rr[i + 1][j], rr[i + 1][j2], rr[i][j2], col);
            }
        Color iron = new Color(0.2f, 0.21f, 0.23f);
        m.Box(new Vector3(c.x - 0.8f, top - 0.4f, c.z - 0.8f), new Vector3(c.x + 0.8f, top + 0.4f, c.z + 0.8f), iron);
        Cable(m, t => Vector3.Lerp(new Vector3(c.x, top, c.z), bpt, t), 0f, 1f, 6, 0.09f, iron);
        GameObject g = Part("Sea Stack", m.Build("Sea Stack"));
        if (Application.isPlaying)
        {
            MeshCollider mc = g.AddComponent<MeshCollider>();
            mc.sharedMesh = g.GetComponent<MeshFilter>().sharedMesh;
            mc.convex = true;
        }
    }

    void Obstacles()
    {
        obstacles.Clear();
        float L = LengthA;
        float stepMin = 55f / L, stepMax = 70f / L;
        float uA = 0.09f;
        int i = 0;
        while (uA < breakAt - 0.07f)
        {
            if (i >= 2 && i % 3 == 2) AddTuck(uA);
            else AddBlock(uA, i < 2 ? 1 : (Random.value < 0.5f ? 1 : 2));
            uA += Random.Range(stepMin, stepMax);
            i++;
        }
        float uB = B0 + 55f / L;
        i = 0;
        while (uB < 0.95f)
        {
            if (i % 2 == 0) AddTuck(uB);
            else AddBlock(uB, 2);
            uB += Random.Range(stepMin, stepMax);
            i++;
        }
    }

    static float LaneX(int lane)
    {
        return (lane - 1) * LaneGap;
    }

    void Frame(Vector3 cp, out Vector3 f, out Vector3 s)
    {
        f = end - start;
        f.y = 0f;
        f.Normalize();
        s = Side;
    }

    GameObject GlowPart(string name, Mesh m, Material gm)
    {
        GameObject g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.hideFlags = HideFlags.DontSave;
        g.transform.SetParent(built, false);
        g.GetComponent<MeshFilter>().sharedMesh = m;
        g.GetComponent<MeshRenderer>().sharedMaterial = gm;
        return g;
    }

    Material NewGlow()
    {
        Material g = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
        g.renderQueue = 3100;
        return g;
    }

    void AddBlock(float uu, int blockedCount)
    {
        bool b = uu > breakAt;
        Vector3 cp = CablePoint(uu, b);
        Vector3 f, s;
        Frame(cp, out f, out s);
        int free = Random.Range(0, 3);
        bool[] blocked = new bool[3];
        if (blockedCount >= 2) { for (int k = 0; k < 3; k++) blocked[k] = k != free; }
        else
        {
            int one = Random.Range(0, 3);
            blocked[one] = true;
            free = one == 1 ? (Random.value < 0.5f ? 0 : 2) : 1;
        }
        Vector3 body = cp + Vector3.down * 1.8f;
        SeaMesh solid = new SeaMesh();
        SeaMesh glow = new SeaMesh();
        Color rust = new Color(0.42f, 0.2f, 0.1f), wood = new Color(0.4f, 0.27f, 0.15f), dark = new Color(0.12f, 0.1f, 0.09f);
        Color red = new Color(1f, 0.12f, 0.08f, 1f), white = new Color(1f, 1f, 1f, 1f), green = new Color(0.2f, 1f, 0.35f, 1f);
        for (int k = 0; k < 3; k++)
        {
            Vector3 c = body + s * LaneX(k);
            if (blocked[k])
            {
                OBox(solid, c + Vector3.up * 0.45f, f, s, new Vector3(0.8f, 0.55f, 0.6f), wood);
                OBox(solid, c - Vector3.up * 0.5f + s * 0.15f, f, s, new Vector3(0.65f, 0.5f, 0.55f), rust);
                for (int sp = 0; sp < 6; sp++)
                {
                    float a = sp / 6f * Mathf.PI * 2f;
                    Vector3 d = s * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                    solid.Fin(c + d * 0.5f - f * 0.15f, c + d * 0.5f + f * 0.15f, c + d * 1.25f, 0.06f, f, dark);
                }
                float hw = LaneGap * 0.5f - 0.08f, hh = 1.25f;
                Vector3 face = c - f * 0.75f;
                FrameRect(glow, face, s, Vector3.up, hw, hh, 0.12f, red);
                for (int st = 0; st < 5; st++)
                {
                    float t0 = -hw + st * hw * 2f / 5f;
                    Color sc = st % 2 == 0 ? red : white;
                    Vector3 p0 = face + s * t0 + Vector3.up * (hh - 0.3f);
                    Vector3 p1 = face + s * (t0 + hw * 2f / 5f) + Vector3.up * (hh - 0.3f);
                    glow.Quad(p0, p1, p1 + Vector3.up * 0.18f, p0 + Vector3.up * 0.18f, sc);
                }
                Vector3 x0 = face + (-s * 0.55f + Vector3.up * 0.55f), x1 = face + (s * 0.55f - Vector3.up * 0.55f);
                Vector3 x2 = face + (s * 0.55f + Vector3.up * 0.55f), x3 = face + (-s * 0.55f - Vector3.up * 0.55f);
                Bar(glow, x0, x1, f, 0.16f, red);
                Bar(glow, x2, x3, f, 0.16f, red);
                Vector3 top = c + Vector3.up * 1.3f;
                Vector3 anchor = top + Vector3.up * 2.2f + s * Mathf.Sign(LaneX(k) + 0.01f) * 0.6f;
                Bar(solid, top, anchor, f, 0.05f, dark);
                solid.Blob(anchor + Vector3.up * 0.9f, new Vector3(0.9f, 1.1f, 0.9f), new Color(0.85f, 0.15f, 0.1f), new Color(0.6f, 0.1f, 0.08f), 12, 8);
            }
            else if (k == free)
            {
                Ring(glow, c, f, s, 1.25f, 0.09f, green);
                Vector3 ar = c - f * 0.2f;
                for (int ch = 0; ch < 2; ch++)
                {
                    Vector3 tip = ar + f * (ch * 0.55f + 0.35f);
                    Bar(glow, tip - f * 0.3f - s * 0.3f, tip, Vector3.up, 0.09f, green);
                    Bar(glow, tip - f * 0.3f + s * 0.3f, tip, Vector3.up, 0.09f, green);
                }
            }
        }
        GameObject go = Part("Debris Block", solid.Build("Debris"));
        Material gm = NewGlow();
        GlowPart("Debris Glow", glow.Build("Debris Glow"), gm).transform.SetParent(go.transform, true);
        obstacles.Add(new Obstacle { kind = Kind.Block, u = uu, blocked = blocked, free = free, tr = go.transform, glow = gm });
    }

    void AddTuck(float uu)
    {
        bool b = uu > breakAt;
        Vector3 cp = CablePoint(uu, b);
        Vector3 f, s;
        Frame(cp, out f, out s);
        float y = cp.y - 2.45f;
        Vector3 mid = new Vector3(cp.x, y, cp.z);
        float half = LaneGap * 1.5f + 0.6f;
        SeaMesh solid = new SeaMesh();
        SeaMesh glow = new SeaMesh();
        Color wood = new Color(0.35f, 0.24f, 0.15f);
        Color yellow = new Color(1f, 0.85f, 0.05f, 1f), black = new Color(0.05f, 0.05f, 0.05f, 1f);
        int segs = 10;
        for (int k = 0; k < segs; k++)
        {
            float t0 = -half + k * half * 2f / segs, t1 = t0 + half * 2f / segs;
            OBox(glow, mid + s * (t0 + t1) * 0.5f, f, s, new Vector3((t1 - t0) * 0.5f, 0.2f, 0.25f), k % 2 == 0 ? yellow : black);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 post = mid + s * side * (half + 0.4f);
            Bar(solid, new Vector3(post.x, Mathf.Min(-4f, y - 60f), post.z), post + Vector3.up * 0.6f, f, 0.35f, wood);
            Vector3 lampP = post + Vector3.up * 0.9f;
            glow.Blob(lampP, Vector3.one * 0.25f, yellow, yellow, 10, 6);
        }
        Vector3 warn = mid - f * 6f;
        for (int k = 0; k < 3; k++)
        {
            Vector3 tip = mid + Vector3.up * 0.75f + s * LaneX(k) - f * 0.4f;
            Bar(glow, tip + Vector3.up * 0.5f - s * 0.4f, tip, f, 0.1f, yellow);
            Bar(glow, tip + Vector3.up * 0.5f + s * 0.4f, tip, f, 0.1f, yellow);
        }
        FrameRect(glow, warn + Vector3.down * 0.15f, s, Vector3.up, half, 0.05f, 0.05f, new Color(1f, 0.85f, 0.05f, 0.6f));
        GameObject go = Part("Tuck Beam", solid.Build("Tuck Beam"));
        Material gm = NewGlow();
        GlowPart("Tuck Glow", glow.Build("Tuck Glow"), gm).transform.SetParent(go.transform, true);
        obstacles.Add(new Obstacle { kind = Kind.Tuck, u = uu, blocked = new bool[3], free = -1, tr = go.transform, glow = gm });
    }

    static void OBox(SeaMesh m, Vector3 c, Vector3 f, Vector3 s, Vector3 h, Color col)
    {
        Vector3 up = Vector3.up;
        Vector3[] k = new Vector3[8];
        int n = 0;
        for (int z = -1; z <= 1; z += 2)
            for (int y = -1; y <= 1; y += 2)
                for (int x = -1; x <= 1; x += 2)
                    k[n++] = c + s * x * h.x + up * y * h.y + f * z * h.z;
        m.Quad(k[0], k[1], k[3], k[2], col);
        m.Quad(k[4], k[6], k[7], k[5], col);
        m.Quad(k[2], k[3], k[7], k[6], col);
        m.Quad(k[0], k[4], k[5], k[1], col * 0.7f);
        m.Quad(k[0], k[2], k[6], k[4], col * 0.85f);
        m.Quad(k[1], k[5], k[7], k[3], col * 0.85f);
    }

    static void Bar(SeaMesh m, Vector3 a, Vector3 b, Vector3 hint, float r, Color col)
    {
        Vector3 d = (b - a).normalized;
        Vector3 x = Vector3.Cross(d, hint);
        if (x.sqrMagnitude < 1e-4f) x = Vector3.Cross(d, Vector3.right);
        x.Normalize();
        Vector3 y = Vector3.Cross(d, x);
        Vector3[][] rings = new Vector3[2][];
        for (int i = 0; i < 2; i++)
        {
            Vector3 p = i == 0 ? a : b;
            rings[i] = new Vector3[6];
            for (int k = 0; k < 6; k++)
            {
                float ang = k / 6f * Mathf.PI * 2f;
                rings[i][k] = p + (x * Mathf.Cos(ang) + y * Mathf.Sin(ang)) * r;
            }
        }
        m.Loft(rings, (i, k) => col, true, true);
    }

    static void FrameRect(SeaMesh m, Vector3 c, Vector3 s, Vector3 up, float hw, float hh, float r, Color col)
    {
        Vector3 a = c - s * hw - up * hh, b = c + s * hw - up * hh, d = c + s * hw + up * hh, e = c - s * hw + up * hh;
        Vector3 f = Vector3.Cross(s, up);
        Bar(m, a, b, f, r, col);
        Bar(m, b, d, f, r, col);
        Bar(m, d, e, f, r, col);
        Bar(m, e, a, f, r, col);
    }

    static void Ring(SeaMesh m, Vector3 c, Vector3 axis, Vector3 s, float R, float r, Color col)
    {
        int seg = 32;
        Vector3 up = Vector3.Cross(axis, s).normalized;
        Vector3[][] rings = new Vector3[seg + 1][];
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            Vector3 dir = s * Mathf.Cos(a) + up * Mathf.Sin(a);
            Vector3 p = c + dir * R;
            rings[i] = new Vector3[6];
            for (int k = 0; k < 6; k++)
            {
                float b = k / 6f * Mathf.PI * 2f;
                rings[i][k] = p + (dir * Mathf.Cos(b) + axis * Mathf.Sin(b)) * r;
            }
        }
        m.Loft(rings, (i, k) => col, false, false);
    }

    void Start()
    {
        if (!Application.isPlaying) return;
        player = FindObjectOfType<PlayerController>();
        Level3Intro li = FindObjectOfType<Level3Intro>();
        if (li != null) font = li.titleFont;
        wind = gameObject.AddComponent<AudioSource>();
        wind.clip = SoundBank.Load("whirlpool_loop");
        wind.loop = true;
        wind.spatialBlend = 0f;
        wind.volume = 0f;
        wind.pitch = 1.5f;
        if (wind.clip != null) wind.Play();
        Landed = CheckpointManager.CurrentOrder >= landOrder;
        mode = Landed ? Mode.Done : Mode.Idle;
    }

    void Update()
    {
        if (!Application.isPlaying || player == null) return;
        float dt = Time.deltaTime;
        prompt = null;
        if (mode != Mode.Ride) warnText = null;
        PulseObstacles();
        AnimateBreak(dt);
        jumpFlash = Mathf.Max(0f, jumpFlash - dt);
        switch (mode)
        {
            case Mode.Idle:
                if (!KrakenChase.Defeated || !player.Active) break;
                Vector3 grab = start + Vector3.down * (hang + 0.4f);
                Vector3 rel = player.transform.position - grab;
                if (new Vector2(rel.x, rel.z).magnitude < 3.2f && Mathf.Abs(rel.y) < 2.5f)
                {
                    prompt = "[ E ]  GRAB THE ZIPLINE";
                    if (Input.GetKeyDown(KeyCode.E)) StartCoroutine(Attach());
                }
                break;
            case Mode.Ride:
                Ride(dt);
                break;
        }
        float target = mode == Mode.Ride || mode == Mode.Jump ? Mathf.Clamp01(speed / maxSpeed) * 0.8f : 0f;
        if (wind != null) wind.volume = Mathf.MoveTowards(wind.volume, target, dt * 1.5f);
    }

    IEnumerator Attach()
    {
        mode = Mode.Jump;
        player.enabled = false;
        if (player.Body != null) player.Body.enabled = false;
        u = 0.002f;
        onB = false;
        speed = 0f;
        lat = 0f;
        latVel = 0f;
        lane = 1;
        next = null;
        tuck = 0f;
        rideTime = 0f;
        MakeTrolley();
        ik = player.gameObject.AddComponent<ZipHangIK>();
        Vector3 from = player.transform.position;
        Quaternion fromR = player.transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            Place(Mathf.SmoothStep(0f, 1f, t), from, fromR);
            yield return null;
        }
        Vector3 f = end - start;
        f.y = 0f;
        StartCoroutine(BoatRower.AimCamera(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg));
        foreach (CinemachineFreeLook fl in FindObjectsOfType<CinemachineFreeLook>())
        {
            if (baseFov < 0f) baseFov = fl.m_Lens.FieldOfView;
        }
        mode = Mode.Ride;
        CheckpointManager.ShowToast("ZIPLINE!", "A / D  SWING      SPACE  TUCK LEGS");
        Play("ledge_grab", 0.8f, 1f);
    }

    void MakeTrolley()
    {
        if (trolley != null) return;
        SeaMesh m = new SeaMesh();
        Color iron = new Color(0.22f, 0.23f, 0.25f), red = new Color(0.75f, 0.12f, 0.08f), grip = new Color(0.1f, 0.1f, 0.1f);
        m.Box(new Vector3(-0.08f, -0.2f, -0.25f), new Vector3(0.08f, 0.15f, 0.25f), red);
        m.Blob(new Vector3(0f, 0.08f, -0.14f), new Vector3(0.04f, 0.09f, 0.09f), iron, iron, 10, 5);
        m.Blob(new Vector3(0f, 0.08f, 0.14f), new Vector3(0.04f, 0.09f, 0.09f), iron, iron, 10, 5);
        m.Box(new Vector3(-0.02f, -0.75f, -0.02f), new Vector3(0.02f, -0.2f, 0.02f), iron);
        m.Box(new Vector3(-0.32f, -0.8f, -0.03f), new Vector3(0.32f, -0.72f, 0.03f), grip);
        GameObject g = new GameObject("Zip Trolley", typeof(MeshFilter), typeof(MeshRenderer));
        g.GetComponent<MeshFilter>().sharedMesh = m.Build("Trolley");
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        trolley = g.transform;
    }

    void Place(float blend, Vector3 from, Quaternion fromR)
    {
        Vector3 cp = CablePoint(u, onB);
        Vector3 ahead = CablePoint(Mathf.Min(1f, u + 0.002f), onB);
        Vector3 f = (ahead - cp).normalized;
        Vector3 s = Side;
        float th = Mathf.Asin(Mathf.Clamp(lat / 2.76f, -0.9f, 0.9f));
        Vector3 down = Vector3.down * Mathf.Cos(th) + s * Mathf.Sin(th);
        Vector3 pos = cp + down * (0.76f + 2.0f);
        Vector3 flat = new Vector3(f.x, 0f, f.z).normalized;
        Quaternion rot = Quaternion.LookRotation(flat, -down);
        player.transform.position = Vector3.Lerp(from, pos, blend);
        player.transform.rotation = Quaternion.Slerp(fromR, rot, blend);
        trolley.position = cp;
        trolley.rotation = Quaternion.LookRotation(f, -down);
        if (ik != null)
        {
            ik.grip = trolley.position + trolley.up * -0.76f;
            ik.travel = f;
            ik.tuck = tuck;
        }
    }

    void Ride(float dt)
    {
        rideTime += dt;
        float L = LengthA;
        float slope = Mathf.Clamp01(-(CablePoint(Mathf.Min(1f, u + 0.01f), onB).y - CablePoint(u, onB).y) / (0.01f * L) * 2f);
        speed = Mathf.MoveTowards(speed, maxSpeed * (0.55f + 0.45f * slope), accel * dt);
        float prevU = u;
        u += speed * dt / L;
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) lane = Mathf.Max(0, lane - 1);
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) lane = Mathf.Min(2, lane + 1);
        lat = Mathf.SmoothDamp(lat, LaneX(lane), ref latVel, 0.11f);
        bool nearBreak = !onB && u > breakAt - jumpWindow / L;
        bool breakAhead = !onB && u > breakAt - 150f / L;
        bool tuckKey = Input.GetKey(KeyCode.Space) && !nearBreak;
        tuck = Mathf.MoveTowards(tuck, tuckKey ? 1f : 0f, dt * 6f);
        Place(1f, player.transform.position, player.transform.rotation);

        foreach (Obstacle o in obstacles)
        {
            if ((o.u > breakAt) != onB || o.u <= prevU || o.u > u) continue;
            if (o.kind == Kind.Tuck && tuck < 0.6f) { Fall("HIT THE MAST!"); return; }
            if (o.kind == Kind.Block)
                for (int k = 0; k < 3; k++)
                    if (o.blocked[k] && Mathf.Abs(lat - LaneX(k)) < LaneGap * 0.55f) { Fall("HIT THE DEBRIS!"); return; }
        }
        FindNext(L);

        if (!onB)
        {
            if (breakAhead && !nearBreak) warnText = "CABLE SNAPPED AHEAD!  GET READY TO JUMP TO THE GREEN CABLE";
            if (nearBreak)
            {
                warnText = null;
                prompt = "SPACE  -  JUMP!";
                jumpFlash = 0.2f;
                if (Input.GetKeyDown(KeyCode.Space)) { StartCoroutine(SwitchCable()); return; }
            }
            if (u >= breakAt) { Fall("THE CABLE SNAPPED!"); return; }
        }
        else if (u >= 1f - 3f / L)
        {
            StartCoroutine(Land());
            return;
        }

        foreach (CinemachineFreeLook fl in FindObjectsOfType<CinemachineFreeLook>())
            if (baseFov > 0f) fl.m_Lens.FieldOfView = Mathf.Lerp(fl.m_Lens.FieldOfView, baseFov + speed * 0.6f, dt * 2f);
    }

    void FindNext(float L)
    {
        next = null;
        float best = float.MaxValue;
        foreach (Obstacle o in obstacles)
        {
            if ((o.u > breakAt) != onB || o.u <= u) continue;
            if (o.u < best) { best = o.u; next = o; }
        }
        nextTime = next.HasValue ? (best - u) * L / Mathf.Max(1f, speed) : 99f;
    }

    void PulseObstacles()
    {
        float L = LengthA;
        foreach (Obstacle o in obstacles)
        {
            if (o.glow == null) continue;
            float t = mode == Mode.Ride && (o.u > breakAt) == onB && o.u > u ? (o.u - u) * L / Mathf.Max(1f, speed) : 99f;
            float k = t < 2.5f ? 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(30f, 10f, t / 2.5f)) : 0f;
            o.glow.color = Color.Lerp(Color.white, new Color(2.2f, 2.2f, 2.2f), k);
            if (o.tr != null && o.tr.childCount > 0) o.tr.GetChild(0).gameObject.SetActive(mode != Mode.Ride || o.u > u || (o.u > breakAt) != onB);
        }
    }

    IEnumerator SwitchCable()
    {
        mode = Mode.Jump;
        Play("ledge_grab", 0.8f, 0.9f);
        Vector3 from = player.transform.position;
        Quaternion fromR = player.transform.rotation;
        float target = B0 + 4f / LengthA;
        float startU = u;
        lat = 0f;
        lane = 1;
        warnText = null;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
        {
            u = Mathf.Lerp(startU, target, t);
            onB = t > 0.5f;
            Vector3 cp = Vector3.Lerp(CablePoint(startU, false), CablePoint(target, true), t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 2f;
            trolley.position = cp;
            player.transform.position = Vector3.Lerp(from, cp + Vector3.down * 2.76f, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 1.2f;
            if (ik != null) { ik.grip = cp + Vector3.down * 0.76f; ik.tuck = Mathf.Sin(t * Mathf.PI); }
            yield return null;
        }
        u = target;
        onB = true;
        Play("hull_crash", 0.5f, 1.8f);
        CheckpointManager.ShowToast("NICE CATCH!", "");
        mode = Mode.Ride;
    }

    void Fall(string why)
    {
        mode = Mode.Fall;
        CheckpointManager.ShowToast(why, "YOU LOST YOUR GRIP!");
        StartCoroutine(FallRoutine());
    }

    IEnumerator FallRoutine()
    {
        Vector3 f = (CablePoint(Mathf.Min(1f, u + 0.002f), onB) - CablePoint(u, onB)).normalized;
        Release();
        Physics.SyncTransforms();
        if (player.Body != null) player.Body.enabled = true;
        player.enabled = true;
        player.Knockback(new Vector3(f.x, 0f, f.z) * speed * 0.4f, 0.5f);
        Play("monster_huh", 0.6f, 1.6f);
        yield return new WaitForSeconds(1.8f);
        if (player.Active) player.Kill();
    }

    IEnumerator Land()
    {
        mode = Mode.Jump;
        Vector3 from = player.transform.position;
        Vector3 to = end + Vector3.down * 4f;
        Vector3 f = end - start;
        f.y = 0f;
        f.Normalize();
        to += f * 3f;
        Release();
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
        {
            player.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 1.2f;
            player.transform.rotation = Quaternion.Slerp(player.transform.rotation, Quaternion.LookRotation(f), t);
            yield return null;
        }
        Physics.SyncTransforms();
        if (player.Body != null) player.Body.enabled = true;
        player.enabled = true;
        player.Stun(0.1f);
        Play("hull_crash", 0.6f, 1.2f);
        mode = Mode.Done;
        Landed = true;
        CheckpointManager.Reach(landOrder, SceneManager.GetActiveScene().name, player.transform.position + Vector3.up * 0.3f, player.transform.eulerAngles.y);
        CheckpointManager.ShowToast("THE SHIPWRECK GRAVEYARD", "SOMETHING IS BURIED HERE...");
    }

    void Release()
    {
        if (ik != null) { ik.active = false; ik = null; }
        if (trolley != null) { Destroy(trolley.gameObject); trolley = null; }
        foreach (CinemachineFreeLook fl in FindObjectsOfType<CinemachineFreeLook>())
            if (baseFov > 0f) fl.m_Lens.FieldOfView = baseFov;
        speed = 0f;
    }

    void Play(string clip, float vol, float pitch)
    {
        AudioClip c = SoundBank.Load(clip);
        if (c == null) return;
        GameObject g = new GameObject("Zip Sfx");
        AudioSource a = g.AddComponent<AudioSource>();
        a.spatialBlend = 0f;
        a.pitch = pitch;
        a.volume = vol;
        a.clip = c;
        a.Play();
        Destroy(g, c.length / Mathf.Max(0.1f, pitch) + 0.2f);
    }

    void OnGUI()
    {
        if (!Application.isPlaying) return;
        float W = Screen.width, H = Screen.height;
        GUI.depth = -100;
        if (mode == Mode.Ride && string.IsNullOrEmpty(warnText) && string.IsNullOrEmpty(prompt)) LaneHud(W, H);
        if (!string.IsNullOrEmpty(warnText))
        {
            float wa = Mathf.Repeat(Time.time * 3f, 1f) < 0.5f ? 1f : 0.7f;
            BigText(warnText, H * 0.3f, 0.038f, new Color(1f, 0.55f, 0.15f, wa));
        }
        if (string.IsNullOrEmpty(prompt)) return;
        bool jump = mode == Mode.Ride && prompt.StartsWith("SPACE");
        float a = jump ? (Mathf.Repeat(Time.time * 6f, 1f) < 0.5f ? 1f : 0.6f) : 0.8f + 0.2f * Mathf.Sin(Time.time * 5f);
        BigText(prompt, jump ? H * 0.42f : H * 0.68f, jump ? 0.07f : 0.04f, jump ? new Color(1f, 0.35f, 0.2f, a) : new Color(1f, 0.85f, 0.25f, a));
    }

    void BigText(string text, float y, float size, Color col)
    {
        float W = Screen.width, H = Screen.height;
        GUIStyle s = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(H * size), alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        if (font != null) s.font = font;
        Vector2 z = s.CalcSize(new GUIContent(text));
        GUI.color = new Color(0f, 0.05f, 0.1f, 0.6f * col.a);
        GUI.DrawTexture(new Rect(W * 0.5f - z.x * 0.5f - 24f, y - 6f, z.x + 48f, z.y + 12f), KeyDoorBoot.White);
        GUI.color = Color.white;
        s.normal.textColor = new Color(0f, 0f, 0f, col.a * 0.8f);
        GUI.Label(new Rect(2, y + 2, W, z.y), text, s);
        s.normal.textColor = col;
        GUI.Label(new Rect(0, y, W, z.y), text, s);
    }

    void LaneHud(float W, float H)
    {
        float box = H * 0.075f, gap = box * 0.25f;
        float x0 = W * 0.5f - (box * 3f + gap * 2f) * 0.5f, y0 = H * 0.84f;
        bool soon = next.HasValue && nextTime < 3f;
        Obstacle o = next.HasValue ? next.Value : default(Obstacle);
        float blink = Mathf.Repeat(Time.time * (nextTime < 1f ? 8f : 4f), 1f) < 0.5f ? 1f : 0.55f;
        GUIStyle s = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(box * 0.55f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        if (font != null) s.font = font;
        for (int k = 0; k < 3; k++)
        {
            Rect r = new Rect(x0 + k * (box + gap), y0, box, box);
            Color c = new Color(0.1f, 0.12f, 0.15f, 0.6f);
            string mark = "";
            if (soon && o.kind == Kind.Block)
            {
                if (o.blocked[k]) { c = new Color(0.9f, 0.1f, 0.08f, 0.85f * blink); mark = "X"; }
                else { c = new Color(0.15f, 0.8f, 0.3f, 0.85f); mark = "O"; }
            }
            else if (soon && o.kind == Kind.Tuck) { c = new Color(1f, 0.8f, 0.05f, 0.85f * blink); mark = "v"; }
            if (k == lane)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), KeyDoorBoot.White);
            }
            GUI.color = c;
            GUI.DrawTexture(r, KeyDoorBoot.White);
            GUI.color = Color.white;
            s.normal.textColor = Color.white;
            GUI.Label(r, mark, s);
        }
        GUIStyle hint = new GUIStyle(s) { fontSize = Mathf.RoundToInt(H * 0.022f), fontStyle = FontStyle.Normal };
        hint.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
        GUI.Label(new Rect(0, y0 + box + 6f, W, H * 0.035f), "A / D  CHANGE LANE        HOLD SPACE  TUCK LEGS", hint);
        if (!soon) return;
        string msg;
        Color col;
        if (o.kind == Kind.Tuck) { msg = "HOLD SPACE - TUCK YOUR LEGS!"; col = new Color(1f, 0.85f, 0.1f, blink); }
        else if (!o.blocked[lane]) { msg = "STAY IN LANE"; col = new Color(0.4f, 1f, 0.5f, 0.9f); }
        else
        {
            int target = o.free >= 0 && !o.blocked[o.free] ? o.free : (lane == 1 ? (o.blocked[0] ? 2 : 0) : 1);
            msg = target < lane ? "<<  DODGE LEFT  [A]" : "DODGE RIGHT  [D]  >>";
            col = new Color(1f, 0.3f, 0.2f, blink);
        }
        BigText(msg, H * 0.7f, 0.05f, col);
    }

}
