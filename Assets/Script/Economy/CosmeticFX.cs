using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class CosmeticFX
{
    public const string TrailObjectName = "CosmeticTrail";

    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static readonly Dictionary<string, Texture2D> texs = new Dictionary<string, Texture2D>();

    public static Color Hue(float h, float s = 0.85f, float v = 1f)
    {
        return Color.HSVToRGB(Mathf.Repeat(h, 1f), s, v);
    }

    static Shader ParticleShader()
    {
        Shader s = Resources.Load<Shader>("AmbienceParticle");
        if (s == null) s = Shader.Find("OnlyClimb/World/Particle");
        if (s == null) s = Resources.Load<Shader>("FireworkParticle");
        if (s == null) s = Shader.Find("OnlyClimb/FX/Firework");
        if (s == null) s = Shader.Find("Sprites/Default");
        return s;
    }

    public static Material Mat(string tex, bool additive, float intensity = 1f)
    {
        string key = tex + (additive ? "+" : "-") + intensity;
        Material m;
        if (mats.TryGetValue(key, out m) && m != null) return m;
        m = new Material(ParticleShader());
        m.mainTexture = Tex(tex);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", 5f);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", additive ? 1f : 10f);
        if (m.HasProperty("_Additive")) m.SetFloat("_Additive", additive ? 1f : 0f);
        if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", intensity);
        mats[key] = m;
        return m;
    }

    public static Texture2D Tex(string name)
    {
        Texture2D t;
        if (texs.TryGetValue(name, out t) && t != null) return t;
        switch (name)
        {
            case "band": t = Build(64, 64, (u, v) => { float a = 1f - Mathf.Abs(v * 2f - 1f); return Mathf.Pow(a, 1.6f) + Mathf.Pow(a, 8f) * 0.6f; }); break;
            case "star": t = Build(64, 64, (u, v) => { float x = Mathf.Abs(u * 2f - 1f), y = Mathf.Abs(v * 2f - 1f); float r = Mathf.Sqrt(x * x + y * y); float rays = Mathf.Max(Mathf.Clamp01(1f - x * 7f) * (1f - y), Mathf.Clamp01(1f - y * 7f) * (1f - x)); return Mathf.Clamp01(rays * rays + Mathf.Pow(Mathf.Clamp01(1f - r * 2.2f), 2f)); }); break;
            case "petal": t = Build(64, 64, (u, v) => { float x = (u * 2f - 1f) * 1.7f, y = v * 2f - 1f; float d = x * x + y * y * (1f + 0.6f * y); return Mathf.Clamp01((1f - d) * 3f); }); break;
            case "square": t = Build(16, 16, (u, v) => (u > 0.08f && u < 0.92f && v > 0.08f && v < 0.92f) ? 1f : 0f); break;
            case "smoke": t = Build(64, 64, (u, v) => { float x = u * 2f - 1f, y = v * 2f - 1f; float r = Mathf.Sqrt(x * x + y * y); float n = Mathf.PerlinNoise(u * 4f + 3.1f, v * 4f + 7.7f) * 0.6f + Mathf.PerlinNoise(u * 9f, v * 9f) * 0.4f; float b = Mathf.Clamp01(1f - r); return Mathf.Clamp01(b * b * (0.5f + n)); }); break;
            case "flake": t = Build(64, 64, (u, v) => { float x = u * 2f - 1f, y = v * 2f - 1f; float r = Mathf.Sqrt(x * x + y * y); float a = Mathf.Atan2(y, x); float arms = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 3f)), 40f) * Mathf.Clamp01(1f - r); return Mathf.Clamp01(arms * 1.5f + Mathf.Pow(Mathf.Clamp01(1f - r * 3f), 2f)); }); break;
            default: t = Build(32, 32, (u, v) => { float x = u * 2f - 1f, y = v * 2f - 1f; float r = Mathf.Sqrt(x * x + y * y); return Mathf.Pow(Mathf.Clamp01(1f - r), 2f); }); break;
        }
        texs[name] = t;
        return t;
    }

    static Texture2D Build(int w, int h, System.Func<float, float, float> f)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float a = Mathf.Clamp01(f((x + 0.5f) / w, (y + 0.5f) / h));
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    public static ParticleSystem Ps(Transform parent, string name, Material mat, int max, bool world = true)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule m = ps.main;
        m.playOnAwake = false;
        m.loop = true;
        m.maxParticles = max;
        m.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        m.scalingMode = ParticleSystemScalingMode.Hierarchy;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.1f;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    public static void Fade(ParticleSystem ps, Color a, Color b, float peak = 1f)
    {
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, 0.08f), new GradientAlphaKey(peak * 0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    public static void Size(ParticleSystem ps, float from, float to)
    {
        ParticleSystem.SizeOverLifetimeModule s = ps.sizeOverLifetime;
        s.enabled = true;
        s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to));
    }

    public static TrailRenderer Ribbon(Transform parent, string name, Vector3 local, float time, float width, Gradient g, bool additive, float intensity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        TrailRenderer tr = go.AddComponent<TrailRenderer>();
        tr.time = time;
        tr.minVertexDistance = 0.05f;
        tr.widthMultiplier = width;
        tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.15f, 0.9f), new Keyframe(1f, 0f));
        tr.colorGradient = g;
        tr.sharedMaterial = Mat("band", additive, intensity);
        tr.textureMode = LineTextureMode.Stretch;
        tr.alignment = LineAlignment.View;
        tr.numCapVertices = 4;
        tr.numCornerVertices = 2;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        return tr;
    }

    public static Gradient Grad(Color a, Color b, float startAlpha = 1f)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) },
            new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(startAlpha * 0.6f, 0.4f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    public static void ApplyTrail(GameObject player, ShopItem item)
    {
        Transform old = player.transform.Find(TrailObjectName);
        if (old != null) Object.Destroy(old.gameObject);
        if (item == null || item.id == ShopCatalog.DefaultTrailId) return;

        GameObject root = new GameObject(TrailObjectName);
        root.transform.SetParent(player.transform, false);
        CosmeticTrailFX fx = root.AddComponent<CosmeticTrailFX>();
        fx.Build(item.id, item.color);
    }

    public static void ApplySkin(GameObject player, ShopItem item)
    {
        CosmeticSkinFX fx = player.GetComponent<CosmeticSkinFX>();
        if (fx == null) fx = player.AddComponent<CosmeticSkinFX>();
        fx.Apply(item);
    }

    public static float DeathDuration(ShopItem item)
    {
        if (item == null || item.id == ShopCatalog.DefaultDeathVfxId) return 0f;
        return 1.8f;
    }

    public static GameObject PlayDeath(Vector3 pos, ShopItem item)
    {
        if (item == null || item.id == ShopCatalog.DefaultDeathVfxId) return null;
        GameObject g = new GameObject("DeathVFX_" + item.id);
        g.transform.position = pos;
        g.AddComponent<DeathFXRunner>().Run(item.id, item.color);
        return g;
    }
}

