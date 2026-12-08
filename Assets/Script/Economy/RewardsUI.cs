using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public partial class RewardsUI : MonoBehaviour
{
    public static RewardsUI Instance { get; private set; }
    public static bool AnyOpen { get { return Instance != null && (Instance.DailyOpen || Instance.QuestsOpen); } }

    const string MenuScene = "Main menu";
    static readonly Color Gold = new Color(1f, 0.8f, 0.3f);
    static readonly Color GemBlue = new Color(0.5f, 0.9f, 1f);
    static readonly Color Red = new Color(0.92f, 0.18f, 0.2f);
    static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

    Canvas tileCanvas, panelCanvas, toastCanvas;
    GameObject tiles;
    Badge dailyBadge, questBadge;
    bool autoShown;
    float flushTimer, badgeTimer;

    class Badge
    {
        public RectTransform rect;
        public TextMeshProUGUI text;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        tileCanvas = MakeCanvas("Rewards_Tiles", 99);
        panelCanvas = MakeCanvas("Rewards_Panels", 106);
        toastCanvas = MakeCanvas("Rewards_Toast", 120);
        BuildTiles();
        BuildDaily();
        BuildQuests();
        BuildToast();
        dailyOverlay.SetActive(false);
        questOverlay.SetActive(false);
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        RewardBook.OnCompleted += OnQuestDone;
        RewardBook.OnChanged += RefreshBadges;
        DailyLogin.OnChanged += RefreshBadges;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        RewardBook.OnCompleted -= OnQuestDone;
        RewardBook.OnChanged -= RefreshBadges;
        DailyLogin.OnChanged -= RefreshBadges;
        RewardBook.Flush();
    }

    void Start()
    {
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    void OnApplicationQuit()
    {
        RewardBook.Flush();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        bool menu = scene.name == MenuScene;
        tiles.SetActive(menu);
        if (!menu)
        {
            CloseDaily();
            CloseQuests();
        }
        else trackTop = float.NaN;
        player = null;
        RewardBook.Flush();
        StartCoroutine(AfterLoad(menu));
    }

    IEnumerator AfterLoad(bool menu)
    {
        yield return null;
        if (GameUIKit.Font != null)
        {
            GameUIKit.ApplyFont(tileCanvas.gameObject);
            GameUIKit.ApplyFont(toastCanvas.gameObject);
        }
        RefreshBadges();
        if (!menu || autoShown) yield break;
        yield return new WaitForSecondsRealtime(1.2f);
        if (SceneManager.GetActiveScene().name != MenuScene || !DailyLogin.CanClaim || SettingsUI.IsOpen) yield break;
        autoShown = true;
        OpenDaily();
    }

    void Update()
    {
        Track();
        TickDaily();
        TickQuests();
        TickToast();
        flushTimer += Time.unscaledDeltaTime;
        if (flushTimer > 5f)
        {
            flushTimer = 0f;
            RewardBook.Flush();
        }
        badgeTimer += Time.unscaledDeltaTime;
        if (badgeTimer > 1f)
        {
            badgeTimer = 0f;
            RefreshBadges();
        }
        PulseBadge(dailyBadge, 0f);
        PulseBadge(questBadge, 1.3f);
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (DailyOpen) CloseDaily();
            else if (QuestsOpen) CloseQuests();
        }
    }

    PlayerController player;
    float trackTop = float.NaN, playAcc, findTimer;

    void Track()
    {
        if (SceneManager.GetActiveScene().name == MenuScene) return;
        if (IntroCinematic.Playing || PauseMenu.Paused || Time.timeScale <= 0f) return;
        if (player == null)
        {
            findTimer -= Time.unscaledDeltaTime;
            if (findTimer > 0f) return;
            findTimer = 0.5f;
            player = FindObjectOfType<PlayerController>();
            if (player == null) return;
        }
        float y = player.transform.position.y;
        if (float.IsNaN(trackTop)) trackTop = y;
        if (y - trackTop > 25f) trackTop = y;
        if (y > trackTop + 1f)
        {
            int m = Mathf.FloorToInt(y - trackTop);
            trackTop += m;
            RewardBook.Report("height", m);
        }
        playAcc += Time.deltaTime;
        if (playAcc >= 1f)
        {
            int s = Mathf.FloorToInt(playAcc);
            playAcc -= s;
            RewardBook.Report("playtime", s);
        }
    }

    Canvas MakeCanvas(string name, int order)
    {
        GameObject cgo = new GameObject(name, typeof(RectTransform));
        cgo.transform.SetParent(transform, false);
        Canvas c = cgo.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        CanvasScaler s = cgo.AddComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920, 1080);
        s.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();
        return c;
    }

    public static Sprite Icon(string name)
    {
        if (name == "coin") return ShopIcons.Coin;
        if (name == "gem") return ShopIcons.Gem;
        Sprite s;
        if (icons.TryGetValue(name, out s) && s != null) return s;
        Texture2D t = Resources.Load<Texture2D>("RewardIcons/" + (name == "chest" || name.StartsWith("menu_") ? name : "q_" + name));
        s = t != null ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f) : null;
        icons[name] = s;
        return s;
    }

    static Image IconImage(Transform parent, string name, float size)
    {
        GameObject go = new GameObject("Icon_" + name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = Icon(name);
        img.preserveAspect = true;
        img.raycastTarget = false;
        ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
        return img;
    }

    void BuildTiles()
    {
        tiles = new GameObject("Tiles", typeof(RectTransform));
        tiles.transform.SetParent(tileCanvas.transform, false);
        GameUIKit.Stretch((RectTransform)tiles.transform);
        dailyBadge = Tile("DAILY", "menu_gift", 290f, OpenDaily);
        questBadge = Tile("QUESTS", "menu_trophy", 465f, OpenQuests);
    }

    Badge Tile(string label, string icon, float x, UnityAction click)
    {
        const float size = 150f;
        Shader shader = Resources.Load<Shader>("LavaButtonUI");
        bool fancy = shader != null && shader.isSupported;

        GameObject go = new GameObject("Tile_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(tiles.transform, false);
        GameUIKit.Place((RectTransform)go.transform, new Vector2(0f, 1f), new Vector2(x, -40f - size * 0.5f), new Vector2(size, size), new Vector2(0.5f, 0.5f));
        Image bg = go.GetComponent<Image>();
        Material bgMat = null, iconMat = null;
        if (fancy)
        {
            bgMat = new Material(shader);
            bgMat.SetFloat("_Mode", 0f);
            MenuButtonStyler.Tint(bgMat, label.ToLowerInvariant());
            bg.material = bgMat;
            bg.color = Color.white;
        }
        else
        {
            bg.sprite = GameUIKit.Frame(30, new Color(0.86f, 0.2f, 0.05f), new Color(1f, 0.9f, 0.4f), 5, 10, Gold);
            bg.type = Image.Type.Sliced;
        }
        Button b = go.GetComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.targetGraphic = bg;
        b.onClick.AddListener(() => AudioManager.Get().Play("menu_click", 0.8f));
        b.onClick.AddListener(click);
        Shadow sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
        sh.effectDistance = new Vector2(0f, -8f);

        Image ic = IconImage(go.transform, icon, size * 0.56f);
        ic.rectTransform.anchoredPosition = new Vector2(0f, 12f);
        if (fancy)
        {
            iconMat = new Material(shader);
            iconMat.SetFloat("_Mode", 1f);
            ic.material = iconMat;
        }
        Outline o = ic.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.25f, 0.05f, 0f, 0.9f);
        o.effectDistance = new Vector2(3f, -3f);

        TextMeshProUGUI t = GameUIKit.Text(go.transform, label, 26, TextAlignmentOptions.Bottom, new Color(1f, 0.95f, 0.8f), true);
        GameUIKit.Place(t.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(size, 34f), new Vector2(0.5f, 0f));

        ShopButtonFX fx = go.AddComponent<ShopButtonFX>();
        fx.Init(bgMat, iconMat);

        return MakeBadge(go.transform, new Vector2(-10f, -10f));
    }

    static Badge MakeBadge(Transform parent, Vector2 pos)
    {
        GameObject go = GameUIKit.Sliced(parent, "Badge", GameUIKit.Frame(22, Red, Color.white, 4, 8, Red));
        GameUIKit.Place((RectTransform)go.transform, new Vector2(1f, 1f), pos, new Vector2(52f, 52f), new Vector2(0.5f, 0.5f));
        go.GetComponent<Image>().raycastTarget = false;
        Badge bd = new Badge();
        bd.rect = (RectTransform)go.transform;
        bd.text = GameUIKit.Text(go.transform, "1", 28, TextAlignmentOptions.Center, Color.white, true);
        GameUIKit.Stretch(bd.text.rectTransform);
        go.SetActive(false);
        return bd;
    }

    static void SetBadge(Badge b, int n)
    {
        if (b == null) return;
        b.rect.gameObject.SetActive(n > 0);
        b.text.text = n > 9 ? "9+" : n.ToString();
    }

    static void PulseBadge(Badge b, float phase)
    {
        if (b == null || !b.rect.gameObject.activeSelf) return;
        float k = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f + phase));
        b.rect.localScale = Vector3.one * (1f + 0.12f * k * k);
    }

    void RefreshBadges()
    {
        SetBadge(dailyBadge, DailyLogin.CanClaim ? 1 : 0);
        SetBadge(questBadge, RewardBook.ClaimableDaily() + RewardBook.ClaimableAchievements());
        RefreshTabBadges();
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    GameObject Overlay(string name, Vector2 size, out RectTransform panel, out CanvasGroup group)
    {
        GameObject overlay = GameUIKit.MakeImage(panelCanvas.transform, name + "_Dim", new Color(0.01f, 0.02f, 0.08f, 0.78f));
        GameUIKit.Stretch((RectTransform)overlay.transform);
        group = overlay.AddComponent<CanvasGroup>();
        panel = (RectTransform)GameUIKit.Panel(overlay.transform, name + "_Panel", size).transform;
        return overlay;
    }

    static TextMeshProUGUI Header(RectTransform panel, string title, string sub)
    {
        TextMeshProUGUI t = GameUIKit.Text(panel, title, 84, TextAlignmentOptions.MidlineLeft, GameUIKit.Cyan, true);
        GameUIKit.Glow(t, new Color(0f, 0.35f, 0.6f));
        GameUIKit.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(60f, -78f), new Vector2(800f, 110f), new Vector2(0f, 0.5f));
        TextMeshProUGUI s = GameUIKit.Text(panel, sub, 26, TextAlignmentOptions.MidlineLeft, new Color(0.6f, 0.75f, 1f));
        GameUIKit.Place(s.rectTransform, new Vector2(0f, 1f), new Vector2(64f, -132f), new Vector2(820f, 36f), new Vector2(0f, 0.5f));
        return t;
    }

    static RectTransform RewardChip(Transform parent, int gold, int gems, float size)
    {
        GameObject go = new GameObject("Reward", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        HorizontalLayoutGroup h = go.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 6f;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        if (gold > 0) ChipPart(go.transform, "coin", gold, size, Gold);
        if (gold > 0 && gems > 0)
        {
            GameObject gap = new GameObject("Gap", typeof(RectTransform));
            gap.transform.SetParent(go.transform, false);
            ((RectTransform)gap.transform).sizeDelta = new Vector2(size * 0.2f, 1f);
        }
        if (gems > 0) ChipPart(go.transform, "gem", gems, size, GemBlue);
        return (RectTransform)go.transform;
    }

    static void ChipPart(Transform parent, string icon, int amount, float size, Color c)
    {
        IconImage(parent, icon, size);
        TextMeshProUGUI t = GameUIKit.Text(parent, "+" + amount, size * 0.72f, TextAlignmentOptions.MidlineLeft, c, true);
        GameUIKit.Glow(t, GameUIKit.Ink);
        t.rectTransform.sizeDelta = new Vector2(t.preferredWidth + 8f, size);
        t.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    static void Check(Transform parent, float size, Color c)
    {
        GameObject root = new GameObject("Check", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        ((RectTransform)root.transform).sizeDelta = new Vector2(size, size);
        GameObject a = GameUIKit.MakeImage(root.transform, "A", c);
        GameUIKit.Place((RectTransform)a.transform, new Vector2(0.5f, 0.5f), new Vector2(-size * 0.17f, -size * 0.08f), new Vector2(size * 0.16f, size * 0.42f), new Vector2(0.5f, 0.5f));
        a.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        GameObject b = GameUIKit.MakeImage(root.transform, "B", c);
        GameUIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 0.5f), new Vector2(size * 0.1f, size * 0.06f), new Vector2(size * 0.16f, size * 0.78f), new Vector2(0.5f, 0.5f));
        b.transform.localRotation = Quaternion.Euler(0f, 0f, -38f);
        a.GetComponent<Image>().raycastTarget = false;
        b.GetComponent<Image>().raycastTarget = false;
    }

    static IEnumerator PopIn(RectTransform panel, CanvasGroup group)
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

    void Burst(RectTransform from, string icon, int count, string label, Color c)
    {
        Vector3 world = from.TransformPoint(from.rect.center);
        RectTransform root = (RectTransform)toastCanvas.transform;
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, RectTransformUtility.WorldToScreenPoint(null, world), null, out local);
        for (int i = 0; i < count; i++)
        {
            Image img = IconImage(root, icon, 54f);
            img.rectTransform.anchoredPosition = local;
            Vector2 v = new Vector2(UnityEngine.Random.Range(-520f, 520f), UnityEngine.Random.Range(420f, 900f));
            StartCoroutine(Fly(img, v, UnityEngine.Random.Range(0.8f, 1.2f)));
        }
        TextMeshProUGUI t = GameUIKit.Text(root, label, 54, TextAlignmentOptions.Center, c, true);
        if (GameUIKit.Font != null) t.font = GameUIKit.Font;
        GameUIKit.Glow(t, GameUIKit.Ink);
        t.rectTransform.sizeDelta = new Vector2(700f, 80f);
        t.rectTransform.anchoredPosition = local + new Vector2(0f, 40f);
        t.gameObject.AddComponent<HUDFloatText>().Init(t, new Vector2(0f, 140f), 1.4f);
    }

    IEnumerator Fly(Image img, Vector2 v, float life)
    {
        float t = 0f;
        RectTransform rt = img.rectTransform;
        float spin = UnityEngine.Random.Range(-360f, 360f);
        while (t < life)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            v.y -= 1900f * dt;
            rt.anchoredPosition += v * dt;
            rt.Rotate(0f, 0f, spin * dt);
            float k = t / life;
            rt.localScale = Vector3.one * Mathf.Lerp(1.2f, 0.6f, k);
            img.color = new Color(1f, 1f, 1f, 1f - k * k);
            yield return null;
        }
        Destroy(img.gameObject);
    }
}
