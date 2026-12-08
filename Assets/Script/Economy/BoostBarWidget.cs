using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Thẻ đếm giờ Speed Boost ở giữa dưới màn hình (dựng bằng code, không cần sprite có sẵn):
///  - Thẻ kính bo tròn, viền phát sáng.
///  - Huy hiệu tròn bên trái có tia chớp, nhịp đập nhẹ.
///  - Thanh năng lượng có vệt sáng chạy + đốm sáng ở đầu thanh.
///  - Số giây lớn bên phải.
///  - Màu đổi dần cyan -> cam -> đỏ, nhấp nháy khi còn dưới 3 giây.
///  - Hiện lên bằng hiệu ứng bật nảy, nhặt thêm nước thì "bùng" lên một nhịp, hết giờ thì mờ dần.
/// Mọi sprite (hình tròn, tia chớp, quầng sáng) được vẽ thẳng bằng code lúc khởi động.
/// </summary>
public class BoostBarWidget
{
    private const float CardW = 560f;
    private const float CardH = 100f;
    private const float BadgeD = 120f;
    private const float TextLeft = 118f;
    private const float TextRight = 34f;
    private const float TrackH = 24f;
    private const float TrackW = CardW - TextLeft - TextRight; // 408

    private static readonly Color Cyan = new Color(0.25f, 0.92f, 1.00f);
    private static readonly Color Orange = new Color(1.00f, 0.62f, 0.12f);
    private static readonly Color Red = new Color(1.00f, 0.27f, 0.22f);

    // Sprite dùng chung (vẽ một lần)
    private static Sprite circleSprite, glowSprite, sweepSprite, boltSprite;

    private readonly TMP_FontAsset font;

    private RectTransform root, maskRt, sweepRt, sparkRt, boltRt, valueRt;
    private CanvasGroup group;
    private Image border, ring, glow, fillImg, sparkImg;
    private TextMeshProUGUI label, value;

    private float total = 1f, lastLeft, alpha, appear, pop, shownPct;
    private int lastTenths = -1;
    private Color curColor = Cyan;

