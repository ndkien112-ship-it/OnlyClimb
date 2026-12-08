using System.Collections.Generic;
using UnityEngine;

public class CosmeticAccessory : MonoBehaviour
{
    public const string ObjectName = "CosmeticAccessory";

    string id;
    PlayerController pc;
    Transform model;
    Transform head;
    Transform chest;
    Transform neck;
    Quaternion headBind = Quaternion.identity;
    Quaternion chestBind = Quaternion.identity;
    float h = 1.8f;
    float headTop = 0.25f;
    Transform[] orbs;
    float t;
    bool wasGrounded = true;

    Transform holder;
    Transform wingL, wingR;
    ParticleSystem[] flames;
    ParticleSystem smoke;
    ParticleSystem feathers;
    ParticleSystem sparkle;
    Light thrustLight;
    LineRenderer halo;
    LineRenderer scarf;
    Vector3[] scarfPts, scarfPrev;
    float thrust;

    public static void Apply(GameObject player, ShopItem item)
    {
        Transform old = player.transform.Find(ObjectName);
        if (old != null) Destroy(old.gameObject);
        if (item == null || item.id == ShopCatalog.DefaultAccessoryId) return;
        GameObject g = new GameObject(ObjectName);
        g.transform.SetParent(player.transform, false);
        g.AddComponent<CosmeticAccessory>().Init(player, item.id);
    }

    void Init(GameObject player, string itemId)
    {
        id = itemId;
        pc = player.GetComponent<PlayerController>();
        Animator anim = player.GetComponentInChildren<Animator>();
        model = anim != null ? anim.transform : player.transform;
        if (anim != null && anim.isHuman)
        {
            head = anim.GetBoneTransform(HumanBodyBones.Head);
            neck = anim.GetBoneTransform(HumanBodyBones.Neck);
            chest = anim.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chest == null) chest = anim.GetBoneTransform(HumanBodyBones.Chest);
        }
        if (head == null) head = FindBone(player.transform, "head");
        if (neck == null) neck = FindBone(player.transform, "neck");
        if (chest == null) chest = FindBone(player.transform, "spine2");
        if (chest == null) chest = FindBone(player.transform, "spine");
        if (head == null) head = model;
        if (chest == null) chest = model;
        if (neck == null) neck = head;

        float best = 0f;
        float topY = float.MinValue;
        foreach (SkinnedMeshRenderer r in player.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            best = Mathf.Max(best, r.bounds.size.y);
            topY = Mathf.Max(topY, r.bounds.max.y);
        }
        if (best > 0.5f) h = best;
        headTop = topY > head.position.y ? Mathf.Clamp(topY - head.position.y, 0.1f, 0.6f) : 0.25f * h / 1.8f;

        Quaternion facing = Quaternion.LookRotation(TrueForward(anim, model), Vector3.up);
        headBind = Quaternion.Inverse(facing) * head.rotation;
        chestBind = Quaternion.Inverse(facing) * chest.rotation;

        holder = new GameObject("Holder").transform;
        holder.SetParent(transform, false);

        switch (id)
        {
            case "acc_jetpack": BuildJetpack(); break;
            case "acc_wings": BuildWings(new Color(0.97f, 0.97f, 1f), new Color(1f, 0.95f, 0.75f), true); break;
            case "acc_batwings": BuildWings(new Color(0.18f, 0.04f, 0.06f), new Color(0.6f, 0.05f, 0.08f), false); break;
            case "acc_halo": BuildHalo(); break;
            case "acc_crown": BuildCrown(); break;
            case "acc_orbs": BuildOrbs(); break;
            case "acc_scarf": BuildScarf(); break;
        }

