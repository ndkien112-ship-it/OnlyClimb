using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class HermitKing : MonoBehaviour
{
    public float bodyHeight = 18f;
    public float upperArm = 30f;
    public float foreArm = 34f;
    public float palmLength = 10f;
    public float thigh = 17f;
    public float shin = 22f;
    public float shellLength = 46f;
    public Vector2 scavengeTime = new Vector2(5f, 8f);
    public Vector2 finaleScavenge = new Vector2(4f, 6f);
    public float turnTime = 1.6f;
    public Vector2 watchTime = new Vector2(3.5f, 5f);
    public float spotDelay = 0.3f;
    public float lockTime = 1.1f;
    public float cutTime = 6f;
    public float slamRadius = 3.8f;
    public int nestOrder = 450;
    public int endingOrder = 460;
    public string nextScene = "Level 4";
    public bool alwaysIntro = false;

    enum State { Hidden, Intro, Hunt, Grab, Finale, Crushed, Portal, Won }
    enum Phase { Scavenge, Turning, Watching, Locking, Attacking }
    State state = State.Hidden;
    Phase phase = Phase.Scavenge;
    bool busy;

    class Leg
    {
        public Transform upper, lower;
        public Vector3 hip, rest, foot, from, to;
        public float stepT = 1f;
        public int group;
        public float side;
    }

    class Claw
    {
        public Transform upper, fore, palm, finger;
        public Vector3 shoulder, rest, target;
        public bool manual;
        public float open, side;
    }

    ShipGraveyard yard;
    PlayerController player;
    Material mat, glow, eyeMat;
    Transform root, body, mouthL, mouthR, eyeL, eyeR;
    readonly List<Leg> legs = new List<Leg>();
    readonly List<Claw> claws = new List<Claw>();
    Vector3 center, homeDir, nest, spot;
    float yaw, rise, pitch, roll, sink, spread;
    float cut, phaseTimer, seenTime, lostTime, noise, digTimer, airTime;
    bool hiddenNow = true, movingNow, landedNow, cuttingNow, wasGrounded = true, everHidden;
    Vector3 lastPos;
    BubbleStorm bubbles;
    bool wasTrapped;
    LineRenderer beam;
    Font font;
    Camera cine;
    float bars, titleAlpha, flash, bigAlpha, alertAlpha;
    Color flashColor = Color.white;
    string title, subtitle, bigText, smallText, alertText, alertSub;
    string prompt;
    Transform mast, rope, portal;
    Vector3 mastPivot, cleat;
    float mastLen, mastAngle = 8f;
    static bool introSeen;

    Vector3 Flat(Vector3 v) { v.y = 0f; return v; }


    float Ground(Vector3 p)
    {
        return Mathf.Max(yard.GroundY(p), -2f);
    }

    float Feet()
    {
        return player.Body != null && player.Body.enabled ? player.Body.bounds.min.y : player.transform.position.y;
    }

    void Start()
    {
        yard = GetComponent<ShipGraveyard>();
        player = FindObjectOfType<PlayerController>();
        if (yard == null || player == null || yard.nodePoints.Count < 2) { enabled = false; return; }
        Level3Intro li = FindObjectOfType<Level3Intro>();
        if (li != null) font = li.titleFont;
        center = transform.position;
        center.y = 0f;
        nest = yard.NestPoint;
        homeDir = yard.HomeDir;
        spot = yard.CrabSpot;
        Shader vc = Shader.Find("OnlyClimb/VertexColor");
        mat = new Material(vc != null ? vc : Shader.Find("Standard"));
        mat.SetFloat("_Glossiness", 0.45f);
        mat.SetColor("_Emission", Color.black);
        glow = new Material(Shader.Find("Sprites/Default"));
        eyeMat = new Material(glow);
        BuildCrab();
        BuildMast();
        BuildBeam();
        bubbles = GetComponent<BubbleStorm>();
        if (bubbles == null) bubbles = gameObject.AddComponent<BubbleStorm>();
        bubbles.Setup(yard, player);
        ClearView();
        yaw = YawTo(spot + homeDir * 10f);
        rise = 0f;
        PlaceBody(true);
        root.gameObject.SetActive(false);
        lastPos = player.transform.position;

        int order = CheckpointManager.CurrentOrder;
        if (order >= endingOrder)
        {
            StartCoroutine(RetryEnding());
        }
        else if (order >= nestOrder)
        {
            Wake();
            BeginFinale(false);
        }
        else if (order >= yard.firstRestOrder || (order >= 401 && introSeen && !alwaysIntro)) Wake();
        if (order < endingOrder) StartCoroutine(PrepareEnding());
    }

    IEnumerator PrepareEnding()
    {
        yield return new WaitForSeconds(3f);
        if (GetComponent<DolphinEnding>() != null) yield break;
        DolphinEnding de = gameObject.AddComponent<DolphinEnding>();
        de.Prepare(this, yard);
    }

    IEnumerator RetryEnding()
    {
        state = State.Portal;
        if (rope != null) rope.gameObject.SetActive(false);
        SetMast(84f);
        yield return null;
        yield return null;
        DolphinEnding de = GetComponent<DolphinEnding>();
        if (de == null) de = gameObject.AddComponent<DolphinEnding>();
        yield return StartCoroutine(de.Run(this, yard, player, null, true));
    }

    public void SaveEndingCheckpoint()
    {
        CheckpointManager.Reach(endingOrder, SceneManager.GetActiveScene().name, nest + Vector3.up * 0.3f - homeDir * 2f, Mathf.Atan2(homeDir.x, homeDir.z) * Mathf.Rad2Deg);
    }

    void Wake()
    {
        root.gameObject.SetActive(true);
        rise = 1f;
        state = State.Hunt;
        StartScavenge(4f);
        PlaceBody(true);
    }

    void BuildBeam()
    {
        GameObject g = new GameObject("Sight Beam");
        g.transform.SetParent(transform, false);
        beam = g.AddComponent<LineRenderer>();
        beam.material = new Material(glow);
        beam.positionCount = 2;
        beam.startWidth = 0.5f;
        beam.endWidth = 0.12f;
        beam.startColor = new Color(1f, 0.1f, 0.05f, 0.9f);
        beam.endColor = new Color(1f, 0.2f, 0.1f, 0.6f);
        beam.useWorldSpace = true;
        beam.enabled = false;
    }

    void ClearView()
    {
        Transform w = yard.transform.Find("Wrecks");
        if (w == null) return;
        foreach (Transform t in w)
        {
            Renderer r = t.GetComponentInChildren<Renderer>();
            if (r != null && Flat(r.bounds.center - spot).magnitude < 34f) t.gameObject.SetActive(false);
        }
    }

    float YawTo(Vector3 p)
    {
        Vector3 d = Flat(p - spot);
        if (d.sqrMagnitude < 0.01f) return yaw;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    void Turn(float target, float speed, float dt)
    {
        yaw = Mathf.MoveTowardsAngle(yaw, target, speed * dt);
    }

    void PlaceBody(bool snapFeet)
    {
        Vector3 p = spot;
        float g = Ground(p);
        p.y = Mathf.Lerp(g - 40f, g + bodyHeight, rise) + Mathf.Sin(Time.time * 0.9f) * 0.6f * rise - sink;
        body.position = p;
        Quaternion want = Quaternion.Euler(-pitch, yaw, roll);
        body.rotation = snapFeet ? want : Quaternion.Slerp(body.rotation, want, Time.deltaTime * 6f);
        if (snapFeet)
            foreach (Leg l in legs)
            {
                l.foot = FootRest(l);
                l.stepT = 1f;
            }
    }

    Mesh Seg(float len, float r0, float r1, Color top, Color bottom, Color tip, int spikes)
    {
        SeaMesh m = new SeaMesh();
        int rings = 7, sides = 10;
        Vector3[][] rr = new Vector3[rings + 1][];
        for (int i = 0; i <= rings; i++)
        {
            float t = i / (float)rings;
            float r = Mathf.Lerp(r0, r1, t) * (1f + 0.18f * Mathf.Sin(t * Mathf.PI));
            rr[i] = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float a = k / (float)sides * Mathf.PI * 2f;
                rr[i][k] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.9f, t * len);
            }
        }
        m.Loft(rr, (i, k) =>
        {
            float a = (k + 0.5f) / sides * Mathf.PI * 2f;
            Color c = Color.Lerp(bottom, top, Mathf.Clamp01(Mathf.Sin(a) * 0.5f + 0.6f));
            if (i >= rings - 1) c = Color.Lerp(c, tip, 0.7f);
            return c;
        }, true, true);
        m.Blob(Vector3.zero, Vector3.one * r0 * 1.15f, top, bottom, 10, 6);
        for (int s = 0; s < spikes; s++)
        {
            float t = (s + 0.5f) / spikes;
            float r = Mathf.Lerp(r0, r1, t) * 1.05f;
            Vector3 b = new Vector3(0f, r * 0.85f, t * len);
            m.Fin(b - Vector3.forward * r * 0.4f, b + Vector3.forward * r * 0.4f, b + new Vector3(0f, r * 0.9f, r * 0.5f), r * 0.12f, Vector3.right, tip);
        }
        return m.Build("Crab Segment");
    }

    Transform Piece(string name, Mesh m, Transform parent)
    {
        GameObject g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(parent, false);
        g.GetComponent<MeshFilter>().sharedMesh = m;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return g.transform;
    }

    static readonly Color Shell = new Color(0.72f, 0.2f, 0.1f);
    static readonly Color Belly = new Color(0.96f, 0.68f, 0.48f);
    static readonly Color Dark = new Color(0.16f, 0.07f, 0.05f);

    void BuildCrab()
    {
        root = new GameObject("Hermit King").transform;
        root.SetParent(transform, false);
        body = new GameObject("Body").transform;
        body.SetParent(root, false);

        SeaMesh m = new SeaMesh();
        m.Blob(new Vector3(0f, 0f, 4f), new Vector3(11f, 6.5f, 9.5f), Shell, Belly, 18, 10, 0.12f, 3);
        m.Blob(new Vector3(0f, 1.5f, -7f), new Vector3(8.5f, 7.5f, 9f), new Color(0.92f, 0.55f, 0.42f), new Color(0.8f, 0.45f, 0.35f), 14, 8, 0.15f, 7);
        for (int i = 0; i < 9; i++)
        {
            float x = (i - 4) * 2.2f;
            Vector3 b = new Vector3(x, 4.8f - Mathf.Abs(x) * 0.12f, 11f - Mathf.Abs(x) * 0.25f);
            m.Fin(b - Vector3.right * 0.7f, b + Vector3.right * 0.7f, b + new Vector3(x * 0.08f, 2.4f, 1.8f), 0.25f, Vector3.forward, Dark);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 b = new Vector3(s * (9.5f + i * 0.3f), 2.5f, 8f - i * 4f);
                m.Fin(b - Vector3.forward * 0.8f, b + Vector3.forward * 0.8f, b + new Vector3(s * 2.5f, 1.5f, 0.5f), 0.25f, Vector3.up, Dark);
            }
            Vector3 st = new Vector3(s * 3f, 4.5f, 11f);
            Vector3 top = new Vector3(s * 4.5f, 11f, 14f);
            m.Fin(st - Vector3.right * 0.6f, st + Vector3.right * 0.6f, top, 0.5f, Vector3.forward, Shell);
            m.Fin(st - Vector3.forward * 0.6f, st + Vector3.forward * 0.6f, top, 0.5f, Vector3.right, Shell);
            Vector3 an = new Vector3(s * 1.5f, 3f, 12.5f);
            m.Fin(an, an + Vector3.right * 0.3f * s, an + new Vector3(s * 12f, 16f, 22f), 0.08f, Vector3.forward, Dark);
        }
        Piece("Carapace", m.Build("Carapace"), body);

        for (int s = -1; s <= 1; s += 2)
        {
            SeaMesh e = new SeaMesh();
            e.Blob(Vector3.zero, new Vector3(1.8f, 2.1f, 1.8f), new Color(0.05f, 0.05f, 0.06f), new Color(0.1f, 0.08f, 0.08f), 14, 8);
            Transform eye = Piece(s < 0 ? "Eye L" : "Eye R", e.Build("Eye"), body);
            eye.localPosition = new Vector3(s * 4.5f, 11.8f, 14f);
            SeaMesh gm = new SeaMesh();
            gm.Blob(new Vector3(0f, 0.3f, 1.55f), new Vector3(0.8f, 0.45f, 0.3f), new Color(1f, 0.85f, 0.1f, 1f), new Color(1f, 0.4f, 0.05f, 1f), 10, 5);
            gm.Blob(new Vector3(0f, 0.3f, 1.75f), new Vector3(0.55f, 0.12f, 0.1f), new Color(0.05f, 0f, 0f, 1f), new Color(0.05f, 0f, 0f, 1f), 8, 4);
            GameObject g = new GameObject("Glint", typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(eye, false);
            g.GetComponent<MeshFilter>().sharedMesh = gm.Build("Eye Glow");
            g.GetComponent<MeshRenderer>().sharedMaterial = eyeMat;
            if (s < 0) eyeL = eye; else eyeR = eye;

            SeaMesh mm = new SeaMesh();
            mm.Fin(Vector3.zero, new Vector3(0f, -0.8f, 0.5f), new Vector3(-s * 2.6f, -2.6f, 2.2f), 0.4f, Vector3.forward, Dark);
            mm.Fin(new Vector3(0f, -0.6f, 0.4f), new Vector3(0f, -1.2f, 0.6f), new Vector3(-s * 1.8f, -3.2f, 2.8f), 0.3f, Vector3.forward, new Color(0.85f, 0.8f, 0.7f));
            Transform mouth = Piece("Mandible", mm.Build("Mandible"), body);
            mouth.localPosition = new Vector3(s * 2.2f, -0.5f, 12.5f);
            if (s < 0) mouthL = mouth; else mouthR = mouth;
        }

        BuildShell();

        float[] zs = { 7f, 2.5f, -2f, -6.5f };
        float[] fz = { 22f, 8f, -6f, -18f };
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 4; i++)
            {
                Leg l = new Leg();
                l.side = s;
                l.hip = new Vector3(s * 8.5f, -1f, zs[i]);
                l.rest = new Vector3(s * (30f - Mathf.Abs(i - 1.5f) * 2f), 0f, fz[i]);
                l.group = (i + (s > 0 ? 1 : 0)) % 2;
                l.upper = Piece("Leg Upper", Seg(thigh, 1.9f, 1.4f, Shell, Belly, Shell * 0.8f, 2), root);
                l.lower = Piece("Leg Lower", Seg(shin, 1.4f, 0.25f, Shell, Belly, Dark, 2), root);
                legs.Add(l);
            }

        for (int s = -1; s <= 1; s += 2)
        {
            Claw c = new Claw();
            c.side = s;
            float k = s > 0 ? 1f : 0.85f;
            c.shoulder = new Vector3(s * 7f, -1f, 10f);
            c.rest = new Vector3(s * 13f, -9f, 32f);
            c.upper = Piece("Claw Upper", Seg(upperArm, 2.8f * k, 2.4f * k, Shell, Belly, Shell * 0.8f, 3), root);
            c.fore = Piece("Claw Fore", Seg(foreArm, 2.6f * k, 3.2f * k, Shell, Belly, Shell, 4), root);
            SeaMesh pm = new SeaMesh();
            float pl = palmLength * k;
            Vector3[][] rr = new Vector3[7][];
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                float r = Mathf.Lerp(3.4f, 3.9f, Mathf.Sin(t * Mathf.PI)) * k * (i == 6 ? 0.8f : 1f);
                rr[i] = new Vector3[12];
                for (int j = 0; j < 12; j++)
                {
                    float a = j / 12f * Mathf.PI * 2f;
                    rr[i][j] = new Vector3(Mathf.Cos(a) * r * 0.85f, Mathf.Sin(a) * r, t * pl);
                }
            }
            pm.Loft(rr, (i, j) => Color.Lerp(Belly, Shell, Mathf.Clamp01(Mathf.Sin((j + 0.5f) / 12f * Mathf.PI * 2f) * 0.5f + 0.6f)), true, true);
            for (int b = 0; b < 6; b++)
            {
                Vector3 bp = new Vector3(((b % 3) - 1) * 1.6f * k, 3.4f * k, (1.5f + (b / 3) * 4f) * k);
                pm.Fin(bp - Vector3.forward * 0.6f, bp + Vector3.forward * 0.6f, bp + new Vector3(0f, 1.6f, 0.8f) * k, 0.2f, Vector3.right, Dark);
            }
            Vector3 f0 = new Vector3(0f, -1.6f * k, pl - 0.5f);
            Vector3[][] fr = Finger(f0, 1.6f * k, 9.5f * k, -1f);
            pm.Loft(fr, (i, j) => i >= fr.Length - 3 ? Dark : Color.Lerp(Belly, Shell, 0.5f), false, true);
            for (int tt = 1; tt < 5; tt++)
            {
                Vector3 tp = Vector3.Lerp(fr[tt * 2][0], fr[tt * 2][0], 0.5f) + Vector3.up * 1.2f * k;
                pm.Fin(tp - Vector3.forward * 0.4f, tp + Vector3.forward * 0.4f, tp + Vector3.up * 0.9f * k, 0.15f, Vector3.right, new Color(0.92f, 0.88f, 0.78f));
            }
            c.palm = Piece("Claw Palm", pm.Build("Claw Palm"), root);
            SeaMesh fm = new SeaMesh();
            Vector3[][] mr = Finger(Vector3.zero, 1.4f * k, 9f * k, 1f);
            fm.Loft(mr, (i, j) => i >= mr.Length - 3 ? Dark : Shell, true, true);
            for (int tt = 1; tt < 5; tt++)
            {
                Vector3 tp = mr[tt * 2][0] - Vector3.up * 1.1f * k;
                fm.Fin(tp - Vector3.forward * 0.4f, tp + Vector3.forward * 0.4f, tp - Vector3.up * 0.9f * k, 0.15f, Vector3.right, new Color(0.92f, 0.88f, 0.78f));
            }
            c.finger = Piece("Claw Finger", fm.Build("Claw Finger"), c.palm);
            c.finger.localPosition = new Vector3(0f, 1.8f * k, pl - 0.5f);
            claws.Add(c);
        }
    }

    Vector3[][] Finger(Vector3 b, float r0, float len, float curl)
    {
        int n = 10, sides = 8;
        Vector3[][] rr = new Vector3[n + 1][];
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            float r = Mathf.Lerp(r0, 0.12f, t * t);
            Vector3 c = b + new Vector3(0f, curl * (-Mathf.Sin(t * Mathf.PI * 0.5f) * len * 0.15f + t * len * 0.05f), t * len);
            rr[i] = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float a = k / (float)sides * Mathf.PI * 2f;
                rr[i][k] = c + new Vector3(Mathf.Cos(a) * r * 0.8f, Mathf.Sin(a) * r, 0f);
            }
        }
        return rr;
    }

    void BuildShell()
    {
        SeaShipList list = Resources.Load<SeaShipList>("SeaShips");
        GameObject prefab = null;
        if (list != null && list.ships != null)
            foreach (GameObject g in list.ships) if (g != null) { prefab = g; break; }
        if (prefab != null)
        {
            GameObject s = Instantiate(prefab, body);
            s.name = "Wreck Shell";
            foreach (Collider c in s.GetComponentsInChildren<Collider>()) Destroy(c);
            s.transform.localRotation = Quaternion.Euler(-48f, 180f, 18f);
            s.transform.localScale = Vector3.one;
            Bounds b = LocalBounds(s);
            float len = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (len > 0.01f) s.transform.localScale = Vector3.one * (shellLength / len);
            b = LocalBounds(s);
            s.transform.localPosition += new Vector3(0f, 14f, -14f) - b.center;
            return;
        }
        SeaMesh m = new SeaMesh();
        int rings = 40, sides = 14;
        Vector3[][] rr = new Vector3[rings + 1][];
        for (int i = 0; i <= rings; i++)
        {
            float t = i / (float)rings;
            float a = t * Mathf.PI * 3f;
            float r = Mathf.Lerp(13f, 1f, t);
            Vector3 c = new Vector3(Mathf.Cos(a) * r * 0.5f, 6f + t * 26f, -10f - Mathf.Sin(a) * r * 0.5f - t * 8f);
            rr[i] = new Vector3[sides];
            for (int k = 0; k < sides; k++)
            {
                float b = k / (float)sides * Mathf.PI * 2f;
                rr[i][k] = c + new Vector3(Mathf.Cos(b) * r, Mathf.Sin(b) * r * 0.7f, Mathf.Sin(b) * r * 0.5f);
            }
        }
        m.Loft(rr, (i, k) => Color.Lerp(new Color(0.55f, 0.5f, 0.42f), new Color(0.35f, 0.3f, 0.26f), (i % 4) / 3f), true, true);
        Piece("Shell", m.Build("Shell"), body);
    }

    Bounds LocalBounds(GameObject g)
    {
        Bounds b = new Bounds();
        bool has = false;
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
        {
            Bounds w = r.bounds;
            Vector3 c = body.InverseTransformPoint(w.center);
            Bounds lb = new Bounds(c, Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = w.center + Vector3.Scale(w.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                lb.Encapsulate(body.InverseTransformPoint(corner));
            }
            if (!has) { b = lb; has = true; }
            else b.Encapsulate(lb);
        }
        return b;
    }

    void BuildMast()
    {
        mastPivot = center + homeDir * 5.5f;
        mastPivot.y = Ground(mastPivot) - 1f;
        mastLen = nest.y + 12f - mastPivot.y;
        GameObject g = new GameObject("Falling Mast");
        g.transform.SetParent(transform, false);
        g.transform.position = mastPivot;
        mast = g.transform;
        SeaMesh m = new SeaMesh();
        Color wood = new Color(0.33f, 0.22f, 0.13f), dark = new Color(0.2f, 0.13f, 0.08f);
        int sides = 12;
        Vector3[][] rr = new Vector3[2][];
        for (int i = 0; i < 2; i++)
        {
            rr[i] = new Vector3[sides];
            float r = i == 0 ? 1.4f : 0.7f;
            for (int k = 0; k < sides; k++)
            {
                float a = k / (float)sides * Mathf.PI * 2f;
                rr[i][k] = new Vector3(Mathf.Cos(a) * r, i * mastLen, Mathf.Sin(a) * r);
            }
        }
        m.Loft(rr, (i, k) => k % 2 == 0 ? wood : wood * 0.9f, true, true);
        for (int i = 1; i < 6; i++)
            m.Box(new Vector3(-1.45f + i * 0.08f, mastLen * i / 6.5f, -1.45f + i * 0.08f), new Vector3(1.45f - i * 0.08f, mastLen * i / 6.5f + 0.4f, 1.45f - i * 0.08f), dark);
        m.Box(new Vector3(-9f, mastLen - 3f, -0.3f), new Vector3(9f, mastLen - 2.4f, 0.3f), dark);
        Transform t = Piece("Mast Mesh", m.Build("Falling Mast"), mast);
        t.localPosition = Vector3.zero;
        Vector3 side = Vector3.Cross(Vector3.up, homeDir);
        SetMast(mastAngle);

        cleat = center + homeDir * 3.2f + Vector3.up * (nest.y + 1f);
        SeaMesh rm = new SeaMesh();
        Color iron = new Color(0.22f, 0.22f, 0.24f);
        rm.Box(cleat - new Vector3(0.15f, 1f, 0.15f), cleat + new Vector3(0.15f, 0.2f, 0.15f), iron);
        rm.Box(cleat + new Vector3(-0.45f, 0.05f, -0.12f), cleat + new Vector3(0.45f, 0.25f, 0.12f), iron);
        Transform cl = Piece("Cleat", rm.Build("Cleat"), transform);
        cl.position = Vector3.zero;
        GameObject rg = new GameObject("Mast Rope");
        rg.transform.SetParent(transform, false);
        rope = rg.transform;
        SeaMesh ro = new SeaMesh();
        Vector3 tie = MastPoint(nest.y + 7f - mastPivot.y);
        Color hemp = new Color(0.86f, 0.72f, 0.45f);
        Vector3[][] rp = new Vector3[2][];
        Vector3 dir = (tie - cleat).normalized;
        Vector3 x = Vector3.Cross(dir, Vector3.up).normalized, y = Vector3.Cross(dir, x);
        for (int i = 0; i < 2; i++)
        {
            Vector3 p = i == 0 ? cleat + Vector3.up * 0.15f : tie;
            rp[i] = new Vector3[8];
            for (int k = 0; k < 8; k++)
            {
                float a = k / 8f * Mathf.PI * 2f;
                rp[i][k] = p + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * 0.16f;
            }
        }
        ro.Loft(rp, (i, k) => k % 2 == 0 ? hemp : hemp * 0.85f, true, true);
        ro.Fin(cleat + Vector3.up * 0.6f, cleat + Vector3.up * 0.3f, cleat + Vector3.up * 0.45f + Vector3.Cross(Vector3.up, homeDir) * 1.6f, 0.03f, Vector3.up, new Color(0.9f, 0.1f, 0.08f));
        Transform rt = Piece("Rope Mesh", ro.Build("Rope"), rope);
        rt.position = Vector3.zero;
    }

    Vector3 MastPoint(float along)
    {
        return mastPivot + mast.up * along;
    }

    void SetMast(float deg)
    {
        mastAngle = deg;
        Vector3 side = Vector3.Cross(Vector3.up, homeDir);
        mast.rotation = Quaternion.AngleAxis(deg, side) * Quaternion.LookRotation(side, Vector3.up);
    }

    Vector3 FootRest(Leg l)
    {
        Vector3 r = l.rest;
        r.x *= 1f + spread;
        Vector3 w = body.position + body.rotation * new Vector3(r.x, 0f, r.z) - Vector3.up * 0f;
        w = new Vector3(w.x, 0f, w.z);
        float g = Ground(w);
        w.y = rise < 0.99f ? Mathf.Min(g, body.position.y - 6f) : g;
        return w;
    }

    static Vector3 Knee(Vector3 a, Vector3 t, float l1, float l2, Vector3 hint, out Vector3 end)
    {
        Vector3 d = t - a;
        float dist = d.magnitude;
        Vector3 dir = dist > 0.001f ? d / dist : Vector3.down;
        dist = Mathf.Clamp(dist, Mathf.Abs(l1 - l2) + 0.01f, (l1 + l2) * 0.999f);
        end = a + dir * dist;
        float cos = (l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist);
        float along = l1 * cos;
        float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
        Vector3 perp = hint - dir * Vector3.Dot(hint, dir);
        if (perp.sqrMagnitude < 1e-4f) perp = Vector3.Cross(dir, Vector3.right);
        return a + dir * along + perp.normalized * h;
    }

    static void Aim(Transform t, Vector3 a, Vector3 b, Vector3 up)
    {
        t.position = a;
        Vector3 d = b - a;
        if (d.sqrMagnitude < 1e-4f) return;
        t.rotation = Quaternion.LookRotation(d, up);
    }

    void UpdateLegs(float dt)
    {
        bool[] stepping = new bool[2];
        foreach (Leg l in legs) if (l.stepT < 1f) stepping[l.group] = true;
        foreach (Leg l in legs)
        {
            Vector3 ideal = FootRest(l);
            if (l.stepT < 1f)
            {
                l.stepT = Mathf.Min(1f, l.stepT + dt / 0.42f);
                float s = Mathf.SmoothStep(0f, 1f, l.stepT);
                l.foot = Vector3.Lerp(l.from, ideal, s) + Vector3.up * Mathf.Sin(l.stepT * Mathf.PI) * 5f;
                if (l.stepT >= 1f && rise > 0.5f) Thud(l.foot);
            }
            else if (Flat(ideal - l.foot).magnitude > 7f && !stepping[1 - l.group])
            {
                l.from = l.foot;
                l.stepT = 0f;
                stepping[l.group] = true;
            }
            else if (rise < 0.99f) l.foot = ideal;
            Vector3 hip = body.TransformPoint(l.hip);
            Vector3 hint = Vector3.up * 2f + (body.rotation * Vector3.right) * l.side;
            Vector3 end;
            Vector3 knee = Knee(hip, l.foot, thigh, shin, hint, out end);
            Aim(l.upper, hip, knee, Vector3.up);
            Aim(l.lower, knee, end, Vector3.up);
        }
    }

    float thudTimer;
    void Thud(Vector3 p)
    {
        if (thudTimer > 0f) return;
        thudTimer = 0.25f;
        float d = Vector3.Distance(p, player.transform.position);
        if (d < 140f) Play("hull_crash", Mathf.Lerp(0.35f, 0.05f, d / 140f), 0.35f);
    }

    Vector3 ClawTip(Claw c)
    {
        return c.palm.position + c.palm.forward * (palmLength * (c.side > 0 ? 1f : 0.85f) + 6f);
    }

    void UpdateClaws(float dt)
    {
        foreach (Claw c in claws)
        {
            Vector3 sh = body.TransformPoint(c.shoulder);
            if (!c.manual)
            {
                Vector3 r = c.rest + new Vector3(0f, Mathf.Sin(Time.time * 1.3f + c.side) * 2f, Mathf.Sin(Time.time * 0.8f + c.side * 2f) * 2f);
                c.target = Vector3.Lerp(c.target, body.TransformPoint(r), dt * 3f);
                c.open = Mathf.MoveTowards(c.open, 0.25f + 0.25f * Mathf.Sin(Time.time * 2f + c.side), dt);
            }
            Vector3 aim = c.target - sh;
            Vector3 palmDir = Vector3.Slerp(aim.normalized, Vector3.down, c.manual ? 0.35f : 0.15f).normalized;
            float pl = palmLength * (c.side > 0 ? 1f : 0.85f);
            Vector3 wrist = c.target - palmDir * (pl + 6f);
            Vector3 hint = Vector3.up * 2f + (body.rotation * Vector3.right) * c.side - body.forward;
            Vector3 end;
            Vector3 elbow = Knee(sh, wrist, upperArm, foreArm, hint, out end);
            Aim(c.upper, sh, elbow, Vector3.up);
            Aim(c.fore, elbow, end, Vector3.up);
            c.palm.position = end;
            c.palm.rotation = Quaternion.LookRotation(palmDir, (body.rotation * Vector3.right) * -c.side + Vector3.up);
            c.finger.localRotation = Quaternion.Euler(-c.open * 38f, 0f, 0f);
        }
    }

    void Update()
    {
        if (player == null) return;
#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.F10) && state != State.Portal && state != State.Won)
        {
            DolphinEnding.DebugSkip = true;
            StartCoroutine(RetryEnding());
            return;
        }
#endif
        float dt = Time.deltaTime;
        thudTimer -= dt;
        prompt = null;
        bars = Mathf.MoveTowards(bars, state == State.Intro || state == State.Crushed ? 1f : 0f, dt * 1.5f);
        titleAlpha = Mathf.MoveTowards(titleAlpha, 0f, dt * 0.3f);
        alertAlpha = Mathf.MoveTowards(alertAlpha, 0f, dt * 0.6f);

        if (state == State.Hidden)
        {
            if (Zipline.Landed && player.Active && Feet() > yard.landing.y - 1.5f && Flat(player.transform.position - yard.landing).magnitude < 6f)
            {
                if (!introSeen || alwaysIntro) StartCoroutine(Intro());
                else Wake();
            }
            return;
        }

        if (state == State.Hunt)
        {
            if (player.Active && Feet() > nest.y - 0.6f && Flat(player.transform.position - nest).magnitude < 4.2f) BeginFinale(true);
            else Cycle(dt, false);
        }
        else if (state == State.Finale) FinaleUpdate(dt);
        else if (state == State.Portal) PortalUpdate();
        else if (state == State.Intro) Turn(YawTo(yard.landing), 60f, dt);
        if (root.gameObject.activeSelf)
        {
            PlaceBody(false);
            UpdateLegs(dt);
            UpdateClaws(dt);
            AnimateFace(dt);
            EyeColor();
        }
    }

    void EyeColor()
    {
        Color c = new Color(1f, 0.85f, 0.6f);
        if (state == State.Hunt || state == State.Finale)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * (phase == Phase.Locking ? 30f : 10f));
            if (phase == Phase.Turning) c = Color.Lerp(new Color(1.4f, 0.8f, 0.2f), new Color(2f, 1.1f, 0.3f), k);
            else if (phase == Phase.Watching) c = Color.Lerp(new Color(1.6f, 0.3f, 0.2f), new Color(2.4f, 0.4f, 0.3f), k);
            else if (phase == Phase.Locking || phase == Phase.Attacking) c = new Color(2.5f, 0.2f, 0.15f) * (0.7f + 0.3f * k);
            else c = new Color(0.8f, 0.65f, 0.4f);
        }
        if (state == State.Crushed || state == State.Portal || state == State.Won) c = new Color(0.3f, 0.25f, 0.2f);
        eyeMat.color = c;
    }

    bool InZone()
    {
        return player.Active && player.Body != null && player.Body.enabled && Feet() > yard.landing.y + 1.5f;
    }

    void TrackPlayer(float dt)
    {
        Vector3 p = player.transform.position;
        Vector3 d = Flat(p - lastPos);
        lastPos = p;
        bool grounded = player.Body != null && player.Body.enabled && player.Body.isGrounded;
        landedNow = false;
        if (!grounded && !BubbleStorm.Trapped) airTime += dt;
        else
        {
            if (!wasGrounded && airTime > 0.25f) landedNow = true;
            airTime = 0f;
        }
        wasGrounded = grounded;
        movingNow = dt > 0f && (d.magnitude / dt > 0.8f || !grounded);
        if (BubbleStorm.Trapped) movingNow = false;
    }

    static bool IsWalkway(Collider c)
    {
        string n = c.name;
        return n == "Step" || n == "Rest Deck" || n == "Nest Floor" || n == "Nest Floor 2" || n == "Nest Rail" || n == "Mast Collider";
    }

    bool Visible()
    {
        if (eyeL == null) return false;
        if (BubbleStorm.Trapped) return true;
        Vector3 eye = (eyeL.position + eyeR.position) * 0.5f;
        float f = Feet();
        Vector3 b = player.transform.position;
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = new Vector3(b.x, f + 0.35f + i * 0.65f, b.z);
            Vector3 d = p - eye;
            float dist = d.magnitude;
            bool blocked = false;
            foreach (RaycastHit h in Physics.RaycastAll(eye, d / dist, dist - 0.3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(player.transform)) continue;
                if (root != null && h.collider.transform.IsChildOf(root)) continue;
                if (IsWalkway(h.collider)) continue;
                blocked = true;
                break;
            }
            if (!blocked) return true;
        }
        return false;
    }

    void Alert(string a, string b)
    {
        alertText = a;
        alertSub = b;
        alertAlpha = 2f;
    }

    void StartScavenge(float t)
    {
        phase = Phase.Scavenge;
        phaseTimer = t;
        seenTime = 0f;
        if (beam != null) beam.enabled = false;
    }

    void BeginTurn(float t)
    {
        phase = Phase.Turning;
        phaseTimer = t;
        foreach (Claw c in claws) c.manual = false;
        Play("monster_huh", 0.8f, 0.45f);
        Play("boat_creak", 0.8f, 0.4f);
        SpewBubbles();
        if (string.IsNullOrEmpty(alertText) || alertAlpha <= 0f || alertText != "HE HEARD YOU!") Alert("HE'S BLOWING BUBBLES!", "HIDE IN A BOOTH - DODGE THE RED RINGS");
    }

    void SpewBubbles()
    {
        if (bubbles == null || mouthL == null || mouthR == null) return;
        if (!InZone() && !BubbleStorm.Trapped) return;
        chew = 2.6f;
        bubbles.Spew(mouthL, mouthR);
    }

    void BeginLock()
    {
        phase = Phase.Locking;
        phaseTimer = lockTime;
        lostTime = 0f;
        beam.enabled = true;
        Play("bomb_beep", 1f, 1.3f);
        Play("monster_huh", 1f, 0.7f);
        Alert("SPOTTED!", "BREAK HIS LINE OF SIGHT - NOW!");
    }

    void Cycle(float dt, bool finale)
    {
        TrackPlayer(dt);
        bool zone = InZone() || BubbleStorm.Trapped;
        hiddenNow = !zone || !Visible();
        if (BubbleStorm.Trapped && !wasTrapped) Alert("BUBBLED!", "YOU'RE FLOATING IN PLAIN SIGHT");
        wasTrapped = BubbleStorm.Trapped;
        if (zone && hiddenNow && phase == Phase.Watching) everHidden = true;
        switch (phase)
        {
            case Phase.Scavenge:
                Turn(YawTo(spot + homeDir * 10f), 90f, dt);
                pitch = Mathf.MoveTowards(pitch, -10f, dt * 20f);
                Dig(dt);
                if (zone)
                {
                    if (landedNow) noise += 0.1f;
                    if (cuttingNow) noise += 0.1f * dt;
                }
                noise = Mathf.Max(0f, noise - 0.05f * dt);
                phaseTimer -= dt;
                if (noise >= 1f)
                {
                    noise = 0.3f;
                    Alert("HE HEARD YOU!", "TOO MUCH NOISE - HIDE!");
                    BeginTurn(0.9f);
                }
                else if (phaseTimer <= 0f) BeginTurn(turnTime);
                break;
            case Phase.Turning:
                Turn(YawTo(player.transform.position), 200f, dt);
                pitch = Mathf.MoveTowards(pitch, 26f, dt * 45f);
                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    phase = Phase.Watching;
                    phaseTimer = Random.Range(watchTime.x, watchTime.y);
                    seenTime = 0f;
                    Play("monster_huh", 0.5f, 0.6f);
                }
                break;
            case Phase.Watching:
                Turn(YawTo(player.transform.position) + Mathf.Sin(Time.time * 0.8f) * 12f, 60f, dt);
                pitch = Mathf.MoveTowards(pitch, 6f, dt * 30f);
                if (zone)
                {
                    if (!hiddenNow)
                    {
                        seenTime += dt;
                        if (seenTime >= spotDelay) { BeginLock(); break; }
                    }
                    else seenTime = Mathf.Max(0f, seenTime - dt);
                    if (movingNow || cuttingNow) noise += 0.9f * dt;
                    if (landedNow) noise += 0.45f;
                    if (noise >= 1f)
                    {
                        noise = 0f;
                        Alert("HE HEARD YOU!", "HE'S COMING FOR THAT SOUND!");
                        phase = Phase.Attacking;
                        StartCoroutine(HeardSlam());
                        break;
                    }
                }
                noise = Mathf.Max(0f, noise - 0.15f * dt);
                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    StartScavenge(finale ? Random.Range(finaleScavenge.x, finaleScavenge.y) : Random.Range(scavengeTime.x, scavengeTime.y));
                    if (zone) Alert("HE TURNED AWAY", "GO GO GO!");
                }
                break;
            case Phase.Locking:
                Turn(YawTo(player.transform.position), 240f, dt);
                Vector3 eye = (eyeL.position + eyeR.position) * 0.5f;
                beam.SetPosition(0, eye);
                beam.SetPosition(1, player.transform.position + Vector3.up * 1.1f);
                if (hiddenNow) lostTime += dt;
                else lostTime = 0f;
                if (lostTime >= 0.35f)
                {
                    beam.enabled = false;
                    Alert("HE LOST YOU...", "DON'T MOVE A MUSCLE");
                    phase = Phase.Watching;
                    phaseTimer = 2.5f;
                    seenTime = 0f;
                    break;
                }
                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    beam.enabled = false;
                    phase = Phase.Attacking;
                    StartCoroutine(Strike());
                }
                break;
        }
        landedNow = false;
    }

    void Dig(float dt)
    {
        if (busy) return;
        foreach (Claw c in claws)
        {
            c.manual = true;
            float s = Mathf.Sin(Time.time * 2.2f + c.side * 1.6f);
            Vector3 local = new Vector3(c.side * 11f, Mathf.Lerp(-bodyHeight + 1f, -4f, s * 0.5f + 0.5f), 27f);
            c.target = Vector3.Lerp(c.target, body.TransformPoint(local), dt * 5f);
            c.open = 0.6f + 0.4f * s;
        }
        digTimer -= dt;
        if (digTimer <= 0f)
        {
            digTimer = 0.5f;
            foreach (Claw c in claws)
            {
                Vector3 p = c.target;
                if (p.y - Ground(p) < 3f) Burst(new Vector3(p.x, Ground(p) + 0.5f, p.z), new Color(0.85f, 0.76f, 0.56f), 14, 7f);
            }
            if (Random.value < 0.3f) Play("monster_chomp", 0.12f, 0.5f);
        }
    }

    IEnumerator HeardSlam()
    {
        yield return StartCoroutine(Slam(Target(), 0.35f, 0.35f));
        if ((state == State.Hunt || state == State.Finale) && phase == Phase.Attacking)
        {
            phase = Phase.Watching;
            phaseTimer = 2f;
            seenTime = 0f;
        }
    }

    IEnumerator Strike()
    {
        busy = true;
        Claw c = claws[0];
        float best = float.MaxValue;
        foreach (Claw k in claws)
        {
            float d = Vector3.Distance(body.TransformPoint(k.shoulder), player.transform.position);
            if (d < best) { best = d; c = k; }
        }
        c.manual = true;
        Play("monster_huh", 1f, 0.8f);
        Vector3 from = c.target;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            c.target = Vector3.Lerp(from, player.transform.position + Vector3.up, t * t);
            c.open = 1f;
            yield return null;
        }
        Play("hull_crash", 1f, 0.6f);
        if (BubbleStorm.Trapped && bubbles != null) bubbles.ForcePop();
        if (player.Active) StartCoroutine(Grab(c));
        else { c.manual = false; busy = false; StartScavenge(3f); }
    }

    float chew;
    void AnimateFace(float dt)
    {
        float m = Mathf.Sin(Time.time * (chew > 0f ? 18f : 2.5f)) * (chew > 0f ? 35f : 8f);
        if (mouthL != null) mouthL.localRotation = Quaternion.Euler(0f, 0f, m);
        if (mouthR != null) mouthR.localRotation = Quaternion.Euler(0f, 0f, -m);
        chew = Mathf.Max(0f, chew - dt);
        if (eyeL != null && state != State.Crushed && state != State.Portal)
        {
            Vector3 look = player.transform.position;
            eyeL.rotation = Quaternion.Slerp(eyeL.rotation, Quaternion.LookRotation(look - eyeL.position), dt * 4f);
            eyeR.rotation = Quaternion.Slerp(eyeR.rotation, Quaternion.LookRotation(look - eyeR.position), dt * 4f);
        }
    }

    bool OnRest()
    {
        float f = Feet();
        foreach (ShipGraveyard.Piece p in yard.pieces)
        {
            if (!p.rest) continue;
            float top = p.center.y + p.size.y * 0.5f;
            if (Flat(player.transform.position - p.center).magnitude < 3.6f && Mathf.Abs(f - top) < 1.5f) return true;
        }
        return Flat(player.transform.position - yard.landing).magnitude < 4.5f && Mathf.Abs(f - yard.landing.y) < 1.5f;
    }

    Vector3 Target()
    {
        Vector3 p = player.transform.position;
        p.y = Feet();
        return p;
    }

    IEnumerator Slam(Vector3 T, float raiseTime, float holdTime)
    {
        busy = true;
        Claw c = claws[0];
        float best = float.MaxValue;
        foreach (Claw k in claws)
        {
            float d = Vector3.Distance(body.TransformPoint(k.shoulder), T);
            if (d < best) { best = d; c = k; }
        }
        c.manual = true;
        Play("monster_huh", 0.9f, 0.55f);
        GameObject mk = Marker(T, slamRadius, new Color(1f, 0.1f, 0.05f, 1f));
        Vector3 start = c.target;
        Vector3 raised = T + Vector3.up * 20f + Flat(body.position - T).normalized * 8f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / raiseTime)
        {
            c.target = Vector3.Lerp(start, raised, Mathf.SmoothStep(0f, 1f, t));
            c.open = Mathf.Lerp(c.open, 1f, t);
            Pulse(mk, t * 0.5f);
            yield return null;
        }
        for (float t = 0f; t < holdTime; t += Time.deltaTime)
        {
            c.target = raised + Random.insideUnitSphere * 0.4f;
            Pulse(mk, 0.5f + t / (holdTime * 2f));
            yield return null;
        }
        Vector3 down = T + Vector3.up * 0.8f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.16f)
        {
            c.target = Vector3.Lerp(raised, down, t * t);
            yield return null;
        }
        c.target = down;
        Destroy(mk);
        Play("hull_crash", 1f, 0.55f);
        Play("mine_blast", 0.5f, 1.4f);
        Burst(T, new Color(0.6f, 0.42f, 0.25f), 40, 9f);
        if (state == State.Hunt || state == State.Finale)
        {
            float f = Feet();
            if (player.Active && player.Body != null && player.Body.enabled && Flat(player.transform.position - T).magnitude < slamRadius && Mathf.Abs(f - T.y) < 3f)
            {
                StartCoroutine(Grab(c));
                yield break;
            }
        }
        for (float t = 0f; t < 0.5f; t += Time.deltaTime) yield return null;
        c.manual = false;
        busy = false;
    }

    IEnumerator Grab(Claw c)
    {
        state = State.Grab;
        busy = true;
        player.enabled = false;
        if (player.Body != null) player.Body.enabled = false;
        Animator anim = player.GetComponentInChildren<Animator>();
        CheckpointManager.ShowToast("CAUGHT!", "");
        Play("monster_huh", 1f, 0.7f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
        {
            c.open = Mathf.Lerp(1f, 0f, t);
            yield return null;
        }
        Vector3 mouth = body.TransformPoint(new Vector3(0f, -1f, 18f));
        Vector3 from = c.target;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.3f)
        {
            mouth = body.TransformPoint(new Vector3(0f, -1f, 18f));
            c.target = Vector3.Lerp(from, mouth, Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 10f;
            player.transform.position = ClawTip(c) - Vector3.up * 1.2f;
            player.transform.Rotate(0f, 400f * Time.deltaTime, 0f, Space.World);
            yield return null;
        }
        for (int i = 0; i < 3; i++)
        {
            chew = 0.5f;
            Play("monster_chomp", 1f, 0.6f + i * 0.08f);
            for (float t = 0f; t < 0.55f; t += Time.deltaTime)
            {
                c.target = body.TransformPoint(new Vector3(0f, -1f, 18f)) + Random.insideUnitSphere * 0.4f;
                player.transform.position = ClawTip(c) - Vector3.up * 1.2f;
                yield return null;
            }
            if (i == 1) foreach (Renderer r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }
        flashColor = new Color(0.25f, 0f, 0.02f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f) { flash = t; yield return null; }
        foreach (Renderer r in player.GetComponentsInChildren<Renderer>()) r.enabled = true;
        if (anim != null) anim.speed = 1f;
        if (player.Body != null) player.Body.enabled = true;
        player.enabled = true;
        player.Kill();
    }

    GameObject Marker(Vector3 p, float r, Color col)
    {
        SeaMesh m = new SeaMesh();
        int seg = 40;
        Color fill = col;
        fill.a = 0.28f;
        for (int i = 0; i < seg; i++)
        {
            float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            m.Quad(d0 * (r - 0.3f), d0 * r, d1 * r, d1 * (r - 0.3f), col);
            m.Tri(Vector3.zero, d1 * (r - 0.3f), d0 * (r - 0.3f), fill);
            m.Quad(d0 * (r * 0.35f), d0 * (r * 0.45f), d1 * (r * 0.45f), d1 * (r * 0.35f), col);
        }
        for (int k = 0; k < 2; k++)
        {
            Vector3 u = Vector3.up * (2.6f + k * 1.1f);
            Vector3 x = k == 0 ? Vector3.right : Vector3.forward;
            m.Tri(u + x * 0.8f + Vector3.up * 0.9f, u - x * 0.8f + Vector3.up * 0.9f, u, col);
            m.Tri(u - x * 0.8f + Vector3.up * 0.9f, u + x * 0.8f + Vector3.up * 0.9f, u, col);
        }
        GameObject g = new GameObject("Danger Marker", typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.position = p + Vector3.up * 0.08f;
        g.GetComponent<MeshFilter>().sharedMesh = m.Build("Marker");
        Material mm = new Material(glow);
        mm.renderQueue = 3200;
        g.GetComponent<MeshRenderer>().sharedMaterial = mm;
        return g;
    }

    void Pulse(GameObject mk, float urgency)
    {
        if (mk == null) return;
        float s = 1f + 0.06f * Mathf.Sin(Time.time * Mathf.Lerp(10f, 30f, urgency));
        mk.transform.localScale = new Vector3(s, 1f, s);
        MeshRenderer r = mk.GetComponent<MeshRenderer>();
        float k = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(8f, 26f, urgency));
        r.sharedMaterial.color = Color.Lerp(new Color(0.8f, 0.8f, 0.8f), new Color(2f, 2f, 2f), k);
    }

    void Burst(Vector3 p, Color col, int n, float speed)
    {
        GameObject g = new GameObject("Burst");
        g.transform.position = p;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = 1.2f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        main.startColor = col;
        main.gravityModifier = 2f;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Hemisphere;
        sh.radius = 1f;
        sh.rotation = new Vector3(-90f, 0f, 0f);
        g.GetComponent<ParticleSystemRenderer>().material = glow;
        ps.Emit(n);
        Destroy(g, 3f);
    }

    Camera MakeCam()
    {
        GameObject g = new GameObject("Crab Cam");
        Camera c = g.AddComponent<Camera>();
        if (Camera.main != null) c.CopyFrom(Camera.main);
        c.depth = 60f;
        c.farClipPlane = 5000f;
        c.fieldOfView = 55f;
        return c;
    }

    IEnumerator Intro()
    {
        introSeen = true;
        state = State.Intro;
        player.enabled = false;
        yaw = YawTo(yard.landing);
        rise = 0f;
        root.gameObject.SetActive(true);
        PlaceBody(true);
        cine = MakeCam();
        Vector3 s = spot;
        s.y = Ground(s);
        Vector3 toSpot = Flat(s - yard.landing).normalized;
        Vector3 c1 = yard.landing + Vector3.up * 7f - toSpot * 10f + Vector3.Cross(Vector3.up, toSpot) * 6f;
        AudioSource rumble = gameObject.AddComponent<AudioSource>();
        rumble.clip = SoundBank.Load("geyser_rumble");
        rumble.loop = true;
        rumble.spatialBlend = 0f;
        rumble.volume = 0.8f;
        rumble.pitch = 0.6f;
        if (rumble.clip != null) rumble.Play();
        for (float t = 0f; t < 3.2f; t += Time.deltaTime)
        {
            rise = Mathf.SmoothStep(0f, 0.55f, t / 3.2f);
            if (Random.value < 0.25f) Burst(s + Random.insideUnitSphere * 14f, new Color(0.85f, 0.76f, 0.56f), 12, 10f);
            cine.transform.position = c1 + Random.insideUnitSphere * 0.25f;
            cine.transform.rotation = Quaternion.LookRotation(s + Vector3.up * 12f - c1);
            yield return null;
        }
        Vector3 fwd = Flat(yard.landing - s).normalized;
        Vector3 c2 = s + fwd * 58f + Vector3.up * 14f + Vector3.Cross(Vector3.up, fwd) * 14f;
        Play("monster_huh", 1f, 0.5f);
        Play("monster_huh", 0.8f, 0.38f);
        foreach (Claw c in claws) c.manual = true;
        for (float t = 0f; t < 3.6f; t += Time.deltaTime)
        {
            rise = Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, t / 1.4f));
            foreach (Claw c in claws)
            {
                Vector3 up = body.TransformPoint(new Vector3(c.side * 26f, 30f + Mathf.Sin(t * 6f + c.side) * 3f, 26f));
                c.target = Vector3.Lerp(c.target, up, Time.deltaTime * 3f);
                c.open = 0.5f + 0.5f * Mathf.Sin(t * 9f + c.side);
            }
            if (t > 1.2f && title == null)
            {
                title = "THE HERMIT KING";
                subtitle = "HE SEES YOU. HE HEARS YOU. STAY HIDDEN.";
                titleAlpha = 3.5f;
                Play("arrival_sting", 0.8f, 0.7f);
            }
            chew = 0.1f;
            Vector3 face = body.TransformPoint(new Vector3(0f, 6f, 10f));
            cine.transform.position = Vector3.Lerp(cine.transform.position, c2, Time.deltaTime * 2f) + Random.insideUnitSphere * (t < 1.5f ? 0.3f : 0.05f);
            cine.transform.rotation = Quaternion.Slerp(cine.transform.rotation, Quaternion.LookRotation(face - cine.transform.position), Time.deltaTime * 3f);
            yield return null;
        }
        Destroy(rumble);
        foreach (Claw c in claws) c.manual = false;
        Camera main = Camera.main;
        Vector3 p0 = cine.transform.position;
        Quaternion r0 = cine.transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
        {
            if (main != null)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                cine.transform.position = Vector3.Lerp(p0, main.transform.position, k);
                cine.transform.rotation = Quaternion.Slerp(r0, main.transform.rotation, k);
            }
            yield return null;
        }
        Destroy(cine.gameObject);
        cine = null;
        player.enabled = true;
        state = State.Hunt;
        StartScavenge(7f);
        CheckpointManager.ShowToast("HE SEES AND HEARS EVERYTHING", "MOVE WHILE HE DIGS - HIDE IN GREEN-FLAG BOOTHS WHEN HE TURNS");
    }

    void BeginFinale(bool reach)
    {
        state = State.Finale;
        busy = false;
        StopAllCoroutines();
        ClearHazards();
        foreach (Claw c in claws) c.manual = false;
        pitch = 0f;
        roll = 0f;
        noise = 0f;
        if (beam != null) beam.enabled = false;
        if (reach)
        {
            CheckpointManager.Reach(nestOrder, SceneManager.GetActiveScene().name, nest + Vector3.up * 0.3f - homeDir * 2f, Mathf.Atan2(homeDir.x, homeDir.z) * Mathf.Rad2Deg);
            CheckpointManager.ShowToast("CUT THE ROPE!", "HOLD [F] AT THE RED FLAG - ONLY WHILE HE ISN'T LOOKING");
        }
        StartScavenge(Random.Range(finaleScavenge.x, finaleScavenge.y));
        cut = 0f;
    }

    SawIK saw;
    float cutSpark;

    void CutPose(bool on, float dt)
    {
        if (on)
        {
            if (saw == null)
            {
                saw = player.GetComponent<SawIK>();
                if (saw == null) saw = player.gameObject.AddComponent<SawIK>();
            }
            Vector3 to = Flat(cleat - player.transform.position);
            if (to.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.Slerp(player.transform.rotation, Quaternion.LookRotation(to), dt * 10f);
            float gap = to.magnitude - 0.75f;
            if (Mathf.Abs(gap) > 0.02f && player.Body != null)
                player.Body.Move(to.normalized * Mathf.Clamp(gap, -3f * dt, 3f * dt));
            saw.active = true;
            saw.target = cleat + Vector3.up * 0.3f;
            saw.facing = to;
            cutSpark -= dt;
            if (cutSpark <= 0f)
            {
                cutSpark = 0.09f;
                Burst(cleat, new Color(0.9f, 0.78f, 0.5f), 4, 4f);
            }
        }
        else if (saw != null)
        {
            saw.active = false;
            saw = null;
        }
    }

    void FinaleUpdate(float dt)
    {
        cuttingNow = false;
        Vector3 pp = player.transform.position;
        float flatD = Flat(cleat - pp).magnitude;
        bool near = player.Active && flatD < 1.3f && Mathf.Abs(pp.y + 1f - cleat.y) < 1.6f;
        bool close = player.Active && flatD < 4f && !near;
        if (close && phase != Phase.Attacking && phase != Phase.Locking) prompt = "MOVE CLOSER TO THE ROPE";
        if (near && phase != Phase.Attacking && phase != Phase.Locking)
        {
            prompt = "HOLD [F]  CUT THE ROPE";
            if (Input.GetKey(KeyCode.F))
            {
                cuttingNow = true;
                cut += dt / cutTime;
                if (Mathf.Repeat(cut * 8f, 1f) < dt * 8f / cutTime) Play("boat_creak", 0.5f, 1.5f);
                if (cut >= 1f) { StartCoroutine(Crush()); return; }
            }
        }
        CutPose(cuttingNow, dt);
        Cycle(dt, true);
    }

    IEnumerator Crush()
    {
        CutPose(false, 0f);
        state = State.Crushed;
        busy = true;
        foreach (Claw c in claws) c.manual = false;
        if (bubbles != null) bubbles.Shutdown();
        player.enabled = false;
        ClearHazards();
        Play("monster_chomp", 0.8f, 1.6f);
        rope.gameObject.SetActive(false);
        Play("boat_creak", 1f, 0.7f);
        cine = MakeCam();
        Vector3 side = Vector3.Cross(Vector3.up, homeDir);
        Vector3 mid = mastPivot + homeDir * mastLen * 0.45f + Vector3.up * mastLen * 0.35f;
        Vector3 cp = mid + side * mastLen * 1.05f + Vector3.up * 8f - homeDir * 10f;
        cine.transform.position = cp;
        cine.transform.rotation = Quaternion.LookRotation(mid - cp);
        float crabTop = body.position.y + 16f - mastPivot.y;
        float d = Flat(body.position - mastPivot).magnitude;
        float hitAngle = Mathf.Atan2(d, Mathf.Max(5f, crabTop)) * Mathf.Rad2Deg;
        float a0 = mastAngle;
        Play("monster_huh", 0.8f, 0.9f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 2.1f)
        {
            SetMast(Mathf.Lerp(a0, hitAngle, t * t * t));
            if (t > 0.5f) { pitch = Mathf.Lerp(pitch, 25f, Time.deltaTime * 3f); foreach (Claw c in claws) c.manual = false; }
            cine.transform.rotation = Quaternion.Slerp(cine.transform.rotation, Quaternion.LookRotation(Vector3.Lerp(mid, body.position, t) - cine.transform.position), Time.deltaTime * 2f);
            yield return null;
        }
        Play("mine_blast", 1f, 0.6f);
        Play("hull_crash", 1f, 0.3f);
        Play("monster_huh", 1f, 0.35f);
        for (int i = 0; i < 4; i++) Burst(body.position + Random.insideUnitSphere * 8f + Vector3.up * 10f, new Color(0.55f, 0.38f, 0.22f), 50, 16f);
        Vector3 basePos = cine.transform.position;
        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / 1.2f);
            SetMast(Mathf.Lerp(hitAngle, 84f, Mathf.SmoothStep(0f, 1f, k)));
            sink = Mathf.Lerp(0f, bodyHeight * 0.75f, Mathf.SmoothStep(0f, 1f, k));
            spread = Mathf.Lerp(0f, 0.45f, k);
            pitch = Mathf.Lerp(25f, -8f, k);
            roll = Mathf.Sin(t * 30f) * 6f * (1f - k);
            foreach (Claw c in claws)
            {
                c.manual = true;
                c.target = Vector3.Lerp(c.target, body.TransformPoint(new Vector3(c.side * 34f, -14f, 26f)), Time.deltaTime * 3f);
                c.open = 1f;
            }
            if (eyeL != null)
            {
                eyeL.localRotation = Quaternion.Slerp(eyeL.localRotation, Quaternion.Euler(70f, -30f, 0f), Time.deltaTime * 4f);
                eyeR.localRotation = Quaternion.Slerp(eyeR.localRotation, Quaternion.Euler(70f, 30f, 0f), Time.deltaTime * 4f);
            }
            cine.transform.position = basePos + Random.insideUnitSphere * 0.8f * (1f - k);
            cine.transform.rotation = Quaternion.Slerp(cine.transform.rotation, Quaternion.LookRotation(body.position + Vector3.up * 6f - cine.transform.position), Time.deltaTime * 3f);
            yield return null;
        }
        CheckpointManager.ShowToast("THE HERMIT KING IS CRUSHED!", "");
        yield return new WaitForSeconds(1.8f);
        state = State.Portal;
        DolphinEnding de = GetComponent<DolphinEnding>();
        if (de == null) de = gameObject.AddComponent<DolphinEnding>();
        Camera used = cine;
        cine = null;
        busy = false;
        yield return StartCoroutine(de.Run(this, yard, player, used));
    }

    void BuildPortal()
    {
        GameObject g = new GameObject("Portal");
        g.transform.SetParent(transform, false);
        Vector3 side = Vector3.Cross(Vector3.up, homeDir);
        g.transform.position = nest - homeDir * 2.3f + Vector3.up * 1.6f;
        g.transform.rotation = Quaternion.LookRotation(homeDir);
        portal = g.transform;
        SeaMesh ring = new SeaMesh();
        int seg = 48;
        for (int i = 0; i < seg; i++)
        {
            float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f), d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
            Color c0 = Color.Lerp(new Color(0.3f, 0.9f, 1f, 1f), new Color(0.8f, 0.3f, 1f, 1f), Mathf.Abs(Mathf.Sin(a0)));
            ring.Quad(d0 * 1.25f, d0 * 1.55f, d1 * 1.55f, d1 * 1.25f, c0);
        }
        GameObject rg = new GameObject("Ring", typeof(MeshFilter), typeof(MeshRenderer));
        rg.transform.SetParent(portal, false);
        rg.GetComponent<MeshFilter>().sharedMesh = ring.Build("Portal Ring");
        rg.GetComponent<MeshRenderer>().sharedMaterial = glow;
        SeaMesh disc = new SeaMesh();
        for (int i = 0; i < seg; i++)
        {
            float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
            for (int r = 0; r < 4; r++)
            {
                float ra = r / 4f * 1.25f, rb = (r + 1) / 4f * 1.25f;
                float tw = r * 0.6f;
                Vector3 p00 = new Vector3(Mathf.Cos(a0 + tw), Mathf.Sin(a0 + tw), 0f) * ra, p01 = new Vector3(Mathf.Cos(a1 + tw), Mathf.Sin(a1 + tw), 0f) * ra;
                Vector3 p10 = new Vector3(Mathf.Cos(a0 + tw + 0.6f), Mathf.Sin(a0 + tw + 0.6f), 0f) * rb, p11 = new Vector3(Mathf.Cos(a1 + tw + 0.6f), Mathf.Sin(a1 + tw + 0.6f), 0f) * rb;
                Color c = (i + r) % 2 == 0 ? new Color(0.5f, 0.2f, 1f, 0.55f) : new Color(0.2f, 0.8f, 1f, 0.45f);
                disc.Quad(p00, p10, p11, p01, c);
            }
        }
        GameObject dg = new GameObject("Swirl", typeof(MeshFilter), typeof(MeshRenderer));
        dg.transform.SetParent(portal, false);
        dg.GetComponent<MeshFilter>().sharedMesh = disc.Build("Portal Swirl");
        dg.GetComponent<MeshRenderer>().sharedMaterial = glow;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(0.6f, 0.4f, 1f);
        l.range = 18f;
        l.intensity = 4f;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 1.2f;
        main.startSpeed = 1.5f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
        main.startColor = new Color(0.7f, 0.6f, 1f);
        var em = ps.emission;
        em.rateOverTime = 40f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 1.4f;
        g.GetComponent<ParticleSystemRenderer>().material = glow;
        ps.Play();
    }

    void ClearHazards()
    {
        foreach (MeshRenderer r in FindObjectsOfType<MeshRenderer>())
            if (r != null && (r.gameObject.name == "Danger Marker" || r.gameObject.name == "Debris")) Destroy(r.gameObject);
    }

    void PortalUpdate()
    {
        if (portal == null) return;
        portal.GetChild(1).Rotate(0f, 0f, 120f * Time.deltaTime, Space.Self);
        portal.GetChild(0).localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(Time.time * 4f));
        if (player.Active && Vector3.Distance(player.transform.position + Vector3.up, portal.position) < 1.5f) StartCoroutine(Win());
    }

    public void EndLevel()
    {
        if (state == State.Won) return;
        StartCoroutine(Win());
    }

    bool resOn;
    int resChoice;
    float resStart, resTime, resBest;
    int resDeaths, resBonus;
    bool resRecord, resHasNext;

    IEnumerator Win()
    {
        state = State.Won;
        player.enabled = false;
        Play("arrival_sting", 1f, 1.2f);
        PlayerPrefs.SetInt("oc_level_reached", Mathf.Max(PlayerPrefs.GetInt("oc_level_reached", 2), 4));
        string sceneName = SceneManager.GetActiveScene().name;
        if (GameManagerUI.instance != null)
        {
            GameManagerUI.instance.StopTimer();
            resTime = GameManagerUI.instance.Elapsed;
            resDeaths = GameManagerUI.instance.Deaths;
        }
        resBonus = 100;
        if (CurrencyManager.Instance != null) CurrencyManager.Instance.AddGold(resBonus);
        resRecord = RunRecords.Submit(sceneName, resTime);
        resBest = RunRecords.Best(sceneName);
        PlayerPrefs.Save();
        resHasNext = !string.IsNullOrEmpty(nextScene) && Application.CanStreamedLevelBeLoaded(nextScene);
        flashColor = Color.white;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1f) { flash = t; yield return null; }
        flash = 1f;
        resOn = true;
        resStart = Time.unscaledTime;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f) { flash = 1f - t; yield return null; }
        flash = 0f;
        while (resChoice == 0)
        {
            if (Time.unscaledTime - resStart > 4.5f && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))) resChoice = 1;
            yield return null;
        }
        flashColor = Color.black;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f) { flash = t; yield return null; }
        flash = 1f;
        Time.timeScale = 1f;
        CheckpointManager.Clear();
        if (resChoice == 2) SceneManager.LoadScene(sceneName);
        else if (resHasNext) SceneManager.LoadScene(nextScene);
        else SceneManager.LoadScene(0);
    }

    void Play(string clip, float vol, float pitch)
    {
        AudioClip c = SoundBank.Load(clip);
        if (c == null) return;
        GameObject g = new GameObject("Crab Sfx");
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
        GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), text, s);
        s.normal.textColor = keep;
        GUI.Label(r, text, s);
    }

    void Fill(float x, float y, float w, float h, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(new Rect(x, y, w, h), KeyDoorBoot.White);
        GUI.color = Color.white;
    }

    static readonly Color Brass = new Color(0.86f, 0.66f, 0.3f, 1f);
    static readonly Color Panel = new Color(0.03f, 0.07f, 0.1f, 0.86f);

    void Round(Rect r, Color c, float rad)
    {
        rad = Mathf.Min(rad, Mathf.Min(r.width, r.height) * 0.5f);
        GUI.DrawTexture(r, KeyDoorBoot.White, ScaleMode.StretchToFill, true, 0f, c, Vector4.zero, new Vector4(rad, rad, rad, rad));
    }

    void Ring(Rect r, Color c, float rad, float w)
    {
        rad = Mathf.Min(rad, Mathf.Min(r.width, r.height) * 0.5f);
        GUI.DrawTexture(r, KeyDoorBoot.White, ScaleMode.StretchToFill, true, 0f, c, new Vector4(w, w, w, w), new Vector4(rad, rad, rad, rad));
    }

    void OnGUI()
    {
        float W = Screen.width, H = Screen.height;
        GUI.depth = -105;
        GUI.color = Color.white;
        if (bars > 0f)
        {
            Fill(0, 0, W, H * 0.11f * bars, Color.black);
            Fill(0, H - H * 0.11f * bars, W, H * 0.11f * bars, Color.black);
        }
        if (titleAlpha > 0f && !string.IsNullOrEmpty(title))
        {
            float a = Mathf.Clamp01(titleAlpha);
            Shadow(new Rect(0, H * 0.14f, W, H * 0.12f), title, Text(Mathf.RoundToInt(H * 0.1f), new Color(1f, 0.45f, 0.2f, a)), a);
            Shadow(new Rect(0, H * 0.26f, W, H * 0.05f), subtitle, Text(Mathf.RoundToInt(H * 0.032f), new Color(1f, 0.92f, 0.8f, a)), a);
        }
        if ((state == State.Hunt || state == State.Finale) && player.Active) StatusHud(W, H);
        float u = H / 1080f;
        if (state == State.Finale && player.Active)
        {
            float bw = 460f * u, bh = 22f * u, bx = W * 0.5f - bw * 0.5f, by = 212f * u;
            Round(new Rect(bx - 10f * u, by - 34f * u, bw + 20f * u, bh + 46f * u), Panel, 12f * u);
            Ring(new Rect(bx - 10f * u, by - 34f * u, bw + 20f * u, bh + 46f * u), Brass, 12f * u, 2f * u);
            GUIStyle rs = Text(Mathf.RoundToInt(19f * u), new Color(1f, 0.9f, 0.65f, 1f));
            GUI.Label(new Rect(bx, by - 32f * u, bw, 26f * u), "CUTTING THE ROPE", rs);
            Round(new Rect(bx, by, bw, bh), new Color(0f, 0f, 0f, 0.6f), bh * 0.5f);
            float fw = bw * Mathf.Clamp01(cut);
            if (fw > 2f) Round(new Rect(bx, by, fw, bh), new Color(0.95f, 0.72f, 0.28f, 1f), bh * 0.5f);
            Ring(new Rect(bx, by, bw, bh), new Color(0.86f, 0.66f, 0.3f, 0.8f), bh * 0.5f, 1.5f * u);
        }
        if (alertAlpha > 0f && !string.IsNullOrEmpty(alertText))
        {
            float a = Mathf.Clamp01(alertAlpha);
            bool good = alertText.StartsWith("HE TURNED") || alertText.StartsWith("HE LOST");
            Color c = good ? new Color(0.45f, 1f, 0.55f, a) : new Color(1f, 0.42f, 0.25f, a);
            float by = 330f * u, bh = 128f * u;
            Fill(0, by, W, bh, new Color(0.02f, 0.05f, 0.08f, 0.72f * a));
            Fill(0, by, W, 3f * u, new Color(Brass.r, Brass.g, Brass.b, a));
            Fill(0, by + bh - 3f * u, W, 3f * u, new Color(Brass.r, Brass.g, Brass.b, a));
            Shadow(new Rect(0, by + 10f * u, W, 70f * u), alertText, Text(Mathf.RoundToInt(56f * u), c), a);
            Shadow(new Rect(0, by + 80f * u, W, 36f * u), alertSub, Text(Mathf.RoundToInt(26f * u), new Color(1f, 0.95f, 0.85f, a)), a);
        }
        if (!string.IsNullOrEmpty(prompt))
        {
            float a = 0.8f + 0.2f * Mathf.Sin(Time.time * 6f);
            GUIStyle ps = Text(Mathf.RoundToInt(34f * u), new Color(1f, 0.9f, 0.55f, a));
            Vector2 z = ps.CalcSize(new GUIContent(prompt));
            Rect pr = new Rect(W * 0.5f - z.x * 0.5f - 30f * u, H * 0.68f - 8f * u, z.x + 60f * u, z.y + 16f * u);
            Round(pr, Panel, 16f * u);
            Ring(pr, Brass, 16f * u, 2f * u);
            GUI.Label(new Rect(0, H * 0.68f, W, z.y), prompt, ps);
        }
        if (resOn) ResultScreen(W, H, u);
        if (flash > 0f) Fill(0, 0, W, H, new Color(flashColor.r, flashColor.g, flashColor.b, flash));
    }

    bool ResBtn(Rect r, string label, bool primary, float u, float a)
    {
        bool hover = r.Contains(Event.current.mousePosition);
        Color fill = primary ? (hover ? new Color(1f, 0.82f, 0.35f, a) : new Color(0.92f, 0.68f, 0.22f, a)) : (hover ? new Color(0.25f, 0.34f, 0.4f, a) : new Color(0.12f, 0.18f, 0.22f, a));
        Round(r, fill, r.height * 0.5f);
        Ring(r, new Color(Brass.r, Brass.g, Brass.b, a), r.height * 0.5f, 2.5f * u);
        Color tc = primary ? new Color(0.12f, 0.08f, 0.02f, a) : new Color(1f, 0.93f, 0.75f, a);
        GUI.Label(r, label, Text(Mathf.RoundToInt(30f * u), tc));
        return GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    void ResultScreen(float W, float H, float u)
    {
        float t = Time.unscaledTime - resStart;
        float a = Mathf.Clamp01(t / 0.6f);
        Fill(0, 0, W, H, new Color(0.01f, 0.03f, 0.06f, 0.9f * a));
        float pw = 1180f * u, ph = 760f * u, px = W * 0.5f - pw * 0.5f, py = H * 0.5f - ph * 0.5f + (1f - a) * 40f * u;
        Rect panel = new Rect(px, py, pw, ph);
        Round(panel, new Color(0.04f, 0.09f, 0.13f, 0.96f * a), 28f * u);
        Ring(panel, new Color(Brass.r, Brass.g, Brass.b, a), 28f * u, 4f * u);
        Fill(px + 40f * u, py + 150f * u, pw - 80f * u, 3f * u, new Color(Brass.r, Brass.g, Brass.b, 0.7f * a));
        float pulse = 1f + 0.03f * Mathf.Sin(t * 3f);
        Shadow(new Rect(px, py + 22f * u, pw, 90f * u), "LEVEL 3 COMPLETE", Text(Mathf.RoundToInt(86f * u * pulse), new Color(1f, 0.78f, 0.25f, a)), a);
        Shadow(new Rect(px, py + 104f * u, pw, 40f * u), "LOST AT SEA  -  CLEARED", Text(Mathf.RoundToInt(28f * u), new Color(0.75f, 0.92f, 1f, a)), a);

        string[] names = { "TIME", "DEATHS", "GOLD BONUS" };
        float cw = 330f * u, ch = 190f * u, gap = 40f * u;
        float cx0 = px + (pw - (cw * 3f + gap * 2f)) * 0.5f, cy = py + 180f * u;
        for (int i = 0; i < 3; i++)
        {
            float k = Mathf.Clamp01((t - 0.6f - i * 0.45f) / 0.5f);
            Rect r = new Rect(cx0 + i * (cw + gap), cy + (1f - k) * 30f * u, cw, ch);
            Round(r, new Color(0.08f, 0.15f, 0.2f, 0.95f * k), 20f * u);
            Ring(r, new Color(0.4f, 0.6f, 0.7f, 0.7f * k), 20f * u, 2f * u);
            GUI.Label(new Rect(r.x, r.y + 16f * u, r.width, 36f * u), names[i], Text(Mathf.RoundToInt(26f * u), new Color(0.7f, 0.85f, 0.9f, k)));
            string v;
            if (i == 0) v = RunRecords.Format(resTime * k);
            else if (i == 1) v = Mathf.RoundToInt(resDeaths * k).ToString();
            else v = "+" + Mathf.RoundToInt(resBonus * k);
            Color vc = i == 2 ? new Color(1f, 0.85f, 0.3f, k) : new Color(1f, 1f, 1f, k);
            Shadow(new Rect(r.x, r.y + 60f * u, r.width, 80f * u), v, Text(Mathf.RoundToInt(i == 0 ? 56f * u : 70f * u), vc), k);
            if (i == 0 && k >= 1f)
            {
                string bs = resRecord ? "NEW RECORD!" : "BEST  " + RunRecords.Format(resBest);
                Color bc = resRecord ? new Color(0.45f, 1f, 0.55f, 0.6f + 0.4f * Mathf.Sin(t * 6f)) : new Color(0.75f, 0.85f, 0.9f, 0.9f);
                GUI.Label(new Rect(r.x, r.y + 140f * u, r.width, 36f * u), bs, Text(Mathf.RoundToInt(24f * u), bc));
            }
        }

        float nk = Mathf.Clamp01((t - 2.3f) / 0.6f);
        Rect nr = new Rect(px + 40f * u, py + 400f * u, pw - 80f * u, 150f * u);
        Round(nr, new Color(0.1f, 0.06f, 0.14f, 0.95f * nk), 20f * u);
        Ring(nr, new Color(0.7f, 0.45f, 0.95f, 0.8f * nk), 20f * u, 2.5f * u);
        GUI.Label(new Rect(nr.x, nr.y + 14f * u, nr.width, 34f * u), "UP NEXT", Text(Mathf.RoundToInt(24f * u), new Color(0.78f, 0.6f, 1f, nk)));
        Shadow(new Rect(nr.x, nr.y + 46f * u, nr.width, 56f * u), "LEVEL 4", Text(Mathf.RoundToInt(52f * u), new Color(1f, 1f, 1f, nk)), nk);
        string tip = resHasNext ? "PREPARE YOURSELF - THE NEXT TRIAL IS READY" : "COMING SOON - THE ADVENTURE CONTINUES";
        GUI.Label(new Rect(nr.x, nr.y + 104f * u, nr.width, 34f * u), tip, Text(Mathf.RoundToInt(24f * u), new Color(0.9f, 0.85f, 1f, 0.9f * nk)));

        float bk = Mathf.Clamp01((t - 3.2f) / 0.5f);
        float bw = 400f * u, bh = 78f * u, by = py + ph - bh - 56f * u;
        Rect b1 = new Rect(px + pw * 0.5f - bw - 20f * u, by, bw, bh);
        Rect b2 = new Rect(px + pw * 0.5f + 20f * u, by, bw, bh);
        if (bk > 0.99f && resChoice == 0)
        {
            if (ResBtn(b1, resHasNext ? "START LEVEL 4" : "MAIN MENU", true, u, 1f)) resChoice = 1;
            if (ResBtn(b2, "REPLAY LEVEL 3", false, u, 1f)) resChoice = 2;
        }
        else if (bk > 0f)
        {
            ResBtn(b1, resHasNext ? "START LEVEL 4" : "MAIN MENU", true, u, bk * 0.5f);
            ResBtn(b2, "REPLAY LEVEL 3", false, u, bk * 0.5f);
        }
    }

    void StatusHud(float W, float H)
    {
        if (!InZone() && !BubbleStorm.Trapped && phase == Phase.Scavenge) return;
        float u = H / 1080f;
        float pw = 580f * u, ph = 112f * u, px = W * 0.5f - pw * 0.5f, py = 32f * u;
        float blink = Mathf.Repeat(Time.time * 4f, 1f) < 0.5f ? 1f : 0.55f;
        string s, sub;
        Color c;
        float open;
        switch (phase)
        {
            case Phase.Scavenge: s = "DIGGING"; sub = "HE'S NOT LOOKING - MOVE"; c = new Color(0.4f, 0.95f, 0.55f); open = 0.12f; break;
            case Phase.Turning: s = "TURNING"; sub = "HIDE BEHIND A BOOTH"; c = new Color(1f, 0.62f, 0.2f); open = 0.55f; break;
            case Phase.Watching: s = "WATCHING"; sub = "STAND STILL"; c = new Color(1f, 0.3f, 0.22f); open = 1f; break;
            case Phase.Locking: s = "SPOTTED"; sub = "BREAK HIS LINE OF SIGHT"; c = new Color(1f, 0.15f, 0.12f); open = 1f; break;
            default: s = "!!!"; sub = ""; c = new Color(1f, 0.1f, 0.1f); open = 1f; break;
        }
        Rect panel = new Rect(px, py, pw, ph);
        Round(panel, Panel, 18f * u);
        Ring(panel, new Color(Brass.r, Brass.g, Brass.b, 0.9f), 18f * u, 2.5f * u);
        Round(new Rect(px + 6f * u, py + 6f * u, 5f * u, ph - 12f * u), new Color(c.r, c.g, c.b, phase == Phase.Locking ? blink : 0.95f), 3f * u);

        float ex = px + 28f * u, ey = py + ph * 0.5f;
        float ew = 78f * u, eh = 46f * u * Mathf.Max(0.14f, open);
        Round(new Rect(ex, ey - eh * 0.5f, ew, eh), new Color(0.97f, 0.93f, 0.8f, 0.95f), eh * 0.5f);
        if (open > 0.3f)
        {
            float id = Mathf.Min(eh * 0.92f, 40f * u);
            Round(new Rect(ex + ew * 0.5f - id * 0.5f, ey - id * 0.5f, id, id), c, id * 0.5f);
            Round(new Rect(ex + ew * 0.5f - id * 0.11f, ey - id * 0.42f, id * 0.22f, id * 0.84f), Color.black, id * 0.1f);
        }
        Ring(new Rect(ex, ey - eh * 0.5f, ew, eh), Brass, eh * 0.5f, 2.5f * u);
        if (phase == Phase.Locking)
        {
            float k = 1f + 0.12f * Mathf.Sin(Time.time * 18f);
            float rr = 64f * u * k;
            Ring(new Rect(ex + ew * 0.5f - rr * 0.5f, ey - rr * 0.5f, rr, rr), new Color(1f, 0.15f, 0.1f, blink), rr * 0.5f, 3f * u);
        }

        GUIStyle ts = Text(Mathf.RoundToInt(38f * u), c);
        ts.alignment = TextAnchor.MiddleLeft;
        GUIStyle ss = Text(Mathf.RoundToInt(19f * u), new Color(1f, 0.95f, 0.85f, 0.9f));
        ss.alignment = TextAnchor.MiddleLeft;
        float tx = px + 128f * u;
        Shadow(new Rect(tx, py + 8f * u, 300f * u, 44f * u), s, ts, 1f);
        GUI.Label(new Rect(tx, py + 50f * u, 330f * u, 24f * u), sub, ss);

        float nx = tx + 66f * u, ny = py + 84f * u, nw = px + pw - 22f * u - nx, nh = 13f * u;
        GUIStyle ns = Text(Mathf.RoundToInt(15f * u), new Color(Brass.r, Brass.g, Brass.b, 1f));
        ns.alignment = TextAnchor.MiddleLeft;
        GUI.Label(new Rect(tx, ny - 4f * u, 64f * u, nh + 8f * u), "NOISE", ns);
        int cells = 16;
        float cw = nw / cells;
        for (int i = 0; i < cells; i++)
        {
            float k = (i + 0.5f) / cells;
            bool on = noise >= k - 0.5f / cells + 0.001f;
            Color cc = Color.Lerp(new Color(0.4f, 0.95f, 0.5f), new Color(1f, 0.25f, 0.18f), Mathf.Clamp01((k - 0.35f) / 0.5f));
            if (!on) cc = new Color(1f, 1f, 1f, 0.12f);
            else if (noise > 0.8f) cc.a = blink;
            Round(new Rect(nx + i * cw, ny, cw - 3f * u, nh), cc, 3f * u);
        }

        if (phase == Phase.Turning)
        {
            float k = Mathf.Clamp01(phaseTimer / turnTime);
            float bw2 = (pw - 36f * u) * k;
            if (bw2 > 2f) Round(new Rect(px + 18f * u, py + ph - 7f * u, bw2, 4f * u), new Color(1f, 0.62f, 0.2f, 0.95f), 2f * u);
        }

        if ((InZone() || BubbleStorm.Trapped) && (phase == Phase.Turning || phase == Phase.Watching || phase == Phase.Locking))
        {
            bool hid = hiddenNow;
            string hs = hid ? "HIDDEN" : "EXPOSED";
            Color hc = hid ? new Color(0.3f, 0.85f, 0.45f, 1f) : new Color(0.95f, 0.2f, 0.15f, blink);
            Rect bd = new Rect(px + pw - 150f * u, py + 14f * u, 128f * u, 36f * u);
            Round(bd, new Color(hc.r * 0.35f, hc.g * 0.35f, hc.b * 0.35f, 0.95f), 18f * u);
            Ring(bd, hc, 18f * u, 2f * u);
            GUIStyle hs2 = Text(Mathf.RoundToInt(20f * u), new Color(1f, 1f, 1f, hc.a));
            GUI.Label(bd, hs, hs2);
        }
    }
}
