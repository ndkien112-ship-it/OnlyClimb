using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class SettingsUI : MonoBehaviour
{
    public static SettingsUI Instance { get; private set; }
    public static bool IsOpen { get { return Instance != null && Instance.overlay != null && Instance.overlay.activeSelf; } }
    public static int ClosedFrame = -1;

    static readonly string[] TabNames = { "AUDIO", "GRAPHICS", "GAMEPLAY", "CONTROLS" };

    GameObject overlay;
    CanvasGroup group;
    RectTransform panel;
    RectTransform content;
    RectTransform tabBar;
    RectTransform activeBar;
    ScrollRect scroll;
    TextMeshProUGUI toast;
    float toastTime;
    int tab;
    bool fontApplied;
    readonly List<TextMeshProUGUI> tabLabels = new List<TextMeshProUGUI>();
    readonly List<Action> refreshers = new List<Action>();

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        BuildUI();
        overlay.SetActive(false);
    }

    void Update()
    {
        if (overlay == null || !overlay.activeSelf) return;
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
        if (toastTime > 0f)
        {
            toastTime -= Time.unscaledDeltaTime;
            toast.alpha = Mathf.Clamp01(toastTime * 2f);
        }
    }

    public void Open()
    {
        if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        overlay.SetActive(true);
        if (!fontApplied && GameUIKit.Font != null) { GameUIKit.ApplyFont(overlay); fontApplied = true; }
        ShowTab(tab);
        StopCoroutine("PopIn");
        StartCoroutine("PopIn");
    }

    public void Close()
    {
        GameSettings.Save();
        overlay.SetActive(false);
        ClosedFrame = Time.frameCount;
    }

    IEnumerator PopIn()
    {
        float t = 0f;
        while (t < 0.3f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.3f);
            panel.localScale = Vector3.one * Mathf.Lerp(0.86f, 1f, k) * (1f + 0.04f * Mathf.Sin(k * Mathf.PI));
            group.alpha = k;
            yield return null;
        }
        panel.localScale = Vector3.one;
        group.alpha = 1f;
    }

    void BuildUI()
    {
        GameObject cgo = new GameObject("Settings_Canvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);
        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;
        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();

        overlay = GameUIKit.MakeImage(cgo.transform, "Settings_Dim", new Color(0.01f, 0.02f, 0.08f, 0.78f));
        GameUIKit.Stretch((RectTransform)overlay.transform);
        group = overlay.AddComponent<CanvasGroup>();

        panel = (RectTransform)GameUIKit.Panel(overlay.transform, "Settings_Panel", new Vector2(1240f, 940f)).transform;

        TextMeshProUGUI title = GameUIKit.Text(panel, "SETTINGS", 84, TextAlignmentOptions.MidlineLeft, GameUIKit.Cyan, true);
        GameUIKit.Glow(title, new Color(0f, 0.35f, 0.6f));
        GameUIKit.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(60f, -78f), new Vector2(600f, 110f), new Vector2(0f, 0.5f));
        TextMeshProUGUI sub = GameUIKit.Text(panel, "Tune the game the way you like it", 26, TextAlignmentOptions.MidlineLeft, new Color(0.6f, 0.75f, 1f));
        GameUIKit.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(64f, -132f), new Vector2(700f, 36f), new Vector2(0f, 0.5f));

        tabBar = new GameObject("Tabs", typeof(RectTransform)).GetComponent<RectTransform>();
        tabBar.SetParent(panel, false);
        tabBar.anchorMin = new Vector2(0f, 1f);
        tabBar.anchorMax = new Vector2(1f, 1f);
        tabBar.pivot = new Vector2(0.5f, 1f);
        tabBar.offsetMin = new Vector2(50f, -250f);
        tabBar.offsetMax = new Vector2(-50f, -172f);
        GameObject line = GameUIKit.MakeImage(tabBar, "Line", new Color(0.25f, 0.45f, 0.95f, 0.55f));
        RectTransform lr = (RectTransform)line.transform;
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = new Vector2(1f, 0f);
        lr.pivot = new Vector2(0.5f, 0f);
        lr.sizeDelta = new Vector2(0f, 3f);
        for (int i = 0; i < TabNames.Length; i++)
        {
            int idx = i;
            GameObject tb = GameUIKit.MakeImage(tabBar, "Tab_" + TabNames[i], new Color(1f, 1f, 1f, 0f));
            RectTransform trt = (RectTransform)tb.transform;
            trt.anchorMin = new Vector2(i / (float)TabNames.Length, 0f);
            trt.anchorMax = new Vector2((i + 1) / (float)TabNames.Length, 1f);
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            Button b = tb.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => ShowTab(idx));
            tb.AddComponent<ShopHover>();
            TextMeshProUGUI tl = GameUIKit.Text(tb.transform, TabNames[i], 34, TextAlignmentOptions.Center, Color.white, true);
            GameUIKit.Stretch(tl.rectTransform);
            tabLabels.Add(tl);
        }
        activeBar = (RectTransform)GameUIKit.MakeImage(tabBar, "Active", GameUIKit.Cyan).transform;
        activeBar.anchorMin = activeBar.anchorMax = Vector2.zero;
        activeBar.pivot = new Vector2(0.5f, 0f);
        activeBar.sizeDelta = new Vector2(200f, 7f);

        GameObject list = new GameObject("List", typeof(RectTransform), typeof(Image));
        list.transform.SetParent(panel, false);
        RectTransform lrt = (RectTransform)list.transform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(46f, 175f);
        lrt.offsetMax = new Vector2(-46f, -268f);
        list.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
        list.AddComponent<RectMask2D>();
        scroll = list.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.elasticity = 0.08f;
        scroll.scrollSensitivity = 45f;
        scroll.viewport = lrt;
        GameObject c = new GameObject("Content", typeof(RectTransform));
        c.transform.SetParent(list.transform, false);
        content = (RectTransform)c.transform;
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        VerticalLayoutGroup v = c.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(8, 8, 6, 10);
        v.spacing = 14f;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        c.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;

        toast = GameUIKit.Text(panel, "", 28, TextAlignmentOptions.Center, new Color(0.55f, 1f, 0.5f), true);
        GameUIKit.Place(toast.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(900f, 40f), new Vector2(0.5f, 0.5f));

        Button reset = GameUIKit.Pill(panel, "RESET DEFAULTS", new Color(0.2f, 0.22f, 0.35f), new Color(0.45f, 0.5f, 0.75f), 28, () =>
        {
            GameSettings.ResetDefaults();
            Toast("SETTINGS RESET TO DEFAULT");
            ShowTab(tab);
        });
        GameUIKit.Place((RectTransform)reset.transform, new Vector2(0f, 0f), new Vector2(70f, 78f), new Vector2(330f, 76f), new Vector2(0f, 0.5f));

        Button close = GameUIKit.Pill(panel, "SAVE & CLOSE  >", GameUIKit.Green, GameUIKit.GreenEdge, 40, Close);
        GameUIKit.Place((RectTransform)close.transform, new Vector2(1f, 0f), new Vector2(-70f, 78f), new Vector2(420f, 96f), new Vector2(1f, 0.5f));
    }

    void Toast(string msg)
    {
        toast.text = msg;
        toast.alpha = 1f;
        toastTime = 1.8f;
    }

    void ShowTab(int i)
    {
        tab = i;
        for (int k = 0; k < tabLabels.Count; k++) tabLabels[k].color = k == i ? GameUIKit.Cyan : GameUIKit.Muted;
        float w = tabBar.rect.width > 0f ? tabBar.rect.width : 1140f;
        activeBar.anchoredPosition = new Vector2(w * (i + 0.5f) / TabNames.Length, 0f);
        activeBar.sizeDelta = new Vector2(w / TabNames.Length - 50f, 7f);

        for (int k = content.childCount - 1; k >= 0; k--) Destroy(content.GetChild(k).gameObject);
        refreshers.Clear();

        switch (i)
        {
            case 0: AudioTab(); break;
            case 1: GraphicsTab(); break;
            case 2: GameplayTab(); break;
            default: ControlsTab(); break;
        }
        if (GameUIKit.Font != null) GameUIKit.ApplyFont(content.gameObject);
        RefreshAll();
        scroll.verticalNormalizedPosition = 1f;
    }

    void RefreshAll()
    {
        foreach (Action a in refreshers) a();
    }

    void AudioTab()
    {
        SliderRow("MASTER VOLUME", "Overall loudness of the game", () => GameSettings.Master, v => { GameSettings.Master = v; GameSettings.ApplyAudio(); }, 0f, 1f, v => Mathf.RoundToInt(v * 100f) + "%");
        SliderRow("MUSIC", "Background music", () => GameSettings.Music, v => { GameSettings.Music = v; GameSettings.ApplyAudio(); }, 0f, 1f, v => Mathf.RoundToInt(v * 100f) + "%");
        SliderRow("SOUND EFFECTS", "Traps, jumps, coins and UI", () => GameSettings.Sfx, v => { GameSettings.Sfx = v; GameSettings.ApplyAudio(); }, 0f, 1f, v => Mathf.RoundToInt(v * 100f) + "%");
        ToggleRow("MUTE IN BACKGROUND", "Silence the game when you alt-tab", () => GameSettings.MuteUnfocused, v => GameSettings.MuteUnfocused = v);
    }

    void GraphicsTab()
    {
        ChoiceRow("DISPLAY MODE", "Fullscreen or windowed", () => GameSettings.Fullscreen ? "FULLSCREEN" : "WINDOWED", d =>
        {
            GameSettings.Fullscreen = !GameSettings.Fullscreen;
            GameSettings.ApplyGraphics(true);
        });
        ChoiceRow("RESOLUTION", "Screen size in pixels", () =>
        {
            Vector2Int r = GameSettings.Resolutions[GameSettings.CurrentResolution()];
            return r.x + " x " + r.y;
        }, d =>
        {
            int n = GameSettings.Resolutions.Count;
            GameSettings.Resolution = (GameSettings.CurrentResolution() + d + n) % n;
            GameSettings.ApplyGraphics(true);
        });
        ChoiceRow("QUALITY", "Overall graphics preset", () =>
        {
            string[] names = QualitySettings.names;
            return names.Length > 0 ? names[QualitySettings.GetQualityLevel()].ToUpperInvariant() : "-";
        }, d =>
        {
            int n = QualitySettings.names.Length;
            if (n == 0) return;
            GameSettings.Quality = (QualitySettings.GetQualityLevel() + d + n) % n;
            GameSettings.ApplyGraphics(false);
        });
        ChoiceRow("SHADOWS", "Shadow detail", () => GameSettings.ShadowNames[Mathf.Clamp(GameSettings.Shadows, 0, 2)], d =>
        {
            GameSettings.Shadows = (GameSettings.Shadows + d + 3) % 3;
            GameSettings.ApplyGraphics(false);
        });
        ToggleRow("POST EFFECTS", "Bloom, color grading and vignette", () => GameSettings.PostFX, v => { GameSettings.PostFX = v; GameSettings.ApplyScene(); });
        ToggleRow("V-SYNC", "Prevents screen tearing", () => GameSettings.VSync, v => { GameSettings.VSync = v; GameSettings.ApplyGraphics(false); });
        ChoiceRow("FPS LIMIT", "Used when V-Sync is off", () =>
        {
            int f = GameSettings.FpsOptions[Mathf.Clamp(GameSettings.FpsIndex, 0, GameSettings.FpsOptions.Length - 1)];
            return f > 0 ? f.ToString() : "UNLIMITED";
        }, d =>
        {
            int n = GameSettings.FpsOptions.Length;
            GameSettings.FpsIndex = (GameSettings.FpsIndex + d + n) % n;
            GameSettings.ApplyGraphics(false);
        });
    }

    void GameplayTab()
    {
        SliderRow("CAMERA SENSITIVITY", "How fast the camera turns with the mouse", () => GameSettings.Sensitivity, v => { GameSettings.Sensitivity = v; GameSettings.ApplyScene(); }, 0.2f, 2.5f, v => v.ToString("0.0") + "x");
        ToggleRow("CAMERA SHAKE", "Shake and zoom when a bomb explodes nearby", () => GameSettings.CameraShake, v => GameSettings.CameraShake = v);
        ToggleRow("INVERT CAMERA Y", "Flip up and down camera movement", () => GameSettings.InvertY, v => { GameSettings.InvertY = v; GameSettings.ApplyScene(); });
        ToggleRow("SHOW FPS", "Frame counter in the corner", () => GameSettings.ShowFps, v => GameSettings.ShowFps = v);
        ToggleRow("PLAY INTRO", "Show the intro video after pressing Start", () => GameSettings.ShowIntro, v => GameSettings.ShowIntro = v);
    }

    void ControlsTab()
    {
        KeyRow("MOVE", "Walk and run", "W", "A", "S", "D");
        KeyRow("JUMP", "Hold buffer, coyote time included", "SPACE");
        KeyRow("LEDGE GRAB", "Press jump near an edge to grab it and climb up", "SPACE");
        KeyRow("SLOW MOTION", "Slow time to aim your jump - bar refills on the ground", "HOLD", "RIGHT MOUSE");
        KeyRow("INTERACT", "Ride cart, open door", "F");
        KeyRow("CAMERA", "Look around", "MOUSE");
        KeyRow("ZOOM", "Move the camera closer or farther", "MOUSE WHEEL");
        KeyRow("TOP VIEW", "Toggle overhead camera", "V");
        KeyRow("SKY VIEW", "Look up at the sky", "C");
        KeyRow("PLANT CHECKPOINT", "Hold to plant a checkpoint bought in the Shop", "HOLD", "E");
        KeyRow("PAUSE / BACK", "Pause the game, close menus", "ESC");
        KeyRow("FREE REWARDS", "Watch a short ad in the Shop for free gold or gems", "SHOP");
        KeyRow("HERO PREVIEW", "Press PREVIEW on a hero to watch them in action", "SHOP");
        KeyRow("HERO IDLE", "Stand still for 2 seconds - every hero has their own move", "WAIT");
        KeyRow("DAILY REWARD", "Log in every day for gold, gems and a day 7 chest", "MENU");
        KeyRow("QUESTS", "3 new quests every day plus 14 achievements to unlock", "MENU");
    }

    RectTransform Row(string label, string desc)
    {
        GameObject row = GameUIKit.Sliced(content, "Row_" + label, GameUIKit.Frame(20, GameUIKit.RowFill, GameUIKit.Edge, 3, 0, Color.clear));
        row.AddComponent<LayoutElement>().preferredHeight = 112f;
        GameObject shine = GameUIKit.MakeImage(row.transform, "Shine", new Color(1f, 1f, 1f, 0.05f));
        RectTransform sr = (RectTransform)shine.transform;
        sr.anchorMin = new Vector2(0f, 0.5f);
        sr.anchorMax = Vector2.one;
        sr.offsetMin = new Vector2(10f, 0f);
        sr.offsetMax = new Vector2(-10f, -6f);
        shine.GetComponent<Image>().raycastTarget = false;

        GameObject accent = GameUIKit.Sliced(row.transform, "Accent", GameUIKit.Frame(4, GameUIKit.Cyan, GameUIKit.Cyan, 0, 6, GameUIKit.Cyan));
        GameUIKit.Place((RectTransform)accent.transform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(10f, 64f), new Vector2(0f, 0.5f));

        TextMeshProUGUI name = GameUIKit.Text(row.transform, label, 36, TextAlignmentOptions.BottomLeft, Color.white, true);
        GameUIKit.Glow(name, GameUIKit.Ink);
        GameUIKit.Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(42f, -2f), new Vector2(560f, 50f), new Vector2(0f, 0f));
        TextMeshProUGUI d = GameUIKit.Text(row.transform, desc, 24, TextAlignmentOptions.TopLeft, GameUIKit.Soft);
        d.overflowMode = TextOverflowModes.Ellipsis;
        GameUIKit.Place(d.rectTransform, new Vector2(0f, 0.5f), new Vector2(42f, -6f), new Vector2(560f, 36f), new Vector2(0f, 1f));
        return (RectTransform)row.transform;
    }

    void SliderRow(string label, string desc, Func<float> get, Action<float> set, float min, float max, Func<float, string> fmt)
    {
        RectTransform row = Row(label, desc);
        GameObject root = new GameObject("Slider", typeof(RectTransform));
        root.transform.SetParent(row, false);
        GameUIKit.Place((RectTransform)root.transform, new Vector2(1f, 0.5f), new Vector2(-150f, 0f), new Vector2(380f, 56f), new Vector2(1f, 0.5f));

        GameObject track = GameUIKit.Sliced(root.transform, "Track", GameUIKit.Frame(14, GameUIKit.Ink, GameUIKit.Edge, 3, 0, Color.clear));
        RectTransform tr = (RectTransform)track.transform;
        tr.anchorMin = new Vector2(0f, 0.5f);
        tr.anchorMax = new Vector2(1f, 0.5f);
        tr.sizeDelta = new Vector2(0f, 26f);

        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(root.transform, false);
        RectTransform fa = (RectTransform)fillArea.transform;
        fa.anchorMin = new Vector2(0f, 0.5f);
        fa.anchorMax = new Vector2(1f, 0.5f);
        fa.sizeDelta = new Vector2(-8f, 18f);
        GameObject fill = GameUIKit.Sliced(fillArea.transform, "Fill", GameUIKit.Frame(9, GameUIKit.Cyan, new Color(0.7f, 1f, 1f), 2, 6, GameUIKit.Cyan));
        RectTransform fr = (RectTransform)fill.transform;
        fr.sizeDelta = Vector2.zero;

        GameObject handleArea = new GameObject("Handle Area", typeof(RectTransform));
        handleArea.transform.SetParent(root.transform, false);
        RectTransform ha = (RectTransform)handleArea.transform;
        ha.anchorMin = Vector2.zero;
        ha.anchorMax = Vector2.one;
        ha.offsetMin = new Vector2(20f, 4f);
        ha.offsetMax = new Vector2(-20f, -4f);
        GameObject handle = GameUIKit.Sliced(handleArea.transform, "Handle", GameUIKit.Frame(20, Color.white, GameUIKit.Cyan, 4, 8, GameUIKit.Cyan));
        RectTransform hr = (RectTransform)handle.transform;
        hr.sizeDelta = new Vector2(48f, 0f);
        hr.anchorMin = new Vector2(0f, 0f);
        hr.anchorMax = new Vector2(0f, 1f);

        Slider s = root.AddComponent<Slider>();
        s.fillRect = fr;
        s.handleRect = hr;
        s.targetGraphic = handle.GetComponent<Image>();
        s.transition = Selectable.Transition.None;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = min;
        s.maxValue = max;

        TextMeshProUGUI val = GameUIKit.Text(row, "", 34, TextAlignmentOptions.MidlineRight, GameUIKit.Cyan, true);
        GameUIKit.Place(val.rectTransform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(110f, 50f), new Vector2(1f, 0.5f));

        s.onValueChanged.AddListener(v => { set(v); val.text = fmt(v); });
        refreshers.Add(() => { s.SetValueWithoutNotify(get()); val.text = fmt(get()); });
    }

    void ChoiceRow(string label, string desc, Func<string> get, Action<int> change)
    {
        RectTransform row = Row(label, desc);
        TextMeshProUGUI val = GameUIKit.Text(row, "", 30, TextAlignmentOptions.Center, GameUIKit.Cyan, true);
        val.overflowMode = TextOverflowModes.Ellipsis;
        GameUIKit.Place(val.rectTransform, new Vector2(1f, 0.5f), new Vector2(-110f, 0f), new Vector2(270f, 56f), new Vector2(1f, 0.5f));
        Button left = GameUIKit.Pill(row, "<", new Color(0.05f, 0.25f, 0.5f), GameUIKit.Cyan, 36, () => { change(-1); RefreshAll(); });
        GameUIKit.Place((RectTransform)left.transform, new Vector2(1f, 0.5f), new Vector2(-390f, 0f), new Vector2(76f, 70f), new Vector2(1f, 0.5f));
        Button right = GameUIKit.Pill(row, ">", new Color(0.05f, 0.25f, 0.5f), GameUIKit.Cyan, 36, () => { change(1); RefreshAll(); });
        GameUIKit.Place((RectTransform)right.transform, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(76f, 70f), new Vector2(1f, 0.5f));
        refreshers.Add(() => val.text = get());
    }

    void ToggleRow(string label, string desc, Func<bool> get, Action<bool> set)
    {
        RectTransform row = Row(label, desc);
        GameObject sw = new GameObject("Switch", typeof(RectTransform), typeof(Image));
        sw.transform.SetParent(row, false);
        GameUIKit.Place((RectTransform)sw.transform, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(170f, 66f), new Vector2(1f, 0.5f));
        Image track = sw.GetComponent<Image>();
        track.type = Image.Type.Sliced;
        Button b = sw.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        sw.AddComponent<ShopHover>();

        GameObject knob = GameUIKit.Sliced(sw.transform, "Knob", GameUIKit.Frame(22, Color.white, new Color(0.85f, 0.9f, 1f), 2, 6, new Color(0f, 0f, 0f, 0.5f)));
        RectTransform kr = (RectTransform)knob.transform;
        kr.anchorMin = kr.anchorMax = new Vector2(0f, 0.5f);
        kr.pivot = new Vector2(0.5f, 0.5f);
        kr.sizeDelta = new Vector2(54f, 54f);
        knob.GetComponent<Image>().raycastTarget = false;
        TextMeshProUGUI txt = GameUIKit.Text(sw.transform, "", 24, TextAlignmentOptions.Center, Color.white, true);
        RectTransform txr = txt.rectTransform;
        txr.anchorMin = txr.anchorMax = new Vector2(0.5f, 0.5f);
        txr.sizeDelta = new Vector2(90f, 50f);

        Sprite on = GameUIKit.Frame(30, new Color(0.18f, 0.62f, 0.24f), GameUIKit.GreenEdge, 3, 8, GameUIKit.GreenEdge);
        Sprite off = GameUIKit.Frame(30, GameUIKit.Ink, new Color(0.35f, 0.42f, 0.65f), 3, 0, Color.clear);
        Action paint = () =>
        {
            bool v = get();
            track.sprite = v ? on : off;
            kr.anchoredPosition = new Vector2(v ? 170f - 36f : 36f, 0f);
            txt.text = v ? "ON" : "OFF";
            txr.anchoredPosition = new Vector2(v ? -24f : 24f, 0f);
            txt.color = v ? Color.white : GameUIKit.Muted;
        };
        b.onClick.AddListener(() => { set(!get()); paint(); });
        refreshers.Add(paint);
    }

    void KeyRow(string label, string desc, params string[] keys)
    {
        RectTransform row = Row(label, desc);
        float x = -28f;
        for (int i = keys.Length - 1; i >= 0; i--)
        {
            float w = Mathf.Max(70f, 28f + keys[i].Length * 20f);
            GameObject cap = GameUIKit.Sliced(row, "Key_" + keys[i], GameUIKit.Frame(12, new Color(0.88f, 0.92f, 1f), new Color(0.45f, 0.55f, 0.8f), 3, 4, new Color(0f, 0f, 0f, 0.6f)));
            GameUIKit.Place((RectTransform)cap.transform, new Vector2(1f, 0.5f), new Vector2(x, 2f), new Vector2(w, 70f), new Vector2(1f, 0.5f));
            GameObject face = GameUIKit.Sliced(cap.transform, "Face", GameUIKit.Frame(10, Color.white, new Color(1f, 1f, 1f, 0f), 0, 0, Color.clear));
            RectTransform fr = (RectTransform)face.transform;
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = Vector2.one;
            fr.offsetMin = new Vector2(8f, 12f);
            fr.offsetMax = new Vector2(-8f, -6f);
            TextMeshProUGUI t = GameUIKit.Text(cap.transform, keys[i], 26, TextAlignmentOptions.Center, new Color(0.08f, 0.12f, 0.3f), true);
            GameUIKit.Stretch(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(0f, 6f);
            x -= w + 12f;
        }
    }
}
