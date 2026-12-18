using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;

public class SeaBackdrop : MonoBehaviour
{
    public Vector3 center = new Vector3(30f, 0f, -310f);
    public int islands = 10;
    public int ships = 5;
    public int clouds = 26;
    public int gulls = 14;
    public float viewDistance = 5000f;

    Material mat;
    readonly List<Transform> shipList = new List<Transform>();
    readonly List<Vector3> shipVel = new List<Vector3>();
    readonly List<Transform> cloudList = new List<Transform>();
    Mesh whaleMesh;
    float whaleTimer = 6f;
    float gullTimer = 10f;
    AudioSource amb;

    static readonly Color Sand = new Color(0.88f, 0.8f, 0.58f);
    static readonly Color WetSand = new Color(0.7f, 0.62f, 0.44f);
    static readonly Color Grass = new Color(0.32f, 0.58f, 0.26f);
    static readonly Color Jungle = new Color(0.17f, 0.42f, 0.2f);
    static readonly Color Rock = new Color(0.47f, 0.44f, 0.4f);
    static readonly Color DarkRock = new Color(0.33f, 0.31f, 0.3f);

    void Start()
    {
        Shader sh = Shader.Find("OnlyClimb/VertexColor");
        mat = new Material(sh != null ? sh : Shader.Find("Standard"));
        mat.SetFloat("_Glossiness", 0.1f);

        Camera cam = Camera.main;
        if (cam != null) cam.farClipPlane = viewDistance;
        foreach (CinemachineFreeLook fl in FindObjectsOfType<CinemachineFreeLook>()) fl.m_Lens.FarClipPlane = viewDistance;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 140f;
        RenderSettings.fogEndDistance = 2100f;

        Random.State keep = Random.state;
        Random.InitState(7741);
        BuildIslands();
        BuildShips();
        BuildClouds();
        BuildGulls();
        Random.state = keep;

        whaleMesh = WhaleMesh();
        amb = gameObject.AddComponent<AudioSource>();
        amb.spatialBlend = 0f;
    }

    readonly List<Mesh> owned = new List<Mesh>();

    void OnDestroy()
    {
        foreach (Mesh m in owned) if (m != null) Destroy(m);
        if (mat != null) Destroy(mat);
    }

    GameObject Spawn(string name, Mesh m, Vector3 pos, float yaw, bool shadows)
    {
        if (!owned.Contains(m)) owned.Add(m);
        GameObject g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(transform, false);
        g.transform.position = pos;
        g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        g.GetComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer mr = g.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = shadows;
        return g;
    }

    enum IslandKind { Volcano, Range, Hills, Cay, Stack }

    struct Peak
    {
        public Vector2 pos;
        public float height;
        public float width;
        public float sharp;
    }

    void BuildIslands()
    {
        IslandKind[] plan = { IslandKind.Volcano, IslandKind.Range, IslandKind.Hills, IslandKind.Cay, IslandKind.Stack, IslandKind.Hills, IslandKind.Volcano, IslandKind.Cay, IslandKind.Range, IslandKind.Stack, IslandKind.Hills, IslandKind.Cay };
        float start = Random.value * 360f;
        int n = plan.Length;
        for (int i = 0; i < n; i++)
        {
            IslandKind kind = plan[i];
            float ang = start + i * (360f / n) + Random.Range(-10f, 10f);
            float dist;
            float radius;
            switch (kind)
            {
                case IslandKind.Volcano: radius = Random.Range(230f, 330f); dist = Random.Range(1200f, 1700f); break;
                case IslandKind.Range: radius = Random.Range(170f, 240f); dist = Random.Range(950f, 1450f); break;
                case IslandKind.Hills: radius = Random.Range(110f, 180f); dist = Random.Range(720f, 1150f); break;
                case IslandKind.Stack: radius = Random.Range(35f, 60f); dist = Random.Range(560f, 900f); break;
                default: radius = Random.Range(28f, 55f); dist = Random.Range(520f, 850f); break;
            }
            Vector3 pos = center + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * dist;
            pos.y = 0f;
            Spawn(kind + " Island", IslandMesh(kind, radius, i * 17 + 3), pos, Random.value * 360f, false);
            if (kind == IslandKind.Stack)
                for (int s = 0; s < Random.Range(2, 4); s++)
                {
                    Vector3 off = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * radius * Random.Range(1.6f, 2.6f);
                    Spawn("Sea Stack", IslandMesh(IslandKind.Stack, radius * Random.Range(0.35f, 0.6f), i * 53 + s), pos + off, Random.value * 360f, false);
                }
            if (kind == IslandKind.Volcano || kind == IslandKind.Range)
            {
                Vector3 off = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * radius * Random.Range(1.4f, 1.9f);
                Spawn("Cay", IslandMesh(IslandKind.Cay, Random.Range(25f, 45f), i * 71 + 5), pos + off, Random.value * 360f, false);
            }
        }
    }

