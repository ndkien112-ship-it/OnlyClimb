using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

public class KrakenChase : MonoBehaviour
{
    public LighthouseTower tower;
    public int landingOrder = 310;
    public int checkpointEvery = 2;
    public float headRadius = 26f;
    public int tentacles = 6;
    public float[] baseSpeed = { 0.55f, 0.65f, 0.75f, 0.85f };
    public float[] desiredGap = { 16f, 13f, 11f, 9f };
    public float band = 0.12f;
    public float minSpeed = 0.3f;
    public float maxSpeed = 4f;
    public float slamMin = 5f;
    public float slamMax = 8f;
    public string nextScene = "Level 4";
    public bool alwaysIntro = false;
    public float introDelay = 5f;
    public float finaleTime = 110f;
    public float repairTime = 9f;
    public float spillOnHit = 0.25f;
    public int finaleOrder = 399;

    enum State { Waiting, Intro, Grace, Chase, Finale, Grab, Won }
    public int defeatedOrder = 400;
    public static bool Defeated { get; private set; }
    State state;
    PlayerController player;
    Material fleshMat;
    Transform head;
    Transform mouth;
    Tube[] faceArms;
    Tube[] raisedArms;
    bool lookAtCam;
    bool customHead;
    Vector3 customHeadPos;
    float armBottom = -3f;
    float finaleT;
    float finaleStartY;
    readonly List<PowerGenerator> pylons = new List<PowerGenerator>();
    PowerGenerator working;
    RepairIK repairIK;
    Tube[] volleyArms;
    int activeSlams;
    readonly List<Transform> eyes = new List<Transform>();
    bool repairing;
    int fixedCount;
    string prompt;
    float finaleSlamTimer;
    float zap;
    Vector3 lookPoint;
    float mouthOpen;
    Tube[] arms;
    float[] armAngle, armTurns, armOffset;
    Tube slamArm;
    float danger;
    float headRise;
    float headLift;
    float headPitch;
    float headShake;
    float timer;
    float slamTimer;
    float pauseDanger;
    int lastOrder;
    Camera cam;
    List<Canvas> hidden = new List<Canvas>();
    AudioSource voice, rumble;
    Font font;
    float bars, fade, flash;
    Color flashColor = new Color(1f, 0.98f, 0.9f);
    string title, subtitle, caption, bigText, smallText;
    float titleAlpha, captionAlpha, bigAlpha;
    Coroutine slamRoutine;
    static bool introSeen;

