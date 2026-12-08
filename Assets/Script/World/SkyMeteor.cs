using System.Collections.Generic;
using UnityEngine;

public static class SkyFX
{
    static Shader rockShader, addShader, smokeShader;
    static Texture2D noiseTex, softTex, puffTex;
    static readonly List<Mesh> rocks = new List<Mesh>();

    static void Init()
    {
        if (rockShader != null) return;
        rockShader = Resources.Load<Shader>("SkyFX/MeteorRock");
        addShader = Resources.Load<Shader>("SkyFX/ParticleAdd");
        smokeShader = Resources.Load<Shader>("SkyFX/ParticleSmoke");
        Shader fallback = Shader.Find("Sprites/Default");
        if (rockShader == null) rockShader = fallback;
        if (addShader == null) addShader = fallback;
        if (smokeShader == null) smokeShader = fallback;
        noiseTex = MakeNoise(256);
        softTex = MakeSoft(64);
        puffTex = MakePuff(128);
    }

    public static Material Rock(float heat)
    {
        Init();
        Material m = new Material(rockShader);
        m.SetTexture("_Noise", noiseTex);
        m.SetFloat("_Heat", heat);
        return m;
    }

    public static Material Fire(bool puff)
    {
        Init();
        Material m = new Material(addShader);
        m.mainTexture = puff ? puffTex : softTex;
        return m;
    }

    public static Material Smoke()
    {
        Init();
        Material m = new Material(smokeShader);
        m.mainTexture = puffTex;
        return m;
    }

    public static Mesh RockMesh()
    {
        Init();
        if (rocks.Count < 4)
        {
            Mesh m = BuildRock(Random.Range(1, 99999));
            rocks.Add(m);
            return m;
        }
        return rocks[Random.Range(0, rocks.Count)];
    }