    Mesh IslandMesh(IslandKind kind, float radius, int seed)
    {
        SeaMesh m = new SeaMesh();
        int Rings = kind == IslandKind.Cay ? 8 : 20;
        int Seg = kind == IslandKind.Cay ? 24 : 48;
        float ox = seed * 1.7f, oz = seed * 2.3f;
        float stretch = kind == IslandKind.Range ? Random.Range(1.6f, 2.2f) : Random.Range(0.85f, 1.2f);
        List<Peak> peaks = new List<Peak>();
        float top = 0f;
        switch (kind)
        {
            case IslandKind.Volcano:
                top = radius * Random.Range(0.65f, 0.8f);
                peaks.Add(new Peak { pos = Vector2.zero, height = top, width = 0.62f, sharp = 1.15f });
                peaks.Add(new Peak { pos = new Vector2(0.35f, 0.2f), height = top * 0.3f, width = 0.25f, sharp = 2f });
                break;
            case IslandKind.Range:
                top = radius * Random.Range(0.45f, 0.6f);
                int cnt = Random.Range(3, 6);
                for (int i = 0; i < cnt; i++)
                    peaks.Add(new Peak { pos = new Vector2(Mathf.Lerp(-0.55f, 0.55f, i / (float)(cnt - 1)), Random.Range(-0.15f, 0.15f)), height = top * Random.Range(0.45f, 1f), width = Random.Range(0.22f, 0.32f), sharp = Random.Range(1.2f, 1.7f) });
                break;
            case IslandKind.Hills:
                top = radius * Random.Range(0.18f, 0.28f);
                for (int i = 0; i < Random.Range(4, 7); i++)
                    peaks.Add(new Peak { pos = new Vector2(Random.Range(-0.45f, 0.45f), Random.Range(-0.45f, 0.45f)), height = top * Random.Range(0.4f, 1f), width = Random.Range(0.25f, 0.42f), sharp = 2f });
                break;
            case IslandKind.Stack:
                top = radius * Random.Range(1.1f, 1.8f);
                break;
            default:
                top = Random.Range(2.5f, 4f);
                break;
        }
        float beach = kind == IslandKind.Stack ? 0.97f : kind == IslandKind.Cay ? 0.55f : 0.84f;
        Vector3[,] p = new Vector3[Rings + 1, Seg];
        for (int r = 0; r <= Rings; r++)
        {
            float u = r / (float)Rings;
            for (int k = 0; k < Seg; k++)
            {
                float th = k / (float)Seg * Mathf.PI * 2f;
                float edge = 0.8f + Mathf.PerlinNoise(ox + Mathf.Cos(th) * 1.4f, oz + Mathf.Sin(th) * 1.4f) * 0.4f;
                Vector2 dir = new Vector2(Mathf.Cos(th) * stretch, Mathf.Sin(th));
                Vector2 q = dir * u * edge;
                float y;
                if (kind == IslandKind.Stack)
                {
                    float cliff = u < 0.86f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.86f) / 0.12f);
                    float cap = 1f - Mathf.Pow(u, 6f) * 0.15f;
                    y = top * cliff * cap * (0.92f + Mathf.PerlinNoise(ox + q.x * 3f, oz + q.y * 3f) * 0.16f);
                    if (u >= 0.98f) y = -4f;
                }
                else if (kind == IslandKind.Cay)
                {
                    y = u < 0.55f ? top * (1f - u * u) : Mathf.Lerp(top * 0.7f, -3f, (u - 0.55f) / 0.45f);
                }
                else
                {
                    float land = 0f;
                    foreach (Peak pk in peaks)
                    {
                        float d = (q - pk.pos).magnitude / pk.width;
                        land = Mathf.Max(land, pk.height * Mathf.Exp(-Mathf.Pow(d, pk.sharp * 1.5f)));
                    }
                    if (kind == IslandKind.Volcano && u < 0.09f) land -= top * 0.12f * (1f - u / 0.09f);
                    float n = Mathf.PerlinNoise(ox + q.x * 4f, oz + q.y * 4f) * 0.25f + 0.85f;
                    land *= n;
                    float coast = u < beach ? 1f : Mathf.Clamp01(1f - (u - beach) / (1f - beach));
                    float sandBand = Mathf.Lerp(3.5f, -5f, Mathf.Clamp01((u - beach) / (1f - beach)));
                    y = u < beach ? Mathf.Max(land, 3.5f) : Mathf.Max(land * coast * coast, sandBand);
                    if (u >= 1f) y = -6f;
                }
                p[r, k] = new Vector3(q.x * radius, y, q.y * radius);
            }
        }
        for (int r = 0; r < Rings; r++)
            for (int k = 0; k < Seg; k++)
            {
                int k2 = (k + 1) % Seg;
                Vector3 a = p[r, k], b = p[r, k2], d = p[r + 1, k2], e = p[r + 1, k];
                float h = (a.y + b.y + d.y + e.y) * 0.25f;
                float run = Mathf.Max(0.01f, Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(e.x, 0, e.z)));
                float slope = Mathf.Abs(a.y - e.y) / run;
                Color c;
                float rel = top > 0.01f ? h / top : 0f;
                if (h < 1.5f) c = WetSand;
                else if (h < 4.5f) c = Sand;
                else if (kind == IslandKind.Stack) c = slope > 1.5f ? Color.Lerp(DarkRock, Rock, Mathf.PerlinNoise(a.y * 0.15f, k * 0.3f)) : Grass;
                else if (kind == IslandKind.Volcano && rel > 0.62f) c = rel > 0.86f ? new Color(0.28f, 0.25f, 0.24f) : Rock;
                else if (slope > 1.25f) c = DarkRock;
                else if (rel > 0.8f && kind == IslandKind.Range) c = new Color(0.62f, 0.6f, 0.55f);
                else c = Color.Lerp(Grass, Jungle, Mathf.PerlinNoise(a.x * 0.02f + ox, a.z * 0.02f) * 1.3f);
                c *= 0.92f + 0.14f * Mathf.PerlinNoise(a.x * 0.15f, a.z * 0.15f);
                m.Tri(a, b, d, c);
                m.Tri(a, d, e, c);
            }
        if (kind != IslandKind.Stack)
        {
            int palms = kind == IslandKind.Cay ? Random.Range(3, 7) : Mathf.RoundToInt(radius / 9f);
            for (int i = 0; i < palms; i++)
            {
                int k = Random.Range(0, Seg);
                int r = kind == IslandKind.Cay ? Random.Range(1, Mathf.Max(2, Rings * 45 / 100)) : Random.Range(Rings * 62 / 100, Rings * 84 / 100);
                Vector3 b = p[r, k];
                if (b.y < 2.5f || b.y > top * 0.5f + 4f) continue;
                Palm(m, b, kind == IslandKind.Cay ? 0.9f : Mathf.Clamp(radius / 26f, 1.2f, 3.2f), Random.value * 360f);
            }
        }
        return m.Build("Island");
    }

    void Palm(SeaMesh m, Vector3 b, float s, float yaw)
    {
        Color trunk = new Color(0.5f, 0.38f, 0.24f);
        Color leaf = new Color(0.2f, 0.5f, 0.18f);
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 bend = q * Vector3.forward;
        Vector3 cur = b;
        for (int i = 0; i < 5; i++)
        {
            Vector3 next = cur + Vector3.up * 1.6f * s + bend * (i * 0.12f * s);
            m.Fin(cur + q * Vector3.left * 0.25f * s, cur + q * Vector3.right * 0.25f * s, next, 0.22f * s, bend, trunk);
            m.Fin(cur + q * Vector3.back * 0.25f * s, cur + q * Vector3.forward * 0.25f * s, next, 0.22f * s, q * Vector3.right, trunk);
            cur = next;
        }
        for (int i = 0; i < 7; i++)
        {
            Vector3 d = Quaternion.Euler(0f, i * 51f + yaw, 0f) * Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, d) * 0.6f * s;
            m.Tri(cur, cur + d * 3.2f * s + side + Vector3.down * 1.2f * s, cur + d * 4.4f * s + Vector3.down * 2.2f * s, leaf);
            m.Tri(cur, cur + d * 4.4f * s + Vector3.down * 2.2f * s, cur + d * 3.2f * s - side + Vector3.down * 1.2f * s, leaf * 0.85f);
        }
    }

    void BuildShips()
    {
        SeaShipList list = Resources.Load<SeaShipList>("SeaShips");
        if (list == null || list.ships == null || list.ships.Length == 0) return;
        int[] order = { 0, 1, 2, 5, 3, 4, 6, 7, 8, 9, 10, 11, 0, 2 };
        for (int i = 0; i < order.Length; i++)
        {
            int idx = order[i] % list.ships.Length;
            GameObject src = list.ships[idx];
            if (src == null) continue;
            float len = list.lengths != null && idx < list.lengths.Length ? list.lengths[idx] : 60f;
            float minD = len > 90f ? 600f : len > 40f ? 480f : 380f;
            float maxD = len > 90f ? 1250f : len > 40f ? 900f : 650f;
            Vector3 pos = Vector3.zero;
            for (int tries = 0; tries < 30; tries++)
            {
                pos = center + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(minD, maxD);
                if (RouteDistance(pos) > 160f + len * 0.6f) break;
            }
            pos.y = 0f;
            GameObject holder = new GameObject(src.name);
            holder.transform.SetParent(transform, false);
            GameObject g = Instantiate(src, holder.transform);
            g.transform.localPosition = Vector3.zero;
            g.transform.localRotation = Quaternion.identity;
            g.transform.localScale = Vector3.one;
            Bounds bb = Measure(g);
            if (bb.size.x > bb.size.z) g.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            float k = len / Mathf.Max(0.01f, Mathf.Max(bb.size.x, bb.size.z));
            g.transform.localScale = Vector3.one * k;
            bb = Measure(g);
            g.transform.localPosition = new Vector3(-bb.center.x, -bb.min.y - bb.size.y * 0.14f, -bb.center.z);
            foreach (Collider c in g.GetComponentsInChildren<Collider>()) Destroy(c);
            float yaw = Random.value * 360f;
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            shipList.Add(holder.transform);
            float spd = len > 90f ? Random.Range(2f, 3.5f) : Random.Range(2.5f, 5f);
            shipVel.Add(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * spd);
        }
    }

    float RouteDistance(Vector3 p)
    {
        Vector3 a = Vector3.zero, b = center * 2f;
        a.y = b.y = p.y = 0f;
        Vector3 ab = b - a;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector3.Distance(p, a + ab * t);
    }

    static Bounds Measure(GameObject g)
    {
        Renderer[] rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    void BuildClouds()
    {
        for (int i = 0; i < clouds; i++)
        {
            SeaMesh m = new SeaMesh();
            int puffs = Random.Range(4, 8);
            float size = Random.Range(60f, 150f);
            for (int p = 0; p < puffs; p++)
            {
                Vector3 c = new Vector3(Random.Range(-1f, 1f) * size, Random.Range(0f, 0.3f) * size, Random.Range(-0.4f, 0.4f) * size);
                float r = size * Random.Range(0.35f, 0.65f);
                m.Blob(c, new Vector3(r, r * 0.55f, r * 0.8f), new Color(1f, 1f, 1f), new Color(0.78f, 0.82f, 0.88f), 10, 6, 0.25f, i * 9 + p);
            }
            float ang = Random.value * 360f;
            float dist = Random.Range(650f, 1800f);
            Vector3 pos = center + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * dist + Vector3.up * Random.Range(180f, 380f);
            GameObject g = Spawn("Cloud", m.Build("Cloud"), pos, Random.value * 360f, false);
            cloudList.Add(g.transform);
        }
    }

    void BuildGulls()
    {
        for (int i = 0; i < gulls; i++)
        {
            GameObject g = new GameObject("Seagull");
            g.transform.SetParent(transform, false);
            SeaGull s = g.AddComponent<SeaGull>();
            s.material = mat;
            s.radius = Random.Range(18f, 60f);
            s.height = Random.Range(14f, 38f);
            s.speed = Random.Range(7f, 11f);
            s.phase = Random.value * 360f;
            s.offset = new Vector3(Random.Range(-30f, 30f), 0f, Random.Range(-30f, 30f));
        }
    }

    Mesh WhaleMesh()
    {
        SeaMesh m = new SeaMesh();
        Color top = new Color(0.16f, 0.2f, 0.27f);
        Color belly = new Color(0.78f, 0.8f, 0.82f);
        float[] zs = { -8f, -7f, -5f, -2.5f, 0f, 3f, 5.5f, 7.2f, 8f };
        float[] rs = { 0.25f, 0.55f, 1.1f, 1.7f, 2f, 1.95f, 1.6f, 1f, 0.3f };
        int seg = 14;
        Vector3[][] rings = new Vector3[zs.Length][];
        for (int r = 0; r < zs.Length; r++)
        {
            rings[r] = new Vector3[seg];
            for (int k = 0; k < seg; k++)
            {
                float th = k / (float)seg * Mathf.PI * 2f;
                rings[r][k] = new Vector3(Mathf.Cos(th) * rs[r] * 1.05f, Mathf.Sin(th) * rs[r] * 0.85f, zs[r]);
            }
        }
        m.Loft(rings, (r, k) =>
        {
            float s = Mathf.Sin((k + 0.5f) / seg * Mathf.PI * 2f);
            if (s > -0.2f) return top;
            return (r >= 4 && r <= 7 && k % 2 == 0) ? belly * 0.82f : belly;
        }, true, true);
        m.Fin(new Vector3(1.6f, -0.6f, 3.2f), new Vector3(1.7f, -0.6f, 1.8f), new Vector3(6.2f, -1.6f, -0.5f), 0.12f, Vector3.up, belly);
        m.Fin(new Vector3(-1.6f, -0.6f, 3.2f), new Vector3(-1.7f, -0.6f, 1.8f), new Vector3(-6.2f, -1.6f, -0.5f), 0.12f, Vector3.up, belly);
        m.Fin(new Vector3(0f, 0f, -7.6f), new Vector3(0f, 0f, -8.6f), new Vector3(3.6f, 0f, -10.2f), 0.12f, Vector3.up, top);
        m.Fin(new Vector3(0f, 0f, -7.6f), new Vector3(0f, 0f, -8.6f), new Vector3(-3.6f, 0f, -10.2f), 0.12f, Vector3.up, top);
        m.Fin(new Vector3(0f, 1.3f, -3.2f), new Vector3(0f, 1.4f, -2f), new Vector3(0f, 2f, -3.6f), 0.1f, Vector3.right, top);
        Color eye = new Color(0.02f, 0.02f, 0.02f);
        m.Blob(new Vector3(1.55f, -0.1f, 5.2f), Vector3.one * 0.18f, eye, eye, 6, 4);
        m.Blob(new Vector3(-1.55f, -0.1f, 5.2f), Vector3.one * 0.18f, eye, eye, 6, 4);
        return m.Build("Whale");
    }

    void Update()
    {
        float dt = Time.deltaTime;
        foreach (Camera c in Camera.allCameras) if (c.farClipPlane < viewDistance) c.farClipPlane = viewDistance;
        for (int i = 0; i < shipList.Count; i++)
        {
            Transform t = shipList[i];
            t.position += shipVel[i] * dt;
            float ph = Time.time * 0.25f + i * 1.7f;
            t.rotation = Quaternion.Euler(Mathf.Sin(ph) * 0.8f, t.eulerAngles.y, Mathf.Sin(ph * 0.8f) * 1.5f);
            t.position = new Vector3(t.position.x, Mathf.Sin(ph * 1.3f) * 0.4f, t.position.z);
            Vector3 d = t.position - center;
            d.y = 0f;
            if (d.magnitude > 1500f || RouteDistance(t.position) < 140f)
            {
                shipVel[i] = -shipVel[i];
                t.rotation = Quaternion.Euler(0f, t.eulerAngles.y + 180f, 0f);
                t.position += shipVel[i] * 1f;
            }
        }
        foreach (Transform c in cloudList) c.position += new Vector3(1.5f, 0f, 0.6f) * dt;

        whaleTimer -= dt;
        if (whaleTimer <= 0f)
        {
            whaleTimer = Random.Range(14f, 26f);
            StartCoroutine(Breach());
        }
        gullTimer -= dt;
        if (gullTimer <= 0f)
        {
            gullTimer = Random.Range(12f, 26f);
            AudioClip c = SoundBank.Load("seagull");
            if (c != null) { amb.pitch = Random.Range(0.9f, 1.15f); amb.PlayOneShot(c, Random.Range(0.12f, 0.25f)); }
        }
    }

    IEnumerator Breach()
    {
        Camera cam = Camera.main;
        if (cam == null) yield break;
        Vector3 f = cam.transform.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
        f.Normalize();
        float ang = Random.Range(-55f, 55f);
        float dist = Random.Range(420f, 800f);
        Vector3 p = cam.transform.position + Quaternion.Euler(0f, ang, 0f) * f * dist;
        p.y = 0f;
        float heading = Random.value * 360f;
        float scale = Random.Range(6f, 8f);

        Spout(p, scale);
        yield return new WaitForSeconds(Random.Range(1.5f, 3f));

        GameObject w = Spawn("Whale", whaleMesh, p, heading, true);
        w.transform.localScale = Vector3.one * scale;
        Vector3 fwd = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
        bool upSplash = false, downSplash = false;
        float dur = 2.6f + scale * 0.55f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
        {
            float y = (-11f + 19f * Mathf.Sin(t * Mathf.PI)) * scale;
            Vector3 pos = p + fwd * (t * 18f * scale) + Vector3.up * y;
            float pitch = Mathf.Lerp(-72f, 70f, t);
            float roll = Mathf.SmoothStep(0f, 110f, Mathf.InverseLerp(0.25f, 0.75f, t));
            w.transform.position = pos;
            w.transform.rotation = Quaternion.Euler(0f, heading, 0f) * Quaternion.Euler(pitch, 0f, roll);
            if (!upSplash && t > 0.13f) { upSplash = true; BigSplash(p + fwd * 2f * scale, scale, false); }
            if (!downSplash && t > 0.8f) { downSplash = true; BigSplash(p + fwd * 15f * scale, scale * 1.4f, true); }
            yield return null;
        }
        Destroy(w);
    }

    void Spout(Vector3 at, float scale)
    {
        GameObject g = new GameObject("Whale Spout");
        g.transform.position = at;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop();
        var m = ps.main;
        m.duration = 1.2f;
        m.loop = false;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(9f * scale * 0.6f, 14f * scale * 0.6f);
        m.startSize = new ParticleSystem.MinMaxCurve(1.2f * scale * 0.7f, 2.6f * scale * 0.7f);
        m.startColor = new Color(1f, 1f, 1f, 0.8f);
        m.gravityModifier = 0.5f;
        var e = ps.emission;
        e.rateOverTime = 60f;
        var s = ps.shape;
        s.shapeType = ParticleSystemShapeType.Cone;
        s.angle = 8f;
        s.radius = 0.4f * scale;
        s.rotation = new Vector3(-90f, 0f, 0f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        g.GetComponent<ParticleSystemRenderer>().material = new Material(Shader.Find("Sprites/Default")) { mainTexture = SeaMine.SoftDot() };
        ps.Play();
        Destroy(g, 4f);
    }

    void BigSplash(Vector3 at, float scale, bool loud)
    {
        GameObject g = new GameObject("Whale Splash");
        g.transform.position = at;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop();
        var m = ps.main;
        m.duration = 0.5f;
        m.loop = false;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(8f * scale, 20f * scale);
        m.startSize = new ParticleSystem.MinMaxCurve(2.5f * scale, 6f * scale);
        m.startColor = new Color(0.95f, 0.98f, 1f, 0.9f);
        m.gravityModifier = 1.3f;
        m.maxParticles = 600;
        var e = ps.emission;
        e.rateOverTime = 0f;
        e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(loud ? 160 : 90)) });
        var s = ps.shape;
        s.shapeType = ParticleSystemShapeType.Cone;
        s.angle = 35f;
        s.radius = 3f * scale;
        s.rotation = new Vector3(-90f, 0f, 0f);
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        g.GetComponent<ParticleSystemRenderer>().material = new Material(Shader.Find("Sprites/Default")) { mainTexture = SeaMine.SoftDot() };
        ps.Play();
        Destroy(g, 4f);
        AudioClip c = SoundBank.Load("mine_blast");
        if (c != null)
        {
            AudioSource a = g.AddComponent<AudioSource>();
            a.spatialBlend = 1f;
            a.minDistance = 60f;
            a.maxDistance = 900f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.pitch = loud ? 0.5f : 0.65f;
            a.PlayOneShot(c, loud ? 0.9f : 0.5f);
        }
    }
}