public class CosmeticTrailFX : MonoBehaviour
{
    string id;
    Color color;
    readonly List<TrailRenderer> ribbons = new List<TrailRenderer>();
    readonly List<Vector3> ribbonBase = new List<Vector3>();
    ParticleSystem idlePs;
    LineRenderer bolt;
    readonly List<Vector3> history = new List<Vector3>();
    readonly List<float> historyTime = new List<float>();
    Vector3 lastPos;
    float speed;
    float jitterTimer;
    float hue;

    public void Build(string itemId, Color c)
    {
        id = itemId;
        color = c;
        Transform t = transform;
        Vector3 feet = new Vector3(0f, 0.12f, 0f);
        Vector3 waist = new Vector3(0f, 0.85f, -0.1f);

        switch (id)
        {
            case "trail_fire":
            {
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.9f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.08f), 0.35f), new GradientColorKey(new Color(0.7f, 0.05f, 0.02f), 1f) },
                    new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
                AddRibbon(CosmeticFX.Ribbon(t, "Flame Ribbon", feet, 0.45f, 0.42f, g, true, 2.2f));

                ParticleSystem f = CosmeticFX.Ps(t, "Flames", CosmeticFX.Mat("dot", true, 2.4f), 200);
                f.transform.localPosition = feet;
                ParticleSystem.MainModule m = f.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
                m.gravityModifier = -0.35f;
                ParticleSystem.EmissionModule em = f.emission;
                em.rateOverDistance = 14f;
                CosmeticFX.Fade(f, new Color(1f, 0.85f, 0.4f), new Color(0.8f, 0.1f, 0.02f));
                CosmeticFX.Size(f, 1f, 0.1f);
                f.Play();

