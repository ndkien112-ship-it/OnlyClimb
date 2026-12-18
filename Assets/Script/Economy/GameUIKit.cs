using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public static class GameUIKit
{
    public static readonly Color Cyan = new Color(0.3f, 0.92f, 1f);
    public static readonly Color Navy = new Color(0.08f, 0.12f, 0.32f);
    public static readonly Color Ink = new Color(0.03f, 0.04f, 0.12f);
    public static readonly Color Soft = new Color(0.68f, 0.82f, 1f);
    public static readonly Color Muted = new Color(0.62f, 0.7f, 0.9f);
    public static readonly Color Edge = new Color(0.3f, 0.5f, 1f, 0.75f);
    public static readonly Color RowFill = new Color(0.11f, 0.18f, 0.45f, 0.95f);
    public static readonly Color Green = new Color(0.22f, 0.72f, 0.25f);
    public static readonly Color GreenEdge = new Color(0.7f, 1f, 0.45f);

    static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    static TMP_FontAsset font;

    public static TMP_FontAsset Font
    {
        get
        {
            if (font == null)
                foreach (TMP_FontAsset f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                    if (f.name.ToLower().Contains("matcha")) { font = f; break; }
            return font;
        }
    }

    public static void ApplyFont(GameObject root)
    {
        if (Font == null) return;
        foreach (TextMeshProUGUI t in root.GetComponentsInChildren<TextMeshProUGUI>(true)) t.font = font;
    }

    public static Sprite Frame(int radius, Color fill, Color border, int borderWidth, int glow, Color glowColor)
    {
        string k = radius + "_" + borderWidth + "_" + glow + ColorUtility.ToHtmlStringRGBA(fill) + ColorUtility.ToHtmlStringRGBA(border) + ColorUtility.ToHtmlStringRGBA(glowColor);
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
                Color c = d <= -borderWidth ? fill : d <= 0f ? border : Color.clear;
                if (borderWidth > 0 && d > -borderWidth && d <= -borderWidth + 1f) c = Color.Lerp(border, fill, Mathf.Clamp01(-borderWidth + 0.5f - d));
                Color o = c;
                o.a = c.a * Mathf.Clamp01(0.5f - d);
                if (glow > 0 && d > 0f)
                {
                    float ga = Mathf.Pow(Mathf.Clamp01(1f - d / glow), 2f) * 0.55f * glowColor.a;
                    float na = o.a + ga * (1f - o.a);
                    o = na > 0f ? new Color((o.r * o.a + glowColor.r * ga * (1f - o.a)) / na, (o.g * o.a + glowColor.g * ga * (1f - o.a)) / na, (o.b * o.a + glowColor.b * ga * (1f - o.a)) / na, na) : Color.clear;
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

    public static Texture2D Gradient(Color top, Color bottom)
    {
        Texture2D t = new Texture2D(1, 64, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < 64; i++) t.SetPixel(0, i, Color.Lerp(bottom, top, i / 63f));
        t.Apply();
        return t;
    }

    public static GameObject MakeImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return go;
    }

    public static GameObject Sliced(Transform parent, string name, Sprite sprite)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image im = go.GetComponent<Image>();
        im.sprite = sprite;
        im.type = Image.Type.Sliced;
        return go;
    }

    public static TextMeshProUGUI Text(Transform parent, string text, float size, TextAlignmentOptions align, Color color, bool bold = false)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        if (Font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        if (bold) t.fontStyle = FontStyles.Bold;
        return t;
    }

    public static void Glow(TextMeshProUGUI t, Color c)
    {
        t.outlineWidth = 0.2f;
        t.outlineColor = c;
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    public static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    public static Button Pill(Transform parent, string label, Color fill, Color edge, float size, UnityAction onClick)
    {
        GameObject go = Sliced(parent, "Btn_" + label, Frame(26, fill, edge, 4, 10, edge));
        Button b = go.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        if (onClick != null) b.onClick.AddListener(onClick);
        go.AddComponent<ShopHover>();

        GameObject hi = Sliced(go.transform, "Hi", Frame(16, new Color(1f, 1f, 1f, 0.16f), new Color(1f, 1f, 1f, 0f), 0, 0, Color.clear));
        RectTransform hr = (RectTransform)hi.transform;
        hr.anchorMin = new Vector2(0f, 0.5f);
        hr.anchorMax = new Vector2(1f, 1f);
        hr.offsetMin = new Vector2(14f, 0f);
        hr.offsetMax = new Vector2(-14f, -9f);
        hi.GetComponent<Image>().raycastTarget = false;

        PillLabel(go.transform, label, size, Color.Lerp(fill, Color.black, 0.6f), null);
        return b;
    }

    public static TextMeshProUGUI PillLabel(Transform btn, string label, float size, Color outline, TMP_FontAsset fontOverride)
    {
        string main = label;
        bool arrow = label.Length > 1 && label.EndsWith(">");
        if (arrow) main = label.Substring(0, label.Length - 1).TrimEnd();
        bool tiny = main.Length <= 2;
        float side = tiny ? 12f : 30f;
        float arrowW = arrow ? size * 0.9f : 0f;

        TextMeshProUGUI t = Text(btn, main, size, TextAlignmentOptions.Center, Color.white, true);
        if (fontOverride != null) t.font = fontOverride;
        Glow(t, outline);
        t.enableAutoSizing = true;
        t.fontSizeMax = size;
        t.fontSizeMin = Mathf.Max(10f, size * 0.45f);
        t.overflowMode = TextOverflowModes.Overflow;
        t.margin = Vector4.zero;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(side, 4f);
        rt.offsetMax = new Vector2(-(side + arrowW), -4f);

        if (arrow)
        {
            TextMeshProUGUI a = Text(btn, ">", size * 0.85f, TextAlignmentOptions.Center, Color.white, true);
            if (fontOverride != null) a.font = fontOverride;
            Glow(a, outline);
            a.name = "Arrow";
            RectTransform ar = a.rectTransform;
            ar.anchorMin = new Vector2(1f, 0f);
            ar.anchorMax = new Vector2(1f, 1f);
            ar.pivot = new Vector2(1f, 0.5f);
            ar.sizeDelta = new Vector2(arrowW, -8f);
            ar.anchoredPosition = new Vector2(-side + 6f, 0f);
        }
        return t;
    }

    public static GameObject Panel(Transform parent, string name, Vector2 size)
    {
        GameObject panel = Sliced(parent, name, Frame(30, Navy, Cyan, 5, 16, Cyan));
        RectTransform prt = (RectTransform)panel.transform;
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
        prt.sizeDelta = size;

        GameObject sheen = new GameObject("Sheen", typeof(RectTransform), typeof(RawImage));
        sheen.transform.SetParent(panel.transform, false);
        RawImage sr = sheen.GetComponent<RawImage>();
        sr.texture = Gradient(new Color(0.25f, 0.4f, 0.9f, 0.35f), new Color(0.02f, 0.04f, 0.15f, 0.5f));
        sr.raycastTarget = false;
        Stretch((RectTransform)sheen.transform, 26f);

        for (int i = 0; i < 4; i++)
        {
            bool r = i % 2 == 1, top = i < 2;
            GameObject clamp = Sliced(panel.transform, "Clamp", Frame(10, new Color(0.62f, 0.66f, 0.78f), new Color(0.2f, 0.22f, 0.32f), 3, 0, Color.clear));
            Place((RectTransform)clamp.transform, new Vector2(r ? 1f : 0f, top ? 1f : 0f), new Vector2(r ? -6f : 6f, top ? -70f : 70f), new Vector2(36f, 96f), new Vector2(0.5f, 0.5f));
            for (int g = 0; g < 3; g++)
            {
                GameObject groove = MakeImage(clamp.transform, "Groove", new Color(0.25f, 0.27f, 0.36f));
                Place((RectTransform)groove.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -14f + g * 14f), new Vector2(18f, 4f), new Vector2(0.5f, 0.5f));
            }
        }
        return panel;
    }
}
