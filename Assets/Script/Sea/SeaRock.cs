using UnityEngine;

[ExecuteAlways]
public class SeaRock : MonoBehaviour
{
    public int seed = 1;
    public Vector3 size = new Vector3(4f, 3f, 4f);
    public Material material;

    Mesh mesh;

    void OnEnable()
    {
        Build();
    }

    void OnValidate()
    {
        if (isActiveAndEnabled) Build();
    }

    void Build()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf == null) mf = gameObject.AddComponent<MeshFilter>();
        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (mr == null) mr = gameObject.AddComponent<MeshRenderer>();
        if (material != null) mr.sharedMaterial = material;
        if (mesh == null)
        {
            mesh = new Mesh { name = "Rock" };
            mesh.hideFlags = HideFlags.DontSave;
        }
        Random.State keep = Random.state;
        Random.InitState(seed);
        Vector3[] ico = Ico();
        int[] tri = IcoTris();
        Vector3[] warp = new Vector3[ico.Length];
        Vector3 o = new Vector3(Random.value * 50f, Random.value * 50f, Random.value * 50f);
        for (int i = 0; i < ico.Length; i++)
        {
            Vector3 p = ico[i];
            float n = Mathf.PerlinNoise(p.x * 1.3f + o.x, p.z * 1.3f + o.z) * 0.5f + Mathf.PerlinNoise(p.y * 2.1f + o.y, p.x * 2.1f) * 0.35f;
            float r = 0.75f + n * 0.5f + Random.Range(-0.06f, 0.06f);
            p *= r;
            if (p.y < -0.2f) p.y = -0.2f - (p.y + 0.2f) * 0.3f;
            warp[i] = Vector3.Scale(p, size * 0.5f);
        }
        Random.state = keep;
        Vector3[] v = new Vector3[tri.Length];
        Color[] c = new Color[tri.Length];
        int[] t = new int[tri.Length];
        for (int i = 0; i < tri.Length; i += 3)
        {
            Vector3 a = warp[tri[i]], b = warp[tri[i + 1]], d = warp[tri[i + 2]];
            v[i] = a; v[i + 1] = b; v[i + 2] = d;
            float y = (a.y + b.y + d.y) / 3f / (size.y * 0.5f);
            Color col = Color.Lerp(new Color(0.28f, 0.27f, 0.26f), new Color(0.56f, 0.53f, 0.49f), Mathf.Clamp01(y * 0.6f + 0.5f));
            if (y < 0.05f) col = Color.Lerp(col, new Color(0.18f, 0.3f, 0.2f), 0.6f);
            c[i] = c[i + 1] = c[i + 2] = col;
            t[i] = i; t[i + 1] = i + 1; t[i + 2] = i + 2;
        }
        mesh.Clear();
        mesh.vertices = v;
        mesh.colors = c;
        mesh.triangles = t;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mf.sharedMesh = mesh;
        MeshCollider mc = GetComponent<MeshCollider>();
        if (mc == null) mc = gameObject.AddComponent<MeshCollider>();
        mc.sharedMesh = null;
        mc.convex = true;
        mc.sharedMesh = mesh;
    }

    static Vector3[] baseV;
    static int[] baseT;

    static Vector3[] Ico()
    {
        if (baseV == null) Subdivide();
        return baseV;
    }

    static int[] IcoTris()
    {
        if (baseT == null) Subdivide();
        return baseT;
    }

    static void Subdivide()
    {
        float g = (1f + Mathf.Sqrt(5f)) * 0.5f;
        System.Collections.Generic.List<Vector3> v = new System.Collections.Generic.List<Vector3>
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
        };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;
        System.Collections.Generic.List<int> t = new System.Collections.Generic.List<int>
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };
        System.Collections.Generic.Dictionary<long, int> mid = new System.Collections.Generic.Dictionary<long, int>();
        System.Collections.Generic.List<int> nt = new System.Collections.Generic.List<int>();
        System.Func<int, int, int> M = (a, b) =>
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            int r;
            if (mid.TryGetValue(key, out r)) return r;
            v.Add(((v[a] + v[b]) * 0.5f).normalized);
            mid[key] = v.Count - 1;
            return v.Count - 1;
        };
        for (int i = 0; i < t.Count; i += 3)
        {
            int a = t[i], b = t[i + 1], c = t[i + 2];
            int ab = M(a, b), bc = M(b, c), ca = M(c, a);
            nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
        }
        baseV = v.ToArray();
        baseT = nt.ToArray();
    }
}
