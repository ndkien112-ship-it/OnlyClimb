using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class PortableCheckpoint
{
    const string Key = "oc_portable_cp";
    public const string ItemId = "item_checkpoint";

    internal static bool usedPending;
    internal static Vector3 usedPos;
    internal static Vector3 flagPos;

    public static int Count { get { return PlayerPrefs.GetInt(Key, 0); } }

    public static void Add(int n)
    {
        PlayerPrefs.SetInt(Key, Mathf.Max(0, Count + n));
        PlayerPrefs.Save();
    }

    public static void MarkUsed(Vector3 p)
    {
        usedPending = true;
        usedPos = p;
    }

    public static void Refund()
    {
        Add(1);
        PortableCheckpointController.Refunded();
    }
}

public class PortableCheckpointController : MonoBehaviour
{
    const float HoldTime = 1f;
    static PortableCheckpointController instance;

    PlayerController pc;
    Animator anim;
    Transform spine, chest;
    Transform[] armL = new Transform[3], armR = new Transform[3];
    float h = 1.8f;
    float hold;
    bool planting;
    float lean;
    Vector3 leanAxis;
    float armWeight;
    Vector3 gripL, gripR, poleL, poleR;
    CheckpointFlag flag;
    Transform homeParent;

    CanvasGroup widget, holdGroup;
    TextMeshProUGUI countText, hintText, activeText;
    RectTransform holdFill;
    Image icon;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        GameObject g = new GameObject("PortableCheckpoints");
        DontDestroyOnLoad(g);
        instance = g.AddComponent<PortableCheckpointController>();
    }

    public static void Refunded()
    {
        CheckpointManager.ShowToast("CHECKPOINT REFUNDED", "+1 PORTABLE CHECKPOINT");
        if (instance != null && instance.flag != null)
        {
            instance.flag.Vanish();
            instance.flag = null;
        }
    }

    void Awake()
    {
        BuildHud();
        SceneManager.sceneLoaded += OnLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnLoaded;
    }

    void OnLoaded(Scene s, LoadSceneMode m)
    {
        pc = null;
        flag = null;
        planting = false;
        hold = 0f;
        StartCoroutine(AfterLoad());
    }

    IEnumerator AfterLoad()
    {
        yield return null;
        if (!FindPlayer()) yield break;
        string scene = SceneManager.GetActiveScene().name;
        if (PortableCheckpoint.usedPending)
        {
            PortableCheckpoint.usedPending = false;
            CheckpointFlag used = CheckpointFlag.Create(PortableCheckpoint.flagPos, h);
            used.Consume();
            CheckpointManager.ShowToast("CHECKPOINT USED", PortableCheckpoint.Count + " LEFT");
        }
        else if (CheckpointManager.HasPlanted && CheckpointManager.PlantedScene == scene)
        {
            flag = CheckpointFlag.Create(PortableCheckpoint.flagPos, h);
            flag.Settle();
        }
    }

    bool FindPlayer()
    {
        if (pc != null) return true;
        pc = FindObjectOfType<PlayerController>();
        if (pc == null) return false;
        homeParent = pc.transform.parent;
        anim = pc.GetComponentInChildren<Animator>();
        if (pc.Body != null) h = Mathf.Max(0.8f, pc.Body.height * pc.transform.lossyScale.y);
        spine = chest = null;
        armL = new Transform[3];
        armR = new Transform[3];
        if (anim != null && anim.isHuman)
        {
            spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            armL[0] = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            armL[1] = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            armL[2] = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            armR[0] = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            armR[1] = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            armR[2] = anim.GetBoneTransform(HumanBodyBones.RightHand);
        }
        return true;
    }

    Vector3 Ground(Vector3 at, float fallbackY)
    {
        RaycastHit hit;
        if (Physics.Raycast(at + Vector3.up * h, Vector3.down, out hit, h * 3f, ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<PlayerController>() == null)
            return hit.point;
        return new Vector3(at.x, fallbackY, at.z);
    }

    bool InGame()
    {
        string n = SceneManager.GetActiveScene().name.ToLower();
        return !n.Contains("menu");
    }

    string Blocked()
    {
        if (!pc.enabled || !pc.Active) return "NOT NOW";
        if (IntroCinematic.Playing) return "NOT NOW";
        if (pc.Body == null || !pc.Body.isGrounded) return "STAND ON THE GROUND";
        if (pc.transform.parent != homeParent) return "CAN'T PLANT WHILE RIDING";
        RaycastHit hit;
        Vector3 feet = pc.Body.bounds.center;
        if (!Physics.SphereCast(feet, pc.Body.radius * pc.transform.lossyScale.x * 0.8f, Vector3.down, out hit, h, ~0, QueryTriggerInteraction.Ignore)) return "STAND ON THE GROUND";
        if (hit.normal.y < 0.75f) return "GROUND IS TOO STEEP";
        Rigidbody rb = hit.collider.attachedRigidbody;
        if (rb != null && !rb.isKinematic) return "GROUND IS MOVING";
        string n = hit.collider.transform.root.name.ToLower();
        if (n.Contains("moving") || n.Contains("cart") || n.Contains("lava") || n.Contains("spike") || n.Contains("spring") || n.Contains("jump pad")) return "CAN'T PLANT HERE";
        return null;
    }

    void Update()
    {
        bool game = InGame() && FindPlayer();
        int count = PortableCheckpoint.Count;
        bool show = game && !IntroCinematic.Playing && (count > 0 || CheckpointManager.HasPlanted);
        widget.alpha = Mathf.MoveTowards(widget.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        if (show)
        {
            countText.text = "x" + count;
            hintText.text = count > 0 ? "HOLD  <color=#4FF2FF>E</color>  TO PLANT" : "BUY MORE IN THE SHOP";
            activeText.text = CheckpointManager.HasPlanted ? "1 PLANTED - SINGLE USE" : "CHECKPOINTS";
            activeText.color = CheckpointManager.HasPlanted ? new Color(0.5f, 1f, 0.6f) : GameUIKit.Soft;
        }
        if (!game || planting)
        {
            hold = 0f;
            holdGroup.alpha = 0f;
            return;
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            if (count <= 0) CheckpointManager.ShowToast("NO CHECKPOINTS", "BUY THEM IN THE SHOP");
            else
            {
                string why = Blocked();
                if (why != null) CheckpointManager.ShowToast("CAN'T PLANT", why);
            }
        }

        bool moving = Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.1f || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.1f;
        if (Input.GetKey(KeyCode.E) && count > 0 && !moving && Blocked() == null)
        {
            hold += Time.deltaTime;
            if (hold >= HoldTime)
            {
                hold = 0f;
                StartCoroutine(Plant());
            }
        }
        else hold = Mathf.Max(0f, hold - Time.deltaTime * 3f);

        holdGroup.alpha = Mathf.Clamp01(hold * 6f);
        holdFill.localScale = new Vector3(Mathf.Clamp01(hold / HoldTime), 1f, 1f);
    }

    IEnumerator Plant()
    {
        planting = true;
        holdGroup.alpha = 0f;
        pc.enabled = false;
        Transform model = anim != null ? anim.transform : pc.transform;
        Vector3 fwd = CosmeticAccessory.TrueForward(anim, model);
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = pc.transform.forward;
        fwd.Normalize();
        float yaw = pc.transform.eulerAngles.y;
        Vector3 spawn = pc.transform.position + Vector3.up * 0.05f;
        float feetY = pc.Body != null ? pc.Body.bounds.min.y : pc.transform.position.y;
        Vector3 ground = Ground(new Vector3(spawn.x, feetY, spawn.z) + fwd * h * 0.5f, feetY);

        if (flag != null) { flag.Vanish(); flag = null; }
        CheckpointFlag f = CheckpointFlag.Create(ground, h);
        f.Lift = h * 0.4f;
        leanAxis = Vector3.Cross(Vector3.up, fwd);
        Vector3 side = leanAxis;
        Vector3 shoulder = pc.transform.position + Vector3.up * (h * 0.5f);

        float t = 0f;
        bool hit = false;
        while (t < 1.45f)
        {
            t += Time.deltaTime;
            if (t < 0.45f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.45f);
                lean = Mathf.Lerp(0f, 22f, k);
                armWeight = k;
                f.Lift = Mathf.Lerp(h * 0.4f, h * 0.6f, k);
            }
            else if (t < 0.6f)
            {
                float k = (t - 0.45f) / 0.15f;
                lean = Mathf.Lerp(22f, 40f, k);
                f.Lift = Mathf.Lerp(h * 0.6f, 0f, k * k);
            }
            else
            {
                if (!hit)
                {
                    hit = true;
                    f.Lift = 0f;
                    f.Impact();
                }
                if (t > 0.9f)
                {
                    float k = Mathf.SmoothStep(0f, 1f, (t - 0.9f) / 0.55f);
                    lean = Mathf.Lerp(40f, 0f, k);
                    armWeight = 1f - k;
                }
            }
            gripR = f.Grip(0.62f) + side * h * 0.03f - fwd * h * 0.03f;
            gripL = f.Grip(0.45f) - side * h * 0.03f - fwd * h * 0.03f;
            poleR = shoulder + side * h * 0.5f - Vector3.up * h * 0.2f;
            poleL = shoulder - side * h * 0.5f - Vector3.up * h * 0.2f;
            yield return null;
        }
        lean = 0f;
        armWeight = 0f;
        if (pc != null) pc.enabled = true;

        PortableCheckpoint.Add(-1);
        CheckpointManager.Plant(SceneManager.GetActiveScene().name, spawn, yaw);
        PortableCheckpoint.flagPos = ground;
        flag = f;
        CheckpointManager.ShowToast("CHECKPOINT PLANTED", "SINGLE USE  -  " + PortableCheckpoint.Count + " LEFT");
        planting = false;
    }

    void LateUpdate()
    {
        if (!planting) return;
        if (lean > 0.01f)
        {
            if (spine != null) spine.rotation = Quaternion.AngleAxis(lean * 0.55f, leanAxis) * spine.rotation;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(lean * 0.45f, leanAxis) * chest.rotation;
        }
        if (armWeight > 0.001f)
        {
            Solve(armR, gripR, poleR, armWeight);
            Solve(armL, gripL, poleL, armWeight);
        }
    }

    static void Solve(Transform[] arm, Vector3 target, Vector3 pole, float w)
    {
        if (arm[0] == null || arm[1] == null || arm[2] == null) return;
        Vector3 a = arm[0].position, b = arm[1].position, c = arm[2].position;
        float l1 = (b - a).magnitude, l2 = (c - b).magnitude;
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
        arm[0].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(b - a, elbow - a), w) * arm[0].rotation;
        b = arm[1].position;
        c = arm[2].position;
        arm[1].rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(c - b, a + dir * d - b), w) * arm[1].rotation;
    }

    void BuildHud()
    {
        GameObject cgo = new GameObject("Checkpoint_HUD", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);
        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 55;
        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject w = GameUIKit.Sliced(cgo.transform, "Widget", GameUIKit.Frame(24, new Color(0.06f, 0.1f, 0.28f, 0.88f), GameUIKit.Cyan, 3, 8, GameUIKit.Cyan));
        GameUIKit.Place((RectTransform)w.transform, new Vector2(1f, 0f), new Vector2(-36f, 36f), new Vector2(470f, 112f), new Vector2(1f, 0f));
        widget = w.AddComponent<CanvasGroup>();
        widget.alpha = 0f;
        widget.blocksRaycasts = false;
        GameObject ig = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        ig.transform.SetParent(w.transform, false);
        icon = ig.GetComponent<Image>();
        icon.raycastTarget = false;
        ShopItem item = ShopCatalog.Get(PortableCheckpoint.ItemId);
        if (item != null) icon.sprite = ShopIcons.For(item);
        GameUIKit.Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(92f, 92f), new Vector2(0f, 0.5f));
        countText = GameUIKit.Text(w.transform, "x0", 44, TextAlignmentOptions.MidlineLeft, Color.white, true);
        countText.enableAutoSizing = true;
        countText.fontSizeMin = 24f;
        countText.fontSizeMax = 44f;
        GameUIKit.Glow(countText, GameUIKit.Ink);
        GameUIKit.Place(countText.rectTransform, new Vector2(0f, 0.5f), new Vector2(112f, 16f), new Vector2(96f, 54f), new Vector2(0f, 0.5f));
        activeText = GameUIKit.Text(w.transform, "", 17, TextAlignmentOptions.MidlineLeft, GameUIKit.Soft, true);
        activeText.enableAutoSizing = true;
        activeText.fontSizeMin = 11f;
        activeText.fontSizeMax = 17f;
        GameUIKit.Place(activeText.rectTransform, new Vector2(0f, 0.5f), new Vector2(214f, 16f), new Vector2(236f, 30f), new Vector2(0f, 0.5f));
        hintText = GameUIKit.Text(w.transform, "", 21, TextAlignmentOptions.MidlineLeft, Color.white, true);
        hintText.richText = true;
        hintText.enableAutoSizing = true;
        hintText.fontSizeMin = 13f;
        hintText.fontSizeMax = 21f;
        GameUIKit.Place(hintText.rectTransform, new Vector2(0f, 0.5f), new Vector2(114f, -28f), new Vector2(338f, 34f), new Vector2(0f, 0.5f));

        GameObject hg = new GameObject("Hold", typeof(RectTransform));
        hg.transform.SetParent(cgo.transform, false);
        GameUIKit.Place((RectTransform)hg.transform, new Vector2(0.5f, 0f), new Vector2(0f, 260f), new Vector2(460f, 90f), new Vector2(0.5f, 0f));
        holdGroup = hg.AddComponent<CanvasGroup>();
        holdGroup.alpha = 0f;
        holdGroup.blocksRaycasts = false;
        TextMeshProUGUI ht = GameUIKit.Text(hg.transform, "PLANTING CHECKPOINT...", 30, TextAlignmentOptions.Center, Color.white, true);
        GameUIKit.Glow(ht, new Color(0f, 0f, 0f, 0.9f));
        GameUIKit.Place(ht.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(460f, 40f), new Vector2(0.5f, 0.5f));
        GameObject track = GameUIKit.Sliced(hg.transform, "Track", GameUIKit.Frame(12, GameUIKit.Ink, GameUIKit.Edge, 3, 0, Color.clear));
        GameUIKit.Place((RectTransform)track.transform, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(420f, 26f), new Vector2(0.5f, 0f));
        GameObject fill = GameUIKit.Sliced(track.transform, "Fill", GameUIKit.Frame(8, new Color(0.3f, 1f, 0.75f), Color.white, 2, 6, new Color(0.3f, 1f, 0.75f)));
        holdFill = (RectTransform)fill.transform;
        holdFill.anchorMin = Vector2.zero;
        holdFill.anchorMax = Vector2.one;
        holdFill.offsetMin = new Vector2(4f, 4f);
        holdFill.offsetMax = new Vector2(-4f, -4f);
        holdFill.pivot = new Vector2(0f, 0.5f);
        holdFill.localScale = new Vector3(0f, 1f, 1f);
        if (GameUIKit.Font != null) GameUIKit.ApplyFont(cgo);
    }
}

