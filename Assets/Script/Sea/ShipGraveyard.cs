using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[ExecuteAlways]
public class ShipGraveyard : MonoBehaviour
{
    public Vector3 landing;
    public Vector3 approach = Vector3.forward;
    public float nestHeight = 82f;
    public int nodes = 5;
    public float nodeRadius = 46f;
    public int seed = 5;
    public float stepRise = 0.42f;
    public float jumpRise = 0.55f;
    public float jumpGap = 2.3f;
    public int firstRestOrder = 402;
    public int checkpointEvery = 3;
    [HideInInspector] public int layout;

    public struct Piece
    {
        public Vector3 center;
        public Vector3 size;
        public float yaw;
        public float pitch;
        public bool rest;
        public int order;
        public Transform tr;
    }

    [System.NonSerialized] public List<Piece> pieces = new List<Piece>();
    [System.NonSerialized] public List<Vector3> nodePoints = new List<Vector3>();
    [System.NonSerialized] public Vector3 stairBase;
    [System.NonSerialized] public Vector3 HomeDir = Vector3.forward;
    [System.NonSerialized] public Vector3 CrabSpot;
    [System.NonSerialized] public List<Vector3> booths = new List<Vector3>();
    public float crabDistance = 66f;
    public float boothSpacing = 15f;
    public Vector3 CrabEye { get { return CrabSpot + Vector3.up * 30f; } }
    struct BoxSpec { public Vector3 c, size; public Quaternion q; }
    readonly List<BoxSpec> boxes = new List<BoxSpec>();
    Vector3 lastRouteCenter;
    public Vector3 NestPoint { get { return nodePoints.Count > 0 ? nodePoints[nodePoints.Count - 1] : transform.position; } }

    Transform built;
    Material mat, glowMat;
    SeaMesh glowMesh;
    float sandTime;
    bool hinted, recovering;
    float fade;
    int lastOrder;
    PlayerController player;

    static readonly Color Wood = new Color(0.42f, 0.29f, 0.17f);
    static readonly Color WoodDark = new Color(0.25f, 0.17f, 0.1f);
    static readonly Color Rope = new Color(0.62f, 0.52f, 0.36f);
    static readonly Color Iron = new Color(0.22f, 0.22f, 0.24f);
    static readonly Color Rust = new Color(0.45f, 0.24f, 0.13f);
    static readonly Color Sand = new Color(0.84f, 0.76f, 0.56f);

