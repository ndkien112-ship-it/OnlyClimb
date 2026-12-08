using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SkyLife : MonoBehaviour
{
    [Header("Birds")]
    public bool birds = true;
    public Vector2 birdInterval = new Vector2(16f, 30f);
    public Vector2Int flockSize = new Vector2Int(6, 11);
    public float birdSpeed = 13f;

    [Header("Airplane")]
    public bool airplanes = true;
    public Vector2 planeInterval = new Vector2(60f, 100f);
    public float planeSpeed = 62f;

    [Header("Hot air balloons")]
    public bool balloons = true;
    public int balloonCount = 3;

    [Header("Meteors")]
    public bool meteors = true;
    public Vector2 meteorEvery = new Vector2(55f, 100f);
    public Vector2 meteorEveryNight = new Vector2(35f, 70f);
    public Vector2 meteorImpactDistance = new Vector2(450f, 850f);
    public Vector2 meteorRadius = new Vector2(26f, 42f);
    public Vector2 meteorFallSpeed = new Vector2(36f, 50f);

    Transform player;
    Camera cam;
    Material lit;
    Material glow;
    Material soft;
    Texture2D softTex;
    float nextBird, nextPlane, nextMeteor;
    readonly List<Balloon> balloonList = new List<Balloon>();
    Vector3 wind;
    AudioClip jetClip;
    public AudioClip Rumble { get { return jetClip; } }

    static readonly Color[] BalloonColors =
    {
        new Color(0.95f, 0.25f, 0.2f), new Color(1f, 0.8f, 0.15f), new Color(0.2f, 0.55f, 1f),
        new Color(0.3f, 0.85f, 0.4f), new Color(0.75f, 0.35f, 0.95f), new Color(1f, 1f, 1f), new Color(1f, 0.5f, 0.1f)
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        TryCreate();
    }

    static void OnLoaded(Scene s, LoadSceneMode m)
    {
        TryCreate();
    }

    static void TryCreate()
    {
        if (FindObjectOfType<SkyLife>() != null) return;
        if (FindObjectOfType<PlayerController>() == null) return;
        new GameObject("Sky Life").AddComponent<SkyLife>();
    }

    void Start()
    {
        player = FindObjectOfType<PlayerController>().transform;
        cam = Camera.main;

        GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lit = new Material(probe.GetComponent<Renderer>().sharedMaterial.shader);
        DestroyImmediate(probe);

        Shader sprite = Shader.Find("Sprites/Default");
        glow = new Material(sprite);
        softTex = MakeSoftTexture();
        soft = new Material(sprite);
        soft.mainTexture = softTex;

        float a = Random.value * Mathf.PI * 2f;
        wind = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.2f;
        jetClip = SoundBank.Load("jet_rumble");
        if (jetClip == null) jetClip = MakeJetRumble();

        nextBird = Time.time + Random.Range(4f, 9f);
        nextPlane = Time.time + Random.Range(25f, 45f);
        nextMeteor = Time.time + Random.Range(20f, 35f);

        if (balloons)
            for (int i = 0; i < balloonCount; i++) balloonList.Add(MakeBalloon(i * (360f / balloonCount) + Random.Range(-30f, 30f)));
    }

    void Update()
    {
        if (player == null) return;
        if (cam == null) cam = Camera.main;

        if (birds && !DayNightCycle.IsNight && Time.time >= nextBird)
        {
            SpawnFlock();
            nextBird = Time.time + Random.Range(birdInterval.x, birdInterval.y);
        }

        if (airplanes && Time.time >= nextPlane)
        {
            SpawnPlane();
            nextPlane = Time.time + Random.Range(planeInterval.x, planeInterval.y);
        }

        if (meteors && Time.time >= nextMeteor)
        {
            int n = Random.value < (DayNightCycle.IsNight ? 0.3f : 0.12f) ? 2 : 1;
            StartCoroutine(MeteorShower(n));
            Vector2 r = DayNightCycle.IsNight ? meteorEveryNight : meteorEvery;
            nextMeteor = Time.time + Random.Range(r.x, r.y);
        }

        foreach (Balloon b in balloonList) TickBalloon(b);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Input.GetKeyDown(KeyCode.F7)) SpawnFlock();
        if (Input.GetKeyDown(KeyCode.F8)) SpawnPlane();
        if (Input.GetKeyDown(KeyCode.F9)) SkyMeteor.Launch(this, player);
#endif
    }

    Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    Vector3 RandomDir()
    {
        float a = Random.value * Mathf.PI * 2f;
        return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
    }

    void SpawnFlock()
    {
        Vector3 dir = RandomDir();
        Vector3 side = Vector3.Cross(Vector3.up, dir) * (Random.value < 0.5f ? 1f : -1f);
        Vector3 origin = Flat(player.position) + side * Random.Range(45f, 100f) - dir * 230f;
        origin.y = player.position.y + Random.Range(18f, 50f);

        GameObject root = new GameObject("Bird_Flock");
        root.transform.position = origin;
        root.transform.rotation = Quaternion.LookRotation(dir);
        SkyFlock f = root.AddComponent<SkyFlock>();
        f.velocity = dir * birdSpeed * Random.Range(0.85f, 1.15f);
        f.life = 460f / birdSpeed;

        int count = Random.Range(flockSize.x, flockSize.y + 1);
        Color ink = new Color(0.07f, 0.07f, 0.1f);
        for (int i = 0; i < count; i++)
        {
            int rank = (i + 1) / 2;
            float s = i == 0 ? 0f : (i % 2 == 0 ? 1f : -1f);
            Vector3 local = new Vector3(s * rank * 2.6f, Random.Range(-0.6f, 0.6f), -rank * 2.1f) + Random.insideUnitSphere * 0.4f;
            SkyBird b = MakeBird(root.transform, local, ink, Random.Range(1.5f, 1.9f));
            f.birds.Add(b);
        }
    }

    SkyBird MakeBird(Transform parent, Vector3 local, Color color, float scale)
    {
        GameObject g = new GameObject("Bird");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = local;
        g.transform.localScale = Vector3.one * scale;
        Material m = new Material(glow);
        m.color = color;

        MeshObject(g.transform, "Body", BodyMesh(), m);
        Transform r = MeshObject(g.transform, "WingR", WingMesh(1f), m);
        Transform l = MeshObject(g.transform, "WingL", WingMesh(-1f), m);
        r.localPosition = l.localPosition = new Vector3(0f, 0.04f, 0.1f);

        SkyBird b = g.AddComponent<SkyBird>();
        b.left = l;
        b.right = r;
        b.phase = Random.value * 10f;
        b.rate = Random.Range(4.2f, 5.6f);
        return b;
    }

    Transform MeshObject(Transform parent, string name, Mesh mesh, Material m)
    {
        GameObject g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(parent, false);
        g.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return g.transform;
    }

    static Mesh bodyMesh, wingR, wingL;

    static Mesh BodyMesh()
    {
        if (bodyMesh != null) return bodyMesh;
        bodyMesh = new Mesh();
        bodyMesh.vertices = new[]
        {
            new Vector3(0f, 0f, 0.75f), new Vector3(0.12f, 0f, 0f), new Vector3(0f, 0.1f, 0.05f), new Vector3(-0.12f, 0f, 0f), new Vector3(0f, -0.08f, 0f),
            new Vector3(0f, 0f, -0.45f), new Vector3(0.22f, 0f, -0.75f), new Vector3(-0.22f, 0f, -0.75f)
        };
        bodyMesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1, 5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4, 5, 6, 7 };
        bodyMesh.RecalculateNormals();
        return bodyMesh;
    }

    static Mesh WingMesh(float side)
    {
        if (side > 0f && wingR != null) return wingR;
        if (side < 0f && wingL != null) return wingL;
        Mesh m = new Mesh();
        m.vertices = new[]
        {
            new Vector3(0f, 0f, 0.3f), new Vector3(0f, 0f, -0.3f), new Vector3(side * 0.7f, 0.05f, 0.18f),
            new Vector3(side * 0.75f, 0.05f, -0.22f), new Vector3(side * 1.45f, 0f, -0.15f)
        };
        m.triangles = new[] { 0, 1, 2, 2, 1, 3, 2, 3, 4 };
        m.RecalculateNormals();
        if (side > 0f) wingR = m;
        else wingL = m;
        return m;
    }

    GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(t);
        DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        Renderer r = g.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return g;
    }

    Material Lit(Color c, float smooth)
    {
        Material m = new Material(lit);
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        return m;
    }

    Material Glow(Color c)
    {
        Material m = new Material(glow);
        m.color = c;
        return m;
    }

    void SpawnPlane()
    {
        Vector3 dir = RandomDir();
        Vector3 side = Vector3.Cross(Vector3.up, dir) * (Random.value < 0.5f ? 1f : -1f);
        Vector3 start = Flat(player.position) + side * Random.Range(200f, 330f) - dir * 900f;
        start.y = player.position.y + Random.Range(150f, 220f);

        GameObject root = new GameObject("Airplane");
        root.transform.position = start;
        root.transform.rotation = Quaternion.LookRotation(dir);
        root.transform.localScale = Vector3.one * 1.6f;
        Transform t = root.transform;

        Material body = Lit(new Color(0.94f, 0.95f, 0.97f), 0.7f);
        Material accent = Lit(Random.value < 0.5f ? new Color(0.85f, 0.15f, 0.15f) : new Color(0.1f, 0.35f, 0.85f), 0.6f);
        Material dark = Lit(new Color(0.25f, 0.27f, 0.3f), 0.5f);

        GameObject fus = Prim(PrimitiveType.Capsule, t, Vector3.zero, new Vector3(2.4f, 9f, 2.4f), body);
        fus.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Prim(PrimitiveType.Cube, t, new Vector3(0f, 0.1f, 0.6f), new Vector3(24f, 0.25f, 3.6f), body);
        Prim(PrimitiveType.Cube, t, new Vector3(0f, 0.4f, -8.2f), new Vector3(8f, 0.2f, 1.8f), body);
        Prim(PrimitiveType.Cube, t, new Vector3(0f, 2.2f, -8.3f), new Vector3(0.25f, 3.8f, 2.4f), accent);
        Prim(PrimitiveType.Cube, t, new Vector3(0f, -0.25f, 0f), new Vector3(2.45f, 0.35f, 15f), accent);
        Transform[] engines = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -5.2f : 5.2f;
            GameObject e = Prim(PrimitiveType.Cylinder, t, new Vector3(x, -0.9f, 1.6f), new Vector3(1.3f, 1.6f, 1.3f), dark);
            e.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            engines[i] = e.transform;
        }

        GameObject red = Prim(PrimitiveType.Sphere, t, new Vector3(-12f, 0.2f, 0.4f), Vector3.one * 0.9f, Glow(new Color(1f, 0.15f, 0.1f)));
        GameObject green = Prim(PrimitiveType.Sphere, t, new Vector3(12f, 0.2f, 0.4f), Vector3.one * 0.9f, Glow(new Color(0.2f, 1f, 0.3f)));
        GameObject strobe = Prim(PrimitiveType.Sphere, t, new Vector3(0f, 4.2f, -9.2f), Vector3.one * 1.1f, Glow(Color.white));

        foreach (Transform e in engines)
        {
            GameObject tr = new GameObject("Contrail");
            tr.transform.SetParent(t, false);
            tr.transform.localPosition = e.localPosition + new Vector3(0f, 0f, -2f);
            TrailRenderer trail = tr.AddComponent<TrailRenderer>();
            trail.sharedMaterial = soft;
            trail.time = 7f;
            trail.minVertexDistance = 4f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(1f, 4.5f));
            trail.widthMultiplier = 1f;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.93f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.35f, 0.4f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
        }

        AudioSource src = root.AddComponent<AudioSource>();
        src.clip = jetClip;
        src.loop = true;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 60f;
        src.maxDistance = 650f;
        src.dopplerLevel = 0.4f;
        src.volume = 0.35f;
        src.priority = 200;
        src.Play();

        SkyPlane p = root.AddComponent<SkyPlane>();
        p.velocity = dir * planeSpeed;
        p.life = 1800f / planeSpeed;
        p.red = red.transform;
        p.green = green.transform;
        p.strobe = strobe.GetComponent<Renderer>();
    }

    class Balloon
    {
        public Transform root;
        public Transform flame;
        public float offsetY;
        public float bob;
        public float burn;
    }

    Balloon MakeBalloon(float angle)
    {
        Balloon b = new Balloon();
        GameObject root = new GameObject("HotAirBalloon");
        b.root = root.transform;
        b.offsetY = Random.Range(15f, 75f);
        b.bob = Random.value * 10f;
        Place(b, angle);

        Color a = BalloonColors[Random.Range(0, BalloonColors.Length)];
        Color c = BalloonColors[Random.Range(0, BalloonColors.Length)];
        if (c == a) c = Color.white;
        Material env = Lit(Color.white, 0.25f);
        env.mainTexture = StripeTexture(a, c);

        Prim(PrimitiveType.Sphere, b.root, Vector3.zero, new Vector3(14f, 16.5f, 14f), env);
        Prim(PrimitiveType.Cylinder, b.root, new Vector3(0f, -8.4f, 0f), new Vector3(5.5f, 1.6f, 5.5f), env);
        Material wicker = Lit(new Color(0.55f, 0.36f, 0.18f), 0.1f);
        Prim(PrimitiveType.Cube, b.root, new Vector3(0f, -13.6f, 0f), new Vector3(2.6f, 1.9f, 2.6f), wicker);
        Material rope = Lit(new Color(0.3f, 0.22f, 0.15f), 0f);
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0 ? 1f : -1f) * 1.15f;
            float z = (i < 2 ? 1f : -1f) * 1.15f;
            Prim(PrimitiveType.Cube, b.root, new Vector3(x * 1.35f, -11.2f, z * 1.35f), new Vector3(0.08f, 3.4f, 0.08f), rope);
        }
        b.flame = Prim(PrimitiveType.Sphere, b.root, new Vector3(0f, -11.4f, 0f), Vector3.one * 0.8f, Glow(new Color(1f, 0.65f, 0.15f, 0.9f))).transform;
        float s = Random.Range(0.9f, 1.25f);
        b.root.localScale = Vector3.one * s;
        return b;
    }

    void Place(Balloon b, float angle)
    {
        float r = Random.Range(170f, 270f);
        float a = angle * Mathf.Deg2Rad;
        Vector3 p = Flat(player.position) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
        p.y = player.position.y + b.offsetY;
        b.root.position = p;
    }

    void TickBalloon(Balloon b)
    {
        if (b.root == null) return;
        float dt = Time.deltaTime;
        b.bob += dt;
        Vector3 pos = b.root.position + wind * dt;
        float targetY = player.position.y + b.offsetY + Mathf.Sin(b.bob * 0.35f) * 4f;
        pos.y = Mathf.MoveTowards(pos.y, targetY, 1.2f * dt);
        b.root.position = pos;
        b.root.rotation = Quaternion.Euler(Mathf.Sin(b.bob * 0.5f) * 1.5f, b.bob * 2f, Mathf.Cos(b.bob * 0.4f) * 1.5f);

        b.burn -= dt;
        if (b.burn < -Random.Range(3f, 8f)) b.burn = Random.Range(0.8f, 1.6f);
        float f = b.burn > 0f ? 1.6f + Mathf.PerlinNoise(b.bob * 12f, 0f) * 1.2f : 0.5f + Mathf.PerlinNoise(b.bob * 6f, 1f) * 0.3f;
        b.flame.localScale = new Vector3(f * 0.7f, f * 1.3f, f * 0.7f);

        Vector3 d = Flat(pos - player.position);
        if (d.magnitude > 400f || d.magnitude < 110f)
        {
            Vector3 up = -wind.normalized;
            float ang = Mathf.Atan2(up.z, up.x) * Mathf.Rad2Deg + Random.Range(-50f, 50f);
            Place(b, ang);
        }
    }

    IEnumerator MeteorShower(int count)
    {
        for (int i = 0; i < count; i++)
        {
            SkyMeteor.Launch(this, player);
            yield return new WaitForSeconds(Random.Range(4f, 9f));
        }
    }

    ParticleSystem Particles(Transform parent, string name, Material m)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.duration = 1f;
        var em = ps.emission;
        em.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1f;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    static void Burst(ParticleSystem ps, int count, float radius)
    {
        var shape = ps.shape;
        shape.radius = radius;
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var main = ps.main;
        main.maxParticles = count + 10;
        ps.Play();
    }

    static void Fade(ParticleSystem ps, Color a, Color b, float alpha, float grow)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
            new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, grow)));
    }

    static Texture2D MakeSoftTexture()
    {
        const int n = 64;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * n + x] = new Color(1f, 1f, 1f, d * d * (3f - 2f * d));
            }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    static Texture2D StripeTexture(Color a, Color b)
    {
        Texture2D t = new Texture2D(16, 8, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Repeat;
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 16; x++)
            {
                Color c = (x / 2) % 2 == 0 ? a : b;
                if (y == 3) c = Color.Lerp(c, Color.white, 0.6f);
                t.SetPixel(x, y, c);
            }
        t.Apply();
        return t;
    }

    static AudioClip MakeJetRumble()
    {
        const int rate = 22050;
        int n = rate * 2;
        float[] d = new float[n];
        float lp = 0f, lp2 = 0f;
        System.Random rng = new System.Random(7);
        for (int i = 0; i < n; i++)
        {
            float w = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (w - lp) * 0.06f;
            lp2 += (lp - lp2) * 0.1f;
            float t = i / (float)rate;
            float hiss = (w - lp) * 0.05f;
            d[i] = (lp2 * 2.4f + hiss) * (0.85f + 0.15f * Mathf.Sin(t * Mathf.PI));
        }
        int fade = rate / 20;
        for (int i = 0; i < fade; i++)
        {
            float k = i / (float)fade;
            d[i] = Mathf.Lerp(d[n - fade + i], d[i], k);
        }
        AudioClip c = AudioClip.Create("jet_rumble", n - fade, 1, rate, false);
        float[] cut = new float[n - fade];
        System.Array.Copy(d, cut, cut.Length);
        c.SetData(cut, 0);
        return c;
    }
}