    public BoostBarWidget(Transform parent, TMP_FontAsset font)
    {
        this.font = font;
        BuildSprites();
        Build(parent);
        root.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------
    //  Dựng giao diện
    // ------------------------------------------------------------------

    private void Build(Transform parent)
    {
        GameObject go = new GameObject("Boost_Root", typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(parent, false);
        root = (RectTransform)go.transform;
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(CardW, CardH);
        root.anchoredPosition = new Vector2(9f, 40f + CardH * 0.5f); // lệch 9px vì huy hiệu nhô ra bên trái
        group = go.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        // Bóng đổ
        Image shadow = MakeImage("Shadow", root, circleSprite, new Color(0f, 0f, 0f, 0.38f));
        Stretch(shadow.rectTransform, new Vector2(-4f, -12f), new Vector2(4f, -4f));
        Capsule(shadow, CardH + 8f);

        // Viền sáng + nền kính tối
        border = MakeImage("Border", root, circleSprite, Cyan);
        Stretch(border.rectTransform, Vector2.zero, Vector2.zero);
        Capsule(border, CardH);

        Image inner = MakeImage("Inner", root, circleSprite, new Color(0.03f, 0.06f, 0.12f, 0.94f));
        Stretch(inner.rectTransform, new Vector2(4f, 4f), new Vector2(-4f, -4f));
        Capsule(inner, CardH - 8f);

        // Vệt bóng kính ở nửa trên thẻ
        Image sheen = MakeImage("Sheen", root, circleSprite, new Color(1f, 1f, 1f, 0.07f));
        RectTransform sr = sheen.rectTransform;
        sr.anchorMin = new Vector2(0f, 0.5f);
        sr.anchorMax = new Vector2(1f, 1f);
        sr.offsetMin = new Vector2(TextLeft - 8f, 0f);
        sr.offsetMax = new Vector2(-18f, -7f);
        Capsule(sheen, CardH * 0.5f - 7f);

        BuildBadge();
        BuildTexts();
        BuildBar();
    }

    private void BuildBadge()
    {
        GameObject bg = new GameObject("Badge", typeof(RectTransform));
        bg.transform.SetParent(root, false);
        RectTransform badge = (RectTransform)bg.transform;
        badge.anchorMin = badge.anchorMax = new Vector2(0f, 0.5f);
        badge.pivot = new Vector2(0.5f, 0.5f);
        badge.sizeDelta = new Vector2(BadgeD, BadgeD);
        badge.anchoredPosition = new Vector2(42f, 0f);

        glow = MakeImage("Glow", badge, glowSprite, new Color(Cyan.r, Cyan.g, Cyan.b, 0.3f));
        Center(glow.rectTransform, 210f);

        ring = MakeImage("Ring", badge, circleSprite, Cyan);
        Center(ring.rectTransform, BadgeD);

        Image disc = MakeImage("Disc", badge, circleSprite, new Color(0.04f, 0.09f, 0.20f, 1f));
        Center(disc.rectTransform, BadgeD - 14f);

        Image disc2 = MakeImage("DiscGloss", badge, glowSprite, new Color(0.25f, 0.55f, 1f, 0.45f));
        Center(disc2.rectTransform, BadgeD - 14f);

        Image bolt = MakeImage("Bolt", badge, boltSprite, new Color(1f, 0.93f, 0.35f));
        Center(bolt.rectTransform, 70f);
        boltRt = bolt.rectTransform;
    }

    private void BuildTexts()
    {
        label = MakeText("Boost_Label", root, 24f, TextAlignmentOptions.MidlineLeft, 6f);
        label.text = "SPEED BOOST";
        SetTextBand(label.rectTransform);

        value = MakeText("Boost_Value", root, 38f, TextAlignmentOptions.MidlineRight, 0f);
        value.text = "0.0<size=65%>s</size>";
        valueRt = value.rectTransform;

        // Ô chữ hẹp, neo sát mép phải và phóng to từ mép phải (không đổi pivot sau khi căn nên không bị lệch)
        valueRt.anchorMin = new Vector2(1f, 0.5f);
        valueRt.anchorMax = new Vector2(1f, 1f);
        valueRt.pivot = new Vector2(1f, 0.5f);
        valueRt.sizeDelta = new Vector2(170f, -9f);
        valueRt.anchoredPosition = new Vector2(-TextRight, -4.5f);
    }

    private static void SetTextBand(RectTransform rt)
    {
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.offsetMin = new Vector2(TextLeft, 0f);
        rt.offsetMax = new Vector2(-TextRight, -9f);
    }

    private void BuildBar()
    {
        // Viền ngoài của rãnh
        Image edge = MakeImage("Track_Edge", root, circleSprite, new Color(Cyan.r, Cyan.g, Cyan.b, 0.35f));
        RectTransform er = edge.rectTransform;
        er.anchorMin = new Vector2(0f, 0f);
        er.anchorMax = new Vector2(1f, 0f);
        er.offsetMin = new Vector2(TextLeft - 2f, 18f);
        er.offsetMax = new Vector2(-TextRight + 2f, 18f + TrackH + 4f);
        Capsule(edge, TrackH + 4f);

        // Rãnh tối
        Image track = MakeImage("Track", root, circleSprite, new Color(0.01f, 0.03f, 0.07f, 0.96f));
        RectTransform tr = track.rectTransform;
        tr.anchorMin = new Vector2(0f, 0f);
        tr.anchorMax = new Vector2(1f, 0f);
        tr.offsetMin = new Vector2(TextLeft, 20f);
        tr.offsetMax = new Vector2(-TextRight, 20f + TrackH);
        Capsule(track, TrackH);

        // Vùng cắt: thu hẹp bề ngang để thanh "cạn" dần
        GameObject mg = new GameObject("Bar_Mask", typeof(RectTransform), typeof(RectMask2D));
        mg.transform.SetParent(track.transform, false);
        maskRt = (RectTransform)mg.transform;
        maskRt.anchorMin = Vector2.zero;
        maskRt.anchorMax = Vector2.one;
        maskRt.offsetMin = maskRt.offsetMax = Vector2.zero;

        // Thanh năng lượng (luôn rộng bằng cả rãnh, bị mask cắt bớt)
        fillImg = MakeImage("Bar_Fill", maskRt, circleSprite, Cyan);
        RectTransform fr = fillImg.rectTransform;
        fr.anchorMin = new Vector2(0f, 0f);
        fr.anchorMax = new Vector2(0f, 1f);
        fr.pivot = new Vector2(0f, 0.5f);
        fr.sizeDelta = new Vector2(TrackW, 0f);
        fr.anchoredPosition = Vector2.zero;
        Capsule(fillImg, TrackH);

        // Vệt bóng trên thanh
        Image gloss = MakeImage("Bar_Gloss", fr, circleSprite, new Color(1f, 1f, 1f, 0.30f));
        RectTransform gr = gloss.rectTransform;
        gr.anchorMin = new Vector2(0f, 0.5f);
        gr.anchorMax = new Vector2(1f, 1f);
        gr.offsetMin = new Vector2(8f, 0f);
        gr.offsetMax = new Vector2(-8f, -2f);
        Capsule(gloss, TrackH * 0.5f - 2f);

        // Vệt sáng chạy ngang
        Image sweep = MakeImage("Bar_Sweep", fr, sweepSprite, new Color(1f, 1f, 1f, 0.6f));
        sweepRt = sweep.rectTransform;
        sweepRt.anchorMin = sweepRt.anchorMax = new Vector2(0f, 0.5f);
        sweepRt.pivot = new Vector2(0.5f, 0.5f);
        sweepRt.sizeDelta = new Vector2(120f, TrackH);

        // Đốm sáng ở đầu thanh (nằm ngoài mask để không bị cắt)
        sparkImg = MakeImage("Bar_Spark", track.transform, glowSprite, Color.white);
        sparkRt = sparkImg.rectTransform;
        sparkRt.anchorMin = sparkRt.anchorMax = new Vector2(0f, 0.5f);
        sparkRt.pivot = new Vector2(0.5f, 0.5f);
        sparkRt.sizeDelta = new Vector2(46f, 46f);
    }

    // ------------------------------------------------------------------
    //  Cập nhật mỗi khung hình
    // ------------------------------------------------------------------

    public void Tick(PlayerController player, float dt)
    {
        bool boosted = player != null && player.IsSpeedBoosted;
        float left = boosted ? player.SpeedBoostTimeLeft : 0f;

        if (boosted)
        {
            if (left > lastLeft + 0.01f) // vừa nhặt hoặc làm mới -> nhớ tổng thời gian, bùng một nhịp
            {
                total = left;
                pop = 1f;
            }
            lastLeft = left;
        }

        alpha = Mathf.MoveTowards(alpha, boosted ? 1f : 0f, dt * (boosted ? 6f : 3.5f));
        if (alpha <= 0f)
        {
            if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
            appear = 0f;
            shownPct = 0f;
            lastLeft = 0f;
            lastTenths = -1;
            return;
        }
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);

        if (boosted) appear = Mathf.MoveTowards(appear, 1f, dt * 3.2f);
        pop = Mathf.MoveTowards(pop, 0f, dt * 3f);
        float t = Time.unscaledTime;

        float pct = Mathf.Clamp01(left / Mathf.Max(0.01f, total));
        shownPct = Mathf.Lerp(shownPct, pct, 1f - Mathf.Exp(-dt * 12f));

        if (boosted) curColor = ColorFor(left);
        Color c = curColor;

        bool urgent = boosted && left < 3f;
        float blink = urgent ? 0.5f + 0.5f * Mathf.Sin(t * (left < 1.5f ? 24f : 13f)) : 0f;

        // Thẻ: bật nảy khi hiện, bùng nhẹ khi nhặt thêm
        group.alpha = alpha;
        float s = EaseOutBack(appear) * (1f + 0.05f * pop);
        if (!boosted) s *= Mathf.Lerp(0.92f, 1f, alpha);
        root.localScale = Vector3.one * s;

        // Màu
        Color bc = Color.Lerp(c, Color.white, 0.25f * blink + 0.4f * pop);
        bc.a = 1f - 0.35f * blink;
        border.color = bc;
        ring.color = c;
        glow.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(0.22f + 0.12f * Mathf.Sin(t * 5f) + 0.25f * pop + 0.25f * blink));
        fillImg.color = c;
        label.color = Color.Lerp(c, Color.white, 0.55f);

        // Tia chớp đập nhịp
        float boltPulse = 1f + 0.07f * Mathf.Sin(t * (urgent ? 14f : 6f)) + 0.2f * pop;
        boltRt.localScale = Vector3.one * boltPulse;
        boltRt.localRotation = Quaternion.Euler(0f, 0f, 4f * Mathf.Sin(t * 3f));

        // Số giây
        int tenths = Mathf.CeilToInt(left * 10f);
        if (tenths != lastTenths)
        {
            lastTenths = tenths;
            value.text = (tenths / 10f).ToString("0.0") + "<size=65%>s</size>";
        }
        value.color = Color.Lerp(Color.white, c, blink);
        valueRt.localScale = Vector3.one * (1f + 0.08f * blink + 0.12f * pop);

        // Thanh năng lượng
        maskRt.anchorMax = new Vector2(shownPct, 1f);

        float u = Mathf.Repeat(t * (urgent ? 1.6f : 0.8f), 1f);
        sweepRt.anchoredPosition = new Vector2(Mathf.Lerp(-80f, TrackW + 80f, u), 0f);

        sparkRt.anchoredPosition = new Vector2(shownPct * TrackW, 0f);
        float sparkA = shownPct > 0.02f ? 0.55f + 0.35f * Mathf.Sin(t * 9f) : 0f;
        sparkImg.color = new Color(1f, 1f, 1f, Mathf.Clamp01(sparkA));
    }

