using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public partial class ShopUI
{
    class Slide
    {
        public string art, kicker, title, sub, cta, itemId;
        public ShopCategory tab;
        public Color accent;
    }

    FeaturedCarousel carousel;
    GameObject popup;
    RectTransform popupCard;
    RectTransform popupActions;
    ShopItem popupItem;

    List<Slide> FeaturedSlides()
    {
        List<Slide> all = new List<Slide>
        {
            new Slide { art = "banner_heroes", kicker = "NEW ARRIVAL", title = "LEGENDARY HEROES", sub = "Brand new climbers, each with their own style.", cta = "VIEW HEROES", tab = ShopCategory.Character, accent = new Color(1f, 0.72f, 0.2f) },
            new Slide { art = "banner_boss", kicker = "SPOTLIGHT", title = "THE BOSS", sub = "The rarest climber in the whole volcano.", cta = "SEE DETAILS", itemId = "char_the_boss_400gem", tab = ShopCategory.Character, accent = new Color(0.75f, 0.5f, 1f) },
            new Slide { art = "banner_checkpoint", kicker = "SURVIVAL KIT", title = "PORTABLE CHECKPOINT", sub = "Hold E to plant it anywhere. Never lose your climb!", cta = "GET IT", itemId = "item_checkpoint", tab = ShopCategory.Item, accent = new Color(0.3f, 1f, 0.8f) }
        };
        List<Slide> list = new List<Slide>();
        foreach (Slide s in all)
        {
            if (Resources.Load<Texture2D>("ShopBanners/" + s.art) == null) continue;
            if (s.itemId != null && ShopCatalog.Get(s.itemId) == null) continue;
            list.Add(s);
        }
        return list;
    }

    void BuildFeatured(Transform panel, float top, float height)
    {
        List<Slide> slides = FeaturedSlides();
        if (slides.Count == 0) return;

        GameObject root = new GameObject("Featured", typeof(RectTransform));
        root.transform.SetParent(panel, false);
        RectTransform rr = (RectTransform)root.transform;
        rr.anchorMin = new Vector2(0f, 1f);
        rr.anchorMax = new Vector2(1f, 1f);
        rr.pivot = new Vector2(0.5f, 1f);
        rr.offsetMin = new Vector2(50f, -top - height);
        rr.offsetMax = new Vector2(-50f, -top);

        GameObject shade = SpriteImage(root.transform, "Shade", Frame("feat_shade", 22, new Color(0f, 0f, 0f, 0.5f), new Color(0f, 0f, 0f, 0f), 0, 14, new Color(0f, 0f, 0f, 0.8f)));
        Stretch((RectTransform)shade.transform);

        GameObject view = new GameObject("View", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        view.transform.SetParent(root.transform, false);
        RectTransform vr = (RectTransform)view.transform;
        vr.anchorMin = Vector2.zero;
        vr.anchorMax = Vector2.one;
        vr.offsetMin = new Vector2(4f, 4f);
        vr.offsetMax = new Vector2(-4f, -4f);
        view.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.06f, 1f);

        carousel = root.AddComponent<FeaturedCarousel>();
        carousel.view = vr;

        Texture2D sweep = SweepTexture();
        for (int i = 0; i < slides.Count; i++)
        {
            Slide s = slides[i];
            FeaturedCarousel.Page page = new FeaturedCarousel.Page();
            GameObject pg = new GameObject("Page_" + s.art, typeof(RectTransform));
            pg.transform.SetParent(view.transform, false);
            page.rect = (RectTransform)pg.transform;
            page.rect.anchorMin = Vector2.zero;
            page.rect.anchorMax = Vector2.one;
            page.rect.offsetMin = page.rect.offsetMax = Vector2.zero;

            Texture2D art = Resources.Load<Texture2D>("ShopBanners/" + s.art);
            page.ghosts = new RawImage[2];
            for (int g = 1; g >= 0; g--)
            {
                RawImage gh = NewRaw(pg.transform, "Ghost", art);
                gh.color = new Color(1f, 1f, 1f, 0f);
                page.ghosts[g] = gh;
            }
            page.art = NewRaw(pg.transform, "Art", art);
            page.art.transform.SetAsFirstSibling();

            GameObject kick = SpriteImage(pg.transform, "Kicker", Frame("kick_" + ColorUtility.ToHtmlStringRGB(s.accent), 14, Color.Lerp(s.accent, Color.black, 0.55f), s.accent, 2, 6, s.accent));
            Place((RectTransform)kick.transform, new Vector2(0f, 1f), new Vector2(46f, -36f), new Vector2(230f, 40f), new Vector2(0f, 0.5f));
            TextMeshProUGUI kt = MakeText(kick.transform, s.kicker, 20, TextAlignmentOptions.Center, Color.white);
            kt.fontStyle = FontStyles.Bold;
            kt.characterSpacing = 6f;
            Stretch(kt.rectTransform);

            TextMeshProUGUI title = MakeText(pg.transform, s.title, 62, TextAlignmentOptions.MidlineLeft, Color.white);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true;
            title.fontSizeMin = 36f;
            title.fontSizeMax = 64f;
            Glow(title, Color.Lerp(s.accent, Color.black, 0.6f));
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(Color.white, Color.white, Color.Lerp(s.accent, Color.white, 0.25f), Color.Lerp(s.accent, Color.white, 0.25f));
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(44f, -96f), new Vector2(620f, 78f), new Vector2(0f, 0.5f));

            TextMeshProUGUI sub = MakeText(pg.transform, s.sub, 24, TextAlignmentOptions.MidlineLeft, new Color(0.85f, 0.9f, 1f));
            Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(46f, -146f), new Vector2(640f, 34f), new Vector2(0f, 0.5f));

            Slide captured = s;
            Button cta = Pill(pg.transform, s.cta + "  >", Color.Lerp(s.accent, new Color(0.9f, 0.35f, 0.05f), 0.5f), Color.Lerp(s.accent, Color.white, 0.4f), 26, () => OpenFeatured(captured));
            Place((RectTransform)cta.transform, new Vector2(0f, 0f), new Vector2(46f, 40f), new Vector2(250f, 58f), new Vector2(0f, 0.5f));
            page.cta = (RectTransform)cta.transform;

            Button hit = pg.AddComponent<Button>();
            hit.transition = Selectable.Transition.None;
            Image hitImg = pg.AddComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0f);
            hit.targetGraphic = hitImg;
            hit.onClick.AddListener(() => OpenFeatured(captured));

            RawImage sh = NewRaw(pg.transform, "Sweep", sweep);
            sh.rectTransform.anchorMin = new Vector2(0f, 0f);
            sh.rectTransform.anchorMax = new Vector2(0f, 1f);
            sh.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            sh.rectTransform.sizeDelta = new Vector2(160f, 160f);
            sh.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            page.sweep = sh.rectTransform;

            carousel.pages.Add(page);
        }

        for (int e = 0; e < 18; e++)
        {
            GameObject em = MakeImage(view.transform, "Ember", new Color(1f, 0.7f, 0.3f, 0f));
            em.GetComponent<Image>().sprite = Frame("ember", 6, Color.white, Color.white, 0, 6, Color.white);
            em.GetComponent<Image>().raycastTarget = false;
            RectTransform er = (RectTransform)em.transform;
            er.anchorMin = er.anchorMax = new Vector2(0f, 0f);
            carousel.embers.Add(er);
        }

        GameObject border = SpriteImage(root.transform, "Border", Frame("feat_border", 22, new Color(0f, 0f, 0f, 0f), new Color(1f, 0.78f, 0.35f), 4, 10, new Color(1f, 0.6f, 0.2f)));
        Stretch((RectTransform)border.transform);
        border.GetComponent<Image>().raycastTarget = false;

        if (slides.Count > 1)
        {
            carousel.prev = Arrow(root.transform, "<", new Vector2(0f, 0.5f), new Vector2(30f, 0f), () => carousel.Step(-1));
            carousel.next = Arrow(root.transform, ">", new Vector2(1f, 0.5f), new Vector2(-30f, 0f), () => carousel.Step(1));
            GameObject dots = new GameObject("Dots", typeof(RectTransform));
            dots.transform.SetParent(root.transform, false);
            RectTransform dr = (RectTransform)dots.transform;
            dr.anchorMin = dr.anchorMax = new Vector2(1f, 0f);
            dr.pivot = new Vector2(1f, 0.5f);
            dr.anchoredPosition = new Vector2(-40f, 26f);
            dr.sizeDelta = new Vector2(200f, 20f);
            for (int i = 0; i < slides.Count; i++)
            {
                GameObject d = SpriteImage(dots.transform, "Dot", Frame("dot", 6, Color.white, Color.white, 0, 0, Color.clear));
                d.GetComponent<Image>().raycastTarget = false;
                carousel.dots.Add((RectTransform)d.transform);
            }
        }
    }

    RawImage NewRaw(Transform parent, string name, Texture tex)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        RawImage r = go.GetComponent<RawImage>();
        r.texture = tex;
        r.raycastTarget = false;
        Stretch(r.rectTransform);
        return r;
    }

    RectTransform Arrow(Transform parent, string label, Vector2 anchor, Vector2 pos, UnityAction onClick)
    {
        GameObject go = SpriteImage(parent, "Arrow", Frame("arrow", 24, new Color(0.04f, 0.05f, 0.15f, 0.75f), new Color(1f, 0.8f, 0.4f), 3, 6, new Color(1f, 0.6f, 0.2f)));
        Place((RectTransform)go.transform, anchor, pos, new Vector2(52f, 52f), new Vector2(0.5f, 0.5f));
        Button b = go.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        b.onClick.AddListener(onClick);
        go.AddComponent<ShopHover>();
        TextMeshProUGUI t = MakeText(go.transform, label, 34, TextAlignmentOptions.Center, new Color(1f, 0.85f, 0.5f));
        t.fontStyle = FontStyles.Bold;
        Stretch(t.rectTransform);
        return (RectTransform)go.transform;
    }

    static Texture2D sweepTex, raysTex;

    static Texture2D SweepTexture()
    {
        if (sweepTex != null) return sweepTex;
        sweepTex = new Texture2D(64, 4, TextureFormat.RGBA32, false);
        sweepTex.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < 64; x++)
        {
            float u = x / 63f;
            float a = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 3f) * 0.28f;
            for (int y = 0; y < 4; y++) sweepTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        sweepTex.Apply();
        return sweepTex;
    }

    static Texture2D RaysTexture()
    {
        if (raysTex != null) return raysTex;
        const int n = 256;
        raysTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        raysTex.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - n * 0.5f) / (n * 0.5f), dy = (y - n * 0.5f) / (n * 0.5f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float ray = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(ang * 12f), 4f);
                float a = Mathf.Clamp01(1f - d) * (0.35f * ray + 0.45f * Mathf.Clamp01(1f - d * 1.6f));
                raysTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        raysTex.Apply();
        return raysTex;
    }

    void OpenFeatured(Slide s)
    {
        if (s.tab != currentTab) SwitchTab(s.tab);
        ShopItem item = s.itemId != null ? ShopCatalog.Get(s.itemId) : null;
        if (item != null) OpenPopup(item, s.kicker, s.accent);
    }

    public void OpenItemPopup(ShopItem item)
    {
        Color c;
        Rarity(item, out c);
        OpenPopup(item, item.category == ShopCategory.Character ? "HERO" : "ITEM", c);
    }

    void OpenPopup(ShopItem item, string kicker, Color accent)
    {
        ClosePopup();
        popupItem = item;

        popup = MakeImage(shopPanel.transform, "Popup", new Color(0f, 0.01f, 0.05f, 0.82f));
        Stretch((RectTransform)popup.transform);
        CanvasGroup cg = popup.AddComponent<CanvasGroup>();

        GameObject card = SpriteImage(popup.transform, "Card", Frame("pop", 30, new Color(0.05f, 0.05f, 0.14f, 0.98f), new Color(1f, 0.78f, 0.35f), 6, 26, accent));
        popupCard = (RectTransform)card.transform;
        Place(popupCard, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 760f), new Vector2(0.5f, 0.5f));

        GameObject inner = SpriteImage(card.transform, "Inner", Frame("pop_in", 20, new Color(0f, 0f, 0f, 0f), new Color(1f, 0.85f, 0.5f, 0.55f), 2, 0, Color.clear));
        RectTransform ir = (RectTransform)inner.transform;
        ir.anchorMin = Vector2.zero;
        ir.anchorMax = Vector2.one;
        ir.offsetMin = new Vector2(18f, 18f);
        ir.offsetMax = new Vector2(-18f, -18f);
        inner.GetComponent<Image>().raycastTarget = false;

        for (int i = 0; i < 4; i++)
        {
            bool r = i % 2 == 1, t = i < 2;
            GameObject gem = SpriteImage(card.transform, "Gem", Frame("gem", 8, accent, new Color(1f, 0.85f, 0.45f), 4, 10, accent));
            RectTransform gr = (RectTransform)gem.transform;
            gr.anchorMin = gr.anchorMax = new Vector2(r ? 1f : 0f, t ? 1f : 0f);
            gr.sizeDelta = new Vector2(40f, 40f);
            gr.anchoredPosition = new Vector2(r ? -18f : 18f, t ? -18f : 18f);
            gr.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        GameObject ribbon = SpriteImage(card.transform, "Ribbon", Frame("ribbon_" + ColorUtility.ToHtmlStringRGB(accent), 20, Color.Lerp(accent, Color.black, 0.45f), new Color(1f, 0.85f, 0.45f), 4, 12, accent));
        Place((RectTransform)ribbon.transform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(340f, 64f), new Vector2(0.5f, 0.5f));
        TextMeshProUGUI rt = MakeText(ribbon.transform, kicker, 28, TextAlignmentOptions.Center, Color.white);
        rt.fontStyle = FontStyles.Bold;
        rt.characterSpacing = 8f;
        Stretch(rt.rectTransform);

        RawImage rays = NewRaw(card.transform, "Rays", RaysTexture());
        Place(rays.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(560f, 560f), new Vector2(0.5f, 0.5f));
        rays.color = Color.Lerp(accent, Color.white, 0.3f);

        Sprite big = null;
        Texture2D full = Resources.Load<Texture2D>("ShopBanners/full_" + item.id);
        if (full != null) big = Sprite.Create(full, new Rect(0, 0, full.width, full.height), new Vector2(0.5f, 0.5f), 100f);
        if (big == null) big = Icon(item);
        GameObject art = new GameObject("Art", typeof(RectTransform), typeof(Image));
        art.transform.SetParent(card.transform, false);
        Image ai = art.GetComponent<Image>();
        ai.sprite = big;
        ai.preserveAspect = true;
        ai.raycastTarget = false;
        Place(ai.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(380f, 380f), new Vector2(0.5f, 0.5f));
        if (item.category == ShopCategory.Character)
        {
            ai.raycastTarget = true;
            Button artBtn = art.AddComponent<Button>();
            artBtn.transition = Selectable.Transition.None;
            artBtn.onClick.AddListener(() => ShowHero(item, false));
        }

        List<RectTransform> sparkles = new List<RectTransform>();
        for (int i = 0; i < 10; i++)
        {
            GameObject sp = MakeImage(card.transform, "Sparkle", Color.white);
            Image si = sp.GetComponent<Image>();
            si.sprite = Frame("ember", 6, Color.white, Color.white, 0, 6, Color.white);
            si.raycastTarget = false;
            RectTransform sr = (RectTransform)sp.transform;
            sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 1f);
            sr.anchoredPosition = new Vector2(Random.Range(-260f, 260f), -250f + Random.Range(-200f, 200f));
            sr.sizeDelta = Vector2.one * Random.Range(10f, 22f);
            sparkles.Add(sr);
        }

        Color rc;
        string rarity = Rarity(item, out rc);
        TextMeshProUGUI name = MakeText(card.transform, item.displayName.ToUpper(), 54, TextAlignmentOptions.Center, Color.white);
        name.fontStyle = FontStyles.Bold;
        Glow(name, Ink);
        Place(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(760f, 70f), new Vector2(0.5f, 0.5f));

        TextMeshProUGUI tag = MakeText(card.transform, rarity, 24, TextAlignmentOptions.Center, rc);
        tag.fontStyle = FontStyles.Bold;
        tag.characterSpacing = 8f;
        Place(tag.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 206f), new Vector2(700f, 30f), new Vector2(0.5f, 0.5f));

        TextMeshProUGUI desc = MakeText(card.transform, item.description, 26, TextAlignmentOptions.Center, new Color(0.75f, 0.85f, 1f));
        desc.enableWordWrapping = true;
        Place(desc.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 162f), new Vector2(680f, 60f), new Vector2(0.5f, 0.5f));

        GameObject actions = new GameObject("Actions", typeof(RectTransform));
        actions.transform.SetParent(card.transform, false);
        popupActions = (RectTransform)actions.transform;
        Place(popupActions, new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(760f, 90f), new Vector2(0.5f, 0.5f));
        BuildPopupActions();

        PopupFx fx = popup.AddComponent<PopupFx>();
        fx.card = popupCard;
        fx.group = cg;
        fx.rays = rays.rectTransform;
        fx.art = ai.rectTransform;
        fx.sparkles = sparkles;
    }

    void BuildPopupActions()
    {
        if (popupActions == null || popupItem == null) return;
        for (int i = popupActions.childCount - 1; i >= 0; i--) Destroy(popupActions.GetChild(i).gameObject);

        ShopItem item = popupItem;
        CosmeticManager cos = CosmeticManager.Instance;
        CurrencyManager cm = CurrencyManager.Instance;
        bool consumable = item.category == ShopCategory.Item;
        bool owned = !consumable && cos != null && cos.IsOwned(item);
        bool equipped = !consumable && cos != null && cos.IsEquipped(item);
        bool afford = cm == null || cm.CanAfford(item.currency, item.price);

        bool hero = item.category == ShopCategory.Character;
        Button cancel = Pill(popupActions, "CLOSE", new Color(0.25f, 0.27f, 0.4f), new Color(0.6f, 0.65f, 0.9f), 30, ClosePopup);
        Place((RectTransform)cancel.transform, new Vector2(0.5f, 0.5f), new Vector2(hero ? -265f : -170f, 0f), new Vector2(hero ? 200f : 260f, 84f), new Vector2(0.5f, 0.5f));
        if (hero)
        {
            Button preview = Pill(popupActions, "PREVIEW", new Color(0.55f, 0.2f, 0.75f), new Color(0.9f, 0.6f, 1f), 30, () => ShowHero(item, false));
            Place((RectTransform)preview.transform, new Vector2(0.5f, 0.5f), new Vector2(-35f, 0f), new Vector2(230f, 84f), new Vector2(0.5f, 0.5f));
        }

        Button main;
        if (equipped)
        {
            main = Pill(popupActions, "EQUIPPED", new Color(0.16f, 0.55f, 0.25f), new Color(0.55f, 1f, 0.5f), 30, null);
            main.interactable = false;
        }
        else if (owned)
            main = Pill(popupActions, "EQUIP", new Color(0.05f, 0.35f, 0.6f), Cyan, 32, () => { cos.Equip(item); BuildPopupActions(); });
        else
            main = PricePill(popupActions, item, afford);
        Place((RectTransform)main.transform, new Vector2(0.5f, 0.5f), new Vector2(hero ? 220f : 150f, 0f), new Vector2(hero ? 260f : 300f, 84f), new Vector2(0.5f, 0.5f));
    }

    void ClosePopup()
    {
        if (popup != null) Destroy(popup);
        popup = null;
        popupItem = null;
        popupActions = null;
    }
}

