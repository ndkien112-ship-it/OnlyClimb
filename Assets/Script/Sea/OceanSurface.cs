using UnityEngine;

[ExecuteAlways]
public class OceanSurface : MonoBehaviour
{
    public Material material;
    public float size = 320f;
    public int resolution = 160;
    public float farSize = 9000f;
    public bool killPlayer = true;

    public static OceanSurface Instance { get; private set; }

    MeshFilter mf;
    Transform far;
    PlayerController player;
    Vector4 wa, wb, wc, wd, we;
    float speed = 1f;
    float nearSize, cellSize;
    const float Warp = 0.25f;

    void OnEnable()
    {
        Instance = this;
        if (mf == null) Build();
        ReadWaves();
        if (Application.isPlaying && FindObjectOfType<SeaBackdrop>() == null) new GameObject("Sea Backdrop").AddComponent<SeaBackdrop>();
    }

    ReflectionProbe skyProbe;

    System.Collections.IEnumerator Start()
    {
        if (!Application.isPlaying) yield break;
        DynamicGI.UpdateEnvironment();
        GameObject g = new GameObject("Sea Reflection");
        g.transform.position = new Vector3(0f, transform.position.y + 2f, 0f);
        skyProbe = g.AddComponent<ReflectionProbe>();
        skyProbe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        skyProbe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
        skyProbe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        skyProbe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox;
        skyProbe.cullingMask = 0;
        skyProbe.resolution = 128;
        skyProbe.hdr = true;
        skyProbe.boxProjection = false;
        skyProbe.importance = 10;
        skyProbe.size = new Vector3(30000f, 30000f, 30000f);
        skyProbe.RenderProbe();
        yield return null;
        DynamicGI.UpdateEnvironment();
        skyProbe.RenderProbe();
    }

    void OnDisable()
    {
        if (Instance == this) Instance = null;
    }

    void Build()
    {
        Transform old = transform.Find("Near");
        if (old != null) DestroyImmediate(old.gameObject);
        old = transform.Find("Far");
        if (old != null) DestroyImmediate(old.gameObject);

        GameObject near = new GameObject("Near", typeof(MeshFilter), typeof(MeshRenderer));
        near.hideFlags = HideFlags.DontSave;
        near.transform.SetParent(transform, false);
        mf = near.GetComponent<MeshFilter>();
        nearSize = Mathf.Max(size, 1400f);
        int res = Mathf.Max(resolution, 360);
        cellSize = nearSize * 0.5f * Warp * 2f / res;
        mf.sharedMesh = Grid(nearSize, res);
        near.GetComponent<MeshRenderer>().sharedMaterial = material;

        GameObject f = new GameObject("Far", typeof(MeshFilter), typeof(MeshRenderer));
        f.hideFlags = HideFlags.DontSave;
        f.transform.SetParent(transform, false);
        f.transform.localPosition = new Vector3(0f, -0.15f, 0f);
        f.GetComponent<MeshFilter>().sharedMesh = Ring(nearSize * 0.48f, farSize, 48);
        f.GetComponent<MeshRenderer>().sharedMaterial = material;
        f.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        far = f.transform;
    }

    static float W(float u)
    {
        return Warp * u + (1f - Warp) * u * u * u;
    }

    static Mesh Grid(float s, int n)
    {
        Mesh m = new Mesh { name = "OceanGrid", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        Vector3[] v = new Vector3[(n + 1) * (n + 1)];
        Vector2[] uv = new Vector2[v.Length];
        for (int z = 0; z <= n; z++)
            for (int x = 0; x <= n; x++)
            {
                int i = z * (n + 1) + x;
                v[i] = new Vector3(W(x / (float)n * 2f - 1f) * s * 0.5f, 0f, W(z / (float)n * 2f - 1f) * s * 0.5f);
                uv[i] = new Vector2(x / (float)n, z / (float)n);
            }
        int[] t = new int[n * n * 6];
        int k = 0;
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int i = z * (n + 1) + x;
                t[k++] = i; t[k++] = i + n + 1; t[k++] = i + 1;
                t[k++] = i + 1; t[k++] = i + n + 1; t[k++] = i + n + 2;
            }
        m.vertices = v;
        m.uv = uv;
        m.triangles = t;
        m.RecalculateNormals();
        m.bounds = new Bounds(Vector3.zero, new Vector3(s + 40f, 30f, s + 40f));
        return m;
    }

