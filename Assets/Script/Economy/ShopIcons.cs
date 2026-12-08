using System;
using System.Collections.Generic;
using UnityEngine;

public static class ShopIcons
{
    const int N = 128;
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    static Color[] px;
    static Sprite coin, gem;

    public static Sprite Coin { get { if (coin == null) coin = Build(PaintCoin); return coin; } }
    public static Sprite Gem { get { if (gem == null) gem = Build(PaintGem); return gem; } }

    public static Sprite For(ShopItem item)
    {
        Sprite s;
        if (cache.TryGetValue(item.id, out s) && s != null) return s;
        Texture2D baked = Resources.Load<Texture2D>("ShopIcons/" + item.id);
        if (baked != null) s = Sprite.Create(baked, new Rect(0, 0, baked.width, baked.height), new Vector2(0.5f, 0.5f), 100f);
        else s = Build(() => Paint(item));
        cache[item.id] = s;
        return s;
    }

    static Sprite Build(Action paint)
    {
        px = new Color[N * N];
        paint();
        Outline(new Color(0.06f, 0.05f, 0.14f), 3.2f);
        Texture2D tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Trilinear;
        tex.SetPixels(px);
        tex.Apply(true, true);
        return Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
    }

    static void Paint(ShopItem item)
    {
        Color c = item.color.a > 0f ? item.color : new Color(0.6f, 0.65f, 0.75f);
        string id = item.id;
        if (id.EndsWith("_none")) { NoneIcon(); return; }
        switch (item.category)
        {
            case ShopCategory.Skin: Skin(id, c); break;
            case ShopCategory.Character: Skin(id, c); break;
            case ShopCategory.Trail: Trail(id, c); break;
            case ShopCategory.DeathVfx: Death(id, c); break;
            case ShopCategory.Accessory: Accessory(id, c); break;
            case ShopCategory.Item: CheckpointIcon(c); break;
            default: Pet(id, c); break;
        }
    }

    static void Blend(int i, Color c, float a)
    {
        if (a <= 0f) return;
        Color d = px[i];
        float oa = a * c.a;
        float na = oa + d.a * (1f - oa);
        if (na <= 0f) return;
        Color r = (c * oa + d * d.a * (1f - oa)) / na;
        r.a = na;
        px[i] = r;
    }