    void OnEnable()
    {
        Build();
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

    public void ComputeNodes()
    {
        if (layout < 250)
        {
            layout = 250;
            nodes = 10;
            nestHeight = 130f;
        }
        nodePoints.Clear();
        Vector3 c = transform.position;
        c.y = 0f;
        Vector3 l = landing;
        nodePoints.Add(l);
        Vector3 fromC = new Vector3(l.x - c.x, 0f, l.z - c.z);
        float a0 = Mathf.Atan2(fromC.z, fromC.x);
        for (int i = 1; i <= nodes; i++)
        {
            float k = i / (float)nodes;
            float ang = a0 + k * Mathf.PI * 0.39f * nodes;
            float r = i == nodes ? 0f : nodeRadius * Mathf.Lerp(1f, 0.7f, k);
            nodePoints.Add(c + new Vector3(Mathf.Cos(ang) * r, l.y, Mathf.Sin(ang) * r));
        }
        float[] cum = new float[nodePoints.Count];
        for (int i = 1; i < nodePoints.Count; i++)
        {
            Vector3 d = nodePoints[i] - nodePoints[i - 1];
            d.y = 0f;
            cum[i] = cum[i - 1] + d.magnitude;
        }
        float total = Mathf.Max(1f, cum[cum.Length - 1]);
        for (int i = 1; i < nodePoints.Count; i++)
        {
            Vector3 q = nodePoints[i];
            q.y = Mathf.Lerp(l.y, nestHeight, cum[i] / total);
            nodePoints[i] = q;
        }
    }

    public void Build()
    {
        Transform old = transform.Find("Graveyard Built");
        if (old != null) DestroyImmediate(old.gameObject);
        GameObject root = new GameObject("Graveyard Built");
        root.hideFlags = HideFlags.DontSave;
        root.transform.SetParent(transform, false);
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;
        built = root.transform;
        Shader vc = Shader.Find("OnlyClimb/VertexColor");
        mat = new Material(vc != null ? vc : Shader.Find("Standard")) { hideFlags = HideFlags.DontSave };
        mat.SetFloat("_Glossiness", 0.2f);
        mat.SetColor("_Emission", Color.black);
        glowMat = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
        glowMesh = new SeaMesh();
        Random.State keep = Random.state;
        Random.InitState(seed);
        ComputeNodes();
        Vector3 cc = transform.position;
        cc.y = 0f;
        Vector3 lf = landing - cc;
        float la = Mathf.Atan2(lf.z, lf.x) + Mathf.PI * 1.775f;
        HomeDir = new Vector3(Mathf.Cos(la), 0f, Mathf.Sin(la));
        CrabSpot = cc + HomeDir * crabDistance;
        CrabSpot.y = Mathf.Max(GroundY(CrabSpot), -2f);
        boxes.Clear();
        booths.Clear();
        BuildReef();
        BuildRoute();
        BuildNest();
        GameObject gl = Part("Lanterns", glowMesh.Build("Lanterns"), false);
        gl.GetComponent<MeshRenderer>().sharedMaterial = glowMat;
        Random.state = keep;
    }

    GameObject Part(string name, Mesh m, bool meshCollider)
    {
        GameObject g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.hideFlags = HideFlags.DontSave;
        g.transform.SetParent(built, false);
        g.GetComponent<MeshFilter>().sharedMesh = m;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (meshCollider) g.AddComponent<MeshCollider>().sharedMesh = m;
        return g;
    }

    void BuildReef()
    {
        SeaMesh m = new SeaMesh();
        Vector3 c = transform.position;
        c.y = 0f;
        int rings = 14, seg = 48;
        float R = nodeRadius * 2.1f;
        Vector3[,] p = new Vector3[rings + 1, seg];
        for (int i = 0; i <= rings; i++)
        {
            float u = i / (float)rings;
            for (int k = 0; k < seg; k++)
            {
                float th = k / (float)seg * Mathf.PI * 2f;
                float edge = 0.8f + 0.35f * Mathf.PerlinNoise(seed + Mathf.Cos(th) * 1.5f, Mathf.Sin(th) * 1.5f);
                float r = u * R * edge;
                float y = u < 0.8f ? 2.2f + (1f - u) * 2.5f + Mathf.PerlinNoise(Mathf.Cos(th) * r * 0.05f + 3f, Mathf.Sin(th) * r * 0.05f) * 2f : Mathf.Lerp(2.2f, -4f, (u - 0.8f) / 0.2f);
                p[i, k] = c + new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r);
            }
        }
        for (int i = 0; i < rings; i++)
            for (int k = 0; k < seg; k++)
            {
                int k2 = (k + 1) % seg;
                float h = (p[i, k].y + p[i + 1, k].y) * 0.5f;
                Color col = h < 1.5f ? new Color(0.62f, 0.55f, 0.4f) : Sand * (0.9f + 0.1f * Mathf.PerlinNoise(i * 0.7f, k * 0.5f));
                m.Tri(p[i, k], p[i, k2], p[i + 1, k2], col);
                m.Tri(p[i, k], p[i + 1, k2], p[i + 1, k], col);
            }
        for (int i = 0; i < 26; i++)
        {
            float th = Random.value * Mathf.PI * 2f;
            float r = Random.Range(0.25f, 0.95f) * R;
            Vector3 q = c + new Vector3(Mathf.Cos(th) * r, 2f, Mathf.Sin(th) * r);
            float s = Random.Range(1.5f, 4.5f);
            Color coral = Random.value < 0.5f ? new Color(0.85f, 0.42f, 0.38f) : new Color(0.55f, 0.32f, 0.5f);
            m.Blob(q, new Vector3(s, s * 0.6f, s), Random.value < 0.6f ? new Color(0.4f, 0.38f, 0.35f) : coral, new Color(0.3f, 0.3f, 0.28f), 8, 5, 0.5f, i);
        }
        for (int i = 0; i < 16; i++)
        {
            float th = Random.value * Mathf.PI * 2f;
            float r = Random.Range(0.2f, 0.85f) * R;
            Vector3 q = c + new Vector3(Mathf.Cos(th) * r, 3f, Mathf.Sin(th) * r);
            Vector3 d = Quaternion.Euler(Random.Range(-30f, 30f), Random.value * 360f, 0f) * Vector3.forward;
            float len = Random.Range(3f, 7f);
            m.Fin(q - d * len * 0.5f + Vector3.up * 0.2f, q - d * len * 0.5f - Vector3.up * 0.2f, q + d * len * 0.5f, 0.15f, Vector3.Cross(d, Vector3.up), new Color(0.88f, 0.86f, 0.8f));
        }
        Part("Reef", m.Build("Reef"), true);
    }

    struct Sec
    {
        public int kind;
        public float len;
    }

    List<Sec> PlanSections(float lw)
    {
        List<Sec> secs = new List<Sec>();
        float pos = 0f, since = 0f;
        int guard = 0;
        while (pos < lw - 0.01f && guard++ < 80)
        {
            float remain = lw - pos;
            float rl = Random.Range(5f, 7.5f);
            if (remain < rl + 5f) rl = remain;
            secs.Add(new Sec { kind = 0, len = rl });
            pos += rl;
            since += rl;
            remain = lw - pos;
            if (remain <= 0.01f) break;
            bool bay = since >= boothSpacing;
            float cl = bay ? 5.5f : jumpGap;
            if (remain < cl + 4f)
            {
                Sec last = secs[secs.Count - 1];
                last.len += remain;
                secs[secs.Count - 1] = last;
                break;
            }
            secs.Add(new Sec { kind = bay ? 1 : 2, len = cl });
            pos += cl;
            if (bay) since = 0f;
        }
        return secs;
    }

