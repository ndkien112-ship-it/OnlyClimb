using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public class WorldAmbience : MonoBehaviour
{
    [Header("Parts")]
    public bool infiniteLava = true;
    public bool fogAndLight = true;
    public bool embers = true;
    public bool clouds = true;
    public bool distantScenery = true;
    public bool dynamicSky = true;

    [Header("Level")]
    public Transform lava;
    public float summitHeight = 0f;
    public int seed = 1234;

    [Header("Lava Sea")]
    public float seaSize = 9000f;
    public float lavaTile = 45f;
    public float lavaBrightness = 1.6f;

    [Header("Fog")]
    public float fogStartLow = 25f;
    public float fogEndLow = 650f;
    public float fogStartHigh = 120f;
    public float fogEndHigh = 2600f;

    [Header("Embers")]
    public float emberRateLow = 90f;
    public float emberRateHigh = 6f;

    [Header("Clouds")]
    public int cloudsPerLayer = 55;
    public float cloudRadius = 520f;
    public Vector3 wind = new Vector3(1.6f, 0f, 0.6f);

    [Header("Scenery")]
    public int islands = 30;
    public int pillars = 14;
    public int volcanoes = 5;

    [Header("Sky")]
    public Color dayTop = new Color(0.16f, 0.38f, 0.78f);
    public Color dayHorizon = new Color(0.66f, 0.78f, 0.9f);
    public Color duskTop = new Color(0.2f, 0.18f, 0.4f);
    public Color duskHorizon = new Color(1f, 0.47f, 0.22f);
    public Color nightTop = new Color(0.012f, 0.016f, 0.05f);
    public Color nightHorizon = new Color(0.05f, 0.06f, 0.12f);
    public Color lavaHaze = new Color(1f, 0.32f, 0.1f);
    [Range(0f, 1f)] public float lavaHazeStrength = 0.5f;
    [Range(1f, 4f)] public float nightBrightness = 2.4f;

    static readonly Color LavaGlow = new Color(1f, 0.3f, 0.1f);

    Transform root;
    Collider lavaCol;
    Transform sea;
    Material seaMat;
    Material skyMat;
    Light sun;
    Light moon;
    Light lavaLight;
    Camera cam;
    ParticleSystem emberPs;
    ParticleSystem smokePs;
    ParticleSystem cloudPs;
    ParticleSystem.Particle[] cloudBuf;
    float cloudTimer;
    Vector3 center;
    float levelRadius = 60f;
    float baseY;
    float topY;
    float startLavaY;
    float heightK;
    float dayK;
    Color curHorizon;
    Color curTop;
    readonly List<Material> volcanoMats = new List<Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryCreate();
    }

    static void TryCreate()
    {
        if (FindObjectOfType<WorldAmbience>() != null) return;
        if (FindObjectOfType<PlayerController>() == null || FindObjectOfType<LavaRiser>() == null) return;
        new GameObject("World Ambience").AddComponent<WorldAmbience>();
    }

    void Start()
    {
        root = transform;
        cam = Camera.main;
        if (lava == null)
        {
            LavaRiser lr = FindObjectOfType<LavaRiser>();
            if (lr != null) lava = lr.transform;
        }
        if (lava != null) lavaCol = lava.GetComponent<Collider>();

        MeasureLevel();

        if (cam != null)
        {
            cam.allowHDR = true;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 6000f);
            cam.clearFlags = CameraClearFlags.Skybox;
        }

        sun = RenderSettings.sun;
        if (sun == null)
            foreach (Light l in FindObjectsOfType<Light>())
                if (l.type == LightType.Directional) { sun = l; break; }

        if (dynamicSky) BuildSky();
        if (fogAndLight) BuildLights();
        if (infiniteLava && lava != null) BuildSea();
        if (embers) BuildEmbers();
        if (clouds) BuildClouds();
        if (distantScenery) BuildScenery();
        UpdateAll(0f);
    }

    void MeasureLevel()
    {
        Bounds b = new Bounds();
        bool first = true;
        foreach (Renderer r in FindObjectsOfType<Renderer>())
        {
            if (lava != null && r.transform.IsChildOf(lava)) continue;
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            if (r.bounds.size.magnitude > 600f) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        if (first) b = new Bounds(Vector3.zero, Vector3.one * 100f);

        center = new Vector3(b.center.x, 0f, b.center.z);
        levelRadius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), 30f, 400f);
        startLavaY = LavaTop(b.min.y);
        baseY = startLavaY;
        topY = summitHeight > 0f ? summitHeight : b.max.y;
        if (topY < baseY + 50f) topY = baseY + 50f;
    }

    float LavaTop(float fallback)
    {
        if (lavaCol != null) return lavaCol.bounds.max.y;
        Renderer r = lava != null ? lava.GetComponent<Renderer>() : null;
        if (r != null) return r.bounds.max.y;
        return fallback;
    }

    static Shader LoadShader(string res, string name)
    {
        Shader s = Resources.Load<Shader>(res);
        if (s == null) s = Shader.Find(name);
        return s;
    }

    void BuildSky()
    {
        Shader s = LoadShader("AmbienceSky", "OnlyClimb/World/Sky");
        if (s == null) { dynamicSky = false; return; }
        skyMat = new Material(s);
        RenderSettings.skybox = skyMat;
    }

    void BuildLights()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.ambientMode = AmbientMode.Trilight;

        moon = NewLight("Moon Light", new Color(0.55f, 0.65f, 1f), 0f, LightShadows.None);
        lavaLight = NewLight("Lava Glow Light", LavaGlow, 0.6f, LightShadows.None);
        lavaLight.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
    }

    Light NewLight(string n, Color c, float i, LightShadows sh)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(root, false);
        Light l = g.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = c;
        l.intensity = i;
        l.shadows = sh;
        l.shadowStrength = 0.6f;
        return l;
    }

    void BuildSea()
    {
        Renderer lr = lava.GetComponent<Renderer>();
        Texture tex = null;
        if (lr != null && lr.sharedMaterial != null) tex = lr.sharedMaterial.mainTexture;

        Shader s = LoadShader("LavaSurface", "OnlyClimb/World/LavaSurface");
        if (s == null) return;
        seaMat = new Material(s);
        if (tex != null) seaMat.mainTexture = tex;
        seaMat.SetFloat("_Tile", lavaTile);
        seaMat.SetFloat("_Intensity", lavaBrightness);

        GameObject g = new GameObject("Lava Sea");
        g.transform.SetParent(root, false);
        g.tag = "Lava";
        g.layer = lava.gameObject.layer;
        MeshFilter mf = g.AddComponent<MeshFilter>();
        mf.sharedMesh = Quad(seaSize);
        MeshRenderer mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterial = seaMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        BoxCollider bc = g.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(seaSize, 60f, seaSize);
        bc.center = new Vector3(0f, -30.3f, 0f);
        Rigidbody rb = g.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        sea = g.transform;
        if (lr != null)
        {
            lr.sharedMaterial = seaMat;
            lr.enabled = false;
        }
    }

    static Mesh Quad(float size)
    {
        float h = size * 0.5f;
        Mesh m = new Mesh();
        m.vertices = new[] { new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h), new Vector3(h, 0f, h), new Vector3(h, 0f, -h) };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        m.bounds = new Bounds(Vector3.zero, new Vector3(size, 1f, size));
        return m;
    }

    void BuildEmbers()
    {
        emberPs = NewPs("Embers", true, 350);
        ParticleSystem.MainModule m = emberPs.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 9f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.35f), new Color(1f, 0.3f, 0.08f));
        m.gravityModifier = -0.12f;
        ParticleSystem.EmissionModule em = emberPs.emission;
        em.rateOverTime = emberRateLow;
        ParticleSystem.ShapeModule sh = emberPs.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(70f, 30f, 70f);
        ParticleSystem.NoiseModule nz = emberPs.noise;
        nz.enabled = true;
        nz.strength = 0.9f;
        nz.frequency = 0.25f;
        nz.scrollSpeed = 0.3f;
        ParticleSystem.ColorOverLifetimeModule col = emberPs.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.9f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 0.5f), new GradientColorKey(new Color(0.8f, 0.1f, 0.02f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        emberPs.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetFloat("_Intensity", 3f);
        emberPs.Play();

        smokePs = NewPs("Lava Smoke", false, 120);
        smokePs.GetComponent<ParticleSystemRenderer>().maxParticleSize = 0.6f;
        ParticleSystem.MainModule sm = smokePs.main;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(12f, 20f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        sm.startSize = new ParticleSystem.MinMaxCurve(14f, 30f);
        sm.startColor = new Color(0.35f, 0.2f, 0.16f, 0.35f);
        sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        ParticleSystem.EmissionModule se = smokePs.emission;
        se.rateOverTime = 8f;
        ParticleSystem.ShapeModule ss = smokePs.shape;
        ss.enabled = true;
        ss.shapeType = ParticleSystemShapeType.Box;
        ss.scale = new Vector3(240f, 2f, 240f);
        ParticleSystem.VelocityOverLifetimeModule vl = smokePs.velocityOverLifetime;
        vl.enabled = true;
        vl.space = ParticleSystemSimulationSpace.World;
        vl.x = new ParticleSystem.MinMaxCurve(wind.x * 0.5f, wind.x * 0.7f);
        vl.y = new ParticleSystem.MinMaxCurve(1.2f, 2.5f);
        vl.z = new ParticleSystem.MinMaxCurve(wind.z * 0.5f, wind.z * 0.7f);
        ParticleSystem.ColorOverLifetimeModule sc = smokePs.colorOverLifetime;
        sc.enabled = true;
        Gradient sg = new Gradient();
        sg.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.55f, 0.3f), 0f), new GradientColorKey(new Color(0.45f, 0.4f, 0.4f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.2f), new GradientAlphaKey(0f, 1f) });
        sc.color = sg;
        ParticleSystem.SizeOverLifetimeModule sz = smokePs.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
        smokePs.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture = SoftTexture(64, 0.7f, 11);
        smokePs.Play();
    }

    ParticleSystem NewPs(string n, bool additive, int max)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(root, false);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule m = ps.main;
        m.playOnAwake = false;
        m.loop = true;
        m.maxParticles = max;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = ParticleMat(additive, additive ? DotTexture() : SoftTexture(64, 0.5f, 3));
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    Material ParticleMat(bool additive, Texture tex)
    {
        Shader s = LoadShader("AmbienceParticle", "OnlyClimb/World/Particle");
        if (s == null) s = LoadShader("FireworkParticle", "OnlyClimb/FX/Firework");
        Material m = new Material(s);
        m.mainTexture = tex;
        m.SetFloat("_SrcBlend", 5f);
        m.SetFloat("_DstBlend", additive ? 1f : 10f);
        m.SetFloat("_Additive", additive ? 1f : 0f);
        m.SetFloat("_Intensity", 1f);
        return m;
    }

    static Texture2D DotTexture()
    {
        int n = 32;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float v = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                v = v * v * (3f - 2f * v);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(v * 255f));
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    static Texture2D SoftTexture(int n, float noiseAmount, int s)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        float ox = s * 17.31f, oy = s * 9.77f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float dx = u * 2f - 1f, dy = v * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float blob = Mathf.Clamp01(1f - r);
                blob = blob * blob * (3f - 2f * blob);
                float f = 0f, amp = 0.5f, fr = 3f;
                for (int o = 0; o < 4; o++)
                {
                    f += Mathf.PerlinNoise(ox + u * fr, oy + v * fr) * amp;
                    amp *= 0.5f;
                    fr *= 2f;
                }
                float a = Mathf.Clamp01(blob * Mathf.Lerp(1f, f * 1.9f, noiseAmount));
                float shade = Mathf.Lerp(0.78f, 1f, v);
                byte c = (byte)(shade * 255f);
                px[y * n + x] = new Color32(c, c, c, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    void BuildClouds()
    {
        cloudPs = NewPs("Clouds", false, 600);
        ParticleSystemRenderer r = cloudPs.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial.mainTexture = SoftTexture(128, 0.85f, 5);
        r.sortingFudge = 50f;
        r.maxParticleSize = 0.55f;
        ParticleSystem.MainModule m = cloudPs.main;
        m.startLifetime = 100000f;
        m.loop = false;

        float span = topY - baseY;
        float[] layers = { baseY + span * 0.32f, baseY + span * 0.6f, baseY + span * 0.88f, topY + 45f };
        System.Random rng = new System.Random(seed + 7);
        cloudPs.Play();
        foreach (float ly in layers)
        {
            for (int i = 0; i < Mathf.Min(cloudsPerLayer, 30); i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rr = Mathf.Lerp(levelRadius * 0.5f, cloudRadius, Mathf.Sqrt((float)rng.NextDouble()));
                Vector3 p = center + new Vector3(Mathf.Cos(a) * rr, ly + ((float)rng.NextDouble() - 0.5f) * 14f, Mathf.Sin(a) * rr);
                int puffs = 2 + rng.Next(3);
                float size = Mathf.Lerp(28f, 85f, (float)rng.NextDouble());
                for (int k = 0; k < puffs; k++)
                {
                    ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
                    ep.position = p + new Vector3(((float)rng.NextDouble() - 0.5f) * size, ((float)rng.NextDouble() - 0.5f) * size * 0.15f, ((float)rng.NextDouble() - 0.5f) * size);
                    ep.velocity = wind * Mathf.Lerp(0.7f, 1.2f, (float)rng.NextDouble());
                    ep.startSize = size * Mathf.Lerp(0.6f, 1.1f, (float)rng.NextDouble());
                    ep.startLifetime = 100000f;
                    ep.rotation = (float)rng.NextDouble() * 360f;
                    ep.startColor = new Color(1f, 1f, 1f, Mathf.Lerp(0.35f, 0.7f, (float)rng.NextDouble()));
                    cloudPs.Emit(ep, 1);
                }
            }
        }
        cloudBuf = new ParticleSystem.Particle[m.maxParticles];
    }

    void UpdateClouds(float dt)
    {
        if (cloudPs == null) return;
        cloudTimer -= dt;
        if (cloudTimer > 0f) return;
        cloudTimer = 0.5f;

        Color c = Color.Lerp(curHorizon, Color.white * Mathf.Lerp(0.32f, 1f, dayK), 0.65f);
        c = Color.Lerp(c, LavaGlow, (1f - heightK) * 0.15f);
        int n = cloudPs.GetParticles(cloudBuf);
        Vector3 w = wind.sqrMagnitude > 0.001f ? wind.normalized : Vector3.right;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = cloudBuf[i].position;
            Vector3 rel = p - center;
            rel.y = 0f;
            if (rel.magnitude > cloudRadius * 1.05f && Vector3.Dot(rel, w) > 0f)
            {
                Vector3 back = rel - w * Vector3.Dot(rel, w) * 2f;
                cloudBuf[i].position = new Vector3(center.x + back.x, p.y, center.z + back.z);
            }
            Color32 old = cloudBuf[i].startColor;
            Color nc = c;
            nc.a = old.a / 255f;
            cloudBuf[i].startColor = nc;
        }
        cloudPs.SetParticles(cloudBuf, n);
    }

    void BuildScenery()
    {
        System.Random rng = new System.Random(seed);
        Material rock = NewSolid(new Color(0.25f, 0.21f, 0.19f), 0.08f);
        Material darkRock = NewSolid(new Color(0.15f, 0.12f, 0.11f), 0.05f);
        Material grass = NewSolid(new Color(0.32f, 0.5f, 0.22f), 0.1f);
        Material snow = NewSolid(new Color(0.9f, 0.92f, 0.96f), 0.25f);
        if (rock == null) return;

        Transform holder = new GameObject("Distant Scenery").transform;
        holder.SetParent(root, false);
        float span = topY - baseY;

        for (int i = 0; i < islands; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = Mathf.Lerp(levelRadius + 70f, 850f, Mathf.Pow((float)rng.NextDouble(), 0.8f));
            float y = baseY + span * Mathf.Lerp(0.12f, 1.08f, (float)rng.NextDouble());
            float R = Mathf.Lerp(7f, 28f, (float)rng.NextDouble()) * Mathf.Lerp(1f, 2.2f, dist / 850f);
            float H = R * Mathf.Lerp(1.4f, 2.6f, (float)rng.NextDouble());
            float hk = (y - baseY) / span;
            Material top = hk > 0.85f ? snow : hk < 0.22f ? darkRock : grass;
            Mesh mesh = RockMesh(rng, R, H, 11 + rng.Next(5), 0);
            Place(holder, "Island", mesh, new Vector3(center.x + Mathf.Cos(a) * dist, y, center.z + Mathf.Sin(a) * dist), (float)rng.NextDouble() * 360f, rock, top);
        }

        for (int i = 0; i < pillars; i++)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = Mathf.Lerp(levelRadius + 50f, 420f, (float)rng.NextDouble());
            float topAt = baseY + span * Mathf.Lerp(0.15f, 0.8f, (float)rng.NextDouble());
            float H = topAt - (startLavaY - 40f);
            float R = Mathf.Lerp(7f, 20f, (float)rng.NextDouble());
            Mesh mesh = RockMesh(rng, R, H, 9 + rng.Next(4), 1);
            Place(holder, "Rock Pillar", mesh, new Vector3(center.x + Mathf.Cos(a) * dist, topAt, center.z + Mathf.Sin(a) * dist), (float)rng.NextDouble() * 360f, rock, darkRock);
        }

        Shader ls = LoadShader("LavaSurface", "OnlyClimb/World/LavaSurface");
        for (int i = 0; i < volcanoes; i++)
        {
            float a = (i + (float)rng.NextDouble() * 0.6f) / Mathf.Max(1, volcanoes) * Mathf.PI * 2f;
            float dist = Mathf.Lerp(1300f, 2300f, (float)rng.NextDouble());
            float R = Mathf.Lerp(420f, 720f, (float)rng.NextDouble());
            float H = Mathf.Lerp(300f, 560f, (float)rng.NextDouble());
            Material crater = darkRock;
            if (ls != null)
            {
                crater = new Material(ls);
                if (seaMat != null) crater.mainTexture = seaMat.mainTexture;
                crater.SetFloat("_Tile", 60f);
                crater.SetFloat("_Intensity", 2.2f);
                volcanoMats.Add(crater);
            }
            Mesh mesh = RockMesh(rng, R, H, 18, 2);
            Vector3 pos = new Vector3(center.x + Mathf.Cos(a) * dist, startLavaY - 90f + H, center.z + Mathf.Sin(a) * dist);
            Place(holder, "Volcano", mesh, pos, (float)rng.NextDouble() * 360f, darkRock, crater);
            if (i % 2 == 0) Plume(holder, pos + Vector3.up * 10f, R * 0.12f);
        }
    }

    Material NewSolid(Color c, float gloss)
    {
        Shader s = Shader.Find("Standard");
        if (s == null)
        {
            foreach (Renderer r in FindObjectsOfType<MeshRenderer>())
                if (r.sharedMaterial != null && r.sharedMaterial.shader.name == "Standard") { s = r.sharedMaterial.shader; break; }
        }
        if (s == null) return null;
        Material m = new Material(s);
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        return m;
    }

    void Place(Transform holder, string n, Mesh mesh, Vector3 pos, float yaw, Material side, Material top)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(holder, false);
        g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterials = new[] { side, top };
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    void Plume(Transform holder, Vector3 at, float radius)
    {
        ParticleSystem ps = NewPs("Volcano Smoke", false, 90);
        ps.transform.SetParent(holder, false);
        ps.transform.position = at;
        ParticleSystem.MainModule m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(28f, 40f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(8f, 14f);
        m.startSize = new ParticleSystem.MinMaxCurve(90f, 170f);
        m.startColor = new Color(0.22f, 0.2f, 0.2f, 0.55f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.prewarm = true;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 2.2f;
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 12f;
        sh.radius = radius;
        sh.rotation = new Vector3(-90f, 0f, 0f);
        ParticleSystem.VelocityOverLifetimeModule vl = ps.velocityOverLifetime;
        vl.enabled = true;
        vl.space = ParticleSystemSimulationSpace.World;
        vl.x = new ParticleSystem.MinMaxCurve(wind.x * 3.5f, wind.x * 4.5f);
        vl.y = new ParticleSystem.MinMaxCurve(0f, 0.5f);
        vl.z = new ParticleSystem.MinMaxCurve(wind.z * 3.5f, wind.z * 4.5f);
        ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.2f));
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.5f, 0.25f), 0f), new GradientColorKey(Color.white, 0.25f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture = SoftTexture(64, 0.75f, 21);
        ps.Play();
    }

    static Mesh RockMesh(System.Random rng, float R, float H, int seg, int kind)
    {
        float[] rad, ys;
        if (kind == 1)
        {
            rad = new[] { 1f, 1.06f, 1f, 1.05f, 1.12f, 1.3f };
            ys = new[] { 0f, -0.03f, -0.3f, -0.6f, -0.85f, -1f };
        }
        else if (kind == 2)
        {
            rad = new[] { 0.16f, 0.2f, 0.32f, 0.55f, 0.82f, 1f };
            ys = new[] { 0f, -0.02f, -0.16f, -0.45f, -0.78f, -1f };
        }
        else
        {
            rad = new[] { 1f, 1.05f, 0.88f, 0.66f, 0.42f, 0.18f, 0f };
            ys = new[] { 0f, -0.07f, -0.22f, -0.43f, -0.66f, -0.88f, -1f };
        }

        int rings = rad.Length;
        Vector3[,] ring = new Vector3[rings, seg];
        float jitter = kind == 2 ? 0.08f : 0.3f;
        for (int i = 0; i < rings; i++)
            for (int j = 0; j < seg; j++)
            {
                float a = (j + ((float)rng.NextDouble() - 0.5f) * 0.35f) / seg * Mathf.PI * 2f;
                float r = R * rad[i] * (1f + ((float)rng.NextDouble() - 0.5f) * jitter * (i == 0 ? 0.4f : 1f));
                float y = ys[i] * H + (i == 0 ? ((float)rng.NextDouble() - 0.5f) * R * 0.05f : ((float)rng.NextDouble() - 0.5f) * H * 0.06f);
                ring[i, j] = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            }

        List<Vector3> v = new List<Vector3>();
        List<int> side = new List<int>();
        List<int> top = new List<int>();

        Vector3 c = new Vector3(0f, kind == 2 ? -H * 0.07f : R * 0.03f, 0f);
        for (int j = 0; j < seg; j++)
        {
            int k = (j + 1) % seg;
            Tri(v, top, c, ring[0, k], ring[0, j]);
        }
        for (int i = 0; i < rings - 1; i++)
            for (int j = 0; j < seg; j++)
            {
                int k = (j + 1) % seg;
                Vector3 a = ring[i, j], b = ring[i, k], d = ring[i + 1, j], e = ring[i + 1, k];
                Tri(v, side, a, b, e);
                if (rad[i + 1] > 0.001f) Tri(v, side, a, e, d);
            }

        Mesh m = new Mesh();
        if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
        m.SetVertices(v);
        m.subMeshCount = 2;
        m.SetTriangles(side, 0);
        m.SetTriangles(top, 1);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static void Tri(List<Vector3> v, List<int> idx, Vector3 a, Vector3 b, Vector3 c)
    {
        int s = v.Count;
        v.Add(a);
        v.Add(b);
        v.Add(c);
        idx.Add(s);
        idx.Add(s + 1);
        idx.Add(s + 2);
    }

    void Update()
    {
        UpdateAll(Time.deltaTime);
    }

    void UpdateAll(float dt)
    {
        if (cam == null) cam = Camera.main;
        Vector3 cp = cam != null ? cam.transform.position : center;
        float lavaY = LavaTop(baseY);
        baseY = Mathf.Min(baseY, lavaY);
        heightK = Mathf.Clamp01((cp.y - lavaY) / Mathf.Max(30f, topY - startLavaY));

        Vector3 sunDir = sun != null ? -sun.transform.forward : new Vector3(0.3f, 0.5f, 0.8f).normalized;
        float e = sunDir.y;
        dayK = Mathf.Clamp01((e + 0.08f) / 0.4f);
        float duskK = Mathf.Clamp01(1f - Mathf.Abs(e - 0.02f) / 0.28f);

        Color nTop = nightTop * nightBrightness + new Color(0.01f, 0.015f, 0.04f);
        Color nHor = nightHorizon * nightBrightness + new Color(0.02f, 0.03f, 0.06f);
        Color top = Color.Lerp(nTop, dayTop, dayK);
        Color hor = Color.Lerp(nHor, dayHorizon, dayK);
        top = Color.Lerp(top, duskTop, duskK * 0.6f);
        hor = Color.Lerp(hor, duskHorizon, duskK * 0.75f);
        float haze = lavaHazeStrength * Mathf.Pow(1f - heightK, 1.5f);
        hor = Color.Lerp(hor, Color.Lerp(lavaHaze, new Color(0.9f, 0.15f, 0.07f), 0.3f) * Mathf.Lerp(0.5f, 1f, dayK), haze);
        top = Color.Lerp(top, top * 0.7f, heightK * dayK * 0.4f);
        curTop = top;
        curHorizon = hor;

        if (skyMat != null)
        {
            skyMat.SetColor("_TopColor", top);
            skyMat.SetColor("_HorizonColor", hor);
            skyMat.SetColor("_BottomColor", Color.Lerp(hor, new Color(0.35f, 0.08f, 0.03f), 0.5f));
            skyMat.SetVector("_SunDir", sunDir);
            Color sc = Color.Lerp(new Color(1f, 0.45f, 0.18f), new Color(1f, 0.93f, 0.8f), Mathf.Clamp01(e / 0.35f));
            skyMat.SetColor("_SunColor", sc);
            skyMat.SetFloat("_SunGlow", Mathf.Lerp(0.35f, 0.9f, duskK));
            skyMat.SetFloat("_Stars", Mathf.Clamp01(1f - dayK * 1.6f));
        }

        if (fogAndLight)
        {
            RenderSettings.fogColor = hor;
            RenderSettings.fogStartDistance = Mathf.Lerp(fogStartLow, fogStartHigh, heightK);
            RenderSettings.fogEndDistance = Mathf.Lerp(fogEndLow, fogEndHigh, heightK);

            float nb = Mathf.Lerp(1f, nightBrightness, 0.6f);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.17f, 0.19f, 0.3f) * nb, Color.Lerp(top, hor, 0.3f) * 1.05f, dayK);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.13f, 0.13f, 0.2f) * nb, hor * 0.85f, dayK);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.12f, 0.1f, 0.09f) * nb, LavaGlow * 0.55f, Mathf.Pow(1f - heightK, 2f));

            if (sun != null)
            {
                sun.intensity = Mathf.SmoothStep(0f, 1.15f, Mathf.Clamp01((e + 0.03f) / 0.25f));
                sun.color = Color.Lerp(new Color(1f, 0.55f, 0.28f), new Color(1f, 0.96f, 0.88f), Mathf.Clamp01(e / 0.4f));
                sun.shadows = sun.intensity > 0.05f ? LightShadows.Soft : LightShadows.None;
            }
            if (moon != null)
            {
                moon.transform.rotation = Quaternion.LookRotation(-(-sunDir));
                moon.intensity = Mathf.Lerp(0.35f * Mathf.Lerp(1f, nightBrightness, 0.5f), 0f, Mathf.Clamp01((e + 0.15f) / 0.2f));
                moon.enabled = moon.intensity > 0.01f;
            }
            if (lavaLight != null)
                lavaLight.intensity = Mathf.Lerp(0.05f, Mathf.Lerp(0.55f, 0.9f, 1f - dayK), Mathf.Pow(1f - heightK, 2.2f));
        }

        if (sea != null)
        {
            float snap = Mathf.Max(1f, lavaTile);
            sea.position = new Vector3(Mathf.Round(cp.x / snap) * snap, lavaY + 0.02f, Mathf.Round(cp.z / snap) * snap);
        }

        if (emberPs != null)
        {
            emberPs.transform.position = new Vector3(cp.x, Mathf.Max(lavaY + 15f, cp.y - 5f), cp.z);
            ParticleSystem.EmissionModule em = emberPs.emission;
            em.rateOverTime = Mathf.Lerp(emberRateLow, emberRateHigh, Mathf.Pow(heightK, 0.6f));
        }
        if (smokePs != null)
        {
            smokePs.transform.position = new Vector3(cp.x, lavaY + 1f, cp.z);
            ParticleSystem.EmissionModule se = smokePs.emission;
            se.rateOverTime = Mathf.Lerp(9f, 2f, heightK);
        }

        UpdateClouds(dt);
    }

    void OnDestroy()
    {
        if (skyMat != null && RenderSettings.skybox == skyMat) RenderSettings.skybox = null;
    }
}
