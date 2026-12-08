using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class RewardsUI
{
    static readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();

    public static Sprite CardSprite(int radius, Color top, Color bottom, Color border, int bw)
    {
        string k = "card" + radius + bw + ColorUtility.ToHtmlStringRGBA(top) + ColorUtility.ToHtmlStringRGBA(bottom) + ColorUtility.ToHtmlStringRGBA(border);
        Sprite s;
        if (art.TryGetValue(k, out s) && s != null) return s;
        int w = radius * 2 + 8, h = 160;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - 1f - radius);
                float qy = Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - 1f - radius);
                float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                float v = y / (h - 1f);
                Color fill = Color.Lerp(bottom, top, v);
                if (v > 0.62f) fill = Color.Lerp(fill, Color.white, 0.12f);
                float inner = -d - bw;
                if (inner >= 0f && inner < 5f) fill = Color.Lerp(fill, Color.white, 0.18f * (1f - inner / 5f) * v);
                Color c = d <= -bw ? fill : border;
                if (bw > 0 && d > -bw && d <= -bw + 1f) c = Color.Lerp(border, fill, Mathf.Clamp01(-bw + 0.5f - d));
                c.a *= Mathf.Clamp01(0.5f - d);
                px[y * w + x] = c;
            }
        t.SetPixels(px);
        t.Apply();
        float b = radius + 4;
        s = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        art[k] = s;
        return s;
    }

    static Sprite Procedural(string key, int n, System.Func<float, float, float> alpha)
    {
        Sprite s;
        if (art.TryGetValue(key, out s) && s != null) return s;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(u, v)));
            }
        t.SetPixels(px);
        t.Apply(true);
        s = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        art[key] = s;
        return s;
    }

    public static Sprite GlowSprite
    {
        get
        {
            return Procedural("glow", 128, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float k = Mathf.Clamp01(1f - r);
                return k * k;
            });
        }
    }

    public static Sprite RaysSprite
    {
        get
        {
            return Procedural("rays", 256, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Atan2(v, u);
                float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 6f)), 6f);
                float fade = Mathf.Clamp01(1f - r) * Mathf.Clamp01(r * 4f);
                return ray * fade * 0.9f;
            });
        }
    }

    public static Sprite StarSprite
    {
        get
        {
            return Procedural("star", 64, (u, v) =>
            {
                float shape = Mathf.Sqrt(Mathf.Abs(u)) + Mathf.Sqrt(Mathf.Abs(v));
                float core = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v) * 2.2f);
                return Mathf.Clamp01((0.75f - shape) * 5f) + core * core;
            });
        }
    }

    static Image ArtImage(Transform parent, string name, Sprite sprite, Color color, float size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
        return img;
    }

    static void GoldTitle(TextMeshProUGUI t)
    {
        t.color = Color.white;
        t.enableVertexGradient = true;
        t.colorGradient = new VertexGradient(new Color(1f, 0.97f, 0.6f), new Color(1f, 0.97f, 0.6f), new Color(1f, 0.6f, 0.12f), new Color(1f, 0.6f, 0.12f));
        t.outlineWidth = 0.22f;
        t.outlineColor = new Color(0.35f, 0.12f, 0f);
    }
}