    public static bool SolidHit(Vector3 from, Vector3 dir, float dist, out Vector3 point)
    {
        point = Vector3.zero;
        RaycastHit[] hits = Physics.RaycastAll(from, dir, dist, ~0, QueryTriggerInteraction.Collide);
        float best = float.MaxValue;
        foreach (RaycastHit h in hits)
        {
            if (h.collider == null) continue;
            if (h.collider.isTrigger && !h.collider.CompareTag("Lava")) continue;
            if (h.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (h.collider.GetComponentInParent<SkyMeteor>() != null) continue;
            if (h.distance < best)
            {
                best = h.distance;
                point = h.point;
            }
        }
        return best < float.MaxValue;
    }

    public static ParticleSystem PS(Transform parent, string name, Material m, int max)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = max;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var em = ps.emission;
        em.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1f;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.maxParticleSize = 4f;
        r.sortMode = ParticleSystemSortMode.Distance;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    public static void Life(ParticleSystem ps, float a, float b)
    {
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(a, b);
    }

    public static void Size(ParticleSystem ps, float a, float b, float from, float to)
    {
        var main = ps.main;
        main.startSize = new ParticleSystem.MinMaxCurve(a, b);
        var s = ps.sizeOverLifetime;
        s.enabled = true;
        s.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from), new Keyframe(1f, to)));
    }

    public static void Speed(ParticleSystem ps, float a, float b)
    {
        var main = ps.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(a, b);
    }

    public static void Colors(ParticleSystem ps, Color[] c, float[] ct, float[] a, float[] at)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        GradientColorKey[] ck = new GradientColorKey[c.Length];
        for (int i = 0; i < c.Length; i++) ck[i] = new GradientColorKey(c[i], ct[i]);
        GradientAlphaKey[] ak = new GradientAlphaKey[a.Length];
        for (int i = 0; i < a.Length; i++) ak[i] = new GradientAlphaKey(a[i], at[i]);
        Gradient g = new Gradient();
        g.SetKeys(ck, ak);
        col.color = new ParticleSystem.MinMaxGradient(g);
        var main = ps.main;
        main.startColor = Color.white;
    }

    public static void Damp(ParticleSystem ps, float limit, float damp)
    {
        var lv = ps.limitVelocityOverLifetime;
        lv.enabled = true;
        lv.limit = limit;
        lv.dampen = damp;
    }

    public static void Turb(ParticleSystem ps, float strength, float freq)
    {
        var n = ps.noise;
        n.enabled = true;
        n.strength = strength;
        n.frequency = freq;
        n.scrollSpeed = 0.15f;
        n.quality = ParticleSystemNoiseQuality.Low;
    }

    public static void Burst(ParticleSystem ps, int count)
    {
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        ps.Play();
    }

    public static Transform Billboard(Transform parent, Material m, float size, Color c)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.name = "Glow";
        q.transform.SetParent(parent, false);
        q.transform.localScale = Vector3.one * size;
        Renderer r = q.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        m.color = c;
        q.AddComponent<SkyFacing>();
        return q.transform;
    }

    public static AudioSource Sound(GameObject g, AudioClip clip, float minD, float maxD, float vol, float pitch, bool loop)
    {
        AudioSource a = g.AddComponent<AudioSource>();
        a.clip = clip;
        a.spatialBlend = 1f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = minD;
        a.maxDistance = maxD;
        a.volume = vol;
        a.pitch = pitch;
        a.loop = loop;
        a.dopplerLevel = 0f;
        a.priority = 90;
        return a;
    }

    static float Hash(int x, int y, int z, int s)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + z * 1274126177 + s * 144665;
            h = (h ^ (h >> 13)) * 1103515245;
            h ^= h >> 16;
            return (h & 0xffff) / 65535f;
        }
    }

    static float Noise3(Vector3 p, int s)
    {
        int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
        float fx = p.x - x, fy = p.y - y, fz = p.z - z;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        fz = fz * fz * (3f - 2f * fz);
        float a = Mathf.Lerp(Hash(x, y, z, s), Hash(x + 1, y, z, s), fx);
        float b = Mathf.Lerp(Hash(x, y + 1, z, s), Hash(x + 1, y + 1, z, s), fx);
        float c = Mathf.Lerp(Hash(x, y, z + 1, s), Hash(x + 1, y, z + 1, s), fx);
        float d = Mathf.Lerp(Hash(x, y + 1, z + 1, s), Hash(x + 1, y + 1, z + 1, s), fx);
        return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz) * 2f - 1f;
    }

    static float Periodic(float x, float y, int period, int s)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int xa = ((x0 % period) + period) % period, xb = (xa + 1) % period;
        int ya = ((y0 % period) + period) % period, yb = (ya + 1) % period;
        float a = Mathf.Lerp(Hash(xa, ya, 0, s), Hash(xb, ya, 0, s), fx);
        float b = Mathf.Lerp(Hash(xa, yb, 0, s), Hash(xb, yb, 0, s), fx);
        return Mathf.Lerp(a, b, fy);
    }

    static Texture2D MakeNoise(int n)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Repeat;
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fbm = 0f, amp = 0.5f, sum = 0f;
                for (int o = 0; o < 5; o++)
                {
                    int p = 4 << o;
                    fbm += Periodic(x * p / (float)n, y * p / (float)n, p, 11 + o) * amp;
                    sum += amp;
                    amp *= 0.5f;
                }
                fbm /= sum;
                float r1 = 1f - Mathf.Abs(Periodic(x * 8f / n, y * 8f / n, 8, 51) * 2f - 1f);
                float r2 = 1f - Mathf.Abs(Periodic(x * 16f / n, y * 16f / n, 16, 77) * 2f - 1f);
                float ridge = Mathf.Pow(r1, 7f) * 0.75f + Mathf.Pow(r2, 9f) * 0.45f;
                px[y * n + x] = new Color(fbm, Mathf.Clamp01(ridge), 0f, 1f);
            }
        t.SetPixels(px);
        t.Apply(true);
        return t;
    }

    static Texture2D MakeSoft(int n)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * n + x] = new Color(1f, 1f, 1f, d * d * (3f - 2f * d));
            }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    static Texture2D MakePuff(int n)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float fbm = 0f, amp = 0.5f;
                for (int o = 0; o < 4; o++)
                {
                    int p = 4 << o;
                    fbm += Periodic(x * p / (float)n, y * p / (float)n, p, 300 + o) * amp;
                    amp *= 0.5f;
                }
                float edge = Mathf.Clamp01(1f - d * (0.85f + fbm * 0.6f));
                float a = edge * edge * (3f - 2f * edge) * (0.55f + fbm * 0.7f);
                float shade = 0.75f + 0.25f * (1f - d) + (fbm - 0.45f) * 0.3f;
                px[y * n + x] = new Color(shade, shade, shade, Mathf.Clamp01(a));
            }
        t.SetPixels(px);
        t.Apply(true);
        return t;
    }

    static Mesh BuildRock(int seed)
    {
        List<Vector3> v = new List<Vector3>();
        List<int> tri = new List<int>();
        float g = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] baseV =
        {
            new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
            new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
            new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
        };
        foreach (Vector3 b in baseV) v.Add(b.normalized);
        int[] f =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };
        tri.AddRange(f);
        for (int level = 0; level < 4; level++)
        {
            Dictionary<long, int> mid = new Dictionary<long, int>();
            List<int> next = new List<int>();
            for (int i = 0; i < tri.Count; i += 3)
            {
                int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                int ab = Mid(v, mid, a, b), bc = Mid(v, mid, b, c), ca = Mid(v, mid, c, a);
                next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            tri = next;
        }

        System.Random rng = new System.Random(seed);
        Vector3[] craters = new Vector3[7];
        float[] cr = new float[7];
        for (int i = 0; i < craters.Length; i++)
        {
            craters[i] = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f).normalized;
            cr[i] = 0.22f + (float)rng.NextDouble() * 0.3f;
        }
        Vector3 off = new Vector3(seed % 97, seed % 53, seed % 31);
        Vector3 stretch = new Vector3(1f + (float)rng.NextDouble() * 0.25f, 0.78f + (float)rng.NextDouble() * 0.15f, 1f + (float)rng.NextDouble() * 0.3f);
        for (int i = 0; i < v.Count; i++)
        {
            Vector3 p = v[i];
            float d = 1f + Noise3(p * 1.4f + off, seed) * 0.24f + Noise3(p * 3.6f + off, seed + 1) * 0.09f + Noise3(p * 9f + off, seed + 2) * 0.03f;
            for (int k = 0; k < craters.Length; k++)
            {
                float dist = (p - craters[k]).magnitude / cr[k];
                if (dist < 1f) d -= 0.1f * (1f - dist * dist);
                else if (dist < 1.3f) d += 0.035f * (1f - (dist - 1f) / 0.3f);
            }
            v[i] = Vector3.Scale(p * d, stretch);
        }

        Vector3[] flat = new Vector3[tri.Count];
        int[] idx = new int[tri.Count];
        for (int i = 0; i < tri.Count; i++)
        {
            flat[i] = v[tri[i]];
            idx[i] = i;
        }
        Mesh m = new Mesh();
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.vertices = flat;
        m.triangles = idx;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static int Mid(List<Vector3> v, Dictionary<long, int> cache, int a, int b)
    {
        long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
        int i;
        if (cache.TryGetValue(key, out i)) return i;
        v.Add(((v[a] + v[b]) * 0.5f).normalized);
        i = v.Count - 1;
        cache[key] = i;
        return i;
    }
}