                Sparks(t, feet, new Color(1f, 0.7f, 0.2f), 6f);
                break;
            }
            case "trail_smoke":
            {
                AddRibbon(CosmeticFX.Ribbon(t, "Shadow Ribbon", feet, 0.5f, 0.35f, CosmeticFX.Grad(new Color(0.45f, 0.15f, 0.6f), new Color(0.05f, 0f, 0.08f), 0.55f), false, 1f));
                ParticleSystem s = CosmeticFX.Ps(t, "Smoke Puffs", CosmeticFX.Mat("smoke", false), 160);
                s.transform.localPosition = feet + Vector3.up * 0.1f;
                ParticleSystem.MainModule m = s.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.gravityModifier = -0.05f;
                ParticleSystem.EmissionModule em = s.emission;
                em.rateOverDistance = 9f;
                ParticleSystem.RotationOverLifetimeModule rot = s.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
                CosmeticFX.Fade(s, new Color(0.4f, 0.15f, 0.55f), new Color(0.05f, 0.02f, 0.06f), 0.8f);
                CosmeticFX.Size(s, 0.6f, 1.8f);
                s.Play();
                break;
            }
            case "trail_glitch":
            {
                AddRibbon(CosmeticFX.Ribbon(t, "Glitch Cyan", feet + new Vector3(0.07f, 0f, 0f), 0.3f, 0.3f, CosmeticFX.Grad(new Color(0f, 1f, 0.9f), new Color(0f, 0.4f, 1f)), true, 2f));
                AddRibbon(CosmeticFX.Ribbon(t, "Glitch Magenta", feet + new Vector3(-0.07f, 0.05f, 0f), 0.3f, 0.3f, CosmeticFX.Grad(new Color(1f, 0.1f, 0.8f), new Color(0.5f, 0f, 1f)), true, 2f));
                ParticleSystem p = CosmeticFX.Ps(t, "Pixels", CosmeticFX.Mat("square", true, 2f), 150);
                p.transform.localPosition = feet + Vector3.up * 0.3f;
                ParticleSystem.MainModule m = p.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
                m.startSpeed = 0f;
                m.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0f, 1f, 0.9f), new Color(1f, 0.1f, 0.8f));
                ParticleSystem.ShapeModule sh = p.shape;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = new Vector3(0.6f, 0.6f, 0.3f);
                ParticleSystem.EmissionModule em = p.emission;
                em.rateOverDistance = 10f;
                CosmeticFX.Fade(p, Color.white, Color.white);
                p.Play();
                break;
            }
            case "trail_rainbow":
            {
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(CosmeticFX.Hue(0f), 0f), new GradientColorKey(CosmeticFX.Hue(0.17f), 0.2f), new GradientColorKey(CosmeticFX.Hue(0.33f), 0.4f), new GradientColorKey(CosmeticFX.Hue(0.55f), 0.6f), new GradientColorKey(CosmeticFX.Hue(0.7f), 0.8f), new GradientColorKey(CosmeticFX.Hue(0.85f), 1f) },
                    new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
                AddRibbon(CosmeticFX.Ribbon(t, "Rainbow", waist, 0.7f, 0.55f, g, true, 1.6f));
                ParticleSystem p = CosmeticFX.Ps(t, "Sparkles", CosmeticFX.Mat("star", true, 2.2f), 120);
                p.transform.localPosition = waist;
                ParticleSystem.MainModule m = p.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.6f), new Color(0.7f, 0.9f, 1f));
                ParticleSystem.EmissionModule em = p.emission;
                em.rateOverDistance = 5f;
                CosmeticFX.Fade(p, Color.white, Color.white);
                CosmeticFX.Size(p, 1f, 0f);
                p.Play();
                break;
            }
            case "trail_stardust":
            {
                AddRibbon(CosmeticFX.Ribbon(t, "Stardust", feet, 0.5f, 0.18f, CosmeticFX.Grad(new Color(0.85f, 0.95f, 1f), new Color(0.4f, 0.5f, 1f), 0.8f), true, 2f));
                ParticleSystem p = CosmeticFX.Ps(t, "Stars", CosmeticFX.Mat("star", true, 2.5f), 220);
                p.transform.localPosition = feet + Vector3.up * 0.2f;
                ParticleSystem.MainModule m = p.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f), new Color(0.6f, 0.75f, 1f));
                m.gravityModifier = 0.05f;
                ParticleSystem.ShapeModule sh = p.shape;
                sh.radius = 0.3f;
                ParticleSystem.EmissionModule em = p.emission;
                em.rateOverDistance = 12f;
                CosmeticFX.Fade(p, Color.white, new Color(0.6f, 0.7f, 1f));
                CosmeticFX.Size(p, 1f, 0f);
                p.Play();
                break;
            }
            case "trail_sakura":
            {
                ParticleSystem p = CosmeticFX.Ps(t, "Petals", CosmeticFX.Mat("petal", false), 200);
                p.transform.localPosition = waist;
                ParticleSystem.MainModule m = p.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.85f), new Color(1f, 0.9f, 0.95f));
                m.gravityModifier = 0.12f;
                ParticleSystem.ShapeModule sh = p.shape;
                sh.radius = 0.35f;
                ParticleSystem.EmissionModule em = p.emission;
                em.rateOverDistance = 7f;
                ParticleSystem.RotationOverLifetimeModule rot = p.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
                ParticleSystem.NoiseModule nz = p.noise;
                nz.enabled = true;
                nz.strength = 0.6f;
                nz.frequency = 0.8f;
                CosmeticFX.Fade(p, Color.white, Color.white);
                p.Play();
                idlePs = p;
                break;
            }
            case "trail_lightning":
            {
                GameObject b = new GameObject("Bolt");
                b.transform.SetParent(t, false);
                bolt = b.AddComponent<LineRenderer>();
                bolt.useWorldSpace = true;
                bolt.positionCount = 0;
                bolt.widthMultiplier = 0.09f;
                bolt.sharedMaterial = CosmeticFX.Mat("band", true, 3f);
                bolt.textureMode = LineTextureMode.Stretch;
                bolt.alignment = LineAlignment.View;
                bolt.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bolt.colorGradient = CosmeticFX.Grad(new Color(0.85f, 0.95f, 1f), new Color(0.3f, 0.5f, 1f));
                AddRibbon(CosmeticFX.Ribbon(t, "Electric Glow", waist, 0.25f, 0.3f, CosmeticFX.Grad(new Color(0.4f, 0.6f, 1f), new Color(0.2f, 0.2f, 1f), 0.35f), true, 1.5f));
                Sparks(t, waist, new Color(0.6f, 0.85f, 1f), 8f);
                break;
            }
            case "trail_frost":
            {
                AddRibbon(CosmeticFX.Ribbon(t, "Frost Ribbon", feet, 0.6f, 0.35f, CosmeticFX.Grad(new Color(0.85f, 0.97f, 1f), new Color(0.3f, 0.6f, 1f), 0.75f), true, 1.4f));
                ParticleSystem p = CosmeticFX.Ps(t, "Snowflakes", CosmeticFX.Mat("flake", true, 1.8f), 160);
                p.transform.localPosition = feet + Vector3.up * 0.25f;
                ParticleSystem.MainModule m = p.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
                m.gravityModifier = 0.08f;
                ParticleSystem.EmissionModule em = p.emission;
                em.rateOverDistance = 8f;
                ParticleSystem.RotationOverLifetimeModule rot = p.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
                CosmeticFX.Fade(p, new Color(0.9f, 0.97f, 1f), new Color(0.5f, 0.75f, 1f));
                p.Play();

                ParticleSystem mist = CosmeticFX.Ps(t, "Cold Mist", CosmeticFX.Mat("smoke", false), 80);
                mist.transform.localPosition = feet;
                ParticleSystem.MainModule mm = mist.main;
                mm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
                mm.startSpeed = 0.1f;
                mm.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                ParticleSystem.EmissionModule me = mist.emission;
                me.rateOverDistance = 4f;
                CosmeticFX.Fade(mist, new Color(0.85f, 0.95f, 1f), new Color(0.7f, 0.85f, 1f), 0.4f);
                CosmeticFX.Size(mist, 0.7f, 1.6f);
                mist.Play();
                break;
            }
            default:
                AddRibbon(CosmeticFX.Ribbon(t, "Ribbon", feet, 0.5f, 0.35f, CosmeticFX.Grad(color, color), true, 1.5f));
                break;
        }
        lastPos = transform.position;
    }

    void AddRibbon(TrailRenderer tr)
    {
        ribbons.Add(tr);
        ribbonBase.Add(tr.transform.localPosition);
    }

    void Sparks(Transform t, Vector3 at, Color c, float rate)
    {
        ParticleSystem s = CosmeticFX.Ps(t, "Sparks", CosmeticFX.Mat("dot", true, 3f), 120);
        s.transform.localPosition = at;
        ParticleSystem.MainModule m = s.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        m.startColor = c;
        m.gravityModifier = 0.6f;
        ParticleSystem.EmissionModule em = s.emission;
        em.rateOverDistance = rate;
        ParticleSystemRenderer r = s.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.06f;
        r.lengthScale = 1.5f;
        CosmeticFX.Fade(s, Color.white, c);
        s.Play();
    }

    void Update()
    {
        float dt = Mathf.Max(0.0001f, Time.deltaTime);
        Vector3 p = transform.position;
        speed = Mathf.Lerp(speed, (p - lastPos).magnitude / dt, 1f - Mathf.Exp(-dt * 10f));
        lastPos = p;
        bool moving = speed > 0.6f;
        foreach (TrailRenderer tr in ribbons) if (tr != null) tr.emitting = moving;

        if (id == "trail_glitch")
        {
            jitterTimer -= dt;
            if (jitterTimer <= 0f)
            {
                jitterTimer = Random.Range(0.03f, 0.09f);
                for (int i = 0; i < ribbons.Count; i++)
                {
                    bool glitch = Random.value < 0.35f;
                    ribbons[i].transform.localPosition = ribbonBase[i] + (glitch ? new Vector3(Random.Range(-0.18f, 0.18f), Random.Range(-0.05f, 0.12f), 0f) : Vector3.zero);
                    ribbons[i].widthMultiplier = glitch ? Random.Range(0.15f, 0.45f) : 0.3f;
                }
            }
        }
        else if (id == "trail_rainbow" && ribbons.Count > 0)
        {
            hue += dt * 0.25f;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(CosmeticFX.Hue(hue), 0f), new GradientColorKey(CosmeticFX.Hue(hue + 0.2f), 0.25f), new GradientColorKey(CosmeticFX.Hue(hue + 0.4f), 0.5f), new GradientColorKey(CosmeticFX.Hue(hue + 0.6f), 0.75f), new GradientColorKey(CosmeticFX.Hue(hue + 0.8f), 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            ribbons[0].colorGradient = g;
        }
        else if (bolt != null)
        {
            UpdateBolt(moving);
        }

        if (idlePs != null)
        {
            ParticleSystem.EmissionModule em = idlePs.emission;
            em.rateOverTime = moving ? 0f : 1.5f;
        }
    }

    void UpdateBolt(bool moving)
    {
        float now = Time.time;
        Vector3 head = transform.position + Vector3.up * 0.85f;
        if (moving && (history.Count == 0 || (history[history.Count - 1] - head).sqrMagnitude > 0.04f))
        {
            history.Add(head);
            historyTime.Add(now);
        }
        while (historyTime.Count > 0 && now - historyTime[0] > 0.28f)
        {
            history.RemoveAt(0);
            historyTime.RemoveAt(0);
        }

        int n = history.Count;
        if (n < 2 || Random.value < 0.12f)
        {
            bolt.positionCount = 0;
            return;
        }
        int pts = n * 2;
        bolt.positionCount = pts;
        for (int i = 0; i < pts; i++)
        {
            float f = i / (float)(pts - 1) * (n - 1);
            int a = Mathf.FloorToInt(f);
            int b = Mathf.Min(n - 1, a + 1);
            Vector3 q = Vector3.Lerp(history[a], history[b], f - a);
            float amp = 0.18f * (1f - (float)i / pts);
            bolt.SetPosition(pts - 1 - i, q + Random.insideUnitSphere * amp);
        }
        bolt.widthMultiplier = Random.Range(0.05f, 0.12f);
    }
}

