using UnityEngine;

public static class HeroProps
{
    static Shader lit;
    static Texture2D noteTex, dotTex, cheeseTex;

    public static Shader Lit()
    {
        if (lit != null) return lit;
        GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lit = probe.GetComponent<Renderer>().sharedMaterial.shader;
        Object.DestroyImmediate(probe);
        return lit;
    }

    public static Material Solid(Color c, float gloss)
    {
        Material m = new Material(Lit());
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        return m;
    }

    public static Material Unlit(Color c)
    {
        Material m = new Material(Shader.Find("Sprites/Default"));
        m.color = c;
        return m;
    }

    public static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 euler, Vector3 scale, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localEulerAngles = euler;
        g.transform.localScale = scale;
        Renderer r = g.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    public static Transform Glow(Transform parent, Color c, float size)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.name = "Glow";
        q.transform.SetParent(parent, false);
        q.transform.localScale = Vector3.one * size;
        Renderer r = q.GetComponent<Renderer>();
        Material m = SkyFX.Fire(false);
        m.color = c;
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return q.transform;
    }

    public static Transform Cigar(Transform parent, out Renderer ember, out Transform glow)
    {
        Transform root = new GameObject("Cigar").transform;
        root.SetParent(parent, false);
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0f, 0.065f), new Vector3(90f, 0f, 0f), new Vector3(0.024f, 0.065f, 0.024f), Solid(new Color(0.36f, 0.2f, 0.1f), 0.15f));
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0f, 0.03f), new Vector3(90f, 0f, 0f), new Vector3(0.026f, 0.008f, 0.026f), Solid(new Color(0.95f, 0.72f, 0.2f), 0.7f));
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0f, 0.128f), new Vector3(90f, 0f, 0f), new Vector3(0.0235f, 0.004f, 0.0235f), Solid(new Color(0.55f, 0.55f, 0.52f), 0.05f));
        ember = Part(PrimitiveType.Sphere, root, new Vector3(0f, 0f, 0.132f), Vector3.zero, new Vector3(0.02f, 0.02f, 0.008f), Unlit(new Color(1f, 0.35f, 0.08f))).GetComponent<Renderer>();
        glow = Glow(root, new Color(1f, 0.4f, 0.1f, 0.8f), 0.07f);
        glow.localPosition = new Vector3(0f, 0f, 0.135f);
        return root;
    }

    public static Transform Bottle(Transform parent)
    {
        Transform root = new GameObject("Bottle").transform;
        root.SetParent(parent, false);
        Part(PrimitiveType.Cylinder, root, Vector3.zero, Vector3.zero, new Vector3(0.065f, 0.085f, 0.065f), Solid(new Color(0.3f, 0.72f, 1f), 0.9f));
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, -0.01f, 0f), Vector3.zero, new Vector3(0.068f, 0.025f, 0.068f), Solid(new Color(1f, 0.45f, 0.25f), 0.3f));
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.095f, 0f), Vector3.zero, new Vector3(0.04f, 0.012f, 0.04f), Solid(new Color(0.3f, 0.72f, 1f), 0.9f));
        Part(PrimitiveType.Cylinder, root, new Vector3(0f, 0.115f, 0f), Vector3.zero, new Vector3(0.032f, 0.012f, 0.032f), Solid(Color.white, 0.4f));
        return root;
    }

    public static Transform Cheese(Transform parent)
    {
        Transform root = new GameObject("Cheese").transform;
        root.SetParent(parent, false);
        GameObject g = new GameObject("Wedge");
        g.transform.SetParent(root, false);
        g.AddComponent<MeshFilter>().sharedMesh = WedgeMesh(0.13f, 0.12f, 0.055f);
        MeshRenderer r = g.AddComponent<MeshRenderer>();
        Material m = Solid(Color.white, 0.35f);
        m.mainTexture = CheeseTex();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return root;
    }

    public static Transform Orb(Transform parent, out Transform glow, out Light light)
    {
        Transform root = new GameObject("Orb").transform;
        root.SetParent(parent, false);
        Part(PrimitiveType.Sphere, root, Vector3.zero, Vector3.zero, Vector3.one * 0.06f, Unlit(new Color(0.85f, 1f, 0.8f)));
        Part(PrimitiveType.Sphere, root, Vector3.zero, Vector3.zero, Vector3.one * 0.1f, Unlit(new Color(0.3f, 1f, 0.45f, 0.35f)));
        glow = Glow(root, new Color(0.35f, 1f, 0.5f, 0.9f), 0.4f);
        GameObject lg = new GameObject("OrbLight");
        lg.transform.SetParent(root, false);
        light = lg.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.45f, 1f, 0.55f);
        light.range = 2.5f;
        light.intensity = 1.4f;
        light.shadows = LightShadows.None;
        return root;
    }

    static Mesh WedgeMesh(float w, float d, float h)
    {
        Vector3 a = new Vector3(-w * 0.5f, 0f, -d * 0.4f);
        Vector3 b = new Vector3(w * 0.5f, 0f, -d * 0.4f);
        Vector3 c = new Vector3(0f, 0f, d * 0.6f);
        Vector3 up = Vector3.up * h;
        Vector3[] v =
        {
            a + up, c + up, b + up,
            a, b, c,
            a, a + up, b + up, b,
            b, b + up, c + up, c,
            c, c + up, a + up, a
        };
        int[] tri =
        {
            0, 1, 2, 3, 4, 5,
            6, 7, 8, 6, 8, 9,
            10, 11, 12, 10, 12, 13,
            14, 15, 16, 14, 16, 17
        };
        Vector2[] uv = new Vector2[v.Length];
        for (int i = 0; i < v.Length; i++) uv[i] = new Vector2(v[i].x * 7f + v[i].y * 5f, v[i].z * 7f + v[i].y * 3f);
        Mesh m = new Mesh();
        m.name = "CheeseWedge";
        m.vertices = v;
        m.triangles = tri;
        m.uv = uv;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Texture2D CheeseTex()
    {
        if (cheeseTex != null) return cheeseTex;
        int n = 128;
        cheeseTex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        cheeseTex.wrapMode = TextureWrapMode.Repeat;
        Color baseC = new Color(1f, 0.82f, 0.25f);
        Color hole = new Color(0.82f, 0.56f, 0.1f);
        Color[] px = new Color[n * n];
        for (int i = 0; i < px.Length; i++) px[i] = baseC;
        System.Random rnd = new System.Random(7);
        for (int k = 0; k < 14; k++)
        {
            float cx = rnd.Next(n), cy = rnd.Next(n), r = 4 + rnd.Next(9);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs(x - cx), dy = Mathf.Abs(y - cy);
                    dx = Mathf.Min(dx, n - dx);
                    dy = Mathf.Min(dy, n - dy);
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                    if (d < 1f) px[y * n + x] = Color.Lerp(hole * 0.85f, hole, d);
                    else if (d < 1.2f) px[y * n + x] = Color.Lerp(px[y * n + x], new Color(1f, 0.9f, 0.45f), 1.2f - d);
                }
        }
        cheeseTex.SetPixels(px);
        cheeseTex.Apply();
        return cheeseTex;
    }

    public static Texture2D NoteTex()
    {
        if (noteTex != null) return noteTex;
        int n = 64;
        noteTex = new Texture2D(n, n, TextureFormat.RGBA32, true);
        noteTex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float a = 0f;
                float ex = (x - 22f) / 11f, ey = (y - 15f) / 8f;
                float rx = ex * 0.9f + ey * 0.45f, ry = -ex * 0.45f + ey * 0.9f;
                if (rx * rx + ry * ry < 1f) a = 1f;
                if (x >= 30 && x <= 34 && y >= 16 && y <= 56) a = 1f;
                float fy = 56f - (x - 34f) * 0.9f;
                if (x > 34 && x < 48 && y <= fy && y >= fy - 7f - (x - 34f) * 0.35f) a = 1f;
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        noteTex.SetPixels(px);
        noteTex.Apply();
        return noteTex;
    }

    public static Texture2D DotTex()
    {
        if (dotTex != null) return dotTex;
        int n = 16;
        dotTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 4f));
            }
        dotTex.SetPixels(px);
        dotTex.Apply();
        return dotTex;
    }

    public static ParticleSystem Emitter(Transform parent, string name, Material m, int max, bool unscaled, float gravity)
    {
        ParticleSystem ps = SkyFX.PS(parent, name, m, max);
        var main = ps.main;
        main.loop = true;
        main.useUnscaledTime = unscaled;
        main.gravityModifier = gravity;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.01f;
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.maxParticleSize = 1f;
        ps.Play();
        return ps;
    }

    public static ParticleSystem Smoke(Transform parent, float s, bool unscaled)
    {
        ParticleSystem ps = Emitter(parent, "Smoke", SkyFX.Smoke(), 160, unscaled, -0.025f);
        SkyFX.Life(ps, 1.8f, 3f);
        SkyFX.Size(ps, 0.05f * s, 0.09f * s, 1f, 4.5f);
        SkyFX.Speed(ps, 0.12f * s, 0.32f * s);
        SkyFX.Turb(ps, 0.12f * s, 0.9f);
        SkyFX.Damp(ps, 0.05f, 0.08f);
        SkyFX.Colors(ps, new[] { new Color(0.85f, 0.85f, 0.88f), new Color(0.6f, 0.62f, 0.66f) }, new[] { 0f, 1f }, new[] { 0f, 0.55f, 0f }, new[] { 0f, 0.12f, 1f });
        return ps;
    }

    public static ParticleSystem Notes(Transform parent, float s, bool unscaled)
    {
        Material m = SkyFX.Fire(false);
        m.mainTexture = NoteTex();
        ParticleSystem ps = Emitter(parent, "Notes", m, 40, unscaled, -0.04f);
        var main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
        SkyFX.Life(ps, 1.4f, 2.1f);
        SkyFX.Size(ps, 0.1f * s, 0.15f * s, 0.6f, 1f);
        SkyFX.Speed(ps, 0.25f * s, 0.45f * s);
        SkyFX.Turb(ps, 0.2f * s, 0.6f);
        SkyFX.Colors(ps, new[] { new Color(1f, 0.85f, 0.3f), new Color(1f, 0.4f, 0.8f), new Color(0.4f, 0.8f, 1f) }, new[] { 0f, 0.5f, 1f }, new[] { 0f, 1f, 1f, 0f }, new[] { 0f, 0.12f, 0.7f, 1f });
        return ps;
    }

    public static ParticleSystem Sparkles(Transform parent, float s, bool unscaled, Color c)
    {
        ParticleSystem ps = Emitter(parent, "Sparkles", SkyFX.Fire(false), 120, unscaled, -0.02f);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.06f * s;
        SkyFX.Life(ps, 0.5f, 1.1f);
        SkyFX.Size(ps, 0.02f * s, 0.045f * s, 1f, 0f);
        SkyFX.Speed(ps, 0.15f * s, 0.6f * s);
        SkyFX.Damp(ps, 0.05f, 0.1f);
        SkyFX.Colors(ps, new[] { Color.white, c }, new[] { 0f, 0.4f }, new[] { 1f, 1f, 0f }, new[] { 0f, 0.6f, 1f });
        return ps;
    }

    public static ParticleSystem Drops(Transform parent, float s, bool unscaled, Color c, float gravity)
    {
        Material m = Unlit(Color.white);
        m.mainTexture = DotTex();
        ParticleSystem ps = Emitter(parent, "Drops", m, 60, unscaled, gravity);
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.03f * s;
        SkyFX.Life(ps, 0.6f, 1f);
        SkyFX.Size(ps, 0.014f * s, 0.026f * s, 1f, 0.7f);
        SkyFX.Speed(ps, 0.25f * s, 0.55f * s);
        SkyFX.Colors(ps, new[] { c, c }, new[] { 0f, 1f }, new[] { 1f, 1f, 0f }, new[] { 0f, 0.7f, 1f });
        return ps;
    }
}