public class SkyFacing : MonoBehaviour
{
    void LateUpdate()
    {
        Camera c = Camera.main;
        if (c != null) transform.rotation = c.transform.rotation;
    }
}

public class SkyMeteor : MonoBehaviour
{
    SkyLife sky;
    Vector3 velocity;
    float radius;
    float t;
    float fallTime;
    bool done;
    Transform rock;
    Material rockMat;
    Vector3 spin;
    Transform halo;
    Material haloMat;
    Light glow;
    AudioSource roar;
    readonly List<ParticleSystem> emitters = new List<ParticleSystem>();

    public static void Launch(SkyLife sky, Transform player)
    {
        if (player == null) return;
        Vector3 pp = player.position;
        Vector3 target = Vector3.zero;
        bool found = false;
        for (int i = 0; i < 12 && !found; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 t = new Vector3(pp.x, 0f, pp.z) + dir * Random.Range(sky.meteorImpactDistance.x, sky.meteorImpactDistance.y);
            Vector3 hp;
            if (SkyFX.SolidHit(new Vector3(t.x, pp.y + 900f, t.z), Vector3.down, 3000f, out hp))
            {
                target = hp;
                found = true;
            }
        }
        if (!found) return;

        float radius = Random.Range(sky.meteorRadius.x, sky.meteorRadius.y);
        float speed = Random.Range(sky.meteorFallSpeed.x, sky.meteorFallSpeed.y);
        float fall = Random.Range(16f, 22f);
        Vector3 toT = target - pp;
        toT.y = 0f;
        toT.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, toT) * (Random.value < 0.5f ? 1f : -1f);
        Vector3 h = (side * 0.85f + toT * Random.Range(-0.25f, 0.45f)).normalized;
        float ang = Random.Range(24f, 38f) * Mathf.Deg2Rad;
        Vector3 vel = (h * Mathf.Cos(ang) + Vector3.down * Mathf.Sin(ang)) * speed;

