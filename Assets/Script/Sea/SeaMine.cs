using UnityEngine;

public class SeaMine : MonoBehaviour
{
    public Material material;
    public float triggerRadius = 2.6f;
    public float sway = 0f;
    public float swaySpeed = 0.4f;
    public float knock = 9f;

    static Mesh shared;
    Vector3 home;
    Vector3 swayAxis;
    float seed;
    bool armed = true;
    Light lamp;
    AudioSource beep;
    float beepTimer;

    void Start()
    {
        home = transform.position;
        swayAxis = transform.right;
        seed = Random.value * 10f;
        GameObject body = new GameObject("Mine Body", typeof(MeshFilter), typeof(MeshRenderer));
        body.transform.SetParent(transform, false);
        body.GetComponent<MeshFilter>().sharedMesh = Shared();
        body.GetComponent<MeshRenderer>().sharedMaterial = material;
        SphereCollider sc = gameObject.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 0.9f;
        GameObject lg = new GameObject("Mine Lamp");
        lg.transform.SetParent(transform, false);
        lg.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        lamp = lg.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, 0.15f, 0.1f);
        lamp.range = 5f;
        beep = gameObject.AddComponent<AudioSource>();
        beep.spatialBlend = 1f;
        beep.minDistance = 3f;
        beep.maxDistance = 30f;
        beep.rolloffMode = AudioRolloffMode.Linear;
    }

    static Mesh Shared()
    {
        if (shared != null) return shared;
        SeaMesh m = new SeaMesh();
        Color body = new Color(0.16f, 0.17f, 0.19f);
        Color spike = new Color(0.55f, 0.5f, 0.38f);
        Color band = new Color(0.75f, 0.12f, 0.08f);
        int seg = 14, rings = 9;
        Vector3[][] rr = new Vector3[rings + 1][];
        for (int r = 0; r <= rings; r++)
        {
            float phi = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, r / (float)rings);
            rr[r] = new Vector3[seg];
            for (int k = 0; k < seg; k++)
            {
                float th = k / (float)seg * Mathf.PI * 2f;
                rr[r][k] = new Vector3(Mathf.Cos(phi) * Mathf.Cos(th), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Sin(th)) * 0.75f + Vector3.up * 0.5f;
            }
        }
        for (int r = 0; r < rings; r++)
            for (int k = 0; k < seg; k++)
            {
                int k2 = (k + 1) % seg;
                Color col = r == rings / 2 ? band : body;
                m.Quad(rr[r][k], rr[r + 1][k], rr[r + 1][k2], rr[r][k2], col);
            }
        Vector3[] dirs =
        {
            Vector3.up, new Vector3(1, 0.35f, 0), new Vector3(-1, 0.35f, 0), new Vector3(0, 0.35f, 1), new Vector3(0, 0.35f, -1),
            new Vector3(0.7f, 0.75f, 0.7f), new Vector3(-0.7f, 0.75f, 0.7f), new Vector3(0.7f, 0.75f, -0.7f), new Vector3(-0.7f, 0.75f, -0.7f),
            new Vector3(0.7f, -0.2f, 0.7f), new Vector3(-0.7f, -0.2f, 0.7f), new Vector3(0.7f, -0.2f, -0.7f), new Vector3(-0.7f, -0.2f, -0.7f)
        };
        foreach (Vector3 d0 in dirs)
        {
            Vector3 d = d0.normalized;
            Vector3 a = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized * 0.09f;
            Vector3 b = Vector3.Cross(d, a).normalized * 0.09f;
            Vector3 root = Vector3.up * 0.5f + d * 0.68f;
            Vector3 tip = Vector3.up * 0.5f + d * 1.12f;
            m.Tri(root + a, root + b, tip, spike);
            m.Tri(root + b, root - a, tip, spike);
            m.Tri(root - a, root - b, tip, spike);
            m.Tri(root - b, root + a, tip, spike);
        }
        shared = m.Build("Sea Mine");
        return shared;
    }

    void Update()
    {
        if (!armed) return;
        float t = Time.time + seed;
        Vector3 p = home;
        if (sway > 0f) p += swayAxis * Mathf.Sin(t * swaySpeed) * sway;
        p.y = OceanSurface.Height(p) - 0.55f;
        transform.position = p;
        transform.rotation = Quaternion.Euler(Mathf.Sin(t * 1.3f) * 8f, t * 10f, Mathf.Cos(t * 1.1f) * 8f);

        BoatRower b = BoatRower.Instance;
        float d = b != null ? Vector3.Distance(Flat(b.transform.position), Flat(p)) : 999f;
        float rate = d < 10f ? 0.25f : d < 22f ? 0.6f : 1.4f;
        lamp.enabled = d < 28f;
        lamp.intensity = (Mathf.Repeat(t, rate) < rate * 0.4f) ? (d < 10f ? 4f : 2f) : 0.2f;
        beepTimer -= Time.deltaTime;
        if (d < 22f && beepTimer <= 0f)
        {
            beepTimer = rate;
            AudioClip c = SoundBank.Load("bomb_beep");
            if (c != null) beep.PlayOneShot(c, d < 10f ? 0.5f : 0.25f);
        }
        if (b != null && b.Active && d < triggerRadius) Explode(b);
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    void Explode(BoatRower b)
    {
        armed = false;
        b.Hit(transform.position, 1, knock, "MINE");
        
        AudioSource.PlayClipAtPoint(SoundBank.Load("mine_blast") ?? SoundBank.Load("bomb_boom"), transform.position, 1f);
        Splash(transform.position);
        Destroy(gameObject);
    }

    static Texture2D dot;
    public static Texture2D SoftDot()
    {
        if (dot != null) return dot;
        int n = 64;
        dot = new Texture2D(n, n, TextureFormat.RGBA32, false);
        dot.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x - n * 0.5f + 0.5f, y - n * 0.5f + 0.5f).magnitude / (n * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                dot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * (3f - 2f * a)));
            }
        dot.Apply();
        return dot;
    }

    public static void Splash(Vector3 at)
    {
        GameObject g = new GameObject("Sea Splash");
        g.transform.position = at;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop();
        var m = ps.main;
        m.duration = 0.4f;
        m.loop = false;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(6f, 14f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.4f, 1.3f);
        m.startColor = new Color(0.92f, 0.97f, 1f, 0.9f);
        m.gravityModifier = 1.6f;
        var e = ps.emission;
        e.rateOverTime = 0f;
        e.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });
        var s = ps.shape;
        s.shapeType = ParticleSystemShapeType.Cone;
        s.angle = 22f;
        s.radius = 0.8f;
        s.rotation = new Vector3(-90f, 0f, 0f);
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.material = new Material(Shader.Find("Sprites/Default")) { mainTexture = SoftDot() };
        GameObject fl = new GameObject("Blast Light");
        fl.transform.SetParent(g.transform, false);
        Light l = fl.AddComponent<Light>();
        l.color = new Color(1f, 0.6f, 0.3f);
        l.range = 18f;
        l.intensity = 6f;
        Object.Destroy(fl, 0.25f);
        ps.Play();
        Object.Destroy(g, 3f);
    }
}
