using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// HUD trong màn chơi, dựng bằng code:
///  - Góc trái trên: đồng hồ (mm:ss.cc) và số lần chết.
///  - Góc phải trên: Gold và Gems (đếm chạy lên, nảy khi nhặt, chữ +N bay lên).
///  - Giữa dưới: trạng thái power-up (Speed Boost có thanh đếm ngược, Spring Jump).
/// Dùng shader LavaButtonUI (Mode 3 khung kính, Mode 2 icon). Không có shader thì quay về khung tối đơn giản.
/// Tự ẩn 2 dòng chữ TIME / DEATHS cũ của GameManagerUI (số liệu vẫn lấy từ đó).
/// </summary>
public class GameHUD : MonoBehaviour
{
    private const string MenuSceneName = "Main menu";
    private const string ShaderResource = "LavaButtonUI";
    private const string FontResource = "HUDFont"; // tùy chọn: TMP Font Asset đặt trong Assets/Resources

    private Canvas canvas;
    private Shader shader;
    private TMP_FontAsset font;
    private PlayerController player;

    private TextMeshProUGUI timerText, deathText, goldText, gemText, springText;
    private RectTransform timerRect, deathRect, goldRect, gemRect, springPill;
    private BoostBarWidget boostBar;
    private Material deathMat;

    private bool initialized;
    private float displayedGold, displayedGems;
    private int lastGold, lastGems, lastDeaths;
    private float goldPop, gemPop, deathPop, deathFlash;

    private FieldInfo elapsedField, deathField;

    void Awake()
    {
        shader = Resources.Load<Shader>(ShaderResource);
        font = Resources.Load<TMP_FontAsset>(FontResource);

        elapsedField = typeof(GameManagerUI).GetField("elapsedTime", BindingFlags.NonPublic | BindingFlags.Instance);
        deathField = typeof(GameManagerUI).GetField("deathCount", BindingFlags.NonPublic | BindingFlags.Instance);

        BuildUI();
    }