        GameObject g = new GameObject("Meteor");
        g.transform.position = target - vel * fall;
        SkyMeteor m = g.AddComponent<SkyMeteor>();
        m.sky = sky;
        m.velocity = vel;
        m.radius = radius;
        m.fallTime = fall;
        m.Build();
    }

    void Build()
    {
        float r = radius;

        GameObject rg = new GameObject("Rock", typeof(MeshFilter), typeof(MeshRenderer));
        rg.transform.SetParent(transform, false);
        rg.transform.localScale = Vector3.one * r;
        rg.transform.localRotation = Random.rotation;
        rg.GetComponent<MeshFilter>().sharedMesh = SkyFX.RockMesh();
        rockMat = SkyFX.Rock(0.6f);
        MeshRenderer mr = rg.GetComponent<MeshRenderer>();
        mr.sharedMaterial = rockMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rock = rg.transform;
        spin = new Vector3(Random.Range(-12f, 12f), Random.Range(-15f, 15f), Random.Range(-10f, 10f));

        haloMat = SkyFX.Fire(false);
        halo = SkyFX.Billboard(transform, haloMat, r * 5.5f, new Color(1f, 0.45f, 0.12f, 0.35f));

        ParticleSystem head = SkyFX.PS(transform, "HeadFire", SkyFX.Fire(true), 260);
        SkyFX.Life(head, 0.5f, 1.1f);
        SkyFX.Size(head, r * 2.1f, r * 3.2f, 1f, 0.35f);
        SkyFX.Speed(head, 0f, 3f);
        SetShape(head, r * 0.75f);
        SkyFX.Colors(head, new[] { new Color(1f, 0.95f, 0.8f), new Color(1f, 0.62f, 0.2f), new Color(0.85f, 0.2f, 0.05f), new Color(0.3f, 0.05f, 0.02f) }, new[] { 0f, 0.25f, 0.6f, 1f },
            new[] { 0.85f, 0.75f, 0.45f, 0f }, new[] { 0f, 0.3f, 0.65f, 1f });
        Rate(head, 70f, 0f);

        ParticleSystem tail = SkyFX.PS(transform, "FireTail", SkyFX.Fire(true), 400);
        SkyFX.Life(tail, 1.6f, 2.8f);
        SkyFX.Size(tail, r * 1.5f, r * 2.4f, 1f, 0.15f);
        SkyFX.Speed(tail, 0f, 2f);
        SetShape(tail, r * 0.6f);
        SkyFX.Colors(tail, new[] { new Color(1f, 0.7f, 0.3f), new Color(0.95f, 0.3f, 0.06f), new Color(0.4f, 0.06f, 0.02f) }, new[] { 0f, 0.4f, 1f },
            new[] { 0.6f, 0.35f, 0f }, new[] { 0f, 0.5f, 1f });
        Rate(tail, 0f, 0.3f);

        ParticleSystem smoke = SkyFX.PS(transform, "SmokeTrail", SkyFX.Smoke(), 500);
        SkyFX.Life(smoke, 15f, 24f);
        SkyFX.Size(smoke, r * 1.7f, r * 2.6f, 0.55f, 3.4f);
        SkyFX.Speed(smoke, 0f, 2f);
        SetShape(smoke, r * 0.5f);
        SkyFX.Colors(smoke, new[] { new Color(0.24f, 0.19f, 0.16f), new Color(0.42f, 0.4f, 0.39f), new Color(0.6f, 0.6f, 0.62f) }, new[] { 0f, 0.25f, 1f },
            new[] { 0f, 0.7f, 0.45f, 0f }, new[] { 0f, 0.04f, 0.45f, 1f });
        SkyFX.Turb(smoke, r * 0.05f, 0.08f);
        var sm = smoke.main;
        sm.gravityModifier = -0.004f;
        Rate(smoke, 0f, 0.11f);

        ParticleSystem embers = SkyFX.PS(transform, "Embers", SkyFX.Fire(false), 300);
        SkyFX.Life(embers, 1.5f, 3.2f);
        SkyFX.Size(embers, r * 0.06f, r * 0.15f, 1f, 0.2f);
        SkyFX.Speed(embers, r * 0.2f, r * 0.7f);
        SetShape(embers, r * 0.9f);
        SkyFX.Colors(embers, new[] { new Color(1f, 0.9f, 0.6f), new Color(1f, 0.45f, 0.1f) }, new[] { 0f, 1f }, new[] { 1f, 0f }, new[] { 0.5f, 1f });
        var emain = embers.main;
        emain.gravityModifier = 0.25f;
        Rate(embers, 45f, 0f);

        GameObject lg = new GameObject("Glow");
        lg.transform.SetParent(transform, false);
        glow = lg.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.5f, 0.2f);
        glow.range = r * 14f;
        glow.intensity = 2.5f;

        AudioClip roarClip = SoundBank.Load("meteor_roar");
        float roarPitch = 1f;
        if (roarClip == null && sky != null)
        {
            roarClip = sky.Rumble;
            roarPitch = 0.42f;
        }
        if (roarClip != null)
        {
            roar = SkyFX.Sound(gameObject, roarClip, 180f, 1700f, 0f, roarPitch, true);
            roar.Play();
        }
    }

    void SetShape(ParticleSystem ps, float radius)
    {
        var s = ps.shape;
        s.shapeType = ParticleSystemShapeType.Sphere;
        s.radius = radius;
    }

    void Rate(ParticleSystem ps, float time, float distance)
    {
        var e = ps.emission;
        e.rateOverTime = time;
        e.rateOverDistance = distance;
        var main = ps.main;
        main.loop = true;
        main.duration = 5f;
        ps.Play();
        emitters.Add(ps);
    }

    void Update()
    {
        if (done) return;
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / fallTime);
        float heat = Mathf.Lerp(0.7f, 1.8f, k);
        rockMat.SetFloat("_Heat", heat);
        rockMat.SetVector("_Dir", velocity.normalized);
        rock.Rotate(spin * Time.deltaTime, Space.Self);
        haloMat.color = new Color(1f, 0.45f, 0.12f, 0.25f + 0.2f * k + Mathf.PerlinNoise(t * 3f, 0f) * 0.08f);
        halo.localScale = Vector3.one * radius * Mathf.Lerp(4.5f, 7f, k);
        glow.intensity = Mathf.Lerp(1.5f, 4f, k);
        if (roar != null) roar.volume = Mathf.Lerp(0.15f, 0.7f, k);

        Vector3 pos = transform.position;
        Vector3 step = velocity * Time.deltaTime;
        Vector3 hp;
        if (SkyFX.SolidHit(pos, velocity.normalized, step.magnitude + radius * 0.5f, out hp))
        {
            Impact(hp);
            return;
        }
        transform.position = pos + step;
        if (t > fallTime + 15f) Impact(transform.position);
    }

    void Impact(Vector3 p)
    {
        done = true;
        SkyMeteorImpact.Create(p, radius, velocity, sky);
        rock.gameObject.SetActive(false);
        halo.gameObject.SetActive(false);
        glow.enabled = false;
        foreach (ParticleSystem ps in emitters)
        {
            var e = ps.emission;
            e.enabled = false;
        }
        if (roar != null) roar.Stop();
        Destroy(gameObject, 26f);
    }
}

