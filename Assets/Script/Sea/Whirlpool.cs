using UnityEngine;

public class Whirlpool : MonoBehaviour
{
    public float radius = 14f;
    public float coreRadius = 2.6f;
    public float pullStrength = 6f;
    public float swirlStrength = 7f;
    public float spinSpeed = 70f;
    public float coreTime = 1.1f;

    Mesh mesh;
    Vector3[] baseV;
    Vector3[] work;
    const int Rings = 14, Seg = 48;
    float coreClock;
    AudioSource loop;

    void Start()
    {
        GameObject g = new GameObject("Whirlpool Surface", typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(transform, false);
        mesh = Build();
        g.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = g.GetComponent<MeshRenderer>();
        mr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        loop = gameObject.AddComponent<AudioSource>();
        loop.clip = SoundBank.Load("whirlpool_loop");
        loop.loop = true;
        loop.spatialBlend = 1f;
        loop.minDistance = radius * 0.5f;
        loop.maxDistance = radius * 3.5f;
        loop.rolloffMode = AudioRolloffMode.Linear;
        loop.volume = 0.8f;
        if (loop.clip != null) loop.Play();
    }

    Mesh Build()
    {
        Mesh m = new Mesh { name = "Whirlpool" };
        baseV = new Vector3[(Rings + 1) * Seg];
        Color[] c = new Color[baseV.Length];
        for (int r = 0; r <= Rings; r++)
        {
            float u = r / (float)Rings;
            float rad = Mathf.Lerp(0.2f, radius, u);
            for (int k = 0; k < Seg; k++)
            {
                float th = k / (float)Seg * Mathf.PI * 2f + u * 5.5f;
                baseV[r * Seg + k] = new Vector3(Mathf.Cos(th) * rad, 0f, Mathf.Sin(th) * rad);
                float arm = Mathf.Pow(Mathf.Abs(Mathf.Sin(th * 3f - u * 9f)), 6f);
                float edge = Mathf.SmoothStep(0f, 1f, (1f - u) * 4f);
                Color deep = new Color(0.02f, 0.12f, 0.2f, 0.75f * (1f - u * u));
                Color foam = new Color(0.9f, 0.97f, 1f, 0.85f);
                Color col = Color.Lerp(deep, foam, arm * Mathf.Clamp01(u * 3f));
                col.a *= edge;
                c[r * Seg + k] = col;
            }
        }
        int[] t = new int[Rings * Seg * 6];
        int i = 0;
        for (int r = 0; r < Rings; r++)
            for (int k = 0; k < Seg; k++)
            {
                int k2 = (k + 1) % Seg;
                int a = r * Seg + k, b = r * Seg + k2, d = (r + 1) * Seg + k2, e = (r + 1) * Seg + k;
                t[i++] = a; t[i++] = d; t[i++] = b;
                t[i++] = a; t[i++] = e; t[i++] = d;
            }
        work = (Vector3[])baseV.Clone();
        m.vertices = work;
        m.colors = c;
        m.triangles = t;
        m.RecalculateNormals();
        m.bounds = new Bounds(Vector3.zero, new Vector3(radius * 2f, 6f, radius * 2f));
        return m;
    }

    void Update()
    {
        transform.Rotate(0f, -spinSpeed * Time.deltaTime, 0f, Space.World);
        Vector3 c = transform.position;
        c.y = 0f;
        transform.position = c;
        Quaternion q = transform.rotation;
        for (int i = 0; i < baseV.Length; i++)
        {
            Vector3 w = c + q * baseV[i];
            float u = baseV[i].magnitude / radius;
            work[i] = new Vector3(baseV[i].x, OceanSurface.Height(w) + 0.06f - (1f - u) * 0.25f, baseV[i].z);
        }
        mesh.vertices = work;

        BoatRower b = BoatRower.Instance;
        if (b == null || !b.Active) return;
        Vector3 to = c - new Vector3(b.transform.position.x, 0f, b.transform.position.z);
        float d = to.magnitude;
        if (d > radius) { coreClock = 0f; return; }
        float k = 1f - d / radius;
        Vector3 inward = to / Mathf.Max(d, 0.01f);
        Vector3 tang = Vector3.Cross(Vector3.up, inward);
        b.Push(inward * pullStrength * k * k * 2f + tang * swirlStrength * k);
        b.transform.Rotate(0f, -spinSpeed * 0.6f * k * Time.deltaTime, 0f, Space.World);
        if (d < coreRadius)
        {
            coreClock += Time.deltaTime;
            if (coreClock > coreTime)
            {
                coreClock = 0f;
                b.Hit(c, 1, 0f, "WHIRLPOOL");
                b.Impulse(-inward * 12f + tang * 4f);
                SeaMine.Splash(new Vector3(c.x, OceanSurface.Height(c), c.z));
            }
        }
        else coreClock = Mathf.Max(0f, coreClock - Time.deltaTime);
    }
}
