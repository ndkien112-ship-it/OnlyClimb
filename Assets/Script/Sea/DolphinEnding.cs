using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

public class DolphinEnding : MonoBehaviour
{
    public float islandDistance = 520f;
    public float islandRadius = 110f;
    public float swimSpeed = 26f;
    public float boostSpeed = 42f;
    public float turnRate = 80f;

    HermitKing king;
    ShipGraveyard yard;
    PlayerController player;
    Camera cine;
    Font font;
    Material mat, glow;
    Texture2D soft, arrowTex;
    Transform island, dolphin, tail, flukes, spout, doorPivot, beacon, glowRoot;
    Collider doorBlock;
    Light doorLight;
    Vector3 islandCenter, toIsland, landWorld, doorWorld, hover;
    Vector2 pitC;
    float seaY, swimLimit, bars, flash, lineT, lineAlpha, wag, speed, yaw, bank, leapT, leapGap, bob;
    public static bool InEnding;
    public static bool DebugSkip;
    string line, prompt, hudHint;
    bool islandUp, hovering, riding, exploring, ended, mounted;
    Vector3 pos;
    ParticleSystem wake;
    class Obs { public Vector3 p, b, perp; public float r, amp, spd, ph; public bool mine; public Transform tr; }
    List<Vector4> rips = new List<Vector4>();
    Vector3 ripPerp;
    float fogDen0, fogEnd0;
    bool fogSaved;
    List<Obs> obs = new List<Obs>();
    class Spit { public Transform tr; public Vector3 a, b; public float t, T, h; public LineRenderer ring; }
    class Puddle { public Transform tr; public Vector3 p; public float life; public LineRenderer ring; }
    List<Spit> spits = new List<Spit>();
    List<Puddle> puddles = new List<Puddle>();
    float spitCd = 2f;
    bool pitShadowOff;
    Vector3 playerScale0 = Vector3.one;
    static readonly Color Venom = new Color(0.5f, 1f, 0.2f, 0.85f);
    Transform obsRoot;
    SeaSerpent serp;
    bool caught;
    float serpDist = 999f, hitT, rideT;
    Color flashCol = Color.white;
    bool prepared;
    Vector3 spotCache, homeHover;
    string title, subtitle;
    float titleAlpha;
    bool introBars;
    const float PitTop = 5f;
    const float PitDepth = 3.2f;

    static readonly Color Brass = new Color(0.86f, 0.66f, 0.3f, 1f);
    static readonly Color PanelCol = new Color(0.03f, 0.07f, 0.1f, 0.86f);
    static readonly Color Concrete = new Color(0.5f, 0.5f, 0.47f);
    static readonly Color Dark = new Color(0.12f, 0.12f, 0.13f);