public class SkyMeteorImpact : MonoBehaviour
{
    float r;
    float t;
    Light flashLight;
    Transform flash;
    Material flashMat;
    Transform pool;
    Material poolMat;
    LineRenderer ring, ring2;
    AudioSource tail;

    public static void Create(Vector3 p, float radius, Vector3 velocity, SkyLife sky)
    {
        GameObject g = new GameObject("Meteor_Impact");
        g.transform.position = p;
        SkyMeteorImpact im = g.AddComponent<SkyMeteorImpact>();
        im.r = radius;
        im.Build(velocity, sky);
        Destroy(g, 34f);
    }

    void Build(Vector3 velocity, SkyLife sky)
    {
        Transform t0 = transform;

        flashMat = SkyFX.Fire(false);
        flash = SkyFX.Billboard(t0, flashMat, r, new Color(1f, 0.9f, 0.7f, 1f));
        flash.localPosition = Vector3.up * r;

        GameObject lg = new GameObject("Flash");
        lg.transform.SetParent(t0, false);
        lg.transform.localPosition = Vector3.up * r * 2f;
        flashLight = lg.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = new Color(1f, 0.62f, 0.3f);
        flashLight.range = r * 30f;
        flashLight.intensity = 8f;

        ParticleSystem fire = SkyFX.PS(t0, "Fireball", SkyFX.Fire(true), 80);
        SkyFX.Life(fire, 2.4f, 4.5f);
        SkyFX.Size(fire, r * 3f, r * 6f, 0.5f, 1.8f);
        SkyFX.Speed(fire, r * 0.4f, r * 1.3f);
        Hemi(fire, r);
        SkyFX.Colors(fire, new[] { new Color(1f, 0.97f, 0.85f), new Color(1f, 0.75f, 0.3f), new Color(1f, 0.38f, 0.08f), new Color(0.45f, 0.08f, 0.03f) }, new[] { 0f, 0.15f, 0.45f, 1f },
            new[] { 1f, 0.85f, 0.4f, 0f }, new[] { 0f, 0.3f, 0.7f, 1f });
        SkyFX.Damp(fire, r * 0.2f, 0.06f);
        var fm = fire.main;
        fm.gravityModifier = -0.03f;
        SkyFX.Burst(fire, 45);

        ParticleSystem column = SkyFX.PS(t0, "FireColumn", SkyFX.Fire(true), 40);
        SkyFX.Life(column, 3f, 5f);
        SkyFX.Size(column, r * 2.5f, r * 4f, 0.6f, 1.5f);
        SkyFX.Speed(column, r * 0.9f, r * 1.8f);
        Cone(column, 14f, r * 0.4f);
        SkyFX.Colors(column, new[] { new Color(1f, 0.85f, 0.5f), new Color(1f, 0.4f, 0.1f), new Color(0.35f, 0.06f, 0.02f) }, new[] { 0f, 0.4f, 1f },
            new[] { 0.9f, 0.5f, 0f }, new[] { 0f, 0.5f, 1f });
        SkyFX.Damp(column, r * 0.3f, 0.04f);
        SkyFX.Burst(column, 24);

        ParticleSystem mush = SkyFX.PS(t0, "Mushroom", SkyFX.Smoke(), 80);
        SkyFX.Life(mush, 20f, 30f);
        SkyFX.Size(mush, r * 4f, r * 7f, 0.45f, 2.6f);
        SkyFX.Speed(mush, r * 0.3f, r * 1.1f);
        Cone(mush, 24f, r * 0.8f);
        SkyFX.Colors(mush, new[] { new Color(0.16f, 0.12f, 0.1f), new Color(0.36f, 0.33f, 0.31f), new Color(0.58f, 0.57f, 0.58f) }, new[] { 0f, 0.3f, 1f },
            new[] { 0f, 0.85f, 0.6f, 0f }, new[] { 0f, 0.05f, 0.5f, 1f });
        SkyFX.Damp(mush, r * 0.08f, 0.03f);
        SkyFX.Turb(mush, r * 0.06f, 0.05f);
        var mm = mush.main;
        mm.gravityModifier = -0.012f;
        StartCoroutineBurst(mush, 45, 0.15f);

        ParticleSystem dust = SkyFX.PS(t0, "DustSkirt", SkyFX.Smoke(), 90);
        SkyFX.Life(dust, 8f, 14f);
        SkyFX.Size(dust, r * 2.4f, r * 4f, 0.5f, 2.2f);
        SkyFX.Speed(dust, r * 1.3f, r * 2.4f);
        var ds = dust.shape;
        ds.shapeType = ParticleSystemShapeType.Circle;
        ds.radius = r * 0.6f;
        ds.rotation = new Vector3(90f, 0f, 0f);
        SkyFX.Colors(dust, new[] { new Color(0.4f, 0.33f, 0.27f), new Color(0.56f, 0.53f, 0.5f) }, new[] { 0f, 1f },
            new[] { 0f, 0.7f, 0f }, new[] { 0f, 0.06f, 1f });
        SkyFX.Damp(dust, r * 0.05f, 0.07f);
        SkyFX.Burst(dust, 60);

        ParticleSystem sparks = SkyFX.PS(t0, "Sparks", SkyFX.Fire(false), 160);
        SkyFX.Life(sparks, 2f, 4f);
        SkyFX.Size(sparks, r * 0.1f, r * 0.25f, 1f, 0.2f);
        SkyFX.Speed(sparks, r * 1.5f, r * 3.2f);
        Hemi(sparks, r * 0.5f);
        SkyFX.Colors(sparks, new[] { new Color(1f, 0.9f, 0.6f), new Color(1f, 0.4f, 0.08f) }, new[] { 0f, 1f }, new[] { 1f, 0f }, new[] { 0.6f, 1f });
        var spm = sparks.main;
        spm.gravityModifier = 1.2f;
        SkyFX.Burst(sparks, 120);

        Material ringMat = SkyFX.Fire(false);
        ring = MakeRing(ringMat);
        ring2 = MakeRing(new Material(ringMat));

        poolMat = SkyFX.Fire(false);
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(t0, false);
        q.transform.localPosition = Vector3.up * 0.6f;
        q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        q.transform.localScale = Vector3.one * r * 7f;
        q.GetComponent<Renderer>().sharedMaterial = poolMat;
        pool = q.transform;

        int debris = Random.Range(10, 16);
        for (int i = 0; i < debris; i++) SkyDebris.Spawn(transform.position + Vector3.up * r * 0.5f, r, velocity);

        Camera cam = Camera.main;
        float dist = cam != null ? Vector3.Distance(cam.transform.position, transform.position) : 600f;
        AudioClip boom = SoundBank.Load("bomb_boom");
        if (boom != null)
        {
            AudioSource a = SkyFX.Sound(gameObject, boom, 250f, 2600f, 1f, Random.Range(0.34f, 0.42f), false);
            a.PlayDelayed(dist / 343f);
        }
        if (sky != null && sky.Rumble != null)
        {
            tail = SkyFX.Sound(gameObject, sky.Rumble, 250f, 2600f, 0f, 0.3f, true);
            tail.PlayDelayed(dist / 343f);
            tailStart = dist / 343f;
        }
    }

