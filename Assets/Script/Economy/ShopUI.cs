using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public partial class ShopUI : MonoBehaviour
{
    private const string MenuSceneName = "Main menu";

    private Canvas canvas;
    private GameObject openButton;
    private GameObject shopPanel;
    private RectTransform panelRect;
    private CanvasGroup dimGroup;
    private TextMeshProUGUI goldText;
    private TextMeshProUGUI gemText;
    private TextMeshProUGUI messageText;
    private RectTransform listRoot;
    private ScrollRect listScroll;
    private ShopCategory currentTab = ShopCategory.Character;
    private readonly List<TextMeshProUGUI> tabLabels = new List<TextMeshProUGUI>();
    private readonly List<RectTransform> tabRects = new List<RectTransform>();
    private RectTransform tabBar;
    private TMP_FontAsset font;
    private float messageTimer;

    private static readonly Color AccentColor = new Color(1f, 0.55f, 0.1f);
    private static readonly Color ButtonColor = new Color(0.2f, 0.22f, 0.28f);
    private static readonly Color Cyan = new Color(0.3f, 0.92f, 1f);
    private static readonly Color Navy = new Color(0.08f, 0.12f, 0.32f);
    private static readonly Color Ink = new Color(0.03f, 0.04f, 0.12f);

    private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    private static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

    private static readonly ShopCategory[] Tabs = { ShopCategory.Character, ShopCategory.Skin, ShopCategory.Trail, ShopCategory.DeathVfx, ShopCategory.Accessory, ShopCategory.Pet, ShopCategory.Item };
    private static readonly string[] TabNames = { "HEROES", "SKINS", "TRAILS", "DEATH FX", "GEAR", "PETS", "ITEMS" };

    void Awake()
    {
        BuildCanvas();
        BuildOpenButton();
        BuildPanel();
        shopPanel.SetActive(false);
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (CurrencyManager.Instance != null) CurrencyManager.Instance.OnChanged += Refresh;
        if (CosmeticManager.Instance != null) CosmeticManager.Instance.OnChanged += Refresh;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (CurrencyManager.Instance != null) CurrencyManager.Instance.OnChanged -= Refresh;
        if (CosmeticManager.Instance != null) CosmeticManager.Instance.OnChanged -= Refresh;
    }

    void Start()
    {
        if (CurrencyManager.Instance != null)
        {
            CurrencyManager.Instance.OnChanged -= Refresh;
            CurrencyManager.Instance.OnChanged += Refresh;
        }
        if (CosmeticManager.Instance != null)
        {
            CosmeticManager.Instance.OnChanged -= Refresh;
            CosmeticManager.Instance.OnChanged += Refresh;
        }
        UpdateForScene(SceneManager.GetActiveScene());
    }

    void Update()
    {
        if (messageTimer > 0f)
        {
            messageTimer -= Time.unscaledDeltaTime;
            if (messageTimer <= 0f && messageText != null) messageText.text = "";
        }
        if (shopPanel != null && shopPanel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
        {
            if (ShowcaseOpen) CloseShowcase();
            else Close();
        }
        TickAdButtons();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UpdateForScene(scene);
    }

    private void UpdateForScene(Scene scene)
    {
        bool inMenu = scene.name == MenuSceneName;
        openButton.SetActive(inMenu);

        if (!inMenu) shopPanel.SetActive(false);
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            EnsureEventSystem();
            StartCoroutine(StyleMenuButtonsNextFrame());
        }
    }

    private IEnumerator StyleMenuButtonsNextFrame()
    {
        yield return null;
        MenuButtonStyler.Apply(Resources.Load<Shader>(ShaderResource));
    }

    public void Open()
    {
        FindFont();
        shopPanel.SetActive(true);
        SwitchTab(currentTab);
        StopCoroutine("PopIn");
        StartCoroutine("PopIn");
    }

    public void Close()
    {
        CloseShowcase();
        ClosePopup();
        shopPanel.SetActive(false);
    }

    private IEnumerator PopIn()
    {
        float t = 0f;
        while (t < 0.32f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.32f);
            panelRect.localScale = Vector3.one * Mathf.Lerp(0.86f, 1f, k) * (1f + 0.04f * Mathf.Sin(k * Mathf.PI));
            dimGroup.alpha = k;
            yield return null;
        }
        panelRect.localScale = Vector3.one;
        dimGroup.alpha = 1f;
    }

    private void FindFont()
    {
        if (font != null) return;
        foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            if (f.name.ToLower().Contains("matcha")) { font = f; break; }
        if (font == null) return;
        foreach (TextMeshProUGUI t in shopPanel.GetComponentsInChildren<TextMeshProUGUI>(true)) Style(t);
    }

    private void BuildCanvas()
    {
        GameObject cgo = new GameObject("Shop_Canvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);

        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        cgo.AddComponent<GraphicRaycaster>();
    }

    private const string CartIconResource = "ShopCartIcon";

    private const string ShaderResource = "LavaButtonUI";

    private void BuildOpenButton()
    {
        Shader shader = Resources.Load<Shader>(ShaderResource);
        Sprite icon = Resources.Load<Sprite>(CartIconResource);

        if (shader != null && shader.isSupported)
            BuildFancyOpenButton(shader, icon);
        else
            BuildSimpleOpenButton();
    }

    private void BuildFancyOpenButton(Shader shader, Sprite icon)
    {
        const float size = 150f;

        GameObject go = new GameObject("ShopButton", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(canvas.transform, false);
        openButton = go;

        Image bg = go.GetComponent<Image>();
        Material bgMat = new Material(shader);
        bgMat.SetFloat("_Mode", 0f);
        MenuButtonStyler.Tint(bgMat, "shop");
        bg.material = bgMat;
        bg.color = Color.white;

        Button b = go.GetComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.targetGraphic = bg;
        b.onClick.AddListener(Open);

        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = new Vector2(40f + size * 0.5f, -40f - size * 0.5f);

        Shadow shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        shadow.effectDistance = new Vector2(0f, -8f);

        Material iconMat = null;
        if (icon != null)
        {
            GameObject ig = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            ig.transform.SetParent(go.transform, false);

            Image img = ig.GetComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            iconMat = new Material(shader);
            iconMat.SetFloat("_Mode", 1f);
            img.material = iconMat;
            img.color = Color.white;

            RectTransform irt = img.rectTransform;
            irt.anchorMin = new Vector2(0.5f, 0.5f);
            irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.pivot = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(size * 0.62f, size * 0.62f);
            irt.anchoredPosition = new Vector2(0f, 10f);

            Outline outline = ig.AddComponent<Outline>();
            outline.effectColor = new Color(0.25f, 0.05f, 0f, 0.9f);
            outline.effectDistance = new Vector2(3f, -3f);
        }

        TextMeshProUGUI label = MakeText(go.transform, "SHOP", 26, TextAlignmentOptions.Bottom, new Color(1f, 0.95f, 0.8f));
        label.fontStyle = FontStyles.Bold;
        RectTransform lrt = label.rectTransform;
        lrt.anchorMin = new Vector2(0f, 0f);
        lrt.anchorMax = new Vector2(1f, 0f);
        lrt.pivot = new Vector2(0.5f, 0f);
        lrt.sizeDelta = new Vector2(0f, 34f);
        lrt.anchoredPosition = new Vector2(0f, 10f);

        ShopButtonFX fx = go.AddComponent<ShopButtonFX>();
        fx.Init(bgMat, iconMat);
    }

    private void BuildSimpleOpenButton()
    {
        Sprite icon = Resources.Load<Sprite>(CartIconResource);
        bool useIcon = icon != null;

        Button b = MakeButton(canvas.transform, useIcon ? "Cart" : "SHOP",
                              useIcon ? Color.white : AccentColor, Open, 220f, 70f);
        openButton = b.gameObject;

        float w = 220f;
        float h = 70f;

        if (useIcon)
        {
            Image img = openButton.GetComponent<Image>();
            img.sprite = icon;
            img.color = Color.white;
            img.preserveAspect = true;

            foreach (Transform child in openButton.transform)
                Destroy(child.gameObject);

            w = 160f;
            h = 160f;
        }

        RectTransform rt = (RectTransform)openButton.transform;
        LayoutElement le = openButton.GetComponent<LayoutElement>();
        if (le != null) Destroy(le);

        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(40f, -40f);
    }

    private void BuildPanel()
    {
        GameObject dim = MakeImage(canvas.transform, "Shop_Dim", new Color(0.01f, 0.02f, 0.08f, 0.78f));
        Stretch((RectTransform)dim.transform);
        dimGroup = dim.AddComponent<CanvasGroup>();
        shopPanel = dim;

        GameObject panel = SpriteImage(dim.transform, "Shop_Panel", Frame("panel", 30, Navy, Cyan, 5, 16, Cyan));
        panelRect = (RectTransform)panel.transform;
        panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(1240f, 1030f);

        GameObject sheen = new GameObject("Sheen", typeof(RectTransform), typeof(RawImage));
        sheen.transform.SetParent(panel.transform, false);
        RawImage sr = sheen.GetComponent<RawImage>();
        sr.texture = Gradient(new Color(0.25f, 0.4f, 0.9f, 0.35f), new Color(0.02f, 0.04f, 0.15f, 0.5f));
        sr.raycastTarget = false;
        RectTransform shr = (RectTransform)sheen.transform;
        shr.anchorMin = Vector2.zero;
        shr.anchorMax = Vector2.one;
        shr.offsetMin = new Vector2(26f, 26f);
        shr.offsetMax = new Vector2(-26f, -26f);

        for (int i = 0; i < 4; i++)
        {
            bool r = i % 2 == 1, top = i < 2;
            GameObject clamp = SpriteImage(panel.transform, "Clamp", Frame("clamp", 10, new Color(0.62f, 0.66f, 0.78f), new Color(0.2f, 0.22f, 0.32f), 3, 0, Color.clear));
            RectTransform crt = (RectTransform)clamp.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(r ? 1f : 0f, top ? 1f : 0f);
            crt.pivot = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(36f, 96f);
            crt.anchoredPosition = new Vector2(r ? -6f : 6f, top ? -70f : 70f);
            for (int g = 0; g < 3; g++)
            {
                GameObject groove = MakeImage(clamp.transform, "Groove", new Color(0.25f, 0.27f, 0.36f));
                RectTransform grt = (RectTransform)groove.transform;
                grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
                grt.sizeDelta = new Vector2(18f, 4f);
                grt.anchoredPosition = new Vector2(0f, -14f + g * 14f);
            }
        }

        TextMeshProUGUI title = MakeText(panel.transform, "SHOP", 84, TextAlignmentOptions.MidlineLeft, Cyan);
        title.fontStyle = FontStyles.Bold;
        Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(60f, -78f), new Vector2(500f, 110f), new Vector2(0f, 0.5f));
        Glow(title, new Color(0f, 0.35f, 0.6f, 1f));

        TextMeshProUGUI sub = MakeText(panel.transform, "Make your climb look legendary", 26, TextAlignmentOptions.MidlineLeft, new Color(0.6f, 0.75f, 1f));
        Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(64f, -132f), new Vector2(600f, 36f), new Vector2(0f, 0.5f));

        goldText = WalletPill(panel.transform, ShopIcons.Coin, new Vector2(-330f, -82f), new Color(1f, 0.78f, 0.25f));
        gemText = WalletPill(panel.transform, ShopIcons.Gem, new Vector2(-70f, -82f), new Color(0.5f, 0.9f, 1f));

        tabBar = new GameObject("Tabs", typeof(RectTransform)).GetComponent<RectTransform>();
        tabBar.SetParent(panel.transform, false);
        tabBar.anchorMin = new Vector2(0f, 1f);
        tabBar.anchorMax = new Vector2(1f, 1f);
        tabBar.pivot = new Vector2(0.5f, 1f);
        tabBar.offsetMin = new Vector2(50f, -250f);
        tabBar.offsetMax = new Vector2(-50f, -172f);

        GameObject baseLine = MakeImage(tabBar, "Line", new Color(0.25f, 0.45f, 0.95f, 0.55f));
        Place((RectTransform)baseLine.transform, new Vector2(0f, 0f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f));
        RectTransform blr = (RectTransform)baseLine.transform;
        blr.anchorMin = new Vector2(0f, 0f);
        blr.anchorMax = new Vector2(1f, 0f);
        blr.sizeDelta = new Vector2(0f, 3f);

        for (int i = 0; i < Tabs.Length; i++)
        {
            ShopCategory cat = Tabs[i];
            GameObject tab = MakeImage(tabBar, "Tab_" + TabNames[i], new Color(1f, 1f, 1f, 0f));
            RectTransform trt = (RectTransform)tab.transform;
            trt.anchorMin = new Vector2(i / (float)Tabs.Length, 0f);
            trt.anchorMax = new Vector2((i + 1) / (float)Tabs.Length, 1f);
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            Button b = tab.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => SwitchTab(cat));
            tab.AddComponent<ShopHover>();

            GameObject ti = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            ti.transform.SetParent(tab.transform, false);
            Image tim = ti.GetComponent<Image>();
            tim.sprite = TabIcon(cat);
            tim.raycastTarget = false;
            tim.preserveAspect = true;
            Place(tim.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-62f, 4f), new Vector2(40f, 40f), new Vector2(0.5f, 0.5f));

            TextMeshProUGUI tl = MakeText(tab.transform, TabNames[i], 24, TextAlignmentOptions.MidlineLeft, Color.white);
            tl.fontStyle = FontStyles.Bold;
            tl.enableAutoSizing = true;
            tl.fontSizeMin = 16f;
            tl.fontSizeMax = 24f;
            tl.enableWordWrapping = false;
            Place(tl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-38f, 4f), new Vector2(116f, 60f), new Vector2(0f, 0.5f));
            tabLabels.Add(tl);
            tabRects.Add(trt);
        }

        GameObject bar = MakeImage(tabBar, "Active", Cyan);
        RectTransform arr = (RectTransform)bar.transform;
        arr.anchorMin = arr.anchorMax = new Vector2(0f, 0f);
        arr.pivot = new Vector2(0.5f, 0f);
        arr.sizeDelta = new Vector2(150f, 7f);
        bar.AddComponent<Shadow>().effectColor = new Color(0.3f, 0.9f, 1f, 0.6f);

        BuildFeatured(panel.transform, 262f, 232f);

        GameObject list = new GameObject("List", typeof(RectTransform));
        list.transform.SetParent(panel.transform, false);
        RectTransform lrt = (RectTransform)list.transform;
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(46f, 175f);
        lrt.offsetMax = new Vector2(-46f, carousel != null ? -506f : -268f);
        Image listBg = list.AddComponent<Image>();
        listBg.color = new Color(0f, 0f, 0f, 0.001f);
        list.AddComponent<RectMask2D>();
        listScroll = list.AddComponent<ScrollRect>();
        listScroll.horizontal = false;
        listScroll.movementType = ScrollRect.MovementType.Elastic;
        listScroll.elasticity = 0.08f;
        listScroll.scrollSensitivity = 45f;
        listScroll.viewport = lrt;

        GameObject content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(list.transform, false);
        RectTransform crt2 = (RectTransform)content.transform;
        crt2.anchorMin = new Vector2(0f, 1f);
        crt2.anchorMax = new Vector2(1f, 1f);
        crt2.pivot = new Vector2(0.5f, 1f);
        crt2.anchoredPosition = Vector2.zero;
        crt2.sizeDelta = Vector2.zero;
        VerticalLayoutGroup lv = content.AddComponent<VerticalLayoutGroup>();
        lv.padding = new RectOffset(8, 8, 6, 10);
        lv.spacing = 14f;
        lv.childControlWidth = true;
        lv.childControlHeight = true;
        lv.childForceExpandWidth = true;
        lv.childForceExpandHeight = false;
        ContentSizeFitter fit = content.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        listScroll.content = crt2;
        listRoot = crt2;

        messageText = MakeText(panel.transform, "", 30, TextAlignmentOptions.Center, new Color(1f, 0.45f, 0.4f));
        messageText.fontStyle = FontStyles.Bold;
        Place(messageText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(900f, 40f), new Vector2(0.5f, 0.5f));

        Button close = Pill(panel.transform, "CLOSE  >", new Color(0.22f, 0.72f, 0.25f), new Color(0.7f, 1f, 0.45f), 44, Close);
        Place((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(400f, 96f), new Vector2(0.5f, 0.5f));

        BuildAdButtons(panel.transform);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Button dg = Pill(panel.transform, "+500 GOLD", new Color(0.2f, 0.22f, 0.35f), new Color(0.45f, 0.5f, 0.75f), 18, () =>
        {
            if (CurrencyManager.Instance != null) CurrencyManager.Instance.AddGold(500);
        });
        Place((RectTransform)dg.transform, new Vector2(1f, 1f), new Vector2(-300f, -142f), new Vector2(150f, 40f), new Vector2(0.5f, 0.5f));
        Button dm = Pill(panel.transform, "+100 GEMS", new Color(0.2f, 0.22f, 0.35f), new Color(0.45f, 0.5f, 0.75f), 18, () =>
        {
            if (CurrencyManager.Instance != null) CurrencyManager.Instance.AddGems(100);
        });
        Place((RectTransform)dm.transform, new Vector2(1f, 1f), new Vector2(-130f, -142f), new Vector2(150f, 40f), new Vector2(0.5f, 0.5f));
#endif
    }

    private TextMeshProUGUI WalletPill(Transform parent, Sprite icon, Vector2 pos, Color textColor)
    {
        GameObject pill = SpriteImage(parent, "Wallet", Frame("wallet", 26, Ink, new Color(0.3f, 0.6f, 1f), 3, 6, new Color(0.3f, 0.6f, 1f)));
        Place((RectTransform)pill.transform, new Vector2(1f, 1f), pos, new Vector2(240f, 70f), new Vector2(1f, 0.5f));
        GameObject ic = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        ic.transform.SetParent(pill.transform, false);
        Image im = ic.GetComponent<Image>();
        im.sprite = icon;
        im.raycastTarget = false;
        Place(im.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(60f, 60f), new Vector2(0f, 0.5f));
        TextMeshProUGUI t = MakeText(pill.transform, "0", 36, TextAlignmentOptions.MidlineRight, textColor);
        t.fontStyle = FontStyles.Bold;
        Place(t.rectTransform, new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(150f, 60f), new Vector2(1f, 0.5f));
        return t;
    }

    private Sprite TabIcon(ShopCategory cat)
    {
        foreach (ShopItem it in ShopCatalog.Items)
            if (it.category == cat && it.price > 0) return Icon(it);
        return null;
    }

    private void SwitchTab(ShopCategory cat)
    {
        currentTab = cat;
        if (messageText != null) messageText.text = "";
        for (int i = 0; i < Tabs.Length && i < tabLabels.Count; i++)
        {
            bool on = Tabs[i] == cat;
            tabLabels[i].color = on ? Cyan : new Color(0.62f, 0.7f, 0.9f);
            if (on)
            {
                RectTransform bar = (RectTransform)tabBar.Find("Active");
                float w = tabBar.rect.width > 0f ? tabBar.rect.width : 1140f;
                bar.anchoredPosition = new Vector2(w * (i + 0.5f) / Tabs.Length, 0f);
                bar.sizeDelta = new Vector2(w / Tabs.Length - 40f, 7f);
            }
        }
        Refresh();
        if (listScroll != null) listScroll.verticalNormalizedPosition = 1f;
    }

    private void Refresh()
    {
        if (shopPanel == null || !shopPanel.activeSelf) return;

        CurrencyManager cm = CurrencyManager.Instance;
        if (cm != null)
        {
            goldText.text = cm.Gold.ToString("N0");
            gemText.text = cm.Gems.ToString("N0");
        }

        for (int i = listRoot.childCount - 1; i >= 0; i--)
            Destroy(listRoot.GetChild(i).gameObject);

        int index = 0;
        foreach (ShopItem item in ShopCatalog.Items)
        {
            if (item.category != currentTab) continue;
            BuildRow(item, index++);
        }
        BuildPopupActions();
    }

    private static string Rarity(ShopItem item, out Color c)
    {
        if (item.price <= 0) { c = new Color(0.6f, 0.66f, 0.78f); return "BASIC"; }
        if (item.currency == CurrencyType.Gems)
        {
            if (item.price >= 50) { c = new Color(1f, 0.75f, 0.2f); return "LEGENDARY"; }
            c = new Color(0.75f, 0.45f, 1f);
            return "EPIC";
        }
        if (item.price >= 2000) { c = new Color(1f, 0.75f, 0.2f); return "LEGENDARY"; }
        if (item.price >= 300) { c = new Color(0.75f, 0.45f, 1f); return "EPIC"; }
        if (item.price >= 150) { c = new Color(0.3f, 0.65f, 1f); return "RARE"; }
        c = new Color(0.45f, 0.9f, 0.55f);
        return "COMMON";
    }

    private void BuildRow(ShopItem item, int index)
    {
        CosmeticManager cos = CosmeticManager.Instance;
        CurrencyManager cm = CurrencyManager.Instance;
        bool consumable = item.category == ShopCategory.Item;
        bool owned = !consumable && cos != null && cos.IsOwned(item);
        bool equipped = !consumable && cos != null && cos.IsEquipped(item);
        bool afford = cm == null || cm.CanAfford(item.currency, item.price);
        Color rc;
        string rarity = Rarity(item, out rc);
        if (consumable)
        {
            rarity = "CONSUMABLE  -  YOU HAVE " + PortableCheckpoint.Count;
            rc = new Color(0.35f, 1f, 0.75f);
        }

        Color border = equipped ? new Color(0.5f, 1f, 0.5f) : new Color(0.3f, 0.5f, 1f, 0.75f);
        GameObject row = SpriteImage(listRoot, "Row_" + item.id, Frame(equipped ? "row_on" : "row", 20, new Color(0.11f, 0.18f, 0.45f, 0.95f), border, 3, 0, Color.clear));
        SetPreferredHeight(row, 140f);

        GameObject stripe = MakeImage(row.transform, "Shine", new Color(1f, 1f, 1f, 0.05f));
        RectTransform str = (RectTransform)stripe.transform;
        str.anchorMin = new Vector2(0f, 0.5f);
        str.anchorMax = new Vector2(1f, 1f);
        str.offsetMin = new Vector2(10f, 0f);
        str.offsetMax = new Vector2(-10f, -6f);
        stripe.GetComponent<Image>().raycastTarget = false;

        Color slotFill = Color.Lerp(Ink, rc, 0.22f);
        GameObject slot = SpriteImage(row.transform, "Slot", Frame("slot_" + rarity, 18, slotFill, rc, 3, 8, rc));
        Place((RectTransform)slot.transform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(124f, 124f), new Vector2(0f, 0.5f));
        GameObject ic = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        ic.transform.SetParent(slot.transform, false);
        Image icon = ic.GetComponent<Image>();
        icon.sprite = Icon(item);
        icon.raycastTarget = false;
        Place(icon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(118f, 118f), new Vector2(0.5f, 0.5f));
        ic.AddComponent<ShopIconBob>().phase = index * 0.7f;
        Button peek = slot.AddComponent<Button>();
        peek.transition = Selectable.Transition.None;
        peek.onClick.AddListener(() => OpenItemPopup(item));
        slot.AddComponent<ShopHover>();

        TextMeshProUGUI name = MakeText(row.transform, item.displayName.ToUpper(), 40, TextAlignmentOptions.BottomLeft, Color.white);
        name.fontStyle = FontStyles.Bold;
        Glow(name, Ink);
        Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(160f, 4f), new Vector2(560f, 56f), new Vector2(0f, 0f));

        TextMeshProUGUI tag = MakeText(row.transform, rarity, 20, TextAlignmentOptions.MidlineLeft, rc);
        tag.fontStyle = FontStyles.Bold;
        tag.characterSpacing = 6f;
        Place(tag.rectTransform, new Vector2(0f, 0.5f), new Vector2(162f, 52f), new Vector2(560f, 28f), new Vector2(0f, 0.5f));

        TextMeshProUGUI desc = MakeText(row.transform, item.description, 25, TextAlignmentOptions.TopLeft, new Color(0.68f, 0.82f, 1f));
        desc.overflowMode = TextOverflowModes.Ellipsis;
        Place(desc.rectTransform, new Vector2(0f, 0.5f), new Vector2(162f, -4f), new Vector2(620f, 40f), new Vector2(0f, 1f));

        Button btn;
        if (equipped)
        {
            btn = Pill(row.transform, "EQUIPPED", new Color(0.16f, 0.55f, 0.25f), new Color(0.55f, 1f, 0.5f), 30, null);
            btn.interactable = false;
        }
        else if (owned)
        {
            btn = Pill(row.transform, "EQUIP", new Color(0.05f, 0.35f, 0.6f), Cyan, 32, () =>
            {
                if (messageText != null) messageText.text = "";
                cos.Equip(item);
            });
        }
        else
        {
            btn = PricePill(row.transform, item, afford);
        }
        Place((RectTransform)btn.transform, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(250f, 84f), new Vector2(1f, 0.5f));
    }

    private Button PricePill(Transform parent, ShopItem item, bool afford)
    {
        Color edge = afford ? new Color(1f, 0.6f, 0.2f) : new Color(0.55f, 0.35f, 0.35f);
        GameObject go = SpriteImage(parent, "Buy", Frame(afford ? "buy" : "buy_off", 22, new Color(0.11f, 0.07f, 0.1f), edge, 3, 8, edge));
        Button b = go.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(() => OnBuyClicked(item));
        go.AddComponent<ShopHover>();

        GameObject ic = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        ic.transform.SetParent(go.transform, false);
        Image im = ic.GetComponent<Image>();
        im.sprite = item.currency == CurrencyType.Gold ? ShopIcons.Coin : ShopIcons.Gem;
        im.raycastTarget = false;
        Place(im.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-58f, 0f), new Vector2(54f, 54f), new Vector2(0.5f, 0.5f));

        TextMeshProUGUI t = MakeText(go.transform, item.price.ToString(), 40, TextAlignmentOptions.MidlineLeft, afford ? new Color(1f, 0.62f, 0.25f) : new Color(0.75f, 0.5f, 0.5f));
        t.fontStyle = FontStyles.Bold;
        Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-24f, 0f), new Vector2(130f, 60f), new Vector2(0f, 0.5f));
        return b;
    }

    private Button Pill(Transform parent, string label, Color fill, Color edge, float size, UnityAction onClick)
    {
        GameObject go = SpriteImage(parent, "Btn_" + label, Frame("pill_" + ColorUtility.ToHtmlStringRGB(fill), 26, fill, edge, 4, 10, edge));
        Button b = go.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        if (onClick != null) b.onClick.AddListener(onClick);
        go.AddComponent<ShopHover>();

        GameObject hi = SpriteImage(go.transform, "Hi", Frame("hi", 16, new Color(1f, 1f, 1f, 0.16f), new Color(1f, 1f, 1f, 0f), 0, 0, Color.clear));
        RectTransform hr = (RectTransform)hi.transform;
        hr.anchorMin = new Vector2(0f, 0.5f);
        hr.anchorMax = new Vector2(1f, 1f);
        hr.offsetMin = new Vector2(16f, 0f);
        hr.offsetMax = new Vector2(-16f, -10f);
        hi.GetComponent<Image>().raycastTarget = false;

        TextMeshProUGUI t = MakeText(go.transform, label, size, TextAlignmentOptions.Center, Color.white);
        t.fontStyle = FontStyles.Bold;
        Glow(t, Color.Lerp(fill, Color.black, 0.6f));
        Stretch(t.rectTransform);
        return b;
    }

    private void OnBuyClicked(ShopItem item)
    {
        if (item.category == ShopCategory.Item)
        {
            CurrencyManager wallet = CurrencyManager.Instance;
            if (wallet != null && wallet.TrySpend(item.currency, item.price))
            {
                PortableCheckpoint.Add(1);
                messageText.color = new Color(0.55f, 1f, 0.5f);
                messageText.text = "+1 CHECKPOINT  (YOU HAVE " + PortableCheckpoint.Count + ")  -  HOLD E IN GAME TO PLANT";
            }
            else
            {
                messageText.color = new Color(1f, 0.45f, 0.4f);
                messageText.text = "NOT ENOUGH " + (item.currency == CurrencyType.Gold ? "GOLD" : "GEMS") + "!";
            }
            messageTimer = 3f;
            Refresh();
            BuildPopupActions();
            return;
        }

        CosmeticManager cos = CosmeticManager.Instance;
        if (cos == null) return;

        if (cos.TryBuy(item))
        {
            messageText.color = new Color(0.55f, 1f, 0.5f);
            messageText.text = item.displayName.ToUpper() + " UNLOCKED!";
            messageTimer = 2f;
            if (item.category == ShopCategory.Character) ShowHero(item, true);
        }
        else
        {
            if (ShowcaseOpen)
            {
                ShowcaseFx sfx = showcase.GetComponent<ShowcaseFx>();
                if (sfx != null) sfx.Pop("NOT ENOUGH " + (item.currency == CurrencyType.Gold ? "GOLD" : "GEMS") + "!");
            }
            messageText.color = new Color(1f, 0.45f, 0.4f);
            messageText.text = "NOT ENOUGH " + (item.currency == CurrencyType.Gold ? "GOLD" : "GEMS") + "!";
            messageTimer = 2f;
            Refresh();
        }
        BuildPopupActions();
    }

    private static Sprite Icon(ShopItem item)
    {
        Sprite s;
        if (!icons.TryGetValue(item.id, out s) || s == null)
        {
            s = ShopIcons.For(item);
            icons[item.id] = s;
        }
        return s;
    }

    private static Sprite Frame(string key, int radius, Color fill, Color border, int borderWidth, int glow, Color glowColor)
    {
        string k = key + radius + "_" + borderWidth + "_" + glow + ColorUtility.ToHtmlStringRGBA(fill) + ColorUtility.ToHtmlStringRGBA(border);
        Sprite cached;
        if (sprites.TryGetValue(k, out cached) && cached != null) return cached;
        int pad = glow + 2;
        int size = (radius + pad) * 2 + 4;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[size * size];
        float half = size * 0.5f - pad;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - size * 0.5f) - (half - radius);
                float qy = Mathf.Abs(y + 0.5f - size * 0.5f) - (half - radius);
                float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                Color c;
                if (d <= -borderWidth) c = fill;
                else if (d <= 0f) c = border;
                else c = Color.clear;
                float aa = Mathf.Clamp01(0.5f - d);
                if (d > -borderWidth && d <= -borderWidth + 1f) c = Color.Lerp(border, fill, Mathf.Clamp01(-borderWidth + 0.5f - d));
                Color o = c;
                o.a = c.a * aa;
                if (glow > 0 && d > 0f)
                {
                    float ga = Mathf.Pow(Mathf.Clamp01(1f - d / glow), 2f) * 0.55f * glowColor.a;
                    Color gc = glowColor;
                    gc.a = ga;
                    float na = o.a + ga * (1f - o.a);
                    o = na > 0f ? new Color((o.r * o.a + gc.r * ga * (1f - o.a)) / na, (o.g * o.a + gc.g * ga * (1f - o.a)) / na, (o.b * o.a + gc.b * ga * (1f - o.a)) / na, na) : Color.clear;
                }
                px[y * size + x] = o;
            }
        tex.SetPixels(px);
        tex.Apply();
        float b = radius + pad + 1;
        Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        sprites[k] = s;
        return s;
    }

    private static Texture2D Gradient(Color top, Color bottom)
    {
        Texture2D t = new Texture2D(1, 64, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < 64; i++) t.SetPixel(0, i, Color.Lerp(bottom, top, i / 63f));
        t.Apply();
        return t;
    }

    private void Style(TextMeshProUGUI t)
    {
        if (font != null && t != null) t.font = font;
    }

    private static void Glow(TextMeshProUGUI t, Color c)
    {
        t.outlineWidth = 0.2f;
        t.outlineColor = c;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    private static GameObject SpriteImage(Transform parent, string name, Sprite sprite)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image im = go.GetComponent<Image>();
        im.sprite = sprite;
        im.type = Image.Type.Sliced;
        im.color = Color.white;
        return go;
    }

    private static void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void SetPreferredHeight(GameObject go, float h)
    {
        LayoutElement le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.preferredHeight = h;
    }

    private static GameObject MakeImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return go;
    }

    private TextMeshProUGUI MakeText(Transform parent, string text, float size, TextAlignmentOptions align, Color color)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        return t;
    }

    private Button MakeButton(Transform parent, string label, Color bg, UnityAction onClick, float width, float height)
    {
        GameObject go = MakeImage(parent, "Btn_" + label, bg);

        Button b = go.AddComponent<Button>();
        if (onClick != null) b.onClick.AddListener(onClick);

        ColorBlock cb = b.colors;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        cb.disabledColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        b.colors = cb;

        LayoutElement le = go.AddComponent<LayoutElement>();
        if (width > 0f) le.preferredWidth = width;
        le.preferredHeight = height;

        TextMeshProUGUI t = MakeText(go.transform, label, 28, TextAlignmentOptions.Center, Color.white);
        Stretch(t.rectTransform);
        return b;
    }
}

public class ShopHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    float target = 1f;
    Vector3 baseScale;
    bool ready;

    void OnEnable()
    {
        if (!ready) { baseScale = transform.localScale; ready = true; }
    }

    public void OnPointerEnter(PointerEventData e) { target = 1.06f; }
    public void OnPointerExit(PointerEventData e) { target = 1f; }
    public void OnPointerDown(PointerEventData e) { target = 0.94f; }
    public void OnPointerUp(PointerEventData e) { target = 1.06f; }

    void Update()
    {
        Vector3 want = baseScale * target;
        transform.localScale = Vector3.Lerp(transform.localScale, want, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 18f));
    }
}

public class ShopIconBob : MonoBehaviour
{
    public float phase;
    RectTransform rt;

    void Awake()
    {
        rt = (RectTransform)transform;
    }

    void Update()
    {
        float t = Time.unscaledTime * 2.2f + phase;
        rt.anchoredPosition = new Vector2(0f, Mathf.Sin(t) * 3f);
        rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 0.7f) * 3f);
    }
}