public class SkyFlock : MonoBehaviour
{
    public Vector3 velocity;
    public float life;
    public readonly List<SkyBird> birds = new List<SkyBird>();
    float t;
    float seed;

    void Start()
    {
        seed = Random.value * 100f;
    }

    void Update()
    {
        t += Time.deltaTime;
        float turn = (Mathf.PerlinNoise(seed, t * 0.08f) - 0.5f) * 14f;
        velocity = Quaternion.Euler(0f, turn * Time.deltaTime, 0f) * velocity;
        Vector3 v = velocity + Vector3.up * Mathf.Sin(t * 0.6f + seed) * 1.2f;
        transform.position += v * Time.deltaTime;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(v), Time.deltaTime * 2f);
        if (t > life) Destroy(gameObject);
    }
}

public class SkyBird : MonoBehaviour
{
    public Transform left, right;
    public float phase, rate;
    Vector3 basePos;
    float glide;

    void Start()
    {
        basePos = transform.localPosition;
    }

    void Update()
    {
        phase += Time.deltaTime * rate;
        float g = Mathf.PerlinNoise(phase * 0.05f, basePos.x);
        glide = Mathf.Lerp(glide, g > 0.62f ? 1f : 0f, Time.deltaTime * 2f);
        float flap = Mathf.Sin(phase) * Mathf.Lerp(42f, 4f, glide) + Mathf.Lerp(8f, 12f, glide);
        right.localRotation = Quaternion.Euler(0f, 0f, flap);
        left.localRotation = Quaternion.Euler(0f, 0f, -flap);
        transform.localPosition = basePos + new Vector3(0f, -Mathf.Sin(phase) * 0.12f * (1f - glide) + Mathf.Sin(phase * 0.13f) * 0.5f, Mathf.Sin(phase * 0.21f) * 0.4f);
    }
}

public class SkyPlane : MonoBehaviour
{
    public Vector3 velocity;
    public float life;
    public Transform red, green;
    public Renderer strobe;
    float t;

    void Update()
    {
        t += Time.deltaTime;
        transform.position += velocity * Time.deltaTime;
        bool on = Mathf.Repeat(t, 1.3f) < 0.12f;
        strobe.enabled = on;
        float s = DayNightCycle.IsNight ? 2.2f : 0.9f;
        red.localScale = green.localScale = Vector3.one * s;
        if (t > life) Destroy(gameObject);
    }
}
