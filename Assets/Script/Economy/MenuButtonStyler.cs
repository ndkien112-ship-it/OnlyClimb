using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Thay nền các nút có sẵn của Main menu (START / SETTINGS / QUIT) bằng shader viền vàng bo góc,
/// mỗi nút một tông màu. Chỉ đổi giao diện, không đổi chức năng (OnClick giữ nguyên).
/// </summary>
public static class MenuButtonStyler
{
    private struct Palette
    {
        public Color dark, mid, hot, borderLight, borderDark;
        public Palette(Color dark, Color mid, Color hot, Color borderLight, Color borderDark)
        {
            this.dark = dark; this.mid = mid; this.hot = hot;
            this.borderLight = borderLight; this.borderDark = borderDark;
        }
    }

    // START: dung nham cam đỏ (giống nút Shop)
    private static readonly Palette Play = new Palette(
        new Color(0.22f, 0.03f, 0.03f), new Color(0.86f, 0.20f, 0.05f), new Color(1.00f, 0.72f, 0.12f),
        new Color(1.00f, 0.90f, 0.40f), new Color(0.62f, 0.25f, 0.04f));

    // SETTINGS: thép bạc, trung tính
    private static readonly Palette Settings = new Palette(
        new Color(0.07f, 0.09f, 0.13f), new Color(0.34f, 0.41f, 0.53f), new Color(0.80f, 0.88f, 0.98f),
        new Color(0.96f, 0.98f, 1.00f), new Color(0.32f, 0.38f, 0.48f));

    // QUIT: đá núi lửa đen với vệt than hồng
    private static readonly Palette Quit = new Palette(
        new Color(0.04f, 0.03f, 0.05f), new Color(0.20f, 0.16f, 0.22f), new Color(0.90f, 0.24f, 0.16f),
        new Color(1.00f, 0.55f, 0.42f), new Color(0.36f, 0.07f, 0.07f));

    // SHOP: ngọc lục bảo, viền vàng
    private static readonly Palette Shop = new Palette(
        new Color(0.02f, 0.14f, 0.07f), new Color(0.07f, 0.56f, 0.27f), new Color(0.62f, 1.00f, 0.42f),
        new Color(1.00f, 0.92f, 0.45f), new Color(0.50f, 0.38f, 0.05f));

    // DAILY: thạch anh tím, viền vàng
    private static readonly Palette Daily = new Palette(
        new Color(0.12f, 0.03f, 0.22f), new Color(0.55f, 0.18f, 0.86f), new Color(1.00f, 0.56f, 0.96f),
        new Color(1.00f, 0.92f, 0.45f), new Color(0.50f, 0.38f, 0.05f));

    // QUESTS: lam ngọc, viền vàng
    private static readonly Palette Quests = new Palette(
        new Color(0.02f, 0.07f, 0.24f), new Color(0.10f, 0.42f, 0.95f), new Color(0.45f, 0.92f, 1.00f),
        new Color(1.00f, 0.92f, 0.45f), new Color(0.50f, 0.38f, 0.05f));

    // Tô màu cho một material của shader nút theo loại nút
    public static void Tint(Material mat, string kind)
    {
        if (mat == null) return;
        Palette pal = Play;
        switch (kind)
        {
            case "settings": pal = Settings; break;
            case "quit": pal = Quit; break;
            case "shop": pal = Shop; break;
            case "daily": pal = Daily; break;
            case "quests": pal = Quests; break;
        }
        mat.SetColor("_ColDark", pal.dark);
        mat.SetColor("_ColMid", pal.mid);
        mat.SetColor("_ColHot", pal.hot);
        mat.SetColor("_BorderLight", pal.borderLight);
        mat.SetColor("_BorderDark", pal.borderDark);
    }

    public static void Apply(Shader shader)
    {
        if (shader == null) return;

        Button[] buttons = Object.FindObjectsOfType<Button>(true);
        foreach (Button b in buttons)
        {
            if (b.GetComponentInParent<ShopUI>() != null) continue; // nút của shop có style riêng
            if (b.GetComponent<ShopButtonFX>() != null) continue;   // đã được style rồi
            if (b.GetComponent<ShopHover>() != null) continue;
            if (b.gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) continue;

            Image img = b.targetGraphic as Image;
            if (img == null) img = b.GetComponent<Image>();
            if (img == null) continue;

            Style(b, img, shader);
        }
    }

    private static void Style(Button b, Image img, Shader shader)
    {
        TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
        string key = (b.name + " " + (label != null ? label.text : "")).ToLowerInvariant();

        Palette pal = Play;
        string kind = "play";
        if (key.Contains("quit") || key.Contains("exit")) { pal = Quit; kind = "quit"; }
        else if (key.Contains("setting")) { pal = Settings; kind = "settings"; }

        RectTransform rt = img.rectTransform;
        float aspect = rt.rect.height > 1f ? rt.rect.width / rt.rect.height : 2.5f;

        Material mat = new Material(shader);
        mat.SetFloat("_Mode", 0f);
        mat.SetFloat("_Aspect", aspect);
        mat.SetFloat("_Radius", 0.3f);
        mat.SetFloat("_BorderWidth", 0.07f);
        mat.SetColor("_ColDark", pal.dark);
        mat.SetColor("_ColMid", pal.mid);
        mat.SetColor("_ColHot", pal.hot);
        mat.SetColor("_BorderLight", pal.borderLight);
        mat.SetColor("_BorderDark", pal.borderDark);

        // Bỏ sprite đá cũ: shader tự vẽ toàn bộ khung
        img.sprite = null;
        img.type = Image.Type.Simple;
        img.material = mat;
        img.color = Color.white;

        b.transition = Selectable.Transition.None; // hiệu ứng hover do ShopButtonFX lo

        if (img.GetComponent<Shadow>() == null)
        {
            Shadow shadow = img.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
            shadow.effectDistance = new Vector2(0f, -6f);
        }

        // Gắn chức năng cho nút (START đã có sẵn nên không đụng vào)
        if (kind == "quit")
        {
            b.onClick.AddListener(MenuActions.Quit);
        }
        else if (kind == "settings")
        {
            b.onClick.AddListener(() =>
            {
                if (SettingsUI.Instance != null) SettingsUI.Instance.Open();
            });
        }

        ShopButtonFX fx = b.gameObject.AddComponent<ShopButtonFX>();
        fx.idleAmount = 0.008f; // nút lớn nên "thở" nhẹ thôi
        fx.Init(mat);
    }
}
