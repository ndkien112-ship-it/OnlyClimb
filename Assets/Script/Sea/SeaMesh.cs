using System.Collections.Generic;
using UnityEngine;

public class SeaMesh
{
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Color> c = new List<Color>();
    readonly List<int> t = new List<int>();

    public void Tri(Vector3 a, Vector3 b, Vector3 d, Color col)
    {
        int i = v.Count;
        v.Add(a); v.Add(b); v.Add(d);
        c.Add(col); c.Add(col); c.Add(col);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color col)
    {
        Tri(a, b, d, col);
        Tri(a, d, e, col);
    }

    public void Loft(Vector3[][] rings, System.Func<int, int, Color> color, bool capStart, bool capEnd)
    {
        int n = rings[0].Length;
        for (int r = 0; r < rings.Length - 1; r++)
            for (int k = 0; k < n; k++)
            {
                int k2 = (k + 1) % n;
                Quad(rings[r][k], rings[r][k2], rings[r + 1][k2], rings[r + 1][k], color(r, k));
            }
        if (capStart) Cap(rings[0], color(0, 0), true);
        if (capEnd) Cap(rings[rings.Length - 1], color(rings.Length - 2, 0), false);
    }

    void Cap(Vector3[] ring, Color col, bool flip)
    {
        Vector3 ctr = Vector3.zero;
        foreach (Vector3 p in ring) ctr += p;
        ctr /= ring.Length;
        for (int k = 0; k < ring.Length; k++)
        {
            int k2 = (k + 1) % ring.Length;
            if (flip) Tri(ctr, ring[k2], ring[k], col);
            else Tri(ctr, ring[k], ring[k2], col);
        }
    }

    public void Fin(Vector3 root0, Vector3 root1, Vector3 tip, float thick, Vector3 side, Color col)
    {
        Vector3 s = side.normalized * thick;
        Tri(root0 + s, tip, root1 + s, col);
        Tri(root0 - s, root1 - s, tip, col);
        Quad(root0 + s, root0 - s, tip, tip, col);
        Quad(root1 - s, root1 + s, tip, tip, col);
    }

    public void Face(Vector3 c, Vector3 n, Vector3 v, float hu, float hv, Color col)
    {
        Vector3 u = Vector3.Cross(n, v).normalized * hu;
        v = v.normalized * hv;
        Quad(c - u - v, c - u + v, c + u + v, c + u - v, col);
    }

    public void Box(Vector3 min, Vector3 max, Color col)
    {
        Box(min, max, col, col);
    }

    public void Box(Vector3 min, Vector3 max, Color side, Color top)
    {
        Vector3 c = (min + max) * 0.5f;
        Vector3 h = (max - min) * 0.5f;
        Face(c + Vector3.up * h.y, Vector3.up, Vector3.forward, h.x, h.z, top);
        Face(c - Vector3.up * h.y, Vector3.down, Vector3.forward, h.x, h.z, side);
        Face(c + Vector3.right * h.x, Vector3.right, Vector3.up, h.z, h.y, side);
        Face(c - Vector3.right * h.x, Vector3.left, Vector3.up, h.z, h.y, side);
        Face(c + Vector3.forward * h.z, Vector3.forward, Vector3.up, h.x, h.y, side);
        Face(c - Vector3.forward * h.z, Vector3.back, Vector3.up, h.x, h.y, side);
    }

    public void Blob(Vector3 c, Vector3 r, Color col, Color bottom, int seg = 9, int rings = 6, float jitter = 0f, int seed = 0)
    {
        Vector3[][] rr = new Vector3[rings + 1][];
        for (int i = 0; i <= rings; i++)
        {
            float phi = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, i / (float)rings);
            rr[i] = new Vector3[seg];
            for (int k = 0; k < seg; k++)
            {
                float th = k / (float)seg * Mathf.PI * 2f;
                float j = 1f + (jitter > 0f ? (Mathf.PerlinNoise(seed * 3.1f + k * 0.7f, i * 0.9f) - 0.5f) * jitter : 0f);
                rr[i][k] = c + Vector3.Scale(new Vector3(Mathf.Cos(phi) * Mathf.Cos(th), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Sin(th)), r) * j;
            }
        }
        for (int i = 0; i < rings; i++)
            for (int k = 0; k < seg; k++)
            {
                int k2 = (k + 1) % seg;
                Color cc = Color.Lerp(bottom, col, i / (float)(rings - 1));
                Quad(rr[i][k], rr[i + 1][k], rr[i + 1][k2], rr[i][k2], cc);
            }
    }

    public int Count { get { return v.Count; } }

    public Mesh Build(string name)
    {
        Mesh m = new Mesh { name = name };
        m.hideFlags = HideFlags.DontSave;
        if (v.Count > 60000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v);
        m.SetColors(c);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }
}