        if (id == "acc_jetpack" || id == "acc_wings" || id == "acc_batwings")
        {
            float s = h / 1.8f;
            float depth = BackDepth(player, facing, s);
            float push = depth > 0f ? Mathf.Max(0f, depth - 0.12f * s) : 0f;
            if (push > 0f)
                foreach (Transform c in holder) c.localPosition += Vector3.back * push;
        }
    }

    float BackDepth(GameObject player, Quaternion facing, float s)
    {
        Vector3 fwd = facing * Vector3.forward;
        Vector3 right = facing * Vector3.right;
        Vector3 c = chest.position;
        List<float> samples = new List<float>();
        Mesh baked = new Mesh();
        foreach (SkinnedMeshRenderer r in player.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (r.sharedMesh == null) continue;
            r.BakeMesh(baked, true);
            Matrix4x4 m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
            Vector3[] verts = baked.vertices;
            int step = Mathf.Max(1, verts.Length / 6000);
            for (int i = 0; i < verts.Length; i += step)
            {
                Vector3 o = m.MultiplyPoint3x4(verts[i]) - c;
                if (Mathf.Abs(o.y) > 0.22f * s) continue;
                if (Mathf.Abs(Vector3.Dot(o, right)) > 0.16f * s) continue;
                float d = -Vector3.Dot(o, fwd);
                if (d > 0f) samples.Add(d);
            }
        }
        Destroy(baked);
        if (samples.Count < 10) return 0f;
        samples.Sort();
        return samples[Mathf.Min(samples.Count - 1, Mathf.RoundToInt(samples.Count * 0.97f))];
    }

    public static Vector3 TrueForward(Animator anim, Transform fallback)
    {
        if (anim != null && anim.isHuman)
        {
            Transform l = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform r = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (l == null || r == null)
            {
                l = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                r = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            }
            if (l != null && r != null)
            {
                Vector3 f = Vector3.Cross(r.position - l.position, Vector3.up);
                f.y = 0f;
                if (f.sqrMagnitude > 0.0001f) return f.normalized;
            }
        }
        Transform root = anim != null ? anim.transform : fallback;
        Transform la = FindBone(root, "leftarm") ?? FindBone(root, "leftshoulder") ?? FindBone(root, "leftupleg");
        Transform ra = FindBone(root, "rightarm") ?? FindBone(root, "rightshoulder") ?? FindBone(root, "rightupleg");
        if (la != null && ra != null)
        {
            Vector3 f = Vector3.Cross(ra.position - la.position, Vector3.up);
            f.y = 0f;
            if (f.sqrMagnitude > 0.0001f) return f.normalized;
        }
        Vector3 d = fallback.forward;
        d.y = 0f;
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
    }

    static Transform FindBone(Transform root, string key)
    {
        foreach (Transform c in root.GetComponentsInChildren<Transform>())
        {
            string n = c.name.ToLower();
            if (n.EndsWith(key) || n.EndsWith(":" + key)) return c;
        }
        return null;
    }

    static Material Solid(Color c, float gloss, float metal, Color emission)
    {
        Shader s = Shader.Find("Standard");
        Material m = new Material(s != null ? s : Shader.Find("Diffuse"));
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (emission.maxColorComponent > 0.01f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
        }
        return m;
    }

    GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default(Vector3))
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
        return g;
    }

    void BuildJetpack()
    {
        float s = h / 1.8f;
        Material body = Solid(new Color(0.75f, 0.12f, 0.1f), 0.7f, 0.4f, Color.black);
        Material metal = Solid(new Color(0.55f, 0.58f, 0.62f), 0.8f, 0.9f, Color.black);
        Material dark = Solid(new Color(0.12f, 0.12f, 0.14f), 0.4f, 0.6f, Color.black);
        Material lamp = Solid(new Color(0.2f, 0.9f, 1f), 0.5f, 0f, new Color(0.2f, 0.9f, 1f) * 2f);

        Part(PrimitiveType.Cube, holder, new Vector3(0f, 0f, -0.15f) * s, new Vector3(0.2f, 0.26f, 0.06f) * s, dark);
        flames = new ParticleSystem[2];
        for (int i = 0; i < 2; i++)
        {
            float x = (i == 0 ? -0.075f : 0.075f) * s;
            Part(PrimitiveType.Cylinder, holder, new Vector3(x, 0f, -0.2f * s), new Vector3(0.1f, 0.17f, 0.1f) * s, body);
            Part(PrimitiveType.Sphere, holder, new Vector3(x, 0.17f * s, -0.2f * s), new Vector3(0.1f, 0.08f, 0.1f) * s, body);
            Part(PrimitiveType.Cylinder, holder, new Vector3(x, -0.2f * s, -0.2f * s), new Vector3(0.07f, 0.04f, 0.07f) * s, metal);
            Part(PrimitiveType.Cylinder, holder, new Vector3(x, -0.25f * s, -0.2f * s), new Vector3(0.05f, 0.02f, 0.05f) * s, dark);
            Part(PrimitiveType.Sphere, holder, new Vector3(x, 0.05f * s, -0.255f * s), new Vector3(0.025f, 0.025f, 0.025f) * s, lamp);

            ParticleSystem f = CosmeticFX.Ps(transform, "Jet Flame", CosmeticFX.Mat("dot", true, 2.6f), 300);
            f.transform.SetParent(holder, false);
            f.transform.localPosition = new Vector3(x, -0.27f * s, -0.2f * s);
            f.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ParticleSystem.MainModule m = f.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.08f * s, 0.16f * s);
            ParticleSystem.ShapeModule sh = f.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 6f;
            sh.radius = 0.02f;
            ParticleSystem.EmissionModule em = f.emission;
            em.rateOverTime = 20f;
            ParticleSystem.ColorOverLifetimeModule col = f.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(0.7f, 0.85f, 1f), 0f), new GradientColorKey(new Color(1f, 0.75f, 0.25f), 0.25f), new GradientColorKey(new Color(1f, 0.25f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            CosmeticFX.Size(f, 1f, 0.3f);
            f.Play();
            flames[i] = f;
        }

        smoke = CosmeticFX.Ps(transform, "Jet Smoke", CosmeticFX.Mat("smoke", false), 120);
        smoke.transform.SetParent(holder, false);
        smoke.transform.localPosition = new Vector3(0f, -0.35f * s, -0.2f * s);
        ParticleSystem.MainModule sm = smoke.main;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        sm.startColor = new Color(0.55f, 0.55f, 0.58f, 0.6f);
        ParticleSystem.ShapeModule ss = smoke.shape;
        ss.shapeType = ParticleSystemShapeType.Sphere;
        ss.radius = 0.15f;
        CosmeticFX.Fade(smoke, new Color(1f, 0.7f, 0.4f), new Color(0.5f, 0.5f, 0.55f), 0.7f);
        CosmeticFX.Size(smoke, 0.6f, 2f);
        smoke.Play();

        GameObject lg = new GameObject("Thrust Light");
        lg.transform.SetParent(holder, false);
        lg.transform.localPosition = new Vector3(0f, -0.45f * s, -0.2f * s);
        thrustLight = lg.AddComponent<Light>();
        thrustLight.type = LightType.Point;
        thrustLight.color = new Color(1f, 0.55f, 0.2f);
        thrustLight.range = 3f;
        thrustLight.intensity = 0f;
    }

    void BuildWings(Color main, Color tip, bool angel)
    {
        float s = h / 1.8f;
        Material mat = Solid(main, angel ? 0.3f : 0.5f, 0f, angel ? new Color(0.25f, 0.24f, 0.2f) : new Color(0.15f, 0f, 0.02f));
        Material tipMat = Solid(tip, 0.4f, angel ? 0.1f : 0.3f, angel ? new Color(0.35f, 0.3f, 0.15f) : new Color(0.35f, 0.02f, 0.03f));
        wingL = Wing(-1f, mat, tipMat, s, angel);
        wingR = Wing(1f, mat, tipMat, s, angel);

        feathers = CosmeticFX.Ps(transform, "Feathers", CosmeticFX.Mat(angel ? "petal" : "smoke", false), 60);
        feathers.transform.SetParent(holder, false);
        feathers.transform.localPosition = new Vector3(0f, 0f, -0.25f * s);
        ParticleSystem.MainModule m = feathers.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.startColor = angel ? new Color(1f, 1f, 1f, 0.95f) : new Color(0.2f, 0.05f, 0.05f, 0.8f);
        m.gravityModifier = 0.15f;
        ParticleSystem.ShapeModule sh = feathers.shape;
        sh.radius = 0.4f * s;
        ParticleSystem.RotationOverLifetimeModule rot = feathers.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
        ParticleSystem.NoiseModule nz = feathers.noise;
        nz.enabled = true;
        nz.strength = 0.5f;
        nz.frequency = 1f;
        CosmeticFX.Fade(feathers, Color.white, Color.white);
        feathers.Play();
    }

    Transform Wing(float side, Material mat, Material tipMat, float s, bool angel)
    {
        Transform root = new GameObject(side < 0f ? "Wing L" : "Wing R").transform;
        root.SetParent(holder, false);
        root.localPosition = new Vector3(0.07f * side, 0.06f, -0.16f) * s;

        int n = angel ? 8 : 5;
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)(n - 1);
            GameObject f = new GameObject("Feather");
            f.transform.SetParent(root, false);
            float len = Mathf.Lerp(0.75f, 0.35f, k * k) * s * (angel ? 1f : 1.1f);
            float wid = angel ? 0.13f * s : 0.22f * s;
            f.transform.localRotation = Quaternion.Euler(0f, 0f, side * Mathf.Lerp(25f, -55f, k));
            f.transform.localPosition = new Vector3(side * 0.03f * i * s, -0.02f * i * s, -0.008f * i);
            MeshFilter mf = f.AddComponent<MeshFilter>();
            mf.sharedMesh = FeatherMesh(len, wid, side, angel);
            MeshRenderer mr = f.AddComponent<MeshRenderer>();
            mr.sharedMaterial = k > 0.6f ? tipMat : mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return root;
    }

    static Mesh FeatherMesh(float len, float wid, float side, bool rounded)
    {
        List<Vector3> v = new List<Vector3>();
        int seg = 6;
        for (int i = 0; i <= seg; i++)
        {
            float k = i / (float)seg;
            float w = rounded ? Mathf.Sin(Mathf.Lerp(0.25f, 1f, k) * Mathf.PI * 0.95f) * wid : wid * (1f - k * 0.6f) * (i % 2 == 0 ? 1f : 0.7f);
            v.Add(new Vector3(side * k * len, w * 0.5f, 0f));
            v.Add(new Vector3(side * k * len, -w * 0.5f, 0f));
        }
        List<int> tri = new List<int>();
        for (int i = 0; i < seg; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            tri.AddRange(new[] { a, c, b, b, c, d, a, b, c, b, d, c });
        }
        Mesh m = new Mesh();
        m.SetVertices(v);
        m.SetTriangles(tri, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    void BuildHalo()
    {
        float s = h / 1.8f;
        GameObject g = new GameObject("Halo");
        g.transform.SetParent(holder, false);
        halo = g.AddComponent<LineRenderer>();
        halo.useWorldSpace = false;
        halo.loop = true;
        halo.positionCount = 40;
        for (int i = 0; i < 40; i++)
        {
            float a = i / 40f * Mathf.PI * 2f;
            halo.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.16f * s, 0f, Mathf.Sin(a) * 0.16f * s));
        }
        halo.widthMultiplier = 0.045f * s;
        halo.sharedMaterial = CosmeticFX.Mat("band", true, 3f);
        halo.alignment = LineAlignment.View;
        halo.colorGradient = CosmeticFX.Grad(new Color(1f, 0.92f, 0.55f), new Color(1f, 0.92f, 0.55f), 1f);
        Gradient gg = new Gradient();
        gg.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.9f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.9f, 0.5f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        halo.colorGradient = gg;
        halo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Sparkles(new Color(1f, 0.95f, 0.7f), 0.2f * s, 4f);
    }

    void BuildCrown()
    {
        float s = h / 1.8f;
        Material gold = Solid(new Color(1f, 0.78f, 0.2f), 0.9f, 1f, new Color(0.15f, 0.1f, 0f));
        GameObject c = new GameObject("Crown");
        c.transform.SetParent(holder, false);
        c.AddComponent<MeshFilter>().sharedMesh = CrownMesh(0.1f * s, 0.05f * s, 0.06f * s, 6);
        MeshRenderer mr = c.AddComponent<MeshRenderer>();
        mr.sharedMaterial = gold;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Color[] gems = { new Color(1f, 0.1f, 0.15f), new Color(0.1f, 0.4f, 1f), new Color(0.1f, 0.9f, 0.4f) };
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * Mathf.PI * 2f;
            Color gc = gems[i % gems.Length];
            Part(PrimitiveType.Sphere, c.transform, new Vector3(Mathf.Cos(a) * 0.102f * s, 0.025f * s, Mathf.Sin(a) * 0.102f * s), Vector3.one * 0.022f * s, Solid(gc, 0.95f, 0.2f, gc * 0.6f));
            Part(PrimitiveType.Sphere, c.transform, new Vector3(Mathf.Cos(a + 0.52f) * 0.1f * s, 0.115f * s, Mathf.Sin(a + 0.52f) * 0.1f * s), Vector3.one * 0.016f * s, gold);
        }
        Sparkles(new Color(1f, 0.9f, 0.5f), 0.14f * s, 3f);
    }

    static Mesh CrownMesh(float r, float band, float spike, int points)
    {
        List<Vector3> v = new List<Vector3>();
        List<int> tri = new List<int>();
        int seg = points * 2;
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            float top = band + (i % 2 == 1 ? spike : 0f);
            Vector3 o = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            v.Add(o);
            v.Add(o + Vector3.up * top);
        }
        for (int i = 0; i < seg; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            tri.AddRange(new[] { a, b, c, b, d, c, a, c, b, b, c, d });
        }
        Mesh m = new Mesh();
        m.SetVertices(v);
        m.SetTriangles(tri, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    void BuildOrbs()
    {
        float s = h / 1.8f;
        Color[] cols = { new Color(0.2f, 0.9f, 1f), new Color(1f, 0.3f, 0.85f), new Color(1f, 0.85f, 0.25f) };
        orbs = new Transform[3];
        for (int i = 0; i < 3; i++)
        {
            Transform o = new GameObject("Orb").transform;
            o.SetParent(holder, false);
            Part(PrimitiveType.Sphere, o, Vector3.zero, Vector3.one * 0.07f * s, Solid(cols[i], 0.9f, 0f, cols[i] * 2.5f));
            ParticleSystem g = CosmeticFX.Ps(o, "Glow", CosmeticFX.Mat("dot", true, 2f), 6, false);
            ParticleSystem.MainModule gm = g.main;
            gm.startLifetime = 0.25f;
            gm.startSpeed = 0f;
            gm.startSize = 0.28f * s;
            gm.startColor = new Color(cols[i].r, cols[i].g, cols[i].b, 0.6f);
            ParticleSystem.EmissionModule ge = g.emission;
            ge.rateOverTime = 20f;
            g.Play();
            TrailRenderer tr = CosmeticFX.Ribbon(o, "Orb Trail", Vector3.zero, 0.35f, 0.06f * s, CosmeticFX.Grad(cols[i], cols[i], 0.8f), true, 2f);
            tr.minVertexDistance = 0.02f;
            orbs[i] = o;
        }
    }

    void BuildScarf()
    {
        float s = h / 1.8f;
        Material ring = Solid(new Color(0.85f, 0.1f, 0.12f), 0.3f, 0f, Color.black);
        GameObject wrap = Part(PrimitiveType.Cylinder, holder, Vector3.zero, new Vector3(0.17f, 0.03f, 0.15f) * s, ring);
        wrap.name = "Scarf Wrap";
        GameObject g = new GameObject("Scarf Tail");
        g.transform.SetParent(transform, false);
        scarf = g.AddComponent<LineRenderer>();
        scarf.useWorldSpace = true;
        scarf.positionCount = 12;
        scarf.widthMultiplier = 0.11f * s;
        scarf.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.55f));
        scarf.sharedMaterial = CosmeticFX.Mat("square", false);
        Gradient sg = new Gradient();
        sg.SetKeys(new[] { new GradientColorKey(new Color(0.85f, 0.1f, 0.12f), 0f), new GradientColorKey(new Color(0.6f, 0.05f, 0.08f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        scarf.colorGradient = sg;
        scarf.alignment = LineAlignment.View;
        scarf.numCornerVertices = 2;
        scarf.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        scarfPts = new Vector3[12];
        scarfPrev = new Vector3[12];
        Vector3 start = neck.position;
        for (int i = 0; i < 12; i++)
        {
            scarfPts[i] = start - TrueForward(model.GetComponent<Animator>(), model) * 0.05f * i * s - Vector3.up * 0.04f * i * s;
            scarfPrev[i] = scarfPts[i];
        }
    }

    void Sparkles(Color c, float radius, float rate)
    {
        sparkle = CosmeticFX.Ps(transform, "Sparkle", CosmeticFX.Mat("star", true, 2.5f), 40);
        sparkle.transform.SetParent(holder, false);
        ParticleSystem.MainModule m = sparkle.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        m.startSpeed = 0.05f;
        m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        m.startColor = c;
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
        m.simulationSpace = ParticleSystemSimulationSpace.Local;
        ParticleSystem.ShapeModule sh = sparkle.shape;
        sh.radius = radius;
        ParticleSystem.EmissionModule em = sparkle.emission;
        em.rateOverTime = rate;
        CosmeticFX.Fade(sparkle, Color.white, c);
        CosmeticFX.Size(sparkle, 1f, 0f);
        sparkle.Play();
    }

    void LateUpdate()
    {
        if (holder == null) return;
        float dt = Time.deltaTime;
        t += dt;
        float s = h / 1.8f;

        bool grounded = true;
        float vy = 0f;
        if (pc != null && pc.Body != null)
        {
            grounded = pc.Body.isGrounded;
            vy = pc.VerticalVelocity;
        }
        bool jumped = wasGrounded && !grounded && vy > 1f;
        wasGrounded = grounded;

        Quaternion headFrame = head.rotation * Quaternion.Inverse(headBind);
        Quaternion chestFrame = chest.rotation * Quaternion.Inverse(chestBind);

        switch (id)
        {
            case "acc_jetpack":
            {
                holder.SetPositionAndRotation(chest.position, chestFrame);
                float target = !grounded && vy > 0.5f ? 1f : 0f;
                if (jumped) target = 1.6f;
                thrust = Mathf.MoveTowards(thrust, target, dt * (target > thrust ? 12f : 4f));
                foreach (ParticleSystem f in flames)
                {
                    ParticleSystem.EmissionModule em = f.emission;
                    em.rateOverTime = Mathf.Lerp(18f, 220f, Mathf.Clamp01(thrust));
                    ParticleSystem.MainModule m = f.main;
                    m.startSpeed = new ParticleSystem.MinMaxCurve(Mathf.Lerp(1.5f, 6f, thrust), Mathf.Lerp(3f, 11f, thrust));
                    m.startSize = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.05f, 0.14f, thrust) * s, Mathf.Lerp(0.1f, 0.26f, thrust) * s);
                    if (jumped) f.Emit(30);
                }
                if (jumped && smoke != null) smoke.Emit(18);
                ParticleSystem.EmissionModule se = smoke.emission;
                se.rateOverTime = thrust > 0.5f ? 25f : 0f;
                if (thrustLight != null) thrustLight.intensity = thrust * (2.2f + Mathf.PerlinNoise(t * 20f, 0f));
                break;
            }
            case "acc_wings":
            case "acc_batwings":
            {
                holder.SetPositionAndRotation(chest.position, chestFrame);
                bool air = !grounded;
                float freq = air ? (vy > 0f ? 14f : 8f) : 1.8f;
                float amp = air ? 38f : 6f;
                float fold = air ? 15f : 55f;
                float flap = Mathf.Sin(t * freq) * amp + (air ? 10f : 0f);
                if (wingL != null) wingL.localRotation = Quaternion.Slerp(wingL.localRotation, Quaternion.Euler(0f, -fold, -flap), 1f - Mathf.Exp(-dt * 14f));
                if (wingR != null) wingR.localRotation = Quaternion.Slerp(wingR.localRotation, Quaternion.Euler(0f, fold, flap), 1f - Mathf.Exp(-dt * 14f));
                if (jumped && feathers != null) feathers.Emit(id == "acc_wings" ? 10 : 6);
                break;
            }
            case "acc_halo":
            {
                Vector3 p = head.position + Vector3.up * (headTop + 0.16f * s + Mathf.Sin(t * 2f) * 0.02f * s);
                holder.SetPositionAndRotation(p, Quaternion.Euler(0f, t * 40f, 0f) * Quaternion.Euler(8f, 0f, 0f));
                break;
            }
            case "acc_crown":
            {
                Vector3 p = head.position + Vector3.up * (headTop + 0.2f * s + Mathf.Sin(t * 1.8f) * 0.03f * s);
                holder.SetPositionAndRotation(p, Quaternion.Euler(0f, t * 35f, 0f) * Quaternion.Euler(Mathf.Sin(t * 1.3f) * 6f, 0f, Mathf.Cos(t * 1.1f) * 6f));
                break;
            }
            case "acc_orbs":
            {
                holder.SetPositionAndRotation(chest.position, Quaternion.identity);
                float speed = grounded ? 1.6f : 4f;
                for (int i = 0; i < orbs.Length; i++)
                {
                    float a = t * speed + i * Mathf.PI * 2f / 3f;
                    orbs[i].localPosition = new Vector3(Mathf.Cos(a) * 0.55f * s, Mathf.Sin(a * 2f + i) * 0.25f * s, Mathf.Sin(a) * 0.55f * s);
                }
                break;
            }
            case "acc_scarf":
                holder.SetPositionAndRotation(neck.position + headFrame * new Vector3(0f, 0.02f, 0f) * s, chestFrame);
                SimScarf(dt, s, chestFrame);
                break;
        }
    }

    void SimScarf(float dt, float s, Quaternion frame)
    {
        if (scarf == null || dt <= 0f) return;
        float seg = 0.055f * s;
        Vector3 back = frame * Vector3.back;
        Vector3 anchor = neck.position + back * 0.08f * s;
        scarfPts[0] = anchor;
        Vector3 wind = new Vector3(Mathf.Sin(t * 1.3f), 0f, Mathf.Cos(t * 0.9f)) * 0.6f;
        for (int i = 1; i < scarfPts.Length; i++)
        {
            Vector3 cur = scarfPts[i];
            Vector3 vel = (cur - scarfPrev[i]) * 0.94f;
            scarfPrev[i] = cur;
            Vector3 flutter = frame * Vector3.right * Mathf.Sin(t * 9f + i * 0.8f) * 0.25f * i / scarfPts.Length;
            scarfPts[i] = cur + vel + (Vector3.down * 4f + wind + flutter) * dt * dt;
        }
        for (int it = 0; it < 4; it++)
        {
            scarfPts[0] = anchor;
            for (int i = 1; i < scarfPts.Length; i++)
            {
                Vector3 d = scarfPts[i] - scarfPts[i - 1];
                float len = d.magnitude;
                if (len > 0.0001f) scarfPts[i] = scarfPts[i - 1] + d / len * seg;
            }
        }
        scarf.SetPositions(scarfPts);
    }
}
