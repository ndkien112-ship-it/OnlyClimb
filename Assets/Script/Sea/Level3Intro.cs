using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Level3Intro : MonoBehaviour
{
    public RowBoat boat;
    public Transform yacht;
    public Font titleFont;
    public string levelTitle = "LEVEL 3";
    public string levelName = "LOST AT SEA";
    public string tagline = "NO LAND.  NO WAY BACK.";
    public string objective = "REACH THE YACHT";
    public string hint = "W / S  ROW      A / D  STEER";
    public bool alwaysPlay = false;
    public float markerHeight = 30f;

    static bool seen;

    struct Line
    {
        public float a, b;
        public string text;
        public Line(float a, float b, string t) { this.a = a; this.b = b; text = t; }
    }

    readonly Line[] lines =
    {
        new Line(3.9f, 5.6f, "...ugh...  my head..."),
        new Line(6.0f, 7.6f, "Where... am I?"),
        new Line(7.8f, 9.7f, "The door... it threw me into the middle of the ocean?!"),
        new Line(15.9f, 17.8f, "Wait... is that a ship?"),
        new Line(19.7f, 21.4f, "I have to reach it. Now."),
    };

    const float End = 23.6f;

    PlayerController player;
    CharacterController body;
    Animator anim;
    Camera cam;
    AudioSource sea, sfx;
    readonly List<Canvas> hidden = new List<Canvas>();
    float t = -1f;
    float skipHold;
    bool standing;
    bool finished;
    Vector3 lieLocal, standLocal;
    Quaternion lieRot;
    Vector3 camVel;
    readonly Dictionary<Renderer, UnityEngine.Rendering.ShadowCastingMode> hiddenBody = new Dictionary<Renderer, UnityEngine.Rendering.ShadowCastingMode>();

    void HideBody()
    {
        foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || hiddenBody.ContainsKey(r)) continue;
            hiddenBody[r] = r.shadowCastingMode;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }
    }

    void ShowBody()
    {
        foreach (KeyValuePair<Renderer, UnityEngine.Rendering.ShadowCastingMode> kv in hiddenBody)
            if (kv.Key != null) kv.Key.shadowCastingMode = kv.Value;
        hiddenBody.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    static void OnLoaded(Scene s, LoadSceneMode m)
    {
        if (s.name.ToLower().Contains("menu")) seen = false;
    }

    public static bool Playing { get; private set; }

    void Start()
    {
        SkyLife sl = FindObjectOfType<SkyLife>();
        if (sl != null) Destroy(sl.gameObject);

        sea = gameObject.AddComponent<AudioSource>();
        sea.clip = SoundBank.Load("ocean_loop");
        sea.loop = true;
        sea.volume = 0.45f;
        sea.spatialBlend = 0f;
        if (sea.clip != null) sea.Play();
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        player = FindObjectOfType<PlayerController>();
        BoatRower deckTest = boat != null ? boat.GetComponent<BoatRower>() : null;
        if (player == null || boat == null || (seen && !alwaysPlay) || (deckTest != null && deckTest.startOnDeck))
        {
            finished = true;
            if (boat != null)
            {
                boat.drift = Vector3.zero;
                BoatRower br = boat.GetComponent<BoatRower>();
                if (br != null) br.Begin();
            }
            return;
        }
        seen = true;
        Begin();
    }

    void Begin()
    {
        Playing = true;
        body = player.Body;
        anim = player.GetComponentInChildren<Animator>();
        player.enabled = false;
        if (body != null) body.enabled = false;

        player.transform.SetParent(boat.transform, true);
        lieLocal = new Vector3(0f, boat.FloorY + 0.16f, 1.2f);
        lieRot = Quaternion.Euler(-90f, 0f, 0f);
        standLocal = new Vector3(0f, boat.FloorY + 0.02f, -0.45f);
        player.transform.localPosition = lieLocal;
        player.transform.localRotation = lieRot;
        if (anim != null) anim.speed = 0f;

        foreach (Canvas c in FindObjectsOfType<Canvas>())
            if (c.enabled && c.isRootCanvas) { c.enabled = false; hidden.Add(c); }

        GameObject cg = new GameObject("Level3 Intro Camera");
        cam = cg.AddComponent<Camera>();
        cam.depth = 60f;
        cam.fieldOfView = 62f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 9000f;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.allowHDR = true;
        t = 0f;
        HideBody();
        Pose(0f, true);
    }

    Vector3 Head()
    {
        float h = body != null ? body.height * Mathf.Abs(player.transform.lossyScale.y) : 1.8f;
        return player.transform.TransformPoint(Vector3.up * (h * 0.88f / Mathf.Max(0.0001f, Mathf.Abs(player.transform.lossyScale.y))));
    }

    static float S(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x)); }

    void Update()
    {
        if (finished || t < 0f) return;
        float dt = Time.deltaTime;
        t += dt;
        if (t < 9.5f) HideBody();
        else if (hiddenBody.Count > 0) ShowBody();

        bool hold = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter);
        skipHold = hold && t > 1.5f ? skipHold + dt : 0f;
        if (skipHold > 0.8f && t < 19.6f)
        {
            t = 19.6f;
            skipHold = 0f;
        }

        if (t >= 3.0f && t - dt < 3.0f) Play("boat_creak", 0.6f);
        if (t >= 8.4f && t - dt < 8.4f) Play("seagull", 0.45f);
        if (t >= 12.5f && t - dt < 12.5f) Play("seagull", 0.3f);
        if (t >= 11.0f && t - dt < 11.0f) Play("arrival_sting", 0.55f);

        if (t >= 19.9f && !standing)
        {
            standing = true;
            if (anim != null) anim.speed = 1f;
        }
        if (standing)
        {
            float k = S(19.9f, 21.4f, t);
            player.transform.localRotation = Quaternion.Slerp(lieRot, Quaternion.identity, k);
            player.transform.localPosition = Vector3.Lerp(lieLocal, standLocal, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.35f;
        }

        Pose(dt, false);
        if (t >= End) Finish();
    }

    void Pose(float dt, bool snap)
    {
        if (cam == null) return;
        Transform b = boat.transform;
        Vector3 bp = b.position;
        Vector3 head = Head();
        Vector3 pos, look;
        float fov = 62f;
        float sway = Mathf.PerlinNoise(t * 0.4f, 0.3f) - 0.5f;

        if (t < 9.5f)
        {
            pos = head + b.up * 0.12f;
            Vector3 sky = (b.up * 1f + b.forward * 0.35f + b.right * sway * 0.4f).normalized;
            Vector3 side = (b.right * 0.95f + b.up * 0.18f - b.forward * 0.15f).normalized;
            Vector3 dir = Vector3.Slerp(sky, side, S(6.6f, 8.8f, t));
            look = pos + dir * 10f;
            fov = Mathf.Lerp(70f, 60f, S(3f, 7f, t));
        }
        else if (t < 15.2f)
        {
            float k = S(9.5f, 14.8f, t);
            float ang = Mathf.Lerp(-30f, 70f, k);
            float dist = Mathf.Lerp(3f, 42f, k);
            float hgt = Mathf.Lerp(1.6f, 24f, k);
            Vector3 back = Quaternion.AngleAxis(ang, Vector3.up) * Flat(b.right);
            pos = bp + back * dist + Vector3.up * hgt;
            look = bp + Vector3.up * Mathf.Lerp(0.8f, 0f, k);
            fov = Mathf.Lerp(60f, 48f, k);
        }
        else if (t < 19.6f)
        {
            float k = S(15.2f, 18.0f, t);
            Vector3 toY = yacht != null ? Flat(yacht.position - bp).normalized : Flat(b.forward);
            Vector3 start = bp + Quaternion.AngleAxis(70f, Vector3.up) * Flat(b.right) * 42f + Vector3.up * 24f;
            Vector3 endP = bp - toY * 5.5f + Vector3.up * 3.2f + Vector3.Cross(Vector3.up, toY) * 1.2f;
            pos = Vector3.Lerp(start, endP, k);
            Vector3 target = yacht != null ? yacht.position + Vector3.up * 7f : bp + toY * 400f;
            look = Vector3.Lerp(bp, target, S(15.6f, 18.4f, t));
            fov = Mathf.Lerp(48f, 20f, S(16.4f, 19.0f, t));
        }
        else
        {
            float k = S(19.6f, 22.6f, t);
            Vector3 fwd = Flat(b.forward);
            Vector3 toY = yacht != null ? Flat(yacht.position - bp).normalized : fwd;
            Vector3 from = bp - toY * 5.5f + Vector3.up * 3.2f + Vector3.Cross(Vector3.up, toY) * 1.2f;
            Vector3 to = bp - fwd * 4.6f + Vector3.up * 2.4f;
            pos = Vector3.Lerp(from, to, k);
            Vector3 target = yacht != null ? yacht.position + Vector3.up * 7f : bp + toY * 400f;
            look = Vector3.Lerp(target, bp + fwd * 6f + Vector3.up * 1f, k);
            fov = Mathf.Lerp(20f, 58f, k);
        }

        cam.transform.position = snap ? pos : Vector3.SmoothDamp(cam.transform.position, pos, ref camVel, 0.12f);
        Quaternion want = Quaternion.LookRotation(look - cam.transform.position, Vector3.up);
        cam.transform.rotation = snap ? want : Quaternion.Slerp(cam.transform.rotation, want, 1f - Mathf.Exp(-dt * 8f));
        cam.fieldOfView = fov;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 1e-5f ? Vector3.forward : v.normalized;
    }

    void Play(string name, float vol)
    {
        AudioClip c = SoundBank.Load(name);
        if (c != null && sfx != null) sfx.PlayOneShot(c, vol);
    }

    void Finish()
    {
        finished = true;
        Playing = false;
        boat.drift = Vector3.zero;
        player.transform.SetParent(null, true);
        player.transform.rotation = Quaternion.Euler(0f, boat.transform.eulerAngles.y, 0f);
        if (body != null) body.enabled = true;
        player.enabled = true;
        if (anim != null) anim.speed = 1f;
        foreach (Canvas c in hidden) if (c != null) c.enabled = true;
        hidden.Clear();
        ShowBody();
        if (cam != null) Destroy(cam.gameObject);
        BoatRower rower = boat.GetComponent<BoatRower>();
        if (rower != null) rower.Begin();
        CheckpointManager.ShowToast(objective, "FOLLOW THE HORIZON");
    }

    float Openness()
    {
        float[] kt = { 3.0f, 3.6f, 4.15f, 4.35f, 4.6f, 5.2f, 5.5f, 5.7f, 6.0f, 6.6f };
        float[] kv = { 0.0f, 0.32f, 0.3f, 0.04f, 0.06f, 0.6f, 0.58f, 0.18f, 0.2f, 1.0f };
        if (t <= kt[0]) return 0f;
        for (int i = 0; i < kt.Length - 1; i++)
            if (t <= kt[i + 1]) return Mathf.Lerp(kv[i], kv[i + 1], Mathf.SmoothStep(0f, 1f, (t - kt[i]) / (kt[i + 1] - kt[i])));
        return 1f;
    }

    void Rect(float x, float y, float w, float h, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(new UnityEngine.Rect(x, y, w, h), KeyDoorBoot.White);
        GUI.color = Color.white;
    }

    void OnGUI()
    {
        if (finished || t < 0f) return;
        float W = Screen.width, H = Screen.height;
        GUI.depth = -100;
        GUI.color = Color.white;

        if (t < 3.0f)
        {
            float k = S(0f, 1.6f, t);
            Rect(0, 0, W, H, Color.Lerp(Color.white, Color.black, k));
        }
        else if (t < 7f)
        {
            float o = Openness();
            float lid = (1f - o) * H * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                float e = i * H * 0.018f;
                float a = i == 0 ? 1f : 0.55f / i;
                Rect(0, 0, W, lid + e, new Color(0f, 0f, 0f, a));
                Rect(0, H - lid - e, W, lid + e, new Color(0f, 0f, 0f, a));
            }
            Rect(0, 0, W, H, new Color(1f, 0.97f, 0.92f, (1f - o) * 0.35f + Mathf.Max(0f, 0.25f - (t - 3f) * 0.06f)));
            float v = Mathf.Clamp01(1f - (t - 3f) / 4f) * 0.6f;
            for (int i = 0; i < 5; i++)
            {
                float s = (i + 1) * W * 0.035f;
                Rect(0, 0, s, H, new Color(0f, 0f, 0f, v / 5f));
                Rect(W - s, 0, s, H, new Color(0f, 0f, 0f, v / 5f));
            }
        }

        float bars = S(9.3f, 10.3f, t) * (1f - S(22.4f, 23.4f, t));
        if (bars > 0.001f)
        {
            float bh = H * 0.11f * bars;
            Rect(0, 0, W, bh, Color.black);
            Rect(0, H - bh, W, bh, Color.black);
        }

        float ta = S(11.0f, 11.8f, t) * (1f - S(14.2f, 15.0f, t));
        if (ta > 0.001f)
        {
            float rise = (1f - S(11.0f, 12.0f, t)) * H * 0.03f;
            GUIStyle big = Title(Mathf.RoundToInt(H * 0.13f), new Color(1f, 0.85f, 0.25f, ta));
            GUIStyle mid = Title(Mathf.RoundToInt(H * 0.055f), new Color(0.35f, 0.92f, 1f, ta));
            GUIStyle small = Title(Mathf.RoundToInt(H * 0.028f), new Color(1f, 1f, 1f, ta * 0.9f));
            Shadowed(new UnityEngine.Rect(0, H * 0.30f + rise, W, H * 0.16f), levelTitle, big, ta);
            float lineW = W * 0.28f * S(11.3f, 12.3f, t);
            Rect(W * 0.5f - lineW, H * 0.47f + rise, lineW * 2f, Mathf.Max(2f, H * 0.004f), new Color(1f, 1f, 1f, ta * 0.8f));
            Shadowed(new UnityEngine.Rect(0, H * 0.49f + rise, W, H * 0.08f), levelName, mid, ta);
            Shadowed(new UnityEngine.Rect(0, H * 0.58f + rise, W, H * 0.04f), tagline, small, ta);
        }

        float oa = S(16.4f, 17.0f, t) * (1f - S(19.2f, 19.8f, t));
        if (oa > 0.001f && cam != null && yacht != null)
        {
            Vector3 sp = cam.WorldToScreenPoint(yacht.position + Vector3.up * markerHeight);
            if (sp.z > 0f)
            {
                float y = H - sp.y;
                float pulse = 1f + Mathf.Sin(t * 6f) * 0.12f;
                float s = H * 0.03f * pulse;
                GUI.color = new Color(1f, 0.85f, 0.25f, oa);
                Matrix4x4 keep = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, new Vector2(sp.x, y));
                GUI.DrawTexture(new UnityEngine.Rect(sp.x - s * 0.5f, y - s * 0.5f, s, s), KeyDoorBoot.White);
                GUI.matrix = keep;
                GUI.color = Color.white;
                GUIStyle ms = Title(Mathf.RoundToInt(H * 0.026f), new Color(1f, 0.85f, 0.25f, oa));
                Shadowed(new UnityEngine.Rect(sp.x - 200, y - s * 2.4f, 400, s * 1.4f), "~ " + Mathf.RoundToInt(Vector3.Distance(boat.transform.position, yacht.position)) + " M", ms, oa);
            }
            GUIStyle head = Title(Mathf.RoundToInt(H * 0.026f), new Color(0.35f, 0.92f, 1f, oa));
            GUIStyle obj = Title(Mathf.RoundToInt(H * 0.05f), new Color(1f, 1f, 1f, oa));
            float top = H * 0.15f;
            Shadowed(new UnityEngine.Rect(0, top, W, H * 0.04f), "OBJECTIVE", head, oa);
            Shadowed(new UnityEngine.Rect(0, top + H * 0.035f, W, H * 0.07f), objective, obj, oa);
        }

        float ha = S(21.0f, 21.5f, t) * (1f - S(23.0f, 23.6f, t));
        if (ha > 0.001f)
        {
            GUIStyle hs = Title(Mathf.RoundToInt(H * 0.034f), new Color(1f, 0.85f, 0.25f, ha));
            Vector2 hz = hs.CalcSize(new GUIContent(hint));
            Rect(W * 0.5f - hz.x * 0.5f - 30f, H * 0.66f - 8f, hz.x + 60f, hz.y + 16f, new Color(0f, 0.08f, 0.15f, ha * 0.55f));
            Shadowed(new UnityEngine.Rect(0, H * 0.66f, W, hz.y), hint, hs, ha);
        }

        foreach (Line l in lines)
        {
            float a = S(l.a, l.a + 0.3f, t) * (1f - S(l.b - 0.3f, l.b, t));
            if (a < 0.001f) continue;
            GUIStyle st = Title(Mathf.RoundToInt(H * 0.036f), new Color(1f, 1f, 1f, a));
            Vector2 size = st.CalcSize(new GUIContent(l.text));
            float y = H * (bars > 0.5f ? 0.78f : 0.82f);
            Rect(W * 0.5f - size.x * 0.5f - 28f, y - 8f, size.x + 56f, size.y + 16f, new Color(0f, 0.06f, 0.12f, a * 0.55f));
            Rect(W * 0.5f - size.x * 0.5f - 28f, y - 8f, 6f, size.y + 16f, new Color(0.35f, 0.92f, 1f, a));
            Shadowed(new UnityEngine.Rect(0, y, W, size.y), l.text, st, a);
        }

        if (t > 1.5f && t < 19.6f)
        {
            GUIStyle ks = Title(Mathf.RoundToInt(H * 0.022f), new Color(1f, 1f, 1f, 0.8f));
            ks.alignment = TextAnchor.MiddleRight;
            Shadowed(new UnityEngine.Rect(W * 0.5f, H * 0.93f, W * 0.47f, H * 0.04f), "HOLD SPACE TO SKIP", ks, 0.8f);
            if (skipHold > 0f) Rect(W * 0.97f - W * 0.12f, H * 0.972f, W * 0.12f * Mathf.Clamp01(skipHold / 0.8f), 4f, new Color(1f, 0.85f, 0.25f, 0.9f));
        }
        GUI.color = Color.white;
    }

    GUIStyle Title(int size, Color c)
    {
        GUIStyle s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Normal, wordWrap = false, clipping = TextClipping.Overflow };
        if (titleFont != null) s.font = titleFont;
        else s.fontStyle = FontStyle.Bold;
        s.normal.textColor = c;
        return s;
    }

    void Shadowed(UnityEngine.Rect r, string text, GUIStyle s, float a)
    {
        Color keep = s.normal.textColor;
        s.normal.textColor = new Color(0f, 0f, 0f, a * 0.85f);
        float o = Mathf.Max(2f, s.fontSize * 0.04f);
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if (x != 0 || y != 0) GUI.Label(new UnityEngine.Rect(r.x + x * o, r.y + y * o, r.width, r.height), text, s);
        GUI.Label(new UnityEngine.Rect(r.x + o * 0.5f, r.y + o * 1.6f, r.width, r.height), text, s);
        s.normal.textColor = keep;
        GUI.Label(r, text, s);
    }
}