public class CheckpointFlag : MonoBehaviour
{
    static readonly Color Teal = new Color(0.3f, 1f, 0.75f);

    public float Lift;
    float h;
    Transform pole;
    Transform cloth;
    Mesh clothMesh;
    Vector3[] baseVerts;
    Vector3[] verts;
    float unfurl;
    bool planted;
    Light lamp;
    Renderer orb;
    LineRenderer beam, ring;
    AudioSource audioSrc;
    float t;
    float width, height;

    public static CheckpointFlag Create(Vector3 ground, float playerHeight)
    {
        GameObject g = new GameObject("Planted Checkpoint");
        g.transform.position = ground;
        CheckpointFlag f = g.AddComponent<CheckpointFlag>();
        f.Build(playerHeight);
        return f;
    }

    static Material Mat(Color c, float metal, float gloss, float emit)
    {
        Material m = new Material(Shader.Find("Standard"));
        m.color = c;
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Glossiness", gloss);
        if (emit > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emit);
        }
        return m;
    }

    Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g.transform;
    }

    void Build(float playerHeight)
    {
        h = playerHeight;
        float s = h / 1.8f;
        Material stone = Mat(new Color(0.42f, 0.44f, 0.5f), 0.1f, 0.3f, 0f);
        Material metal = Mat(new Color(0.85f, 0.87f, 0.92f), 0.9f, 0.75f, 0f);
        Material gold = Mat(new Color(1f, 0.82f, 0.3f), 0.8f, 0.8f, 0.8f);
        Material glow = Mat(Teal, 0f, 0.5f, 0.6f);

        Part(PrimitiveType.Cylinder, transform, new Vector3(0f, 0.04f * s, 0f), new Vector3(0.7f * s, 0.04f * s, 0.7f * s), stone);
        Part(PrimitiveType.Cylinder, transform, new Vector3(0f, 0.09f * s, 0f), new Vector3(0.45f * s, 0.03f * s, 0.45f * s), glow);

        pole = new GameObject("Pole").transform;
        pole.SetParent(transform, false);
        float len = 2f * s;
        Part(PrimitiveType.Cylinder, pole, new Vector3(0f, len * 0.5f, 0f), new Vector3(0.06f * s, len * 0.5f, 0.06f * s), metal);
        Part(PrimitiveType.Cylinder, pole, new Vector3(0f, 0.12f * s, 0f), new Vector3(0.1f * s, 0.12f * s, 0.1f * s), metal);
        orb = Part(PrimitiveType.Sphere, pole, new Vector3(0f, len + 0.06f * s, 0f), Vector3.one * 0.16f * s, gold).GetComponent<Renderer>();

        width = 0.9f * s;
        height = 0.55f * s;
        cloth = new GameObject("Cloth").transform;
        cloth.SetParent(pole, false);
        cloth.localPosition = new Vector3(0.03f * s, len - height - 0.05f * s, 0f);
        clothMesh = BuildCloth(width, height);
        cloth.gameObject.AddComponent<MeshFilter>().sharedMesh = clothMesh;
        cloth.gameObject.AddComponent<MeshRenderer>().sharedMaterial = glow;
        cloth.localScale = new Vector3(0.05f, 1f, 1f);

        GameObject lg = new GameObject("Light");
        lg.transform.SetParent(pole, false);
        lg.transform.localPosition = new Vector3(0f, len, 0f);
        lamp = lg.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = Teal;
        lamp.range = 6f * s;
        lamp.intensity = 0f;

        beam = Line("Beam", 2, 0.25f * s);
        beam.SetPosition(0, transform.position + Vector3.up * len);
        beam.SetPosition(1, transform.position + Vector3.up * (len + 14f * s));
        beam.colorGradient = Grad(0.55f, 0f);
        beam.enabled = false;
        ring = Line("Ring", 40, 0.06f * s);
        ring.loop = true;
        ring.enabled = false;

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.spatialBlend = 0.7f;
        audioSrc.playOnAwake = false;
        audioSrc.minDistance = 4f;
        audioSrc.maxDistance = 40f;
    }

    LineRenderer Line(string n, int count, float w)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(transform, false);
        LineRenderer l = g.AddComponent<LineRenderer>();
        l.positionCount = count;
        l.useWorldSpace = true;
        l.widthMultiplier = w;
        l.sharedMaterial = CosmeticFX.Mat("band", true, 2f);
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false;
        return l;
    }

    static Gradient Grad(float a0, float a1)
    {
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Teal, 0f), new GradientColorKey(Teal, 1f) }, new[] { new GradientAlphaKey(a0, 0f), new GradientAlphaKey(a1, 1f) });
        return g;
    }

    Mesh BuildCloth(float w, float hh)
    {
        const int nx = 12, ny = 6;
        int per = (nx + 1) * (ny + 1);
        baseVerts = new Vector3[per * 2];
        Vector3[] normals = new Vector3[per * 2];
        Vector2[] uv = new Vector2[per * 2];
        int[] tris = new int[nx * ny * 12];
        int k = 0;
        for (int side = 0; side < 2; side++)
            for (int y = 0; y <= ny; y++)
                for (int x = 0; x <= nx; x++)
                {
                    int i = side * per + y * (nx + 1) + x;
                    float u = x / (float)nx;
                    float v = y / (float)ny;
                    float taper = Mathf.Lerp(1f, 0.82f, u);
                    float notch = u > 0.75f ? Mathf.Abs(v - 0.5f) < 0.18f ? (u - 0.75f) * 0.6f : 0f : 0f;
                    baseVerts[i] = new Vector3(u * w - notch * w, (0.5f + (v - 0.5f) * taper) * hh, 0f);
                    normals[i] = side == 0 ? Vector3.back : Vector3.forward;
                    uv[i] = new Vector2(u, v);
                }
        for (int side = 0; side < 2; side++)
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    int a = side * per + y * (nx + 1) + x;
                    int b = a + nx + 1;
                    if (side == 0)
                    {
                        tris[k++] = a; tris[k++] = b; tris[k++] = a + 1;
                        tris[k++] = a + 1; tris[k++] = b; tris[k++] = b + 1;
                    }
                    else
                    {
                        tris[k++] = a; tris[k++] = a + 1; tris[k++] = b;
                        tris[k++] = a + 1; tris[k++] = b + 1; tris[k++] = b;
                    }
                }
        verts = (Vector3[])baseVerts.Clone();
        Mesh m = new Mesh();
        m.vertices = verts;
        m.normals = normals;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateBounds();
        return m;
    }

    public Vector3 Grip(float along)
    {
        return pole.position + Vector3.up * (2f * h / 1.8f * along);
    }

    public void Settle()
    {
        Lift = 0f;
        planted = true;
        unfurl = 1f;
        beam.enabled = true;
        ring.enabled = true;
        lamp.intensity = 1.6f;
    }

    public void Impact()
    {
        Settle();
        unfurl = 0f;
        lamp.intensity = 6f;
        audioSrc.PlayOneShot(KeyDoorBoot.Noise("cp_thud", 0.45f, 0.12f, 70f, 40f, 0.9f, 0.005f), 1f);
        audioSrc.PlayOneShot(KeyDoorBoot.Tone("cp_chime", 1.1f, new[] { 784f, 988f, 1175f, 1568f }, 4f, 0.25f), 0.8f);
        Burst("smoke", false, new Color(0.75f, 0.7f, 0.62f, 0.8f), 26, 0.4f, 2.5f, 0.9f);
        Burst("star", true, Teal, 30, 0.12f, 5f, 0.8f);
    }

    void Burst(string tex, bool additive, Color c, int count, float size, float speed, float life)
    {
        float s = h / 1.8f;
        ParticleSystem ps = CosmeticFX.Ps(transform, "Burst", CosmeticFX.Mat(tex, additive, additive ? 2.5f : 1f), count + 5);
        ps.transform.localPosition = Vector3.up * 0.1f * s;
        ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        ParticleSystem.MainModule m = ps.main;
        m.loop = false;
        m.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        m.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f * s, speed * s);
        m.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f * s, size * 1.4f * s);
        m.startColor = c;
        m.gravityModifier = additive ? -0.05f : 0.3f;
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 75f;
        sh.radius = 0.25f * s;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        CosmeticFX.Fade(ps, c, c);
        ps.Emit(count);
        Destroy(ps.gameObject, life + 0.5f);
    }

    public void Consume()
    {
        Settle();
        StartCoroutine(ConsumeRoutine());
    }

    IEnumerator ConsumeRoutine()
    {
        audioSrc.PlayOneShot(KeyDoorBoot.Tone("cp_used", 1.4f, new[] { 1568f, 1175f, 988f, 784f }, 3f, 0.22f), 0.9f);
        Burst("star", true, Teal, 50, 0.15f, 4f, 1.2f);
        float e = 0f;
        Vector3 s0 = transform.localScale;
        while (e < 1.6f)
        {
            e += Time.deltaTime;
            float k = Mathf.Clamp01(e / 1.6f);
            lamp.intensity = Mathf.Lerp(8f, 0f, k);
            transform.localScale = new Vector3(s0.x * (1f - k * k), s0.y * (1f - k * k * 0.5f), s0.z * (1f - k * k));
            yield return null;
        }
        Destroy(gameObject);
    }

    public void Vanish()
    {
        StopAllCoroutines();
        StartCoroutine(VanishRoutine());
    }

    IEnumerator VanishRoutine()
    {
        float e = 0f;
        Vector3 s0 = transform.localScale;
        while (e < 0.45f)
        {
            e += Time.deltaTime;
            transform.localScale = s0 * (1f - e / 0.45f);
            yield return null;
        }
        Destroy(gameObject);
    }

    void Update()
    {
        t += Time.deltaTime;
        pole.localPosition = Vector3.up * Lift;
        if (!planted) return;

        unfurl = Mathf.MoveTowards(unfurl, 1f, Time.deltaTime * 2.5f);
        float ease = 1f - Mathf.Pow(1f - unfurl, 3f);
        cloth.localScale = new Vector3(Mathf.Lerp(0.05f, 1f, ease), 1f, 1f);
        lamp.intensity = Mathf.Lerp(lamp.intensity, 1.6f + Mathf.Sin(t * 3f) * 0.4f, Time.deltaTime * 3f);

        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 b = baseVerts[i];
            float u = b.x / width;
            verts[i] = new Vector3(b.x, b.y - u * u * height * 0.06f, Mathf.Sin(t * 5f - u * 7f) * u * width * 0.12f + Mathf.Sin(t * 2.3f + b.y * 4f) * u * width * 0.04f);
        }
        clothMesh.vertices = verts;
        clothMesh.RecalculateBounds();

        float s = h / 1.8f;
        float r = Mathf.Lerp(0.3f, 1.4f, Mathf.Repeat(t * 0.5f, 1f)) * s;
        float a = 1f - Mathf.Repeat(t * 0.5f, 1f);
        for (int i = 0; i < 40; i++)
        {
            float ang = i / 40f * Mathf.PI * 2f;
            ring.SetPosition(i, transform.position + new Vector3(Mathf.Cos(ang) * r, 0.06f, Mathf.Sin(ang) * r));
        }
        ring.colorGradient = Grad(a * 0.9f, a * 0.9f);
        beam.widthMultiplier = (0.2f + Mathf.Sin(t * 2f) * 0.05f) * s;
    }
}