    static float Ss(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    static float Snap(float v)
    {
        return Mathf.Round(v / 2f) * 2f;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    float Hgt(float x, float z)
    {
        float d = Mathf.Sqrt(x * x + z * z);
        float u = d / islandRadius;
        if (u > 1.5f) return -6f;
        float k = Ss(0.3f, 1.05f, u);
        float n = Mathf.PerlinNoise(x * 0.035f + 11f, z * 0.035f + 5f) - 0.5f;
        float n2 = Mathf.PerlinNoise(x * 0.09f + 3f, z * 0.09f + 9f) - 0.5f;
        float h = Mathf.Lerp(5.2f, -5.5f, k) + (n * 5f + n2 * 1.8f) * (1f - k);
        float dp = Mathf.Sqrt((x - pitC.x) * (x - pitC.x) + (z - pitC.y) * (z - pitC.y));
        return Mathf.Lerp(PitTop, h, Ss(12f, 22f, dp));
    }

    float ShoreRadius(Vector2 dir)
    {
        for (float r = islandRadius * 1.4f; r > 0f; r -= 0.5f)
            if (Hgt(dir.x * r, dir.y * r) > 0.2f) return r;
        return 0f;
    }

    void Play(string clip, float vol, float pitch)
    {
        AudioClip c = SoundBank.Load(clip);
        if (c == null) return;
        GameObject g = new GameObject("Ending Sfx");
        AudioSource a = g.AddComponent<AudioSource>();
        a.spatialBlend = 0f;
        a.pitch = pitch;
        a.volume = vol;
        a.clip = c;
        a.Play();
        Destroy(g, c.length / Mathf.Max(0.1f, pitch) + 0.2f);
    }

    void Chirp()
    {
        Play("idle_whistle", 0.55f, Random.Range(1.5f, 2.1f));
    }

    Camera NewCam()
    {
        GameObject g = new GameObject("Ending Cam");
        Camera c = g.AddComponent<Camera>();
        Camera m = Camera.main;
        if (m != null)
        {
            c.CopyFrom(m);
            g.transform.position = m.transform.position;
            g.transform.rotation = m.transform.rotation;
        }
        c.depth = 60f;
        c.farClipPlane = 6000f;
        c.fieldOfView = 55f;
        return c;
    }

    IEnumerator GiveBack(float time)
    {
        Camera main = Camera.main;
        if (cine == null) yield break;
        Vector3 p0 = cine.transform.position;
        Quaternion r0 = cine.transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time)
        {
            if (main != null)
            {
                float s = Mathf.SmoothStep(0f, 1f, t);
                cine.transform.position = Vector3.Lerp(p0, main.transform.position, s);
                cine.transform.rotation = Quaternion.Slerp(r0, main.transform.rotation, s);
            }
            yield return null;
        }
        Destroy(cine.gameObject);
        cine = null;
    }

    IEnumerator Say(string text, float hold)
    {
        line = text;
        lineT = 0f;
        lineAlpha = 1f;
        Chirp();
        float dur = text.Length / 38f;
        while (lineT < dur + hold)
        {
            lineT += Time.deltaTime;
            yield return null;
        }
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
        {
            lineAlpha = 1f - t;
            yield return null;
        }
        line = null;
    }

    void NoShadow(GameObject g)
    {
        MeshRenderer r = g.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    GameObject Part(string name, Mesh m, Material mt, Transform parent, bool collide)
    {
        GameObject g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(parent, false);
        g.GetComponent<MeshFilter>().sharedMesh = m;
        g.GetComponent<MeshRenderer>().sharedMaterial = mt;
        if (collide) g.AddComponent<MeshCollider>().sharedMesh = m;
        return g;
    }

    BoxCollider Block(Transform parent, Vector3 min, Vector3 max)
    {
        GameObject g = new GameObject("Bunker Wall");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = (min + max) * 0.5f;
        BoxCollider b = g.AddComponent<BoxCollider>();
        b.size = max - min;
        return b;
    }

    Texture2D SoftTexture()
    {
        int n = 64;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
                a = a * a * (3f - 2f * a);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    Texture2D ArrowTexture()
    {
        int n = 64;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n;
                float w = (1f - v) * 0.9f;
                bool head = v > 0.45f && Mathf.Abs(u) < (1f - v) * 1.6f;
                bool shaft = v <= 0.45f && v > 0.08f && Mathf.Abs(u) < 0.18f;
                px[y * n + x] = head || shaft ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0f);
                if (w < 0f) px[y * n + x] = new Color(1f, 1f, 1f, 0f);
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    ParticleSystem Foam(string name, Transform parent, Vector3 local, float rate, float spd, Vector2 size, float life, float cone, float rad, Color col, bool world)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = local;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = life;
        main.startSpeed = spd;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = col;
        main.gravityModifier = 0.3f;
        main.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = rate;
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = cone;
        sh.radius = rad;
        ParticleSystem.ColorOverLifetimeModule cl = ps.colorOverLifetime;
        cl.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        cl.color = gr;
        Material mm = new Material(Shader.Find("Sprites/Default"));
        mm.mainTexture = soft;
        mm.renderQueue = 3100;
        g.GetComponent<ParticleSystemRenderer>().sharedMaterial = mm;
        g.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        return ps;
    }

    Vector3[] RingAt(float z, float rx, float ry, float yc, int seg)
    {
        Vector3[] r = new Vector3[seg];
        for (int k = 0; k < seg; k++)
        {
            float a = k / (float)seg * Mathf.PI * 2f;
            r[k] = new Vector3(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry + yc, z);
        }
        return r;
    }

    Color DolphinColor(int ring, int k, int seg)
    {
        float a = (k + 0.5f) / seg * Mathf.PI * 2f;
        float s = Mathf.Sin(a);
        Color back = new Color(0.3f, 0.46f, 0.62f) * (0.92f + 0.08f * Mathf.Sin(ring * 1.7f));
        Color belly = new Color(0.9f, 0.94f, 0.96f);
        back.a = 1f;
        return Color.Lerp(belly, back, Mathf.Clamp01((s + 0.3f) / 0.7f));
    }

    void BuildDolphin()
    {
        GameObject root = new GameObject("Dolphin");
        dolphin = root.transform;
        int seg = 12;
        float[] bz = { -0.4f, 0.1f, 0.7f, 1.2f, 1.6f, 1.95f, 2.3f };
        float[] br = { 0.4f, 0.55f, 0.57f, 0.47f, 0.3f, 0.15f, 0.04f };
        Vector3[][] body = new Vector3[bz.Length][];
        for (int i = 0; i < bz.Length; i++) body[i] = RingAt(bz[i], br[i], br[i] * 0.95f, 0f, seg);
        SeaMesh bm = new SeaMesh();
        bm.Loft(body, (r, k) => DolphinColor(r, k, seg), false, true);
        Color fin = new Color(0.22f, 0.36f, 0.5f);
        bm.Fin(new Vector3(0f, 0.52f, -0.35f), new Vector3(0f, 0.55f, 0.25f), new Vector3(0f, 1.18f, -0.65f), 0.035f, Vector3.right, fin);
        for (int s = -1; s <= 1; s += 2)
        {
            bm.Fin(new Vector3(s * 0.46f, -0.25f, 1.15f), new Vector3(s * 0.42f, -0.2f, 0.7f), new Vector3(s * 1.15f, -0.7f, 0.45f), 0.035f, Vector3.up, fin);
            bm.Blob(new Vector3(s * 0.3f, 0.14f, 1.38f), new Vector3(0.05f, 0.05f, 0.05f), Color.black, Color.black, 6, 4);
        }
        Part("Body", bm.Build("Dolphin Body"), mat, dolphin, false);

        GameObject tg = new GameObject("Tail");
        tg.transform.SetParent(dolphin, false);
        tg.transform.localPosition = new Vector3(0f, 0f, -0.4f);
        tail = tg.transform;
        float[] tz = { 0f, -0.5f, -1.1f, -1.7f, -2.1f };
        float[] tr = { 0.4f, 0.3f, 0.18f, 0.1f, 0.05f };
        Vector3[][] tr2 = new Vector3[tz.Length][];
        for (int i = 0; i < tz.Length; i++) tr2[i] = RingAt(tz[i], tr[i], tr[i] * 0.9f, 0f, seg);
        SeaMesh tm = new SeaMesh();
        tm.Loft(tr2, (r, k) => DolphinColor(r + 3, k, seg), false, true);
        Part("Tail Mesh", tm.Build("Dolphin Tail"), mat, tail, false);

        GameObject fg = new GameObject("Flukes");
        fg.transform.SetParent(tail, false);
        fg.transform.localPosition = new Vector3(0f, 0f, -2.05f);
        flukes = fg.transform;
        SeaMesh fm = new SeaMesh();
        for (int s = -1; s <= 1; s += 2)
            fm.Fin(new Vector3(s * 0.06f, 0f, 0.3f), new Vector3(s * 0.06f, 0f, -0.1f), new Vector3(s * 1.05f, 0.04f, -0.55f), 0.03f, Vector3.up, fin);
        Part("Fluke Mesh", fm.Build("Dolphin Flukes"), mat, flukes, false);
        root.SetActive(false);
    }

    void BuildSpout(Vector3 basePos, float height)
    {
        GameObject g = new GameObject("Water Spout");
        g.transform.position = basePos;
        spout = g.transform;
        int rings = 14, seg = 16;
        Vector3[][] outer = new Vector3[rings + 1][];
        Vector3[][] inner = new Vector3[rings + 1][];
        for (int i = 0; i <= rings; i++)
        {
            float k = i / (float)rings;
            float ro = Mathf.Lerp(4.2f, 1.7f, k) + 0.25f * Mathf.Sin(k * 20f);
            float ri = ro * 0.55f;
            outer[i] = RingAt(0f, ro, ro, 0f, seg);
            inner[i] = RingAt(0f, ri, ri, 0f, seg);
            for (int j = 0; j < seg; j++)
            {
                outer[i][j] = new Vector3(outer[i][j].x, k * height, outer[i][j].y);
                inner[i][j] = new Vector3(inner[i][j].x, k * height, inner[i][j].y);
            }
        }
        SeaMesh sm = new SeaMesh();
        sm.Loft(outer, (r, k) => new Color(0.55f, 0.85f, 1f, 0.3f), false, false);
        sm.Loft(inner, (r, k) => new Color(0.9f, 1f, 1f, 0.45f), false, false);
        Part("Spout Mesh", sm.Build("Spout"), glow, spout, false);
        g.transform.localScale = new Vector3(1f, 0.01f, 1f);
    }

    void BuildIsland(Vector3 landDirWorld)
    {
        GameObject root = new GameObject("Mystery Island");
        island = root.transform;
        root.transform.position = new Vector3(islandCenter.x, seaY - 11f, islandCenter.z);
        Vector2 dirIn = new Vector2(landDirWorld.x, landDirWorld.z).normalized;
        Vector2 perp = new Vector2(-dirIn.y, dirIn.x);
        Vector2 pc = -dirIn * (islandRadius * 0.5f) + perp * (islandRadius * 0.32f);
        pitC = new Vector2(Snap(pc.x), Snap(pc.y));
        float floorY = PitTop - PitDepth;

        SeaMesh gm = new SeaMesh();
        float cs = 2f;
        int n = Mathf.CeilToInt(islandRadius * 1.2f / cs);
        for (int i = -n; i < n; i++)
            for (int j = -n; j < n; j++)
            {
                float x0 = i * cs, x1 = x0 + cs, z0 = j * cs, z1 = z0 + cs;
                float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
                if (cx > pitC.x - 2f && cx < pitC.x + 2f && cz > pitC.y - 4f && cz < pitC.y + 4f) continue;
                float h00 = Hgt(x0, z0), h10 = Hgt(x1, z0), h11 = Hgt(x1, z1), h01 = Hgt(x0, z1);
                float mx = Mathf.Max(Mathf.Max(h00, h10), Mathf.Max(h11, h01));
                if (mx < -5f) continue;
                float avg = (h00 + h10 + h11 + h01) * 0.25f;
                Color col;
                if (Mathf.Abs(cx - pitC.x) < 5f && Mathf.Abs(cz - pitC.y) < 7f) col = Concrete * (0.92f + 0.1f * Mathf.PerlinNoise(cx, cz));
                else if (avg < 1.7f) col = new Color(0.8f, 0.72f, 0.52f) * (0.94f + 0.08f * Mathf.PerlinNoise(cx * 0.5f, cz * 0.5f));
                else col = Color.Lerp(new Color(0.84f, 0.76f, 0.56f), new Color(0.46f, 0.55f, 0.27f), Mathf.PerlinNoise(cx * 0.09f + 4f, cz * 0.09f));
                col.a = 1f;
                gm.Quad(new Vector3(x0, h00, z0), new Vector3(x0, h01, z1), new Vector3(x1, h11, z1), new Vector3(x1, h10, z0), col);
            }
        Part("Ground", gm.Build("Island Ground"), mat, island, true);

        SeaMesh bm = new SeaMesh();
        SeaMesh lm = new SeaMesh();
        float px = pitC.x, pz = pitC.y;
        Color wall = Concrete * 0.85f;
        Vector3 w0 = new Vector3(px - 2.5f, floorY - 0.5f, pz - 4.2f), w1 = new Vector3(px - 2f, PitTop + 0.35f, pz + 4.5f);
        bm.Box(w0, w1, wall, Concrete);
        Block(island, w0, w1);
        w0 = new Vector3(px + 2f, floorY - 0.5f, pz - 4.2f);
        w1 = new Vector3(px + 2.5f, PitTop + 0.35f, pz + 4.5f);
        bm.Box(w0, w1, wall, Concrete);
        Block(island, w0, w1);
        w0 = new Vector3(px - 2f, floorY - 0.6f, pz - 4.2f);
        w1 = new Vector3(px + 2f, floorY, pz + 4.5f);
        bm.Box(w0, w1, Concrete * 0.7f, Concrete * 0.75f);
        Block(island, w0, w1);
        w0 = new Vector3(px - 2f, floorY, pz + 4f);
        w1 = new Vector3(px - 1.2f, PitTop + 0.35f, pz + 4.5f);
        bm.Box(w0, w1, wall, Concrete);
        Block(island, w0, w1);
        w0 = new Vector3(px + 1.2f, floorY, pz + 4f);
        w1 = new Vector3(px + 2f, PitTop + 0.35f, pz + 4.5f);
        bm.Box(w0, w1, wall, Concrete);
        Block(island, w0, w1);
        w0 = new Vector3(px - 1.2f, floorY + 2.6f, pz + 4f);
        w1 = new Vector3(px + 1.2f, PitTop + 0.35f, pz + 4.5f);
        bm.Box(w0, w1, wall, Concrete);
        Block(island, w0, w1);
        for (int i = 0; i < 12; i++)
        {
            float z0 = pz - 4f + i * 0.5f;
            float top = PitTop - (i + 1) * PitDepth / 12f;
            bm.Box(new Vector3(px - 1.95f, floorY, z0), new Vector3(px + 1.95f, top, z0 + 0.5f), Concrete * (i % 2 == 0 ? 0.8f : 0.7f), Concrete * (i % 2 == 0 ? 1f : 0.9f));
        }
        float theta = Mathf.Atan2(PitDepth, 6f);
        Vector3 nrm = new Vector3(0f, Mathf.Cos(theta), Mathf.Sin(theta));
        Vector3 mid = new Vector3(px, (PitTop + floorY) * 0.5f, pz - 1f);
        GameObject ramp = new GameObject("Stair Ramp");
        ramp.transform.SetParent(island, false);
        ramp.transform.localPosition = mid - nrm * 0.2f;
        ramp.transform.localRotation = Quaternion.Euler(theta * Mathf.Rad2Deg, 0f, 0f);
        ramp.AddComponent<BoxCollider>().size = new Vector3(3.9f, 0.4f, Mathf.Sqrt(36f + PitDepth * PitDepth) + 0.3f);

        Color iron = new Color(0.3f, 0.3f, 0.32f);
        for (int s = -1; s <= 1; s += 2)
        {
            for (int i = 0; i < 4; i++)
            {
                float z = pz - 3.5f + i * 2.3f;
                bm.Box(new Vector3(px + s * 2.7f - 0.05f, PitTop + 0.3f, z - 0.05f), new Vector3(px + s * 2.7f + 0.05f, PitTop + 1.2f, z + 0.05f), iron);
            }
            bm.Box(new Vector3(px + s * 2.7f - 0.03f, PitTop + 1.05f, pz - 3.5f), new Vector3(px + s * 2.7f + 0.03f, PitTop + 1.12f, pz + 3.4f), iron);
            bm.Box(new Vector3(px + s * 2.7f - 0.03f, PitTop + 0.65f, pz - 3.5f), new Vector3(px + s * 2.7f + 0.03f, PitTop + 0.72f, pz + 3.4f), iron);
            lm.Blob(new Vector3(px + s * 2.7f, PitTop + 1.4f, pz - 3.6f), new Vector3(0.16f, 0.2f, 0.16f), new Color(1f, 0.75f, 0.3f, 1f), new Color(1f, 0.6f, 0.2f, 1f), 8, 5);
        }

        Color roomCol = new Color(0.08f, 0.13f, 0.12f);
        bm.Box(new Vector3(px - 1.9f, floorY - 0.2f, pz + 4.5f), new Vector3(px + 1.9f, floorY + 0.02f, pz + 11f), roomCol, new Color(0.15f, 0.2f, 0.18f));
        bm.Box(new Vector3(px - 1.9f, floorY + 2.85f, pz + 4.5f), new Vector3(px + 1.9f, floorY + 3.0f, pz + 11f), roomCol * 0.8f);
        bm.Box(new Vector3(px - 2f, floorY, pz + 4.5f), new Vector3(px - 1.85f, floorY + 3.0f, pz + 11f), roomCol);
        bm.Box(new Vector3(px + 1.85f, floorY, pz + 4.5f), new Vector3(px + 2f, floorY + 3.0f, pz + 11f), roomCol);
        bm.Box(new Vector3(px - 2f, floorY, pz + 10.9f), new Vector3(px + 2f, floorY + 3.0f, pz + 11f), roomCol * 0.7f);
        Color green = new Color(0.3f, 1f, 0.5f, 1f);
        for (int i = 0; i < 4; i++) lm.Box(new Vector3(px - 0.15f, floorY + 2.78f, pz + 5.2f + i * 1.5f), new Vector3(px + 0.15f, floorY + 2.84f, pz + 5.9f + i * 1.5f), green);
        lm.Box(new Vector3(px - 0.8f, floorY + 2.75f, pz + 3.9f), new Vector3(px + 0.8f, floorY + 2.88f, pz + 4.02f), green);
        lm.Blob(new Vector3(px, floorY + 2.4f, pz + 3.2f), new Vector3(0.2f, 0.2f, 0.2f), green, green, 8, 5);

        NoShadow(Part("Bunker", bm.Build("Island Bunker"), mat, island, false));
        NoShadow(Part("Lights", lm.Build("Island Lights"), glow, island, false));

        GameObject dp = new GameObject("Door Hinge");
        dp.transform.SetParent(island, false);
        dp.transform.localPosition = new Vector3(px - 1.2f, floorY, pz + 3.95f);
        doorPivot = dp.transform;
        SeaMesh dm = new SeaMesh();
        Color steel = new Color(0.36f, 0.4f, 0.42f);
        dm.Box(new Vector3(0f, 0f, -0.3f), new Vector3(2.4f, 2.6f, 0f), steel * 0.85f, steel);
        for (int i = 0; i < 6; i++)
        {
            Color sc = i % 2 == 0 ? new Color(0.95f, 0.75f, 0.1f) : new Color(0.1f, 0.1f, 0.1f);
            dm.Box(new Vector3(0.2f + i * 0.35f, 0.2f, -0.33f), new Vector3(0.55f + i * 0.35f, 0.5f, -0.3f), sc);
            dm.Box(new Vector3(0.2f + i * 0.35f, 2.1f, -0.33f), new Vector3(0.55f + i * 0.35f, 2.4f, -0.3f), sc);
        }
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.PI * 2f;
            Vector3 c = new Vector3(1.2f + Mathf.Cos(a) * 0.45f, 1.3f + Mathf.Sin(a) * 0.45f, -0.4f);
            dm.Box(c - new Vector3(0.06f, 0.06f, 0.06f), c + new Vector3(0.06f, 0.06f, 0.06f), iron);
        }
        dm.Box(new Vector3(1.05f, 1.15f, -0.45f), new Vector3(1.35f, 1.45f, -0.33f), iron);
        Part("Door Mesh", dm.Build("Bunker Door"), mat, doorPivot, false);
        GameObject dc = new GameObject("Door Block");
        dc.transform.SetParent(doorPivot, false);
        dc.transform.localPosition = new Vector3(1.2f, 1.3f, -0.15f);
        BoxCollider bc = dc.AddComponent<BoxCollider>();
        bc.size = new Vector3(2.4f, 2.6f, 0.3f);
        doorBlock = bc;
        GameObject dl = new GameObject("Door Light");
        dl.transform.SetParent(island, false);
        dl.transform.localPosition = new Vector3(px, floorY + 2.2f, pz + 2.6f);
        doorLight = dl.AddComponent<Light>();
        doorLight.type = LightType.Point;
        doorLight.color = new Color(0.4f, 1f, 0.6f);
        doorLight.range = 9f;
        doorLight.intensity = 1.4f;


        Random.State keep = Random.state;
        Random.InitState(77);
        for (int i = 0; i < 42; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Random.value) * islandRadius * 0.9f;
            float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
            if (Mathf.Abs(x - px) < 8f && Mathf.Abs(z - pz) < 14f) continue;
            float h = Hgt(x, z);
            if (h < 0.8f) continue;
            float s = Random.Range(1.4f, 3.6f);
            SeaMesh rm = new SeaMesh();
            Color rc = Random.value < 0.6f ? new Color(0.42f, 0.4f, 0.38f) : new Color(0.35f, 0.34f, 0.36f);
            rm.Blob(Vector3.zero, new Vector3(s, s * 0.7f, s), rc, rc * 0.6f, 8, 5, 0.5f, i);
            GameObject rg = Part("Rock", rm.Build("Rock"), mat, island, false);
            rg.transform.localPosition = new Vector3(x, h - 0.2f, z);
            SphereCollider sc2 = rg.AddComponent<SphereCollider>();
            sc2.radius = s * 0.85f;
        }
        Mesh[] bushMesh = new Mesh[3];
        for (int k = 0; k < bushMesh.Length; k++)
        {
            SeaMesh bsm = new SeaMesh();
            Color g1 = Color.Lerp(new Color(0.2f, 0.42f, 0.18f), new Color(0.3f, 0.52f, 0.22f), k / 2f);
            bsm.Blob(Vector3.zero, new Vector3(1.7f, 1.1f, 1.7f), g1, g1 * 0.65f, 8, 5, 0.4f, 40 + k);
            bushMesh[k] = bsm.Build("Bush");
        }
        List<Vector2> placed = new List<Vector2>();
        int tries = 0;
        while (placed.Count < 190 && tries < 3000)
        {
            tries++;
            float a = Random.value * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Random.value) * islandRadius * 0.92f;
            float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
            if (Mathf.Abs(x - px) < 7f && Mathf.Abs(z - pz) < 14f) continue;
            float h = Hgt(x, z);
            if (h < 2f) continue;
            bool close = false;
            for (int q = 0; q < placed.Count; q++)
                if ((placed[q] - new Vector2(x, z)).sqrMagnitude < 18f) { close = true; break; }
            if (close) continue;
            placed.Add(new Vector2(x, z));
            BuildPalm(x, h, z, placed.Count);
        }
        tries = 0;
        int bushes = 0;
        while (bushes < 260 && tries < 3000)
        {
            tries++;
            float a = Random.value * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Random.value) * islandRadius * 0.95f;
            float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
            if (Mathf.Abs(x - px) < 6f && Mathf.Abs(z - pz) < 13f) continue;
            float h = Hgt(x, z);
            if (h < 1.4f) continue;
            GameObject bg2 = Part("Bush", bushMesh[bushes % 3], mat, island, false);
            bg2.transform.localPosition = new Vector3(x, h - 0.15f, z);
            bg2.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            bg2.transform.localScale = Vector3.one * Random.Range(0.7f, 1.6f);
            bushes++;
        }
        Random.state = keep;

        float shoreLand = ShoreRadius(dirIn);
        Vector2 lp = dirIn * (shoreLand - 2.5f);
        landWorld = island.position + new Vector3(lp.x, 0f, lp.y);
        landWorld.y = seaY + Hgt(lp.x, lp.y) + 0.1f;
        doorWorld = new Vector3(island.position.x + px, seaY + floorY, island.position.z + pz + 3.4f);
        swimLimit = shoreLand + 16f;
        for (int i = 0; i < 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            float rr = 0f;
            for (float r = islandRadius * 1.4f; r > 0f; r -= 0.5f)
                if (Hgt(d.x * r, d.y * r) > -0.4f) { rr = r + 0.5f; break; }
            GameObject bg = new GameObject("Island Barrier");
            bg.transform.SetParent(island, false);
            bg.transform.localPosition = new Vector3(d.x * rr, 2f, d.y * rr);
            bg.transform.localRotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
            bg.AddComponent<BoxCollider>().size = new Vector3(rr * 0.14f + 1.5f, 10f, 1f);
        }
    }

    Mesh[] palmCache = new Mesh[5];

    Mesh PalmMesh(int seed)
    {
        SeaMesh pm = new SeaMesh();
        int rings = 7, seg = 7;
        float lean = Random.Range(-1.8f, 1.8f), lean2 = Random.Range(-1.8f, 1.8f);
        Vector3[][] tr = new Vector3[rings][];
        Vector3 top = Vector3.zero;
        for (int i = 0; i < rings; i++)
        {
            float k = i / (float)(rings - 1);
            Vector3 c = new Vector3(lean * k * k, k * 7f, lean2 * k * k);
            float rad = Mathf.Lerp(0.34f, 0.2f, k);
            tr[i] = new Vector3[seg];
            for (int j = 0; j < seg; j++)
            {
                float a = j / (float)seg * Mathf.PI * 2f;
                tr[i][j] = c + new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
            }
            top = c;
        }
        pm.Loft(tr, (r, k) => new Color(0.4f, 0.3f, 0.2f) * (0.85f + 0.15f * (r % 2)), false, true);
        for (int l = 0; l < 8; l++)
        {
            float a = l / 8f * Mathf.PI * 2f + seed;
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 tip = top + d * 3.6f + Vector3.down * 1.4f;
            Vector3 side = Vector3.Cross(d, Vector3.up);
            pm.Fin(top + d * 0.2f + side * 0.45f, top + d * 0.2f - side * 0.45f, tip, 0.03f, Vector3.up, new Color(0.2f, 0.5f, 0.22f) * (0.85f + 0.2f * Random.value));
        }
        return pm.Build("Palm");
    }

    void BuildPalm(float x, float h, float z, int seed)
    {
        int vi = seed % palmCache.Length;
        if (palmCache[vi] == null) palmCache[vi] = PalmMesh(vi);
        GameObject g = Part("Palm", palmCache[vi], mat, island, false);
        g.transform.localPosition = new Vector3(x, h - 0.3f, z);
        g.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        g.transform.localScale = Vector3.one * Random.Range(0.85f, 1.45f);
        CapsuleCollider cc = g.AddComponent<CapsuleCollider>();
        cc.center = new Vector3(0.1f, 2.5f, 0.1f);
        cc.radius = 0.35f;
        cc.height = 5f;
    }

    Vector3 Back()
    {
        return dolphin.position + dolphin.up * 0.5f;
    }

    IEnumerator Hop(Vector3 to, float time, float arc)
    {
        Vector3 from = player.transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time)
        {
            Vector3 target = mounted || riding ? Back() : to;
            player.transform.position = Vector3.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * Mathf.Sin(t * Mathf.PI) * arc;
            yield return null;
        }
        player.transform.position = to;
    }

    public void Prepare(HermitKing k, ShipGraveyard y)
    {
        if (prepared) return;
        prepared = true;
        king = k;
        yard = y;
        font = null;
        Level3Intro li = FindObjectOfType<Level3Intro>();
        if (li != null) font = li.titleFont;
        Shader vc = Shader.Find("OnlyClimb/VertexColor");
        mat = new Material(vc != null ? vc : Shader.Find("Standard"));
        mat.SetFloat("_Glossiness", 0.25f);
        mat.SetColor("_Emission", Color.black);
        glow = new Material(Shader.Find("Sprites/Default"));
        glow.renderQueue = 3050;
        soft = SoftTexture();
        arrowTex = ArrowTexture();
        seaY = OceanSurface.Instance != null ? OceanSurface.Instance.transform.position.y : 0f;
        Vector3 nest = yard.NestPoint;
        toIsland = Flat(yard.approach).normalized;
        if (toIsland.sqrMagnitude < 0.01f) toIsland = Vector3.forward;
        Vector3 cc = yard.transform.position;
        islandCenter = PickSpot(cc, nest);
        toIsland = Flat(islandCenter - nest).normalized;
        spotCache = DolphinSpot(nest);
        BuildObstacles(new Vector3(spotCache.x, 0f, spotCache.z), Flat(islandCenter));
    }

    public IEnumerator Run(HermitKing k, ShipGraveyard y, PlayerController p, Camera c, bool quick = false)
    {
        InEnding = true;
        king = k;
        yard = y;
        player = p;
        playerScale0 = p.transform.localScale;
        cine = c != null ? c : (quick ? null : NewCam());
        if (!prepared) Prepare(k, y);
        Vector3 nest = yard.NestPoint;
        BuildIsland(-toIsland);
        BuildDolphin();

        Vector3 arrive = Vector3.forward;
        if (yard.pieces.Count > 0) arrive = Flat(yard.pieces[yard.pieces.Count - 1].center - nest).normalized;
        Vector3 boothDir = yard.booths.Count > 0 ? Flat(yard.booths[yard.booths.Count - 1] - nest).normalized : -arrive;
        Vector3 hdir = toIsland;
        float best = -1f;
        for (int i = 0; i < 12; i++)
        {
            Vector3 d = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
            float sc = Mathf.Min(Vector3.Angle(d, arrive), Vector3.Angle(d, boothDir)) + Vector3.Angle(d, toIsland) * 0.15f;
            if (sc > best) { best = sc; hdir = d; }
        }
        hover = nest + hdir * 6.2f;
        hover.y = nest.y - 0.5f;

        if (!quick)
        {
        CheckpointManager.ShowToast("SOMETHING IS RISING FROM THE SEA...", "");
        float fov0 = cine.fieldOfView;
        FogK(0f);
        Vector3 cp = nest + Vector3.up * 9f - toIsland * 8f;
        Vector3 look = islandCenter + Vector3.up * 10f;
        Vector3 p0 = cine.transform.position;
        Quaternion r0 = cine.transform.rotation;
        Quaternion r1 = Quaternion.LookRotation(look - cp);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 2.2f)
        {
            float s = Mathf.SmoothStep(0f, 1f, t);
            cine.transform.position = Vector3.Lerp(p0, cp, s);
            cine.transform.rotation = Quaternion.Slerp(r0, r1, s);
            cine.fieldOfView = Mathf.Lerp(fov0, 13f, s);
            yield return null;
        }
        StartCoroutine(RiseIsland());
        while (!islandUp)
        {
            cine.transform.position = cp + new Vector3(Mathf.Sin(Time.time * 1.3f), Mathf.Sin(Time.time * 1.9f) * 0.5f, Mathf.Cos(Time.time * 1.1f)) * 0.25f;
            cine.fieldOfView = Mathf.MoveTowards(cine.fieldOfView, 7f, Time.deltaTime * 0.9f);
            yield return null;
        }
        yield return new WaitForSeconds(1.2f);
        StartCoroutine(FogBack());

        }
        else
        {
            island.position = new Vector3(island.position.x, seaY, island.position.z);
            islandUp = true;
        }
        Vector3 spot = spotCache;
        hover = new Vector3(spot.x, seaY, spot.z);
        Vector3 toSpot = Flat(hover - nest).normalized;
        yaw = Mathf.Atan2(toIsland.x, toIsland.z) * Mathf.Rad2Deg;
        if (!quick)
        {
            cine.fieldOfView = 55f;
            Vector3 camPos = nest + toSpot * 5f + Vector3.up * 4f;
            Vector3 cs0 = cine.transform.position;
            Quaternion cr0 = cine.transform.rotation;
            Quaternion cr1 = Quaternion.LookRotation(hover - camPos);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.6f)
            {
                float s2 = Mathf.SmoothStep(0f, 1f, t);
                cine.transform.position = Vector3.Lerp(cs0, camPos, s2);
                cine.transform.rotation = Quaternion.Slerp(cr0, cr1, s2);
                yield return null;
            }
            dolphin.gameObject.SetActive(true);
            Play("oar_splash", 1f, 0.6f);
            ParticleSystem burst = Foam("Surface Burst", null, hover, 260f, 14f, new Vector2(2f, 5f), 1.4f, 40f, 2.5f, new Color(1f, 1f, 1f, 0.85f), true);
            burst.Play();
            Destroy(burst.gameObject, 3f);
            float leapDur = 2.4f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / leapDur)
            {
                float arcY = Mathf.Sin(t * Mathf.PI) * 9f - 2f * (1f - Mathf.Sin(t * Mathf.PI));
                dolphin.position = hover + Vector3.up * arcY;
                dolphin.rotation = Quaternion.Euler(Mathf.Lerp(-55f, 55f, t), yaw, 0f);
                Quaternion want = Quaternion.LookRotation(dolphin.position + Vector3.up * 1f - cine.transform.position);
                cine.transform.rotation = Quaternion.Slerp(cine.transform.rotation, want, Time.deltaTime * 5f);
                if (t > 0.45f && t < 0.5f) Chirp();
                yield return null;
            }
            Play("hull_crash", 0.7f, 1.2f);
            Play("oar_splash", 1f, 0.8f);
            ParticleSystem sp2 = Foam("Surface Splash", null, hover, 300f, 12f, new Vector2(2f, 6f), 1.4f, 45f, 3f, new Color(1f, 1f, 1f, 0.85f), true);
            sp2.Play();
            Destroy(sp2.gameObject, 3f);
            hovering = true;
            yield return StartCoroutine(Say("You did it! The Hermit King is crushed!", 0.7f));
            yield return StartCoroutine(Say("Come down to me and press F to ride!", 0.6f));
        }
        else
        {
            dolphin.gameObject.SetActive(true);
            hovering = true;
            dolphin.position = new Vector3(hover.x, seaY, hover.z);
            dolphin.rotation = Quaternion.Euler(0f, yaw, 0f);
            yield return new WaitForSeconds(1f);
        }
