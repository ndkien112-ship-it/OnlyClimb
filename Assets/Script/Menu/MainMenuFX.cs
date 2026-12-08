using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuFX : MonoBehaviour
{
    public float parallax = 22f;
    public int backEmbers = 60;
    public int frontEmbers = 16;
    public float introTime = 1.2f;
    [Range(0f, 1f)] public float sfxVolume = 0.5f;

    class Ember
    {
        public RectTransform rt;
        public Image img;
        public Vector2 pos;
        public Vector2 vel;
        public float life;
        public float age;
        public float size;
        public float sway;
        public float phase;
        public Color color;
        public bool front;
    }

    Canvas canvas;
    RectTransform crt;
    RectTransform bg;
    Vector3 bgScale = Vector3.one;
    Vector2 bgPos;
    RawImage smokeA, smokeB, haze;
    Image glow;
    Image fade;
    TMP_Text title;
    TMP_Text subtitle;
    TMP_Text hint;
    Vector3 titleScale = Vector3.one;
    Vector2 subtitlePos;
    readonly List<Button> buttons = new List<Button>();
    readonly List<Vector2> buttonPos = new List<Vector2>();
    readonly List<CanvasGroup> buttonGroups = new List<CanvasGroup>();
    readonly List<Ember> embers = new List<Ember>();
    Button playButton;
    Button.ButtonClickedEvent playEvent;
    Sprite dot;
    AudioSource sfx;
    AudioClip hoverClip, clickClip, whooshClip;
    Vector2 mouseSmooth;
    float time;
    bool leaving;
    bool introDone;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        TryCreate(SceneManager.GetActiveScene());
    }

    static void OnLoaded(Scene s, LoadSceneMode m)
    {
        TryCreate(s);
    }

    static void TryCreate(Scene s)
    {
        if (!s.name.ToLower().Contains("menu")) return;
        if (FindObjectOfType<MainMenuFX>() != null) return;
        new GameObject("MainMenuFX").AddComponent<MainMenuFX>();
    }

    IEnumerator Start()
    {
        yield return null;
        if (!FindMenu()) { Destroy(gameObject); yield break; }

        dot = MakeSprite(DotTexture(32, 2.2f));
        BuildLayers();
        BuildAudio();
        HookButtons();
        BuildEmbers();
        yield return StartCoroutine(Intro());
    }

    bool FindMenu()
    {
        Scene active = SceneManager.GetActiveScene();
        foreach (Button b in FindObjectsOfType<Button>(true))
        {
            if (b.gameObject.scene != active) continue;
            if (b.GetComponentInParent<ShopUI>() != null || b.GetComponentInParent<SettingsUI>() != null) continue;
            Canvas c = b.GetComponentInParent<Canvas>();
            if (c == null) continue;
            canvas = c.rootCanvas;
            break;
        }
        if (canvas == null) return false;
        crt = canvas.transform as RectTransform;

        float best = 0f;
        foreach (Image img in canvas.GetComponentsInChildren<Image>(true))
        {
            if (img.sprite == null || img.GetComponentInParent<Button>() != null) continue;
            Rect r = img.rectTransform.rect;
            float area = r.width * r.height;
            if (area > best) { best = area; bg = img.rectTransform; }
        }
        if (bg != null)
        {
            bgScale = bg.localScale;
            bgPos = bg.anchoredPosition;
        }

        foreach (Button b in canvas.GetComponentsInChildren<Button>(true))
        {
            if (b.GetComponentInParent<ShopUI>() != null) continue;
            if (b.transform.parent != canvas.transform) continue;
            buttons.Add(b);
        }
        buttons.Sort((a, b) => ((RectTransform)b.transform).anchoredPosition.y.CompareTo(((RectTransform)a.transform).anchoredPosition.y));
        foreach (Button b in buttons)
        {
            TMP_Text l = b.GetComponentInChildren<TMP_Text>(true);
            string key = (b.name + " " + (l != null ? l.text : "")).ToLower();
            if (playButton == null && (key.Contains("play") || key.Contains("start"))) playButton = b;
        }

        List<TMP_Text> heads = new List<TMP_Text>();
        foreach (TMP_Text t in canvas.GetComponentsInChildren<TMP_Text>(true))
            if (t.transform.parent == canvas.transform) heads.Add(t);
        heads.Sort((a, b) => b.fontSize.CompareTo(a.fontSize));
        if (heads.Count > 0) title = heads[0];
        if (heads.Count > 1) subtitle = heads[1];
        if (title != null) titleScale = title.rectTransform.localScale;
        if (subtitle != null) subtitlePos = subtitle.rectTransform.anchoredPosition;
        return true;
    }

    void BuildLayers()
    {
        int after = bg != null ? bg.GetSiblingIndex() + 1 : 0;

        Image left = NewImage("FX Left Shade", MakeSprite(HorizontalFade(256, 0.62f, 0.5f)), new Color(0.03f, 0.01f, 0.02f, 1f), after++);
        Stretch(left.rectTransform);

        glow = NewImage("FX Lava Glow", MakeSprite(VerticalGlow(64, 256)), new Color(1f, 0.38f, 0.08f, 0.35f), after++);
        Stretch(glow.rectTransform);

        haze = NewRaw("FX Haze", SmokeTexture(256, 128, 17, 0.55f), new Color(1f, 0.75f, 0.6f, 0.16f), after++);
        Band(haze.rectTransform, 0.32f, 0.72f);

        smokeA = NewRaw("FX Smoke A", SmokeTexture(256, 128, 3, 0.9f), new Color(0.35f, 0.16f, 0.1f, 0.55f), after++);
        Band(smokeA.rectTransform, -0.05f, 0.38f);
        smokeB = NewRaw("FX Smoke B", SmokeTexture(256, 128, 9, 0.9f), new Color(0.9f, 0.4f, 0.15f, 0.3f), after++);
        Band(smokeB.rectTransform, -0.05f, 0.28f);

        Image vig = NewImage("FX Vignette", MakeSprite(Vignette(256)), new Color(0f, 0f, 0f, 0.7f), -1);
        Stretch(vig.rectTransform);

        TMP_FontAsset font = title != null ? title.font : TMP_Settings.defaultFontAsset;
        if (font != null)
        {
            GameObject hg = new GameObject("FX Hint", typeof(RectTransform));
            hg.transform.SetParent(canvas.transform, false);
            hint = hg.AddComponent<TextMeshProUGUI>();
            hint.font = font;
            hint.text = "PRESS ENTER TO START";
            hint.fontSize = 26;
            hint.characterSpacing = 6;
            hint.alignment = TextAlignmentOptions.Center;
            hint.color = new Color(1f, 0.92f, 0.75f, 0f);
            hint.raycastTarget = false;
            RectTransform hr = hint.rectTransform;
            hr.anchorMin = new Vector2(0f, 0f);
            hr.anchorMax = new Vector2(1f, 0f);
            hr.pivot = new Vector2(0.5f, 0f);
            hr.anchoredPosition = new Vector2(0f, 26f);
            hr.sizeDelta = new Vector2(0f, 50f);
        }

        fade = NewImage("FX Fade", null, Color.black, -1);
        Stretch(fade.rectTransform);
    }

    Image NewImage(string n, Sprite s, Color c, int index)
    {
        GameObject g = new GameObject(n, typeof(RectTransform));
        g.transform.SetParent(canvas.transform, false);
        if (index >= 0) g.transform.SetSiblingIndex(index);
        Image img = g.AddComponent<Image>();
        img.sprite = s;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    RawImage NewRaw(string n, Texture t, Color c, int index)
    {
        GameObject g = new GameObject(n, typeof(RectTransform));
        g.transform.SetParent(canvas.transform, false);
        g.transform.SetSiblingIndex(index);
        RawImage r = g.AddComponent<RawImage>();
        r.texture = t;
        r.color = c;
        r.raycastTarget = false;
        return r;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static void Band(RectTransform rt, float y0, float y1)
    {
        rt.anchorMin = new Vector2(-0.05f, y0);
        rt.anchorMax = new Vector2(1.05f, y1);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    void BuildAudio()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f;
        hoverClip = Tone("menu_hover", 0.07f, 1500f, 2100f, 0.25f, false);
        clickClip = Tone("menu_click", 0.16f, 520f, 180f, 0.5f, true);
        whooshClip = Whoosh();
    }

    void HookButtons()
    {
        foreach (Button b in buttons)
        {
            RectTransform rt = (RectTransform)b.transform;
            buttonPos.Add(rt.anchoredPosition);
            CanvasGroup g = b.GetComponent<CanvasGroup>();
            if (g == null) g = b.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0f;
            buttonGroups.Add(g);
            rt.anchoredPosition = buttonPos[buttonPos.Count - 1] + new Vector2(-520f, 0f);

            MenuHoverRelay relay = b.gameObject.AddComponent<MenuHoverRelay>();
            relay.onEnter = () => { if (b.interactable && introDone) Play(hoverClip, 0.6f, Random.Range(0.95f, 1.08f)); };
            b.onClick.AddListener(() => Play(clickClip, 0.9f, 1f));
        }

        if (playButton != null)
        {
            playEvent = playButton.onClick;
            playButton.onClick = new Button.ButtonClickedEvent();
            playButton.onClick.AddListener(StartGame);
        }
    }

    void StartGame()
    {
        if (leaving) return;
        Play(clickClip, 0.9f, 1f);
        StartCoroutine(Leave());
    }

    IEnumerator Leave()
    {
        leaving = true;
        Play(whooshClip, 1f, 1f);
        RectTransform pr = playButton != null ? (RectTransform)playButton.transform : null;
        Vector3 ps = pr != null ? pr.localScale : Vector3.one;
        float t = 0f;
        while (t < 0.55f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.55f);
            if (pr != null) pr.localScale = ps * (1f + Mathf.Sin(Mathf.Min(1f, k * 3f) * Mathf.PI) * 0.12f);
            if (bg != null) bgScale = Vector3.one * Mathf.Lerp(1.08f, 1.22f, k * k);
            fade.color = new Color(0f, 0f, 0f, k * k);
            for (int i = 0; i < buttonGroups.Count; i++)
                if (buttons[i] != playButton) buttonGroups[i].alpha = 1f - k;
            yield return null;
        }
        fade.color = Color.black;
        if (playEvent != null) playEvent.Invoke();
    }

    IEnumerator Intro()
    {
        Vector3 t0 = titleScale;
        float t = 0f;
        float total = introTime + 0.25f * buttons.Count + 0.6f;
        while (t < total)
        {
            t += Time.unscaledDeltaTime;
            fade.color = new Color(0f, 0f, 0f, 1f - Mathf.SmoothStep(0f, 1f, t / 0.9f));

            if (title != null)
            {
                float k = Mathf.Clamp01((t - 0.25f) / 0.7f);
                title.rectTransform.localScale = t0 * BackOut(k, 2.2f);
                title.alpha = Mathf.Clamp01(k * 3f);
            }
            if (subtitle != null)
            {
                float k = Mathf.Clamp01((t - 0.6f) / 0.6f);
                subtitle.rectTransform.anchoredPosition = subtitlePos + new Vector2((1f - BackOut(k, 1.4f)) * 420f, 0f);
                subtitle.alpha = k;
            }
            for (int i = 0; i < buttons.Count; i++)
            {
                float k = Mathf.Clamp01((t - introTime * 0.6f - i * 0.14f) / 0.55f);
                ((RectTransform)buttons[i].transform).anchoredPosition = buttonPos[i] + new Vector2((1f - BackOut(k, 1.7f)) * -520f, 0f);
                buttonGroups[i].alpha = Mathf.Clamp01(k * 2.5f);
            }
            yield return null;
        }
        fade.color = new Color(0f, 0f, 0f, 0f);
        for (int i = 0; i < buttons.Count; i++)
        {
            ((RectTransform)buttons[i].transform).anchoredPosition = buttonPos[i];
            buttonGroups[i].alpha = 1f;
        }
        if (title != null) title.alpha = 1f;
        if (subtitle != null) subtitle.alpha = 1f;
        introDone = true;
    }

    static float BackOut(float k, float s)
    {
        k -= 1f;
        return k * k * ((s + 1f) * k + s) + 1f;
    }

    void Update()
    {
        if (canvas == null) return;
        float dt = Time.unscaledDeltaTime;
        time += dt;

        Vector2 m = new Vector2(Input.mousePosition.x / Mathf.Max(1f, Screen.width) - 0.5f, Input.mousePosition.y / Mathf.Max(1f, Screen.height) - 0.5f);
        mouseSmooth = Vector2.Lerp(mouseSmooth, m, 1f - Mathf.Exp(-dt * 3f));

        if (bg != null)
        {
            float breathe = 1.075f + Mathf.Sin(time * 0.12f) * 0.012f;
            if (!leaving) bgScale = Vector3.one * Mathf.Lerp(1.16f, breathe, Mathf.SmoothStep(0f, 1f, time / 3.5f));
            bg.localScale = bgScale;
            bg.anchoredPosition = bgPos - mouseSmooth * parallax + new Vector2(Mathf.Sin(time * 0.07f) * 8f, Mathf.Cos(time * 0.05f) * 5f);
        }

        if (smokeA != null) smokeA.uvRect = new Rect(time * 0.012f + mouseSmooth.x * 0.02f, 0f, 1.6f, 1f);
        if (smokeB != null) smokeB.uvRect = new Rect(-time * 0.02f + mouseSmooth.x * 0.03f, 0f, 1.3f, 1f);
        if (haze != null) haze.uvRect = new Rect(time * 0.006f, 0f, 1f, 1f);
        if (glow != null)
        {
            float f = 0.28f + 0.07f * Mathf.PerlinNoise(time * 1.3f, 0.3f) + 0.04f * Mathf.Sin(time * 2.1f);
            glow.color = new Color(1f, 0.38f, 0.08f, f);
        }

        if (hint != null)
        {
            float a = introDone && !leaving ? 0.35f + 0.45f * (0.5f + 0.5f * Mathf.Sin(time * 2.6f)) : 0f;
            Color c = hint.color;
            c.a = Mathf.MoveTowards(c.a, a, dt * 2f);
            hint.color = c;
        }

        if (introDone && !leaving)
        {
            if (title != null)
            {
                title.rectTransform.localScale = titleScale * (1f + Mathf.Sin(time * 1.4f) * 0.012f);
                WaveText(title, 5f, 0.5f);
            }
            if (subtitle != null)
                subtitle.rectTransform.anchoredPosition = subtitlePos + new Vector2(0f, Mathf.Sin(time * 1.1f + 1f) * 4f) - mouseSmooth * parallax * 0.35f;
            for (int i = 0; i < buttons.Count; i++)
            {
                RectTransform rt = (RectTransform)buttons[i].transform;
                rt.anchoredPosition = buttonPos[i] + new Vector2(0f, Mathf.Sin(time * 1.6f + i * 0.9f) * 3f) - mouseSmooth * parallax * 0.2f;
            }
            if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && !RewardsUI.AnyOpen)
                if (playButton != null && playButton.interactable) StartGame();
        }

        UpdateEmbers(dt);
    }

    void WaveText(TMP_Text t, float amp, float shineWidth)
    {
        t.ForceMeshUpdate();
        TMP_TextInfo ti = t.textInfo;
        int count = ti.characterCount;
        if (count == 0) return;
        float shine = Mathf.Repeat(time * 0.45f, 1.8f) * (count + 6) - 3f;
        for (int i = 0; i < count; i++)
        {
            TMP_CharacterInfo ci = ti.characterInfo[i];
            if (!ci.isVisible) continue;
            int mi = ci.materialReferenceIndex;
            int vi = ci.vertexIndex;
            Vector3[] v = ti.meshInfo[mi].vertices;
            Color32[] c = ti.meshInfo[mi].colors32;
            Vector3 off = new Vector3(0f, Mathf.Sin(time * 2.4f + i * 0.55f) * amp, 0f);
            float d = (i - shine) / Mathf.Max(0.1f, shineWidth * 2f);
            float s = Mathf.Exp(-d * d) * 0.75f;
            for (int k = 0; k < 4; k++)
            {
                v[vi + k] += off;
                c[vi + k] = Color32.Lerp(c[vi + k], new Color32(255, 255, 255, c[vi + k].a), s);
            }
        }
        t.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
    }

    void BuildEmbers()
    {
        Transform backParent = smokeB != null ? smokeB.transform : null;
        int backIndex = backParent != null ? backParent.GetSiblingIndex() + 1 : 1;
        for (int i = 0; i < backEmbers; i++) embers.Add(NewEmber(false, backIndex));
        for (int i = 0; i < frontEmbers; i++) embers.Add(NewEmber(true, fade.transform.GetSiblingIndex()));
        foreach (Ember e in embers)
        {
            Respawn(e);
            e.age = Random.Range(0f, e.life);
        }
    }

    Ember NewEmber(bool front, int index)
    {
        GameObject g = new GameObject(front ? "FX Ember Front" : "FX Ember", typeof(RectTransform));
        g.transform.SetParent(canvas.transform, false);
        g.transform.SetSiblingIndex(index);
        Ember e = new Ember();
        e.rt = (RectTransform)g.transform;
        e.img = g.AddComponent<Image>();
        e.img.sprite = dot;
        e.img.raycastTarget = false;
        e.front = front;
        return e;
    }

    void Respawn(Ember e)
    {
        Rect r = crt.rect;
        e.pos = new Vector2(Random.Range(r.xMin, r.xMax), r.yMin - 20f + Random.Range(0f, r.height * 0.15f));
        e.vel = new Vector2(Random.Range(-15f, 25f), Random.Range(45f, 140f) * (e.front ? 1.6f : 1f));
        e.life = Random.Range(4f, 9f);
        e.age = 0f;
        e.size = e.front ? Random.Range(14f, 30f) : Random.Range(3f, 10f);
        e.sway = Random.Range(10f, 35f);
        e.phase = Random.Range(0f, 10f);
        e.color = Color.Lerp(new Color(1f, 0.85f, 0.35f), new Color(1f, 0.35f, 0.08f), Random.value);
        e.rt.sizeDelta = Vector2.one * e.size;
    }

    void UpdateEmbers(float dt)
    {
        Rect r = crt.rect;
        for (int i = 0; i < embers.Count; i++)
        {
            Ember e = embers[i];
            e.age += dt;
            if (e.age >= e.life || e.pos.y > r.yMax + 40f) { Respawn(e); continue; }
            e.vel.x += Mathf.Sin(time * 0.6f + e.phase) * 6f * dt;
            e.pos += e.vel * dt;
            float k = e.age / e.life;
            float a = Mathf.Clamp01(k * 6f) * (1f - k) * (0.6f + 0.4f * Mathf.Sin(time * 9f + e.phase * 7f));
            Color c = e.color;
            c.a = a * (e.front ? 0.45f : 0.95f);
            e.img.color = c;
            Vector2 par = -mouseSmooth * parallax * (e.front ? 1.6f : 0.6f);
            e.rt.anchoredPosition = e.pos + new Vector2(Mathf.Sin(time * 1.3f + e.phase) * e.sway, 0f) + par;
            e.rt.localScale = Vector3.one * (1f - k * 0.5f);
        }
    }

    void Play(AudioClip c, float vol, float pitch)
    {
        if (sfx == null || c == null) return;
        sfx.pitch = pitch;
        sfx.PlayOneShot(c, vol * sfxVolume);
    }

    static Sprite MakeSprite(Texture2D t)
    {
        return Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
    }

    static Texture2D NewTex(int w, int h)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        return t;
    }

    static Texture2D DotTexture(int n, float pow)
    {
        Texture2D t = NewTex(n, n);
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float v = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)), pow);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(v * 255f));
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    static Texture2D HorizontalFade(int w, float strength, float end)
    {
        Texture2D t = NewTex(w, 1);
        Color32[] px = new Color32[w];
        for (int x = 0; x < w; x++)
        {
            float u = (x + 0.5f) / w;
            float a = Mathf.Clamp01(1f - u / end);
            a = a * a * (3f - 2f * a) * strength;
            px[x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    static Texture2D VerticalGlow(int w, int h)
    {
        Texture2D t = NewTex(w, h);
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            float a = Mathf.Pow(Mathf.Clamp01(1f - v / 0.45f), 2f);
            for (int x = 0; x < w; x++) px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    static Texture2D Vignette(int n)
    {
        Texture2D t = NewTex(n, n);
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 0.55f) / 0.75f));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    static float Hash(int x, int y, int s)
    {
        int h = x * 374761393 + y * 668265263 + s * 982451653;
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0xffff) / 65535f;
    }

    static float PeriodicNoise(float x, float y, int period, int s)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int xa = ((x0 % period) + period) % period, xb = (xa + 1) % period;
        float a = Hash(xa, y0, s), b = Hash(xb, y0, s), c = Hash(xa, y0 + 1, s), d = Hash(xb, y0 + 1, s);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static Texture2D SmokeTexture(int w, int h, int seed, float bottomBias)
    {
        Texture2D t = NewTex(w, h);
        t.wrapMode = TextureWrapMode.Repeat;
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w, v = (float)y / h;
                float f = 0f, amp = 0.55f;
                int per = 4;
                for (int o = 0; o < 5; o++)
                {
                    f += PeriodicNoise(u * per, v * per * 0.5f + o * 3.1f, per, seed + o) * amp;
                    amp *= 0.5f;
                    per *= 2;
                }
                float vertical = Mathf.Lerp(Mathf.Sin(v * Mathf.PI), Mathf.Clamp01(1f - v), bottomBias);
                float a = Mathf.Clamp01((f - 0.35f) * 2.2f) * vertical;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    static AudioClip Tone(string n, float len, float f0, float f1, float vol, bool noise)
    {
        AudioClip clip = SoundBank.Load(n);
        return clip != null ? clip : SynthTools.Sweep(n, len, f0, f1, vol, noise);
    }

    static AudioClip Whoosh()
    {
        AudioClip clip = SoundBank.Load("menu_whoosh");
        return clip != null ? clip : MenuSounds.MenuWhoosh();
    }
}

public class MenuHoverRelay : MonoBehaviour, IPointerEnterHandler
{
    public System.Action onEnter;

    public void OnPointerEnter(PointerEventData e)
    {
        if (onEnter != null) onEnter();
    }
}
