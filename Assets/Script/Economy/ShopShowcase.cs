using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public partial class ShopUI
{
    private GameObject showcase;
    private HeroStage stage;
    private ShopItem showcaseItem;
    private RectTransform showcaseActions;

    public void ShowHero(ShopItem item, bool unlocked)
    {
        CloseShowcase();
        if (item == null) return;
        HeroStage s = HeroStage.Create(item, 900, 1100);
        if (s == null) return;
        stage = s;
        showcaseItem = item;

        Color rc;
        string rarity = Rarity(item, out rc);
        Color gold = new Color(1f, 0.8f, 0.3f);

        showcase = MakeImage(canvas.transform, "HeroShowcase", new Color(0.01f, 0.015f, 0.06f, 0.97f));
        Stretch((RectTransform)showcase.transform);
        showcase.transform.SetAsLastSibling();
        CanvasGroup group = showcase.AddComponent<CanvasGroup>();

        RawImage rays = NewRaw(showcase.transform, "Rays", RaysTexture());
        Place(rays.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1500f, 1500f), new Vector2(0.5f, 0.5f));
        rays.color = new Color(rc.r, rc.g, rc.b, 0.55f);

        GameObject halo = MakeImage(showcase.transform, "Halo", Color.white);
        Image hi = halo.GetComponent<Image>();
        hi.sprite = Frame("halo", 60, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f), 0, 60, Color.Lerp(rc, Color.white, 0.3f));
        hi.raycastTarget = false;
        hi.color = new Color(1f, 1f, 1f, 0.45f);
        Place(hi.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(560f, 760f), new Vector2(0.5f, 0.5f));

        RawImage view = NewRaw(showcase.transform, "Hero", stage.Texture);
        view.raycastTarget = true;
        Place(view.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(720f, 880f), new Vector2(0.5f, 0.5f));
        ShowcaseDrag drag = view.gameObject.AddComponent<ShowcaseDrag>();
        drag.stage = stage;

        TextMeshProUGUI head = MakeText(showcase.transform, unlocked ? "NEW HERO UNLOCKED!" : "HERO PREVIEW", unlocked ? 70 : 56, TextAlignmentOptions.Center, unlocked ? gold : Cyan);
        head.fontStyle = FontStyles.Bold;
        head.characterSpacing = 6f;
        Glow(head, Ink);
        Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(1600f, 100f), new Vector2(0.5f, 0.5f));

        TextMeshProUGUI name = MakeText(showcase.transform, item.displayName.ToUpper(), 96, TextAlignmentOptions.Center, Color.white);
        name.fontStyle = FontStyles.Bold;
        Glow(name, Color.Lerp(rc, Color.black, 0.55f));
        Place(name.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(1500f, 120f), new Vector2(0.5f, 0.5f));

        TextMeshProUGUI tag = MakeText(showcase.transform, rarity + "  HERO", 30, TextAlignmentOptions.Center, rc);
        tag.fontStyle = FontStyles.Bold;
        tag.characterSpacing = 12f;
        Place(tag.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 185f), new Vector2(900f, 40f), new Vector2(0.5f, 0.5f));

        TextMeshProUGUI action = MakeText(showcase.transform, "", 64, TextAlignmentOptions.Center, gold);
        action.fontStyle = FontStyles.Bold | FontStyles.Italic;
        Glow(action, new Color(0.4f, 0.15f, 0f));
        Place(action.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(380f, 300f), new Vector2(520f, 90f), new Vector2(0.5f, 0.5f));
        action.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 8f);

        TextMeshProUGUI hint = MakeText(showcase.transform, "DRAG TO SPIN", 24, TextAlignmentOptions.Center, new Color(0.6f, 0.7f, 0.95f, 0.8f));
        hint.characterSpacing = 10f;
        Place(hint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -400f), new Vector2(600f, 36f), new Vector2(0.5f, 0.5f));

        GameObject acts = new GameObject("Actions", typeof(RectTransform));
        acts.transform.SetParent(showcase.transform, false);
        showcaseActions = (RectTransform)acts.transform;
        Place(showcaseActions, new Vector2(0.5f, 0f), new Vector2(0f, 95f), new Vector2(760f, 90f), new Vector2(0.5f, 0.5f));
        BuildShowcaseActions();

        List<RectTransform> confetti = new List<RectTransform>();
        if (unlocked)
        {
            Color[] cols = { gold, Cyan, new Color(1f, 0.4f, 0.55f), new Color(0.5f, 1f, 0.45f), Color.white, rc };
            for (int i = 0; i < 70; i++)
            {
                GameObject c = MakeImage(showcase.transform, "Confetti", cols[i % cols.Length]);
                c.GetComponent<Image>().raycastTarget = false;
                RectTransform cr = (RectTransform)c.transform;
                cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 1f);
                cr.sizeDelta = new Vector2(Random.Range(10f, 18f), Random.Range(18f, 30f));
                cr.anchoredPosition = new Vector2(Random.Range(-950f, 950f), Random.Range(50f, 700f));
                confetti.Add(cr);
            }
            AudioManager.Get().Play("arrival_sting");
        }
        else AudioManager.Get().Play("menu_whoosh");

        ShowcaseFx fx = showcase.AddComponent<ShowcaseFx>();
        fx.group = group;
        fx.rays = rays.rectTransform;
        fx.view = view.rectTransform;
        fx.head = head.rectTransform;
        fx.title = name.rectTransform;
        fx.action = action;
        fx.confetti = confetti;

        stage.OnAction += (state, label) =>
        {
            if (fx != null) fx.Pop(label);
            if (state == "Jump" || state == "Leap") AudioManager.Get().Play("player_jump", 0.8f);
            else if (state == "Combo") AudioManager.Get().Play("punch_smack", 0.45f, 1.15f);
        };
    }

    private void BuildShowcaseActions()
    {
        if (showcaseActions == null || showcaseItem == null) return;
        for (int i = showcaseActions.childCount - 1; i >= 0; i--) Destroy(showcaseActions.GetChild(i).gameObject);

        ShopItem item = showcaseItem;
        CosmeticManager cos = CosmeticManager.Instance;
        CurrencyManager cm = CurrencyManager.Instance;
        bool owned = cos != null && cos.IsOwned(item);
        bool equipped = cos != null && cos.IsEquipped(item);
        bool afford = cm == null || cm.CanAfford(item.currency, item.price);

        Button back = Pill(showcaseActions, "BACK", new Color(0.25f, 0.27f, 0.4f), new Color(0.6f, 0.65f, 0.9f), 30, CloseShowcase);
        Place((RectTransform)back.transform, new Vector2(0.5f, 0.5f), new Vector2(-170f, 0f), new Vector2(260f, 84f), new Vector2(0.5f, 0.5f));

        Button main;
        if (equipped)
        {
            main = Pill(showcaseActions, "EQUIPPED", new Color(0.16f, 0.55f, 0.25f), new Color(0.55f, 1f, 0.5f), 30, null);
            main.interactable = false;
        }
        else if (owned)
            main = Pill(showcaseActions, "EQUIP", new Color(0.05f, 0.35f, 0.6f), Cyan, 32, () => { cos.Equip(item); BuildShowcaseActions(); BuildPopupActions(); Refresh(); });
        else
            main = PricePill(showcaseActions, item, afford);
        Place((RectTransform)main.transform, new Vector2(0.5f, 0.5f), new Vector2(150f, 0f), new Vector2(300f, 84f), new Vector2(0.5f, 0.5f));
    }

    private void CloseShowcase()
    {
        if (stage != null) Destroy(stage.gameObject);
        stage = null;
        if (showcase != null) Destroy(showcase);
        showcase = null;
        showcaseItem = null;
        showcaseActions = null;
    }

    private bool ShowcaseOpen { get { return showcase != null; } }
}