public class CosmeticSkinFX : MonoBehaviour
{
    struct Orig
    {
        public Material mat;
        public Color color;
        public bool hasColor;
        public float gloss;
        public float metal;
        public Color emission;
        public bool emissive;
    }

    readonly List<Orig> originals = new List<Orig>();
    readonly List<Material> live = new List<Material>();
    bool captured;
    string id;
    ParticleSystem aura;
    float t;

    void Capture()
    {
        if (captured) return;
        captured = true;
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is TrailRenderer || r is ParticleSystemRenderer || r is LineRenderer) continue;
            if (r.transform.IsChildOf(transform) && r.transform.name == CosmeticFX.TrailObjectName) continue;
            foreach (Material m in r.materials)
            {
                if (m == null) continue;
                Orig o = new Orig();
                o.mat = m;
                o.hasColor = m.HasProperty("_Color");
                o.color = o.hasColor ? m.color : Color.white;
                o.gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.5f;
                o.metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
                o.emission = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
                o.emissive = m.IsKeywordEnabled("_EMISSION");
                originals.Add(o);
                live.Add(m);
            }
        }
    }

    void Restore()
    {
        foreach (Orig o in originals)
        {
            if (o.mat == null) continue;
            if (o.hasColor) o.mat.color = o.color;
            if (o.mat.HasProperty("_BaseColor")) o.mat.SetColor("_BaseColor", o.color);
            if (o.mat.HasProperty("_Glossiness")) o.mat.SetFloat("_Glossiness", o.gloss);
            if (o.mat.HasProperty("_Metallic")) o.mat.SetFloat("_Metallic", o.metal);
            if (o.mat.HasProperty("_EmissionColor")) o.mat.SetColor("_EmissionColor", o.emission);
            if (o.emissive) o.mat.EnableKeyword("_EMISSION"); else o.mat.DisableKeyword("_EMISSION");
        }
        if (aura != null) Destroy(aura.gameObject);
        aura = null;
    }

    public void Apply(ShopItem item)
    {
        Capture();
        Restore();
        id = item != null ? item.id : ShopCatalog.DefaultSkinId;
        if (item == null || id == ShopCatalog.DefaultSkinId) return;

        switch (id)
        {
            case "skin_ninja": Paint(new Color(0.13f, 0.13f, 0.16f), 0.35f, 0f); Aura("smoke", false, new Color(0.15f, 0.1f, 0.2f), new Color(0.02f, 0.02f, 0.03f), 6f, 0.5f, 0.35f); break;
            case "skin_robot": Paint(new Color(0.62f, 0.7f, 0.8f), 0.8f, 0.85f); Aura("square", true, new Color(0.3f, 0.9f, 1f), new Color(0.2f, 0.5f, 1f), 3f, 0.06f, 0.6f); break;
            case "skin_anime": Paint(new Color(1f, 0.62f, 0.8f), 0.6f, 0f); Aura("star", true, new Color(1f, 0.8f, 0.95f), new Color(1f, 0.5f, 0.8f), 3f, 0.14f, 0.8f); break;
            case "skin_gold": Paint(new Color(1f, 0.78f, 0.25f), 0.88f, 1f); Aura("star", true, new Color(1f, 0.95f, 0.6f), new Color(1f, 0.7f, 0.2f), 5f, 0.16f, 0.8f); break;
            case "skin_lava": Paint(new Color(0.2f, 0.1f, 0.08f), 0.2f, 0f); Emit(new Color(1f, 0.35f, 0.05f) * 1.2f); Aura("dot", true, new Color(1f, 0.8f, 0.3f), new Color(1f, 0.2f, 0.02f), 12f, 0.08f, 1f); break;
            case "skin_frost": Paint(new Color(0.78f, 0.92f, 1f), 0.95f, 0.1f); Emit(new Color(0.2f, 0.45f, 0.7f) * 0.4f); Aura("flake", true, new Color(0.9f, 0.97f, 1f), new Color(0.5f, 0.75f, 1f), 5f, 0.14f, 0.8f); break;
            case "skin_neon": Paint(new Color(0.08f, 0.08f, 0.1f), 0.7f, 0.3f); break;
            case "skin_shadow": Paint(new Color(0.05f, 0.03f, 0.08f), 0.3f, 0f); Emit(new Color(0.35f, 0.05f, 0.6f) * 0.5f); Aura("smoke", false, new Color(0.45f, 0.1f, 0.7f), new Color(0.05f, 0f, 0.1f), 14f, 0.45f, 0.6f); break;
            case "skin_rainbow": Paint(Color.white, 0.6f, 0.1f); Aura("star", true, Color.white, Color.white, 4f, 0.12f, 0.8f); break;
            default: Paint(item.color, 0.5f, 0f); break;
        }
    }

    void Paint(Color c, float gloss, float metal)
    {
        foreach (Material m in live)
        {
            if (m == null) continue;
            if (m.HasProperty("_Color")) m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        }
    }

    void Emit(Color e)
    {
        foreach (Material m in live)
        {
            if (m == null || !m.HasProperty("_EmissionColor")) continue;
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", e);
        }
    }

    void Aura(string tex, bool additive, Color a, Color b, float rate, float size, float alpha)
    {
        aura = CosmeticFX.Ps(transform, "Skin Aura", CosmeticFX.Mat(tex, additive, additive ? 2f : 1f), 120);
        aura.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        ParticleSystem.MainModule m = aura.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
        m.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.gravityModifier = -0.08f;
        ParticleSystem.ShapeModule sh = aura.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(0.55f, 1.6f, 0.4f);
        ParticleSystem.EmissionModule em = aura.emission;
        em.rateOverTime = rate;
        CosmeticFX.Fade(aura, a, b, alpha);
        CosmeticFX.Size(aura, 0.8f, tex == "smoke" ? 1.8f : 0f);
        aura.Play();
    }

    void Update()
    {
        if (id == null) return;
        t += Time.deltaTime;
        if (id == "skin_neon")
        {
            Color c = CosmeticFX.Hue(t * 0.15f, 0.9f, 1f);
            Emit(c * (1.1f + Mathf.Sin(t * 4f) * 0.25f));
        }
        else if (id == "skin_rainbow")
        {
            Color c = CosmeticFX.Hue(t * 0.2f, 0.65f, 1f);
            foreach (Material m in live)
            {
                if (m == null) continue;
                if (m.HasProperty("_Color")) m.color = c;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            }
        }
        else if (id == "skin_lava")
        {
            Emit(new Color(1f, 0.35f, 0.05f) * (0.9f + 0.5f * Mathf.PerlinNoise(t * 1.6f, 0.4f)));
        }
    }
}

