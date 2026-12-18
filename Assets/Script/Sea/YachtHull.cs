using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public class YachtHull : MonoBehaviour
{
    public float length = 72f;
    public float beam = 7.5f;
    public float freeboard = 6.5f;
    public float draft = 3f;
    public Material white;
    public Material navy;
    public Material teak;
    public Material glass;
    public Material steel;
    public float bobAmount = 0.35f;
    public bool colliders = true;

    Vector3 basePos;
    Quaternion baseRot;

    void OnEnable()
    {
        Build();
        basePos = transform.position;
        baseRot = transform.rotation;
    }

    float HalfW(float u)
    {
        if (u <= 0.5f) return beam * (0.9f + 0.1f * Mathf.Sin(u / 0.5f * Mathf.PI * 0.5f));
        float k = (u - 0.5f) / 0.5f;
        return beam * Mathf.Pow(Mathf.Max(0f, 1f - k * k), 0.65f);
    }

    float Top(float u) { return freeboard + 2.2f * Mathf.Pow(u, 3f); }
    float Bottom(float u) { return -draft + 2.6f * Mathf.Pow(Mathf.Max(0f, (u - 0.55f) / 0.45f), 2f); }

    void Build()
    {
        Transform old = transform.Find("Visual");
        if (old != null) DestroyImmediate(old.gameObject);
        foreach (Collider c in GetComponents<Collider>()) DestroyImmediate(c);

        Material w = white != null ? white : Mat(new Color(0.95f, 0.96f, 0.97f), 0.6f);
        Material n = navy != null ? navy : Mat(new Color(0.06f, 0.1f, 0.22f), 0.5f);
        Material t = teak != null ? teak : Mat(new Color(0.6f, 0.42f, 0.27f), 0.3f);
        Material g = glass != null ? glass : Mat(new Color(0.05f, 0.09f, 0.14f), 0.95f);
        Material s = steel != null ? steel : Mat(new Color(0.7f, 0.72f, 0.75f), 0.7f);

        GameObject vis = new GameObject("Visual");
        vis.hideFlags = HideFlags.DontSave;
        vis.transform.SetParent(transform, false);

        GameObject hull = new GameObject("Hull", typeof(MeshFilter), typeof(MeshRenderer));
        hull.transform.SetParent(vis.transform, false);
        Mesh hm = HullMesh();
        hull.GetComponent<MeshFilter>().sharedMesh = hm;
        hull.GetComponent<MeshRenderer>().sharedMaterials = new[] { w, n, t };
        if (colliders) gameObject.AddComponent<MeshCollider>().sharedMesh = hm;

        float deckY = freeboard;
        Deck(vis.transform, "Main Deckhouse", new Vector3(0f, deckY, -6f), new Vector3(beam * 1.45f, 3.2f, 40f), w, g);
        Deck(vis.transform, "Upper Deck", new Vector3(0f, deckY + 3.2f, -8f), new Vector3(beam * 1.2f, 3f, 30f), w, g);
        Deck(vis.transform, "Bridge Deck", new Vector3(0f, deckY + 6.2f, -2f), new Vector3(beam * 0.95f, 2.6f, 14f), w, g);
        Box(vis.transform, "Sun Deck Roof", new Vector3(0f, deckY + 8.9f, -10f), new Vector3(beam * 1.05f, 0.25f, 16f), w, true);
        Box(vis.transform, "Helipad", new Vector3(0f, deckY + 6.25f, -20f), new Vector3(beam * 1.15f, 0.2f, 11f), t, true);
        GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        DestroyImmediate(pad.GetComponent<Collider>());
        pad.name = "Helipad Ring";
        pad.transform.SetParent(vis.transform, false);
        pad.transform.localPosition = new Vector3(0f, deckY + 6.37f, -20f);
        pad.transform.localScale = new Vector3(8f, 0.02f, 8f);
        pad.GetComponent<Renderer>().sharedMaterial = n;
        Box(vis.transform, "Mast", new Vector3(0f, deckY + 11.5f, 0f), new Vector3(0.35f, 5f, 0.35f), s, false);
        Box(vis.transform, "Radar Arm", new Vector3(0f, deckY + 12.6f, 0f), new Vector3(3.2f, 0.2f, 0.4f), s, false);
        GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        DestroyImmediate(dome.GetComponent<Collider>());
        dome.name = "Radar Dome";
        dome.transform.SetParent(vis.transform, false);
        dome.transform.localPosition = new Vector3(0f, deckY + 14.2f, 0f);
        dome.transform.localScale = Vector3.one * 1.3f;
        dome.GetComponent<Renderer>().sharedMaterial = w;
        Box(vis.transform, "Funnel", new Vector3(0f, deckY + 10f, -16f), new Vector3(3.2f, 2.4f, 5f), n, true);

        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 26; i++)
            {
                float u = 0.04f + i * 0.036f;
                float z = -length / 2f + u * length;
                Box(vis.transform, "Rail Post", new Vector3(side * (HalfW(u) - 0.2f), Top(u) + 0.55f, z), new Vector3(0.08f, 1.1f, 0.08f), s, false);
            }
        for (int side = -1; side <= 1; side += 2)
            Box(vis.transform, "Rail Bar", new Vector3(side * (beam - 0.2f), freeboard + 1.1f, -length * 0.08f), new Vector3(0.08f, 0.08f, length * 0.78f), s, false);
    }

    void Deck(Transform parent, string name, Vector3 baseCenter, Vector3 size, Material wall, Material win)
    {
        Box(parent, name, baseCenter + Vector3.up * size.y * 0.5f, size, wall, true);
        Box(parent, name + " Windows", baseCenter + Vector3.up * size.y * 0.55f, new Vector3(size.x + 0.06f, size.y * 0.38f, size.z * 0.92f), win, false);
        Box(parent, name + " Front Glass", baseCenter + new Vector3(0f, size.y * 0.55f, size.z * 0.5f + 0.02f), new Vector3(size.x * 0.86f, size.y * 0.42f, 0.06f), win, false);
    }

    GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool solid)
    {
        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(b.GetComponent<Collider>());
        b.name = name;
        b.transform.SetParent(parent, false);
        b.transform.localPosition = pos;
        b.transform.localScale = size;
        b.GetComponent<Renderer>().sharedMaterial = mat;
        if (solid && colliders)
        {
            BoxCollider c = gameObject.AddComponent<BoxCollider>();
            c.center = pos;
            c.size = size;
        }
        return b;
    }

    Mesh HullMesh()
    {
        const int N = 28;
        const int K = 9;
        List<Vector3> v = new List<Vector3>();
        List<int> top = new List<int>(), band = new List<int>(), deck = new List<int>();
        Vector3[,] p = new Vector3[N + 1, K];
        for (int j = 0; j <= N; j++)
        {
            float u = j / (float)N;
            float z = -length / 2f + u * length;
            float w = HalfW(u), tp = Top(u), bt = Bottom(u), h = tp - bt;
            float[] fx = { -1f, -1f, -0.97f, -0.78f, 0f, 0.78f, 0.97f, 1f, 1f };
            float[] fy = { 1f, 0.62f, 0.38f, 0.08f, 0f, 0.08f, 0.38f, 0.62f, 1f };
            for (int k = 0; k < K; k++) p[j, k] = new Vector3(w * fx[k], bt + h * fy[k], z);
        }
        int Add(Vector3 a) { v.Add(a); return v.Count - 1; }
        for (int j = 0; j < N; j++)
            for (int k = 0; k < K - 1; k++)
            {
                int a = Add(p[j, k]), b = Add(p[j, k + 1]), c = Add(p[j + 1, k]), d = Add(p[j + 1, k + 1]);
                float cy = (p[j, k].y + p[j, k + 1].y) * 0.5f;
                List<int> dst = cy < 0.6f ? band : top;
                dst.AddRange(new[] { a, b, c, b, d, c });
            }
        Vector3 center = new Vector3(0f, (Top(0f) + Bottom(0f)) * 0.5f, -length / 2f);
        for (int k = 0; k < K - 1; k++)
        {
            int c = Add(center), a = Add(p[0, k]), b = Add(p[0, k + 1]);
            top.AddRange(new[] { c, b, a });
        }
        for (int j = 0; j < N; j++)
        {
            int a = Add(p[j, 0]), b = Add(p[j + 1, 0]), c = Add(p[j, K - 1]), d = Add(p[j + 1, K - 1]);
            deck.AddRange(new[] { a, b, c, c, b, d });
        }
        Mesh m = new Mesh { name = "YachtHull" };
        m.SetVertices(v);
        m.subMeshCount = 3;
        m.SetTriangles(top, 0);
        m.SetTriangles(band, 1);
        m.SetTriangles(deck, 2);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Material Mat(Color c, float gloss)
    {
        Material m = new Material(Shader.Find("Standard"));
        m.color = c;
        m.SetFloat("_Glossiness", gloss);
        return m;
    }

    void Update()
    {
        if (!Application.isPlaying || bobAmount <= 0f) return;
        float tm = Time.timeSinceLevelLoad;
        transform.position = basePos + Vector3.up * Mathf.Sin(tm * 0.45f) * bobAmount;
        transform.rotation = baseRot * Quaternion.Euler(Mathf.Sin(tm * 0.33f) * 0.6f * bobAmount, 0f, Mathf.Sin(tm * 0.4f + 1f) * 1.2f * bobAmount);
    }
}