    Vector3 Axis { get { return tower.Axis; } }
    Vector3 Out { get { float a = tower.landingAngle * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); } }
    Vector3 HeadHome { get { return Axis + Out * (tower.baseRadius * 2.6f + headRadius * 0.55f); } }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    static void OnLoaded(Scene s, LoadSceneMode m)
    {
        if (s.buildIndex == 0 || s.name.ToLower().Contains("menu")) introSeen = false;
    }

    void Start()
    {
        Defeated = false;
        if (tower == null) tower = GetComponent<LighthouseTower>();
        if (tower == null) { enabled = false; return; }
        player = FindObjectOfType<PlayerController>();
        AddCameraCollision(player);
        Level3Intro li = FindObjectOfType<Level3Intro>();
        if (li != null) font = li.titleFont;
        Shader vc = Shader.Find("OnlyClimb/VertexColor");
        fleshMat = new Material(vc != null ? vc : Shader.Find("Standard"));
        fleshMat.SetFloat("_Glossiness", 0.55f);
        fleshMat.SetColor("_Emission", new Color(1f, 0.8f, 0.1f) * 2.5f);
        BuildHead();
        BuildArms();
        voice = gameObject.AddComponent<AudioSource>();
        voice.spatialBlend = 0f;
        rumble = gameObject.AddComponent<AudioSource>();
        rumble.spatialBlend = 0f;
        rumble.loop = true;
        rumble.clip = SoundBank.Load("geyser_rumble");
        rumble.volume = 0f;
        if (rumble.clip != null) rumble.Play();

        danger = -20f;
        headRise = 0f;
        SetVisible(false);
        lastOrder = CheckpointManager.CurrentOrder;
        if (lastOrder >= defeatedOrder && FindObjectOfType<Zipline>() != null)
        {
            Defeated = true;
            state = State.Won;
            rumble.volume = 0f;
            LightLamp();
        }
        else if (lastOrder >= landingOrder && player != null)
        {
            state = State.Grace;
            StartCoroutine(BoatRower.AimCamera(SafeYaw()));
            timer = 3f;
            danger = Feet() - 16f;
            headRise = 1f;
            headLift = 0.45f;
            SetVisible(true);
            CheckpointManager.ShowToast("CLIMB!", "REACH THE LIGHT");
        }
        else state = State.Waiting;
    }

    float Feet()
    {
        if (player == null) return 0f;
        return player.Body != null && player.Body.enabled ? player.Body.bounds.min.y : player.transform.position.y;
    }

    void SetVisible(bool on)
    {
        if (head != null) head.gameObject.SetActive(on);
        if (faceArms != null) foreach (Tube t in faceArms) t.go.SetActive(on);
        if (raisedArms != null) foreach (Tube t in raisedArms) t.go.SetActive(on);
        if (arms != null) foreach (Tube t in arms) t.go.SetActive(on);
    }

    Mesh SmoothShape(int V, int U, System.Func<float, float, Vector3> shape, System.Func<float, float, Vector3, Color> paint, string name)
    {
        Vector3[] v = new Vector3[(V + 1) * (U + 1)];
        Color[] c = new Color[v.Length];
        for (int i = 0; i <= V; i++)
            for (int j = 0; j <= U; j++)
            {
                float phi = i / (float)V * Mathf.PI;
                float th = j / (float)U * Mathf.PI * 2f;
                Vector3 p = shape(phi, th);
                v[i * (U + 1) + j] = p;
                c[i * (U + 1) + j] = paint(phi, th, p);
            }
        int[] tr = new int[V * U * 6];
        int n = 0;
        for (int i = 0; i < V; i++)
            for (int j = 0; j < U; j++)
            {
                int a = i * (U + 1) + j, b = (i + 1) * (U + 1) + j, cc = (i + 1) * (U + 1) + j + 1, d = i * (U + 1) + j + 1;
                tr[n++] = a; tr[n++] = b; tr[n++] = cc;
                tr[n++] = a; tr[n++] = cc; tr[n++] = d;
            }
        Mesh m = new Mesh { name = name };
        if (v.Length > 60000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.vertices = v;
        m.colors = c;
        m.triangles = tr;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Vector3 Dir(float phi, float th)
    {
        return new Vector3(Mathf.Sin(phi) * Mathf.Sin(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Cos(th));
    }

    Vector3 HeadShape(float phi, float th)
    {
        float R = headRadius;
        Vector3 d = Dir(phi, th);
        Vector3 p;
        if (d.y > 0f) p = new Vector3(d.x * R * 0.88f * (1f - 0.18f * d.y), d.y * R * 1.45f, d.z * R * 0.95f - d.y * d.y * R * 0.6f);
        else p = new Vector3(d.x * R * 1.02f, d.y * R * 0.66f, d.z * R * 0.97f);
        float wr = (Mathf.PerlinNoise(th * 2.6f + 3f, phi * 3.1f) - 0.5f) * 0.09f;
        if (d.y > 0.05f) wr += Mathf.Sin(th * 15f + phi * 5f) * 0.018f * d.y;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 brow = new Vector3(s * 0.52f, 0.36f, 0.78f).normalized;
            float db = Vector3.Angle(d, brow) * Mathf.Deg2Rad;
            wr += 0.11f * Mathf.Exp(-(db / 0.2f) * (db / 0.2f));
            Vector3 eye = new Vector3(s * 0.54f, 0.14f, 0.83f).normalized;
            float de = Vector3.Angle(d, eye) * Mathf.Deg2Rad;
            wr -= 0.06f * Mathf.Exp(-(de / 0.22f) * (de / 0.22f));
        }
        Vector3 cheek = new Vector3(0f, -0.25f, 1f).normalized;
        float dc = Vector3.Angle(d, cheek) * Mathf.Deg2Rad;
        wr += 0.06f * Mathf.Exp(-(dc / 0.35f) * (dc / 0.35f));
        return p + d * wr * R;
    }

    Color HeadPaint(float phi, float th, Vector3 p)
    {
        Vector3 d = Dir(phi, th);
        Color crimson = new Color(0.34f, 0.04f, 0.07f, 0f);
        Color purple = new Color(0.2f, 0.04f, 0.14f, 0f);
        Color pale = new Color(0.62f, 0.26f, 0.3f, 0f);
        float n = Mathf.PerlinNoise(th * 4f, phi * 4f);
        Color c = Color.Lerp(crimson, purple, n);
        c = Color.Lerp(c, pale, Mathf.Clamp01(-d.y * 1.6f - 0.1f));
        float vein = Mathf.Abs(Mathf.Sin(th * 9f + Mathf.PerlinNoise(phi * 6f, th) * 4f));
        if (vein < 0.06f && d.y > -0.2f) c *= 0.55f;
        float spot = Mathf.PerlinNoise(th * 11f + 7f, phi * 11f);
        if (spot > 0.74f && d.y > -0.3f) c = new Color(0.95f, 0.55f, 0.22f, 0.28f);
        else if (spot > 0.68f) c *= 0.7f;
        c.a = c.a > 0f ? c.a : 0f;
        return c;
    }

    void BuildHead()
    {
        float R = headRadius;
        Mesh hm = SmoothShape(46, 60, HeadShape, HeadPaint, "Kraken Head");
        GameObject g = new GameObject("Kraken Head", typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(transform, false);
        g.GetComponent<MeshFilter>().sharedMesh = hm;
        g.GetComponent<MeshRenderer>().sharedMaterial = fleshMat;
        head = g.transform;
        for (int s = -1; s <= 1; s += 2)
        {
            float side = s;
            Vector3 ec = new Vector3(side * 0.47f * R, 0.13f * R, 0.72f * R);
            float er = 0.17f * R;
            Mesh em = SmoothShape(20, 28, (phi, th) => Dir(phi, th) * er, (phi, th, p) =>
            {
                Vector3 dd = Dir(phi, th);
                float front = Vector3.Dot(dd, new Vector3(side * 0.45f, 0.05f, 0.9f).normalized);
                if (front < 0.35f) return new Color(0.18f, 0.02f, 0.04f, 0f);
                if (front < 0.5f) return new Color(0.55f, 0.18f, 0.05f, 0.5f);
                return Color.Lerp(new Color(1f, 0.62f, 0.08f, 1f), new Color(1f, 0.92f, 0.35f, 1f), (front - 0.5f) * 2f);
            }, "Kraken Eye");
            GameObject eg = new GameObject("Eye", typeof(MeshFilter), typeof(MeshRenderer));
            eg.transform.SetParent(head, false);
            eg.transform.localPosition = ec;
            eyes.Add(eg.transform);
            eg.GetComponent<MeshFilter>().sharedMesh = em;
            eg.GetComponent<MeshRenderer>().sharedMaterial = fleshMat;
            Vector3 look = new Vector3(side * 0.45f, 0.05f, 0.9f).normalized;
            Mesh pm = SmoothShape(10, 16, (phi, th) => Vector3.Scale(Dir(phi, th), new Vector3(0.11f * R, 0.022f * R, 0.03f * R)), (phi, th, p) => new Color(0.01f, 0f, 0f, 0f), "Pupil");
            GameObject pg = new GameObject("Pupil", typeof(MeshFilter), typeof(MeshRenderer));
            pg.transform.SetParent(eg.transform, false);
            pg.transform.localPosition = look * er * 0.98f;
            pg.transform.localRotation = Quaternion.LookRotation(look);
            pg.GetComponent<MeshFilter>().sharedMesh = pm;
            pg.GetComponent<MeshRenderer>().sharedMaterial = fleshMat;
        }
        faceArms = new Tube[10];
        for (int i = 0; i < faceArms.Length; i++) faceArms[i] = new Tube("Face Tentacle " + i, transform, fleshMat, 18, 7);
        raisedArms = new Tube[4];
        for (int i = 0; i < raisedArms.Length; i++) raisedArms[i] = new Tube("Raised Tentacle " + i, transform, fleshMat, 34, 9);
        SeaMesh mm = new SeaMesh();
        Color throat = new Color(0.06f, 0.0f, 0.02f, 0f);
        Color gum = new Color(0.55f, 0.08f, 0.14f, 0f);
        Color lip = new Color(0.5f, 0.1f, 0.14f, 0f);
        Color tooth = new Color(0.97f, 0.93f, 0.82f, 0f);
        float mw = R * 0.46f, mh = R * 0.36f;
        mm.Blob(new Vector3(0f, 0f, -R * 0.05f), new Vector3(mw * 0.92f, mh * 0.92f, R * 0.12f), throat, throat, 18, 8);
        mm.Blob(Vector3.zero, new Vector3(mw * 1.08f, mh * 1.08f, R * 0.05f), lip, lip, 20, 6);
        mm.Blob(new Vector3(0f, 0f, R * 0.01f), new Vector3(mw, mh, R * 0.04f), gum, gum, 20, 6);
        for (int ring = 0; ring < 2; ring++)
        {
            int count = ring == 0 ? 18 : 13;
            float sc = ring == 0 ? 1f : 0.7f;
            float len = (ring == 0 ? 0.16f : 0.11f) * R;
            for (int i = 0; i < count; i++)
            {
                float a = (i + ring * 0.5f) / count * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 p = new Vector3(dir.x * mw * sc, dir.y * mh * sc, R * (0.05f - ring * 0.03f));
                Vector3 side = new Vector3(-dir.y, dir.x, 0f) * R * (ring == 0 ? 0.045f : 0.032f);
                Vector3 tip = p - dir * len + Vector3.forward * R * 0.05f;
                mm.Fin(p - side, p + side, tip, R * 0.018f, Vector3.forward, tooth);
            }
        }
        GameObject mg = new GameObject("Kraken Mouth", typeof(MeshFilter), typeof(MeshRenderer));
        mg.transform.SetParent(head, false);
        mg.transform.localPosition = new Vector3(0f, -R * 0.17f, R * 0.9f);
        mg.GetComponent<MeshFilter>().sharedMesh = mm.Build("Kraken Mouth");
        mg.GetComponent<MeshRenderer>().sharedMaterial = fleshMat;
        mouth = mg.transform;
        mouth.localScale = new Vector3(1f, 0.12f, 1f);
        head.position = HeadHome + Vector3.down * headRadius * 1.6f;
        head.rotation = Quaternion.LookRotation(-Out);
    }

    void BuildArms()
    {
        arms = new Tube[tentacles];
        armAngle = new float[tentacles];
        armTurns = new float[tentacles];
        armOffset = new float[tentacles];
        float baseAng = tower.landingAngle;
        for (int i = 0; i < tentacles; i++)
        {
            arms[i] = new Tube("Kraken Arm " + i, transform, fleshMat, 70, 10);
            armAngle[i] = baseAng + (i - (tentacles - 1) * 0.5f) * 26f + Random.Range(-5f, 5f);
            armTurns[i] = Random.Range(0.35f, 0.7f) * (i % 2 == 0 ? 1f : -1f);
            armOffset[i] = i == 0 ? 0f : Random.Range(1f, 7f);
        }
        slamArm = new Tube("Kraken Slam Arm", transform, fleshMat, 28, 8);
        volleyArms = new Tube[4];
        for (int i = 0; i < volleyArms.Length; i++)
        {
            volleyArms[i] = new Tube("Kraken Volley Arm " + i, transform, fleshMat, 26, 8);
            volleyArms[i].go.SetActive(false);
        }
        slamArm.go.SetActive(false);
    }

    Vector3 ArmBase(int i)
    {
        float R = headRadius;
        float k = tentacles > 1 ? i / (float)(tentacles - 1) - 0.5f : 0f;
        Vector3 local = new Vector3(k * R * 1.3f, -R * 0.5f, R * 0.3f - Mathf.Abs(k) * R * 0.4f);
        return head != null ? head.position + head.rotation * local : HeadHome;
    }

    Vector3 Helix(int i, float u, float tipY)
    {
        float rockR = tower.baseRadius * 2.4f;
        float y = Mathf.Lerp(armBottom, tipY, u);
        float hug = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.15f));
        float wallR = tower.RadiusAt(Mathf.Max(0f, y)) + Thick(0.22f + u * 0.78f) * 0.7f;
        float r = Mathf.Lerp(rockR + 6f, wallR, hug);
        float t = Time.time;
        float ang = armAngle[i] + armTurns[i] * 360f * u + Mathf.Sin(t * 0.8f + i * 1.7f + u * 6f) * 6f * u;
        float a = ang * Mathf.Deg2Rad;
        Vector3 p = Axis + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        float tip = Mathf.Clamp01((u - 0.86f) / 0.14f);
        if (tip > 0f)
        {
            Vector3 outw = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            p += outw * Mathf.Sin(tip * 2.2f + t * 2.3f + i) * 2.2f * tip + Vector3.up * Mathf.Sin(t * 3.1f + i) * 0.6f * tip;
        }
        return p;
    }

    Vector3 ArmPoint(int i, float s, float tipY)
    {
        const float Split = 0.22f;
        if (s >= Split) return Helix(i, (s - Split) / (1f - Split), tipY);
        float u = s / Split;
        Vector3 b0 = ArmBase(i);
        Vector3 c0 = Helix(i, 0f, tipY);
        Vector3 m0 = (b0 + c0) * 0.5f + Vector3.down * 9f + Vector3.up * Mathf.Sin(Time.time * 1.3f + i) * 2f;
        Vector3 a1 = Vector3.Lerp(b0, m0, u), a2 = Vector3.Lerp(m0, c0, u);
        return Vector3.Lerp(a1, a2, u);
    }

    void UpdateFaceArms()
    {
        if (faceArms == null || head == null) return;
        float R = headRadius;
        Vector3[] bases = { new Vector3(-0.85f, -0.25f, 0.05f), new Vector3(0.85f, -0.25f, 0.05f), new Vector3(-0.55f, -0.35f, -0.45f), new Vector3(0.6f, -0.35f, -0.5f) };
        for (int i = 0; i < raisedArms.Length; i++)
        {
            Vector3 b0 = head.position + head.rotation * (bases[i] * R);
            Vector3 sideDir = (head.rotation * new Vector3(Mathf.Sign(bases[i].x), 0f, bases[i].z < 0f ? -0.6f : 0.3f)).normalized;
            Vector3 up = Vector3.up;
            float L = R * (2.4f + 0.3f * i);
            int k = i;
            float tt = Time.time;
            raisedArms[i].Set(s =>
            {
                float sway = Mathf.Sin(tt * (1.1f + k * 0.17f) + s * 3.2f + k * 1.9f);
                float sway2 = Mathf.Cos(tt * (0.9f + k * 0.21f) + s * 2.6f + k);
                Vector3 p = b0 + sideDir * s * L * 0.45f + up * Mathf.Sin(s * 1.4f) * L;
                p += sideDir * sway * s * s * R * 0.9f + Vector3.Cross(up, sideDir) * sway2 * s * s * R * 0.8f;
                float curl = Mathf.Clamp01((s - 0.75f) / 0.25f);
                p += (sideDir * Mathf.Cos(curl * 3f + tt * 2f) + up * Mathf.Sin(curl * 3f + tt * 2f)) * curl * R * 0.35f;
                return p;
            }, s => Mathf.Lerp(R * 0.16f, R * 0.012f, Mathf.Pow(s, 0.8f)), head.position);
        }
        for (int i = 0; i < faceArms.Length; i++)
        {
            float a = (i / (float)faceArms.Length) * Mathf.PI * 2f;
            Vector3 local = new Vector3(Mathf.Cos(a) * R * 0.5f, -R * 0.2f + Mathf.Sin(a) * R * 0.38f, R * 0.82f);
            Vector3 b0 = head.position + head.rotation * local;
            Vector3 outDir = head.rotation * new Vector3(Mathf.Cos(a) * 0.5f, -1f, 0.35f).normalized;
            Vector3 fwd = head.forward;
            float L = R * (0.9f + 0.25f * Mathf.Sin(i * 2.3f));
            int k = i;
            float tt = Time.time;
            faceArms[i].Set(s =>
            {
                Vector3 p = b0 + outDir * s * L;
                p += fwd * Mathf.Sin(s * 3f + tt * 1.7f + k) * s * R * 0.12f;
                p += head.right * Mathf.Sin(s * 4f + tt * 2.1f + k * 1.3f) * s * R * 0.1f;
                p += Vector3.down * s * s * R * 0.2f * (1f - mouthOpen * 0.5f);
                return p;
            }, s => Mathf.Lerp(R * 0.07f, R * 0.01f, s), head.position);
        }
    }

    static float Thick(float s)
    {
        return Mathf.Lerp(3.4f, 0.22f, Mathf.Pow(s, 0.75f));
    }

    void UpdateArms()
    {
        for (int i = 0; i < arms.Length; i++)
        {
            int k = i;
            float tipY = Mathf.Max(-6f, danger - armOffset[i]);
            arms[i].Set(s => ArmPoint(k, s, tipY), Thick, Axis);
        }
    }

    void Update()
    {
        if (player == null) return;
        float dt = Time.deltaTime;
        if (head != null && state != State.Waiting)
        {
            Vector3 hp = customHead ? customHeadPos : HeadHome + Vector3.up * (Mathf.Lerp(-headRadius * 1.6f, -headRadius * 0.15f, headRise) + headLift * headRadius * 1.25f);
            if (!customHead) hp.y += Mathf.Sin(Time.time * 0.6f) * 1.2f;
            hp += Random.insideUnitSphere * headShake;
            head.position = hp;
            Vector3 look = Flat((lookAtCam ? lookPoint : player.transform.position) - hp);
            Quaternion want = Quaternion.LookRotation(look.sqrMagnitude > 1f ? look.normalized : -Out) * Quaternion.Euler(-12f - headPitch + Mathf.Sin(Time.time * 0.9f) * 3f, 0f, Mathf.Sin(Time.time * 7f) * headShake * 2f);
            head.rotation = lookAtCam ? Quaternion.Slerp(head.rotation, want, Time.deltaTime * 3f) : want;
        }
        if (state != State.Waiting) { UpdateArms(); UpdateFaceArms(); }
        if (mouth != null) mouth.localScale = new Vector3(1f + mouthOpen * 0.25f, Mathf.Lerp(0.12f, 1.35f, mouthOpen), 1f + mouthOpen * 0.4f);

        switch (state)
        {
            case State.Waiting:
                if (Landed()) StartCoroutine(Intro());
                break;
            case State.Grace:
                timer -= dt;
                rumble.volume = Mathf.MoveTowards(rumble.volume, 0.35f, dt);
                if (timer <= 0f) BeginChase();
                break;
            case State.Chase:
                Chase(dt);
                break;
            case State.Finale:
                Finale(dt);
                break;
        }
        bars = Mathf.MoveTowards(bars, state == State.Intro ? 1f : 0f, dt * 1.5f);
        titleAlpha = Mathf.MoveTowards(titleAlpha, 0f, dt * 0.25f);
        captionAlpha = Mathf.MoveTowards(captionAlpha, 0f, dt * 0.4f);
    }

    bool Landed()
    {
        if (!player.Active) return false;
        float f = Feet();
        if (f < tower.balconyY - 0.6f || f > tower.balconyY + 2.5f) return false;
        float d = Flat(player.transform.position - Axis).magnitude;
        return d > tower.RadiusAt(tower.balconyY) - 1f && d < tower.RadiusAt(tower.balconyY) + 7f;
    }

    void BeginChase()
    {
        state = State.Chase;
        slamTimer = Random.Range(slamMin, slamMax);
    }

    float SafeYaw()
    {
        Vector3 o = Flat(player.transform.position - Axis);
        if (o.sqrMagnitude < 0.01f) o = Out;
        o.Normalize();
        Vector3 tan = Vector3.Cross(o, Vector3.up);
        Vector3 f = (tan - o * 0.45f).normalized;
        return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
    }

    static void AddCameraCollision(PlayerController pc)
    {
        foreach (CinemachineFreeLook fl in FindObjectsOfType<CinemachineFreeLook>())
        {
            if (fl.GetComponent<CinemachineCollider>() != null) continue;
            CinemachineCollider c = fl.gameObject.AddComponent<CinemachineCollider>();
            c.m_CollideAgainst = ~0;
            c.m_IgnoreTag = pc != null && !pc.CompareTag("Untagged") ? pc.tag : string.Empty;
            c.m_MinimumDistanceFromTarget = 0.6f;
            c.m_AvoidObstacles = true;
            c.m_DistanceLimit = 0f;
            c.m_CameraRadius = 0.25f;
            c.m_Strategy = CinemachineCollider.ResolutionStrategy.PullCameraForward;
            c.m_Damping = 0.2f;
            c.m_DampingWhenOccluded = 0f;
        }
    }

    int Phase()
    {
        float k = Mathf.Clamp01((Feet() - tower.balconyY) / tower.climbHeight);
        return Mathf.Min(3, Mathf.FloorToInt(k * 4f));
    }

    void Chase(float dt)
    {
        float feet = Feet();
        int ph = Phase();
        float gap = feet - danger;
        float v = Mathf.Clamp(baseSpeed[ph] + band * (gap - desiredGap[ph]), minSpeed, maxSpeed);
        if (pauseDanger > 0f) { pauseDanger -= dt; v = 0f; }
        danger += v * dt;
        rumble.volume = Mathf.Lerp(0.15f, 0.6f, Mathf.InverseLerp(14f, 3f, gap));

        foreach (LighthouseTower.Piece p in tower.pieces)
        {
            if (!p.rest || p.order <= lastOrder) continue;
            if ((p.order - landingOrder - 1) % checkpointEvery != checkpointEvery - 1) continue;
            Vector3 c = tower.transform.TransformPoint(p.center);
            if (Flat(player.transform.position - c).magnitude < 3f && Mathf.Abs(feet - (c.y + p.size.y * 0.5f)) < 1.2f)
            {
                lastOrder = p.order;
                CheckpointManager.Reach(p.order, SceneManager.GetActiveScene().name, c + Vector3.up * (p.size.y * 0.5f + 0.3f), player.transform.eulerAngles.y);
                CheckpointManager.ShowToast("CHECKPOINT", "KEEP CLIMBING");
                pauseDanger = 2.5f;
            }
        }

        if (feet < danger + 0.3f && player.Active)
        {
            StartCoroutine(Grab());
            return;
        }
        if (feet > tower.TopY - 0.5f && Flat(player.transform.position - Axis).magnitude < tower.RadiusAt(tower.TopY) + 4f && player.Active)
        {
            StartFinale();
            return;
        }
        slamTimer -= dt;
        if (slamTimer <= 0f && slamRoutine == null)
        {
            slamTimer = Random.Range(slamMin, slamMax) * Mathf.Lerp(1f, 0.7f, ph / 3f);
            slamRoutine = StartCoroutine(Slam());
        }
    }

    IEnumerator Slam()
    {
        float feet = Feet();
        List<LighthouseTower.Piece> cand = new List<LighthouseTower.Piece>();
        foreach (LighthouseTower.Piece p in tower.pieces)
        {
            float top = tower.transform.TransformPoint(p.center).y + p.size.y * 0.5f;
            if (!p.rest && top > feet - 0.5f && top < feet + 5f) cand.Add(p);
        }
        if (cand.Count == 0) { slamRoutine = null; yield break; }
        LighthouseTower.Piece target = cand[Random.Range(0, cand.Count)];
        Vector3 c = tower.transform.TransformPoint(target.center) + Vector3.up * target.size.y * 0.5f;
        Vector3 outw = Flat(c - Axis).normalized;
        Vector3 root = Axis + outw * (tower.RadiusAt(c.y) + 18f) + Vector3.down * 0f;
        root.y = c.y - 26f;

        GameObject mark = new GameObject("Slam Warning", typeof(MeshFilter), typeof(MeshRenderer));
        SeaMesh mm = new SeaMesh();
        mm.Blob(Vector3.zero, new Vector3(Mathf.Max(target.size.x, target.size.z) * 0.75f + 0.6f, 0.02f, Mathf.Max(target.size.x, target.size.z) * 0.75f + 0.6f), Color.white, Color.white, 20, 2);
        Mesh markMesh = mm.Build("Warn");
        mark.GetComponent<MeshFilter>().sharedMesh = markMesh;
        Material warn = new Material(Shader.Find("Sprites/Default"));
        mark.GetComponent<MeshRenderer>().sharedMaterial = warn;
        mark.transform.position = c + Vector3.up * 0.05f;

        slamArm.go.SetActive(true);
        Play("monster_huh", 0.6f, 0.55f);
        float wind = 1.3f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / wind)
        {
            warn.color = new Color(1f, 0.1f, 0.05f, 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(t * 14f)));
            Vector3 hover = c + outw * 6f + Vector3.up * Mathf.Lerp(4f, 11f, t);
            SetSlam(root, hover, c, 0f);
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
        {
            Vector3 hover = c + outw * 6f + Vector3.up * 11f;
            SetSlam(root, Vector3.Lerp(hover, c + Vector3.up * 0.8f, t * t), c, t);
            yield return null;
        }
        SetSlam(root, c + Vector3.up * 0.8f, c, 1f);
        Play("hull_crash", 1f, 0.55f);
        Play("mine_blast", 0.5f, 0.8f);
        Vector3 pp = player.transform.position;
        float reach = Mathf.Max(target.size.x, target.size.z) * 0.75f + 1f;
        if (state == State.Chase && player.Active && Flat(pp - c).magnitude < reach && Mathf.Abs(Feet() - c.y) < 2.2f)
        {
            player.Knockback(outw * 11f, 2.2f);
            CheckpointManager.ShowToast("SMACKED!", "");
        }
        Destroy(mark);
        Destroy(markMesh);
        Destroy(warn);
        yield return new WaitForSeconds(0.45f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
        {
            SetSlam(root, Vector3.Lerp(c + Vector3.up * 0.8f, c + outw * 14f + Vector3.down * 18f, t), c, 1f - t);
            yield return null;
        }
        slamArm.go.SetActive(false);
        slamRoutine = null;
    }

    void SetSlam(Vector3 root, Vector3 tip, Vector3 target, float k)
    {
        SetSlam(slamArm, root, tip);
    }

    void SetSlam(Tube arm, Vector3 root, Vector3 tip)
    {
        Vector3 mid = Vector3.Lerp(root, tip, 0.5f) + Flat(root - Axis).normalized * 6f + Vector3.up * 8f;
        arm.Set(s =>
        {
            Vector3 a = Vector3.Lerp(root, mid, s);
            Vector3 b = Vector3.Lerp(mid, tip, s);
            return Vector3.Lerp(a, b, s) + Vector3.up * Mathf.Sin(s * 9f + Time.time * 6f) * 0.3f * (1f - s);
        }, s => Mathf.Lerp(2.6f, 0.4f, s), Axis);
    }

    IEnumerator Grab()
    {
        state = State.Grab;
        if (slamRoutine != null) { StopCoroutine(slamRoutine); slamRoutine = null; }
        player.enabled = false;
        if (player.Body != null) player.Body.enabled = false;
        Animator anim = player.GetComponentInChildren<Animator>();
        Play("monster_huh", 0.9f, 0.4f);

        Vector3 caught = player.transform.position;
        Vector3 outw = Flat(caught - Axis).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, outw);
        Vector3 root = Axis + outw * (tower.RadiusAt(caught.y) + 2f);
        root.y = caught.y - 16f;
        slamArm.go.SetActive(true);

        GameObject cg = new GameObject("Grab Cam");
        Camera gc = cg.AddComponent<Camera>();
        Camera main = Camera.main;
        if (main != null) gc.CopyFrom(main);
        gc.depth = 60f;
        gc.farClipPlane = 5000f;
        gc.fieldOfView = 60f;
        float R = headRadius;

        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            Vector3 tip = Vector3.Lerp(root + Vector3.up * 6f, caught + Vector3.up * 0.9f, t);
            GrabArm(root, tip);
            CamLook(gc, caught + outw * 9f + side * 6f + Vector3.up * 2f, caught, 0.12f);
            yield return null;
        }

        Vector3 swing = caught + outw * 24f + Vector3.up * 8f;
        float spin = 0f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1f)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            Vector3 p = Vector3.Lerp(caught, swing, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 4f;
            player.transform.position = p;
            spin += Time.deltaTime * 300f;
            player.transform.rotation = Quaternion.LookRotation(outw) * Quaternion.Euler(0f, 0f, Mathf.Sin(spin * 0.05f) * 40f);
            GrabArm(root, p + Vector3.up * 0.9f);
            headLift = Mathf.Lerp(0.45f, 1f, e);
            headPitch = Mathf.Lerp(0f, 30f, e);
            mouthOpen = e * 0.6f;
            CamLook(gc, p + outw * 10f + side * 7f + Vector3.up * 3f, p, 0.1f);
            yield return null;
        }

        Play("monster_huh", 1f, 0.3f);
        Play("monster_huh", 0.8f, 0.24f);
        Vector3 f = Flat(head.forward).normalized;
        Vector3 hs = Vector3.Cross(Vector3.up, f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.3f)
        {
            mouthOpen = Mathf.Lerp(0.6f, 1f, t);
            headShake = 0.25f * (1f - t);
            Vector3 wide = head.position + f * R * 2.6f + hs * R * 2.2f + Vector3.up * R * 0.4f;
            gc.transform.position = wide;
            gc.transform.rotation = Quaternion.LookRotation(head.position + Vector3.up * R * 0.35f - wide);
            gc.fieldOfView = 58f;
            GrabArm(root, swing + Vector3.up * 0.9f + Vector3.up * Mathf.Sin(t * 12f) * 0.6f);
            yield return null;
        }
        headShake = 0f;

        slamArm.go.SetActive(false);
        Play("monster_chomp", 0.6f, 1.4f);
        Vector3 start = player.transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.4f)
        {
            Vector3 mouthPos = mouth.position + head.forward * R * 0.1f;
            Vector3 apex = Vector3.Lerp(start, mouthPos, 0.35f) + Vector3.up * 10f;
            Vector3 a1 = Vector3.Lerp(start, apex, t);
            Vector3 a2 = Vector3.Lerp(apex, mouthPos, t);
            Vector3 p = Vector3.Lerp(a1, a2, t * t);
            player.transform.position = p;
            spin += Time.deltaTime * 720f;
            player.transform.rotation = Quaternion.Euler(spin * 0.5f, spin * 0.2f, spin);
            Vector3 wide = head.position + f * R * Mathf.Lerp(2.6f, 1.9f, t) + hs * R * Mathf.Lerp(2.2f, 1.5f, t) + Vector3.up * R * 0.5f;
            gc.transform.position = Vector3.Lerp(gc.transform.position, wide, 0.1f);
            Vector3 focus = Vector3.Lerp(head.position + Vector3.up * R * 0.35f, mouthPos, 0.5f);
            gc.transform.rotation = Quaternion.Slerp(gc.transform.rotation, Quaternion.LookRotation(focus - gc.transform.position), 0.15f);
            yield return null;
        }
        foreach (Renderer r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;
        Play("monster_chomp", 1f, 0.7f);
        Play("hull_crash", 0.8f, 0.5f);
        SeaMine.Splash(mouth.position);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
        {
            mouthOpen = 1f - t;
            yield return null;
        }

        for (int c = 0; c < 4; c++)
        {
            Play("monster_chomp", 0.9f, Random.Range(0.55f, 0.75f));
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
            {
                mouthOpen = Mathf.Sin(t * Mathf.PI) * 0.35f;
                headPitch = 30f - Mathf.Sin(t * Mathf.PI) * 10f;
                headShake = 0.35f * Mathf.Sin(t * Mathf.PI);
                gc.transform.position += Random.insideUnitSphere * 0.15f;
                yield return null;
            }
        }
        mouthOpen = 0f;
        headShake = 0f;
        Play("monster_huh", 1f, 0.22f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
        {
            headPitch = Mathf.Lerp(20f, -5f, t);
            headLift = 1f + Mathf.Sin(t * Mathf.PI) * 0.08f;
            yield return null;
        }
        Play("monster_huh", 0.7f, 0.5f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1f)
        {
            mouthOpen = Mathf.Sin(t * Mathf.PI * 3f) * 0.25f;
            flashColor = new Color(0.25f, 0f, 0.02f);
            flash = Mathf.Clamp01((t - 0.3f) / 0.7f);
            yield return null;
        }
        flash = 1f;
        Destroy(cg);
        if (anim != null) anim.speed = 1f;
        if (player.Body != null) player.Body.enabled = true;
        player.enabled = true;
        player.Kill();
    }

    void GrabArm(Vector3 root, Vector3 tip)
    {
        Vector3 mid = Vector3.Lerp(root, tip, 0.5f) + Flat(root - Axis).normalized * 7f + Vector3.up * 3f;
        slamArm.Set(s =>
        {
            Vector3 a = Vector3.Lerp(root, mid, s);
            Vector3 b = Vector3.Lerp(mid, tip, s);
            Vector3 p = Vector3.Lerp(a, b, s);
            float curl = Mathf.Clamp01((s - 0.85f) / 0.15f);
            return p + new Vector3(Mathf.Sin(s * 40f + Time.time * 8f), 0f, Mathf.Cos(s * 40f + Time.time * 8f)) * curl * 0.9f;
        }, s => Mathf.Lerp(2.8f, 0.45f, s), Axis);
    }

    static void CamLook(Camera c, Vector3 from, Vector3 at, float k)
    {
        c.transform.position = Vector3.Lerp(c.transform.position, from, k);
        Vector3 d = at - c.transform.position;
        if (d.sqrMagnitude > 0.01f) c.transform.rotation = Quaternion.Slerp(c.transform.rotation, Quaternion.LookRotation(d), 0.2f);
    }

    IEnumerator Intro()
    {
        state = State.Intro;
        Vector3 landPos = player.transform.position;
        CheckpointManager.Reach(landingOrder, SceneManager.GetActiveScene().name, landPos + Vector3.up * 0.3f, player.transform.eulerAngles.y);
        lastOrder = landingOrder;
        if (introSeen && !alwaysIntro)
        {
            SetVisible(true);
            headRise = 1f;
            headLift = 0.45f;
            danger = Feet() - 16f;
            state = State.Grace;
            timer = 2.5f;
            CheckpointManager.ShowToast("CLIMB!", "REACH THE LIGHT");
            yield break;
        }
        introSeen = true;
        for (float w = 0f; w < introDelay; w += Time.deltaTime)
        {
            rumble.volume = Mathf.Lerp(0f, 0.25f, w / introDelay);
            yield return null;
        }
        player.enabled = false;
        if (player.Body != null) player.Body.enabled = false;
        Animator anim = player.GetComponentInChildren<Animator>();
        hidden.Clear();
        foreach (Canvas cv in FindObjectsOfType<Canvas>())
            if (cv.isRootCanvas && cv.enabled && cv.gameObject.scene == SceneManager.GetActiveScene()) { cv.enabled = false; hidden.Add(cv); }
        Camera main = Camera.main;
        GameObject cg = new GameObject("Kraken Cam");
        cam = cg.AddComponent<Camera>();
        if (main != null) cam.CopyFrom(main);
        cam.depth = 60f;
        cam.farClipPlane = 5000f;
        cam.fieldOfView = 55f;

        Vector3 O = Out;
        if (anim != null) anim.SetBool("IsMoving", false);
        Vector3 blendPos = Vector3.zero;
        Quaternion blendRot = Quaternion.identity;
        float blendFov = 55f;
        Vector3 H = HeadHome;
        float R = headRadius;
        float t0 = Time.time;
        float total = 15.5f;
        bool roared = false, splashed = false, titled = false, told = false, aimed = false;
        SetVisible(true);
        while (true)
        {
            float t = Time.time - t0;
            if ((Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.Return)) && t > 1f && t < 13f) { t0 -= 13f - t; t = 13f; }
            if (t >= total) break;
            rumble.volume = Mathf.Min(0.8f, t * 0.2f);
            if (t < 2.8f)
            {
                caption = t > 0.6f ? "...the whole tower is shaking?!" : "";
                captionAlpha = 1f;
                float hgt = tower.TopY + 12f;
                float dist = hgt * 1.15f;
                Vector3 sv = Vector3.Cross(Vector3.up, O);
                Vector3 from = Axis + (O * 0.8f + sv * 0.6f).normalized * Mathf.Lerp(dist * 1.08f, dist, t / 2.8f) + Vector3.up * hgt * 0.42f;
                cam.transform.position = from + Random.insideUnitSphere * (0.6f + t * 0.5f);
                cam.transform.rotation = Quaternion.LookRotation(Axis + Vector3.up * hgt * 0.45f - from) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 23f) * 0.6f * t);
                cam.fieldOfView = 55f;
                headRise = 0f;
                danger = Mathf.Lerp(-30f, -10f, t / 2.8f);
            }
            else if (t < 7f)
            {
                float k = (t - 2.8f) / 4.2f;
                headRise = Mathf.SmoothStep(0f, 1f, k * 1.3f);
                headLift = Mathf.SmoothStep(0f, 0.55f, k);
                danger = Mathf.Lerp(-10f, tower.balconyY - 16f, Mathf.SmoothStep(0f, 1f, k));
                Vector3 sideV = Vector3.Cross(Vector3.up, O);
                Vector3 camPos = H + sideV * R * 4.6f + O * R * 1.6f + Vector3.up * Mathf.Lerp(8f, 30f, k);
                cam.transform.position = camPos + Random.insideUnitSphere * 0.4f;
                Vector3 look = Vector3.Lerp(H + Vector3.up * R * 0.4f, Axis + Vector3.up * tower.balconyY * 0.35f, 0.3f * k);
                cam.transform.rotation = Quaternion.LookRotation(look - camPos);
                cam.fieldOfView = 55f;
                mouthOpen = k > 0.45f ? Mathf.Sin(Mathf.Clamp01((k - 0.45f) / 0.5f) * Mathf.PI) : 0f;
                if (!splashed && k > 0.1f) { splashed = true; SeaMine.Splash(H + Vector3.up * 2f); SeaMine.Splash(H + O * R * 0.5f); Play("mine_blast", 1f, 0.35f); }
                if (!roared && k > 0.45f) { roared = true; Play("monster_huh", 1f, 0.28f); Play("monster_huh", 0.8f, 0.36f); }
                caption = "";
            }
            else if (t < 10.5f)
            {
                float k = (t - 7f) / 3.5f;
                Vector3 sv2 = Vector3.Cross(Vector3.up, O);
                Vector3 camPos = head.position + (O * 0.9f + sv2 * 0.45f).normalized * R * Mathf.Lerp(5.2f, 4.2f, k) + Vector3.up * R * 0.9f;
                camPos.y = Mathf.Max(camPos.y, 8f);
                lookAtCam = true;
                lookPoint = camPos;
                headPitch = 22f;
                cam.transform.position = camPos;
                cam.transform.rotation = Quaternion.LookRotation(head.position + Vector3.up * R * 0.9f - camPos);
                cam.fieldOfView = 55f;
                mouthOpen = k < 0.5f ? Mathf.Sin(k / 0.5f * Mathf.PI) * 0.9f : 0.25f + 0.15f * Mathf.Sin(t * 2.5f);
                if (!titled) { titled = true; title = "THE KRAKEN"; subtitle = "GUARDIAN OF THE DEEP"; titleAlpha = 3f; Play("arrival_sting", 0.6f, 0.7f); Play("monster_huh", 1f, 0.3f); }
            }
            else if (t < 13.6f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 10.5f) / 3.1f);
                float y = Mathf.Lerp(tower.balconyY - 20f, tower.TopY + 8f, k);
                Vector3 camPos = Axis + O * (tower.RadiusAt(y) + 55f) + Vector3.Cross(Vector3.up, O) * 25f + Vector3.up * y;
                cam.transform.position = camPos;
                cam.transform.rotation = Quaternion.LookRotation(Axis + Vector3.up * (y + 4f) - camPos);
                cam.fieldOfView = 50f;
                headPitch = 0f;
                lookAtCam = false;
                mouthOpen = Mathf.MoveTowards(mouthOpen, 0f, Time.deltaTime);
                if (!told) { told = true; caption = "The lamp at the top... light might scare it away!"; captionAlpha = 2.5f; }
            }
            else
            {
                float k = (t - 13.6f) / 1.9f;
                if (!aimed)
                {
                    aimed = true;
                    StartCoroutine(BoatRower.AimCamera(SafeYaw()));
                    blendPos = cam.transform.position;
                    blendRot = cam.transform.rotation;
                    blendFov = cam.fieldOfView;
                }
                if (main != null)
                {
                    float e = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
                    e = e * e * (3f - 2f * e);
                    cam.transform.position = Vector3.Lerp(blendPos, main.transform.position, e);
                    cam.transform.rotation = Quaternion.Slerp(blendRot, main.transform.rotation, e);
                    cam.fieldOfView = Mathf.Lerp(blendFov, main.fieldOfView, e);
                }
            }
            yield return null;
        }
        if (main != null)
        {
            cam.transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
            cam.fieldOfView = main.fieldOfView;
        }
        Destroy(cg);
        cam = null;
        foreach (Canvas cv in hidden) if (cv != null) cv.enabled = true;
        hidden.Clear();
        Physics.SyncTransforms();
        if (player.Body != null) player.Body.enabled = true;
        player.enabled = true;
        player.Stun(0.05f);
        if (anim != null) anim.speed = 1f;
        headRise = 1f;
        headLift = 0.45f;
        danger = Feet() - 16f;
        CheckpointManager.ShowToast("CLIMB!", "REACH THE LIGHT AT THE TOP");
        state = State.Grace;
        timer = 1.5f;
    }

    float GalleryR { get { return tower.RadiusAt(tower.TopY); } }

    void StartFinale()
    {
        state = State.Finale;
        if (slamRoutine != null) { StopCoroutine(slamRoutine); slamRoutine = null; slamArm.go.SetActive(false); }
        CheckpointManager.Reach(finaleOrder, SceneManager.GetActiveScene().name, player.transform.position + Vector3.up * 0.3f, player.transform.eulerAngles.y);
        lastOrder = finaleOrder;
        CheckpointManager.ShowToast("THE LAMP HAS NO POWER!", "REPAIR 3 GENERATORS  -  HOLD F");
        caption = "The generators are broken... I have to fix them before that thing reaches me!";
        captionAlpha = 3.5f;
        float pa = Mathf.Atan2(player.transform.position.z - Axis.z, player.transform.position.x - Axis.x) * Mathf.Rad2Deg;
        for (int i = 0; i < 3; i++) pylons.Add(MakeGenerator(pa + 60f + i * 120f, "GEN " + (char)('A' + i)));
        finaleT = 0f;
        customHead = true;
        finaleStartY = Mathf.Min(head.position.y, tower.balconyY * 0.3f);
        customHeadPos = head.position;
        finaleSlamTimer = 5f;
        Play("monster_huh", 1f, 0.32f);
    }

    PowerGenerator MakeGenerator(float angDeg, string label)
    {
        float a = angDeg * Mathf.Deg2Rad;
        Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        Vector3 p = Axis + d * (GalleryR + 2.5f) + Vector3.up * tower.TopY;
        GameObject g = new GameObject(label);
        g.transform.position = p;
        g.transform.rotation = Quaternion.LookRotation(d);
        PowerGenerator gen = g.AddComponent<PowerGenerator>();
        gen.label = label;
        Material m = new Material(fleshMat);
        m.SetColor("_Emission", new Color(1f, 0.9f, 0.6f) * 1.5f);
        m.SetFloat("_Glossiness", 0.45f);
        gen.Build(m, Axis + d * (tower.topRadius * 0.75f));
        return gen;
    }

    void Finale(float dt)
    {
        finaleT += dt;
        float k = Mathf.Clamp01(finaleT / finaleTime);
        float topHead = tower.TopY - headRadius * 0.15f;
        float hy = Mathf.Lerp(finaleStartY, topHead, k);
        float wall = tower.RadiusAt(Mathf.Max(0f, hy)) + headRadius * 0.8f;
        Vector3 target = Axis + Out * wall + Vector3.up * hy;
        customHeadPos = Vector3.Lerp(customHeadPos, target, dt * 2f) + Vector3.up * Mathf.Sin(Time.time * 2.2f) * 0.05f;
        armBottom = hy - headRadius * 1.5f;
        danger = Mathf.Min(hy + headRadius * 1.1f, tower.TopY - 1.5f);
        headPitch = 18f;
        rumble.volume = Mathf.Lerp(0.3f, 0.8f, k);

        prompt = null;
        PowerGenerator near = null;
        Vector3 pp = player.transform.position;
        foreach (PowerGenerator py in pylons)
            if (!py.fixedUp && Flat(py.StandPoint - pp).magnitude < 1.9f && Mathf.Abs(py.transform.position.y - Feet()) < 1.6f) { near = py; break; }
        bool want = near != null && Input.GetKey(KeyCode.F) && (repairing || player.Active);
        if (want && !repairing) BeginRepair(near);
        else if (!want && repairing) EndRepair();
        if (repairing) RepairTick(dt);
        else if (player.Active && near != null) prompt = "HOLD [ F ]  TO REPAIR";

        finaleSlamTimer -= dt * (repairing ? 1.7f : 1f);
        if (finaleSlamTimer <= 0f && activeSlams == 0)
        {
            finaleSlamTimer = Mathf.Lerp(6.5f, 4f, k);
            Volley(k);
        }

        if (k >= 1f)
        {
            if (repairing) EndRepair();
            if (player.Active) StartCoroutine(Grab());
        }
    }

    void BeginRepair(PowerGenerator py)
    {
        repairing = true;
        working = py;
        py.working = true;
        player.enabled = false;
        Vector3 sp = py.StandPoint;
        player.transform.position = new Vector3(sp.x, player.transform.position.y, sp.z);
        player.transform.rotation = Quaternion.LookRotation(Flat(py.transform.forward));
        if (repairIK != null) Destroy(repairIK);
        repairIK = player.gameObject.AddComponent<RepairIK>();
        repairIK.panel = py.PanelPoint;
        repairIK.facing = py.transform.forward;
    }

    void EndRepair()
    {
        repairing = false;
        if (working != null) working.working = false;
        working = null;
        if (repairIK != null) { repairIK.active = false; repairIK = null; }
        if (state == State.Finale) player.enabled = true;
    }

    void RepairTick(float dt)
    {
        PowerGenerator py = working;
        if (py == null || py.fixedUp) { EndRepair(); return; }
        py.progress += dt / repairTime;
        Material lm = tower.LampMaterial();
        if (lm != null) lm.SetColor("_Emission", new Color(1f, 0.85f, 0.5f) * (0.3f + (fixedCount + py.progress) * 0.4f));
        if (py.progress < 1f) return;
        py.SetFixed();
        EndRepair();
        fixedCount++;
        Play("cp_chime", 0.8f, 0.9f + fixedCount * 0.1f);
        Play("geyser_burst", 0.4f, 1.6f);
        if (fixedCount >= 3) StartCoroutine(Win());
        else CheckpointManager.ShowToast(py.label + " ONLINE!", "POWER " + fixedCount + " / 3");
    }

    void DamageGenerator(float amount)
    {
        List<PowerGenerator> c = new List<PowerGenerator>();
        foreach (PowerGenerator g in pylons) if (g.progress > 0.02f) c.Add(g);
        if (c.Count == 0) return;
        PowerGenerator pick = working != null && working.progress > 0.02f && Random.value < 0.5f ? working : c[Random.Range(0, c.Count)];
        bool wasFixed = pick.fixedUp;
        pick.Damage(amount);
        if (wasFixed) fixedCount = Mathf.Max(0, fixedCount - 1);
        CheckpointManager.ShowToast(pick.label + " DAMAGED!", wasFixed ? "IT WENT OFFLINE  -  REPAIR IT AGAIN" : "-" + Mathf.RoundToInt(amount * 100f) + "% REPAIR LOST");
    }

    void Volley(float k)
    {
        int count = k > 0.45f ? 4 : 3;
        Vector3 pp = player.transform.position;
        float pa = Mathf.Atan2(pp.z - Axis.z, pp.x - Axis.x) * Mathf.Rad2Deg;
        float pr = Mathf.Clamp(Flat(pp - Axis).magnitude, GalleryR + 0.5f, GalleryR + 3.2f);
        for (int i = 0; i < count; i++)
        {
            Vector3 c;
            if (i == 0) c = new Vector3(pp.x, tower.TopY, pp.z);
            else
            {
                float side = (i % 2 == 1 ? 1f : -1f) * (Random.Range(4.5f, 8f) + (i > 2 ? 6f : 0f));
                float ang = (pa + side / Mathf.Max(1f, pr) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                c = Axis + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * Mathf.Clamp(pr + Random.Range(-1f, 1f), GalleryR + 0.5f, GalleryR + 3.2f) + Vector3.up * tower.TopY;
            }
            StartCoroutine(GallerySlam(i, c, i * Random.Range(0.25f, 0.45f)));
        }
    }

    IEnumerator GallerySlam(int armIndex, Vector3 c, float delay)
    {
        activeSlams++;
        Tube arm = volleyArms[armIndex % volleyArms.Length];
        if (delay > 0f) yield return new WaitForSeconds(delay);
        Vector3 outw = Flat(c - Axis).normalized;
        Vector3 root = Axis + outw * (GalleryR + 16f) + Vector3.up * (tower.TopY - 24f);
        GameObject mark = new GameObject("Slam Warning", typeof(MeshFilter), typeof(MeshRenderer));
        SeaMesh mm = new SeaMesh();
        mm.Blob(Vector3.zero, new Vector3(2.6f, 0.02f, 2.6f), Color.white, Color.white, 20, 2);
        Mesh markMesh = mm.Build("Warn");
        mark.GetComponent<MeshFilter>().sharedMesh = markMesh;
        Material warn = new Material(Shader.Find("Sprites/Default"));
        mark.GetComponent<MeshRenderer>().sharedMaterial = warn;
        mark.transform.position = c + Vector3.up * 0.06f;
        arm.go.SetActive(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
        {
            warn.color = new Color(1f, 0.1f, 0.05f, 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(t * 14f)));
            SetSlam(arm, root, c + outw * 6f + Vector3.up * Mathf.Lerp(4f, 11f, t));
            if (state != State.Finale) break;
            yield return null;
        }
        if (state == State.Finale)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.18f)
            {
                SetSlam(arm, root, Vector3.Lerp(c + outw * 6f + Vector3.up * 11f, c + Vector3.up * 0.8f, t * t));
                yield return null;
            }
            Play("hull_crash", 0.8f, Random.Range(0.5f, 0.65f));
            if (armIndex == 0) Play("mine_blast", 0.5f, 0.8f);
            if (Flat(player.transform.position - c).magnitude < 2.9f && Mathf.Abs(Feet() - tower.TopY) < 2f && (player.Active || repairing))
            {
                if (repairing) EndRepair();
                DamageGenerator(spillOnHit);
                player.Knockback(-outw * 7f, 1.5f);
            }
            yield return new WaitForSeconds(0.4f);
        }
        Destroy(mark);
        Destroy(markMesh);
        Destroy(warn);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
        {
            SetSlam(arm, root, Vector3.Lerp(c + Vector3.up * 0.8f, root + Vector3.up * 4f, t));
            yield return null;
        }
        arm.go.SetActive(false);
        activeSlams--;
    }

    IEnumerator Win()
    {
        state = State.Won;
        if (slamRoutine != null) { StopCoroutine(slamRoutine); slamRoutine = null; slamArm.go.SetActive(false); }
        player.enabled = false;
        GameObject beamGo = tower.Beam();
        Vector3 toHead = Flat(head.position - Axis).normalized;
        if (beamGo != null)
        {
            beamGo.SetActive(true);
            beamGo.transform.rotation = Quaternion.LookRotation(toHead);
        }
        Material lm = tower.LampMaterial();
        if (lm != null) lm.SetColor("_Emission", new Color(1f, 0.9f, 0.6f) * 5f);
        GameObject lg = new GameObject("Lamp Light");
        lg.transform.position = Axis + Vector3.up * (tower.TopY + 3f);
        Light l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 160f;
        l.intensity = 8f;
        l.color = new Color(1f, 0.9f, 0.65f);
        GameObject sl = new GameObject("Beam Light");
        sl.transform.position = lg.transform.position;
        sl.transform.rotation = Quaternion.LookRotation(head.position - lg.transform.position);
        Light spot = sl.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.spotAngle = 35f;
        spot.range = 300f;
        spot.intensity = 12f;
        spot.color = new Color(1f, 0.95f, 0.75f);
        Play("arrival_sting", 1f, 1f);

        foreach (Canvas cv in FindObjectsOfType<Canvas>())
            if (cv.isRootCanvas && cv.enabled && cv.gameObject.scene == SceneManager.GetActiveScene()) { cv.enabled = false; hidden.Add(cv); }
        GameObject cg = new GameObject("Finale Cam");
        Camera fc = cg.AddComponent<Camera>();
        Camera main = Camera.main;
        if (main != null) fc.CopyFrom(main);
        fc.depth = 60f;
        fc.farClipPlane = 5000f;
        fc.fieldOfView = 50f;
        float R = headRadius;
        Vector3 sideV = Vector3.Cross(Vector3.up, toHead);
        Vector3 camPos = Axis + (toHead * 1.1f + sideV).normalized * (GalleryR + R * 4.5f) + Vector3.up * (tower.TopY - R * 0.3f);
        state = State.Won;
        caption = "";
        captionAlpha = 0f;
        flashColor = new Color(1f, 0.98f, 0.9f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f) { flash = 1f - t; yield return null; }
        flash = 0f;

        Play("monster_huh", 1f, 0.85f);
        Play("monster_huh", 0.9f, 1.15f);
        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            foreach (Transform e in eyes) e.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.12f, Mathf.Clamp01(t * 4f)), 1f);
            headShake = 0.7f;
            mouthOpen = 1f;
            headPitch = Mathf.Lerp(18f, 35f, t / 2.2f);
            fc.transform.position = camPos + Random.insideUnitSphere * 0.3f;
            fc.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(head.position, Axis + Vector3.up * tower.TopY, 0.35f) - camPos);
            if (beamGo != null) beamGo.transform.rotation = Quaternion.Slerp(beamGo.transform.rotation, Quaternion.LookRotation(Flat(head.position - Axis)), 0.2f);
            yield return null;
        }

        Play("monster_huh", 1f, 0.45f);
        Vector3 start = customHeadPos;
        Vector3 outw = Flat(start - Axis).normalized;
        float startDanger = danger;
        bool splashed = false;
        for (float t = 0f; t < 4.5f; t += Time.deltaTime)
        {
            float back = Mathf.Min(1f, t / 1.5f);
            customHeadPos = start + outw * (back * R * 2.2f + t * 6f) + Vector3.down * (0.5f * 32f * t * t);
            headPitch = 35f + t * 70f;
            headShake = 0.4f;
            danger = Mathf.Lerp(startDanger, customHeadPos.y - 10f, Mathf.Clamp01(t * 1.5f));
            armBottom = customHeadPos.y - R * 1.5f;
            spot.transform.rotation = Quaternion.LookRotation(head.position - spot.transform.position);
            fc.transform.position = Vector3.Lerp(fc.transform.position, camPos + Vector3.down * Mathf.Min(t * 25f, tower.TopY * 0.6f), Time.deltaTime * 1.5f);
            fc.transform.rotation = Quaternion.Slerp(fc.transform.rotation, Quaternion.LookRotation(head.position - fc.transform.position), Time.deltaTime * 4f);
            if (!splashed && customHeadPos.y < 2f)
            {
                splashed = true;
                Vector3 sp = new Vector3(customHeadPos.x, 0f, customHeadPos.z);
                for (int i = 0; i < 6; i++) SeaMine.Splash(sp + Random.insideUnitSphere * R);
                Play("mine_blast", 1f, 0.3f);
                Play("hull_crash", 1f, 0.35f);
            }
            if (splashed) fc.transform.position += Random.insideUnitSphere * 0.4f;
            if (customHeadPos.y < -R * 3f) break;
            yield return null;
        }
        SetVisible(false);
        rumble.volume = 0f;
        CheckpointManager.ShowToast("THE KRAKEN IS DEFEATED!", "");
        yield return new WaitForSeconds(1.2f);

        if (FindObjectOfType<Zipline>() != null)
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f) { flash = t; yield return null; }
            Destroy(cg);
            Destroy(sl);
            foreach (Canvas cv in hidden) if (cv != null) cv.enabled = true;
            hidden.Clear();
            Physics.SyncTransforms();
            player.enabled = true;
            if (player.Body != null) player.Body.enabled = true;
            StartCoroutine(BoatRower.AimCamera(SafeYaw()));
            Defeated = true;
            CheckpointManager.Reach(defeatedOrder, SceneManager.GetActiveScene().name, player.transform.position + Vector3.up * 0.3f, player.transform.eulerAngles.y);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f) { flash = 1f - t; yield return null; }
            flash = 0f;
            CheckpointManager.ShowToast("THE SEA IS CALM... FOR NOW", "FIND THE ZIPLINE ON THE GALLERY");
            yield break;
        }

        PlayerPrefs.SetInt("oc_level_reached", Mathf.Max(PlayerPrefs.GetInt("oc_level_reached", 2), 4));
        PlayerPrefs.Save();
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
        {
            if (beamGo != null) beamGo.transform.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
            flash = t;
            yield return null;
        }
        flash = 1f;
        bigText = "LEVEL 3 COMPLETE";
        bool has = !string.IsNullOrEmpty(nextScene) && Application.CanStreamedLevelBeLoaded(nextScene);
        smallText = has ? nextScene.ToUpper() : "LEVEL 4 - COMING SOON";
        for (float t = 0f; t < 3f; t += Time.deltaTime)
        {
            bigAlpha = Mathf.Clamp01(t / 0.6f);
            yield return null;
        }
        foreach (Canvas cv in hidden) if (cv != null) cv.enabled = true;
        hidden.Clear();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;
        CheckpointManager.Clear();
        if (has) SceneManager.LoadScene(nextScene);
        else SceneManager.LoadScene(0);
    }

    void LightLamp()
    {
        GameObject beamGo = tower.Beam();
        if (beamGo != null) beamGo.SetActive(true);
        Material lm = tower.LampMaterial();
        if (lm != null) lm.SetColor("_Emission", new Color(1f, 0.9f, 0.6f) * 5f);
        GameObject lg = new GameObject("Lamp Light");
        lg.transform.position = Axis + Vector3.up * (tower.TopY + 3f);
        Light l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 160f;
        l.intensity = 8f;
        l.color = new Color(1f, 0.9f, 0.65f);
    }

    void Play(string clip, float vol, float pitch)
    {
        AudioClip c = SoundBank.Load(clip);
        if (c == null) return;
        GameObject g = new GameObject("Kraken Sfx");
        AudioSource a = g.AddComponent<AudioSource>();
        a.spatialBlend = 0f;
        a.pitch = pitch;
        a.volume = vol;
        a.clip = c;
        a.Play();
        Destroy(g, c.length / Mathf.Max(0.1f, pitch) + 0.2f);
    }

    GUIStyle Text(int size, Color c)
    {
        GUIStyle s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
        if (font != null) s.font = font;
        s.normal.textColor = c;
        return s;
    }

    void Shadow(Rect r, string text, GUIStyle s, float a)
    {
        Color keep = s.normal.textColor;
        s.normal.textColor = new Color(0f, 0f, 0f, a * 0.8f);
        for (int x = -2; x <= 2; x += 2)
            for (int y = -2; y <= 2; y += 2)
                if (x != 0 || y != 0) GUI.Label(new Rect(r.x + x, r.y + y, r.width, r.height), text, s);
        s.normal.textColor = keep;
        GUI.Label(r, text, s);
    }

    void Box(float x, float y, float w, float h, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(new Rect(x, y, w, h), KeyDoorBoot.White);
        GUI.color = Color.white;
    }

    void OnGUI()
    {
        float W = Screen.width, H = Screen.height;
        GUI.depth = -110;
        GUI.color = Color.white;
        if (bars > 0f)
        {
            Box(0, 0, W, H * 0.11f * bars, Color.black);
            Box(0, H - H * 0.11f * bars, W, H * 0.11f * bars, Color.black);
        }
        if (titleAlpha > 0f && !string.IsNullOrEmpty(title))
        {
            float a = Mathf.Clamp01(titleAlpha);
            Shadow(new Rect(0, H * 0.13f, W, H * 0.12f), title, Text(Mathf.RoundToInt(H * 0.1f), new Color(1f, 0.25f, 0.2f, a)), a);
            Shadow(new Rect(0, H * 0.25f, W, H * 0.05f), subtitle, Text(Mathf.RoundToInt(H * 0.032f), new Color(1f, 0.9f, 0.8f, a)), a);
        }
        if (captionAlpha > 0f && !string.IsNullOrEmpty(caption))
        {
            float a = Mathf.Clamp01(captionAlpha);
            GUIStyle s = Text(Mathf.RoundToInt(H * 0.034f), new Color(1f, 1f, 1f, a));
            Vector2 z = s.CalcSize(new GUIContent(caption));
            Box(W * 0.5f - z.x * 0.5f - 26f, H * 0.78f - 8f, z.x + 52f, z.y + 16f, new Color(0f, 0.05f, 0.1f, a * 0.55f));
            Shadow(new Rect(0, H * 0.78f, W, z.y), caption, s, a);
        }
        if (state == State.Chase || state == State.Grace)
        {
            float gap = Feet() - danger;
            float close = Mathf.Clamp01(Mathf.InverseLerp(10f, 2f, gap));
            if (close > 0f)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (6f + close * 8f));
                float edge = H * 0.18f;
                Color c = new Color(0.7f, 0f, 0.05f, close * (0.25f + 0.2f * pulse));
                Box(0, 0, W, edge * 0.5f, c);
                Box(0, H - edge, W, edge, c);
                Box(0, 0, edge * 0.5f, H, c);
                Box(W - edge * 0.5f, 0, edge * 0.5f, H, c);
            }
            GUIStyle s = Text(Mathf.RoundToInt(H * 0.03f), Color.Lerp(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.2f, 0.15f), close));
            Shadow(new Rect(0, H * 0.13f, W, H * 0.04f), "TENTACLES  " + Mathf.Max(0, Mathf.RoundToInt(gap)) + " M BELOW", s, 1f);
            float k = Mathf.Clamp01((Feet() - tower.balconyY) / tower.climbHeight);
            float bw = W * 0.22f;
            Box(W * 0.5f - bw * 0.5f, H * 0.175f, bw, H * 0.01f, new Color(0f, 0f, 0f, 0.5f));
            Box(W * 0.5f - bw * 0.5f, H * 0.175f, bw * k, H * 0.01f, new Color(1f, 0.85f, 0.35f, 0.95f));
        }
        if (state == State.Finale)
        {
            float k = Mathf.Clamp01(finaleT / finaleTime);
            float bw = W * 0.3f, bx = W * 0.5f - bw * 0.5f, by = H * 0.13f;
            Shadow(new Rect(0, by - H * 0.045f, W, H * 0.04f), "THE KRAKEN IS CLIMBING!", Text(Mathf.RoundToInt(H * 0.028f), new Color(1f, 0.3f, 0.2f)), 1f);
            Box(bx, by, bw, H * 0.014f, new Color(0f, 0f, 0f, 0.55f));
            Box(bx, by, bw * k, H * 0.014f, new Color(0.85f, 0.1f, 0.1f, 0.6f + 0.4f * Mathf.Sin(Time.time * (4f + k * 10f))));
            float cw = W * 0.12f, chh = H * 0.085f, gapx = W * 0.012f;
            float cx0 = W * 0.5f - (cw * 3f + gapx * 2f) * 0.5f, cy = by + H * 0.035f;
            for (int i = 0; i < pylons.Count; i++)
            {
                PowerGenerator g = pylons[i];
                float x = cx0 + i * (cw + gapx);
                Color stc = g.fixedUp ? new Color(0.25f, 1f, 0.45f) : g.working ? new Color(0.35f, 0.85f, 1f) : new Color(1f, 0.25f, 0.15f);
                Box(x, cy, cw, chh, new Color(0.02f, 0.04f, 0.07f, 0.72f));
                Box(x, cy, cw, 3f, stc);
                Box(x, cy + chh - 2f, cw, 2f, new Color(stc.r, stc.g, stc.b, 0.4f));
                Shadow(new Rect(x + 8f, cy + 6f, cw - 16f, chh * 0.3f), g.label, Text(Mathf.RoundToInt(H * 0.02f), new Color(0.85f, 0.9f, 1f)), 0.8f);
                GUIStyle pct = Text(Mathf.RoundToInt(H * 0.026f), stc);
                pct.alignment = TextAnchor.MiddleRight;
                Shadow(new Rect(x + 8f, cy + 6f, cw - 16f, chh * 0.3f), g.Percent + "%", pct, 0.8f);
                int segs = 10;
                float sw = (cw - 16f - (segs - 1) * 3f) / segs;
                float sy = cy + chh * 0.48f, shh = chh * 0.32f;
                int lit = Mathf.CeilToInt(g.progress * segs - 0.001f);
                for (int k2 = 0; k2 < segs; k2++)
                {
                    Color sc = k2 < lit ? (g.fixedUp ? new Color(0.25f, 1f, 0.45f) : Color.Lerp(new Color(1f, 0.55f, 0.1f), new Color(0.3f, 0.85f, 1f), k2 / 9f)) : new Color(0.12f, 0.14f, 0.18f, 0.9f);
                    if (g.working && k2 == lit - 1) sc *= 0.6f + 0.4f * Mathf.Sin(Time.time * 12f);
                    sc.a = 1f;
                    Box(x + 8f + k2 * (sw + 3f), sy, sw, shh, sc);
                }
                Camera cam0 = Camera.main;
                if (cam0 != null)
                {
                    Vector3 sp = cam0.WorldToScreenPoint(g.transform.position + Vector3.up * 2.6f);
                    if (sp.z > 0f && sp.z < 40f)
                    {
                        float lx = sp.x, ly = H - sp.y;
                        GUIStyle ws = Text(Mathf.RoundToInt(H * 0.024f), stc);
                        string tag = g.fixedUp ? g.label + "  ONLINE" : g.label + "  " + g.Percent + "%";
                        Vector2 z2 = ws.CalcSize(new GUIContent(tag));
                        Box(lx - z2.x * 0.5f - 10f, ly - z2.y * 0.5f - 4f, z2.x + 20f, z2.y + 8f, new Color(0.02f, 0.04f, 0.07f, 0.6f));
                        Box(lx - z2.x * 0.5f - 10f, ly + z2.y * 0.5f + 2f, (z2.x + 20f) * (g.fixedUp ? 1f : g.progress), 3f, stc);
                        Shadow(new Rect(lx - 200f, ly - z2.y * 0.5f, 400f, z2.y), tag, ws, 0.7f);
                    }
                }
            }
            Shadow(new Rect(0, cy + chh + 4f, W, H * 0.035f), "POWER  " + fixedCount + " / 3", Text(Mathf.RoundToInt(H * 0.026f), new Color(0.5f, 0.9f, 1f)), 1f);
            if (!string.IsNullOrEmpty(prompt))
            {
                float pa = 0.75f + 0.25f * Mathf.Sin(Time.time * 5f);
                GUIStyle ps = Text(Mathf.RoundToInt(H * 0.04f), new Color(1f, 0.85f, 0.25f, pa));
                Vector2 z = ps.CalcSize(new GUIContent(prompt));
                Box(W * 0.5f - z.x * 0.5f - 24f, H * 0.68f - 6f, z.x + 48f, z.y + 12f, new Color(0f, 0.05f, 0.1f, 0.6f));
                Shadow(new Rect(0, H * 0.68f, W, z.y), prompt, ps, pa);
            }
            if (repairing && working != null)
            {
                float pw = W * 0.2f;
                Box(W * 0.5f - pw * 0.5f, H * 0.62f, pw, H * 0.016f, new Color(0f, 0f, 0f, 0.6f));
                Box(W * 0.5f - pw * 0.5f, H * 0.62f, pw * working.progress, H * 0.016f, new Color(0.35f, 0.8f, 1f, 1f));
                Shadow(new Rect(0, H * 0.57f, W, H * 0.04f), "REPAIRING...", Text(Mathf.RoundToInt(H * 0.03f), Color.white), 1f);
            }
        }
        if (flash > 0f) Box(0, 0, W, H, new Color(flashColor.r, flashColor.g, flashColor.b, Mathf.Clamp01(flash)));
        if (bigAlpha > 0f)
        {
            Shadow(new Rect(0, H * 0.4f, W, H * 0.1f), bigText, Text(Mathf.RoundToInt(H * 0.08f), new Color(0.95f, 0.6f, 0.1f, bigAlpha)), bigAlpha * 0.4f);
            Shadow(new Rect(0, H * 0.51f, W, H * 0.05f), smallText, Text(Mathf.RoundToInt(H * 0.032f), new Color(0.3f, 0.2f, 0.1f, bigAlpha)), 0f);
        }
    }

    class Tube
    {
        public GameObject go;
        readonly Mesh mesh;
        readonly Vector3[] v;
        readonly Color[] c;
        readonly int S, R;

        public Tube(string name, Transform parent, Material m, int segments, int sides)
        {
            S = segments;
            R = sides;
            go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            v = new Vector3[(S + 1) * R + 1];
            c = new Color[v.Length];
            int[] t = new int[S * R * 6 + R * 3];
            int n = 0;
            for (int i = 0; i < S; i++)
                for (int k = 0; k < R; k++)
                {
                    int k2 = (k + 1) % R;
                    int a = i * R + k, b = i * R + k2, d = (i + 1) * R + k2, e = (i + 1) * R + k;
                    t[n++] = a; t[n++] = d; t[n++] = e;
                    t[n++] = a; t[n++] = b; t[n++] = d;
                }
            int tip = v.Length - 1;
            for (int k = 0; k < R; k++)
            {
                t[n++] = S * R + k;
                t[n++] = S * R + (k + 1) % R;
                t[n++] = tip;
            }
            mesh.vertices = v;
            mesh.triangles = t;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
        }

        public void Set(System.Func<float, Vector3> path, System.Func<float, float> thick, Vector3 axis)
        {
            Color top = new Color(0.42f, 0.07f, 0.11f, 0f);
            Color under = new Color(0.9f, 0.5f, 0.5f, 0f);
            Color sucker = new Color(1f, 0.78f, 0.72f, 0f);
            Vector3 prevN = Vector3.up;
            for (int i = 0; i <= S; i++)
            {
                float s = i / (float)S;
                Vector3 p = path(s);
                Vector3 tg = path(Mathf.Min(1f, s + 1f / S)) - path(Mathf.Max(0f, s - 1f / S));
                if (tg.sqrMagnitude < 1e-6f) tg = Vector3.up;
                tg.Normalize();
                Vector3 inward = axis - p;
                inward.y = 0f;
                if (inward.sqrMagnitude < 1e-4f) inward = prevN;
                Vector3 nrm = Vector3.ProjectOnPlane(inward, tg);
                if (nrm.sqrMagnitude < 1e-4f) nrm = Vector3.ProjectOnPlane(prevN, tg);
                nrm.Normalize();
                prevN = nrm;
                Vector3 bin = Vector3.Cross(tg, nrm);
                float r = thick(s);
                for (int k = 0; k < R; k++)
                {
                    float a = k / (float)R * Mathf.PI * 2f;
                    Vector3 dir = nrm * Mathf.Cos(a) + bin * Mathf.Sin(a);
                    v[i * R + k] = p + dir * r;
                    bool inside = Mathf.Cos(a) > 0.35f;
                    c[i * R + k] = inside ? ((i % 3 == 0) ? sucker : under) : top * (0.85f + 0.15f * Mathf.Sin(i * 0.7f));
                }
            }
            v[v.Length - 1] = path(1f) + (path(1f) - path(1f - 1f / S)).normalized * thick(1f) * 1.5f;
            c[c.Length - 1] = top;
            mesh.vertices = v;
            mesh.colors = c;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
}