    private static Color ColorFor(float left)
    {
        if (left > 4f) return Cyan;
        if (left > 2f) return Color.Lerp(Orange, Cyan, (left - 2f) / 2f);
        return Color.Lerp(Red, Orange, Mathf.Clamp01(left / 2f));
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float k = x - 1f;
        return 1f + c3 * k * k * k + c1 * k * k;
    }

    // ------------------------------------------------------------------
    //  Tiện ích dựng UI
    // ------------------------------------------------------------------

    private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Bo tròn thành hình viên thuốc: góc bo luôn bằng nửa chiều cao.</summary>
    private static void Capsule(Image img, float height)
    {
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 124f / Mathf.Max(1f, height);
    }

    private static void Stretch(RectTransform rt, Vector2 offMin, Vector2 offMax)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offMin;
        rt.offsetMax = offMax;
    }

    private static void Center(RectTransform rt, float size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = Vector2.zero;
    }

    private TextMeshProUGUI MakeText(string name, Transform parent, float size, TextAlignmentOptions align, float spacing)
    {
        // Tên object không chứa chữ Timer/Death để GameManagerUI không nhận nhầm
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        t.richText = true;
        t.characterSpacing = spacing;
        if (font != null) t.font = font;
        t.outlineWidth = 0.2f;
        t.outlineColor = new Color32(8, 16, 34, 255);
        return t;
    }

    // ------------------------------------------------------------------
    //  Vẽ sprite bằng code
    // ------------------------------------------------------------------

    private static Texture2D NewTexture(int w, int h)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }

    private static void BuildSprites()
    {
        if (circleSprite != null && glowSprite != null && sweepSprite != null && boltSprite != null) return;

        // --- Hình tròn (dùng cả để cắt 9 mảnh thành viên thuốc) ---
        const int n = 128;
        Texture2D circle = NewTexture(n, n);
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - n * 0.5f;
                float dy = y + 0.5f - n * 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(n * 0.5f - d);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        circle.SetPixels32(px);
        circle.Apply();
        circleSprite = Sprite.Create(circle, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
                                     SpriteMeshType.FullRect, new Vector4(62f, 62f, 62f, 62f));

        // --- Quầng sáng mềm ---
        Texture2D glowTex = NewTexture(n, n);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = x + 0.5f - n * 0.5f;
                float dy = y + 0.5f - n * 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / (n * 0.5f);
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        glowTex.SetPixels32(px);
        glowTex.Apply();
        glowSprite = Sprite.Create(glowTex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);

        // --- Vệt sáng chạy ngang (mờ hai đầu) ---
        const int sw = 64, sh = 4;
        Texture2D sweepTex = NewTexture(sw, sh);
        Color32[] sp = new Color32[sw * sh];
        for (int y = 0; y < sh; y++)
        {
            for (int x = 0; x < sw; x++)
            {
                float s = Mathf.Sin(Mathf.PI * (x + 0.5f) / sw);
                float a = s * s;
                sp[y * sw + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        sweepTex.SetPixels32(sp);
        sweepTex.Apply();
        sweepSprite = Sprite.Create(sweepTex, new Rect(0, 0, sw, sh), new Vector2(0.5f, 0.5f), 100f);

        // --- Tia chớp ---
        Vector2[] poly =
        {
            new Vector2(0.62f, 1.00f),
            new Vector2(0.20f, 0.46f),
            new Vector2(0.47f, 0.46f),
            new Vector2(0.36f, 0.00f),
            new Vector2(0.82f, 0.58f),
            new Vector2(0.54f, 0.58f),
        };
        for (int i = 0; i < poly.Length; i++) poly[i] = poly[i] * 0.9f + new Vector2(0.05f, 0.05f);

        Texture2D boltTex = NewTexture(n, n);
        const int ss = 3; // siêu lấy mẫu 3x3 để mép mượt
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                int hit = 0;
                for (int sy = 0; sy < ss; sy++)
                {
                    for (int sx = 0; sx < ss; sx++)
                    {
                        Vector2 p = new Vector2((x + (sx + 0.5f) / ss) / n, (y + (sy + 0.5f) / ss) / n);
                        if (InsidePolygon(poly, p)) hit++;
                    }
                }
                float a = hit / (float)(ss * ss);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        boltTex.SetPixels32(px);
        boltTex.Apply();
        boltSprite = Sprite.Create(boltTex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }

    private static bool InsidePolygon(Vector2[] poly, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            bool crosses = (poly[i].y > p.y) != (poly[j].y > p.y);
            if (crosses)
            {
                float xAt = (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x;
                if (p.x < xAt) inside = !inside;
            }
        }
        return inside;
    }
}