public class ShowcaseDrag : MonoBehaviour, IDragHandler
{
    public HeroStage stage;

    public void OnDrag(PointerEventData e)
    {
        if (stage != null) stage.Drag(e.delta.x);
    }
}

public class ShowcaseFx : MonoBehaviour
{
    public CanvasGroup group;
    public RectTransform rays, view, head, title;
    public TextMeshProUGUI action;
    public List<RectTransform> confetti;
    float age;
    float popAge = 10f;
    float[] fall, sway, spin;

    public void Pop(string label)
    {
        if (action == null) return;
        action.text = label;
        popAge = 0f;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        age += dt;
        if (group != null) group.alpha = Mathf.Clamp01(age / 0.25f);
        if (rays != null) rays.localRotation = Quaternion.Euler(0f, 0f, -age * 14f);

        float k = Mathf.Clamp01(age / 0.5f);
        float ease = 1f - Mathf.Pow(1f - k, 3f);
        if (view != null) view.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, ease);
        if (head != null) head.localScale = Vector3.one * (k < 1f ? Mathf.Lerp(1.6f, 1f, ease) : 1f + 0.03f * Mathf.Sin(age * 3f));
        if (title != null)
        {
            float nk = Mathf.Clamp01((age - 0.25f) / 0.4f);
            title.localScale = Vector3.one * (nk <= 0f ? 0f : Mathf.Lerp(1.5f, 1f, 1f - Mathf.Pow(1f - nk, 3f)));
        }

        if (action != null)
        {
            popAge += dt;
            float p = Mathf.Clamp01(popAge / 0.25f);
            float sc = popAge < 0.25f ? Mathf.Lerp(0.3f, 1.15f, p) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((popAge - 0.25f) / 0.15f));
            action.rectTransform.localScale = Vector3.one * sc;
            Color c = action.color;
            c.a = popAge < 1.1f ? 1f : Mathf.Clamp01(1f - (popAge - 1.1f) / 0.4f);
            action.color = c;
        }

        if (confetti == null || confetti.Count == 0) return;
        if (fall == null)
        {
            fall = new float[confetti.Count];
            sway = new float[confetti.Count];
            spin = new float[confetti.Count];
            for (int i = 0; i < fall.Length; i++)
            {
                fall[i] = Random.Range(220f, 420f);
                sway[i] = Random.value * 6f;
                spin[i] = Random.Range(-360f, 360f);
            }
        }
        for (int i = 0; i < confetti.Count; i++)
        {
            RectTransform r = confetti[i];
            if (r == null) continue;
            Vector2 pos = r.anchoredPosition;
            pos.y -= fall[i] * dt;
            pos.x += Mathf.Sin(age * 2f + sway[i]) * 60f * dt;
            if (pos.y < -1250f) pos.y = Random.Range(30f, 120f);
            r.anchoredPosition = pos;
            r.localRotation = Quaternion.Euler(Mathf.Sin(age * 3f + sway[i]) * 60f, 0f, age * spin[i]);
            Image im = r.GetComponent<Image>();
            Color c = im.color;
            c.a = Mathf.Clamp01(1f - (age - 5f) / 2f);
            im.color = c;
        }
    }
}