    float tailStart;

    void StartCoroutineBurst(ParticleSystem ps, int count, float delay)
    {
        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(delay, (short)count) });
        ps.Play();
    }

    void Hemi(ParticleSystem ps, float radius)
    {
        var s = ps.shape;
        s.shapeType = ParticleSystemShapeType.Hemisphere;
        s.radius = radius;
        s.rotation = new Vector3(-90f, 0f, 0f);
    }

    void Cone(ParticleSystem ps, float angle, float radius)
    {
        var s = ps.shape;
        s.shapeType = ParticleSystemShapeType.Cone;
        s.angle = angle;
        s.radius = radius;
        s.rotation = new Vector3(-90f, 0f, 0f);
    }

    LineRenderer MakeRing(Material m)
    {
        GameObject g = new GameObject("Shockwave");
        g.transform.SetParent(transform, false);
        LineRenderer l = g.AddComponent<LineRenderer>();
        l.sharedMaterial = m;
        l.loop = true;
        l.positionCount = 72;
        l.useWorldSpace = true;
        l.alignment = LineAlignment.View;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false;
        return l;
    }

    void SetRing(LineRenderer l, float k, float maxR, float width, Color c, float lift)
    {
        if (l == null || !l.enabled) return;
        float e = 1f - (1f - k) * (1f - k) * (1f - k);
        float rad = Mathf.Lerp(r * 0.5f, maxR, e);
        Vector3 c0 = transform.position + Vector3.up * lift;
        for (int i = 0; i < l.positionCount; i++)
        {
            float a = i / (float)l.positionCount * Mathf.PI * 2f;
            l.SetPosition(i, c0 + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad);
        }
        l.widthMultiplier = Mathf.Lerp(width, width * 0.2f, k);
        c.a *= 1f - k;
        l.startColor = l.endColor = c;
        if (k >= 1f) l.enabled = false;
    }

    void Update()
    {
        t += Time.deltaTime;

        if (flashLight != null)
        {
            flashLight.intensity = Mathf.Lerp(8f, 0f, t / 2.5f) + Mathf.PerlinNoise(t * 8f, 0f) * Mathf.Clamp01(1f - t / 6f) * 1.5f;
            if (t > 7f) Destroy(flashLight.gameObject);
        }

        if (flash != null)
        {
            float k = Mathf.Clamp01(t / 1.6f);
            flash.localScale = Vector3.one * r * Mathf.Lerp(2f, 16f, 1f - (1f - k) * (1f - k));
            flashMat.color = new Color(1f, Mathf.Lerp(0.9f, 0.5f, k), Mathf.Lerp(0.7f, 0.2f, k), 1f - k);
            if (k >= 1f) Destroy(flash.gameObject);
        }

        SetRing(ring, Mathf.Clamp01(t / 3.5f), r * 24f, r * 0.9f, new Color(1f, 0.75f, 0.45f, 0.9f), r * 0.2f);
        SetRing(ring2, Mathf.Clamp01((t - 0.3f) / 5f), r * 16f, r * 1.6f, new Color(0.9f, 0.8f, 0.7f, 0.35f), r * 0.1f);

        if (pool != null)
        {
            float k = Mathf.Clamp01(t / 28f);
            float flick = 0.85f + Mathf.PerlinNoise(t * 2f, 3f) * 0.3f;
            poolMat.color = new Color(1f, 0.42f, 0.1f, (1f - k) * 0.85f * flick);
            pool.localScale = Vector3.one * r * Mathf.Lerp(7f, 4.5f, k);
        }

        if (tail != null && t > tailStart)
        {
            float k = t - tailStart;
            tail.volume = k < 0.5f ? k * 1.6f : Mathf.Max(0f, 0.8f - (k - 0.5f) * 0.1f);
            if (tail.volume <= 0f) tail.Stop();
        }
    }
}

