using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class LighthouseTower : MonoBehaviour
{
    public float balconyY = 200f;
    public float climbHeight = 70f;
    public float baseRadius = 16f;
    public float topRadius = 7.5f;
    public float landingAngle = 0f;
    public int seed = 7;
    public float stepRise = 0.42f;
    public float jumpRise = 0.55f;
    public float jumpGap = 2.3f;

    public struct Piece
    {
        public Vector3 center;
        public Vector3 size;
        public float yaw;
        public bool rest;
        public int order;
    }

    [System.NonSerialized] public List<Piece> pieces = new List<Piece>();
    public float TopY { get { return balconyY + climbHeight; } }

    Transform built;
    Material mat, glass, beam;

    static readonly Color White = new Color(0.93f, 0.92f, 0.88f);
    static readonly Color Red = new Color(0.72f, 0.14f, 0.12f);
    static readonly Color Stone = new Color(0.5f, 0.48f, 0.44f);
    static readonly Color Wood = new Color(0.45f, 0.3f, 0.18f);
    static readonly Color Iron = new Color(0.18f, 0.19f, 0.2f);

    public float RadiusAt(float y)
    {
        return Mathf.Lerp(baseRadius, topRadius, Mathf.Clamp01(y / Mathf.Max(1f, TopY)));
    }

    public Vector3 ImpactPoint(Vector3 from)
    {
        Vector3 d = new Vector3(from.x - transform.position.x, 0f, from.z - transform.position.z);
        if (d.sqrMagnitude < 0.01f) d = Vector3.right;
        d.Normalize();
        float y = balconyY + 2.6f;
        return transform.position + d * (RadiusAt(y) - 0.2f) + Vector3.up * y;
    }

    public Vector3 LandingPoint()
    {
        float a = landingAngle * Mathf.Deg2Rad;
        return transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (RadiusAt(balconyY) + 2.5f) + Vector3.up * balconyY;
    }

    public Vector3 Axis { get { return new Vector3(transform.position.x, 0f, transform.position.z); } }

    void OnEnable()
    {
        Build();
    }

    void OnValidate()
    {
        if (!isActiveAndEnabled) return;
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
        Transform old = transform.Find("Lighthouse Built");
        if (old != null) DestroyImmediate(old.gameObject);
        GameObject root = new GameObject("Lighthouse Built");
        root.hideFlags = HideFlags.DontSave;
        root.transform.SetParent(transform, false);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        built = root.transform;

        Shader vc = Shader.Find("OnlyClimb/VertexColor");
        mat = new Material(vc != null ? vc : Shader.Find("Standard")) { hideFlags = HideFlags.DontSave };
        mat.SetFloat("_Glossiness", 0.15f);
        glass = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave, color = new Color(0.75f, 0.9f, 1f, 0.35f) };
        beam = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave, color = new Color(1f, 0.92f, 0.6f, 0.22f) };

        Random.State keep = Random.state;
        Random.InitState(seed);
        BuildRock();
        BuildTower();
        BuildBalcony(balconyY, 5.5f, true, "Landing Balcony");
        BuildRoute();
        BuildTop();
        Random.state = keep;
    }

    GameObject Part(string name, Mesh m, Material mt, bool convexCollider)
    {
        GameObject g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.hideFlags = HideFlags.DontSave;
        g.transform.SetParent(built, false);
        g.GetComponent<MeshFilter>().sharedMesh = m;
        g.GetComponent<MeshRenderer>().sharedMaterial = mt;
        if (convexCollider)
        {
            MeshCollider mc = g.AddComponent<MeshCollider>();
            mc.sharedMesh = m;
        }
        return g;
    }

    void BuildRock()
    {
        SeaMesh m = new SeaMesh();
        float r = baseRadius * 2.6f;
        Color top = new Color(0.42f, 0.4f, 0.37f), bottom = new Color(0.22f, 0.24f, 0.22f);
        m.Blob(new Vector3(0f, -4f, 0f), new Vector3(r, 16f, r * 0.9f), top, bottom, 18, 9, 0.5f, seed);
        for (int i = 0; i < 9; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            Vector3 c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r * Random.Range(0.7f, 1.1f);
            float s = Random.Range(5f, 12f);
            m.Blob(c + Vector3.up * Random.Range(-2f, 3f), new Vector3(s, s * Random.Range(0.6f, 1.3f), s), top, bottom, 9, 6, 0.6f, seed + i);
        }
        Part("Rock Island", m.Build("Lighthouse Rock"), mat, true);
    }

    void BuildTower()
    {
        SeaMesh m = new SeaMesh();
        int seg = 28;
        float top = TopY;
        int bands = 12;
        float y0 = -6f;
        int rings = 60;
        Vector3[][] rr = new Vector3[rings + 1][];
        for (int i = 0; i <= rings; i++)
        {
            float y = Mathf.Lerp(y0, top, i / (float)rings);
            float r = RadiusAt(y);
            rr[i] = new Vector3[seg];
            for (int k = 0; k < seg; k++)
            {
                float th = k / (float)seg * Mathf.PI * 2f;
                rr[i][k] = new Vector3(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r);
            }
        }
        for (int i = 0; i < rings; i++)
        {
            float y = Mathf.Lerp(y0, top, (i + 0.5f) / rings);
            bool red = Mathf.FloorToInt(Mathf.Max(0f, y) / (top / bands)) % 2 == 1;
            for (int k = 0; k < seg; k++)
            {
                int k2 = (k + 1) % seg;
                float grime = Mathf.PerlinNoise(k * 0.4f, y * 0.05f);
                Color c = y < 8f ? Stone : (red ? Red : White);
                c *= 0.82f + grime * 0.22f;
                if (Mathf.PerlinNoise(k * 0.9f + 3f, y * 0.21f) > 0.78f) c *= 0.7f;
                m.Quad(rr[i][k], rr[i + 1][k], rr[i + 1][k2], rr[i][k2], c);
            }
        }
        for (float y = 20f; y < top - 6f; y += 17f)
        {
            float a = (y * 37f) % 360f * Mathf.Deg2Rad;
            float r = RadiusAt(y) + 0.05f;
            Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            m.Face(n * r + Vector3.up * y, n, Vector3.up, 0.9f, 1.6f, new Color(0.08f, 0.1f, 0.14f));
        }
        Part("Tower", m.Build("Lighthouse Tower"), mat, true);
    }

    void BuildBalcony(float y, float depth, bool rails, string name)
    {
        SeaMesh m = new SeaMesh();
        int seg = 40;
        float rin = RadiusAt(y) - 0.3f, rout = RadiusAt(y) + depth;
        float th = 0.6f;
        for (int k = 0; k < seg; k++)
        {
            float a0 = k / (float)seg * Mathf.PI * 2f, a1 = (k + 1) / (float)seg * Mathf.PI * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Vector3 up = Vector3.up * y, dn = Vector3.up * (y - th);
            m.Quad(d0 * rin + up, d1 * rin + up, d1 * rout + up, d0 * rout + up, Iron * 1.6f);
            m.Quad(d0 * rout + dn, d1 * rout + dn, d1 * rin + dn, d0 * rin + dn, Iron);
            m.Quad(d0 * rout + up, d1 * rout + up, d1 * rout + dn, d0 * rout + dn, Iron * 1.2f);
            if (rails && k % 2 == 0)
            {
                Vector3 p = d0 * (rout - 0.15f) + up;
                m.Box(p - new Vector3(0.06f, 0f, 0.06f), p + new Vector3(0.06f, 1.1f, 0.06f), Iron);
            }
        }
        GameObject g = Part(name, m.Build(name), mat, false);
        MeshCollider mc = g.AddComponent<MeshCollider>();
        mc.sharedMesh = g.GetComponent<MeshFilter>().sharedMesh;
        if (rails)
        {
            SeaMesh rm = new SeaMesh();
            for (int k = 0; k < seg; k++)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(k * 360f / seg, landingAngle)) < 20f) continue;
                float a0 = k / (float)seg * Mathf.PI * 2f, a1 = (k + 1) / (float)seg * Mathf.PI * 2f;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 h = Vector3.up * (y + 1.05f);
                rm.Face((d0 + d1) * 0.5f * (rout - 0.15f) + h, (d0 + d1).normalized, Vector3.up, Vector3.Distance(d0, d1) * rout * 0.5f, 0.06f, Iron);
            }
            Part(name + " Rail", rm.Build("Rail"), mat, false);
        }
    }

    void BuildRoute()
    {
        pieces.Clear();
        float y = balconyY + stepRise;
        float ang = landingAngle + 180f + Random.Range(-20f, 20f);
        int order = 311;
        float nextRest = balconyY + 17f;
        int mode = -1;
        SeaMesh m = new SeaMesh();
        while (y < TopY - 6.5f)
        {
            float r = RadiusAt(y) + 1.4f;
            mode = (mode + 1) % 4;
            if (y >= nextRest)
            {
                float arc = 5f;
                AddPiece(m, ang, r + 0.4f, y, new Vector3(arc, 0.4f, 3.4f), true, order++);
                nextRest += 17f;
                ang += arc / r * Mathf.Rad2Deg + 4f;
                y += stepRise;
                continue;
            }
            if (mode == 0 || mode == 2)
            {
                int steps = Random.Range(4, 8);
                for (int s = 0; s < steps && y < TopY - 6.5f; s++)
                {
                    AddPiece(m, ang, r, y, new Vector3(1.7f, 0.3f, 2f), false, 0);
                    ang += 1.75f / r * Mathf.Rad2Deg;
                    y += stepRise;
                }
                ang += jumpGap * Random.Range(0.75f, 1f) / r * Mathf.Rad2Deg;
                y += jumpRise * 0.5f;
            }
            else if (mode == 1)
            {
                for (int s = 0; s < 3 && y < TopY - 6.5f; s++)
                {
                    float out1 = Random.Range(0f, 1.2f);
                    AddPiece(m, ang, r + out1, y, new Vector3(1.6f, 0.3f, 1.6f), false, 0);
                    ang += (1.6f + jumpGap * Random.Range(0.8f, 1f)) / r * Mathf.Rad2Deg;
                    y += jumpRise;
                }
            }
            else
            {
                AddPiece(m, ang, r + 0.6f, y, new Vector3(3.2f, 0.3f, 1.2f), false, 0);
                ang += (3.2f + jumpGap * 0.9f) / r * Mathf.Rad2Deg;
                y += jumpRise;
            }
        }
        float galleryOut = RadiusAt(TopY) + 3.5f;
        int fin = 0;
        while (y < TopY - 0.05f)
        {
            float k = Mathf.Clamp01(fin / 6f);
            float r = Mathf.Lerp(RadiusAt(y) + 1.4f, galleryOut + 1.3f, k);
            float top = Mathf.Min(y, TopY - 0.05f);
            AddPiece(m, ang, r, top, new Vector3(1.8f, 0.3f, 2.2f), false, 0);
            ang += 1.8f / r * Mathf.Rad2Deg;
            y += stepRise;
            fin++;
        }
        GameObject g = Part("Climb Route", m.Build("Route"), mat, false);
        foreach (Piece p in pieces)
        {
            GameObject c = new GameObject("Step");
            c.hideFlags = HideFlags.DontSave;
            c.transform.SetParent(g.transform, false);
            c.transform.localPosition = p.center;
            c.transform.localRotation = Quaternion.Euler(0f, p.yaw, 0f);
            BoxCollider b2 = c.AddComponent<BoxCollider>();
            b2.size = p.size;
        }
    }

    void AddPiece(SeaMesh m, float ang, float r, float y, Vector3 size, bool rest, int order)
    {
        float a = ang * Mathf.Deg2Rad;
        Vector3 c = new Vector3(Mathf.Cos(a) * r, y - size.y * 0.5f, Mathf.Sin(a) * r);
        float yaw = -ang + 90f;
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        pieces.Add(new Piece { center = c, size = size, yaw = yaw, rest = rest, order = order });
        Color top = rest ? new Color(0.35f, 0.55f, 0.6f) : Wood * Random.Range(0.85f, 1.15f);
        Vector3 h = size * 0.5f;
        Vector3[] k =
        {
            c + q * new Vector3(-h.x, -h.y, -h.z), c + q * new Vector3(h.x, -h.y, -h.z), c + q * new Vector3(h.x, -h.y, h.z), c + q * new Vector3(-h.x, -h.y, h.z),
            c + q * new Vector3(-h.x, h.y, -h.z), c + q * new Vector3(h.x, h.y, -h.z), c + q * new Vector3(h.x, h.y, h.z), c + q * new Vector3(-h.x, h.y, h.z)
        };
        m.Quad(k[4], k[7], k[6], k[5], top);
        m.Quad(k[0], k[1], k[2], k[3], Wood * 0.6f);
        m.Quad(k[0], k[4], k[5], k[1], Wood * 0.8f);
        m.Quad(k[1], k[5], k[6], k[2], Wood * 0.8f);
        m.Quad(k[2], k[6], k[7], k[3], Wood * 0.8f);
        m.Quad(k[3], k[7], k[4], k[0], Wood * 0.8f);
        Vector3 wallDir = new Vector3(-c.x, 0f, -c.z).normalized;
        Vector3 brace0 = c + Vector3.down * h.y;
        Vector3 brace1 = new Vector3(c.x, y - 1.6f, c.z) + wallDir * (r - RadiusAt(y));
        m.Fin(brace0 + q * Vector3.left * 0.1f, brace0 + q * Vector3.right * 0.1f, brace1, 0.06f, q * Vector3.forward, Iron);
        if (rest)
        {
            Vector3 post = c + q * new Vector3(0f, h.y, h.z - 0.3f);
            m.Box(post - new Vector3(0.08f, 0f, 0.08f), post + new Vector3(0.08f, 1.6f, 0.08f), Iron);
            m.Blob(post + Vector3.up * 1.8f, Vector3.one * 0.25f, new Color(1f, 0.85f, 0.4f), new Color(1f, 0.85f, 0.4f), 8, 5);
        }
    }

    void BuildTop()
    {
        float y = TopY;
        BuildBalcony(y, 3.5f, true, "Gallery");
        float r = topRadius * 0.75f;
        SeaMesh m = new SeaMesh();
        int seg = 16;
        for (int k = 0; k < seg; k++)
        {
            float a0 = k / (float)seg * Mathf.PI * 2f, a1 = (k + 1) / (float)seg * Mathf.PI * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            m.Box(d0 * r + new Vector3(-0.12f, y, -0.12f), d0 * r + new Vector3(0.12f, y + 6f, 0.12f), Iron);
            m.Quad(d0 * (r + 0.6f) + Vector3.up * (y + 6f), d0 * 0.2f + Vector3.up * (y + 9.5f), d1 * 0.2f + Vector3.up * (y + 9.5f), d1 * (r + 0.6f) + Vector3.up * (y + 6f), Red);
        }
        m.Blob(Vector3.up * (y + 10f), Vector3.one * 0.6f, Iron, Iron, 8, 5);
        Part("Lamp Room", m.Build("Lamp Room"), mat, false);

        SeaMesh gm = new SeaMesh();
        for (int k = 0; k < seg; k++)
        {
            float a0 = k / (float)seg * Mathf.PI * 2f, a1 = (k + 1) / (float)seg * Mathf.PI * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r, d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r;
            gm.Quad(d0 + Vector3.up * y, d0 + Vector3.up * (y + 6f), d1 + Vector3.up * (y + 6f), d1 + Vector3.up * y, Color.white);
        }
        GameObject glassGo = Part("Lamp Glass", gm.Build("Glass"), glass, false);
        CapsuleCollider cc = glassGo.AddComponent<CapsuleCollider>();
        cc.center = Vector3.up * (y + 4f);
        cc.radius = r + 0.1f;
        cc.height = 8f + r * 2f;
        cc.direction = 1;

        SeaMesh fm = new SeaMesh();
        float fr = RadiusAt(y) + 0.2f;
        int fs = 32;
        Color floor = new Color(0.36f, 0.34f, 0.32f);
        for (int k = 0; k < fs; k++)
        {
            float a0 = k / (float)fs * Mathf.PI * 2f, a1 = (k + 1) / (float)fs * Mathf.PI * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * fr, d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * fr;
            Color c = (k % 2 == 0 ? floor : floor * 0.9f);
            fm.Tri(Vector3.up * (y + 0.02f), d0 + Vector3.up * (y + 0.02f), d1 + Vector3.up * (y + 0.02f), c);
            fm.Tri(Vector3.up * (y - 0.4f), d1 + Vector3.up * (y - 0.4f), d0 + Vector3.up * (y - 0.4f), c * 0.7f);
            fm.Quad(d0 + Vector3.up * (y + 0.02f), d0 + Vector3.up * (y - 0.4f), d1 + Vector3.up * (y - 0.4f), d1 + Vector3.up * (y + 0.02f), c * 0.8f);
        }
        GameObject floorGo = Part("Lamp Floor", fm.Build("Lamp Floor"), mat, false);
        MeshCollider fc = floorGo.AddComponent<MeshCollider>();
        fc.sharedMesh = floorGo.GetComponent<MeshFilter>().sharedMesh;
        fc.convex = true;

        SeaMesh lamp = new SeaMesh();
        lamp.Blob(Vector3.up * (y + 3f), new Vector3(1.6f, 2f, 1.6f), new Color(1f, 0.95f, 0.7f), new Color(1f, 0.85f, 0.5f), 12, 8);
        GameObject lg = Part("Lamp", lamp.Build("Lamp"), mat, false);
        Material lm = new Material(mat) { hideFlags = HideFlags.DontSave };
        lm.SetColor("_Emission", new Color(1f, 0.85f, 0.5f) * 0.4f);
        lg.GetComponent<MeshRenderer>().sharedMaterial = lm;

        SeaMesh bm = new SeaMesh();
        float L = 140f;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 o = Vector3.up * (y + 3f);
            Vector3 f = Vector3.forward * s * L;
            bm.Quad(o + Vector3.up * 0.6f, o + f + Vector3.up * 14f, o + f - Vector3.up * 14f, o - Vector3.up * 0.6f, Color.white);
            bm.Quad(o + Vector3.right * 0.6f, o + f + Vector3.right * 14f, o + f - Vector3.right * 14f, o - Vector3.right * 0.6f, Color.white);
        }
        GameObject beamGo = Part("Lamp Beam", bm.Build("Beam"), beam, false);
        beamGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beamGo.SetActive(false);
    }

    public GameObject Beam()
    {
        Transform t = built != null ? built.Find("Lamp Beam") : null;
        return t != null ? t.gameObject : null;
    }

    public Material LampMaterial()
    {
        Transform t = built != null ? built.Find("Lamp") : null;
        return t != null ? t.GetComponent<MeshRenderer>().sharedMaterial : null;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.8f);
        Vector3 c = transform.position;
        float a = landingAngle * Mathf.Deg2Rad;
        Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (RadiusAt(balconyY) + 2.5f) + Vector3.up * balconyY;
        Gizmos.DrawWireSphere(p, 1.5f);
    }
}
