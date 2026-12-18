using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class RowBoat : MonoBehaviour
{
    public float length = 4.2f;
    public float beam = 0.78f;
    public Material wood;
    public Material woodLight;
    public Material rope;
    public Vector3 drift = new Vector3(0f, 0f, 0.35f);
    public float bobSmooth = 4f;
    public float floatOffset = 0f;
    public float floatHeight = 0.3f;

    public float FloorY { get; private set; }
    public Transform Visual { get; private set; }

    Vector3 basePos;
    float pitch, roll, lift;

    void OnEnable()
    {
        Build();
        basePos = transform.position;
    }

    float HalfW(float u)
    {
        if (u <= 0.45f) return beam - 0.16f * Mathf.Pow((0.45f - u) / 0.45f, 2f);
        float k = (u - 0.45f) / 0.55f;
        return beam * Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));
    }

    float Top(float u) { return 0.38f + 0.24f * u * u * u; }
    float Bottom(float u) { return -0.22f + 0.17f * Mathf.Pow(Mathf.Max(0f, (u - 0.6f) / 0.4f), 2f); }

    void Build()
    {
        Transform old = transform.Find("Visual");
        if (old != null) DestroyImmediate(old.gameObject);
        foreach (Collider c in GetComponents<Collider>()) DestroyImmediate(c);

        Material w = wood != null ? wood : Mat(new Color(0.5f, 0.3f, 0.16f));
        Material wl = woodLight != null ? woodLight : Mat(new Color(0.72f, 0.52f, 0.32f));
        Material rp = rope != null ? rope : Mat(new Color(0.85f, 0.78f, 0.6f));

        GameObject vis = new GameObject("Visual");
        vis.hideFlags = HideFlags.DontSave;
        vis.transform.SetParent(transform, false);
        Visual = vis.transform;

        GameObject hull = new GameObject("Hull", typeof(MeshFilter), typeof(MeshRenderer));
        hull.transform.SetParent(vis.transform, false);
        hull.GetComponent<MeshFilter>().sharedMesh = HullMesh();
        hull.GetComponent<MeshRenderer>().sharedMaterials = new[] { w, wl, w };

        FloorY = Bottom(0.3f) + 0.09f;
        Box(vis.transform, "Floor", new Vector3(0f, FloorY - 0.03f, -0.15f), new Vector3(HalfW(0.3f) * 1.25f, 0.06f, length * 0.74f), wl);
        foreach (float u in new[] { 0.27f, 0.64f })
        {
            float z = -length / 2f + u * length;
            Box(vis.transform, "Seat", new Vector3(0f, Top(u) - 0.13f, z), new Vector3(HalfW(u) * 1.9f, 0.05f, 0.28f), w);
        }
        float zs = -length / 2f + 0.05f * length;
        Box(vis.transform, "Stern Seat", new Vector3(0f, Top(0.05f) - 0.14f, zs + 0.22f), new Vector3(HalfW(0.05f) * 1.85f, 0.05f, 0.45f), w);
        for (int s = -1; s <= 1; s += 2)
        {
            GameObject oar = new GameObject("Oar", typeof(MeshFilter), typeof(MeshRenderer));
            oar.transform.SetParent(vis.transform, false);
            oar.transform.localPosition = new Vector3(s * 0.32f, Top(0.5f) - 0.06f, 0.25f);
            oar.transform.localRotation = Quaternion.Euler(0f, s * 8f, 0f);
            Box(oar.transform, "Shaft", Vector3.zero, new Vector3(0.06f, 0.06f, 2.5f), wl);
            Box(oar.transform, "Blade", new Vector3(0f, 0f, 1.25f), new Vector3(0.2f, 0.035f, 0.55f), w);
            DestroyImmediate(oar.GetComponent<MeshRenderer>());
            DestroyImmediate(oar.GetComponent<MeshFilter>());
        }
        for (int s = -1; s <= 1; s += 2)
        {
            float z = -length / 2f + 0.55f * length;
            Box(vis.transform, "Oarlock", new Vector3(s * HalfW(0.55f), Top(0.55f) + 0.04f, z), new Vector3(0.06f, 0.08f, 0.06f), rp);
        }
        GameObject coil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        DestroyImmediate(coil.GetComponent<Collider>());
        coil.name = "Rope Coil";
        coil.transform.SetParent(vis.transform, false);
        coil.transform.localPosition = new Vector3(0.18f, FloorY + 0.03f, length * 0.33f);
        coil.transform.localScale = new Vector3(0.38f, 0.03f, 0.38f);
        coil.GetComponent<Renderer>().sharedMaterial = rp;

        BoxCollider floor = gameObject.AddComponent<BoxCollider>();
        floor.center = new Vector3(0f, FloorY - 0.05f, -0.15f);
        floor.size = new Vector3(HalfW(0.3f) * 1.4f, 0.1f, length * 0.78f);
        for (int s = -1; s <= 1; s += 2)
        {
            BoxCollider wall = gameObject.AddComponent<BoxCollider>();
            wall.center = new Vector3(s * (HalfW(0.4f) + 0.03f), FloorY + 0.25f, 0f);
            wall.size = new Vector3(0.08f, 0.5f, length * 0.8f);
        }
    }

    Mesh HullMesh()
    {
        const int N = 20;
        const int K = 7;
        List<Vector3> v = new List<Vector3>();
        List<int> outer = new List<int>(), inner = new List<int>(), rim = new List<int>();
        Vector3[,] p = new Vector3[N + 1, K];
        for (int j = 0; j <= N; j++)
        {
            float u = j / (float)N;
            float z = -length / 2f + u * length;
            float w = HalfW(u), top = Top(u), bot = Bottom(u), h = top - bot;
            p[j, 0] = new Vector3(-w, top, z);
            p[j, 1] = new Vector3(-w * 0.96f, top - h * 0.45f, z);
            p[j, 2] = new Vector3(-w * 0.72f, bot + h * 0.12f, z);
            p[j, 3] = new Vector3(0f, bot, z);
            p[j, 4] = new Vector3(w * 0.72f, bot + h * 0.12f, z);
            p[j, 5] = new Vector3(w * 0.96f, top - h * 0.45f, z);
            p[j, 6] = new Vector3(w, top, z);
        }
        int Add(Vector3 a) { v.Add(a); return v.Count - 1; }
        for (int j = 0; j < N; j++)
            for (int k = 0; k < K - 1; k++)
            {
                int a = Add(p[j, k]), b = Add(p[j, k + 1]), c = Add(p[j + 1, k]), d = Add(p[j + 1, k + 1]);
                outer.AddRange(new[] { a, b, c, b, d, c });
                Vector3 shrink(Vector3 q, float u) => new Vector3(q.x * 0.9f, q.y + (q.y < 0.1f ? 0.04f : 0f), q.z);
                int ia = Add(shrink(p[j, k], 0)), ib = Add(shrink(p[j, k + 1], 0)), ic = Add(shrink(p[j + 1, k], 0)), id = Add(shrink(p[j + 1, k + 1], 0));
                inner.AddRange(new[] { ia, ic, ib, ib, ic, id });
            }
        Vector3 center = new Vector3(0f, (Top(0f) + Bottom(0f)) * 0.5f, -length / 2f);
        for (int k = 0; k < K - 1; k++)
        {
            int c = Add(center), a = Add(p[0, k]), b = Add(p[0, k + 1]);
            outer.AddRange(new[] { c, b, a });
            int c2 = Add(center + Vector3.forward * 0.04f), a2 = Add(p[0, k] + Vector3.forward * 0.04f), b2 = Add(p[0, k + 1] + Vector3.forward * 0.04f);
            inner.AddRange(new[] { c2, a2, b2 });
        }
        for (int side = 0; side < 2; side++)
        {
            int kk = side == 0 ? 0 : K - 1;
            for (int j = 0; j < N; j++)
            {
                Vector3 o0 = p[j, kk], o1 = p[j + 1, kk];
                Vector3 i0 = new Vector3(o0.x * 0.9f, o0.y, o0.z), i1 = new Vector3(o1.x * 0.9f, o1.y, o1.z);
                Vector3 up = Vector3.up * 0.03f;
                int a = Add(o0 + up), b = Add(o1 + up), c = Add(i0 + up), d = Add(i1 + up);
                if (side == 0) rim.AddRange(new[] { a, b, c, c, b, d });
                else rim.AddRange(new[] { a, c, b, c, d, b });
            }
        }
        Mesh m = new Mesh { name = "RowBoatHull" };
        m.SetVertices(v);
        m.subMeshCount = 3;
        m.SetTriangles(outer, 0);
        m.SetTriangles(inner, 1);
        m.SetTriangles(rim, 2);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(g.GetComponent<Collider>());
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }

    static Material Mat(Color c)
    {
        Material m = new Material(Shader.Find("Standard"));
        m.color = c;
        m.SetFloat("_Glossiness", 0.25f);
        return m;
    }

    void Update()
    {
        if (!Application.isPlaying) return;
        basePos += drift * Time.deltaTime;
        Vector3 f = transform.forward, r = transform.right;
        float hb = OceanSurface.Height(basePos + f * length * 0.4f);
        float hs = OceanSurface.Height(basePos - f * length * 0.4f);
        float hl = OceanSurface.Height(basePos - r * beam);
        float hr = OceanSurface.Height(basePos + r * beam);
        float avg = (hb + hs + hl + hr) * 0.25f;
        float crest = Mathf.Max(Mathf.Max(hb, hs), Mathf.Max(hl, hr));
        float y = avg + (crest - avg) * 0.5f + floatHeight + floatOffset;
        float k = 1f - Mathf.Exp(-Time.deltaTime * bobSmooth);
        lift = Mathf.Lerp(lift, y, k);
        pitch = Mathf.Lerp(pitch, Mathf.Atan2(hs - hb, length * 0.8f) * Mathf.Rad2Deg, k);
        roll = Mathf.Lerp(roll, Mathf.Atan2(hl - hr, beam * 2f) * Mathf.Rad2Deg, k);
        transform.position = new Vector3(basePos.x, lift, basePos.z);
        Vector3 e = transform.eulerAngles;
        transform.rotation = Quaternion.Euler(pitch, e.y, roll);
    }

    public void SetBase(Vector3 p)
    {
        basePos = p;
    }
}