    void BuildRoute()
    {
        pieces.Clear();
        SeaMesh m = new SeaMesh();
        int order = firstRestOrder;
        float width = 4.4f;
        AddPiece(m, landing, Yaw(nodePoints.Count > 1 ? nodePoints[1] - landing : approach), new Vector3(7f, 0.5f, 6f), false, 0, true);
        AddStairs(m);
        for (int n = 0; n < nodePoints.Count - 1; n++)
        {
            Vector3 a = nodePoints[n], b = nodePoints[n + 1];
            Vector3 flat = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float dist = flat.magnitude;
            Vector3 dir = flat / Mathf.Max(0.01f, dist);
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            bool last = n == nodePoints.Count - 2;
            float startPad = 3f, endPad = last ? 3.1f : 3.3f;
            List<Sec> secs = PlanSections(dist - startPad - endPad);
            float gapRise = jumpRise * 0.8f;
            int gaps = 0;
            float rampLen = 0f;
            foreach (Sec sc in secs)
            {
                if (sc.kind == 2) gaps++;
                else if (sc.kind == 0) rampLen += sc.len;
            }
            float slope = Mathf.Max(0f, b.y - a.y - gaps * gapRise) / Mathf.Max(1f, rampLen);
            float yaw = Yaw(dir);
            float along = startPad;
            float y = a.y;
            foreach (Sec sc in secs)
            {
                Vector3 p0 = a + dir * along;
                p0.y = y;
                if (sc.kind == 0)
                {
                    float rise = slope * sc.len;
                    AddRamp(m, p0, dir, sc.len, rise, width);
                    y += rise;
                }
                else if (sc.kind == 1)
                {
                    Vector3 mid = a + dir * (along + sc.len * 0.5f);
                    mid.y = y;
                    AddPiece(m, mid, yaw, new Vector3(7.2f, 0.4f, sc.len), false, 0, true);
                    SideBooth(m, mid, side);
                }
                else y += gapRise;
                along += sc.len;
            }
            if (!last)
            {
                Vector3 rp = b;
                AddPiece(m, rp, yaw, new Vector3(8f, 0.5f, 8f), true, order++, true);
                Vector3 next = nodePoints[n + 2] - b;
                next.y = 0f;
                DeckBooth(m, rp, rp - dir * 3.3f, rp + next.normalized * 3f);
            }
        }
        lastRouteCenter = pieces[pieces.Count - 1].center;
        GameObject g = Part("Climb Route", m.Build("Graveyard Route"), false);
        foreach (BoxSpec b in boxes)
        {
            GameObject bc = new GameObject("Booth Wall");
            bc.hideFlags = HideFlags.DontSave;
            bc.transform.SetParent(g.transform, false);
            bc.transform.position = b.c;
            bc.transform.rotation = b.q;
            bc.AddComponent<BoxCollider>().size = b.size;
        }
        for (int i = 0; i < pieces.Count; i++)
        {
            Piece pc = pieces[i];
            GameObject c = new GameObject(pc.rest ? "Rest Deck" : "Step");
            c.hideFlags = HideFlags.DontSave;
            c.transform.SetParent(g.transform, false);
            c.transform.position = pc.center;
            c.transform.rotation = Quaternion.Euler(-pc.pitch, pc.yaw, 0f);
            c.AddComponent<BoxCollider>().size = pc.size;
            pc.tr = c.transform;
            pieces[i] = pc;
        }
    }

    void AddRamp(SeaMesh m, Vector3 start, Vector3 dir, float len, float rise, float w)
    {
        float L = Mathf.Sqrt(len * len + rise * rise) + 0.15f;
        float pitch = Mathf.Atan2(rise, len) * Mathf.Rad2Deg;
        float yaw = Yaw(dir);
        Quaternion q = Quaternion.Euler(-pitch, yaw, 0f);
        Vector3 topMid = start + dir * (len * 0.5f) + Vector3.up * (rise * 0.5f);
        Vector3 c = topMid - q * Vector3.up * 0.175f;
        pieces.Add(new Piece { center = c, size = new Vector3(w, 0.35f, L), yaw = yaw, pitch = pitch });
        int n = Mathf.Max(2, Mathf.CeilToInt(L / 0.55f));
        float pl = L / n;
        float tone = 0.88f + 0.2f * Random.value;
        for (int i = 0; i < n; i++)
        {
            float z0 = -L * 0.5f + i * pl;
            Color col = (i % 2 == 0 ? Wood : Wood * 0.88f) * tone * (0.94f + 0.1f * Random.value);
            col.a = 1f;
            OBox(m, c, q, new Vector3(-w * 0.5f, -0.175f, z0), new Vector3(w * 0.5f, 0.175f, z0 + pl - 0.05f), col);
        }
        for (int s = -1; s <= 1; s += 2)
        {
            OBox(m, c, q, new Vector3(s * (w * 0.5f - 0.12f) - 0.06f, 0.175f, -L * 0.5f), new Vector3(s * (w * 0.5f - 0.12f) + 0.06f, 0.34f, L * 0.5f), WoodDark);
            OBox(m, c, q, new Vector3(s * w * 0.3f - 0.12f, -0.6f, -L * 0.5f), new Vector3(s * w * 0.3f + 0.12f, -0.175f, L * 0.5f), WoodDark);
        }
    }