public class DeathFXRunner : MonoBehaviour
{
    public void Run(string id, Color color)
    {
        StartCoroutine(Play(id, color));
    }

    IEnumerator Play(string id, Color color)
    {
        Vector3 p = transform.position;
        switch (id)
        {
            case "death_voxel": Debris(p, 34, 0.14f, 6f, true, new[] { new Color(0.35f, 0.85f, 0.35f), new Color(0.6f, 1f, 0.4f), new Color(0.2f, 0.6f, 0.25f), new Color(0.95f, 0.95f, 0.4f) }); Burst(p + Vector3.up * 0.8f, "square", true, 40, new Color(0.6f, 1f, 0.5f), new Color(0.2f, 0.7f, 0.3f), 0.08f, 4f, 0.5f); break;
            case "death_stone": Debris(p, 20, 0.24f, 4f, false, new[] { new Color(0.5f, 0.5f, 0.52f), new Color(0.38f, 0.37f, 0.36f), new Color(0.62f, 0.6f, 0.58f) }); Dust(p, new Color(0.6f, 0.58f, 0.55f)); break;
            case "death_tomb": yield return StartCoroutine(Tomb(p, color)); break;
            case "death_firework": yield return StartCoroutine(Firework(p)); break;
            case "death_confetti": Confetti(p); break;
            case "death_blackhole": yield return StartCoroutine(BlackHole(p)); break;
            case "death_lightning": yield return StartCoroutine(Lightning(p)); break;
            case "death_soul": Soul(p); break;
        }
        Destroy(gameObject, 4f);
    }