    static void Shape(Func<Vector2, float> sdf, Color col, float x0, float y0, float x1, float y1, float soft = 1f, float shade = 0.35f)
    {
        int ax = Mathf.Clamp(Mathf.FloorToInt(x0 * N) - 2, 0, N - 1), bx = Mathf.Clamp(Mathf.CeilToInt(x1 * N) + 2, 0, N - 1);
        int ay = Mathf.Clamp(Mathf.FloorToInt(y0 * N) - 2, 0, N - 1), by = Mathf.Clamp(Mathf.CeilToInt(y1 * N) + 2, 0, N - 1);
        float h = Mathf.Max(0.001f, y1 - y0);
        for (int y = ay; y <= by; y++)
            for (int x = ax; x <= bx; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / N, (y + 0.5f) / N);
                float d = sdf(p) * N;
                float a = Mathf.Clamp01(0.5f - d / soft);
                if (a <= 0f) continue;
                float k = Mathf.Clamp01((p.y - y0) / h);
                Color s = Color.Lerp(col * (1f - shade * 0.6f), Color.Lerp(col, Color.white, shade * 0.45f), k);
                s.a = col.a;
                Blend(y * N + x, s, a);
            }
    }

    static void Circle(float cx, float cy, float r, Color c, float soft = 1f, float shade = 0.35f)
    {
        Vector2 o = new Vector2(cx, cy);
        Shape(p => (p - o).magnitude - r, c, cx - r - soft / N, cy - r - soft / N, cx + r + soft / N, cy + r + soft / N, soft, shade);
    }

    static void Glow(float cx, float cy, float r, Color c)
    {
        Vector2 o = new Vector2(cx, cy);
        Color g = c;
        g.a = 0.45f;
        Shape(p => (p - o).magnitude - r * 0.35f, g, cx - r, cy - r, cx + r, cy + r, r * N * 0.9f, 0f);
    }

    static void Ellipse(float cx, float cy, float rx, float ry, float rot, Color c, float shade = 0.35f)
    {
        Vector2 o = new Vector2(cx, cy);
        float cs = Mathf.Cos(rot * Mathf.Deg2Rad), sn = Mathf.Sin(rot * Mathf.Deg2Rad);
        float m = Mathf.Max(rx, ry);
        Shape(p =>
        {
            Vector2 q = p - o;
            q = new Vector2(q.x * cs + q.y * sn, -q.x * sn + q.y * cs);
            float k = new Vector2(q.x / rx, q.y / ry).magnitude;
            return (k - 1f) * Mathf.Min(rx, ry);
        }, c, cx - m, cy - m, cx + m, cy + m, 1f, shade);
    }

    static void Box(float cx, float cy, float w, float h, float rad, float rot, Color c, float shade = 0.35f)
    {
        Vector2 o = new Vector2(cx, cy);
        float cs = Mathf.Cos(rot * Mathf.Deg2Rad), sn = Mathf.Sin(rot * Mathf.Deg2Rad);
        Vector2 half = new Vector2(w * 0.5f, h * 0.5f);
        float m = Mathf.Max(w, h) * 0.75f;
        Shape(p =>
        {
            Vector2 q = p - o;
            q = new Vector2(Mathf.Abs(q.x * cs + q.y * sn), Mathf.Abs(-q.x * sn + q.y * cs)) - half + Vector2.one * rad;
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - rad;
        }, c, cx - m, cy - m, cx + m, cy + m, 1f, shade);
    }

    static void Line(float ax, float ay, float bx, float by, float r, Color c, float shade = 0.2f)
    {
        Vector2 a = new Vector2(ax, ay), b = new Vector2(bx, by);
        Vector2 ab = b - a;
        float l2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
        Shape(p => (p - (a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2))).magnitude - r, c,
            Mathf.Min(ax, bx) - r, Mathf.Min(ay, by) - r, Mathf.Max(ax, bx) + r, Mathf.Max(ay, by) + r, 1f, shade);
    }

    static void Ring(float cx, float cy, float r, float w, float squash, Color c)
    {
        Vector2 o = new Vector2(cx, cy);
        Shape(p =>
        {
            Vector2 q = p - o;
            q.y /= squash;
            return Mathf.Abs(q.magnitude - r) - w;
        }, c, cx - r - w, cy - (r + w) * squash, cx + r + w, cy + (r + w) * squash, 1f, 0.3f);
    }

    static void Poly(Vector2[] v, Color c, float shade = 0.35f)
    {
        float x0 = 1f, y0 = 1f, x1 = 0f, y1 = 0f;
        foreach (Vector2 p in v) { x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y); }
        Shape(p =>
        {
            float d = (p - v[0]).sqrMagnitude;
            float s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                Vector2 e = v[j] - v[i];
                Vector2 w = p - v[i];
                Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(1e-8f, e.sqrMagnitude));
                d = Mathf.Min(d, b.sqrMagnitude);
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }, c, x0, y0, x1, y1, 1f, shade);
    }

    static Vector2[] Star(float cx, float cy, float r, float inner, int points, float rot)
    {
        Vector2[] v = new Vector2[points * 2];
        for (int i = 0; i < v.Length; i++)
        {
            float a = (rot + 90f) * Mathf.Deg2Rad + i * Mathf.PI / points;
            float rr = i % 2 == 0 ? r : r * inner;
            v[i] = new Vector2(cx + Mathf.Cos(a) * rr, cy + Mathf.Sin(a) * rr);
        }
        return v;
    }

    static void Sparkle(float cx, float cy, float r, Color c)
    {
        Poly(Star(cx, cy, r, 0.3f, 4, 0f), c, 0.1f);
    }

    static void Eyes(float cx, float cy, float gap, float r)
    {
        for (int s = -1; s <= 1; s += 2)
        {
            Ellipse(cx + s * gap, cy, r * 0.85f, r, 0f, Color.white, 0.1f);
            Circle(cx + s * gap + r * 0.15f, cy - r * 0.1f, r * 0.55f, new Color(0.08f, 0.06f, 0.12f), 1f, 0f);
            Circle(cx + s * gap + r * 0.32f, cy + r * 0.25f, r * 0.2f, Color.white, 1f, 0f);
        }
    }

    static Color Hue(float h, float s = 0.8f, float v = 1f)
    {
        return Color.HSVToRGB(Mathf.Repeat(h, 1f), s, v);
    }

    static void Outline(Color col, float radius)
    {
        float[] a = new float[N * N];
        for (int i = 0; i < a.Length; i++) a[i] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.6f, px[i].a));
        List<Vector2Int> offs = new List<Vector2Int>();
        int r = Mathf.CeilToInt(radius);
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
                if (x * x + y * y <= radius * radius) offs.Add(new Vector2Int(x, y));
        Color[] o = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float m = 0f;
                foreach (Vector2Int d in offs)
                {
                    int xx = x + d.x, yy = y + d.y;
                    if (xx < 0 || yy < 0 || xx >= N || yy >= N) continue;
                    float v = a[yy * N + xx];
                    if (v > m) { m = v; if (m >= 1f) break; }
                }
                Color c = col;
                c.a = m;
                Color top = px[y * N + x];
                float na = top.a + m * (1f - top.a);
                Color res = na > 0f ? (top * top.a + c * m * (1f - top.a)) / na : Color.clear;
                res.a = na;
                o[y * N + x] = res;
            }
        px = o;
    }

    static void NoneIcon()
    {
        Ring(0.5f, 0.5f, 0.3f, 0.055f, 1f, new Color(0.55f, 0.6f, 0.7f));
        Line(0.3f, 0.3f, 0.7f, 0.7f, 0.05f, new Color(0.55f, 0.6f, 0.7f));
    }

    static void PaintCoin()
    {
        Circle(0.5f, 0.5f, 0.42f, new Color(0.95f, 0.62f, 0.1f));
        Circle(0.5f, 0.5f, 0.32f, new Color(1f, 0.82f, 0.25f));
        Poly(Star(0.5f, 0.49f, 0.2f, 0.45f, 5, 0f), new Color(0.95f, 0.6f, 0.08f), 0f);
        Ellipse(0.38f, 0.64f, 0.07f, 0.12f, -35f, new Color(1f, 1f, 0.85f, 0.8f), 0f);
    }

    static void PaintGem()
    {
        Poly(new[] { new Vector2(0.5f, 0.1f), new Vector2(0.9f, 0.58f), new Vector2(0.75f, 0.82f), new Vector2(0.25f, 0.82f), new Vector2(0.1f, 0.58f) }, new Color(0.25f, 0.75f, 1f));
        Poly(new[] { new Vector2(0.5f, 0.1f), new Vector2(0.65f, 0.58f), new Vector2(0.35f, 0.58f) }, new Color(0.55f, 0.92f, 1f), 0.1f);
        Poly(new[] { new Vector2(0.25f, 0.82f), new Vector2(0.75f, 0.82f), new Vector2(0.65f, 0.58f), new Vector2(0.35f, 0.58f) }, new Color(0.7f, 0.97f, 1f), 0.1f);
    }

    static void Skin(string id, Color c)
    {
        Color skinTone = new Color(1f, 0.8f, 0.65f);
        Color dark = Color.Lerp(c, Color.black, 0.45f);
        if (id.Contains("shadow")) Glow(0.5f, 0.5f, 0.48f, new Color(0.6f, 0.2f, 1f));
        if (id.Contains("neon")) Glow(0.5f, 0.5f, 0.48f, new Color(0f, 1f, 0.9f));
        if (id.Contains("lava")) Glow(0.5f, 0.45f, 0.45f, new Color(1f, 0.4f, 0f));
        if (id.Contains("gold")) Glow(0.5f, 0.5f, 0.46f, new Color(1f, 0.85f, 0.3f));
        Line(0.42f, 0.32f, 0.4f, 0.1f, 0.055f, dark);
        Line(0.58f, 0.32f, 0.6f, 0.1f, 0.055f, dark);
        Line(0.33f, 0.52f, 0.22f, 0.32f, 0.045f, c);
        Line(0.67f, 0.52f, 0.78f, 0.32f, 0.045f, c);
        if (id.Contains("rainbow"))
            for (int i = 0; i < 5; i++) Box(0.5f, 0.27f + i * 0.065f, 0.3f, 0.07f, 0.02f, 0f, Hue(i * 0.18f));
        else Box(0.5f, 0.42f, 0.3f, 0.32f, 0.08f, 0f, c);
        Circle(0.5f, 0.7f, 0.17f, id.Contains("robot") ? new Color(0.75f, 0.8f, 0.88f) : id.Contains("gold") ? new Color(1f, 0.85f, 0.4f) : id.Contains("shadow") || id.Contains("ninja") ? new Color(0.2f, 0.18f, 0.25f) : skinTone);
        if (id.Contains("robot"))
        {
            Box(0.5f, 0.7f, 0.24f, 0.08f, 0.03f, 0f, new Color(0.2f, 0.95f, 1f), 0.1f);
            Line(0.5f, 0.86f, 0.5f, 0.95f, 0.012f, new Color(0.6f, 0.65f, 0.7f));
            Circle(0.5f, 0.95f, 0.03f, new Color(1f, 0.3f, 0.3f));
        }
        else if (id.Contains("ninja"))
        {
            Box(0.5f, 0.72f, 0.34f, 0.07f, 0.02f, 0f, skinTone, 0f);
            Circle(0.45f, 0.72f, 0.02f, Color.black);
            Circle(0.55f, 0.72f, 0.02f, Color.black);
            Line(0.66f, 0.76f, 0.8f, 0.82f, 0.02f, new Color(0.85f, 0.1f, 0.15f));
        }
        else
        {
            Ellipse(0.5f, 0.83f, 0.19f, 0.09f, 0f, id.Contains("default") ? new Color(0.25f, 0.4f, 0.85f) : dark);
            Box(0.6f, 0.79f, 0.2f, 0.04f, 0.02f, 0f, id.Contains("default") ? new Color(0.2f, 0.32f, 0.7f) : dark);
            Eyes(0.5f, 0.68f, 0.06f, id.Contains("anime") ? 0.045f : 0.03f);
        }
        if (id.Contains("frost")) { for (int i = 0; i < 4; i++) Snow(0.18f + i * 0.22f, 0.88f - (i % 2) * 0.1f, 0.05f); }
        if (id.Contains("lava")) { Line(0.42f, 0.5f, 0.5f, 0.38f, 0.012f, new Color(1f, 0.9f, 0.3f), 0f); Line(0.5f, 0.38f, 0.56f, 0.46f, 0.012f, new Color(1f, 0.9f, 0.3f), 0f); for (int i = 0; i < 4; i++) Circle(0.15f + i * 0.24f, 0.9f - (i % 2) * 0.12f, 0.025f, new Color(1f, 0.6f, 0.1f)); }
        if (id.Contains("anime") || id.Contains("gold") || id.Contains("neon")) { Sparkle(0.2f, 0.82f, 0.08f, Color.white); Sparkle(0.82f, 0.62f, 0.06f, Color.white); }
    }

    static void Snow(float cx, float cy, float r)
    {
        Color w = new Color(0.9f, 0.97f, 1f);
        for (int i = 0; i < 3; i++)
        {
            float a = i * 60f * Mathf.Deg2Rad;
            Line(cx - Mathf.Cos(a) * r, cy - Mathf.Sin(a) * r, cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, 0.01f, w, 0f);
        }
    }

    static void Bolt(float s, Color c)
    {
        Poly(new[] { new Vector2(0.58f, 0.92f), new Vector2(0.28f, 0.48f), new Vector2(0.48f, 0.48f), new Vector2(0.38f, 0.08f), new Vector2(0.74f, 0.56f), new Vector2(0.53f, 0.56f), new Vector2(0.68f, 0.92f) }, c, 0.2f);
    }

    static void Flame(float cx, float cy, float s, Color outer, Color inner)
    {
        Poly(new[] { new Vector2(cx, cy + s * 1.1f), new Vector2(cx + s * 0.35f, cy + s * 0.35f), new Vector2(cx + s * 0.5f, cy - s * 0.15f), new Vector2(cx + s * 0.3f, cy - s * 0.48f), new Vector2(cx, cy - s * 0.55f), new Vector2(cx - s * 0.3f, cy - s * 0.48f), new Vector2(cx - s * 0.5f, cy - s * 0.15f), new Vector2(cx - s * 0.32f, cy + s * 0.5f), new Vector2(cx - s * 0.15f, cy + s * 0.3f) }, outer, 0.2f);
        Ellipse(cx, cy - s * 0.15f, s * 0.24f, s * 0.32f, 0f, inner, 0.1f);
    }

    static void Trail(string id, Color c)
    {
        if (id.Contains("lightning")) { Glow(0.5f, 0.5f, 0.45f, c); Bolt(1f, new Color(0.85f, 0.95f, 1f)); return; }
        if (id.Contains("glitch"))
        {
            for (int i = 0; i < 6; i++)
            {
                float y = 0.2f + i * 0.11f;
                Box(0.5f + Mathf.Sin(i * 2.3f) * 0.12f - 0.02f, y, 0.5f - i * 0.03f, 0.07f, 0.01f, 0f, new Color(1f, 0.1f, 0.4f, 0.9f), 0f);
                Box(0.5f + Mathf.Sin(i * 2.3f) * 0.12f + 0.02f, y, 0.5f - i * 0.03f, 0.07f, 0.01f, 0f, new Color(0f, 1f, 0.9f, 0.9f), 0f);
            }
            return;
        }
        for (int i = 0; i < 12; i++)
        {
            float k = i / 11f;
            float x = Mathf.Lerp(0.15f, 0.82f, k);
            float y = 0.25f + Mathf.Sin(k * 3.4f) * 0.18f + k * 0.25f;
            float r = Mathf.Lerp(0.04f, 0.13f, k);
            Color col = id.Contains("rainbow") ? Hue(k * 0.9f) : Color.Lerp(Color.Lerp(c, Color.white, 0.5f), c, k);
            if (id.Contains("smoke")) col = Color.Lerp(new Color(0.3f, 0.2f, 0.4f), new Color(0.55f, 0.35f, 0.7f), k);
            col.a = Mathf.Lerp(0.5f, 1f, k);
            Circle(x, y, r, col);
        }
        if (id.Contains("fire")) { Flame(0.78f, 0.62f, 0.2f, new Color(1f, 0.4f, 0.05f), new Color(1f, 0.9f, 0.3f)); Circle(0.3f, 0.6f, 0.025f, new Color(1f, 0.8f, 0.2f)); Circle(0.45f, 0.75f, 0.02f, new Color(1f, 0.6f, 0.1f)); }
        if (id.Contains("stardust")) { Poly(Star(0.76f, 0.68f, 0.14f, 0.45f, 5, 0f), new Color(1f, 0.95f, 0.6f)); Sparkle(0.3f, 0.7f, 0.07f, Color.white); Sparkle(0.5f, 0.2f, 0.05f, Color.white); }
        if (id.Contains("sakura")) for (int i = 0; i < 4; i++) Petal(0.25f + i * 0.17f, 0.75f - (i % 2) * 0.45f, i * 50f);
        if (id.Contains("frost")) { Snow(0.75f, 0.7f, 0.12f); Snow(0.3f, 0.75f, 0.07f); }
        if (id.Contains("rainbow")) Sparkle(0.8f, 0.82f, 0.07f, Color.white);
    }

    static void Petal(float cx, float cy, float rot)
    {
        Ellipse(cx, cy, 0.05f, 0.08f, rot, new Color(1f, 0.7f, 0.82f));
    }

    static void Death(string id, Color c)
    {
        if (id.Contains("voxel")) { for (int i = 0; i < 7; i++) Box(0.2f + (i * 0.37f) % 0.65f, 0.2f + (i * 0.23f) % 0.6f, 0.13f, 0.13f, 0.015f, i * 17f, Color.Lerp(c, new Color(0.2f, 0.6f, 1f), (i % 3) * 0.3f)); return; }
        if (id.Contains("confetti")) { for (int i = 0; i < 12; i++) Box(0.15f + (i * 0.41f) % 0.7f, 0.15f + (i * 0.29f) % 0.7f, 0.09f, 0.04f, 0.01f, i * 37f, Hue(i * 0.13f)); Sparkle(0.5f, 0.5f, 0.12f, new Color(1f, 0.95f, 0.6f)); return; }
        if (id.Contains("stone")) { Poly(new[] { new Vector2(0.15f, 0.2f), new Vector2(0.42f, 0.15f), new Vector2(0.48f, 0.42f), new Vector2(0.25f, 0.5f) }, c); Poly(new[] { new Vector2(0.52f, 0.18f), new Vector2(0.85f, 0.22f), new Vector2(0.8f, 0.5f), new Vector2(0.58f, 0.45f) }, c); Poly(new[] { new Vector2(0.35f, 0.55f), new Vector2(0.62f, 0.55f), new Vector2(0.68f, 0.8f), new Vector2(0.42f, 0.85f) }, Color.Lerp(c, Color.white, 0.2f)); for (int i = 0; i < 4; i++) Circle(0.2f + i * 0.2f, 0.88f - (i % 2) * 0.06f, 0.025f, new Color(0.7f, 0.65f, 0.6f)); return; }
        if (id.Contains("soul")) { Glow(0.5f, 0.6f, 0.4f, c); Ghost(0.5f, 0.55f, 0.28f, new Color(0.8f, 0.92f, 1f, 0.9f)); for (int i = 0; i < 3; i++) Circle(0.3f + i * 0.2f, 0.15f, 0.03f, new Color(0.7f, 0.85f, 1f)); return; }
        if (id.Contains("tomb")) { Ellipse(0.5f, 0.15f, 0.36f, 0.07f, 0f, new Color(0.35f, 0.25f, 0.15f)); Box(0.5f, 0.45f, 0.42f, 0.5f, 0.02f, 0f, c); Circle(0.5f, 0.68f, 0.21f, c); Box(0.5f, 0.55f, 0.05f, 0.24f, 0.01f, 0f, Color.Lerp(c, Color.black, 0.4f), 0f); Box(0.5f, 0.6f, 0.17f, 0.05f, 0.01f, 0f, Color.Lerp(c, Color.black, 0.4f), 0f); return; }
        if (id.Contains("lightning")) { Glow(0.5f, 0.5f, 0.45f, c); Ellipse(0.5f, 0.15f, 0.3f, 0.06f, 0f, new Color(1f, 0.8f, 0.3f)); Bolt(1f, new Color(1f, 0.95f, 0.5f)); return; }
        if (id.Contains("blackhole")) { Glow(0.5f, 0.5f, 0.48f, c); Ring(0.5f, 0.5f, 0.32f, 0.05f, 0.45f, new Color(1f, 0.6f, 0.2f)); Circle(0.5f, 0.5f, 0.2f, new Color(0.05f, 0.02f, 0.1f), 1f, 0f); Ring(0.5f, 0.5f, 0.21f, 0.02f, 1f, new Color(0.7f, 0.4f, 1f)); return; }
        if (id.Contains("firework")) { for (int i = 0; i < 10; i++) { float a = i / 10f * Mathf.PI * 2f; Line(0.5f + Mathf.Cos(a) * 0.12f, 0.55f + Mathf.Sin(a) * 0.12f, 0.5f + Mathf.Cos(a) * 0.36f, 0.55f + Mathf.Sin(a) * 0.36f, 0.02f, Hue(i * 0.1f)); Circle(0.5f + Mathf.Cos(a) * 0.4f, 0.55f + Mathf.Sin(a) * 0.4f, 0.03f, Hue(i * 0.1f)); } Circle(0.5f, 0.55f, 0.07f, new Color(1f, 0.95f, 0.7f)); return; }
        Circle(0.35f, 0.35f, 0.17f, new Color(0.9f, 0.93f, 0.97f));
        Circle(0.6f, 0.4f, 0.2f, new Color(0.95f, 0.97f, 1f));
        Circle(0.48f, 0.62f, 0.18f, new Color(0.92f, 0.95f, 1f));
        Circle(0.7f, 0.72f, 0.11f, new Color(0.88f, 0.92f, 0.98f));
    }

    static void Ghost(float cx, float cy, float s, Color c)
    {
        Circle(cx, cy + s * 0.25f, s * 0.55f, c);
        Box(cx, cy - s * 0.15f, s * 1.1f, s * 0.8f, 0.01f, 0f, c);
        for (int i = 0; i < 3; i++) Circle(cx - s * 0.37f + i * s * 0.37f, cy - s * 0.55f, s * 0.19f, c);
        Eyes(cx, cy + s * 0.25f, s * 0.2f, s * 0.12f);
    }

    static void Wing(float cx, float cy, float dir, Color c, bool bat)
    {
        if (bat)
        {
            Poly(new[] { new Vector2(cx, cy + 0.12f), new Vector2(cx + dir * 0.38f, cy + 0.22f), new Vector2(cx + dir * 0.34f, cy - 0.02f), new Vector2(cx + dir * 0.25f, cy + 0.04f), new Vector2(cx + dir * 0.18f, cy - 0.08f), new Vector2(cx + dir * 0.1f, cy - 0.02f), new Vector2(cx, cy - 0.12f) }, c);
            return;
        }
        for (int i = 4; i >= 0; i--)
            Ellipse(cx + dir * (0.1f + i * 0.065f), cy + 0.02f - i * 0.025f, 0.055f, 0.2f - i * 0.022f, -dir * (18f + i * 16f), Color.Lerp(c, new Color(0.7f, 0.78f, 0.95f), i * 0.12f));
        Ellipse(cx + dir * 0.17f, cy + 0.16f, 0.17f, 0.08f, -dir * 25f, Color.Lerp(c, Color.white, 0.2f));
    }

    static void Accessory(string id, Color c)
    {
        if (id.Contains("halo")) { Glow(0.5f, 0.55f, 0.45f, c); Ring(0.5f, 0.55f, 0.3f, 0.06f, 0.42f, c); Sparkle(0.82f, 0.82f, 0.07f, Color.white); return; }
        if (id.Contains("orbs")) { Ring(0.5f, 0.5f, 0.3f, 0.012f, 0.5f, new Color(0.4f, 0.8f, 1f, 0.7f)); for (int i = 0; i < 3; i++) { float a = i / 3f * Mathf.PI * 2f + 0.5f; float x = 0.5f + Mathf.Cos(a) * 0.3f, y = 0.5f + Mathf.Sin(a) * 0.15f; Glow(x, y, 0.16f, c); Circle(x, y, 0.08f, Color.Lerp(c, Color.white, 0.3f)); } return; }
        if (id.Contains("scarf")) { for (int i = 0; i < 8; i++) { float k = i / 7f; Box(0.3f + k * 0.5f, 0.55f + Mathf.Sin(k * 5f) * 0.1f - k * 0.15f, 0.12f, 0.16f, 0.03f, Mathf.Cos(k * 5f) * 25f, Color.Lerp(c, Color.Lerp(c, Color.black, 0.25f), i % 2)); } Box(0.25f, 0.6f, 0.2f, 0.22f, 0.06f, 0f, c); return; }
        if (id.Contains("crown")) { Glow(0.5f, 0.5f, 0.45f, c); Poly(new[] { new Vector2(0.18f, 0.28f), new Vector2(0.82f, 0.28f), new Vector2(0.86f, 0.72f), new Vector2(0.68f, 0.5f), new Vector2(0.5f, 0.8f), new Vector2(0.32f, 0.5f), new Vector2(0.14f, 0.72f) }, c); Box(0.5f, 0.3f, 0.66f, 0.08f, 0.02f, 0f, Color.Lerp(c, new Color(0.8f, 0.45f, 0.05f), 0.4f)); Circle(0.5f, 0.45f, 0.06f, new Color(1f, 0.2f, 0.3f)); Circle(0.32f, 0.42f, 0.04f, new Color(0.3f, 0.6f, 1f)); Circle(0.68f, 0.42f, 0.04f, new Color(0.3f, 1f, 0.5f)); return; }
        if (id.Contains("jetpack"))
        {
            Flame(0.36f, 0.2f, 0.16f, new Color(1f, 0.45f, 0.05f), new Color(1f, 0.9f, 0.4f));
            Flame(0.64f, 0.2f, 0.16f, new Color(1f, 0.45f, 0.05f), new Color(1f, 0.9f, 0.4f));
            Box(0.36f, 0.56f, 0.2f, 0.45f, 0.08f, 0f, new Color(0.7f, 0.72f, 0.78f));
            Box(0.64f, 0.56f, 0.2f, 0.45f, 0.08f, 0f, new Color(0.7f, 0.72f, 0.78f));
            Box(0.5f, 0.56f, 0.12f, 0.3f, 0.03f, 0f, c);
            Box(0.36f, 0.34f, 0.16f, 0.06f, 0.02f, 0f, new Color(0.3f, 0.3f, 0.35f));
            Box(0.64f, 0.34f, 0.16f, 0.06f, 0.02f, 0f, new Color(0.3f, 0.3f, 0.35f));
            return;
        }
        bool bat = id.Contains("bat");
        Wing(0.5f, 0.5f, -1f, c, bat);
        Wing(0.5f, 0.5f, 1f, c, bat);
        Circle(0.5f, 0.5f, 0.06f, bat ? new Color(0.3f, 0.05f, 0.08f) : new Color(1f, 0.92f, 0.6f));
    }

    static void CheckpointIcon(Color c)
    {
        Glow(0.55f, 0.6f, 0.42f, c);
        Ellipse(0.42f, 0.13f, 0.26f, 0.07f, 0f, new Color(0.45f, 0.47f, 0.55f));
        Box(0.42f, 0.17f, 0.36f, 0.06f, 0.02f, 0f, new Color(0.55f, 0.58f, 0.66f));
        Line(0.36f, 0.18f, 0.36f, 0.86f, 0.028f, new Color(0.85f, 0.88f, 0.95f));
        Poly(new[] { new Vector2(0.38f, 0.84f), new Vector2(0.86f, 0.74f), new Vector2(0.76f, 0.62f), new Vector2(0.86f, 0.5f), new Vector2(0.38f, 0.54f) }, c);
        Line(0.45f, 0.62f, 0.55f, 0.72f, 0.018f, Color.white, 0f);
        Line(0.55f, 0.72f, 0.7f, 0.6f, 0.018f, Color.white, 0f);
        Circle(0.36f, 0.9f, 0.05f, new Color(1f, 0.9f, 0.4f));
        Sparkle(0.82f, 0.9f, 0.07f, Color.white);
    }

    static void Pet(string id, Color c)
    {
        Ellipse(0.5f, 0.1f, 0.28f, 0.05f, 0f, new Color(0f, 0f, 0f, 0.35f), 0f);
        if (id.Contains("slime")) { Shape(p => { Vector2 q = p - new Vector2(0.5f, 0.15f); return Mathf.Max(new Vector2(q.x / 0.38f, q.y / 0.55f).magnitude - 1f, -q.y) * 0.38f; }, c, 0.1f, 0.12f, 0.9f, 0.72f); Ellipse(0.38f, 0.55f, 0.06f, 0.1f, -20f, new Color(1f, 1f, 1f, 0.7f), 0f); Eyes(0.5f, 0.38f, 0.1f, 0.06f); Ellipse(0.5f, 0.25f, 0.05f, 0.025f, 0f, new Color(0.3f, 0.1f, 0.2f), 0f); return; }
        if (id.Contains("spirit") || id.Contains("ice") || id.Contains("leaf"))
        {
            Color inner = Color.Lerp(c, Color.white, 0.6f);
            Glow(0.5f, 0.5f, 0.42f, c);
            Flame(0.5f, 0.42f, 0.42f, c, inner);
            Eyes(0.5f, 0.4f, 0.08f, 0.05f);
            if (id.Contains("leaf")) Ellipse(0.62f, 0.86f, 0.06f, 0.11f, -40f, new Color(0.25f, 0.75f, 0.2f));
            if (id.Contains("ice")) { Snow(0.2f, 0.75f, 0.06f); Snow(0.82f, 0.6f, 0.05f); }
            return;
        }
        if (id.Contains("ghost")) { Ghost(0.5f, 0.5f, 0.36f, c); Ellipse(0.5f, 0.42f, 0.04f, 0.05f, 0f, new Color(0.3f, 0.1f, 0.2f), 0f); return; }
        if (id.Contains("drone"))
        {
            Line(0.22f, 0.62f, 0.78f, 0.62f, 0.02f, new Color(0.4f, 0.42f, 0.5f));
            Ellipse(0.2f, 0.72f, 0.14f, 0.03f, 0f, new Color(0.8f, 0.85f, 0.9f, 0.85f), 0f);
            Ellipse(0.8f, 0.72f, 0.14f, 0.03f, 0f, new Color(0.8f, 0.85f, 0.9f, 0.85f), 0f);
            Line(0.22f, 0.62f, 0.2f, 0.72f, 0.015f, new Color(0.4f, 0.42f, 0.5f));
            Line(0.78f, 0.62f, 0.8f, 0.72f, 0.015f, new Color(0.4f, 0.42f, 0.5f));
            Ellipse(0.5f, 0.48f, 0.24f, 0.18f, 0f, new Color(0.85f, 0.88f, 0.95f));
            Box(0.5f, 0.5f, 0.3f, 0.12f, 0.05f, 0f, new Color(0.1f, 0.12f, 0.2f), 0.1f);
            Circle(0.43f, 0.5f, 0.03f, c, 1f, 0f);
            Circle(0.57f, 0.5f, 0.03f, c, 1f, 0f);
            Glow(0.5f, 0.25f, 0.12f, c);
            return;
        }
        if (id.Contains("dino"))
        {
            for (int i = 0; i < 4; i++) Poly(Star(0.35f + i * 0.08f, 0.62f + Mathf.Sin(i) * 0.02f, 0.05f, 0.2f, 2, 0f), new Color(1f, 0.6f, 0.2f));
            Line(0.3f, 0.32f, 0.1f, 0.45f, 0.05f, c);
            Ellipse(0.45f, 0.38f, 0.22f, 0.2f, 0f, c);
            Ellipse(0.5f, 0.34f, 0.12f, 0.12f, 0f, new Color(0.85f, 0.95f, 0.6f), 0.1f);
            Line(0.38f, 0.2f, 0.38f, 0.12f, 0.04f, c);
            Line(0.52f, 0.2f, 0.52f, 0.12f, 0.04f, c);
            Ellipse(0.66f, 0.66f, 0.2f, 0.15f, 10f, c);
            Eyes(0.7f, 0.7f, 0.06f, 0.04f);
            Ellipse(0.78f, 0.6f, 0.06f, 0.02f, 0f, new Color(0.2f, 0.1f, 0.1f), 0f);
            return;
        }
        if (id.Contains("lion"))
        {
            Line(0.75f, 0.28f, 0.88f, 0.4f, 0.025f, c);
            Circle(0.9f, 0.42f, 0.04f, new Color(0.7f, 0.35f, 0.1f));
            Ellipse(0.55f, 0.26f, 0.24f, 0.13f, 0f, c);
            Poly(Star(0.45f, 0.58f, 0.3f, 0.78f, 12, 0f), new Color(0.8f, 0.4f, 0.1f));
            Circle(0.45f, 0.58f, 0.19f, c);
            Circle(0.3f, 0.75f, 0.05f, c);
            Circle(0.6f, 0.75f, 0.05f, c);
            Ellipse(0.45f, 0.5f, 0.09f, 0.06f, 0f, new Color(1f, 0.92f, 0.75f), 0.1f);
            Ellipse(0.45f, 0.54f, 0.03f, 0.02f, 0f, new Color(0.3f, 0.12f, 0.1f), 0f);
            Eyes(0.45f, 0.62f, 0.07f, 0.035f);
            return;
        }
        if (id.Contains("eagle"))
        {
            Wing(0.5f, 0.55f, -1f, c, false);
            Wing(0.5f, 0.55f, 1f, c, false);
            Ellipse(0.5f, 0.45f, 0.13f, 0.2f, 0f, c);
            Circle(0.5f, 0.7f, 0.11f, Color.white);
            Poly(new[] { new Vector2(0.56f, 0.72f), new Vector2(0.68f, 0.66f), new Vector2(0.57f, 0.62f) }, new Color(1f, 0.8f, 0.1f));
            Circle(0.52f, 0.73f, 0.025f, Color.black, 1f, 0f);
            Poly(new[] { new Vector2(0.42f, 0.28f), new Vector2(0.58f, 0.28f), new Vector2(0.5f, 0.14f) }, Color.Lerp(c, Color.black, 0.2f));
            return;
        }
        if (id.Contains("ship"))
        {
            Flame(0.5f, 0.18f, 0.16f, new Color(0.2f, 0.7f, 1f), Color.white);
            Poly(new[] { new Vector2(0.3f, 0.3f), new Vector2(0.4f, 0.46f), new Vector2(0.4f, 0.3f) }, c);
            Poly(new[] { new Vector2(0.7f, 0.3f), new Vector2(0.6f, 0.46f), new Vector2(0.6f, 0.3f) }, c);
            Shape(p => { Vector2 q = p - new Vector2(0.5f, 0.55f); return new Vector2(q.x / 0.13f, q.y / 0.32f).magnitude * 0.13f - 0.13f; }, new Color(0.92f, 0.93f, 0.97f), 0.35f, 0.22f, 0.65f, 0.88f);
            Shape(p => { Vector2 q = p - new Vector2(0.5f, 0.55f); return Mathf.Max(new Vector2(q.x / 0.13f, q.y / 0.32f).magnitude * 0.13f - 0.13f, 0.7f - p.y); }, c, 0.35f, 0.65f, 0.65f, 0.88f);
            Circle(0.5f, 0.55f, 0.065f, new Color(0.3f, 0.75f, 1f));
            Circle(0.48f, 0.57f, 0.02f, Color.white, 1f, 0f);
            return;
        }
        Circle(0.5f, 0.45f, 0.3f, c);
        Eyes(0.5f, 0.5f, 0.1f, 0.06f);
    }
}
