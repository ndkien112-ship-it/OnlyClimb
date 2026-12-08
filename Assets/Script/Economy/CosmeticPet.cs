using System.Collections.Generic;
using UnityEngine;

public class CosmeticPet : MonoBehaviour
{
    static CosmeticPet current;

    public float followDistance = 1.5f;
    public float sideOffset = 0.9f;

    string id;
    Transform player;
    PlayerController pc;
    Transform body;
    Transform visual;
    bool flying;
    float flyHeight = 1.55f;
    float t;
    float vy;
    float hopTimer;
    Vector3 velocity;
    bool playerWasGrounded = true;
    float hv;
    float walkPhase;

    readonly List<Transform> legs = new List<Transform>();
    readonly List<float> legPhase = new List<float>();
    readonly List<Transform> tail = new List<Transform>();
    Transform head;
    Transform wingL, wingR;
    Transform[] rotors;
    Transform eyeL, eyeR;
    Transform squash;
    Light glow;
    float eyeSize = 0.07f;
    Vector3 headBase;

    public static void Apply(GameObject playerGo, ShopItem item)
    {
        if (current != null) Destroy(current.gameObject);
        current = null;
        if (item == null || item.id == ShopCatalog.DefaultPetId) return;
        GameObject g = new GameObject("CosmeticPet");
        current = g.AddComponent<CosmeticPet>();
        current.Init(playerGo.transform, item);
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }

    void Init(Transform p, ShopItem item)
    {
        id = item.id;
        player = p;
        pc = p.GetComponent<PlayerController>();
        body = new GameObject("Body").transform;
        body.SetParent(transform, false);
        visual = new GameObject("Visual").transform;
        visual.SetParent(body, false);

        switch (id)
        {
            case "pet_drone": flying = true; BuildDrone(); break;
            case "pet_eagle": flying = true; flyHeight = 2.1f; BuildEagle(); break;
            case "pet_ship": flying = true; flyHeight = 1.9f; BuildShip(); break;
            case "pet_dino": BuildDino(); break;
            case "pet_lion": BuildLion(); break;
            case "pet_slime": BuildSlime(item.color); break;
            case "pet_ghost": flying = true; BuildSpirit(new Color(0.85f, 0.9f, 1f), "ghost"); break;
            case "pet_ice": flying = true; BuildSpirit(item.color, "ice"); break;
            case "pet_leaf": flying = true; BuildSpirit(item.color, "leaf"); break;
            default: flying = true; BuildSpirit(item.color, "fire"); break;
        }
        transform.position = Target();
        if (head != null) headBase = head.localPosition;
    }

    static readonly Dictionary<Color, Material> matCache = new Dictionary<Color, Material>();