    static Mesh Ring(float inner, float outer, int seg)
    {
        Mesh m = new Mesh { name = "OceanFar" };
        const int Rings = 32;
        seg = Mathf.Max(seg, 96);
        Vector3[] v = new Vector3[seg * (Rings + 1)];
        float ratio = outer / inner;
        for (int i = 0; i < seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            float r = inner / Mathf.Cos(Mathf.PI / 4f);
            Vector3 sq = new Vector3(Mathf.Clamp(d.x * r, -inner, inner), 0f, Mathf.Clamp(d.z * r, -inner, inner));
            for (int j = 0; j <= Rings; j++)
            {
                float s = (Mathf.Pow(ratio, j / (float)Rings) - 1f) / (ratio - 1f);
                v[j * seg + i] = Vector3.Lerp(sq, d * outer, s);
            }
        }
        int[] t = new int[seg * Rings * 6];
        int n = 0;
        for (int j = 0; j < Rings; j++)
            for (int i = 0; i < seg; i++)
            {
                int A = j * seg + i, B = j * seg + (i + 1) % seg;
                int A2 = A + seg, B2 = B + seg;
                t[n++] = A; t[n++] = B; t[n++] = A2;
                t[n++] = B; t[n++] = B2; t[n++] = A2;
            }
        m.vertices = v;
        m.triangles = t;
        m.RecalculateNormals();
        m.bounds = new Bounds(Vector3.zero, new Vector3(outer * 2f, 30f, outer * 2f));
        return m;
    }

    public bool applyLook = true;

    void ApplyLook()
    {
        if (!applyLook || material == null || !material.HasProperty("_Detail")) return;
        material.SetColor("_Deep", new Color(0.03f, 0.16f, 0.3f));
        material.SetColor("_Shallow", new Color(0.06f, 0.46f, 0.55f));
        material.SetFloat("_FoamStart", 0.75f);
        material.SetFloat("_Fresnel", 4f);
        material.SetFloat("_Smooth", 0.92f);
        material.SetFloat("_Detail", 0.55f);
    }

    void ReadWaves()
    {
        if (material == null) return;
        ApplyLook();
        wa = material.GetVector("_WaveA");
        wb = material.GetVector("_WaveB");
        wc = material.GetVector("_WaveC");
        wd = material.HasProperty("_WaveD") ? material.GetVector("_WaveD") : Vector4.zero;
        we = material.HasProperty("_WaveE") ? material.GetVector("_WaveE") : Vector4.zero;
        speed = material.GetFloat("_Speed");
    }

    public static float Height(Vector3 p)
    {
        OceanSurface o = Instance;
        if (o == null) return 0f;
        float t = Application.isPlaying ? Time.timeSinceLevelLoad : Time.realtimeSinceStartup;
        return o.transform.position.y + Wave(o.wa, p, t, o.speed) + Wave(o.wb, p, t, o.speed) + Wave(o.wc, p, t, o.speed) + Wave(o.wd, p, t, o.speed) + Wave(o.we, p, t, o.speed);
    }

    static float Wave(Vector4 w, Vector3 p, float time, float spd)
    {
        if (w.w <= 0.01f) return 0f;
        float k = 2f * Mathf.PI / w.w;
        float c = Mathf.Sqrt(9.8f / k) * spd;
        Vector2 d = new Vector2(w.x, w.y).normalized;
        float f = k * (d.x * p.x + d.y * p.z - c * time);
        return w.z / k * Mathf.Sin(f);
    }

    void LateUpdate()
    {
        if (!Application.isPlaying) return;
        Camera cam = Camera.main;
        if (cam != null && mf != null)
        {
            float cell = cellSize > 0f ? cellSize : size / resolution;
            Vector3 c = cam.transform.position;
            Vector3 p = new Vector3(Mathf.Round(c.x / cell) * cell, transform.position.y, Mathf.Round(c.z / cell) * cell);
            mf.transform.position = p;
            if (far != null) far.position = new Vector3(p.x, transform.position.y - 0.15f, p.z);
        }
        if (!killPlayer) return;
        if (player == null) player = FindObjectOfType<PlayerController>();
        if (player == null || !player.Active || player.transform.parent != null) return;
        Vector3 pp = player.transform.position;
        if (pp.y < Height(pp) - 1.1f) player.Kill();
    }
}
