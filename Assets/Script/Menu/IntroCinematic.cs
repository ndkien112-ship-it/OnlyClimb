using System;
using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class IntroCinematic : MonoBehaviour
{
    static string lastScene = "";
    static string gameTitle = "REACH THE TOP";
    public static bool Playing { get; private set; }

    static readonly string[] TrapTypes = { "CrossbowTurret", "BombMortar", "SpikeTrap", "SawRunner", "GuillotineTrap", "SpikeBlockSpinner", "HammerSmash", "BladeSpinner", "SpinBlade", "SpikeRoller", "PunchTrap", "RollingBarrelSpawner" };

    PlayerController pc;
    Transform player;
    Animator anim;
    Camera cam;
    CinemachineBrain brain;
    readonly List<Behaviour> camScripts = new List<Behaviour>();
    readonly List<GameObject> hidden = new List<GameObject>();
    readonly List<LavaRiser> lavas = new List<LavaRiser>();
    float h = 1.8f;

    RectTransform barTop, barBottom, caption, titleGroup, skipFill, controls;
    TextMeshProUGUI heading, body, counter, titleText, tagline, bigText;
    CanvasGroup captionGroup, titleCanvas, controlsGroup, bigGroup;
    Image fade;
    GameObject canvasGo;
    AudioSource sfx;
    float skipHold;
    bool skipping;
    int shotIndex, shotCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        Scene s = SceneManager.GetActiveScene();
        lastScene = s.name;
        if (IsMenu(s.name)) Remember();
    }

    static bool IsMenu(string n)
    {
        return n.ToLower().Contains("menu");
    }

    static void OnLoaded(Scene s, LoadSceneMode m)
    {
        bool fromMenu = IsMenu(lastScene);
        lastScene = s.name;
        if (IsMenu(s.name)) { Remember(); return; }
        if (fromMenu && GameSettings.ShowIntro && FindObjectOfType<PlayerController>() != null)
            new GameObject("IntroCinematic").AddComponent<IntroCinematic>();
    }

    static void Remember()
    {
        TMP_Text best = null;
        foreach (TMP_Text t in FindObjectsOfType<TMP_Text>())
        {
            if (string.IsNullOrEmpty(t.text) || t.text.Length < 3 || t.GetComponentInParent<Button>() != null) continue;
            if (best == null || t.fontSize > best.fontSize) best = t;
        }
        if (best != null) gameTitle = best.text.Replace("\n", " ").Trim().ToUpper();
    }

    void Start()
    {
        pc = FindObjectOfType<PlayerController>();
        if (pc == null) { Destroy(gameObject); return; }
        Playing = true;
        player = pc.transform;
        anim = pc.GetComponentInChildren<Animator>();
        if (pc.Body != null) h = Mathf.Max(0.8f, pc.Body.height * player.lossyScale.y);
        pc.enabled = false;
        foreach (LavaRiser l in FindObjectsOfType<LavaRiser>()) if (l.enabled) { l.enabled = false; lavas.Add(l); }
        if (GameManagerUI.instance != null) GameManagerUI.instance.PauseTimer();

        cam = Camera.main;
        if (cam != null)
        {
            brain = cam.GetComponent<CinemachineBrain>();
            foreach (Behaviour b in cam.GetComponents<Behaviour>())
            {
                if (b == null || b == cam || !b.enabled) continue;
                string n = b.GetType().Name;
                if (n.Contains("Brain") || n.Contains("Follow") || n.Contains("Orbit") || n.Contains("CameraController") || n.Contains("ThirdPerson"))
                {
                    b.enabled = false;
                    camScripts.Add(b);
                }
            }
        }

        foreach (Canvas c in FindObjectsOfType<Canvas>())
            if (c.isRootCanvas && c.gameObject.activeSelf && c.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                c.gameObject.SetActive(false);
                hidden.Add(c.gameObject);
            }

        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f;
        BuildUI();
        StartCoroutine(Run());
    }

    void Update()
    {
        if (skipping) return;
        bool hold = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.Escape) || Input.GetKey(KeyCode.Return) || Input.GetMouseButton(0);
        skipHold = hold ? skipHold + Time.unscaledDeltaTime : Mathf.Max(0f, skipHold - Time.unscaledDeltaTime * 2f);
        if (skipFill != null) skipFill.localScale = new Vector3(Mathf.Clamp01(skipHold / 0.7f), 1f, 1f);
        if (skipHold >= 0.7f)
        {
            skipping = true;
            StopAllCoroutines();
            StartCoroutine(Finish(true));
        }
    }

    void BuildUI()
    {
        canvasGo = new GameObject("Intro_Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        Transform root = canvasGo.transform;

        barTop = Bar(root, 1f);
        barBottom = Bar(root, 0f);

        caption = new GameObject("Caption", typeof(RectTransform)).GetComponent<RectTransform>();
        caption.SetParent(root, false);
        GameUIKit.Place(caption, new Vector2(0f, 0f), new Vector2(90f, 175f), new Vector2(1100f, 190f), new Vector2(0f, 0f));
        captionGroup = caption.gameObject.AddComponent<CanvasGroup>();
        GameObject accent = GameUIKit.Sliced(caption, "Accent", GameUIKit.Frame(4, GameUIKit.Cyan, GameUIKit.Cyan, 0, 8, GameUIKit.Cyan));
        GameUIKit.Place((RectTransform)accent.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(10f, 170f), new Vector2(0f, 0f));
        counter = GameUIKit.Text(caption, "", 26, TextAlignmentOptions.BottomLeft, GameUIKit.Cyan, true);
        counter.characterSpacing = 8f;
        GameUIKit.Place(counter.rectTransform, new Vector2(0f, 0f), new Vector2(34f, 132f), new Vector2(600f, 36f), new Vector2(0f, 0f));
        heading = GameUIKit.Text(caption, "", 72, TextAlignmentOptions.BottomLeft, Color.white, true);
        GameUIKit.Glow(heading, new Color(0f, 0f, 0f, 0.9f));
        GameUIKit.Place(heading.rectTransform, new Vector2(0f, 0f), new Vector2(30f, 52f), new Vector2(1100f, 86f), new Vector2(0f, 0f));
        body = GameUIKit.Text(caption, "", 32, TextAlignmentOptions.BottomLeft, GameUIKit.Soft);
        GameUIKit.Glow(body, new Color(0f, 0f, 0f, 0.9f));
        GameUIKit.Place(body.rectTransform, new Vector2(0f, 0f), new Vector2(34f, 4f), new Vector2(1100f, 46f), new Vector2(0f, 0f));
        captionGroup.alpha = 0f;

        titleGroup = new GameObject("Title", typeof(RectTransform)).GetComponent<RectTransform>();
        titleGroup.SetParent(root, false);
        GameUIKit.Stretch(titleGroup);
        titleCanvas = titleGroup.gameObject.AddComponent<CanvasGroup>();
        titleText = GameUIKit.Text(titleGroup, gameTitle, 130, TextAlignmentOptions.Center, GameUIKit.Cyan, true);
        titleText.enableWordWrapping = true;
        GameUIKit.Glow(titleText, new Color(0f, 0.25f, 0.5f));
        GameUIKit.Place(titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1600f, 300f), new Vector2(0.5f, 0.5f));
        tagline = GameUIKit.Text(titleGroup, "CLIMB THE VOLCANO.  OUTRUN THE LAVA.", 38, TextAlignmentOptions.Center, Color.white, true);
        tagline.characterSpacing = 10f;
        GameUIKit.Glow(tagline, new Color(0f, 0f, 0f, 0.9f));
        GameUIKit.Place(tagline.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(1600f, 60f), new Vector2(0.5f, 0.5f));
        titleCanvas.alpha = 0f;

        controls = new GameObject("Controls", typeof(RectTransform)).GetComponent<RectTransform>();
        controls.SetParent(root, false);
        GameUIKit.Place(controls, new Vector2(1f, 0.5f), new Vector2(-90f, 30f), new Vector2(600f, 720f), new Vector2(1f, 0.5f));
        controlsGroup = controls.gameObject.AddComponent<CanvasGroup>();
        GameObject card = GameUIKit.Sliced(controls, "Card", GameUIKit.Frame(24, new Color(0.06f, 0.1f, 0.28f, 0.92f), GameUIKit.Cyan, 4, 12, GameUIKit.Cyan));
        GameUIKit.Stretch((RectTransform)card.transform);
        TextMeshProUGUI ct = GameUIKit.Text(controls, "CONTROLS", 46, TextAlignmentOptions.Center, GameUIKit.Cyan, true);
        GameUIKit.Place(ct.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(500f, 60f), new Vector2(0.5f, 0.5f));
        KeyLine(controls, 0, "W A S D", "MOVE");
        KeyLine(controls, 1, "SPACE", "JUMP");
        KeyLine(controls, 2, "SPACE AT EDGE", "GRAB LEDGE");
        KeyLine(controls, 3, "HOLD RMB", "SLOW MOTION");
        KeyLine(controls, 4, "MOUSE", "CAMERA");
        KeyLine(controls, 5, "WHEEL", "ZOOM");
        KeyLine(controls, 6, "F", "INTERACT");
        KeyLine(controls, 7, "V / C", "TOP / SKY VIEW");
        KeyLine(controls, 8, "HOLD E", "PLANT CHECKPOINT");
        KeyLine(controls, 9, "ESC", "PAUSE");
        controlsGroup.alpha = 0f;

        bigText = GameUIKit.Text(root, "", 160, TextAlignmentOptions.Center, Color.white, true);
        GameUIKit.Glow(bigText, new Color(0.9f, 0.35f, 0f));
        GameUIKit.Place(bigText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1600f, 260f), new Vector2(0.5f, 0.5f));
        bigGroup = bigText.gameObject.AddComponent<CanvasGroup>();
        bigGroup.alpha = 0f;

        RectTransform skip = new GameObject("Skip", typeof(RectTransform)).GetComponent<RectTransform>();
        skip.SetParent(root, false);
        GameUIKit.Place(skip, new Vector2(1f, 0f), new Vector2(-60f, 40f), new Vector2(380f, 50f), new Vector2(1f, 0f));
        TextMeshProUGUI st = GameUIKit.Text(skip, "HOLD  SPACE  TO SKIP", 24, TextAlignmentOptions.MidlineRight, new Color(1f, 1f, 1f, 0.75f), true);
        GameUIKit.Stretch(st.rectTransform);
        st.rectTransform.offsetMin = new Vector2(0f, 10f);
        GameObject track = GameUIKit.MakeImage(skip, "Track", new Color(1f, 1f, 1f, 0.2f));
        GameUIKit.Place((RectTransform)track.transform, new Vector2(1f, 0f), Vector2.zero, new Vector2(260f, 5f), new Vector2(1f, 0f));
        skipFill = (RectTransform)GameUIKit.MakeImage(track.transform, "Fill", GameUIKit.Cyan).transform;
        skipFill.anchorMin = Vector2.zero;
        skipFill.anchorMax = Vector2.one;
        skipFill.offsetMin = skipFill.offsetMax = Vector2.zero;
        skipFill.pivot = new Vector2(0f, 0.5f);
        skipFill.localScale = new Vector3(0f, 1f, 1f);

        fade = GameUIKit.MakeImage(root, "Fade", Color.black).GetComponent<Image>();
        GameUIKit.Stretch(fade.rectTransform);
        fade.raycastTarget = false;
        if (GameUIKit.Font != null) GameUIKit.ApplyFont(canvasGo);
    }

    RectTransform Bar(Transform root, float y)
    {
        RectTransform r = (RectTransform)GameUIKit.MakeImage(root, "Bar", Color.black).transform;
        r.anchorMin = new Vector2(0f, y);
        r.anchorMax = new Vector2(1f, y);
        r.pivot = new Vector2(0.5f, y);
        r.sizeDelta = new Vector2(0f, 120f);
        return r;
    }

    void KeyLine(RectTransform parent, int i, string key, string action)
    {
        float y = -122f - i * 57f;
        float w = Mathf.Max(80f, 30f + key.Length * 17f);
        GameObject cap = GameUIKit.Sliced(parent, "Key", GameUIKit.Frame(12, new Color(0.88f, 0.92f, 1f), new Color(0.45f, 0.55f, 0.8f), 3, 4, new Color(0f, 0f, 0f, 0.6f)));
        GameUIKit.Place((RectTransform)cap.transform, new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(w, 48f), new Vector2(0f, 0.5f));
        TextMeshProUGUI kt = GameUIKit.Text(cap.transform, key, 21, TextAlignmentOptions.Center, new Color(0.08f, 0.12f, 0.3f), true);
        GameUIKit.Stretch(kt.rectTransform);
        TextMeshProUGUI at = GameUIKit.Text(parent, action, 26, TextAlignmentOptions.MidlineLeft, Color.white, true);
        GameUIKit.Place(at.rectTransform, new Vector2(0f, 1f), new Vector2(40f + w + 20f, y), new Vector2(600f - (40f + w + 20f) - 20f, 48f), new Vector2(0f, 0.5f));
    }

    void Whoosh(float pitch)
    {
        sfx.pitch = pitch;
        sfx.PlayOneShot(KeyDoorBoot.Noise("intro_whoosh", 0.7f, 0.35f, 220f, 900f, 0.22f, 0.25f), 0.8f);
    }

    void Boom()
    {
        sfx.pitch = 1f;
        sfx.PlayOneShot(KeyDoorBoot.Tone("intro_boom", 2.2f, new[] { 55f, 82.5f, 110f }, 1.6f, 0.55f), 1f);
    }

    static float Ease(float k)
    {
        return k * k * (3f - 2f * k);
    }

    IEnumerator Fade(float to, float time)
    {
        float from = fade.color.a;
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            fade.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, Mathf.Clamp01(t / time)));
            yield return null;
        }
        fade.color = new Color(0f, 0f, 0f, to);
    }

    IEnumerator Letterbox(float to, float time)
    {
        float from = barTop.sizeDelta.y;
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float v = Mathf.Lerp(from, to, Ease(Mathf.Clamp01(t / time)));
            barTop.sizeDelta = barBottom.sizeDelta = new Vector2(0f, v);
            yield return null;
        }
        barTop.sizeDelta = barBottom.sizeDelta = new Vector2(0f, to);
    }

    void SetCam(Vector3 pos, Vector3 look)
    {
        if (cam == null) return;
        Vector3 d = look - pos;
        if (d.sqrMagnitude < 1e-4f) return;
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(d, Vector3.up));
    }

    IEnumerator Shot(float time, Func<float, Vector3> pos, Func<float, Vector3> look, string head, string text)
    {
        shotIndex++;
        Whoosh(UnityEngine.Random.Range(0.9f, 1.15f));
        SetCam(pos(0f), look(0f));
        StartCoroutine(Fade(0f, 0.3f));
        if (!string.IsNullOrEmpty(head)) StartCoroutine(Caption(head, text, time));
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float k = Ease(Mathf.Clamp01(t / time));
            SetCam(pos(k), look(k));
            if (t > time - 0.25f && fade.color.a < 0.01f) StartCoroutine(Fade(1f, 0.22f));
            yield return null;
        }
    }

    IEnumerator Caption(string head, string text, float time)
    {
        counter.text = shotIndex.ToString("00") + "  /  " + shotCount.ToString("00");
        heading.text = head;
        body.text = text;
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float a = Mathf.Clamp01((t - 0.2f) / 0.35f) * Mathf.Clamp01((time - t) / 0.35f);
            captionGroup.alpha = a;
            caption.anchoredPosition = new Vector2(90f - (1f - Mathf.Clamp01((t - 0.2f) / 0.45f)) * 120f, 175f);
            yield return null;
        }
        captionGroup.alpha = 0f;
    }

    static Bounds Measure(Transform t)
    {
        Bounds b = new Bounds(t.position, Vector3.one);
        bool first = true;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    Transform Nearest<T>(Func<T, bool> ok) where T : Component
    {
        Transform best = null;
        float d = float.MaxValue;
        foreach (T c in FindObjectsOfType<T>())
        {
            if (!ok(c)) continue;
            float v = (c.transform.position - player.position).sqrMagnitude;
            if (c.transform.position.y < player.position.y - 3f) v += 1e6f;
            if (v < d) { d = v; best = c.transform; }
        }
        return best;
    }

    Transform NearestTrap()
    {
        Transform best = null;
        float d = float.MaxValue;
        foreach (MonoBehaviour m in FindObjectsOfType<MonoBehaviour>())
        {
            if (Array.IndexOf(TrapTypes, m.GetType().Name) < 0) continue;
            float v = (m.transform.position - player.position).sqrMagnitude;
            if (m.transform.position.y < player.position.y - 3f) v += 1e6f;
            if (v < d) { d = v; best = m.transform; }
        }
        return best;
    }

    IEnumerator Orbit(Transform target, float radius, float height, float a0, float a1, float time, string head, string text)
    {
        Bounds b = Measure(target);
        Vector3 c = b.center;
        float r = Mathf.Max(radius, b.extents.magnitude * 2.2f);
        yield return Shot(time,
            k => { float a = Mathf.Lerp(a0, a1, k) * Mathf.Deg2Rad; return c + new Vector3(Mathf.Cos(a) * r, height + b.extents.y * 0.6f, Mathf.Sin(a) * r); },
            k => c, head, text);
    }

    IEnumerator Run()
    {
        Vector3 p0 = player.position;
        Vector3 chest = p0 + Vector3.up * h * 0.6f;
        Vector3 fwd = CosmeticAccessory.TrueForward(anim, anim != null ? anim.transform : player);
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        float faceAngle = Mathf.Atan2(fwd.z, fwd.x) * Mathf.Rad2Deg;

        Transform coin = Nearest<CoinPickup>(c => true);
        Transform shroom = Nearest<PowerUpPickup>(c => c.type == PowerUpType.SpringMushroom);
        Transform potion = Nearest<PowerUpPickup>(c => c.type == PowerUpType.SpeedPotion);
        Transform trap = NearestTrap();
        GameObject cart = GameObject.Find("Train Ride");
        GameObject key = GameObject.Find("key");
        GameObject door = GameObject.Find("door-rotate");
        LavaRiser lava = lavas.Count > 0 ? lavas[0] : FindObjectOfType<LavaRiser>();

        shotCount = 4 + (lava != null ? 1 : 0) + (coin != null ? 1 : 0) + (shroom != null ? 1 : 0) + (potion != null ? 1 : 0) + (trap != null ? 1 : 0) + (cart != null ? 1 : 0) + (key != null ? 1 : 0) + (door != null ? 1 : 0);
        shotIndex = 0;

        fade.color = Color.black;
        barTop.sizeDelta = barBottom.sizeDelta = new Vector2(0f, 0f);
        StartCoroutine(Letterbox(120f, 1f));
        Boom();

        Vector3 side = Quaternion.AngleAxis(-35f, Vector3.up) * fwd;
        StartCoroutine(TitleCard(6f));
        yield return Shot(6f,
            k => p0 + side * Mathf.Lerp(14f, 22f, k) + Vector3.up * Mathf.Lerp(2f, 38f, k),
            k => p0 + Vector3.up * Mathf.Lerp(3f, 70f, k),
            null, null);
        shotIndex = 0;

        yield return Shot(5.5f,
            k => { float a = (faceAngle + Mathf.Lerp(-65f, 55f, k)) * Mathf.Deg2Rad; return chest + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * h * Mathf.Lerp(2.6f, 1.9f, k) + Vector3.up * h * 0.15f; },
            k => chest,
            "YOUR CLIMBER", "Fast, fearless and one wrong step away from the lava.");

        if (lava != null)
        {
            Bounds lb = Measure(lava.transform);
            float ly = Mathf.Min(lb.max.y, p0.y - 1f);
            Vector3 back = -fwd;
            yield return Shot(5f,
                k => new Vector3(p0.x, ly + Mathf.Lerp(2.5f, 6f, k), p0.z) + back * Mathf.Lerp(30f, 14f, k),
                k => Vector3.Lerp(new Vector3(p0.x, ly, p0.z) + back * 5f, chest, k),
                "THE LAVA IS RISING", "It never stops. Keep moving up or get burned.");
        }

        yield return Shot(4.5f,
            k => { float a = (faceAngle + 180f + Mathf.Lerp(-35f, 35f, k)) * Mathf.Deg2Rad; return chest + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * h * 2.4f + Vector3.up * h * Mathf.Lerp(-0.2f, 0.6f, k); },
            k => chest + Vector3.up * h * Mathf.Lerp(0.4f, 2.5f, k),
            "GRAB THE EDGE", "Missed a jump? Press SPACE near a ledge to grab it and climb up.");

        yield return Shot(4.5f,
            k => chest - fwd * h * Mathf.Lerp(3f, 4.5f, k) + Vector3.up * h * Mathf.Lerp(0.3f, 1.2f, k),
            k => chest + fwd * h * 6f + Vector3.up * h * Mathf.Lerp(2f, 6f, k),
            "SLOW DOWN TIME", "Hold RIGHT MOUSE to slow time and aim the perfect landing.");

        if (coin != null) yield return Orbit(coin, 4.5f, 1.4f, faceAngle - 40f, faceAngle + 50f, 4.2f, "COLLECT COINS", "Spend them in the Shop on heroes and skins - or watch an ad for free gold.");
        if (shroom != null) yield return Orbit(shroom, 4f, 1.2f, faceAngle + 20f, faceAngle + 110f, 4.2f, "SPRING MUSHROOM", "Grab it and your next jump goes sky high.");
        if (potion != null) yield return Orbit(potion, 4f, 1.2f, faceAngle - 100f, faceAngle - 10f, 4.2f, "ENERGY DRINK", "Run 50% faster for 10 seconds.");
        if (trap != null) yield return Orbit(trap, 8f, 3f, faceAngle - 30f, faceAngle + 60f, 4.8f, "WATCH OUT FOR TRAPS", "Spikes, saws, crossbows, bombs... and grumpy monsters.");
        if (cart != null) yield return Orbit(cart.transform, 10f, 4f, faceAngle + 40f, faceAngle + 130f, 4.5f, "RIDE THE RAILS", "Jump in the minecart with F and hold on tight.");
        if (key != null) yield return Orbit(key.transform, 9f, 2.5f, faceAngle - 60f, faceAngle + 30f, 4.5f, "FIND THE KEY", "The exit is locked. Follow the golden light.");
        if (door != null)
        {
            Bounds db = Measure(door.transform);
            Vector3 dir = door.transform.forward;
            if (key != null) dir = key.transform.position - door.transform.position;
            dir.y = 0f;
            if (Vector3.Dot(dir, door.transform.forward) < 0f) dir = -door.transform.forward;
            else dir = door.transform.forward;
            dir.Normalize();
            float s = Mathf.Max(db.size.y, 6f);
            yield return Shot(5f,
                k => db.center + dir * s * Mathf.Lerp(4.5f, 2.2f, k) + Vector3.up * s * Mathf.Lerp(1.4f, 0.4f, k),
                k => db.center,
                "OPEN THE DOOR", "Step into the light to reach the next level.");
        }

        Vector3 endPos = cam != null ? cam.transform.position : p0;
        Quaternion endRot = cam != null ? cam.transform.rotation : Quaternion.identity;
        if (brain != null && brain.ActiveVirtualCamera != null)
        {
            CameraState st = brain.ActiveVirtualCamera.State;
            endPos = st.FinalPosition;
            endRot = st.FinalOrientation;
        }
        Vector3 startPos = chest - fwd * h * 6f + Vector3.up * h * 7f;
        shotIndex = shotCount;
        Whoosh(0.85f);
        SetCam(startPos, chest);
        StartCoroutine(Fade(0f, 0.3f));
        StartCoroutine(Caption("GET READY", "Reach the top. Don't look down.", 5.5f));
        float t = 0f;
        while (t < 5.5f)
        {
            t += Time.unscaledDeltaTime;
            float k = Ease(Mathf.Clamp01(t / 5.5f));
            controlsGroup.alpha = Mathf.Clamp01((t - 0.3f) / 0.4f) * Mathf.Clamp01((5.3f - t) / 0.4f);
            controls.anchoredPosition = new Vector2(-90f + (1f - Mathf.Clamp01((t - 0.3f) / 0.5f)) * 200f, 40f);
            if (cam != null)
            {
                Vector3 pos = Vector3.Lerp(startPos, endPos, k);
                Quaternion look = Quaternion.LookRotation(chest - pos, Vector3.up);
                cam.transform.SetPositionAndRotation(pos, Quaternion.Slerp(look, endRot, k * k));
            }
            yield return null;
        }
        controlsGroup.alpha = 0f;
        yield return Finish(false);
    }

    IEnumerator TitleCard(float time)
    {
        float t = 0f;
        Vector3 s0 = titleText.rectTransform.localScale;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            float a = Mathf.Clamp01((t - 0.6f) / 0.6f) * Mathf.Clamp01((time - 0.3f - t) / 0.6f);
            titleCanvas.alpha = a;
            titleText.rectTransform.localScale = s0 * Mathf.Lerp(1.15f, 1f, Ease(Mathf.Clamp01((t - 0.6f) / 1.2f)));
            tagline.characterSpacing = Mathf.Lerp(30f, 10f, Ease(Mathf.Clamp01((t - 1f) / 1.5f)));
            yield return null;
        }
        titleCanvas.alpha = 0f;
    }

    IEnumerator Finish(bool skipped)
    {
        skipping = true;
        if (skipped)
        {
            captionGroup.alpha = 0f;
            titleCanvas.alpha = 0f;
            controlsGroup.alpha = 0f;
            yield return Fade(1f, 0.25f);
        }
        foreach (Behaviour b in camScripts) if (b != null) b.enabled = true;
        foreach (GameObject g in hidden) if (g != null) g.SetActive(true);
        foreach (LavaRiser l in lavas) if (l != null) l.enabled = true;
        if (pc != null) pc.enabled = true;
        if (GameManagerUI.instance != null) GameManagerUI.instance.ResumeTimer();
        Playing = false;
        GameSettings.ApplyScene();

        StartCoroutine(Letterbox(0f, 0.6f));
        StartCoroutine(Fade(0f, 0.35f));
        bigText.text = "CLIMB!";
        Boom();
        float t = 0f;
        Vector3 s0 = bigText.rectTransform.localScale;
        while (t < 1.4f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 1.4f);
            bigGroup.alpha = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((1.4f - t) / 0.5f);
            bigText.rectTransform.localScale = s0 * (0.7f + 0.3f * Mathf.Min(1f, k * 4f) + k * 0.15f);
            yield return null;
        }
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (Playing)
        {
            Playing = false;
            foreach (Behaviour b in camScripts) if (b != null) b.enabled = true;
            foreach (GameObject g in hidden) if (g != null) g.SetActive(true);
            foreach (LavaRiser l in lavas) if (l != null) l.enabled = true;
            if (pc != null) pc.enabled = true;
        }
    }
}