public class FeaturedCarousel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public class Page
    {
        public RectTransform rect, cta, sweep;
        public RawImage art;
        public RawImage[] ghosts;
    }

    public RectTransform view, prev, next;
    public readonly List<Page> pages = new List<Page>();
    public readonly List<RectTransform> dots = new List<RectTransform>();
    public readonly List<RectTransform> embers = new List<RectTransform>();
    public float interval = 5f;

    int index;
    float pos, lastPos, timer;
    bool hovered;
    float[] emberLife;
    Vector2[] emberVel;

    public void OnPointerEnter(PointerEventData e) { hovered = true; }
    public void OnPointerExit(PointerEventData e) { hovered = false; }

    public void Step(int dir)
    {
        if (pages.Count == 0) return;
        index += dir;
        timer = 0f;
    }

    void OnEnable()
    {
        timer = 0f;
    }

    void Update()
    {
        if (pages.Count == 0 || view == null) return;
        float dt = Time.unscaledDeltaTime;
        float w = view.rect.width;
        float h = view.rect.height;

        if (!hovered && pages.Count > 1)
        {
            timer += dt;
            if (timer >= interval) Step(1);
        }

        lastPos = pos;
        pos = Mathf.Lerp(pos, index, 1f - Mathf.Exp(-dt * 7f));
        if (Mathf.Abs(pos - index) < 0.0005f) pos = index;
        float vel = dt > 0f ? (pos - lastPos) / dt : 0f;
        float blur = Mathf.Clamp01(Mathf.Abs(vel) * 0.6f);
        int n = pages.Count;
        float t = Time.unscaledTime;

        for (int i = 0; i < n; i++)
        {
            Page p = pages[i];
            float rel = Mathf.Repeat(i - pos + n * 0.5f, n) - n * 0.5f;
            p.rect.anchoredPosition = new Vector2(rel * w, 0f);
            bool visible = Mathf.Abs(rel) < 1.05f;
            if (p.rect.gameObject.activeSelf != visible) p.rect.gameObject.SetActive(visible);
            if (!visible) continue;

            float zoom = 1f - 0.07f * (0.5f + 0.5f * Mathf.Sin(t * 0.18f + i * 2f));
            float pan = 0.02f * Mathf.Sin(t * 0.11f + i);
            Rect uv = new Rect((1f - zoom) * 0.5f + pan, (1f - zoom) * 0.5f, zoom, zoom);
            p.art.uvRect = uv;
            for (int g = 0; g < p.ghosts.Length; g++)
            {
                RawImage gh = p.ghosts[g];
                gh.uvRect = uv;
                gh.rectTransform.anchoredPosition = new Vector2(-Mathf.Sign(vel) * blur * 45f * (g + 1), 0f);
                gh.color = new Color(1f, 1f, 1f, blur * (g == 0 ? 0.45f : 0.25f));
            }

            float cycle = Mathf.Repeat(t * 0.35f + i * 0.33f, 1f);
            p.sweep.anchoredPosition = new Vector2(Mathf.Lerp(-200f, w + 200f, cycle), 0f);
            p.sweep.sizeDelta = new Vector2(160f, h * 1.6f);
            p.cta.localScale = Vector3.one * (1f + 0.045f * Mathf.Sin(t * 4f + i));
        }

        int cur = ((Mathf.RoundToInt(pos) % n) + n) % n;
        for (int i = 0; i < dots.Count; i++)
        {
            bool on = i == cur;
            RectTransform d = dots[i];
            Vector2 size = Vector2.Lerp(d.sizeDelta, on ? new Vector2(34f, 12f) : new Vector2(12f, 12f), 1f - Mathf.Exp(-dt * 12f));
            d.sizeDelta = size;
            float x = 0f;
            for (int k = dots.Count - 1; k > i; k--) x -= dots[k].sizeDelta.x + 10f;
            d.anchorMin = d.anchorMax = new Vector2(1f, 0.5f);
            d.pivot = new Vector2(1f, 0.5f);
            d.anchoredPosition = new Vector2(x, 0f);
            d.GetComponent<UnityEngine.UI.Image>().color = on ? new Color(1f, 0.8f, 0.35f) : new Color(1f, 1f, 1f, 0.45f);
        }

        if (emberLife == null || emberLife.Length != embers.Count)
        {
            emberLife = new float[embers.Count];
            emberVel = new Vector2[embers.Count];
            for (int i = 0; i < embers.Count; i++) emberLife[i] = Random.value;
        }
        for (int i = 0; i < embers.Count; i++)
        {
            RectTransform e = embers[i];
            emberLife[i] -= dt * 0.35f;
            if (emberLife[i] <= 0f)
            {
                emberLife[i] = 1f;
                e.anchoredPosition = new Vector2(Random.Range(0f, w), Random.Range(-10f, h * 0.3f));
                emberVel[i] = new Vector2(Random.Range(-12f, 12f), Random.Range(25f, 70f));
                e.sizeDelta = Vector2.one * Random.Range(5f, 12f);
            }
            e.anchoredPosition += emberVel[i] * dt;
            float a = Mathf.Sin(emberLife[i] * Mathf.PI) * 0.85f;
            e.GetComponent<UnityEngine.UI.Image>().color = new Color(1f, 0.65f, 0.25f, a);
        }
    }
}

