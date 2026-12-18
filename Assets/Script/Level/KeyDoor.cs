using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class KeyDoorBoot
{
    public static bool HasKey;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        Setup(SceneManager.GetActiveScene());
    }

    static void OnLoaded(Scene s, LoadSceneMode m)
    {
        Setup(s);
    }

    static void Setup(Scene s)
    {
        if (s.name.ToLower().Contains("menu")) { HasKey = false; return; }
        foreach (GameObject g in s.GetRootGameObjects())
        {
            string n = g.name.ToLower();
            if ((n == "key" || n.StartsWith("key ")) && g.GetComponent<KeyPickup>() == null) g.AddComponent<KeyPickup>();
            if (n.StartsWith("door-rotate") && g.GetComponent<DoorExit>() == null) g.AddComponent<DoorExit>().nextScene = NextOf(s.name);
        }
    }

    public static string NextOf(string scene)
    {
        System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(scene, @"(\d+)\s*$");
        int n = m.Success ? int.Parse(m.Groups[1].Value) : 2;
        return "Level " + (n + 1);
    }

    public static AudioClip Tone(string name, float len, float[] freqs, float decay, float vol)
    {
        AudioClip clip = SoundBank.Load(name);
        return clip != null ? clip : SynthTools.Tone(name, len, freqs, decay, vol);
    }

    public static AudioClip Noise(string name, float len, float lowpass, float f0, float f1, float vol, float attack)
    {
        AudioClip clip = SoundBank.Load(name);
        return clip != null ? clip : SynthTools.Noise(name, len, lowpass, f0, f1, vol, attack);
    }

    static readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();

    public static GUIStyle Style(int size, Color c, TextAnchor a)
    {
        int key = size * 16 + (int)a;
        GUIStyle s;
        if (!styles.TryGetValue(key, out s))
        {
            s = new GUIStyle(GUI.skin.label);
            s.fontSize = size;
            s.fontStyle = FontStyle.Bold;
            s.alignment = a;
            styles[key] = s;
        }
        s.normal.textColor = c;
        return s;
    }

    public static void Outline(Rect r, string text, GUIStyle s, Color outline)
    {
        Color keep = s.normal.textColor;
        s.normal.textColor = outline;
        for (int x = -2; x <= 2; x += 2)
            for (int y = -2; y <= 2; y += 2)
                if (x != 0 || y != 0) GUI.Label(new Rect(r.x + x, r.y + y, r.width, r.height), text, s);
        s.normal.textColor = keep;
        GUI.Label(r, text, s);
    }

    static Texture2D white;
    public static Texture2D White
    {
        get
        {
            if (white == null)
            {
                white = new Texture2D(1, 1);
                white.SetPixel(0, 0, Color.white);
                white.Apply();
            }
            return white;
        }
    }
}

public class KeyPickup : MonoBehaviour
{
    public float pickupRadius = 1.8f;
    public float displaySize = 2.5f;
    public bool alwaysGoldKey = false;
    public float beamHeight = 45f;
    public Color glowColor = new Color(1f, 0.82f, 0.25f);

    static KeyPickup active;
    public static bool Exists { get { return active != null; } }

    Transform visual;
    Transform fx;
    Vector3 bottom;
    Vector3 basePos;
    float size = 1f;
    float t;
    bool taken;
    PlayerController player;
    LineRenderer beam, ring;
    Light lamp;
    ParticleSystem sparkle;
    AudioSource audioSrc;
    float toast;