    void SideBooth(SeaMesh m, Vector3 top, Vector3 side)
    {
        Vector3 f = CrabEye - top;
        f.y = 0f;
        f.Normalize();
        float s = Vector3.Dot(side, f) >= 0f ? 1f : -1f;
        Booth(m, top + side * s * 1.7f, f);
    }

    void DeckBooth(SeaMesh m, Vector3 center, Vector3 inPoint, Vector3 outPoint)
    {
        Vector3 f = CrabEye - center;
        f.y = 0f;
        f.Normalize();
        Vector3 best = center;
        float bs = -1f;
        for (int k = 0; k < 8; k++)
        {
            Vector3 p = center + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 2.3f;
            float sc = Mathf.Min(Flat(p - inPoint).magnitude, Flat(p - outPoint).magnitude);
            if (sc > bs) { bs = sc; best = p; }
        }
        Booth(m, best, f);
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    public void Booth(SeaMesh m, Vector3 floor, Vector3 f)
    {
        Quaternion q = Quaternion.LookRotation(f);
        float h = 3.1f, hw = 1.4f;
        Color board = new Color(0.5f, 0.42f, 0.32f);
        for (int i = 0; i < 7; i++)
        {
            float x0 = -hw + i * hw * 2f / 7f, x1 = x0 + hw * 2f / 7f - 0.04f;
            Color col = board * (0.85f + 0.2f * Random.value);
            col.a = 1f;
            OBox(m, floor, q, new Vector3(x0, 0f, 0.82f), new Vector3(x1, h - Random.value * 0.25f, 1f), col);
        }
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 3; i++)
            {
                float z0 = 0.82f - (i + 1) * 0.5f, z1 = z0 + 0.46f;
                Color col = board * (0.8f + 0.2f * Random.value);
                col.a = 1f;
                OBox(m, floor, q, new Vector3(s * hw - 0.09f, 0f, z0), new Vector3(s * hw + 0.09f, h - 0.2f, z1), col);
            }
        OBox(m, floor, q, new Vector3(-hw - 0.15f, h, -0.75f), new Vector3(hw + 0.15f, h + 0.15f, 1.05f), WoodDark);
        OBox(m, floor, q, new Vector3(-hw, 0.9f, 0.75f), new Vector3(hw, 1.05f, 0.82f), WoodDark);
        OBox(m, floor, q, new Vector3(-hw, 2.2f, 0.75f), new Vector3(hw, 2.35f, 0.82f), WoodDark);
        Vector3 pole = floor + q * new Vector3(hw - 0.2f, h + 0.15f, 0.9f);
        m.Box(pole - new Vector3(0.04f, 0f, 0.04f), pole + new Vector3(0.04f, 1.6f, 0.04f), Iron);
        Vector3 s1 = q * Vector3.right;
        Color green = new Color(0.2f, 1f, 0.35f, 1f);
        glowMesh.Quad(pole + Vector3.up * 1.55f, pole + Vector3.up * 1.55f - s1 * 1.1f + Vector3.up * -0.15f, pole + Vector3.up * 0.95f - s1 * 1.1f, pole + Vector3.up * 0.9f, green);
        Vector3 c = floor + Vector3.up * (h * 0.5f);
        boxes.Add(new BoxSpec { c = c + q * new Vector3(0f, 0f, 0.91f), size = new Vector3(hw * 2f, h, 0.22f), q = q });
        boxes.Add(new BoxSpec { c = c + q * new Vector3(-hw, 0f, 0.07f), size = new Vector3(0.2f, h, 1.5f), q = q });
        boxes.Add(new BoxSpec { c = c + q * new Vector3(hw, 0f, 0.07f), size = new Vector3(0.2f, h, 1.5f), q = q });
        boxes.Add(new BoxSpec { c = floor + q * new Vector3(0f, h + 0.07f, 0.15f), size = new Vector3(hw * 2f + 0.3f, 0.15f, 1.8f), q = q });
        booths.Add(floor + q * new Vector3(0f, 0f, 0.15f));
    }