public class PopupFx : MonoBehaviour
{
    public RectTransform card, rays, art;
    public CanvasGroup group;
    public List<RectTransform> sparkles;
    float age;
    float[] phase;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        age += dt;
        float k = Mathf.Clamp01(age / 0.35f);
        float s = k < 1f ? Mathf.Lerp(0.6f, 1f, 1f - Mathf.Pow(1f - k, 3f)) + Mathf.Sin(k * Mathf.PI) * 0.06f : 1f;
        if (card != null) card.localScale = Vector3.one * s;
        if (group != null) group.alpha = Mathf.Clamp01(age / 0.2f);
        if (rays != null)
        {
            rays.localRotation = Quaternion.Euler(0f, 0f, -age * 18f);
            rays.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(age * 2.5f));
        }
        if (art != null) art.anchoredPosition = new Vector2(0f, -250f + Mathf.Sin(age * 2f) * 8f);
        if (sparkles == null) return;
        if (phase == null || phase.Length != sparkles.Count)
        {
            phase = new float[sparkles.Count];
            for (int i = 0; i < phase.Length; i++) phase[i] = Random.value * 6f;
        }
        for (int i = 0; i < sparkles.Count; i++)
        {
            float a = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(age * 2.2f + phase[i])), 6f);
            sparkles[i].localScale = Vector3.one * (0.4f + a);
            sparkles[i].GetComponent<UnityEngine.UI.Image>().color = new Color(1f, 0.95f, 0.75f, a);
        }
    }
}