    void Debris(Vector3 c, int count, float size, float force, bool cubes, Color[] palette)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.transform.SetParent(transform, true);
            piece.transform.position = c + Vector3.up * 0.9f + Random.insideUnitSphere * 0.35f;
            float s = size * Random.Range(0.6f, 1.4f);
            piece.transform.localScale = cubes ? Vector3.one * s : new Vector3(s * Random.Range(0.5f, 1.5f), s * Random.Range(0.3f, 0.9f), s * Random.Range(0.6f, 1.6f));
            piece.transform.rotation = Random.rotation;
            CosmeticUtil.Tint(piece.GetComponent<Renderer>(), palette[Random.Range(0, palette.Length)]);
            Rigidbody rb = piece.AddComponent<Rigidbody>();
            rb.mass = 0.2f;
            rb.AddForce((Random.insideUnitSphere + Vector3.up * 1.2f) * force * 0.2f, ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * force * 0.1f, ForceMode.Impulse);
            piece.AddComponent<ShrinkAway>().Begin(Random.Range(1.3f, 2f));
        }
    }

    ParticleSystem Burst(Vector3 at, string tex, bool add, int count, Color a, Color b, float size, float speed, float life)
    {
        ParticleSystem ps = CosmeticFX.Ps(transform, "Burst", CosmeticFX.Mat(tex, add, add ? 2.2f : 1f), count + 10);
        ps.transform.position = at;
        ParticleSystem.MainModule m = ps.main;
        m.loop = false;
        m.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life * 1.3f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        m.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size * 1.4f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.startColor = new ParticleSystem.MinMaxGradient(a, b);
        CosmeticFX.Fade(ps, Color.white, Color.white);
        ps.Emit(count);
        return ps;
    }

    void Dust(Vector3 p, Color c)
    {
        ParticleSystem d = Burst(p + Vector3.up * 0.5f, "smoke", false, 22, c, c * 0.8f, 0.9f, 1.6f, 1.4f);
        ParticleSystem.MainModule m = d.main;
        m.gravityModifier = -0.05f;
        CosmeticFX.Size(d, 0.6f, 2f);
    }

    IEnumerator Tomb(Vector3 p, Color color)
    {
        GameObject root = new GameObject("Tombstone");
        root.transform.SetParent(transform, false);
        root.transform.position = p;
        Transform rise = new GameObject("Rise").transform;
        rise.SetParent(root.transform, false);

        GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.Destroy(slab.GetComponent<Collider>());
        slab.transform.SetParent(rise, false);
        slab.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        slab.transform.localScale = new Vector3(0.7f, 0.9f, 0.18f);
        CosmeticUtil.Tint(slab.GetComponent<Renderer>(), new Color(0.55f, 0.56f, 0.6f));
        GameObject top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.Destroy(top.GetComponent<Collider>());
        top.transform.SetParent(rise, false);
        top.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        top.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        top.transform.localScale = new Vector3(0.7f, 0.09f, 0.7f);
        CosmeticUtil.Tint(top.GetComponent<Renderer>(), new Color(0.55f, 0.56f, 0.6f));

        GameObject txt = new GameObject("RIP");
        txt.transform.SetParent(rise, false);
        txt.transform.localPosition = new Vector3(0f, 0.62f, -0.1f);
        TextMesh tm = txt.AddComponent<TextMesh>();
        tm.text = "R.I.P";
        tm.characterSize = 0.05f;
        tm.fontSize = 48;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.color = new Color(0.15f, 0.15f, 0.18f);
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (f != null)
        {
            tm.font = f;
            txt.GetComponent<MeshRenderer>().sharedMaterial = f.material;
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 look = cam.transform.position - p;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) root.transform.rotation = Quaternion.LookRotation(-look);
        }

        Dust(p, new Color(0.55f, 0.48f, 0.4f));
        float t = 0f;
        while (t < 0.45f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.45f);
            float e = 1f + 2.7f * Mathf.Pow(k - 1f, 3f) + 1.7f * Mathf.Pow(k - 1f, 2f);
            rise.localPosition = new Vector3(Mathf.Sin(t * 60f) * 0.02f * (1f - k), Mathf.Lerp(-1.1f, 0f, e), 0f);
            yield return null;
        }
        rise.localPosition = Vector3.zero;
        Soul(p + Vector3.up * 0.6f);
    }

    void Soul(Vector3 p)
    {
        ParticleSystem s = CosmeticFX.Ps(transform, "Soul", CosmeticFX.Mat("dot", true, 2.2f), 80);
        s.transform.position = p + Vector3.up * 0.9f;
        ParticleSystem.MainModule m = s.main;
        m.loop = false;
        m.duration = 1.2f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.9f, 1f), new Color(0.5f, 0.7f, 1f));
        m.gravityModifier = -0.25f;
        ParticleSystem.EmissionModule em = s.emission;
        em.rateOverTime = 45f;
        ParticleSystem.NoiseModule nz = s.noise;
        nz.enabled = true;
        nz.strength = 0.4f;
        nz.frequency = 1.2f;
        CosmeticFX.Fade(s, Color.white, new Color(0.4f, 0.6f, 1f));
        CosmeticFX.Size(s, 1f, 0.2f);
        s.Play();
        Burst(p + Vector3.up * 0.9f, "star", true, 25, Color.white, new Color(0.6f, 0.8f, 1f), 0.18f, 2f, 0.8f);
    }

    IEnumerator Firework(Vector3 p)
    {
        ParticleSystem rocket = CosmeticFX.Ps(transform, "Rocket", CosmeticFX.Mat("dot", true, 3f), 200);
        ParticleSystem.MainModule rm = rocket.main;
        rm.startLifetime = 0.35f;
        rm.startSpeed = 0f;
        rm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        rm.startColor = new Color(1f, 0.85f, 0.5f);
        ParticleSystem.EmissionModule re = rocket.emission;
        re.rateOverTime = 160f;
        CosmeticFX.Fade(rocket, Color.white, new Color(1f, 0.4f, 0.1f));
        rocket.Play();
        float t = 0f;
        Vector3 top = p + Vector3.up * 6f;
        while (t < 0.5f)
        {
            t += Time.deltaTime;
            float k = t / 0.5f;
            rocket.transform.position = Vector3.Lerp(p + Vector3.up, top, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        ParticleSystem.EmissionModule off = rocket.emission;
        off.rateOverTime = 0f;

        Color[] cols = { new Color(1f, 0.3f, 0.3f), new Color(0.3f, 0.8f, 1f), new Color(1f, 0.9f, 0.3f), new Color(0.6f, 1f, 0.4f), new Color(1f, 0.45f, 0.9f) };
        for (int i = 0; i < 2; i++)
        {
            Color c = cols[Random.Range(0, cols.Length)];
            ParticleSystem b = Burst(top + Random.insideUnitSphere * 0.3f, "dot", true, 90, Color.white, c, 0.12f, 9f, 1.3f);
            ParticleSystem.MainModule bm = b.main;
            bm.gravityModifier = 0.5f;
            bm.startColor = new ParticleSystem.MinMaxGradient(c, Color.white);
            ParticleSystemRenderer r = b.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.08f;
            r.lengthScale = 2f;
            ParticleSystem.LimitVelocityOverLifetimeModule lv = b.limitVelocityOverLifetime;
            lv.enabled = true;
            lv.limit = 3f;
            lv.dampen = 0.15f;
            Flash(top, c, 8f, 0.4f);
            yield return new WaitForSeconds(0.18f);
        }
    }

    void Confetti(Vector3 p)
    {
        ParticleSystem c = Burst(p + Vector3.up * 0.9f, "square", false, 150, Color.white, Color.white, 0.12f, 8f, 2.2f);
        ParticleSystem.MainModule m = c.main;
        m.startColor = new ParticleSystem.MinMaxGradient(CosmeticFX.Hue(0f), CosmeticFX.Hue(0.6f));
        m.gravityModifier = 0.6f;
        ParticleSystem.ShapeModule sh = c.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 35f;
        sh.rotation = new Vector3(-90f, 0f, 0f);
        ParticleSystem.LimitVelocityOverLifetimeModule lv = c.limitVelocityOverLifetime;
        lv.enabled = true;
        lv.limit = 2.5f;
        lv.dampen = 0.12f;
        ParticleSystem.RotationOverLifetimeModule rot = c.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
        ParticleSystem.NoiseModule nz = c.noise;
        nz.enabled = true;
        nz.strength = 0.8f;
        nz.frequency = 1.5f;
        c.Clear();
        ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
        for (int i = 0; i < 150; i++)
        {
            ep.startColor = CosmeticFX.Hue(Random.value, 0.75f, 1f);
            c.Emit(ep, 1);
        }
        Burst(p + Vector3.up * 0.9f, "star", true, 30, Color.white, new Color(1f, 0.9f, 0.5f), 0.2f, 4f, 0.6f);
    }

    IEnumerator BlackHole(Vector3 p)
    {
        Vector3 c = p + Vector3.up * 0.9f;
        ParticleSystem pull = CosmeticFX.Ps(transform, "Inflow", CosmeticFX.Mat("dot", true, 2f), 300);
        pull.transform.position = c;
        ParticleSystem.MainModule m = pull.main;
        m.startLifetime = 0.5f;
        m.startSpeed = -5f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.3f, 1f), new Color(0.2f, 0.4f, 1f));
        ParticleSystem.ShapeModule sh = pull.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 2.5f;
        sh.radiusThickness = 0f;
        ParticleSystem.EmissionModule em = pull.emission;
        em.rateOverTime = 260f;
        ParticleSystemRenderer pr = pull.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Stretch;
        pr.velocityScale = 0.05f;
        CosmeticFX.Fade(pull, Color.white, Color.white);
        pull.Play();

        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.Destroy(core.GetComponent<Collider>());
        core.transform.SetParent(transform, false);
        core.transform.position = c;
        CosmeticUtil.Tint(core.GetComponent<Renderer>(), Color.black);
        ParticleSystem ring = CosmeticFX.Ps(transform, "Ring", CosmeticFX.Mat("dot", true, 2.5f), 60);
        ring.transform.position = c;
        ParticleSystem.MainModule rm = ring.main;
        rm.startLifetime = 0.25f;
        rm.startSpeed = 0f;
        rm.startSize = 1.2f;
        rm.startColor = new Color(0.6f, 0.3f, 1f, 0.6f);
        ParticleSystem.EmissionModule re = ring.emission;
        re.rateOverTime = 30f;
        CosmeticFX.Fade(ring, Color.white, Color.white, 0.6f);
        ring.Play();

        float t = 0f;
        while (t < 0.9f)
        {
            t += Time.deltaTime;
            float k = t / 0.9f;
            core.transform.localScale = Vector3.one * Mathf.Lerp(0.1f, 0.6f, Mathf.Sin(k * Mathf.PI * 0.5f)) * (1f + Mathf.Sin(t * 30f) * 0.05f);
            yield return null;
        }
        em.rateOverTime = 0f;
        re.rateOverTime = 0f;
        Destroy(core);
        Flash(c, new Color(0.7f, 0.4f, 1f), 10f, 0.3f);
        Burst(c, "dot", true, 80, Color.white, new Color(0.6f, 0.3f, 1f), 0.1f, 10f, 0.5f);
    }

    IEnumerator Lightning(Vector3 p)
    {
        Vector3 top = p + Vector3.up * 28f + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));
        GameObject g = new GameObject("Bolt");
        g.transform.SetParent(transform, false);
        LineRenderer lr = g.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.sharedMaterial = CosmeticFX.Mat("band", true, 4f);
        lr.textureMode = LineTextureMode.Stretch;
        lr.alignment = LineAlignment.View;
        lr.positionCount = 18;
        lr.colorGradient = CosmeticFX.Grad(Color.white, new Color(0.6f, 0.8f, 1f), 1f);
        for (int s = 0; s < 3; s++)
        {
            for (int i = 0; i < 18; i++)
            {
                float k = i / 17f;
                Vector3 q = Vector3.Lerp(top, p + Vector3.up * 0.2f, k);
                if (i > 0 && i < 17) q += new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * 0.9f * (1f - k * 0.5f);
                lr.SetPosition(i, q);
            }
            lr.widthMultiplier = 0.35f;
            lr.enabled = true;
            Flash(p + Vector3.up * 2f, new Color(0.7f, 0.85f, 1f), 14f, 0.15f);
            if (s == 0) Burst(p + Vector3.up * 0.3f, "dot", true, 70, Color.white, new Color(0.5f, 0.8f, 1f), 0.07f, 9f, 0.5f);
            yield return new WaitForSeconds(0.06f);
            lr.enabled = false;
            yield return new WaitForSeconds(Random.Range(0.05f, 0.12f));
        }
        Dust(p, new Color(0.3f, 0.3f, 0.35f));
    }

    void Flash(Vector3 at, Color c, float intensity, float time)
    {
        GameObject g = new GameObject("Flash");
        g.transform.SetParent(transform, false);
        g.transform.position = at;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.range = 12f;
        l.intensity = intensity;
        g.AddComponent<ShrinkAway>().BeginLight(time);
    }
}

public class ShrinkAway : MonoBehaviour
{
    float life, age;
    Vector3 start;
    Light lightRef;
    float lightStart;

    public void Begin(float seconds)
    {
        life = seconds;
        start = transform.localScale;
    }

    public void BeginLight(float seconds)
    {
        life = seconds;
        lightRef = GetComponent<Light>();
        if (lightRef != null) lightStart = lightRef.intensity;
    }

    void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / Mathf.Max(0.01f, life));
        if (lightRef != null) lightRef.intensity = lightStart * (1f - k);
        else if (k > 0.65f) transform.localScale = start * (1f - (k - 0.65f) / 0.35f);
        if (k >= 1f) Destroy(gameObject);
    }
}