#if UNITY_EDITOR
        if (DebugSkip)
        {
            DebugSkip = false;
            Vector3 ic = Flat(islandCenter);
            Vector3 sd = Flat(nest) - ic;
            if (sd.sqrMagnitude < 1f) sd = -toIsland;
            pos = ic + sd.normalized * (swimLimit + 4f);
            hovering = false;
            dolphin.gameObject.SetActive(true);
            dolphin.position = new Vector3(pos.x, seaY, pos.z);
            Vector3 face = ic - pos;
            yaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            dolphin.rotation = Quaternion.Euler(0f, yaw, 0f);
            player.enabled = false;
            if (player.Body != null) player.Body.enabled = false;
            player.transform.SetParent(dolphin, true);
            player.transform.localPosition = new Vector3(0f, 0.52f, 0.1f);
            speed = 0f;
            mounted = true;
            yield return null;
            yield return StartCoroutine(Arrive());
            yield return StartCoroutine(Explore());
            yield break;
        }
#endif
        yield return StartCoroutine(WaitMount());
        yield return StartCoroutine(Ride());
        if (caught)
        {
            yield return new WaitForSeconds(6f);
            yield break;
        }
        yield return StartCoroutine(Arrive());
        yield return StartCoroutine(Explore());
    }

    Vector3 DolphinSpot(Vector3 nest)
    {
        Vector3 best = nest + toIsland * 160f;
        float bestScore = -9999f;
        int mask = ~0;
        for (int i = 0; i < 24; i++)
        {
            Vector3 d = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
            for (float dist = 70f; dist <= 300f; dist += 20f)
            {
                Vector3 p = nest + d * dist;
                bool ok = true;
                for (int k = 0; k < 5 && ok; k++)
                {
                    Vector3 q = k == 0 ? p : p + Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward * 12f;
                    RaycastHit hit;
                    if (Physics.Raycast(new Vector3(q.x, nest.y + 60f, q.z), Vector3.down, out hit, 600f, mask, QueryTriggerInteraction.Ignore))
                    {
                        if (hit.collider.GetComponentInParent<OceanSurface>() == null && hit.point.y > seaY - 1.5f) ok = false;
                    }
                }
                if (!ok) continue;
                float score = -Vector3.Angle(d, toIsland) * 0.8f - dist * 0.25f;
                if (score > bestScore) { bestScore = score; best = p; }
                break;
            }
        }
        best.y = seaY;
        return best;
    }

    Vector3 PickSpot(Vector3 center, Vector3 nest)
    {
        List<Bounds> bl = new List<Bounds>();
        foreach (Renderer r in FindObjectsOfType<Renderer>())
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (r.GetComponentInParent<OceanSurface>() != null) continue;
            string n = r.gameObject.name;
            if (n.Contains("Ocean") || n.Contains("Water") || n.Contains("Sky") || n.Contains("Near") || n.Contains("Far")) continue;
            Bounds b = r.bounds;
            if (b.size.x > 3000f || b.size.z > 3000f) continue;
            if (b.max.y < seaY - 40f) continue;
            bl.Add(b);
        }
        Vector3 bestP = center + toIsland * 2000f;
        float bestScore = -99999f;
        Vector3 farP = bestP;
        float farClear = -1f;
        for (int a = 0; a < 30; a++)
        {
            Vector3 d = Quaternion.Euler(0f, a * 12f, 0f) * Vector3.forward;
            for (float dist = 1900f; dist <= 2500f; dist += 75f)
            {
                Vector3 c = new Vector3(center.x, seaY, center.z) + d * dist;
                float clear = 99999f;
                for (int i = 0; i < bl.Count; i++)
                {
                    Bounds b = bl[i];
                    float dx = Mathf.Max(b.min.x - c.x, 0f, c.x - b.max.x);
                    float dz = Mathf.Max(b.min.z - c.z, 0f, c.z - b.max.z);
                    float dd = Mathf.Sqrt(dx * dx + dz * dz);
                    if (dd < clear) clear = dd;
                    if (clear < 40f) break;
                }
                if (clear > farClear) { farClear = clear; farP = c; }
                if (clear < islandRadius + 170f) continue;
                float lineClear = 99999f;
                for (float sd = 280f; sd < dist - 80f && lineClear > 70f; sd += 40f)
                {
                    Vector3 q = new Vector3(center.x, seaY, center.z) + d * sd;
                    for (int i = 0; i < bl.Count; i++)
                    {
                        Bounds b = bl[i];
                        float dx = Mathf.Max(b.min.x - q.x, 0f, q.x - b.max.x);
                        float dz = Mathf.Max(b.min.z - q.z, 0f, q.z - b.max.z);
                        float dd = Mathf.Sqrt(dx * dx + dz * dz);
                        if (dd < lineClear) lineClear = dd;
                        if (lineClear < 70f) break;
                    }
                }
                if (lineClear < 70f) continue;
                float score = Mathf.Min(clear, 450f) * 0.5f - dist * 0.06f - Vector3.Angle(d, toIsland) * 0.6f;
                if (score > bestScore) { bestScore = score; bestP = c; }
            }
        }
        if (bestScore < -99000f) bestP = farP;
        bestP.y = seaY;
        return bestP;
    }

    Vector3 ShoreGoal(Vector3 from)
    {
        Vector3 dir = Flat(homeHover - from);
        float dist = dir.magnitude;
        if (dist < 1f) return new Vector3(homeHover.x, seaY, homeHover.z);
        dir /= dist;
        Vector3 res = new Vector3(homeHover.x, seaY, homeHover.z);
        for (float d = 2f; d < dist; d += 2f)
        {
            Vector3 q = from + dir * d;
            RaycastHit hit;
            bool land = false;
            if (Physics.Raycast(new Vector3(q.x, seaY + 60f, q.z), Vector3.down, out hit, 200f, ~0, QueryTriggerInteraction.Ignore))
                land = hit.collider.GetComponentInParent<OceanSurface>() == null && hit.point.y > seaY - 1.5f;
            if (!land)
            {
                res = new Vector3(q.x, seaY, q.z) + dir * 5f;
                break;
            }
        }
        return res;
    }

    IEnumerator WaitMount()
    {
        king.SaveEndingCheckpoint();
        homeHover = hover;
        if (player.Body != null) player.Body.enabled = true;
        player.enabled = true;
        yield return StartCoroutine(GiveBack(1.4f));
        bool near = false;
        while (!mounted)
        {
            Vector3 pp = player.transform.position;
            Vector3 dp = dolphin.position;
            float flat = Vector2.Distance(new Vector2(pp.x, pp.z), new Vector2(dp.x, dp.z));
            Vector3 goal = ShoreGoal(pp);
            Vector3 np = Vector3.MoveTowards(new Vector3(hover.x, seaY, hover.z), goal, 28f * Time.deltaTime);
            hover = new Vector3(np.x, seaY, np.z);
            Vector3 face = Flat(goal - np);
            if (face.sqrMagnitude > 1f) yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg, Time.deltaTime * 2f);
            near = flat < 14f && Mathf.Abs(pp.y - dp.y) < 30f;
            prompt = near ? "[F]  RIDE THE DOLPHIN" : null;
            if (near && Input.GetKeyDown(KeyCode.F))
            {
                prompt = null;
                yield return StartCoroutine(Mount());
            }
            yield return null;
        }
    }

    IEnumerator Mount()
    {
        player.enabled = false;
        if (player.Body != null) player.Body.enabled = false;
        Animator an = player.GetComponentInChildren<Animator>();
        Vector3 start = player.transform.position;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 0.6f);
            Vector3 e = Back();
            Vector3 p = Vector3.Lerp(start, e, k);
            p.y += Mathf.Sin(k * Mathf.PI) * 1.6f;
            player.transform.position = p;
            yield return null;
        }
        Play("oar_splash", 1f, 0.8f);
        hovering = false;
        pos = new Vector3(dolphin.position.x, 0f, dolphin.position.z);
        speed = 6f;
        mounted = true;
        player.transform.SetParent(dolphin, true);
        player.transform.localPosition = new Vector3(0f, 0.52f, 0.1f);
        player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (an != null) an.SetBool("IsGrounded", true);
        AttachRide();
        Chirp();
        Vector3 toC = Flat(islandCenter) - pos;
        float goalYaw = Mathf.Atan2(toC.x, toC.z) * Mathf.Rad2Deg;
        speed = 0f;
        while (Mathf.Abs(Mathf.DeltaAngle(yaw, goalYaw)) > 2f)
        {
            yaw = Mathf.MoveTowardsAngle(yaw, goalYaw, 200f * Time.deltaTime);
            dolphin.rotation = Quaternion.Euler(0f, yaw, 0f);
            yield return null;
        }
        yaw = goalYaw;
        dolphin.rotation = Quaternion.Euler(0f, yaw, 0f);
        speed = 6f;
        StartCoroutine(BoatRower.AimCamera(yaw));
    }

    void AttachRide()
    {
        RideIK r = player.GetComponent<RideIK>();
        if (r == null) r = player.gameObject.AddComponent<RideIK>();
        r.body = dolphin;
        r.active = true;
    }

    void DetachRide()
    {
        RideIK r = player.GetComponent<RideIK>();
        if (r != null) r.active = false;
    }

    IEnumerator JumpDown(Vector3 toSpot)
    {
        king.SaveEndingCheckpoint();
        if (cine == null) cine = NewCam();
        Animator an = player.GetComponentInChildren<Animator>();
        if (an != null)
        {
            an.SetBool("IsMoving", true);
            an.SetBool("IsGrounded", true);
        }
        Vector3 s0 = player.transform.position;
        player.transform.rotation = Quaternion.LookRotation(toSpot);
        Vector3 camPos = cine.transform.position;
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)
        {
            player.transform.position = s0 + toSpot * t * 4.5f;
            Vector3 want = player.transform.position - toSpot * 9f + Vector3.up * 3.5f;
            camPos = Vector3.Lerp(camPos, want, Time.deltaTime * 3f);
            cine.transform.position = camPos;
            cine.transform.rotation = Quaternion.Slerp(cine.transform.rotation, Quaternion.LookRotation(player.transform.position + toSpot * 3f + Vector3.up - camPos), Time.deltaTime * 6f);
            yield return null;
        }
        if (an != null)
        {
            an.SetBool("IsGrounded", false);
            an.SetBool("IsMoving", false);
        }
        Vector3 start = player.transform.position;
        Vector3 end0 = Back();
        float h = Mathf.Max(10f, start.y - end0.y);
        float T = Mathf.Clamp(Mathf.Sqrt(2f * h / 16f), 2.2f, 5.5f);
        Play("wind_gust", 0.9f, 1f);
        for (float t = 0f; t < T; t += Time.deltaTime)
        {
            float k = t / T;
            Vector3 end = Back();
            Vector3 flatPos = Vector3.Lerp(Flat(start), Flat(end), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.1f)));
            float y = start.y - (start.y - end.y) * k * k;
            player.transform.position = new Vector3(flatPos.x, y, flatPos.z);
            Vector3 dirF = Flat(end - start).normalized;
            if (dirF.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(dirF.x, dirF.z) * Mathf.Rad2Deg, 0f);
            Vector3 want = player.transform.position - dirF * 12f + Vector3.up * 5f;
            camPos = Vector3.Lerp(camPos, want, Time.deltaTime * 3.5f);
            cine.transform.position = camPos;
            cine.transform.rotation = Quaternion.Slerp(cine.transform.rotation, Quaternion.LookRotation(player.transform.position + Vector3.down * 4f - camPos), Time.deltaTime * 5f);
            yield return null;
        }
        Play("hull_crash", 0.9f, 0.9f);
        Play("oar_splash", 1f, 0.7f);
        ParticleSystem sp = Foam("Jump Splash", null, new Vector3(dolphin.position.x, seaY, dolphin.position.z), 400f, 14f, new Vector2(2f, 6f), 1.5f, 50f, 3f, new Color(1f, 1f, 1f, 0.85f), true);
        sp.Play();
        Destroy(sp.gameObject, 3f);
        hovering = false;
        pos = new Vector3(dolphin.position.x, 0f, dolphin.position.z);
        speed = 6f;
        mounted = true;
        player.transform.SetParent(dolphin, true);
        player.transform.localPosition = new Vector3(0f, 0.52f, 0.1f);
        player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (an != null) an.SetBool("IsGrounded", true);
        Chirp();
        AttachRide();
        StartCoroutine(BoatRower.AimCamera(yaw));
        yield return StartCoroutine(GiveBack(1.2f));
    }

    Mesh PillarMesh(int seed, int variant)
    {
        SeaMesh m = new SeaMesh();
        float tone = 0.9f + 0.2f * ((seed * 37 % 10) / 10f);
        Color c1 = new Color(0.3f, 0.28f, 0.27f) * tone;
        Color moss = new Color(0.34f, 0.4f, 0.28f);
        if (variant == 0)
        {
            m.Blob(new Vector3(0f, 3f, 0f), new Vector3(5.5f, 7f, 5.5f), c1, c1 * 0.6f, 9, 6, 0.35f, seed);
            m.Blob(new Vector3(0.6f, 10f, 0.3f), new Vector3(3.6f, 6.5f, 3.6f), c1 * 1.1f, c1, 8, 5, 0.4f, seed + 7);
            m.Blob(new Vector3(-0.4f, 15f, 0f), new Vector3(2f, 3.5f, 2f), moss, c1, 7, 4, 0.4f, seed + 13);
        }
        else if (variant == 1)
        {
            m.Blob(new Vector3(-3f, 3f, 0f), new Vector3(4.2f, 7f, 4.2f), c1, c1 * 0.6f, 9, 6, 0.35f, seed);
            m.Blob(new Vector3(-3.4f, 10f, 0.4f), new Vector3(2.6f, 6f, 2.6f), c1 * 1.1f, c1, 7, 5, 0.4f, seed + 3);
            m.Blob(new Vector3(3.2f, 2f, 1f), new Vector3(3.6f, 5f, 3.6f), c1 * 0.95f, c1 * 0.6f, 8, 5, 0.4f, seed + 5);
            m.Blob(new Vector3(3.4f, 6.5f, 1f), new Vector3(2.2f, 3.5f, 2.2f), moss, c1, 7, 4, 0.4f, seed + 9);
        }
        else if (variant == 2)
        {
            m.Blob(new Vector3(0f, 2f, 0f), new Vector3(7f, 4.5f, 6.5f), c1, c1 * 0.6f, 10, 5, 0.3f, seed);
            m.Blob(new Vector3(0.4f, 6f, 0f), new Vector3(6f, 3.5f, 5.5f), c1 * 1.05f, c1, 9, 5, 0.3f, seed + 4);
            m.Blob(new Vector3(0.8f, 9.2f, 0.2f), new Vector3(4f, 3f, 4f), moss, c1, 8, 4, 0.35f, seed + 8);
        }
        else
        {
            m.Blob(new Vector3(0f, 3f, 0f), new Vector3(5f, 7f, 5f), c1, c1 * 0.6f, 9, 6, 0.35f, seed);
            m.Blob(new Vector3(2f, 9f, 0.5f), new Vector3(4f, 5.5f, 4f), c1 * 1.1f, c1, 8, 5, 0.4f, seed + 5);
            m.Blob(new Vector3(4.6f, 13f, 1f), new Vector3(2.6f, 4f, 2.6f), moss, c1, 7, 4, 0.4f, seed + 11);
        }
        return m.Build("Sea Rock");
    }

    Mesh MineMesh()
    {
        SeaMesh m = new SeaMesh();
        Color dark = new Color(0.2f, 0.2f, 0.24f);
        m.Blob(Vector3.zero, new Vector3(1.5f, 1.5f, 1.5f), dark, dark * 0.6f, 10, 7);
        Color spike = new Color(0.62f, 0.15f, 0.1f);
        m.Box(new Vector3(-2.1f, -0.14f, -0.14f), new Vector3(2.1f, 0.14f, 0.14f), spike);
        m.Box(new Vector3(-0.14f, -2.1f, -0.14f), new Vector3(0.14f, 2.1f, 0.14f), spike);
        m.Box(new Vector3(-0.14f, -0.14f, -2.1f), new Vector3(0.14f, 0.14f, 2.1f), spike);
        return m.Build("Sea Mine");
    }

    Obs AddObs(Vector3 p, Mesh mesh, float r, bool mine, float scale)
    {
        GameObject g = new GameObject(mine ? "Sea Mine" : "Sea Pillar", typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(obsRoot, false);
        g.GetComponent<MeshFilter>().sharedMesh = mesh;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        g.transform.position = new Vector3(p.x, mine ? seaY : seaY - 4f, p.z);
        g.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        g.transform.localScale = mine ? Vector3.one : new Vector3(scale, Random.Range(0.9f, 1.3f), scale);
        Obs o = new Obs();
        o.p = new Vector3(p.x, 0f, p.z);
        o.r = r * (mine ? 1f : scale);
        o.mine = mine;
        o.tr = g.transform;
        o.b = o.p;
        obs.Add(o);
        return o;
    }

    float Gauss()
    {
        return Mathf.Sqrt(-2f * Mathf.Log(Mathf.Max(0.0001f, Random.value))) * Mathf.Cos(2f * Mathf.PI * Random.value);
    }

    void BuildObstacles(Vector3 start, Vector3 c)
    {
        obsRoot = new GameObject("Sea Obstacles").transform;
        Random.State keep = Random.state;
        Random.InitState(4242);
        Vector3 dir = c - start;
        dir.y = 0f;
        float L = dir.magnitude;
        dir /= Mathf.Max(1f, L);
        Vector3 perp = Vector3.Cross(Vector3.up, dir);
        Mesh[] pm = { PillarMesh(3, 0), PillarMesh(11, 1), PillarMesh(29, 2), PillarMesh(41, 3) };
        Mesh mm = MineMesh();
        List<Vector2> placed = new List<Vector2>();
        float a0 = 170f, a1 = L - (islandRadius + 20f) - 190f;
        ripPerp = perp;
        rips.Clear();
        List<float> gates = new List<float>();
        for (float ga = 420f; ga < a1 - 100f; ga += Random.Range(480f, 560f))
        {
            gates.Add(ga);
            float gapC = Random.Range(-120f, 120f);
            for (int row = 0; row < 3; row++)
            {
                float rowA = ga + (row - 1) * Random.Range(34f, 46f);
                float lt = -230f + Random.Range(0f, 40f) + row * 17f;
                while (lt <= 230f)
                {
                    float jl = lt + Random.Range(-9f, 9f);
                    float ja = rowA + Random.Range(-14f, 14f);
                    lt += Random.Range(44f, 66f);
                    if (Mathf.Abs(jl - gapC) < 34f) continue;
                    Vector2 gq = new Vector2(ja, jl);
                    bool clear = true;
                    for (int i = 0; i < placed.Count; i++)
                        if ((placed[i] - gq).magnitude < 40f) { clear = false; break; }
                    if (!clear) continue;
                    placed.Add(gq);
                    Vector3 gp = start + dir * ja + perp * jl;
                    AddObs(gp, pm[Random.Range(0, 4)], 6.3f, false, Random.Range(0.7f, 1.15f));
                }
            }
            Obs gm = AddObs(start + dir * (ga - 45f) + perp * gapC, mm, 1.6f, true, 1f);
            gm.perp = perp;
            gm.amp = 45f;
            gm.spd = Random.Range(0.35f, 0.55f);
            gm.ph = Random.value * 6f;
        }
        for (float ra = 300f; ra < a1; ra += Random.Range(380f, 480f))
        {
            float rl = Random.Range(-220f, 220f);
            Vector3 rc = start + dir * ra + perp * rl;
            rips.Add(new Vector4(rc.x, rc.z, Random.value < 0.5f ? -1f : 1f, 42f));
            ParticleSystem rp = Foam("Rip Current", obsRoot, new Vector3(rc.x, seaY + 0.2f, rc.z), 70f, 3f, new Vector2(3f, 7f), 2.4f, 18f, 34f, new Color(0.8f, 0.95f, 1f, 0.5f), true);
            rp.Play();
        }
        int tries = 0;
        while (placed.Count < 40 && tries < 12000)
        {
            tries++;
            float a = Random.Range(a0, a1);
            bool nearGate = false;
            for (int gi = 0; gi < gates.Count; gi++) if (Mathf.Abs(a - gates[gi]) < 70f) nearGate = true;
            if (nearGate) continue;
            float lat = Mathf.Clamp(Gauss() * 200f, -450f, 450f);
            float dens = Mathf.PerlinNoise(a * 0.012f + 3.7f, (lat + 400f) * 0.012f + 9.1f);
            if (Random.value > dens * 1.9f) continue;
            Vector2 q = new Vector2(a, lat);
            bool ok = true;
            for (int i = 0; i < placed.Count; i++)
                if ((placed[i] - q).magnitude < 62f) { ok = false; break; }
            if (!ok) continue;
            placed.Add(q);
            Vector3 p = start + dir * a + perp * lat;
            AddObs(p, pm[Random.Range(0, 4)], 6.3f, false, Random.Range(0.7f, 1.6f));
            int sat = Random.Range(0, 3);
            for (int k = 0; k < sat; k++)
            {
                float ang = Random.value * Mathf.PI * 2f;
                float rr = Random.Range(20f, 28f);
                Vector3 sp = p + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rr;
                AddObs(sp, pm[Random.Range(0, 4)], 6.3f, false, Random.Range(0.35f, 0.6f));
            }
        }
        int mines = 0;
        tries = 0;
        while (mines < 26 && tries < 5000)
        {
            tries++;
            float a = Random.Range(a0 - 30f, a1 + 20f);
            float lat = Mathf.Clamp(Gauss() * 140f, -380f, 380f);
            Vector2 q = new Vector2(a, lat);
            bool ok = true;
            for (int i = 0; i < placed.Count; i++)
                if ((placed[i] - q).magnitude < 40f) { ok = false; break; }
            if (!ok) continue;
            placed.Add(q);
            Obs mo = AddObs(start + dir * a + perp * lat, mm, 1.6f, true, 1f);
            if (Random.value < 0.25f)
            {
                mo.perp = perp;
                mo.amp = Random.Range(25f, 60f);
                mo.spd = Random.Range(0.3f, 0.6f);
                mo.ph = Random.value * 6f;
            }
            mines++;
        }
        Random.state = keep;
    }

    void CrashFx(Vector3 at, bool mine)
    {
        Play(mine ? "mine_blast" : "hull_crash", 1f, mine ? 1f : 0.7f);
        ParticleSystem sp = Foam("Crash Fx", null, new Vector3(at.x, seaY, at.z), 300f, 14f, new Vector2(2f, 5f), 1.3f, 45f, 2f, mine ? new Color(1f, 0.85f, 0.6f, 0.9f) : new Color(1f, 1f, 1f, 0.85f), true);
        sp.Play();
        Destroy(sp.gameObject, 2.5f);
    }

    bool BlockedAt(Vector3 p, float r)
    {
        Collider[] cs = Physics.OverlapSphere(new Vector3(p.x, seaY + 6f, p.z), r, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < cs.Length; i++)
        {
            if (cs[i].bounds.max.y < seaY + 0.8f) continue;
            if (dolphin != null && cs[i].transform.IsChildOf(dolphin)) continue;
            if (cs[i].GetComponentInParent<PlayerController>() != null) continue;
            if (cs[i].GetComponentInParent<SeaSerpent>() != null) continue;
            return true;
        }
        return false;
    }

    bool OpenWater(Vector3 p)
    {
        for (int oi = 0; oi < obs.Count; oi++)
        {
            Vector3 dv = new Vector3(p.x - obs[oi].p.x, 0f, p.z - obs[oi].p.z);
            if (dv.magnitude < obs[oi].r + 70f) return false;
        }
        if (BlockedAt(p, 110f)) return false;
        Vector3[] pts = { Vector3.zero, Vector3.forward * 70f, Vector3.back * 70f, Vector3.left * 70f, Vector3.right * 70f };
        for (int i = 0; i < pts.Length; i++)
        {
            Vector3 q = p + pts[i];
            RaycastHit hit;
            if (Physics.Raycast(new Vector3(q.x, seaY + 400f, q.z), Vector3.down, out hit, 800f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y > seaY + 0.8f) return false;
        }
        return true;
    }

    Vector3 PickSerpentSpot(Vector3 fwd)
    {
        Vector3 origin = new Vector3(pos.x, seaY, pos.z);
        float[] dists = { 160f, 210f, 270f, 340f };
        float[] angs = { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 150f, -150f, 180f };
        Vector3 best = origin - fwd * 340f;
        for (int di = 0; di < dists.Length; di++)
        {
            for (int ai = 0; ai < angs.Length; ai++)
            {
                Vector3 dir = Quaternion.Euler(0f, angs[ai], 0f) * (-fwd);
                Vector3 p = origin + dir * dists[di];
                p.y = seaY;
                if (OpenWater(p)) return p;
            }
        }
        best.y = seaY;
        return best;
    }

    void SpawnSerpent()
    {
        GameObject g = new GameObject("Sea Serpent");
        serp = g.AddComponent<SeaSerpent>();
        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 sp = PickSerpentSpot(fwd);
        serp.Init(mat, glow, soft, seaY, sp, fwd);
        serp.frozen = true;
        serp.Rise = 42f;
        serp.target = dolphin;
        serp.Sfx = (cl, v, pt) => Play(cl, v, pt);
        Play("monster_huh", 1f, 0.45f);
        Play("whirlpool_loop", 0.6f, 0.8f);
        ParticleSystem fx = Foam("Serpent Spawn", null, sp, 400f, 16f, new Vector2(3f, 8f), 1.8f, 50f, 5f, new Color(1f, 1f, 1f, 0.85f), true);
        fx.Play();
        Destroy(fx.gameObject, 3f);
    }

    IEnumerator SerpentIntro()
    {
        SpawnSerpent();
        cine = NewCam();
        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, fwd);
        float dur = 5.2f;
        Vector3 hp0 = serp.HeadPos;
        float camSide = 1f;
        if (BlockedAt(new Vector3(hp0.x, seaY, hp0.z) + side * 150f + fwd * 70f, 45f) && !BlockedAt(new Vector3(hp0.x, seaY, hp0.z) - side * 150f + fwd * 70f, 45f)) camSide = -1f;
        introBars = true;
        title = null;
        Play("monster_huh", 1f, 0.4f);
        Play("geyser_rumble", 0.8f, 0.7f);
        Vector3 camPos = cine.transform.position;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float dt = Time.deltaTime;
            speed = Mathf.MoveTowards(speed, 16f, 20f * dt);
            pos += fwd * speed * dt;
            dolphin.position = new Vector3(pos.x, OceanSurface.Height(new Vector3(pos.x, 0f, pos.z)) - 0.12f, pos.z);
            dolphin.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 2.2f) * 3f, yaw, 0f);
            float k = t / dur;
            serp.Rise = Mathf.Lerp(42f, 5f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.4f)));
            if (k > 0.35f && title == null)
            {
                title = "THE LEVIATHAN";
                subtitle = "SCOURGE OF THE OPEN SEA";
                titleAlpha = 3.2f;
                Play("arrival_sting", 0.8f, 0.7f);
                Play("monster_huh", 1f, 0.32f);
                Play("leviathan_roar", 1f, 1f);
            }
            Vector3 sh = serp.HeadPos;
            Vector3 want = new Vector3(sh.x, seaY, sh.z) + side * camSide * 230f + Vector3.up * 60f + fwd * 100f;
            camPos = Vector3.Lerp(camPos, want, dt * 3f);
            cine.transform.position = camPos;
            Vector3 look = new Vector3(sh.x, seaY + 14f - serp.Rise * 0.5f, sh.z);
            cine.transform.rotation = Quaternion.Slerp(cine.transform.rotation, Quaternion.LookRotation(look - camPos), dt * 5f);
            yield return null;
        }
        serp.Rise = 5f;
        serp.frozen = false;
        introBars = false;
        CheckpointManager.ShowToast("OUTRUN THE LEVIATHAN", "STEER AROUND THE ROCKS AND MINES - SHIFT TO BOOST");
        StartCoroutine(GiveBack(1.1f));
    }

    IEnumerator Bitten()
    {
        ClearSpit();
        Vector3 victim = player.transform.position;
        Vector3 dirF = Flat(victim - serp.HeadPos);
        if (dirF.sqrMagnitude < 1f) dirF = Flat(dolphin.forward);
        dirF.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, dirF);
        serp.BeginFinisher(victim);
        Play("leviathan_roar", 1f, 0.9f);
        Camera cam = NewCam();
        cam.fieldOfView = 58f;
        Vector3 camPos = victim + side * 46f + Vector3.up * 13f + dirF * 10f;
        cam.transform.position = camPos;
        cam.transform.rotation = Quaternion.LookRotation(victim + Vector3.up * 8f - camPos);
        float t = 0f;
        bool roared = false;
        while (!serp.FinishHit)
        {
            t += Time.deltaTime;
            if (!roared && t > 1.2f)
            {
                roared = true;
                Play("leviathan_roar", 1f, 0.7f);
                Play("monster_chomp", 0.8f, 0.5f);
            }
            Vector3 look = Vector3.Lerp(victim + Vector3.up * 8f, serp.FinHead, Mathf.Clamp01((t - 0.9f) * 0.5f) * 0.55f);
            Vector3 cp = camPos + Random.insideUnitSphere * (t > 0.9f ? 0.25f : 0.05f);
            cam.transform.position = cp;
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(look - cp), Time.deltaTime * 4f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 52f, Time.deltaTime);
            yield return null;
        }
        Play("hull_crash", 1f, 0.4f);
        Play("monster_chomp", 1f, 0.45f);
        Play("mine_blast", 1f, 0.5f);
        ParticleSystem splash = Foam("Leviathan Splash", null, new Vector3(victim.x, seaY, victim.z), 700f, 42f, new Vector2(8f, 22f), 2.4f, 38f, 16f, new Color(1f, 1f, 1f, 0.75f), true);
        splash.Play();
        Destroy(splash.gameObject, 6f);
        flashCol = Color.white;
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.18f)
        {
            flash = k;
            cam.transform.position = camPos + Random.insideUnitSphere * 1.4f;
            yield return null;
        }
        flash = 1f;
        flashCol = new Color(0.45f, 0f, 0.02f);
        yield return new WaitForSeconds(0.4f);
        splash.Stop();
        player.transform.SetParent(null, true);
        Physics.SyncTransforms();
        if (player.Body != null) player.Body.enabled = true;
        player.enabled = true;
        player.Kill();
        Destroy(cam.gameObject, 3f);
    }

    void FogK(float k)
    {
        if (!RenderSettings.fog) return;
        if (!fogSaved)
        {
            fogSaved = true;
            fogDen0 = RenderSettings.fogDensity;
            fogEnd0 = RenderSettings.fogEndDistance;
        }
        if (RenderSettings.fogMode == FogMode.Linear) RenderSettings.fogEndDistance = Mathf.Lerp(fogEnd0 * 10f, fogEnd0, k);
        else RenderSettings.fogDensity = fogDen0 * k;
    }

    IEnumerator FogBack()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / 2.5f)
        {
            FogK(Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        FogK(1f);
    }

    IEnumerator RiseIsland()
    {
        Play("geyser_rumble", 1f, 0.6f);
        ParticleSystem foam = Foam("Island Foam", null, islandCenter, 160f, 5f, new Vector2(3f, 7f), 2.2f, 55f, islandRadius * 0.8f, new Color(1f, 1f, 1f, 0.55f), true);
        foam.Play();
        float y0 = seaY - 11f;
        Vector3 bp = island.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 7f)
        {
            float s = Mathf.SmoothStep(0f, 1f, t);
            island.position = new Vector3(bp.x, Mathf.Lerp(y0, seaY, s), bp.z);
            if (beacon != null) beacon.localScale = new Vector3(1f, Mathf.Max(0.01f, s), 1f);
            yield return null;
        }
        island.position = new Vector3(bp.x, seaY, bp.z);
        foam.Stop();
        Destroy(foam.gameObject, 4f);
        islandUp = true;
    }

    IEnumerator Dive()
    {
        Vector3 H = dolphin.position;
        Vector3 S = H + toIsland * 120f;
        S.y = seaY + 0.5f;
        Vector3 P1 = H + toIsland * 45f;
        Vector3 P2 = S - toIsland * 25f + Vector3.up * 38f;
        Vector3 P3 = S + toIsland * 10f;
        hovering = false;
        cine = NewCam();
        Play("whirlpool_loop", 0.7f, 1.4f);
        Vector3 camPos = cine.transform.position;
        float dur = 4.6f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
        {
            float e = t * t * (1.6f - 0.6f * t);
            float u = 1f - e;
            Vector3 pt = u * u * u * H + 3f * u * u * e * P1 + 3f * u * e * e * P2 + e * e * e * P3;
            float e2 = Mathf.Min(1f, e + 0.02f);
            float u2 = 1f - e2;
            Vector3 pt2 = u2 * u2 * u2 * H + 3f * u2 * u2 * e2 * P1 + 3f * u2 * e2 * e2 * P2 + e2 * e2 * e2 * P3;
            Vector3 tan = (pt2 - pt).normalized;
            dolphin.position = pt;
            dolphin.rotation = Quaternion.LookRotation(tan, Vector3.up);
            player.transform.rotation = Quaternion.Euler(0f, dolphin.eulerAngles.y, 0f);
            wag = Mathf.Sin(Time.time * 14f) * 18f;
            Vector3 want = pt - tan * 14f + Vector3.up * 5f + Vector3.Cross(Vector3.up, tan) * 3f;
            camPos = Vector3.Lerp(camPos, want, Time.deltaTime * 4f);
            cine.transform.position = camPos;
            cine.transform.rotation = Quaternion.Slerp(cine.transform.rotation, Quaternion.LookRotation(pt + tan * 3f - camPos), Time.deltaTime * 6f);
            if (spout != null) spout.localScale = new Vector3(1f, Mathf.Lerp(1f, 0f, Mathf.Clamp01(t * 2f)), 1f);
            yield return null;
        }
        if (spout != null) Destroy(spout.gameObject);
        Play("hull_crash", 0.8f, 0.8f);
        Play("oar_splash", 1f, 0.7f);
        ParticleSystem sp = Foam("Splash", null, S, 400f, 16f, new Vector2(2f, 6f), 1.6f, 50f, 3f, new Color(1f, 1f, 1f, 0.8f), true);
        sp.Play();
        Destroy(sp.gameObject, 3f);
        pos = new Vector3(dolphin.position.x, 0f, dolphin.position.z);
        yaw = Mathf.Atan2(toIsland.x, toIsland.z) * Mathf.Rad2Deg;
        speed = 20f;
        player.transform.SetParent(dolphin, true);
        StartCoroutine(BoatRower.AimCamera(yaw));
        yield return StartCoroutine(GiveBack(1.2f));
    }

    IEnumerator Ride()
    {
        riding = true;
        rideT = 0f;
        bars = 0f;
        prompt = null;
        hudHint = "RIDE";
        OceanSurface os = OceanSurface.Instance;
        CheckpointManager.ShowToast("STEER THE DOLPHIN", "W/S SPEED  -  A/D TURN  -  SHIFT BOOST  -  SPACE LEAP");
        Vector3 c = Flat(islandCenter);
        Vector3 start = pos;
        float d0 = (Flat(start) - c).magnitude;
        float lastLeap = -9f;
        while (true)
        {
#if UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.F9))
            {
                Vector3 sd = Flat(pos) - c;
                pos = c + sd.normalized * (swimLimit + 4f);
            }
#endif
            float dt = Time.deltaTime;
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            bool boost = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            yaw += h * turnRate * dt * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(speed / swimSpeed));
            float baseSpeed = boost ? boostSpeed : swimSpeed;
            float target = v > 0.1f ? baseSpeed : v < -0.1f ? 4f : swimSpeed * 0.55f;
            rideT += dt;
            if (hitT > 0f) { hitT -= dt; target = Mathf.Min(target, 6f); }
            speed = Mathf.MoveTowards(speed, target, 22f * dt);
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            pos += fwd * speed * dt;
            Vector3 off = Flat(pos) - c;
            if (off.magnitude > 2600f) pos = c + off.normalized * 2600f;
            bank = Mathf.Lerp(bank, -h * 22f + (hitT > 0f ? Mathf.Sin(Time.time * 28f) * 25f : 0f), dt * 4f);
            leapGap -= dt;
            if (Input.GetKeyDown(KeyCode.Space) && leapT <= 0f && Time.time - lastLeap > 1.4f)
            {
                leapT = 1f;
                lastLeap = Time.time;
                Play("oar_splash", 0.8f, 1.4f);
                Chirp();
            }
            float arc = 0f;
            float pitch = 0f;
            if (leapT > 0f)
            {
                float k = 1f - leapT;
                leapT -= dt / 1.1f;
                arc = Mathf.Sin(k * Mathf.PI) * 3.6f;
                pitch = Mathf.Cos(k * Mathf.PI) * -28f;
                if (leapT <= 0f)
                {
                    Play("oar_splash", 0.9f, 0.8f);
                    ParticleSystem sp = Foam("Splash", null, new Vector3(pos.x, seaY, pos.z), 220f, 10f, new Vector2(1.5f, 4f), 1.2f, 45f, 2f, new Color(1f, 1f, 1f, 0.8f), true);
                    sp.Play();
                    Destroy(sp.gameObject, 2.5f);
                    leapT = 0f;
                }
            }
            else
            {
                pitch = Mathf.Sin(Time.time * 2.2f) * 3f + Mathf.Clamp(speed - 20f, 0f, 30f) * -0.2f;
            }
            for (int oi = obs.Count - 1; oi >= 0; oi--)
            {
                Obs o = obs[oi];
                Vector3 dv = new Vector3(pos.x - o.p.x, 0f, pos.z - o.p.z);
                float dd = dv.magnitude;
                if (!o.mine && dd < o.r + 2.2f)
                {
                    Vector3 nrm = dd > 0.01f ? dv / dd : -(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
                    pos = new Vector3(o.p.x, 0f, o.p.z) + nrm * (o.r + 2.6f);
                    speed = 3f;
                    hitT = 1.2f;
                    CrashFx(pos, false);
                }
                else if (o.mine && dd < o.r + 1.8f && arc < 1.4f)
                {
                    speed = 3f;
                    hitT = 1.0f;
                    CrashFx(o.tr.position, true);
                    Destroy(o.tr.gameObject);
                    obs.RemoveAt(oi);
                }
            }
            for (int ri = 0; ri < rips.Count; ri++)
            {
                Vector4 rv = rips[ri];
                float rd = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(rv.x, rv.y));
                if (rd < rv.w) pos += ripPerp * rv.z * 20f * (1f - rd / rv.w) * dt;
            }
            if (serp == null && rideT > 9f)
            {
                yield return StartCoroutine(SerpentIntro());
                continue;
            }
            if (serp != null)
            {
                serpDist = (new Vector3(serp.HeadPos.x, 0f, serp.HeadPos.z) - new Vector3(pos.x, 0f, pos.z)).magnitude;
                if (serp.Caught)
                {
                    yield return StartCoroutine(Bitten());
                    caught = true;
                    break;
                }
            }
            SpitTick(dt, c, d0);
            Vector3 flat = new Vector3(pos.x, 0f, pos.z);
            float wy = os != null ? OceanSurface.Height(flat) : seaY;
            dolphin.position = new Vector3(pos.x, wy - 0.12f + arc + Mathf.Sin(Time.time * 3f) * 0.05f, pos.z);
            dolphin.rotation = Quaternion.Euler(pitch, yaw, bank);
            if (wake != null)
            {
                ParticleSystem.EmissionModule em = wake.emission;
                em.rateOverTime = leapT > 0f ? 0f : Mathf.Clamp(speed * 3f, 0f, 120f);
            }
            if ((Flat(pos) - c).magnitude < swimLimit + 8f) break;
            yield return null;
        }
        riding = false;
        hudHint = null;
        ClearSpit();
    }

    LineRenderer VenomRing(Vector3 center, float r)
    {
        GameObject g = new GameObject("Venom Ring");
        LineRenderer lr = g.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        int seg = 40;
        lr.positionCount = seg;
        for (int i = 0; i < seg; i++)
        {
            float an = i / (float)seg * Mathf.PI * 2f;
            lr.SetPosition(i, new Vector3(center.x + Mathf.Cos(an) * r, seaY + 0.5f, center.z + Mathf.Sin(an) * r));
        }
        lr.startWidth = lr.endWidth = 1.2f;
        Material m = new Material(Shader.Find("Sprites/Default"));
        m.renderQueue = 3150;
        lr.sharedMaterial = m;
        lr.startColor = lr.endColor = Venom;
        return lr;
    }

    void LaunchSpit(int i, int n)
    {
        Vector3 head = serp.HeadPos;
        Vector3 from = new Vector3(head.x, seaY + Mathf.Max(6f, serp.Rise + 5f), head.z);
        float d = Flat(from - pos).magnitude;
        float T = Mathf.Clamp(0.8f + d / 110f, 1.6f, 3f);
        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, fwd);
        Vector3 to = Flat(pos) + fwd * speed * T * 0.95f;
        if (n > 1) to += side * (i - (n - 1) * 0.5f) * 28f;
        else to += side * Random.Range(-5f, 5f);
        to.y = seaY;
        GameObject g = new GameObject("Venom Spit");
        g.transform.position = from;
        Foam("Venom Trail", g.transform, Vector3.zero, 110f, 1.5f, new Vector2(2.5f, 4.5f), 0.8f, 60f, 1f, Venom, true).Play();
        Foam("Venom Core", g.transform, Vector3.zero, 30f, 0.5f, new Vector2(6f, 8f), 0.3f, 20f, 0.5f, new Color(0.85f, 1f, 0.6f, 0.9f), true).Play();
        Light lt = g.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(0.5f, 1f, 0.2f);
        lt.range = 35f;
        lt.intensity = 2.5f;
        Spit s = new Spit();
        s.tr = g.transform;
        s.a = from;
        s.b = to;
        s.T = T;
        s.h = Mathf.Clamp(d * 0.25f, 25f, 70f);
        s.ring = VenomRing(to, 10f);
        spits.Add(s);
        Play("geyser_rumble", 0.7f, 1.5f);
        Play("monster_huh", 0.6f, 0.6f);
    }

    void VenomHit()
    {
        if (hitT > 0f || dolphin.position.y > seaY + 1.4f) return;
        speed = 3f;
        hitT = 1.1f;
        Play("hull_crash", 0.6f, 1.3f);
        ParticleSystem sp = Foam("Venom Hit", null, new Vector3(pos.x, seaY, pos.z), 300f, 12f, new Vector2(2f, 5f), 1.3f, 45f, 2f, Venom, true);
        sp.Play();
        Destroy(sp.gameObject, 2.5f);
    }

    void SpitTick(float dt, Vector3 c, float d0)
    {
        bool active = serp != null && !serp.frozen && !serp.dismissed && !serp.Caught;
        if (active)
        {
            float prog = Mathf.Clamp01(1f - (Flat(pos) - c).magnitude / Mathf.Max(1f, d0));
            spitCd -= dt;
            if (spitCd <= 0f)
            {
                spitCd = Mathf.Lerp(6f, 1.6f, prog) * Random.Range(0.85f, 1.2f);
                int n = 1 + (prog > 0.4f ? 1 : 0) + (prog > 0.75f ? 1 : 0);
                for (int i = 0; i < n; i++) LaunchSpit(i, n);
            }
        }
        for (int i = spits.Count - 1; i >= 0; i--)
        {
            Spit s = spits[i];
            s.t += dt;
            float k = s.t / s.T;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 14f);
            Color rc = new Color(Venom.r, Venom.g, Venom.b, Mathf.Lerp(0.35f, 1f, k) * (0.6f + 0.4f * pulse));
            s.ring.startColor = s.ring.endColor = rc;
            if (k < 1f)
            {
                s.tr.position = Vector3.Lerp(s.a, s.b, k) + Vector3.up * s.h * 4f * k * (1f - k);
                continue;
            }
            Foam("Venom Burst", null, s.b, 400f, 14f, new Vector2(3f, 7f), 1.4f, 55f, 3f, Venom, true).Play();
            Play("oar_splash", 1f, 0.6f);
            foreach (ParticleSystem ps in s.tr.GetComponentsInChildren<ParticleSystem>())
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                ps.transform.SetParent(null, true);
                Destroy(ps.gameObject, 1.5f);
            }
            Destroy(s.tr.gameObject);
            Destroy(s.ring.gameObject);
            spits.RemoveAt(i);
            Puddle pd = new Puddle();
            pd.p = s.b;
            pd.life = 3.5f;
            pd.ring = VenomRing(s.b, 10f);
            ParticleSystem pp = Foam("Venom Puddle", null, s.b + Vector3.up * 0.4f, 70f, 1.5f, new Vector2(5f, 9f), 1.6f, 80f, 9f, new Color(0.45f, 1f, 0.25f, 0.55f), true);
            pp.Play();
            pd.tr = pp.transform;
            puddles.Add(pd);
            if (Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(s.b.x, s.b.z)) < 10f) VenomHit();
        }
        for (int i = puddles.Count - 1; i >= 0; i--)
        {
            Puddle pd = puddles[i];
            pd.life -= dt;
            if (pd.life <= 0f)
            {
                pd.tr.GetComponent<ParticleSystem>().Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(pd.tr.gameObject, 2f);
                Destroy(pd.ring.gameObject);
                puddles.RemoveAt(i);
                continue;
            }
            float a = Mathf.Clamp01(pd.life / 1.2f);
            pd.ring.startColor = pd.ring.endColor = new Color(Venom.r, Venom.g, Venom.b, 0.7f * a);
            if (Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(pd.p.x, pd.p.z)) < 10f) VenomHit();
        }
    }

    void ClearSpit()
    {
        for (int i = 0; i < spits.Count; i++)
        {
            if (spits[i].tr != null) Destroy(spits[i].tr.gameObject);
            if (spits[i].ring != null) Destroy(spits[i].ring.gameObject);
        }
        for (int i = 0; i < puddles.Count; i++)
        {
            if (puddles[i].tr != null) Destroy(puddles[i].tr.gameObject);
            if (puddles[i].ring != null) Destroy(puddles[i].ring.gameObject);
        }
        spits.Clear();
        puddles.Clear();
    }

    IEnumerator ShowPlayer()
    {
        for (float t = 0f; t < 6f; t += Time.deltaTime)
        {
            player.transform.localScale = playerScale0;
            foreach (Animator an in player.GetComponentsInChildren<Animator>(true))
            {
                an.enabled = true;
                an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            foreach (Renderer pr in player.GetComponentsInChildren<Renderer>(true))
            {
                pr.gameObject.SetActive(true);
                pr.enabled = true;
                SkinnedMeshRenderer sk = pr as SkinnedMeshRenderer;
                if (sk != null) sk.updateWhenOffscreen = true;
            }
            yield return null;
        }
        int n = 0;
        string info = "";
        foreach (Renderer pr in player.GetComponentsInChildren<Renderer>(true))
        {
            n++;
            info += pr.name + " en=" + pr.enabled + " vis=" + pr.isVisible + " lay=" + pr.gameObject.layer + " b=" + pr.bounds.size + "; ";
        }
        Debug.Log("[Level3] player renderers " + n + " scale=" + player.transform.lossyScale + " pos=" + player.transform.position + " " + info);
    }

    IEnumerator Arrive()
    {
        if (serp != null) serp.dismissed = true;
        serpDist = 999f;
        Chirp();
        CheckpointManager.ShowToast("LANDFALL", "");
        Play("arrival_sting", 0.7f, 1f);
        while (speed > 0.5f)
        {
            speed = Mathf.MoveTowards(speed, 0f, 18f * Time.deltaTime);
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            pos += fwd * speed * Time.deltaTime;
            dolphin.position = new Vector3(pos.x, OceanSurface.Height(new Vector3(pos.x, 0f, pos.z)) - 0.12f, pos.z);
            yield return null;
        }
        Vector3 dst = landWorld + Vector3.up * 0.9f;
        player.transform.SetParent(null, true);
        Vector3 from = player.transform.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f)
        {
            player.transform.position = Vector3.Lerp(from, dst, Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 2.2f;
            yield return null;
        }
        player.transform.position = dst;
        Physics.SyncTransforms();
        if (player.Body != null) player.Body.enabled = true;
        player.enabled = true;
        Vector3 lookDir = Flat(islandCenter - landWorld).normalized;
        StartCoroutine(BoatRower.AimCamera(Mathf.Atan2(lookDir.x, lookDir.z) * Mathf.Rad2Deg));
        mounted = false;
        DetachRide();
        player.transform.SetParent(null, true);
        player.transform.localScale = playerScale0;
        player.transform.rotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
        StartCoroutine(ShowPlayer());
        StartCoroutine(Say("A door is hidden somewhere underground. Search the island!", 1.4f));
        StartCoroutine(Leave());
    }

    IEnumerator Leave()
    {
        Vector3 p = dolphin.position;
        Vector3 fwd = Quaternion.Euler(0f, yaw + 180f, 0f) * Vector3.forward;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 2.2f)
        {
            Vector3 q = p + fwd * t * 40f;
            float arc = Mathf.Sin(Mathf.Clamp01(t * 1.6f) * Mathf.PI) * 5f;
            dolphin.position = new Vector3(q.x, seaY + arc - (t > 0.65f ? (t - 0.65f) * 12f : 0f), q.z);
            dolphin.rotation = Quaternion.LookRotation(fwd + Vector3.up * Mathf.Cos(Mathf.Clamp01(t * 1.6f) * Mathf.PI) * 0.8f);
            yield return null;
        }
        Destroy(dolphin.gameObject);
    }

    IEnumerator Explore()
    {
        exploring = true;
        bool open = false;
        float searchStart = Time.time;
        Vector3 pitWorld = new Vector3(island.position.x + pitC.x, 0f, island.position.z + pitC.y);
        while (!ended)
        {
            Vector3 pp = player.transform.position;
            float dDoor = Vector3.Distance(pp, doorWorld + Vector3.up * 1f);
            if (OceanSurface.Instance != null)
            {
                float hd = Vector2.Distance(new Vector2(pp.x, pp.z), new Vector2(pitWorld.x, pitWorld.z));
                bool inPit = hd < 16f && pp.y < seaY + PitTop + 1.5f;
                OceanSurface.Instance.killPlayer = !inPit;
                if (inPit != pitShadowOff)
                {
                    pitShadowOff = inPit;
                    foreach (Renderer pr in player.GetComponentsInChildren<Renderer>(true))
                        pr.shadowCastingMode = inPit ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                }
            }
            if (hudHint == null && Time.time - searchStart > 150f) hudHint = "FIND";
            prompt = null;
            if (!open && dDoor < 4.2f)
            {
                prompt = "[F]  OPEN THE DOOR";
                if (Input.GetKeyDown(KeyCode.F))
                {
                    open = true;
                    prompt = null;
                    StartCoroutine(OpenDoor());
                }
            }
            if (open && pp.z > island.position.z + pitC.y + 6.3f && Mathf.Abs(pp.x - (island.position.x + pitC.x)) < 2.4f && pp.y < seaY + PitTop - 1f)
            {
                ended = true;
                break;
            }
            yield return null;
        }
        if (OceanSurface.Instance != null) OceanSurface.Instance.killPlayer = false;
        prompt = null;
        hudHint = null;
        player.enabled = false;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
        {
            flash = t;
            yield return null;
        }
        flash = 1f;
        king.EndLevel();
        yield return new WaitForSeconds(1.1f);
        flash = 0f;
    }

    IEnumerator OpenDoor()
    {
        Play("door_unlock", 0.9f, 1f);
        yield return new WaitForSeconds(0.5f);
        Play("door_creak", 0.9f, 0.9f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 2.2f)
        {
            float s = Mathf.SmoothStep(0f, 1f, t);
            doorPivot.localRotation = Quaternion.Euler(0f, 100f * s, 0f);
            if (doorLight != null) doorLight.intensity = Mathf.Lerp(1.4f, 3.2f, s);
            yield return null;
        }
        if (doorBlock != null) doorBlock.enabled = false;
        Play("door_flash", 0.7f, 1f);
        CheckpointManager.ShowToast("THE DOOR IS OPEN", "GO INSIDE");
    }

    void LateUpdate()
    {
        titleAlpha = Mathf.MoveTowards(titleAlpha, 0f, Time.deltaTime * 0.3f);
        if (dolphin == null || tail == null) return;
        float rate = riding ? 6f + speed * 0.12f : 5f;
        float amp = riding ? 8f + speed * 0.35f : 14f;
        tail.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * rate) * amp, 0f, 0f);
        flukes.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * rate - 1.1f) * amp * 0.7f, 0f, 0f);
        if (hovering && !riding)
        {
            dolphin.position = new Vector3(hover.x, OceanSurface.Height(hover) - 0.12f + Mathf.Sin(Time.time * 1.7f) * 0.06f, hover.z);
            dolphin.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.3f) * 3f - 4f, yaw, Mathf.Sin(Time.time * 0.9f) * 3f);
        }
        if (spout != null && hovering)
        {
            spout.position = new Vector3(hover.x, seaY, hover.z);
        }
        for (int i = 0; i < obs.Count; i++)
        {
            Obs o = obs[i];
            if (!o.mine || o.tr == null) continue;
            if (o.amp > 0f) o.p = o.b + o.perp * Mathf.Sin(Time.time * o.spd + o.ph) * o.amp;
            o.tr.position = new Vector3(o.p.x, OceanSurface.Height(o.p) + 0.5f + Mathf.Sin(Time.time * 1.6f + i) * 0.25f, o.p.z);
            o.tr.Rotate(0f, 20f * Time.deltaTime, 0f, Space.World);
        }
        if (doorLight != null && island != null && !exploring)
            doorLight.intensity = 1.2f + Mathf.Sin(Time.time * 3f) * 0.3f;
        if (beacon != null && islandUp)
        {
            Color c = glow.color;
            glow.color = new Color(c.r, c.g, c.b, 0.7f + 0.3f * Mathf.Sin(Time.time * 2f));
        }
    }

    GUIStyle Style(int size, TextAnchor a, Color col)
    {
        GUIStyle g = new GUIStyle(GUI.skin.label);
        g.alignment = a;
        g.fontSize = size;
        g.fontStyle = FontStyle.Bold;
        g.normal.textColor = col;
        g.wordWrap = true;
        if (font != null) g.font = font;
        return g;
    }

    void Round(Rect r, Color c, float rad)
    {
        GUI.DrawTexture(r, KeyDoorBoot.White, ScaleMode.StretchToFill, true, 0f, c, Vector4.zero, new Vector4(rad, rad, rad, rad));
    }

    void Ring(Rect r, Color c, float rad, float w)
    {
        GUI.DrawTexture(r, KeyDoorBoot.White, ScaleMode.StretchToFill, true, 0f, c, new Vector4(w, w, w, w), new Vector4(rad, rad, rad, rad));
    }

    void OnGUI()
    {
        if (island == null || Camera.main == null) return;
        GUI.depth = -110;
        float W = Screen.width, H = Screen.height, u = H / 1080f;
        Color prev = GUI.color;
        GUI.color = Color.white;

        if ((cine != null && !riding) || introBars)
        {
            float b = 90f * u;
            GUI.DrawTexture(new Rect(0f, 0f, W, b), KeyDoorBoot.White, ScaleMode.StretchToFill, false, 0f, Color.black, 0f, 0f);
            GUI.DrawTexture(new Rect(0f, H - b, W, b), KeyDoorBoot.White, ScaleMode.StretchToFill, false, 0f, Color.black, 0f, 0f);
        }

        if (!string.IsNullOrEmpty(line) && lineAlpha > 0f)
        {
            int shown = Mathf.Min(line.Length, Mathf.FloorToInt(lineT * 38f));
            float w = 920f * u, h = 118f * u;
            Rect r = new Rect((W - w) * 0.5f, H - 190f * u, w, h);
            Color pc = PanelCol; pc.a *= lineAlpha;
            Round(r, pc, 16f * u);
            Color bc = Brass; bc.a = lineAlpha;
            Ring(r, bc, 16f * u, 2f * u);
            Round(new Rect(r.x + 20f * u, r.y + 16f * u, 6f * u, h - 32f * u), bc, 3f * u);
            Color nc = bc;
            GUI.Label(new Rect(r.x + 44f * u, r.y + 10f * u, w - 60f * u, 30f * u), "DOLPHIN", Style(Mathf.RoundToInt(20f * u), TextAnchor.MiddleLeft, nc));
            Color tc = new Color(1f, 0.97f, 0.88f, lineAlpha);
            GUI.Label(new Rect(r.x + 44f * u, r.y + 42f * u, w - 70f * u, h - 50f * u), line.Substring(0, shown), Style(Mathf.RoundToInt(28f * u), TextAnchor.UpperLeft, tc));
        }

        if (!string.IsNullOrEmpty(prompt))
        {
            float w = 520f * u, h = 64f * u;
            Rect r = new Rect((W - w) * 0.5f, H * 0.72f, w, h);
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 5f);
            Round(r, PanelCol, h * 0.5f);
            Color bc = Brass; bc.a = pulse;
            Ring(r, bc, h * 0.5f, 2.5f * u);
            GUI.Label(r, prompt, Style(Mathf.RoundToInt(28f * u), TextAnchor.MiddleCenter, new Color(1f, 0.93f, 0.7f, 1f)));
        }

        if (hudHint != null)
        {
            Vector3 tgt = riding ? Flat(islandCenter) : (doorWorld);
            Vector3 cam = Camera.main.transform.position;
            Vector3 cf = Flat(Camera.main.transform.forward).normalized;
            Vector3 dv = Flat(tgt - cam);
            float dist = riding ? (Flat(pos) - Flat(islandCenter)).magnitude - swimLimit : dv.magnitude;
            if (!(exploring && dist < 6f))
            {
                float ang = Vector3.SignedAngle(cf, dv.normalized, Vector3.up);
                float w = 300f * u, h = 118f * u;
                Rect r = new Rect((W - w) * 0.5f, 26f * u, w, h);
                Round(r, PanelCol, 14f * u);
                Ring(r, Brass, 14f * u, 2f * u);
                Matrix4x4 m = GUI.matrix;
                Vector2 pivot = new Vector2(r.x + 52f * u, r.y + h * 0.5f);
                GUIUtility.RotateAroundPivot(ang, pivot);
                GUI.color = Brass;
                GUI.DrawTexture(new Rect(pivot.x - 28f * u, pivot.y - 28f * u, 56f * u, 56f * u), arrowTex);
                GUI.matrix = m;
                GUI.color = Color.white;
                string t1 = riding ? "THE ISLAND" : "THE HIDDEN DOOR";
                GUI.Label(new Rect(r.x + 96f * u, r.y + 12f * u, w - 106f * u, 34f * u), t1, Style(Mathf.RoundToInt(22f * u), TextAnchor.MiddleLeft, Brass));
                GUI.Label(new Rect(r.x + 96f * u, r.y + 44f * u, w - 106f * u, 40f * u), Mathf.Max(0, Mathf.RoundToInt(dist)) + " m", Style(Mathf.RoundToInt(34f * u), TextAnchor.MiddleLeft, new Color(1f, 0.97f, 0.88f, 1f)));
                if (riding)
                    GUI.Label(new Rect(r.x + 8f * u, r.y + h - 30f * u, w - 16f * u, 26f * u), "W/S SPEED   A/D TURN   SHIFT BOOST   SPACE LEAP", Style(Mathf.RoundToInt(13f * u), TextAnchor.MiddleCenter, new Color(0.8f, 0.85f, 0.85f, 0.9f)));
            }
        }

        if (titleAlpha > 0f && !string.IsNullOrEmpty(title))
        {
            float ta = Mathf.Clamp01(titleAlpha);
            Rect t1 = new Rect(0f, H * 0.14f, W, H * 0.12f);
            Rect t2 = new Rect(0f, H * 0.26f, W, H * 0.05f);
            GUIStyle ts = Style(Mathf.RoundToInt(H * 0.1f), TextAnchor.MiddleCenter, new Color(0f, 0f, 0f, ta * 0.8f));
            ts.wordWrap = false;
            ts.clipping = TextClipping.Overflow;
            GUI.Label(new Rect(t1.x + 3f, t1.y + 3f, t1.width, t1.height), title, ts);
            ts.normal.textColor = new Color(1f, 0.25f, 0.2f, ta);
            GUI.Label(t1, title, ts);
            GUIStyle ss = Style(Mathf.RoundToInt(H * 0.032f), TextAnchor.MiddleCenter, new Color(0f, 0f, 0f, ta * 0.8f));
            ss.wordWrap = false;
            ss.clipping = TextClipping.Overflow;
            GUI.Label(new Rect(t2.x + 2f, t2.y + 2f, t2.width, t2.height), subtitle, ss);
            ss.normal.textColor = new Color(1f, 0.9f, 0.8f, ta);
            GUI.Label(t2, subtitle, ss);
        }

        if (riding && serp != null && serpDist < 900f)
        {
            float w = 300f * u, h = 50f * u;
            Rect r = new Rect((W - w) * 0.5f, 26f * u + 126f * u, w, h);
            float danger = Mathf.Clamp01(1f - serpDist / 130f);
            Color ac = Color.Lerp(new Color(0.9f, 0.7f, 0.3f, 1f), new Color(1f, 0.2f, 0.15f, 1f), danger);
            Round(r, PanelCol, 12f * u);
            Ring(r, ac, 12f * u, 2f * u);
            GUI.Label(new Rect(r.x + 14f * u, r.y + 3f * u, w * 0.62f, 26f * u), "SEA SERPENT", Style(Mathf.RoundToInt(17f * u), TextAnchor.MiddleLeft, ac));
            GUI.Label(new Rect(r.x + w * 0.55f, r.y + 3f * u, w * 0.42f, 26f * u), Mathf.RoundToInt(serpDist) + " m", Style(Mathf.RoundToInt(20f * u), TextAnchor.MiddleRight, new Color(1f, 0.97f, 0.88f, 1f)));
            Round(new Rect(r.x + 14f * u, r.y + h - 16f * u, w - 28f * u, 8f * u), new Color(0f, 0f, 0f, 0.5f), 4f * u);
            Round(new Rect(r.x + 14f * u, r.y + h - 16f * u, (w - 28f * u) * danger, 8f * u), ac, 4f * u);
            if (danger > 0.7f)
            {
                float a = (danger - 0.7f) / 0.3f * (0.25f + 0.1f * Mathf.Sin(Time.time * 10f));
                Color vc = new Color(1f, 0f, 0f, a);
                float e = 90f * u;
                GUI.DrawTexture(new Rect(0f, 0f, W, e), KeyDoorBoot.White, ScaleMode.StretchToFill, true, 0f, vc, 0f, 0f);
                GUI.DrawTexture(new Rect(0f, H - e, W, e), KeyDoorBoot.White, ScaleMode.StretchToFill, true, 0f, vc, 0f, 0f);
            }
        }

        if (flash > 0f)
        {
            GUI.DrawTexture(new Rect(0f, 0f, W, H), KeyDoorBoot.White, ScaleMode.StretchToFill, false, 0f, new Color(flashCol.r, flashCol.g, flashCol.b, Mathf.Clamp01(flash)), 0f, 0f);
        }
        GUI.color = prev;
    }

    void OnDestroy()
    {
        InEnding = false;
        ClearSpit();
        if (fogSaved) FogK(1f);
        if (island != null) Destroy(island.gameObject);
        if (spout != null) Destroy(spout.gameObject);
        if (dolphin != null) Destroy(dolphin.gameObject);
        if (cine != null) Destroy(cine.gameObject);
        if (obsRoot != null) Destroy(obsRoot.gameObject);
        if (serp != null) Destroy(serp.gameObject);
    }
}