    void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
    void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }
    void OnSceneLoaded(Scene scene, LoadSceneMode mode) { player = null; }

    // ------------------------------------------------------------------
    //  Dựng UI
    // ------------------------------------------------------------------

    private void BuildUI()
    {
        GameObject cgo = new GameObject("HUD_Canvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);

        canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        Transform root = cgo.transform;

        Color gold1 = new Color(1.0f, 0.90f, 0.45f), gold2 = new Color(0.60f, 0.27f, 0.05f);
        Color cyan1 = new Color(0.65f, 0.96f, 1.00f), cyan2 = new Color(0.10f, 0.40f, 0.72f);
        Color red1 = new Color(1.00f, 0.60f, 0.52f), red2 = new Color(0.50f, 0.10f, 0.10f);

        // --- Góc trái trên: đồng hồ + số lần chết ---
        Material m;
        timerRect = MakePill("Pill_Clock", root, new Vector2(0f, 1f), new Vector2(30f, 30f), new Vector2(350f, 84f), gold1, gold2, out m);
        MakeIcon(timerRect, 2f, 60f);
        timerText = MakeValueText(timerRect, "Clock_Value", "00:00.00", 46f, 60f, TextAlignmentOptions.MidlineLeft);

        deathRect = MakePill("Pill_Skull", root, new Vector2(0f, 1f), new Vector2(30f, 126f), new Vector2(220f, 72f), red1, red2, out deathMat);
        MakeIcon(deathRect, 3f, 52f);
        deathText = MakeValueText(deathRect, "Skull_Value", "0", 40f, 52f, TextAlignmentOptions.MidlineLeft);

        // --- Góc phải trên: Gold + Gems ---
        goldRect = MakePill("Pill_Gold", root, new Vector2(1f, 1f), new Vector2(30f, 30f), new Vector2(310f, 84f), gold1, gold2, out m);
        MakeIcon(goldRect, 0f, 60f);
        goldText = MakeValueText(goldRect, "Coin_Value", "0", 46f, 60f, TextAlignmentOptions.MidlineLeft);

        gemRect = MakePill("Pill_Gem", root, new Vector2(1f, 1f), new Vector2(30f, 126f), new Vector2(240f, 72f), cyan1, cyan2, out m);
        MakeIcon(gemRect, 1f, 52f);
        gemText = MakeValueText(gemRect, "Gem_Value", "0", 40f, 52f, TextAlignmentOptions.MidlineLeft);

        // --- Giữa dưới: power-up ---
        boostBar = new BoostBarWidget(root, font);

        springPill = MakePill("Pill_Spring", root, new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(460f, 72f),
                              new Color(0.75f, 1f, 0.55f), new Color(0.2f, 0.5f, 0.1f), out m);
        springText = MakeValueText(springPill, "Spring_Label", "SPRING JUMP READY", 34f, 0f, TextAlignmentOptions.Center);
        springText.rectTransform.offsetMin = new Vector2(10f, 0f);
        springText.rectTransform.offsetMax = new Vector2(-10f, 0f);

        springPill.gameObject.SetActive(false);
    }

    /// <summary>Tạo một khung kính. Pivot ở giữa để hiệu ứng nảy phóng từ tâm.</summary>
    private RectTransform MakePill(string name, Transform parent, Vector2 anchor, Vector2 margin, Vector2 size,
                                   Color borderLight, Color borderDark, out Material mat)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);

        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;

        float x = anchor.x < 0.25f ? margin.x + size.x * 0.5f
                : anchor.x > 0.75f ? -margin.x - size.x * 0.5f
                : margin.x;
        float y = anchor.y > 0.75f ? -margin.y - size.y * 0.5f : margin.y + size.y * 0.5f;
        rt.anchoredPosition = new Vector2(x, y);

        Image img = go.GetComponent<Image>();
        img.raycastTarget = false;

        mat = null;
        if (shader != null)
        {
            mat = new Material(shader);
            mat.SetFloat("_Mode", 3f);
            mat.SetFloat("_Aspect", size.x / size.y);
            mat.SetFloat("_Radius", 0.5f);
            mat.SetFloat("_BorderWidth", 0.045f);
            mat.SetColor("_BorderLight", borderLight);
            mat.SetColor("_BorderDark", borderDark);
            img.material = mat;
            img.color = Color.white;
        }
        else
        {
            img.color = new Color(0f, 0f, 0f, 0.6f);
        }

        return rt;
    }

    private void MakeIcon(RectTransform pill, float shape, float size)
    {
        if (shader == null) return;

        GameObject go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(pill, false);

        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = new Vector2(14f + size * 0.5f, 0f);

        Material mat = new Material(shader);
        mat.SetFloat("_Mode", 2f);
        mat.SetFloat("_Shape", shape);

        Image img = go.GetComponent<Image>();
        img.material = mat;
        img.color = Color.white;
        img.raycastTarget = false;
    }

    private TextMeshProUGUI MakeValueText(RectTransform pill, string name, string text, float size, float iconSize, TextAlignmentOptions align)
    {
        // Lưu ý: tên object KHÔNG chứa chữ Timer/Death để GameManagerUI không nhận nhầm
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(pill, false);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        if (font != null) t.font = font;
        t.outlineWidth = 0.22f;
        t.outlineColor = new Color32(35, 12, 6, 255);

        RectTransform rt = t.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        float left = iconSize > 0f ? 14f + iconSize + 14f : 10f;
        rt.offsetMin = new Vector2(left, 0f);
        rt.offsetMax = new Vector2(-16f, 0f);
        return t;
    }

    // ------------------------------------------------------------------
    //  Cập nhật mỗi khung hình
    // ------------------------------------------------------------------

    void Update()
    {
        bool inMenu = SceneManager.GetActiveScene().name == MenuSceneName;
        if (canvas.enabled == inMenu) canvas.enabled = !inMenu;
        if (inMenu) return;

        float dt = Time.unscaledDeltaTime;
        HideOldTexts();

        if (player == null) player = FindObjectOfType<PlayerController>();

        // ---- Đồng hồ và số lần chết (đọc từ GameManagerUI) ----
        GameManagerUI gm = GameManagerUI.instance;
        float elapsed = 0f;
        int deaths = lastDeaths;
        if (gm != null)
        {
            if (elapsedField != null) elapsed = (float)elapsedField.GetValue(gm);
            if (deathField != null) deaths = (int)deathField.GetValue(gm);
        }

        int minutes = Mathf.FloorToInt(elapsed / 60f);
        int seconds = Mathf.FloorToInt(elapsed % 60f);
        int cs = Mathf.FloorToInt((elapsed * 100f) % 100f);
        timerText.text = string.Format("{0:00}:{1:00}.{2:00}", minutes, seconds, cs);

        // ---- Tiền ----
        CurrencyManager cm = CurrencyManager.Instance;
        int gold = cm != null ? cm.Gold : 0;
        int gems = cm != null ? cm.Gems : 0;

        if (!initialized)
        {
            initialized = true;
            displayedGold = lastGold = gold;
            displayedGems = lastGems = gems;
            lastDeaths = deaths;
        }

        int goldGain = gold - lastGold;
        int gemGain = gems - lastGems;
        bool died = deaths > lastDeaths;
        lastGold = gold;
        lastGems = gems;
        lastDeaths = deaths;

        if (goldGain > 0)
        {
            goldPop = 1f;
            SpawnFloat("+" + goldGain, goldRect, new Color(1f, 0.9f, 0.35f));
        }
        if (gemGain > 0)
        {
            gemPop = 1f;
            SpawnFloat("+" + gemGain, gemRect, new Color(0.55f, 0.95f, 1f));
        }
        if (died)
        {
            deathPop = 1f;
            deathFlash = 1f;
        }

        displayedGold = Mathf.MoveTowards(displayedGold, gold, Mathf.Max(8f, Mathf.Abs(gold - displayedGold) * 6f) * dt);
        displayedGems = Mathf.MoveTowards(displayedGems, gems, Mathf.Max(8f, Mathf.Abs(gems - displayedGems) * 6f) * dt);

        goldText.text = Mathf.RoundToInt(displayedGold).ToString("N0");
        gemText.text = Mathf.RoundToInt(displayedGems).ToString("N0");
        deathText.text = deaths.ToString();

        goldPop = Mathf.MoveTowards(goldPop, 0f, dt * 3.5f);
        gemPop = Mathf.MoveTowards(gemPop, 0f, dt * 3.5f);
        deathPop = Mathf.MoveTowards(deathPop, 0f, dt * 3f);
        deathFlash = Mathf.MoveTowards(deathFlash, 0f, dt * 1.2f);

        goldRect.localScale = Vector3.one * (1f + 0.18f * goldPop);
        gemRect.localScale = Vector3.one * (1f + 0.18f * gemPop);
        deathRect.localScale = Vector3.one * (1f + 0.22f * deathPop);
        if (deathMat != null) deathMat.SetFloat("_Hover", deathFlash);

        // ---- Power-up ----
        if (boostBar != null) boostBar.Tick(player, Time.unscaledDeltaTime);

        springPill.gameObject.SetActive(player != null && player.IsSpringArmed);
    }

    // Ẩn 2 dòng TIME / DEATHS cũ (GameManagerUI vẫn cập nhật chúng, ta chỉ không hiển thị)
    private void HideOldTexts()
    {
        GameManagerUI gm = GameManagerUI.instance;
        if (gm == null) return;

        if (gm.timerText != null && gm.timerText.gameObject.activeSelf)
            gm.timerText.gameObject.SetActive(false);
        if (gm.deathText != null && gm.deathText.gameObject.activeSelf)
            gm.deathText.gameObject.SetActive(false);
    }

    private Material floatMat;

    private void SpawnFloat(string text, RectTransform pill, Color color)
    {
        if (canvas == null || pill == null) return;
        GameObject go = new GameObject("FloatText", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);

        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = pill.anchorMin;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(200f, 60f);
        rt.anchoredPosition = pill.anchoredPosition + new Vector2(-(pill.sizeDelta.x * 0.5f + 90f), 0f);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        HUDFloatText f = go.AddComponent<HUDFloatText>();
        f.Init(t, new Vector2(0f, 70f), 1.1f);

        if (font == null) font = TMP_Settings.defaultFontAsset;
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = 44f;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        if (t.font != null && t.fontSharedMaterial != null)
        {
            try
            {
                if (floatMat == null)
                {
                    floatMat = new Material(t.fontSharedMaterial);
                    floatMat.EnableKeyword("OUTLINE_ON");
                    floatMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.25f);
                    floatMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(35, 12, 6, 255));
                }
                t.fontSharedMaterial = floatMat;
            }
            catch (System.Exception)
            {
            }
        }
    }
}