public class SkyDebris : MonoBehaviour
{
    Vector3 vel;
    float t;
    float life;
    Vector3 spin;
    float size;

    public static void Spawn(Vector3 p, float r, Vector3 incoming)
    {
        GameObject g = new GameObject("Debris", typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.position = p;
        g.transform.rotation = Random.rotation;
        float s = r * Random.Range(0.06f, 0.15f);
        g.transform.localScale = Vector3.one * s;
        g.GetComponent<MeshFilter>().sharedMesh = SkyFX.RockMesh();
        Material m = SkyFX.Rock(1.6f);
        m.SetVector("_Dir", Random.onUnitSphere);
        MeshRenderer mr = g.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        TrailRenderer tr = g.AddComponent<TrailRenderer>();
        tr.sharedMaterial = SkyFX.Fire(false);
        tr.time = 1.4f;
        tr.minVertexDistance = s;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        tr.widthMultiplier = s * 3f;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.06f), 0.4f), new GradientColorKey(new Color(0.3f, 0.05f, 0.02f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = gr;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        ParticleSystem smoke = SkyFX.PS(g.transform, "Smoke", SkyFX.Smoke(), 120);
        SkyFX.Life(smoke, 3f, 6f);
        SkyFX.Size(smoke, s * 4f, s * 7f, 0.5f, 2.5f);
        SkyFX.Speed(smoke, 0f, 1f);
        SkyFX.Colors(smoke, new[] { new Color(0.2f, 0.17f, 0.15f), new Color(0.5f, 0.5f, 0.5f) }, new[] { 0f, 1f }, new[] { 0.6f, 0f }, new[] { 0f, 1f });
        var e = smoke.emission;
        e.rateOverDistance = 0.4f / Mathf.Max(0.5f, s * 0.3f);
        var main = smoke.main;
        main.loop = true;
        main.duration = 5f;
        smoke.Play();

        SkyDebris d = g.AddComponent<SkyDebris>();
        Vector3 up = Vector3.up;
        Vector3 flat = new Vector3(incoming.x, 0f, incoming.z).normalized;
        Vector3 dir = (Random.onUnitSphere * 0.7f + up * 1.1f + flat * 0.4f).normalized;
        if (dir.y < 0.25f) dir.y = 0.25f;
        d.vel = dir.normalized * Random.Range(r * 1.1f, r * 2.6f);
        d.life = Random.Range(5f, 9f);
        d.spin = Random.insideUnitSphere * 400f;
        d.size = s;
    }

    void Update()
    {
        t += Time.deltaTime;
        vel += Physics.gravity * 1.4f * Time.deltaTime;
        Vector3 step = vel * Time.deltaTime;
        Vector3 hp;
        if (t > 0.4f && SkyFX.SolidHit(transform.position, step.normalized, step.magnitude + size, out hp))
        {
            Finish();
            return;
        }
        transform.position += step;
        transform.Rotate(spin * Time.deltaTime, Space.Self);
        if (t > life) Finish();
    }

    void Finish()
    {
        enabled = false;
        GetComponent<MeshRenderer>().enabled = false;
        ParticleSystem ps = GetComponentInChildren<ParticleSystem>();
        if (ps != null)
        {
            var e = ps.emission;
            e.enabled = false;
        }
        Destroy(gameObject, 7f);
    }
}