    static float Yaw(Vector3 d)
    {
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    void AddPiece(SeaMesh m, Vector3 topCenter, float yaw, Vector3 size, bool rest, int order, bool deck)
    {
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 c = topCenter - Vector3.up * size.y * 0.5f;
        pieces.Add(new Piece { center = c, size = size, yaw = yaw, rest = rest, order = order });
        Vector3 h = size * 0.5f;
        if (deck)
        {
            int planks = Mathf.Max(3, Mathf.RoundToInt(size.x / 0.45f));
            for (int i = 0; i < planks; i++)
            {
                float x0 = -h.x + i * size.x / planks, x1 = x0 + size.x / planks - 0.03f;
                Color col = (i % 2 == 0 ? Wood : Wood * 0.88f) * (0.9f + 0.15f * Random.value);
                OBox(m, c, q, new Vector3(x0, -h.y, -h.z), new Vector3(x1, h.y, h.z), col);
            }
            Post(m, c - Vector3.up * h.y, rest ? 0.34f : 0.26f);
            if (rest)
            {
                Vector3 lp = c + q * new Vector3(h.x - 0.5f, h.y, h.z - 0.5f);
                m.Box(lp - new Vector3(0.07f, 0f, 0.07f), lp + new Vector3(0.07f, 1.8f, 0.07f), Iron);
                m.Box(lp + new Vector3(-0.2f, 1.75f, -0.2f), lp + new Vector3(0.2f, 1.8f, 0.2f), Iron);
                m.Box(lp + new Vector3(-0.2f, 2.25f, -0.2f), lp + new Vector3(0.2f, 2.32f, 0.2f), Iron);
                glowMesh.Blob(lp + Vector3.up * 2.03f, new Vector3(0.16f, 0.2f, 0.16f), new Color(1f, 0.8f, 0.35f, 1f), new Color(1f, 0.7f, 0.3f, 1f), 10, 6);
                OBox(m, c, q, new Vector3(-h.x + 0.4f, h.y, -h.z + 0.4f), new Vector3(-h.x + 1.4f, h.y + 0.9f, -h.z + 1.4f), Wood * 1.1f);
            }
            return;
        }
        int n = Mathf.Max(3, Mathf.RoundToInt(size.x / 0.36f));
        float tone = 0.85f + 0.25f * Random.value;
        for (int i = 0; i < n; i++)
        {
            float x0 = -h.x + i * size.x / n, x1 = x0 + size.x / n - 0.04f;
            float zj = (Random.value - 0.5f) * 0.12f;
            Color col = (i % 2 == 0 ? Wood : Wood * 0.86f) * tone * (0.92f + 0.12f * Random.value);
            col.a = 1f;
            OBox(m, c, q, new Vector3(x0, -h.y * 0.4f, -h.z + zj), new Vector3(x1, h.y, h.z + zj), col);
        }
        for (int s = -1; s <= 1; s += 2)
            OBox(m, c, q, new Vector3(-h.x - 0.05f, -h.y - 0.12f, s * h.z * 0.6f - 0.09f), new Vector3(h.x + 0.05f, -h.y * 0.4f, s * h.z * 0.6f + 0.09f), WoodDark);
        Post(m, c + Vector3.down * h.y, 0.17f);
    }

    void Post(SeaMesh m, Vector3 top, float r)
    {
        float g = GroundY(top) - 0.5f;
        if (top.y <= g) return;
        m.Box(new Vector3(top.x - r, g, top.z - r), new Vector3(top.x + r, top.y, top.z + r), WoodDark);
        m.Box(new Vector3(top.x - r * 1.6f, g, top.z - r * 1.6f), new Vector3(top.x + r * 1.6f, g + 0.9f, top.z + r * 1.6f), WoodDark * 0.8f);
    }

    public float GroundY(Vector3 p)
    {
        Vector3 c = transform.position;
        float dx = p.x - c.x, dz = p.z - c.z;
        float dist = Mathf.Sqrt(dx * dx + dz * dz);
        float th = Mathf.Atan2(dz, dx);
        float R = nodeRadius * 2.1f;
        float edge = 0.8f + 0.35f * Mathf.PerlinNoise(seed + Mathf.Cos(th) * 1.5f, Mathf.Sin(th) * 1.5f);
        float u = dist / (R * edge);
        if (u > 1f) return -4f;
        if (u >= 0.8f) return Mathf.Lerp(2.2f, -4f, (u - 0.8f) / 0.2f);
        return 2.2f + (1f - u) * 2.5f + Mathf.PerlinNoise(Mathf.Cos(th) * dist * 0.05f + 3f, Mathf.Sin(th) * dist * 0.05f) * 2f;
    }

    void AddStairs(SeaMesh m)
    {
        Piece land = pieces[0];
        Quaternion q = Quaternion.Euler(0f, land.yaw, 0f);
        Vector3 side = q * Vector3.right;
        float R = 3f, rise = 0.38f, dth = 24f * Mathf.Deg2Rad;
        Vector3 c = landing + side * (land.size.x * 0.5f + 0.6f + R);
        c.y = 0f;
        float topY = landing.y - 0.35f;
        float ground = GroundY(c);
        int n = Mathf.CeilToInt((topY - (ground + 0.3f)) / rise) + 1;
        float af = Mathf.Atan2(-side.z, -side.x);
        for (int i = 0; i < n; i++)
        {
            int back = n - 1 - i;
            float a = af - back * dth;
            float y = topY - back * rise;
            if (y < ground + 0.1f) continue;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 p = c + d * R + Vector3.up * y;
            float yaw = Yaw(d);
            Quaternion sq = Quaternion.Euler(0f, yaw, 0f);
            Vector3 size = new Vector3(1.45f, 0.25f, 2.3f);
            Vector3 pc = p - Vector3.up * 0.125f;
            pieces.Add(new Piece { center = pc, size = size, yaw = yaw });
            Color col = (i % 2 == 0 ? Wood : Wood * 0.88f);
            col.a = 1f;
            OBox(m, pc, sq, new Vector3(-0.72f, -0.125f, -1.15f), new Vector3(0.72f, 0.125f, 1.15f), col);
            OBox(m, pc, sq, new Vector3(-0.08f, -0.35f, -1.15f), new Vector3(0.08f, -0.125f, 1.15f), WoodDark);
            if (i % 3 == 0)
            {
                Vector3 rp = c + d * (R + 1.05f) + Vector3.up * y;
                m.Box(rp - new Vector3(0.06f, 0f, 0.06f), rp + new Vector3(0.06f, 1.1f, 0.06f), WoodDark);
                Vector3 nd = new Vector3(Mathf.Cos(a + dth * 3f), 0f, Mathf.Sin(a + dth * 3f));
                Vector3 rn = c + nd * (R + 1.05f) + Vector3.up * (y + rise * 3f + 1.05f);
                m.Fin(rp + Vector3.up * 1.05f, rp + Vector3.up * 1.1f, rn, 0.04f, d, Rope);
            }
        }
        float postTop = topY + 2.5f;
        float g = ground - 0.5f;
        m.Box(new Vector3(c.x - 0.45f, g, c.z - 0.45f), new Vector3(c.x + 0.45f, postTop, c.z + 0.45f), WoodDark);
        Color lamp = new Color(1f, 0.8f, 0.35f, 1f);
        glowMesh.Blob(new Vector3(c.x, postTop + 0.3f, c.z), new Vector3(0.25f, 0.3f, 0.25f), lamp, lamp, 10, 6);
        glowMesh.Blob(new Vector3(c.x, ground + 2.4f, c.z) - side * 0.5f, new Vector3(0.2f, 0.25f, 0.2f), lamp, lamp, 10, 6);
        stairBase = c + Vector3.up * ground;
    }

    void AddBeam(SeaMesh m, Vector3 topCenter, Vector3 dir, float len)
    {
        float yaw = Yaw(dir);
        Vector3 size = new Vector3(0.75f, 0.6f, len);
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 c = topCenter - Vector3.up * size.y * 0.5f;
        pieces.Add(new Piece { center = c, size = size, yaw = yaw });
        int seg = 8;
        Vector3[][] rings = new Vector3[2][];
        for (int r = 0; r < 2; r++)
        {
            rings[r] = new Vector3[seg];
            float z = r == 0 ? -len * 0.5f : len * 0.5f;
            for (int k = 0; k < seg; k++)
            {
                float a = k / (float)seg * Mathf.PI * 2f;
                rings[r][k] = c + q * new Vector3(Mathf.Cos(a) * 0.38f, Mathf.Sin(a) * 0.3f, z);
            }
        }
        m.Loft(rings, (x, y) => y % 2 == 0 ? Wood : Wood * 0.9f, true, true);
        Vector3 under = c + Vector3.down * 0.3f;
        Post(m, under + q * new Vector3(0f, 0f, -len * 0.3f), 0.17f);
        Post(m, under + q * new Vector3(0f, 0f, len * 0.3f), 0.17f);
    }

    void AddCrate(SeaMesh m, Vector3 topCenter, float yaw)
    {
        Vector3 size = new Vector3(1.4f, 1.4f, 1.4f);
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 c = topCenter - Vector3.up * 0.7f;
        pieces.Add(new Piece { center = c, size = size, yaw = yaw });
        OBox(m, c, q, -size * 0.5f, size * 0.5f, Wood * 1.05f);
        for (int e = -1; e <= 1; e += 2)
        {
            OBox(m, c, q, new Vector3(-0.72f, -0.72f, e * 0.72f - 0.04f), new Vector3(0.72f, -0.6f, e * 0.72f + 0.04f), WoodDark);
            OBox(m, c, q, new Vector3(-0.72f, 0.6f, e * 0.72f - 0.04f), new Vector3(0.72f, 0.72f, e * 0.72f + 0.04f), WoodDark);
        }
        Post(m, c + Vector3.down * 0.7f, 0.2f);
    }

    void OBox(SeaMesh m, Vector3 c, Quaternion q, Vector3 mn, Vector3 mx, Color col)
    {
        Vector3[] k =
        {
            c + q * new Vector3(mn.x, mn.y, mn.z), c + q * new Vector3(mx.x, mn.y, mn.z), c + q * new Vector3(mx.x, mn.y, mx.z), c + q * new Vector3(mn.x, mn.y, mx.z),
            c + q * new Vector3(mn.x, mx.y, mn.z), c + q * new Vector3(mx.x, mx.y, mn.z), c + q * new Vector3(mx.x, mx.y, mx.z), c + q * new Vector3(mn.x, mx.y, mx.z)
        };
        m.Quad(k[4], k[7], k[6], k[5], col);
        m.Quad(k[0], k[1], k[2], k[3], col * 0.6f);
        m.Quad(k[0], k[4], k[5], k[1], col * 0.8f);
        m.Quad(k[1], k[5], k[6], k[2], col * 0.85f);
        m.Quad(k[2], k[6], k[7], k[3], col * 0.8f);
        m.Quad(k[3], k[7], k[4], k[0], col * 0.85f);
    }

    void BuildNest()
    {
        Vector3 n = NestPoint;
        SeaMesh m = new SeaMesh();
        int seg = 14;
        Vector3[][] mast = new Vector3[2][];
        for (int r = 0; r < 2; r++)
        {
            mast[r] = new Vector3[seg];
            float y = r == 0 ? -2f : n.y + 6f;
            float rad = r == 0 ? 1.1f : 0.55f;
            for (int k = 0; k < seg; k++)
            {
                float a = k / (float)seg * Mathf.PI * 2f;
                mast[r][k] = new Vector3(n.x + Mathf.Cos(a) * rad, y, n.z + Mathf.Sin(a) * rad);
            }
        }
        System.Array.Reverse(mast);
        m.Loft(mast, (x, y) => WoodDark, true, true);
        int ring = 24;
        float rr = 3.6f;
        Vector3 arrive = Vector3.forward;
        if (pieces.Count > 0)
        {
            Vector3 lp = lastRouteCenter - n;
            lp.y = 0f;
            if (lp.sqrMagnitude > 0.01f) arrive = lp.normalized;
        }
        List<Vector3> rails = new List<Vector3>();
        for (int k = 0; k < ring; k++)
        {
            float a0 = k / (float)ring * Mathf.PI * 2f, a1 = (k + 1) / (float)ring * Mathf.PI * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            m.Tri(new Vector3(n.x, n.y, n.z), new Vector3(n.x, n.y, n.z) + d1 * rr, new Vector3(n.x, n.y, n.z) + d0 * rr, Wood);
            Vector3 dm = (d0 + d1).normalized;
            if (Vector3.Angle(dm, arrive) < 26f) continue;
            m.Quad(new Vector3(n.x, n.y, n.z) + d0 * rr, new Vector3(n.x, n.y, n.z) + d1 * rr, new Vector3(n.x, n.y + 1.1f, n.z) + d1 * rr, new Vector3(n.x, n.y + 1.1f, n.z) + d0 * rr, (k % 2 == 0 ? Wood : Wood * 0.9f));
            m.Box(new Vector3(n.x, n.y + 1.1f, n.z) + d0 * rr - new Vector3(0.12f, 0f, 0.12f), new Vector3(n.x, n.y + 1.3f, n.z) + d0 * rr + new Vector3(0.12f, 0f, 0.12f), WoodDark);
            rails.Add(dm);
        }
        for (int k = 0; k < 6; k++)
        {
            float a = k / 6f * Mathf.PI * 2f;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            m.Fin(new Vector3(n.x, n.y + 6f, n.z), new Vector3(n.x, n.y + 6.2f, n.z), new Vector3(n.x, 1f, n.z) + d * Random.Range(18f, 26f), 0.03f, Vector3.Cross(d, Vector3.up), Rope);
        }
        m.Box(new Vector3(n.x - 5f, n.y + 4f, n.z - 0.15f), new Vector3(n.x + 5f, n.y + 4.3f, n.z + 0.15f), WoodDark);
        Vector3 bd1 = Quaternion.Euler(0f, 75f, 0f) * HomeDir, bd2 = Quaternion.Euler(0f, -75f, 0f) * HomeDir;
        Vector3 bd = Vector3.Angle(bd1, arrive) > Vector3.Angle(bd2, arrive) ? bd1 : bd2;
        Vector3 bp = new Vector3(n.x, n.y, n.z) + bd * 2.2f;
        Vector3 bf = CrabEye - bp;
        bf.y = 0f;
        int boxStart = boxes.Count;
        Booth(m, bp, bf.normalized);
        GameObject g = Part("Crows Nest", m.Build("Crows Nest"), false);
        for (int i = boxStart; i < boxes.Count; i++)
        {
            GameObject bc = new GameObject("Booth Wall");
            bc.hideFlags = HideFlags.DontSave;
            bc.transform.SetParent(g.transform, false);
            bc.transform.position = boxes[i].c;
            bc.transform.rotation = boxes[i].q;
            bc.AddComponent<BoxCollider>().size = boxes[i].size;
        }
        GameObject floor = new GameObject("Nest Floor");
        floor.hideFlags = HideFlags.DontSave;
        floor.transform.SetParent(g.transform, false);
        floor.transform.position = new Vector3(n.x, n.y - 0.25f, n.z);
        floor.AddComponent<BoxCollider>().size = new Vector3(rr * 1.42f, 0.5f, rr * 1.42f);
        GameObject floor2 = new GameObject("Nest Floor 2");
        floor2.hideFlags = HideFlags.DontSave;
        floor2.transform.SetParent(g.transform, false);
        floor2.transform.position = floor.transform.position;
        floor2.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
        floor2.AddComponent<BoxCollider>().size = new Vector3(rr * 1.42f, 0.5f, rr * 1.42f);
        foreach (Vector3 d in rails)
        {
            GameObject rc = new GameObject("Nest Rail");
            rc.hideFlags = HideFlags.DontSave;
            rc.transform.SetParent(g.transform, false);
            rc.transform.position = new Vector3(n.x, n.y + 0.65f, n.z) + d * (rr + 0.05f);
            rc.transform.rotation = Quaternion.LookRotation(d);
            rc.AddComponent<BoxCollider>().size = new Vector3(rr * 2f * Mathf.PI / ring + 0.1f, 1.3f, 0.2f);
        }
        GameObject mastCol = new GameObject("Mast Collider");
        mastCol.hideFlags = HideFlags.DontSave;
        mastCol.transform.SetParent(g.transform, false);
        mastCol.transform.position = new Vector3(n.x, n.y * 0.5f - 1f, n.z);
        CapsuleCollider cc = mastCol.AddComponent<CapsuleCollider>();
        cc.radius = 0.9f;
        cc.height = n.y - 1f;
        cc.direction = 1;
    }

    void Start()
    {
        if (!Application.isPlaying) return;
        player = FindObjectOfType<PlayerController>();
        lastOrder = CheckpointManager.CurrentOrder;
        if (GetComponent<HermitKing>() == null) gameObject.AddComponent<HermitKing>();
        if (GetComponent<SeaSolids>() == null) gameObject.AddComponent<SeaSolids>();
    }

    void Update()
    {
        if (!Application.isPlaying || player == null || !player.Active || DolphinEnding.InEnding) return;
        float feet = player.Body != null ? player.Body.bounds.min.y : player.transform.position.y;
        fade = Mathf.MoveTowards(fade, recovering ? 1f : 0f, Time.deltaTime * 3f);
        if (!recovering && Zipline.Landed && player.Body != null && player.Body.enabled)
        {
            Vector3 pp = player.transform.position;
            bool onSand = GroundY(pp) > -1f && feet - GroundY(pp) < 0.8f && feet < landing.y - 4f;
            sandTime = onSand ? sandTime + Time.deltaTime : 0f;
            if (sandTime > 1.2f)
            {
                sandTime = 0f;
                if (lastOrder >= firstRestOrder) StartCoroutine(Recover());
                else if (!hinted) { hinted = true; CheckpointManager.ShowToast("YOU FELL!", "TAKE THE SPIRAL STAIRS BACK UP"); }
            }
        }
        foreach (Piece p in pieces)
        {
            if (!p.rest || p.order <= lastOrder) continue;
            if ((p.order - firstRestOrder) % checkpointEvery != 0) continue;
            float top = p.center.y + p.size.y * 0.5f;
            if (Vector3.Distance(new Vector3(player.transform.position.x, 0f, player.transform.position.z), new Vector3(p.center.x, 0f, p.center.z)) < 3f && Mathf.Abs(feet - top) < 1.2f)
            {
                lastOrder = p.order;
                CheckpointManager.Reach(p.order, SceneManager.GetActiveScene().name, new Vector3(p.center.x, top + 0.3f, p.center.z), player.transform.eulerAngles.y);
                CheckpointManager.ShowToast("CHECKPOINT", "KEEP CLIMBING");
            }
        }
    }

    System.Collections.IEnumerator Recover()
    {
        recovering = true;
        CheckpointManager.ShowToast("YOU FELL!", "BACK TO THE LAST CHECKPOINT");
        yield return new WaitForSeconds(0.4f);
        foreach (Piece p in pieces)
        {
            if (!p.rest || p.order != lastOrder) continue;
            if (player.Body != null) player.Body.enabled = false;
            player.transform.position = new Vector3(p.center.x, p.center.y + p.size.y * 0.5f + 0.1f, p.center.z);
            Physics.SyncTransforms();
            if (player.Body != null) player.Body.enabled = true;
            player.Stun(0.2f);
            break;
        }
        yield return new WaitForSeconds(0.2f);
        recovering = false;
    }

    void OnGUI()
    {
        if (!Application.isPlaying || fade <= 0f) return;
        GUI.color = new Color(0f, 0f, 0f, fade);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), KeyDoorBoot.White);
        GUI.color = Color.white;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
        for (int i = 0; i + 1 < nodePoints.Count; i++) Gizmos.DrawLine(nodePoints[i], nodePoints[i + 1]);
        foreach (Vector3 p in nodePoints) Gizmos.DrawWireSphere(p, 1.5f);
    }
}