    static Material Solid(Color c, float gloss = 0.35f, float metal = 0f, float emit = 0f)
    {
        Color key = new Color(c.r, c.g, c.b, gloss + metal * 10f + emit * 100f);
        Material m;
        if (matCache.TryGetValue(key, out m) && m != null) return m;
        m = new Material(Shader.Find("Standard"));
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (emit > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emit);
        }
        matCache[key] = m;
        return m;
    }

    Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default(Vector3))
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(euler);
        g.transform.localScale = scale;
        MeshRenderer r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g.transform;
    }

    Transform Pivot(string n, Transform parent, Vector3 pos)
    {
        Transform p = new GameObject(n).transform;
        p.SetParent(parent, false);
        p.localPosition = pos;
        return p;
    }

    void Eyes(Transform parent, Vector3 center, float spread, float size, bool shine = true)
    {
        Material white = Solid(Color.white, 0.9f);
        Material black = Solid(new Color(0.04f, 0.04f, 0.06f), 0.95f);
        eyeL = Part(PrimitiveType.Sphere, parent, center + new Vector3(-spread, 0f, 0f), Vector3.one * size, white);
        eyeR = Part(PrimitiveType.Sphere, parent, center + new Vector3(spread, 0f, 0f), Vector3.one * size, white);
        Part(PrimitiveType.Sphere, eyeL, new Vector3(0f, 0f, 0.32f), Vector3.one * 0.6f, black);
        Part(PrimitiveType.Sphere, eyeR, new Vector3(0f, 0f, 0.32f), Vector3.one * 0.6f, black);
        if (shine)
        {
            Part(PrimitiveType.Sphere, eyeL, new Vector3(0.15f, 0.18f, 0.5f), Vector3.one * 0.22f, white);
            Part(PrimitiveType.Sphere, eyeR, new Vector3(0.15f, 0.18f, 0.5f), Vector3.one * 0.22f, white);
        }
        eyeSize = size;
    }

    void Leg(Transform parent, Vector3 hip, float len, float thick, Material mat, float phase, Material foot = null)
    {
        Transform p = Pivot("Leg", parent, hip);
        Part(PrimitiveType.Capsule, p, new Vector3(0f, -len * 0.5f, 0f), new Vector3(thick, len * 0.5f, thick), mat);
        if (foot != null) Part(PrimitiveType.Sphere, p, new Vector3(0f, -len, thick * 0.3f), new Vector3(thick * 1.2f, thick * 0.6f, thick * 1.5f), foot);
        legs.Add(p);
        legPhase.Add(phase);
    }

    void BuildDino()
    {
        Material green = Solid(new Color(0.35f, 0.75f, 0.3f), 0.45f);
        Material belly = Solid(new Color(0.85f, 0.9f, 0.55f), 0.4f);
        Material spike = Solid(new Color(1f, 0.55f, 0.15f), 0.5f);
        Material mouth = Solid(new Color(0.7f, 0.2f, 0.25f), 0.5f);

        Transform torso = Pivot("Torso", visual, new Vector3(0f, 0.3f, 0f));
        Part(PrimitiveType.Sphere, torso, Vector3.zero, new Vector3(0.3f, 0.3f, 0.38f), green);
        Part(PrimitiveType.Sphere, torso, new Vector3(0f, -0.03f, 0.08f), new Vector3(0.22f, 0.24f, 0.25f), belly);
        head = Pivot("Head", torso, new Vector3(0f, 0.2f, 0.14f));
        Part(PrimitiveType.Sphere, head, new Vector3(0f, 0.04f, 0.04f), new Vector3(0.28f, 0.25f, 0.3f), green);
        Part(PrimitiveType.Sphere, head, new Vector3(0f, -0.01f, 0.16f), new Vector3(0.2f, 0.14f, 0.18f), green);
        Part(PrimitiveType.Cube, head, new Vector3(0f, -0.045f, 0.2f), new Vector3(0.12f, 0.015f, 0.08f), mouth);
        Eyes(head, new Vector3(0f, 0.08f, 0.14f), 0.07f, 0.085f);
        for (int i = 0; i < 4; i++)
            Part(PrimitiveType.Cube, torso, new Vector3(0f, 0.15f - i * 0.025f, 0.06f - i * 0.09f), Vector3.one * (0.07f - i * 0.01f), spike, new Vector3(45f, 0f, 45f));
        Transform prev = torso;
        Vector3 at = new Vector3(0f, -0.02f, -0.17f);
        for (int i = 0; i < 3; i++)
        {
            Transform seg = Pivot("Tail", prev, at);
            float s = 0.16f - i * 0.04f;
            Part(PrimitiveType.Sphere, seg, new Vector3(0f, 0f, -s * 0.4f), new Vector3(s, s, s * 1.4f), green);
            tail.Add(seg);
            prev = seg;
            at = new Vector3(0f, 0.01f, -s * 0.8f);
        }
        Leg(visual, new Vector3(-0.09f, 0.22f, -0.02f), 0.16f, 0.09f, green, 0f, green);
        Leg(visual, new Vector3(0.09f, 0.22f, -0.02f), 0.16f, 0.09f, green, Mathf.PI, green);
        Part(PrimitiveType.Capsule, torso, new Vector3(-0.1f, 0f, 0.15f), new Vector3(0.035f, 0.05f, 0.035f), green, new Vector3(50f, 0f, 0f));
        Part(PrimitiveType.Capsule, torso, new Vector3(0.1f, 0f, 0.15f), new Vector3(0.035f, 0.05f, 0.035f), green, new Vector3(50f, 0f, 0f));
    }

    void BuildLion()
    {
        Material fur = Solid(new Color(0.95f, 0.72f, 0.35f), 0.3f);
        Material light = Solid(new Color(1f, 0.9f, 0.7f), 0.3f);
        Material mane = Solid(new Color(0.75f, 0.38f, 0.12f), 0.25f);
        Material nose = Solid(new Color(0.35f, 0.18f, 0.15f), 0.6f);

        Transform torso = Pivot("Torso", visual, new Vector3(0f, 0.27f, 0f));
        Part(PrimitiveType.Sphere, torso, Vector3.zero, new Vector3(0.26f, 0.22f, 0.42f), fur);
        head = Pivot("Head", torso, new Vector3(0f, 0.12f, 0.22f));
        for (int i = 0; i < 10; i++)
        {
            float a = i / 10f * Mathf.PI * 2f;
            Part(PrimitiveType.Sphere, head, new Vector3(Mathf.Cos(a) * 0.12f, Mathf.Sin(a) * 0.12f, -0.03f), Vector3.one * 0.12f, mane);
        }
        Part(PrimitiveType.Sphere, head, Vector3.zero, new Vector3(0.22f, 0.21f, 0.2f), fur);
        Part(PrimitiveType.Sphere, head, new Vector3(0f, -0.04f, 0.09f), new Vector3(0.12f, 0.08f, 0.08f), light);
        Part(PrimitiveType.Sphere, head, new Vector3(0f, -0.015f, 0.13f), new Vector3(0.045f, 0.03f, 0.03f), nose);
        Part(PrimitiveType.Sphere, head, new Vector3(-0.08f, 0.1f, 0f), Vector3.one * 0.06f, fur);
        Part(PrimitiveType.Sphere, head, new Vector3(0.08f, 0.1f, 0f), Vector3.one * 0.06f, fur);
        Eyes(head, new Vector3(0f, 0.035f, 0.085f), 0.05f, 0.06f);
        Leg(visual, new Vector3(-0.08f, 0.22f, 0.13f), 0.2f, 0.07f, fur, 0f, light);
        Leg(visual, new Vector3(0.08f, 0.22f, 0.13f), 0.2f, 0.07f, fur, Mathf.PI, light);
        Leg(visual, new Vector3(-0.08f, 0.22f, -0.13f), 0.2f, 0.07f, fur, Mathf.PI, light);
        Leg(visual, new Vector3(0.08f, 0.22f, -0.13f), 0.2f, 0.07f, fur, 0f, light);
        Transform tailRoot = Pivot("Tail", torso, new Vector3(0f, 0.05f, -0.2f));
        Part(PrimitiveType.Capsule, tailRoot, new Vector3(0f, 0.06f, -0.08f), new Vector3(0.025f, 0.1f, 0.025f), fur, new Vector3(-55f, 0f, 0f));
        Part(PrimitiveType.Sphere, tailRoot, new Vector3(0f, 0.13f, -0.15f), Vector3.one * 0.06f, mane);
        tail.Add(tailRoot);
    }

    void BuildSlime(Color c)
    {
        Material jelly = Solid(c, 0.95f, 0f, 0.15f);
        squash = Pivot("Squash", visual, Vector3.zero);
        Part(PrimitiveType.Sphere, squash, new Vector3(0f, 0.17f, 0f), new Vector3(0.38f, 0.32f, 0.38f), jelly);
        Part(PrimitiveType.Sphere, squash, new Vector3(-0.08f, 0.27f, 0.06f), new Vector3(0.08f, 0.05f, 0.06f), Solid(Color.white, 0.95f, 0f, 0.6f));
        Eyes(squash, new Vector3(0f, 0.2f, 0.16f), 0.07f, 0.08f);
        Part(PrimitiveType.Sphere, squash, new Vector3(0f, 0.13f, 0.18f), new Vector3(0.05f, 0.025f, 0.02f), Solid(new Color(0.2f, 0.05f, 0.1f), 0.8f));
    }

    void BuildEagle()
    {
        Material brown = Solid(new Color(0.42f, 0.26f, 0.14f), 0.3f);
        Material dark = Solid(new Color(0.25f, 0.15f, 0.08f), 0.3f);
        Material white = Solid(new Color(0.97f, 0.97f, 0.95f), 0.35f);
        Material yellow = Solid(new Color(1f, 0.78f, 0.15f), 0.5f);

        Part(PrimitiveType.Sphere, visual, Vector3.zero, new Vector3(0.18f, 0.17f, 0.36f), brown, new Vector3(-8f, 0f, 0f));
        head = Pivot("Head", visual, new Vector3(0f, 0.08f, 0.17f));
        Part(PrimitiveType.Sphere, head, Vector3.zero, new Vector3(0.14f, 0.14f, 0.15f), white);
        Part(PrimitiveType.Cube, head, new Vector3(0f, -0.02f, 0.09f), new Vector3(0.04f, 0.04f, 0.08f), yellow, new Vector3(25f, 0f, 0f));
        Eyes(head, new Vector3(0f, 0.025f, 0.05f), 0.045f, 0.035f, false);
        Part(PrimitiveType.Cube, visual, new Vector3(0f, 0.01f, -0.22f), new Vector3(0.14f, 0.02f, 0.14f), white, new Vector3(-10f, 0f, 0f));
        Part(PrimitiveType.Cube, visual, new Vector3(-0.03f, -0.1f, 0.02f), new Vector3(0.025f, 0.05f, 0.025f), yellow);
        Part(PrimitiveType.Cube, visual, new Vector3(0.03f, -0.1f, 0.02f), new Vector3(0.025f, 0.05f, 0.025f), yellow);
        wingL = EagleWing(-1f, brown, dark);
        wingR = EagleWing(1f, brown, dark);
    }

    Transform EagleWing(float side, Material inner, Material outer)
    {
        Transform root = Pivot(side < 0f ? "Wing L" : "Wing R", visual, new Vector3(0.07f * side, 0.04f, 0.03f));
        Part(PrimitiveType.Cube, root, new Vector3(0.17f * side, 0f, 0f), new Vector3(0.34f, 0.02f, 0.17f), inner);
        Transform tip = Pivot("Tip", root, new Vector3(0.34f * side, 0f, 0f));
        Part(PrimitiveType.Cube, tip, new Vector3(0.12f * side, 0f, -0.02f), new Vector3(0.26f, 0.018f, 0.13f), outer);
        for (int i = 0; i < 3; i++)
            Part(PrimitiveType.Cube, tip, new Vector3((0.24f + i * 0.03f) * side, 0f, -0.05f - i * 0.03f), new Vector3(0.12f, 0.012f, 0.03f), outer, new Vector3(0f, side * (20f + i * 15f), 0f));
        return root;
    }

    void BuildShip()
    {
        Material hull = Solid(new Color(0.92f, 0.93f, 0.97f), 0.85f, 0.4f);
        Material red = Solid(new Color(0.9f, 0.18f, 0.2f), 0.7f, 0.2f);
        Material glass = Solid(new Color(0.2f, 0.85f, 1f), 0.95f, 0f, 0.8f);
        Material dark = Solid(new Color(0.15f, 0.16f, 0.2f), 0.6f, 0.5f);

        Part(PrimitiveType.Capsule, visual, Vector3.zero, new Vector3(0.16f, 0.26f, 0.16f), hull, new Vector3(90f, 0f, 0f));
        Part(PrimitiveType.Sphere, visual, new Vector3(0f, 0.06f, 0.08f), new Vector3(0.11f, 0.08f, 0.16f), glass);
        Part(PrimitiveType.Cube, visual, new Vector3(-0.15f, -0.02f, -0.06f), new Vector3(0.22f, 0.02f, 0.14f), red, new Vector3(0f, -20f, -8f));
        Part(PrimitiveType.Cube, visual, new Vector3(0.15f, -0.02f, -0.06f), new Vector3(0.22f, 0.02f, 0.14f), red, new Vector3(0f, 20f, 8f));
        Part(PrimitiveType.Cube, visual, new Vector3(0f, 0.09f, -0.17f), new Vector3(0.02f, 0.12f, 0.1f), red, new Vector3(-25f, 0f, 0f));
        Part(PrimitiveType.Cylinder, visual, new Vector3(0f, 0f, -0.27f), new Vector3(0.1f, 0.03f, 0.1f), dark, new Vector3(90f, 0f, 0f));
        Part(PrimitiveType.Sphere, visual, new Vector3(-0.26f, -0.03f, -0.1f), Vector3.one * 0.025f, Solid(Color.red, 0.5f, 0f, 3f));
        Part(PrimitiveType.Sphere, visual, new Vector3(0.26f, -0.03f, -0.1f), Vector3.one * 0.025f, Solid(Color.green, 0.5f, 0f, 3f));

        ParticleSystem f = CosmeticFX.Ps(visual, "Thruster", CosmeticFX.Mat("dot", true, 2.6f), 200);
        f.transform.localPosition = new Vector3(0f, 0f, -0.3f);
        f.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        ParticleSystem.MainModule m = f.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
        ParticleSystem.ShapeModule sh = f.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 5f;
        sh.radius = 0.03f;
        ParticleSystem.EmissionModule em = f.emission;
        em.rateOverTime = 90f;
        CosmeticFX.Fade(f, new Color(0.7f, 0.95f, 1f), new Color(0.2f, 0.4f, 1f));
        CosmeticFX.Size(f, 1f, 0.2f);
        f.Play();

        GameObject lg = new GameObject("Engine Light");
        lg.transform.SetParent(visual, false);
        lg.transform.localPosition = new Vector3(0f, 0f, -0.4f);
        glow = lg.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.4f, 0.7f, 1f);
        glow.range = 2.5f;
        glow.intensity = 1.2f;
    }

    void BuildDrone()
    {
        Material shell = Solid(new Color(0.92f, 0.93f, 0.96f), 0.85f, 0.3f);
        Material dark = Solid(new Color(0.15f, 0.16f, 0.2f), 0.6f, 0.5f);
        Material eye = Solid(new Color(0.1f, 0.8f, 1f), 0.9f, 0f, 2.5f);
        Part(PrimitiveType.Sphere, visual, Vector3.zero, new Vector3(0.38f, 0.26f, 0.38f), shell);
        Part(PrimitiveType.Sphere, visual, new Vector3(0f, -0.04f, 0.12f), new Vector3(0.2f, 0.12f, 0.16f), dark);
        eyeL = Part(PrimitiveType.Sphere, visual, new Vector3(-0.045f, -0.03f, 0.19f), Vector3.one * 0.06f, eye);
        eyeR = Part(PrimitiveType.Sphere, visual, new Vector3(0.045f, -0.03f, 0.19f), Vector3.one * 0.06f, eye);
        eyeSize = 0.06f;
        rotors = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            float a = (i * 90f + 45f) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Transform arm = Part(PrimitiveType.Cube, visual, dir * 0.2f, new Vector3(0.04f, 0.025f, 0.22f), dark);
            arm.localRotation = Quaternion.LookRotation(dir);
            Transform hub = Pivot("Rotor", visual, dir * 0.31f + Vector3.up * 0.04f);
            Part(PrimitiveType.Cube, hub, Vector3.zero, new Vector3(0.22f, 0.005f, 0.03f), dark);
            Part(PrimitiveType.Cylinder, hub, Vector3.zero, new Vector3(0.03f, 0.02f, 0.03f), shell);
            rotors[i] = hub;
        }
        GameObject lg = new GameObject("Blink");
        lg.transform.SetParent(visual, false);
        lg.transform.localPosition = new Vector3(0f, -0.1f, 0f);
        glow = lg.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(0.2f, 0.8f, 1f);
        glow.range = 2f;
        glow.intensity = 0.8f;
    }

    void BuildSpirit(Color c, string kind)
    {
        Color core = Color.Lerp(c, Color.white, 0.45f);
        bool ghost = kind == "ghost";
        ParticleSystem flame = CosmeticFX.Ps(visual, "Spirit", CosmeticFX.Mat(ghost ? "smoke" : "dot", !ghost, ghost ? 1f : 2.4f), 160);
        ParticleSystem.MainModule m = flame.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
        m.gravityModifier = kind == "ice" ? 0.1f : ghost ? 0.05f : -0.4f;
        ParticleSystem.ShapeModule sh = flame.shape;
        sh.radius = 0.08f;
        ParticleSystem.EmissionModule em = flame.emission;
        em.rateOverTime = ghost ? 40f : 70f;
        CosmeticFX.Fade(flame, core, c, ghost ? 0.7f : 1f);
        CosmeticFX.Size(flame, 1f, 0.1f);
        flame.Play();

        if (ghost)
            Part(PrimitiveType.Sphere, visual, new Vector3(0f, 0.02f, 0f), new Vector3(0.3f, 0.32f, 0.28f), Solid(new Color(0.95f, 0.97f, 1f), 0.6f, 0f, 0.4f));
        else
        {
            ParticleSystem coreFx = CosmeticFX.Ps(visual, "Core", CosmeticFX.Mat("dot", true, 2f), 10, false);
            ParticleSystem.MainModule gm = coreFx.main;
            gm.startLifetime = 0.3f;
            gm.startSpeed = 0f;
            gm.startSize = 0.45f;
            gm.startColor = new Color(core.r, core.g, core.b, 0.7f);
            ParticleSystem.EmissionModule ge = coreFx.emission;
            ge.rateOverTime = 20f;
            coreFx.Play();
        }

        if (kind == "ice" || kind == "leaf")
        {
            ParticleSystem bits = CosmeticFX.Ps(visual, "Bits", CosmeticFX.Mat(kind == "ice" ? "flake" : "petal", kind == "ice", 1.8f), 40);
            ParticleSystem.MainModule bm = bits.main;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            bm.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
            bm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
            bm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            bm.startColor = kind == "ice" ? new Color(0.9f, 0.97f, 1f) : new Color(0.45f, 0.9f, 0.35f);
            bm.gravityModifier = 0.1f;
            ParticleSystem.ShapeModule bs = bits.shape;
            bs.radius = 0.2f;
            ParticleSystem.EmissionModule be = bits.emission;
            be.rateOverTime = 10f;
            CosmeticFX.Fade(bits, Color.white, Color.white);
            bits.Play();
        }

        Eyes(visual, new Vector3(0f, 0.03f, ghost ? 0.13f : 0.11f), 0.06f, 0.07f);
        if (ghost) Part(PrimitiveType.Sphere, visual, new Vector3(0f, -0.04f, 0.14f), new Vector3(0.05f, 0.035f, 0.02f), Solid(new Color(0.2f, 0.2f, 0.3f), 0.8f));

        GameObject lg = new GameObject("Glow");
        lg.transform.SetParent(visual, false);
        glow = lg.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = c;
        glow.range = 3f;
        glow.intensity = ghost ? 0.6f : 1.2f;
    }

    Vector3 Target()
    {
        Animator anim = player.GetComponentInChildren<Animator>();
        Vector3 back = -CosmeticAccessory.TrueForward(anim, anim != null ? anim.transform : player);
        Vector3 right = Vector3.Cross(Vector3.up, back);
        Vector3 p = player.position + back * followDistance + right * sideOffset;
        if (flying) p.y = player.position.y + flyHeight;
        return p;
    }

    void Update()
    {
        if (player == null) { Destroy(gameObject); return; }
        float dt = Time.deltaTime;
        t += dt;

        Vector3 target = Target();
        Vector3 pos = transform.position;
        Vector3 to = target - pos;
        float dist = new Vector3(to.x, 0f, to.z).magnitude;

        if ((player.position - pos).magnitude > 18f)
        {
            Poof(pos);
            pos = target;
            velocity = Vector3.zero;
            Poof(pos);
        }

        float speed = Mathf.Clamp(dist * 3.2f, 0f, 14f);
        Vector3 flat = new Vector3(to.x, 0f, to.z);
        Vector3 want = dist > 0.15f ? flat.normalized * speed : Vector3.zero;
        velocity = Vector3.Lerp(velocity, want, 1f - Mathf.Exp(-dt * 6f));
        pos += velocity * dt;
        hv = new Vector3(velocity.x, 0f, velocity.z).magnitude;

        bool playerGrounded = pc == null || pc.Body == null || pc.Body.isGrounded;
        bool playerJumped = playerWasGrounded && !playerGrounded;
        playerWasGrounded = playerGrounded;

        bool airborne = false;
        if (flying)
        {
            pos.y = Mathf.Lerp(pos.y, target.y, 1f - Mathf.Exp(-dt * 4f));
            visual.localPosition = new Vector3(0f, Mathf.Sin(t * 2.2f) * 0.08f, 0f);
        }
        else
        {
            float ground = GroundAt(pos);
            if (float.IsNaN(ground) || Mathf.Abs(ground - player.position.y) > 3f) ground = player.position.y;
            if (playerJumped && vy <= 0f && pos.y <= ground + 0.05f) { vy = 4.5f; hopTimer = 0.45f; }
            hopTimer -= dt;
            vy -= 18f * dt;
            float y = pos.y + vy * dt;
            if (y <= ground)
            {
                if (vy < -3f && squash != null) squash.localScale = new Vector3(1.3f, 0.7f, 1.3f);
                y = ground;
                vy = 0f;
            }
            if (ground > pos.y + 0.6f) y = ground;
            airborne = y > ground + 0.02f;
            pos.y = y;
        }
        transform.position = pos;

        Vector3 look = hv > 0.5f ? velocity : (player.position - pos);
        look.y = 0f;
        if (look.sqrMagnitude > 0.001f)
        {
            Quaternion yaw = Quaternion.LookRotation(look);
            float bank = 0f;
            float pitch = 0f;
            if (flying)
            {
                Vector3 localVel = Quaternion.Inverse(yaw) * velocity;
                bank = Mathf.Clamp(-localVel.x * 8f, -35f, 35f);
                pitch = Mathf.Clamp(hv * 2.5f, 0f, 18f);
            }
            body.rotation = Quaternion.Slerp(body.rotation, yaw * Quaternion.Euler(pitch, 0f, bank), 1f - Mathf.Exp(-dt * 7f));
        }

        AnimateBody(dt, airborne);
    }

    void AnimateBody(float dt, bool airborne)
    {
        float moving = Mathf.Clamp01(hv / 2f);
        walkPhase += dt * Mathf.Lerp(2f, 14f, moving);

        for (int i = 0; i < legs.Count; i++)
        {
            float a = airborne ? -25f : Mathf.Sin(walkPhase + legPhase[i]) * 35f * moving;
            legs[i].localRotation = Quaternion.Euler(a, 0f, 0f);
        }
        if (!flying && legs.Count > 0)
            visual.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(walkPhase)) * 0.035f * moving, 0f);

        for (int i = 0; i < tail.Count; i++)
            tail[i].localRotation = Quaternion.Euler(0f, Mathf.Sin(t * (3f + moving * 5f) - i * 0.7f) * (14f + i * 6f), 0f);

        if (head != null)
            head.localPosition = headBase + new Vector3(0f, Mathf.Sin(walkPhase * 2f) * 0.012f * moving + Mathf.Sin(t * 1.5f) * 0.006f, 0f);

        if (wingL != null)
        {
            float flap = hv > 3f || vy > 0f ? Mathf.Sin(t * 12f) * 45f : Mathf.Sin(t * 3f) * 12f + 8f;
            wingL.localRotation = Quaternion.Euler(0f, 0f, flap);
            wingR.localRotation = Quaternion.Euler(0f, 0f, -flap);
            if (wingL.childCount > 1)
            {
                Transform tl = wingL.Find("Tip"), tr = wingR.Find("Tip");
                float bend = Mathf.Sin(t * 12f - 0.8f) * 20f;
                if (tl != null) tl.localRotation = Quaternion.Euler(0f, 0f, bend);
                if (tr != null) tr.localRotation = Quaternion.Euler(0f, 0f, -bend);
            }
        }

        if (squash != null)
        {
            float wob = 1f + Mathf.Sin(t * 6f) * 0.04f + moving * Mathf.Sin(walkPhase * 1.2f) * 0.08f;
            Vector3 targetScale = airborne ? new Vector3(0.85f, 1.2f, 0.85f) : new Vector3(1f / Mathf.Sqrt(wob), wob, 1f / Mathf.Sqrt(wob));
            squash.localScale = Vector3.Lerp(squash.localScale, targetScale, 1f - Mathf.Exp(-dt * 10f));
            if (!airborne && moving > 0.2f && Mathf.Repeat(walkPhase, Mathf.PI * 2f) < dt * 14f && vy <= 0f) vy = 2.2f;
        }

        if (rotors != null)
            foreach (Transform r in rotors) r.Rotate(Vector3.up, 1800f * dt, Space.Self);
        if (glow != null)
        {
            if (id == "pet_drone") glow.intensity = Mathf.Repeat(t, 1.2f) < 0.12f ? 2f : 0.3f;
            else if (id == "pet_ship") glow.intensity = 1f + Mathf.PerlinNoise(t * 12f, 0f) * 0.8f;
            else glow.intensity = 1f + Mathf.PerlinNoise(t * 5f, 0f) * 0.6f;
        }

        if (eyeL != null)
        {
            bool blink = Mathf.Repeat(t, 3.7f) < 0.12f;
            Vector3 s = blink ? new Vector3(eyeSize, eyeSize * 0.12f, eyeSize) : Vector3.one * eyeSize;
            eyeL.localScale = s;
            eyeR.localScale = s;
        }
    }

    float GroundAt(Vector3 p)
    {
        RaycastHit[] hits = Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        float y = float.NaN;
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(transform) || h.collider.transform.IsChildOf(player)) continue;
            if (h.collider.GetComponentInParent<ITrapTarget>() != null) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y; }
        }
        return y;
    }

    void Poof(Vector3 at)
    {
        ParticleSystem ps = CosmeticFX.Ps(null, "Pet Poof", CosmeticFX.Mat("smoke", false), 30);
        ps.transform.position = at + Vector3.up * 0.3f;
        ParticleSystem.MainModule m = ps.main;
        m.loop = false;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
        m.startColor = new Color(1f, 1f, 1f, 0.8f);
        CosmeticFX.Fade(ps, Color.white, Color.white);
        ps.Emit(16);
        Destroy(ps.gameObject, 1.5f);
    }
}