    void Start()
    {
        if (KeyDoorBoot.HasKey) { gameObject.SetActive(false); return; }
        active = this;

        Bounds b = new Bounds(transform.position, Vector3.one);
        bool first = true;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        size = Mathf.Max(0.5f, b.size.magnitude);
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        bool batched = alwaysGoldKey;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
            if (r.isPartOfStaticBatch) batched = true;

        visual = new GameObject("Key Visual").transform;
        visual.position = b.center;
        if (batched)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            float groundLevel = b.min.y;
            visual.SetParent(null, true);
            visual.localScale = Vector3.one;
            BuildGoldKey(visual, displaySize);
            visual.position = new Vector3(b.center.x, groundLevel + displaySize * 0.45f + 0.4f, b.center.z);
            visual.SetParent(transform, true);
            b = new Bounds(visual.position, new Vector3(displaySize, displaySize * 0.45f, displaySize * 0.1f));
            b.Encapsulate(new Vector3(b.center.x, groundLevel, b.center.z));
            size = Mathf.Max(0.5f, displaySize * 0.7f);
        }
        else visual.SetParent(transform, true);
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform c = transform.GetChild(i);
            if (c != visual && !batched) c.SetParent(visual, true);
        }
        MeshFilter ownMf = GetComponent<MeshFilter>();
        MeshRenderer ownMr = GetComponent<MeshRenderer>();
        if (!batched && ownMf != null && ownMr != null && ownMr.enabled)
        {
            GameObject m = new GameObject("Mesh");
            m.transform.SetParent(transform, false);
            m.transform.SetParent(visual, true);
            m.AddComponent<MeshFilter>().sharedMesh = ownMf.sharedMesh;
            m.AddComponent<MeshRenderer>().sharedMaterials = ownMr.sharedMaterials;
            ownMr.enabled = false;
        }
        float groundY = b.min.y;
        float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (!batched && longest > 0.001f && longest < displaySize)
        {
            float f = displaySize / longest;
            visual.localScale *= f;
            float lift = b.extents.y * (f - 1f) + 0.4f;
            visual.position += Vector3.up * lift;
            b = new Bounds(b.center + Vector3.up * lift, b.size * f);
            size = Mathf.Max(0.5f, b.size.magnitude * 0.6f);
        }
        basePos = visual.localPosition;

        float s = size;
        bottom = new Vector3(b.center.x, groundY, b.center.z);
        fx = new GameObject("Key FX").transform;
        fx.position = bottom;

        beam = NewLine("Key Beam", 2, true);
        Vector3 beamFoot = new Vector3(b.center.x, b.max.y + 0.25f * size, b.center.z);
        beam.SetPosition(0, beamFoot);
        beam.SetPosition(1, beamFoot + Vector3.up * beamHeight);
        beam.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f));
        beam.widthMultiplier = s * 0.35f;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(glowColor, 0f), new GradientColorKey(glowColor, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.6f, 0.06f), new GradientAlphaKey(0.3f, 0.4f), new GradientAlphaKey(0f, 1f) });
        beam.colorGradient = g;

        ring = NewLine("Key Ring", 48, true);
        ring.loop = true;

        sparkle = CosmeticFX.Ps(fx, "Key Sparkle", CosmeticFX.Mat("star", true, 2.5f), 80);
        sparkle.transform.position = b.center;
        ParticleSystem.MainModule m2 = sparkle.main;
        m2.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        m2.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
        m2.startSize = new ParticleSystem.MinMaxCurve(0.1f * s, 0.25f * s);
        m2.startColor = glowColor;
        m2.gravityModifier = -0.1f;
        ParticleSystem.ShapeModule sh = sparkle.shape;
        sh.radius = s * 0.5f;
        ParticleSystem.EmissionModule em = sparkle.emission;
        em.rateOverTime = 18f;
        CosmeticFX.Fade(sparkle, Color.white, glowColor);
        CosmeticFX.Size(sparkle, 1f, 0f);
        sparkle.Play();

        GameObject lg = new GameObject("Key Light");
        lg.transform.SetParent(fx, false);
        lg.transform.position = b.center + Vector3.up * 0.5f;
        lamp = lg.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = glowColor;
        lamp.range = 5f + s * 2f;

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0f;
    }

    void BuildGoldKey(Transform parent, float len)
    {
        Material gold = new Material(Shader.Find("Standard"));
        gold.color = new Color(1f, 0.76f, 0.2f);
        gold.SetFloat("_Metallic", 0.9f);
        gold.SetFloat("_Glossiness", 0.8f);
        gold.EnableKeyword("_EMISSION");
        gold.SetColor("_EmissionColor", new Color(1f, 0.6f, 0.1f) * 0.6f);

        float bow = len * 0.36f;
        float thick = len * 0.07f;
        int seg = 24;
        GameObject ring = new GameObject("Bow");
        ring.transform.SetParent(parent, false);
        ring.transform.localPosition = new Vector3(-len * 0.5f + bow * 0.5f, 0f, 0f);
        ring.AddComponent<MeshFilter>().sharedMesh = Torus(bow * 0.5f - thick * 0.5f, thick * 0.5f, seg, 10);
        ring.AddComponent<MeshRenderer>().sharedMaterial = gold;

        Part(parent, gold, new Vector3(len * 0.18f, 0f, 0f), new Vector3(len * 0.64f, thick, thick));
        Part(parent, gold, new Vector3(len * 0.38f, -thick * 1.4f, 0f), new Vector3(thick * 1.1f, thick * 2.2f, thick));
        Part(parent, gold, new Vector3(len * 0.46f, -thick * 1.1f, 0f), new Vector3(thick * 1.1f, thick * 1.6f, thick));
        Part(parent, gold, new Vector3(-len * 0.5f + bow + thick * 0.3f, 0f, 0f), new Vector3(thick * 0.9f, thick * 1.8f, thick * 1.6f));
    }

    static void Part(Transform parent, Material m, Vector3 pos, Vector3 scale)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
    }

    static Mesh Torus(float major, float minor, int seg, int sides)
    {
        Mesh mesh = new Mesh();
        Vector3[] v = new Vector3[(seg + 1) * (sides + 1)];
        Vector3[] nr = new Vector3[v.Length];
        int[] tri = new int[seg * sides * 6];
        int k = 0;
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2f;
            Vector3 c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            for (int j = 0; j <= sides; j++)
            {
                float b = j / (float)sides * Mathf.PI * 2f;
                Vector3 dir = c * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                v[i * (sides + 1) + j] = c * major + dir * minor;
                nr[i * (sides + 1) + j] = dir;
            }
        }
        for (int i = 0; i < seg; i++)
            for (int j = 0; j < sides; j++)
            {
                int a0 = i * (sides + 1) + j;
                int a1 = a0 + sides + 1;
                tri[k++] = a0; tri[k++] = a1; tri[k++] = a0 + 1;
                tri[k++] = a0 + 1; tri[k++] = a1; tri[k++] = a1 + 1;
            }
        mesh.vertices = v;
        mesh.normals = nr;
        mesh.triangles = tri;
        mesh.RecalculateBounds();
        return mesh;
    }

    LineRenderer NewLine(string n, int count, bool world)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(fx, false);
        LineRenderer l = g.AddComponent<LineRenderer>();
        l.useWorldSpace = world;
        l.positionCount = count;
        l.sharedMaterial = CosmeticFX.Mat("band", true, 2f);
        l.textureMode = LineTextureMode.Stretch;
        l.alignment = LineAlignment.View;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false;
        return l;
    }

    void OnDestroy()
    {
        if (active == this) active = null;
        if (fx != null) Destroy(fx.gameObject);
    }

    void Update()
    {
        if (taken || visual == null) return;
        t += Time.deltaTime;
        visual.localPosition = basePos + Vector3.up * Mathf.Sin(t * 2.2f) * 0.2f * size;
        visual.Rotate(Vector3.up, 90f * Time.deltaTime, Space.World);
        if (lamp != null) lamp.intensity = 2.2f + Mathf.Sin(t * 4f) * 0.8f;

        float k = Mathf.Repeat(t * 0.6f, 1f);
        float r = Mathf.Lerp(0.3f, 2.2f, k) * size;
        for (int i = 0; i < 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;
            ring.SetPosition(i, bottom + new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r));
        }
        ring.widthMultiplier = 0.12f * size;
        Color rc = glowColor;
        rc.a = 1f - k;
        ring.startColor = rc;
        ring.endColor = rc;

        if (player == null) player = FindObjectOfType<PlayerController>();
        if (player != null && player.Body != null)
        {
            Vector3 c = player.Body.transform.TransformPoint(player.Body.center);
            if ((c - visual.position).magnitude < pickupRadius + size * 0.5f) StartCoroutine(Collect());
        }
    }

    IEnumerator Collect()
    {
        taken = true;
        KeyDoorBoot.HasKey = true;
        audioSrc.PlayOneShot(KeyDoorBoot.Tone("key_chime", 1.2f, new[] { 1046f, 1318f, 1568f, 2093f }, 4f, 0.25f), 0.9f);
        sparkle.Emit(40);
        Destroy(beam.gameObject);
        Destroy(ring.gameObject);
        Vector3 from = visual.position;
        Vector3 s0 = visual.localScale;
        float e = 0f;
        while (e < 0.45f)
        {
            e += Time.deltaTime;
            float k = e / 0.45f;
            Vector3 to = player.Body.transform.TransformPoint(player.Body.center) + Vector3.up * 0.4f;
            visual.position = Vector3.Lerp(from, to, k * k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * size;
            visual.localScale = s0 * (1f - k * 0.9f);
            visual.Rotate(Vector3.up, 900f * Time.deltaTime, Space.World);
            if (lamp != null) lamp.intensity = Mathf.Lerp(6f, 0f, k);
            yield return null;
        }
        visual.gameObject.SetActive(false);
        toast = 2.5f;
        Destroy(gameObject, 3f);
    }

    void OnGUI()
    {
        GUI.depth = -50;
        if (toast > 0f)
        {
            toast -= Time.deltaTime;
            float a = Mathf.Clamp01(toast * 2f);
            GUIStyle st = KeyDoorBoot.Style(Mathf.RoundToInt(Screen.height * 0.05f), new Color(1f, 0.85f, 0.3f, a), TextAnchor.MiddleCenter);
            KeyDoorBoot.Outline(new Rect(0f, Screen.height * 0.2f, Screen.width, Screen.height * 0.08f), "KEY COLLECTED!", st, new Color(0.25f, 0.12f, 0f, a));
        }
        if (taken || visual == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 world = visual.position + Vector3.up * size * 1.2f;
        Vector3 sp = cam.WorldToScreenPoint(world);
        bool behind = sp.z < 0f;
        if (behind) sp = -sp;
        float margin = Screen.height * 0.07f;
        bool off = behind || sp.x < margin || sp.x > Screen.width - margin || sp.y < margin || sp.y > Screen.height - margin;
        Vector2 p = new Vector2(Mathf.Clamp(sp.x, margin, Screen.width - margin), Mathf.Clamp(sp.y, margin, Screen.height - margin));
        float gy = Screen.height - p.y;
        int big = Mathf.RoundToInt(Screen.height * 0.032f);
        float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.08f;
        GUIStyle s = KeyDoorBoot.Style(Mathf.RoundToInt(big * pulse), new Color(1f, 0.85f, 0.25f), TextAnchor.MiddleCenter);
        string arrow = "▼";
        if (off)
        {
            Vector2 d = new Vector2(sp.x - Screen.width * 0.5f, sp.y - Screen.height * 0.5f);
            arrow = Mathf.Abs(d.x) > Mathf.Abs(d.y) ? (d.x > 0f ? "►" : "◄") : (d.y > 0f ? "▲" : "▼");
        }
        float dist = player != null ? Vector3.Distance(player.transform.position, visual.position) : 0f;
        KeyDoorBoot.Outline(new Rect(p.x - 120f, gy - big * 2.2f, 240f, big * 1.4f), "KEY", s, new Color(0.3f, 0.15f, 0f));
        KeyDoorBoot.Outline(new Rect(p.x - 120f, gy - big * 1f, 240f, big * 1.2f), arrow, s, new Color(0.3f, 0.15f, 0f));
        GUIStyle small = KeyDoorBoot.Style(Mathf.RoundToInt(big * 0.6f), Color.white, TextAnchor.MiddleCenter);
        KeyDoorBoot.Outline(new Rect(p.x - 120f, gy + big * 0.2f, 240f, big), Mathf.RoundToInt(dist) + "m", small, Color.black);
    }
}

[DefaultExecutionOrder(30000)]
public class DoorExit : MonoBehaviour
{
    public string nextScene = "Level 3";
    public float interactRange = 4f;
    public float openAngle = 105f;
    public bool cinematic = true;
    public static bool Busy { get; private set; }

    class Handle
    {
        public Transform pivot;
        public Vector3 outward;
        public float leverSide;
        public Vector3 baseScale;
        public Quaternion baseRot;
    }

    Transform leaf;
    readonly List<Handle> handles = new List<Handle>();
    Handle grip;
    Bounds bounds;
    PlayerController player;
    Animator anim;
    Transform upperArm, foreArm, hand, spine, chest;
    readonly List<Transform[]> fingers = new List<Transform[]>();
    readonly List<float> fingerSign = new List<float>();
    float armWeight;
    bool needSigns;
    float handTwist;
    float curl;
    float lean;
    Vector3 armTarget;
    Vector3 armPole;
    Vector3 leanAxis;
    Vector3 leverDir;
    bool busy;
    bool near;
    float lockedMsg;
    float flash;
    float letterbox;
    string bigText;
    string subText;
    string timeText;
    string recordText;
    Color recordColor;
    bool newRecord;
    float bigTextAlpha;
    AudioSource audioSrc;
    Light inside;

    Camera cam;
    bool camOn;
    bool camCut;
    Vector3 camPos, shotPos, shotLook;
    Quaternion camRot;
    float camSharp = 3f;
    float camFov;

    void Start()
    {
        foreach (Transform c in GetComponentsInChildren<Transform>())
            if (c != transform && c.name.ToLower().StartsWith("door")) { leaf = c; break; }
        bounds = new Bounds(transform.position, Vector3.one);
        bool first = true;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (first) { bounds = r.bounds; first = false; }
            else bounds.Encapsulate(r.bounds);
        }
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0f;
        if (leaf != null) BuildHandles();
    }

    void BuildHandles()
    {
        Bounds lb = new Bounds();
        bool first = true;
        foreach (Renderer r in leaf.GetComponentsInChildren<Renderer>())
        {
            if (first) { lb = r.bounds; first = false; }
            else lb.Encapsulate(r.bounds);
        }
        Vector3 hinge = leaf.position;
        Vector3 across = lb.center - hinge;
        across.y = 0f;
        Vector3 pos = hinge + across * 1.75f;
        pos.y = bounds.min.y + 0.95f;

        Material metal = new Material(Shader.Find("Standard"));
        metal.color = new Color(1f, 0.78f, 0.3f);
        metal.SetFloat("_Metallic", 1f);
        metal.SetFloat("_Glossiness", 0.85f);

        Vector3 n = transform.forward;
        n.y = 0f;
        n.Normalize();
        float half = Mathf.Abs(Vector3.Dot(lb.extents, new Vector3(Mathf.Abs(n.x), 0f, Mathf.Abs(n.z))));
        for (int side = -1; side <= 1; side += 2)
        {
            Handle hd = new Handle();
            hd.outward = n * side;
            GameObject p = new GameObject("Door Handle");
            p.transform.SetParent(leaf, false);
            Vector3 ls = leaf.lossyScale;
            p.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
            p.transform.position = pos + hd.outward * (half + 0.01f);
            p.transform.rotation = Quaternion.LookRotation(hd.outward, Vector3.up);
            hd.pivot = p.transform;
            hd.baseScale = p.transform.localScale;
            hd.baseRot = p.transform.localRotation;
            hd.leverSide = Vector3.Dot(p.transform.right, -across) >= 0f ? 1f : -1f;

            Part(p.transform, PrimitiveType.Cylinder, metal, new Vector3(0f, 0f, 0.012f), new Vector3(90f, 0f, 0f), new Vector3(0.12f, 0.012f, 0.12f));
            Part(p.transform, PrimitiveType.Cylinder, metal, new Vector3(0f, 0f, 0.05f), new Vector3(90f, 0f, 0f), new Vector3(0.045f, 0.035f, 0.045f));
            Part(p.transform, PrimitiveType.Cube, metal, new Vector3(hd.leverSide * 0.075f, 0f, 0.085f), Vector3.zero, new Vector3(0.17f, 0.035f, 0.04f));
            Part(p.transform, PrimitiveType.Sphere, metal, new Vector3(hd.leverSide * 0.16f, 0f, 0.085f), Vector3.zero, new Vector3(0.045f, 0.045f, 0.045f));
            handles.Add(hd);
        }
    }

    static void Part(Transform parent, PrimitiveType type, Material m, Vector3 pos, Vector3 euler, Vector3 scale)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localEulerAngles = euler;
        g.transform.localScale = scale;
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
    }

    Vector3 GripPoint()
    {
        if (grip == null) return bounds.center;
        return grip.pivot.TransformPoint(new Vector3(grip.leverSide * 0.12f, 0f, 0.1f));
    }

    void FindPlayer()
    {
        if (player != null) return;
        player = FindObjectOfType<PlayerController>();
        if (player == null) return;
        anim = player.GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman)
        {
            upperArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            foreArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            HumanBodyBones[][] f =
            {
                new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
                new[] { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
                new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
                new[] { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal }
            };
            foreach (HumanBodyBones[] chain in f)
            {
                Transform[] t = new Transform[3];
                for (int i = 0; i < 3; i++) t[i] = anim.GetBoneTransform(chain[i]);
                if (t[0] != null) fingers.Add(t);
            }
        }
        if (upperArm == null)
        {
            foreach (Transform c in player.GetComponentsInChildren<Transform>())
            {
                string n = c.name.ToLower();
                if (n.EndsWith("rightarm")) upperArm = c;
                else if (n.EndsWith("rightforearm")) foreArm = c;
                else if (n.EndsWith("righthand")) hand = c;
                else if (n.EndsWith("spine1")) chest = c;
                else if (n.EndsWith("spine")) spine = c;
            }
        }
    }

    bool NeedsKey()
    {
        return !KeyDoorBoot.HasKey && KeyPickup.Exists;
    }

    void Update()
    {
        FindPlayer();
#if UNITY_EDITOR
        if (player != null && !busy)
        {
            if (Input.GetKeyDown(KeyCode.F7))
            {
                KeyDoorBoot.HasKey = true;
                Vector3 fwd = transform.forward;
                fwd.y = 0f;
                fwd.Normalize();
                float half = Mathf.Max(bounds.extents.x, bounds.extents.z);
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.position = new Vector3(bounds.center.x, bounds.min.y + 0.1f, bounds.center.z) + fwd * (half + 1.5f);
                if (cc != null) cc.enabled = true;
            }
            if (Input.GetKeyDown(KeyCode.F8))
            {
                KeyDoorBoot.HasKey = false;
                CheckpointManager.Clear();
                SceneManager.LoadScene(nextScene);
                return;
            }
        }
#endif
        if (player == null || busy) { near = false; return; }
        Vector3 p = player.transform.position;
        Vector3 c = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        Vector3 flat = new Vector3(p.x - c.x, 0f, p.z - c.z);
        near = flat.magnitude < Mathf.Max(bounds.extents.x, bounds.extents.z) + interactRange && Mathf.Abs(p.y - bounds.min.y) < 3f;
        if (lockedMsg > 0f) lockedMsg -= Time.deltaTime;
        if (near && Input.GetKeyDown(KeyCode.F))
        {
            if (NeedsKey())
            {
                lockedMsg = 2f;
                audioSrc.PlayOneShot(KeyDoorBoot.Tone("door_locked", 0.3f, new[] { 180f, 140f }, 18f, 0.4f), 0.8f);
            }
            else StartCoroutine(Open());
        }
    }

    static Vector3 Flat(Vector3 v)
    {
        return new Vector3(v.x, 0f, v.z);
    }

    void Shot(Vector3 pos, Vector3 look, float sharp, float fov, bool cut)
    {
        shotPos = pos;
        shotLook = look;
        camSharp = sharp;
        camFov = fov;
        if (cut) camCut = true;
    }

    void TakeCamera()
    {
        cam = Camera.main;
        if (cam == null || !cinematic) return;
        foreach (Behaviour b in cam.GetComponents<Behaviour>())
        {
            if (b == cam) continue;
            string tn = b.GetType().Name;
            if (tn.Contains("Brain") || tn.Contains("Follow") || tn.Contains("Orbit") || tn.Contains("CameraController") || tn.Contains("ThirdPerson") || tn.Contains("CameraMove")) b.enabled = false;
        }
        camPos = cam.transform.position;
        camRot = cam.transform.rotation;
        shotPos = camPos;
        shotLook = camPos + cam.transform.forward * 10f;
        camFov = cam.fieldOfView;
        camOn = true;
    }

    IEnumerator Open()
    {
        busy = true;
        Busy = true;
        timeText = null;
        recordText = null;
        if (GameManagerUI.instance != null)
        {
            GameManagerUI.instance.StopTimer();
            float runTime = GameManagerUI.instance.Elapsed;
            string scene = SceneManager.GetActiveScene().name;
            float oldBest = RunRecords.Best(scene);
            bool isNew = RunRecords.Submit(scene, runTime);
            RewardBook.ReportFinish(runTime, GameManagerUI.instance.Deaths);
            timeText = "TIME   " + RunRecords.Format(runTime);
            newRecord = isNew;
            recordText = isNew ? "NEW RECORD!" : "BEST   " + RunRecords.Format(oldBest);
            recordColor = isNew ? new Color(0.5f, 1f, 0.45f) : new Color(1f, 0.83f, 0.35f);
        }
        CharacterController cc = player.Body;
        float feetY = cc != null ? cc.bounds.min.y : player.transform.position.y;
        float pivotUp = player.transform.position.y - feetY;
        player.enabled = false;
        if (cc != null) cc.enabled = false;

        Vector3 front = Flat(transform.forward).normalized;
        if (Vector3.Dot(player.transform.position - bounds.center, front) < 0f) front = -front;
        Vector3 right = Vector3.Cross(Vector3.up, -front);
        Vector3 up = Vector3.up;

        float h = cc != null ? cc.height * player.transform.lossyScale.y : 1.8f;
        if (upperArm != null) h = Mathf.Max(0.5f, (upperArm.position.y - feetY) / 0.82f);
        float armLen = h * 0.36f;
        if (upperArm != null && foreArm != null && hand != null)
            armLen = Vector3.Distance(upperArm.position, foreArm.position) + Vector3.Distance(foreArm.position, hand.position);

        float floor = bounds.min.y;
        foreach (Handle hd in handles)
        {
            hd.pivot.localScale = hd.baseScale * (h / 1.8f);
            Vector3 hp = hd.pivot.position;
            hp.y = floor + h * 0.52f;
            hd.pivot.position = hp;
            if (Vector3.Dot(hd.outward, front) > 0f) grip = hd;
        }
        if (grip == null && handles.Count > 0) grip = handles[0];

        Vector3 g0 = GripPoint();
        leverDir = grip != null ? (grip.pivot.right * grip.leverSide) : right;
        float shoulderOff = h * 0.16f;
        Vector3 stand = Flat(g0) + front * (armLen * 0.78f) - right * shoulderOff;
        stand.y = floor + pivotUp;

        Transform model = anim != null ? anim.transform : player.transform;
        Vector3 startPos = player.transform.position;
        Quaternion startRot = model.rotation;
        Vector3 cur = CosmeticAccessory.TrueForward(anim, model);
        Quaternion faceRot = Quaternion.FromToRotation(Flat(cur).normalized, -front) * model.rotation;
        leanAxis = Vector3.Cross(up, -front);

        TakeCamera();
        Vector3 chestOff = up * h * 0.72f;
        Shot(g0 + front * h * 1.9f + right * h * 1.4f + up * h * 0.45f, Vector3.Lerp(stand + chestOff - up * pivotUp, g0, 0.5f), 2.5f, 45f, false);

        float walk = Mathf.Clamp(Vector3.Distance(Flat(startPos), Flat(stand)) / (h * 1.4f), 0.6f, 1.8f);
        SetAnim(1f);
        float t = 0f;
        while (t < walk)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / walk);
            letterbox = Mathf.Clamp01(t / 0.5f);
            player.transform.position = Vector3.Lerp(startPos, stand, k);
            model.rotation = Quaternion.Slerp(startRot, faceRot, Mathf.Clamp01(k * 1.6f));
            yield return null;
        }
        SetAnim(0f);
        letterbox = 1f;

        armPole = stand + up * (h * 0.35f) + right * (h * 0.45f) + front * (h * 0.15f);
        Shot(g0 + front * h * 1.25f + right * h * 0.95f + up * h * 0.3f, Vector3.Lerp(stand + up * (h * 0.72f - pivotUp), g0, 0.65f), 2f, 40f, false);
        t = 0f;
        while (t < 0.6f)
        {
            t += Time.deltaTime;
            armTarget = GripPoint() + front * h * 0.02f;
            armWeight = Mathf.SmoothStep(0f, 1f, t / 0.6f);
            yield return null;
        }

        Shot(g0 + front * h * 0.5f + right * h * 0.32f + up * h * 0.14f, g0, 6f, 38f, true);
        needSigns = true;
        t = 0f;
        while (t < 0.25f)
        {
            t += Time.deltaTime;
            curl = Mathf.SmoothStep(0f, 1f, t / 0.25f);
            shotPos += -front * h * 0.05f * Time.deltaTime;
            yield return null;
        }

        audioSrc.PlayOneShot(KeyDoorBoot.Tone("door_unlock", 0.5f, new[] { 900f, 600f, 1400f }, 22f, 0.35f), 1f);
        float sign = 1f;
        if (leaf != null)
        {
            Vector3 arm0 = g0 - leaf.position;
            Vector3 test = Quaternion.AngleAxis(20f, up) * arm0;
            if (Vector3.Dot(test, front) > Vector3.Dot(arm0, front)) sign = -1f;
        }
        Quaternion leafStart = leaf != null ? leaf.rotation : Quaternion.identity;
        t = 0f;
        while (t < 0.55f)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / 0.45f);
            SetLever(k * 40f);
            handTwist = k * 25f;
            armTarget = GripPoint() + front * h * 0.02f;
            if (t > 0.4f && leaf != null) leaf.rotation = Quaternion.AngleAxis(sign * 3f * Mathf.SmoothStep(0f, 1f, (t - 0.4f) / 0.15f), up) * leafStart;
            shotPos += -front * h * 0.05f * Time.deltaTime;
            yield return null;
        }
        yield return new WaitForSeconds(0.15f);

        BuildLight(front);
        audioSrc.PlayOneShot(KeyDoorBoot.Noise("door_creak", 2.2f, 0.08f, 160f, 90f, 0.5f, 0.1f), 1f);
        float push = 1.7f;
        float pushAngle = 50f;
        t = 0f;
        camCut = true;
        while (t < push)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, t / push);
            if (leaf != null) leaf.rotation = Quaternion.AngleAxis(sign * Mathf.Lerp(3f, pushAngle, k), up) * leafStart;
            Vector3 g = GripPoint();
            armTarget = g + front * h * 0.02f;
            Vector3 toGrip = Flat(g - player.transform.position);
            Vector3 face = toGrip.sqrMagnitude > 0.001f ? toGrip.normalized : -front;
            Vector3 sideNow = Vector3.Cross(up, face);
            Vector3 want = Flat(g) - face * (armLen * 0.72f) - sideNow * shoulderOff;
            want.y = floor + pivotUp;
            Vector3 before = player.transform.position;
            player.transform.position = Vector3.Lerp(before, want, 1f - Mathf.Exp(-Time.deltaTime * 6f));
            Vector3 mf = Flat(CosmeticAccessory.TrueForward(anim, model)).normalized;
            Vector3 faceBlend = Vector3.Slerp(-front, face, 0.5f);
            model.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(mf, faceBlend), 1f - Mathf.Exp(-Time.deltaTime * 6f)) * model.rotation;
            float speed = (player.transform.position - before).magnitude / Mathf.Max(0.0001f, Time.deltaTime);
            SetAnim(speed > h * 0.25f ? 0.6f : 0f);
            leanAxis = Vector3.Cross(up, face);
            lean = Mathf.SmoothStep(0f, 14f, Mathf.Clamp01(t / 0.4f));
            armPole = player.transform.position + up * (h * 0.4f - pivotUp) + sideNow * (h * 0.5f) + face * (-h * 0.1f);
            if (t > 0.35f) SetLever(Mathf.Lerp(40f, 0f, (t - 0.35f) / 0.3f));
            Vector3 chestPos = player.transform.position + up * (h * 0.75f - pivotUp);
            Shot(chestPos + front * h * 1.15f - right * h * 0.55f + up * h * 0.22f, chestPos - front * h * 2.5f + up * h * 0.05f, 5f, 50f, false);
            if (inside != null) inside.intensity = Mathf.Lerp(0f, 5f, k);
            yield return null;
        }

        Vector3 doorMid = new Vector3(bounds.center.x, floor + h * 0.8f, bounds.center.z);
        t = 0f;
        SetAnim(0f);
        while (t < 1f)
        {
            t += Time.deltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 1f), 3f);
            if (leaf != null) leaf.rotation = Quaternion.AngleAxis(sign * Mathf.Lerp(pushAngle, openAngle, k), up) * leafStart;
            armWeight = Mathf.Lerp(1f, 0f, Mathf.Clamp01(t / 0.35f));
            curl = armWeight;
            lean = Mathf.Lerp(14f, 0f, Mathf.Clamp01(t / 0.5f));
            Vector3 mf = Flat(CosmeticAccessory.TrueForward(anim, model)).normalized;
            Vector3 toDoor = Flat(doorMid - player.transform.position).normalized;
            model.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(mf, toDoor), 1f - Mathf.Exp(-Time.deltaTime * 5f)) * model.rotation;
            Vector3 p = player.transform.position;
            Shot(p + toDoor * -h * 2.3f + up * (h * 1.05f - pivotUp), doorMid, 2.5f, 55f, false);
            if (inside != null) inside.intensity = Mathf.Lerp(5f, 9f, k);
            flash = Mathf.Clamp01((t - 0.6f) / 0.4f) * 0.3f;
            yield return null;
        }

        Vector3 from = player.transform.position;
        Vector3 into = new Vector3(bounds.center.x, floor + pivotUp, bounds.center.z) - front * h * 0.5f;
        SetAnim(1f);
        t = 0f;
        audioSrc.PlayOneShot(KeyDoorBoot.Noise("door_flash", 2.2f, 0.25f, 300f, 1800f, 0.35f, 1.2f), 1f);
        while (t < 1.5f)
        {
            t += Time.deltaTime;
            float k = t / 1.5f;
            player.transform.position = Vector3.Lerp(from, into, Mathf.SmoothStep(0f, 1f, k));
            Vector3 mf = Flat(CosmeticAccessory.TrueForward(anim, model)).normalized;
            Vector3 dir = Flat(into - from).normalized;
            if (dir.sqrMagnitude > 0.01f) model.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(mf, dir), 1f - Mathf.Exp(-Time.deltaTime * 6f)) * model.rotation;
            Vector3 p = player.transform.position;
            Shot(p + front * h * 2.2f + up * (h * 1f - pivotUp), p - front * h * 3f + up * (h * 0.6f - pivotUp), 3f, 60f, false);
            flash = Mathf.Lerp(0.3f, 1f, k * k);
            if (inside != null) inside.intensity = Mathf.Lerp(9f, 25f, k);
            yield return null;
        }
        flash = 1f;
        KeyDoorBoot.HasKey = false;
        System.Text.RegularExpressions.Match lv = System.Text.RegularExpressions.Regex.Match(nextScene ?? "", @"(\d+)\s*$");
        int reached = lv.Success ? int.Parse(lv.Groups[1].Value) : 3;
        PlayerPrefs.SetInt("oc_level_reached", Mathf.Max(PlayerPrefs.GetInt("oc_level_reached", 2), reached));
        PlayerPrefs.Save();

        subText = "";
        bigText = string.IsNullOrEmpty(nextScene) ? "LEVEL 3" : nextScene.ToUpper();
        t = 0f;
        while (t < 1.2f)
        {
            t += Time.deltaTime;
            bigTextAlpha = Mathf.Clamp01(t / 0.6f);
            yield return null;
        }
        if (!string.IsNullOrEmpty(nextScene) && Application.CanStreamedLevelBeLoaded(nextScene))
        {
            CheckpointManager.Clear();
            SceneManager.LoadScene(nextScene);
            yield break;
        }
        subText = "COMING SOON";
        yield return new WaitForSeconds(3f);
        SceneManager.LoadScene(0);
    }

    void OnDestroy()
    {
        if (busy) Busy = false;
    }

    void SetLever(float angle)
    {
        if (grip == null) return;
        grip.pivot.localRotation = grip.baseRot * Quaternion.Euler(0f, 0f, -angle * grip.leverSide);
    }

    void PickFingerSigns()
    {
        fingerSign.Clear();
        Vector3 target = GripPoint();
        Vector3 axis = FingerAxis();
        foreach (Transform[] f in fingers)
        {
            Transform tip = f[1] != null ? f[1] : f[0];
            Vector3 v = (f[2] != null ? f[2].position : tip.position) - f[0].position;
            if (v.sqrMagnitude < 1e-8f) v = f[0].position - hand.position;
            Vector3 a = f[0].position + Quaternion.AngleAxis(40f, axis) * v;
            Vector3 b = f[0].position + Quaternion.AngleAxis(-40f, axis) * v;
            fingerSign.Add((a - target).sqrMagnitude < (b - target).sqrMagnitude ? 1f : -1f);
        }
    }

    Vector3 FingerAxis()
    {
        if (fingers.Count >= 2) return (fingers[fingers.Count - 1][0].position - fingers[0][0].position).normalized;
        return hand != null ? hand.right : Vector3.right;
    }

    void SolveArm(Vector3 target, Vector3 pole, float w)
    {
        Vector3 a = upperArm.position;
        Vector3 b = foreArm.position;
        Vector3 c = hand.position;
        float l1 = (b - a).magnitude;
        float l2 = (c - b).magnitude;
        if (l1 < 1e-4f || l2 < 1e-4f) return;
        Vector3 at = target - a;
        float d = Mathf.Clamp(at.magnitude, Mathf.Abs(l1 - l2) + 1e-3f, (l1 + l2) * 0.999f);
        Vector3 dir = at.normalized;
        Vector3 bend = pole - a;
        bend -= Vector3.Project(bend, dir);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.down - Vector3.Project(Vector3.down, dir);
        bend.Normalize();
        float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
        Vector3 elbow = a + dir * (l1 * cosA) + bend * (l1 * Mathf.Sqrt(1f - cosA * cosA));
        Quaternion r1 = Quaternion.FromToRotation(b - a, elbow - a);
        upperArm.rotation = Quaternion.Slerp(Quaternion.identity, r1, w) * upperArm.rotation;
        b = foreArm.position;
        c = hand.position;
        Vector3 goal = a + dir * d;
        Quaternion r2 = Quaternion.FromToRotation(c - b, goal - b);
        foreArm.rotation = Quaternion.Slerp(Quaternion.identity, r2, w) * foreArm.rotation;

        if (fingers.Count > 0)
        {
            Vector3 fd = fingers[fingers.Count / 2][0].position - hand.position;
            Vector3 want = Vector3.Slerp((goal - foreArm.position).normalized, leverDir.normalized, 0.55f) * fd.magnitude;
            Quaternion r3 = Quaternion.FromToRotation(fd, want);
            hand.rotation = Quaternion.Slerp(Quaternion.identity, r3, w * 0.8f) * hand.rotation;
        }
        Vector3 axis = (hand.position - foreArm.position).normalized;
        hand.rotation = Quaternion.AngleAxis(handTwist * w, axis) * hand.rotation;
    }

    void LateUpdate()
    {
        if (lean > 0.01f)
        {
            if (spine != null) spine.rotation = Quaternion.AngleAxis(lean * 0.5f, leanAxis) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(lean * 0.5f, leanAxis) * chest.rotation;
        }
        if (armWeight > 0.001f && upperArm != null && foreArm != null && hand != null)
        {
            SolveArm(armTarget, armPole, armWeight);
            if (needSigns) { PickFingerSigns(); needSigns = false; }
            if (curl > 0.001f && fingerSign.Count == fingers.Count)
            {
                Vector3 axis = FingerAxis();
                for (int i = 0; i < fingers.Count; i++)
                {
                    float[] deg = { 45f, 60f, 40f };
                    for (int j = 0; j < 3; j++)
                        if (fingers[i][j] != null)
                            fingers[i][j].rotation = Quaternion.AngleAxis(deg[j] * curl * fingerSign[i], axis) * fingers[i][j].rotation;
                }
            }
        }

        if (camOn && cam != null)
        {
            Vector3 look = shotLook - shotPos;
            Quaternion want = look.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(look, Vector3.up) : camRot;
            float k = 1f - Mathf.Exp(-Time.deltaTime * camSharp);
            if (camCut)
            {
                camPos = shotPos;
                camRot = want;
                camCut = false;
                if (camFov > 1f) cam.fieldOfView = camFov;
            }
            else
            {
                camPos = Vector3.Lerp(camPos, shotPos, k);
                camRot = Quaternion.Slerp(camRot, want, k);
                if (camFov > 1f) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, camFov, k);
            }
            cam.transform.SetPositionAndRotation(camPos, camRot);
        }
    }

    void SetAnim(float move)
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in anim.parameters)
        {
            string n = p.name.ToLower();
            if (p.type == AnimatorControllerParameterType.Float && (n.Contains("speed") || n.Contains("move") || n.Contains("velocity"))) anim.SetFloat(p.name, move * (n.Contains("y") && n.Contains("vel") ? 0f : 1f));
            else if (p.type == AnimatorControllerParameterType.Bool)
            {
                if (n.Contains("ground")) anim.SetBool(p.name, true);
                else if (n.Contains("jump") || n.Contains("air") || n.Contains("fall")) anim.SetBool(p.name, false);
                else if (n.Contains("run") || n.Contains("walk") || n.Contains("move")) anim.SetBool(p.name, move > 0.5f);
            }
        }
    }

    void BuildLight(Vector3 front)
    {
        Vector3 c = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.45f, bounds.center.z);
        GameObject lg = new GameObject("Door Light");
        lg.transform.SetParent(transform, true);
        lg.transform.position = c - front * 1.2f;
        inside = lg.AddComponent<Light>();
        inside.type = LightType.Point;
        inside.color = new Color(1f, 0.95f, 0.8f);
        inside.range = 30f;
        inside.intensity = 0f;

        ParticleSystem rays = CosmeticFX.Ps(transform, "Door Rays", CosmeticFX.Mat("band", true, 3f), 60);
        rays.transform.position = c - front * 0.5f;
        rays.transform.rotation = Quaternion.LookRotation(front);
        ParticleSystem.MainModule m = rays.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        m.startSize = new ParticleSystem.MinMaxCurve(bounds.size.y * 0.3f, bounds.size.y * 0.6f);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.startColor = new Color(1f, 0.95f, 0.8f, 0.6f);
        ParticleSystem.ShapeModule sh = rays.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 30f;
        sh.radius = bounds.extents.x * 0.4f;
        ParticleSystem.EmissionModule em = rays.emission;
        em.rateOverTime = 25f;
        CosmeticFX.Fade(rays, Color.white, new Color(1f, 0.9f, 0.6f), 0.7f);
        rays.Play();

        ParticleSystem motes = CosmeticFX.Ps(transform, "Door Motes", CosmeticFX.Mat("star", true, 3f), 200);
        motes.transform.position = c;
        motes.transform.rotation = Quaternion.LookRotation(front);
        ParticleSystem.MainModule mm = motes.main;
        mm.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2f);
        mm.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
        mm.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
        mm.startColor = new Color(1f, 0.95f, 0.75f);
        ParticleSystem.ShapeModule ms = motes.shape;
        ms.shapeType = ParticleSystemShapeType.Box;
        ms.scale = new Vector3(bounds.size.x * 0.6f, bounds.size.y * 0.8f, 0.5f);
        ParticleSystem.EmissionModule me = motes.emission;
        me.rateOverTime = 80f;
        CosmeticFX.Fade(motes, Color.white, new Color(1f, 0.85f, 0.5f));
        motes.Play();
    }

    void OnGUI()
    {
        GUI.depth = -100;
        int h = Screen.height;
        if (near && !busy)
        {
            bool locked = NeedsKey();
            string msg = locked ? (lockedMsg > 0f ? "LOCKED! FIND THE KEY FIRST" : "LOCKED  -  NEED A KEY") : "[F]  OPEN DOOR";
            Color col = locked ? new Color(1f, 0.45f, 0.35f) : new Color(1f, 0.88f, 0.4f);
            float shake = lockedMsg > 1.6f ? Mathf.Sin(Time.time * 60f) * 6f : 0f;
            Rect r = new Rect(shake, h * 0.72f, Screen.width, h * 0.07f);
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - h * 0.28f + shake, h * 0.72f, h * 0.56f, h * 0.07f), KeyDoorBoot.White);
            GUI.color = Color.white;
            KeyDoorBoot.Outline(r, msg, KeyDoorBoot.Style(Mathf.RoundToInt(h * 0.035f), col, TextAnchor.MiddleCenter), Color.black);
        }
        if (letterbox > 0f)
        {
            float bar = h * 0.11f * letterbox;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, bar), KeyDoorBoot.White);
            GUI.DrawTexture(new Rect(0f, h - bar, Screen.width, bar), KeyDoorBoot.White);
            GUI.color = Color.white;
        }
        if (flash > 0f)
        {
            GUI.color = new Color(1f, 0.98f, 0.92f, flash);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, h), KeyDoorBoot.White);
            GUI.color = Color.white;
        }
        if (!string.IsNullOrEmpty(bigText))
        {
            float a = bigTextAlpha;
            float w = Screen.width;
            GUI.color = new Color(0.03f, 0.05f, 0.14f, a * 0.94f);
            GUI.DrawTexture(new Rect(0f, 0f, w, h), KeyDoorBoot.White);

            float cw = Mathf.Min(w * 0.8f, h * 1.1f), ch = h * 0.56f;
            Rect card = new Rect((w - cw) * 0.5f, (h - ch) * 0.5f, cw, ch);
            GUI.color = new Color(0.08f, 0.12f, 0.32f, a * 0.9f);
            GUI.DrawTexture(card, KeyDoorBoot.White);
            GUI.color = new Color(0.3f, 0.92f, 1f, a);
            GUI.DrawTexture(new Rect(card.x, card.y, card.width, 4f), KeyDoorBoot.White);
            GUI.DrawTexture(new Rect(card.x, card.yMax - 4f, card.width, 4f), KeyDoorBoot.White);
            GUI.color = Color.white;

            GUIStyle title = KeyDoorBoot.Style(Mathf.RoundToInt(h * 0.13f), new Color(1f, 0.78f, 0.22f, a), TextAnchor.MiddleCenter);
            KeyDoorBoot.Outline(new Rect(card.x, card.y + ch * 0.04f, cw, ch * 0.34f), bigText, title, new Color(0.35f, 0.12f, 0f, a));

            if (!string.IsNullOrEmpty(subText))
            {
                GUIStyle sub = KeyDoorBoot.Style(Mathf.RoundToInt(h * 0.038f), new Color(1f, 1f, 1f, a * 0.9f), TextAnchor.MiddleCenter);
                KeyDoorBoot.Outline(new Rect(card.x, card.y + ch * 0.38f, cw, ch * 0.12f), subText, sub, new Color(0f, 0f, 0f, a * 0.8f));
            }

            if (!string.IsNullOrEmpty(timeText))
            {
                GUI.color = new Color(0.3f, 0.92f, 1f, a * 0.6f);
                GUI.DrawTexture(new Rect(card.x + cw * 0.2f, card.y + ch * 0.55f, cw * 0.6f, 2f), KeyDoorBoot.White);
                GUI.color = Color.white;
                GUIStyle tm = KeyDoorBoot.Style(Mathf.RoundToInt(h * 0.052f), new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter);
                KeyDoorBoot.Outline(new Rect(card.x, card.y + ch * 0.6f, cw, ch * 0.16f), timeText, tm, new Color(0f, 0f, 0f, a * 0.8f));

                float pulse = newRecord ? 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
                Color rc = recordColor;
                rc.a = a * pulse;
                GUIStyle rs = KeyDoorBoot.Style(Mathf.RoundToInt(h * 0.042f), rc, TextAnchor.MiddleCenter);
                KeyDoorBoot.Outline(new Rect(card.x, card.y + ch * 0.78f, cw, ch * 0.14f), recordText, rs, new Color(0f, 0f, 0f, a * 0.8f));
            }
        }
    }
}
