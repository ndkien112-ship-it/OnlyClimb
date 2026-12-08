using UnityEngine;
using UnityEngine.SceneManagement;

// SLOW MOTION: giữ chuột phải để làm chậm thời gian, có thanh năng lượng giới hạn.
public class SlowMotion : MonoBehaviour
{
    // Mức slow-mo hiện tại 0..1, static để camera và âm thanh đọc được
    public static float Amount { get; private set; }

    // Chậm còn 30% tốc độ; năng lượng tối đa 3.5 giây; hồi nhanh khi đứng đất, chậm khi trên không
    public float slowScale = 0.3f;
    public float maxEnergy = 3.5f;
    public float rechargeGround = 0.9f;
    public float rechargeAir = 0.2f;
    public float enterSpeed = 6f;
    public float exitSpeed = 7f;

    float energy;
    bool active;
    bool touched;
    CharacterController body;
    float baseFixed;
    float barAlpha;
    static Texture2D vignette, white;

    // Tự gắn script vào nhân vật khi load scene
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        Attach();
    }

    static void OnLoaded(Scene s, LoadSceneMode m)
    {
        Attach();
    }

    static void Attach()
    {
        PlayerController p = FindObjectOfType<PlayerController>();
        if (p != null && p.GetComponent<SlowMotion>() == null) p.gameObject.AddComponent<SlowMotion>();
    }

    // Đầy năng lượng khi bắt đầu, lưu fixedDeltaTime gốc 0.02 giây
    void Start()
    {
        energy = maxEnergy;
        body = GetComponent<CharacterController>();
        baseFixed = 0.02f;
        Amount = 0f;
    }

    // Mỗi khung hình: đọc chuột phải, trừ/hồi năng lượng, đổi Time.timeScale
    void Update()
    {
        if (PauseMenu.Paused || Time.timeScale <= 0f) return;
        // Dùng thời gian THẬT (không bị slow-mo ảnh hưởng) để đếm năng lượng
        float dt = Time.unscaledDeltaTime;

        // Giữ chuột phải và còn năng lượng thì bật slow-mo
        bool want = Input.GetMouseButton(1) && energy > 0.05f;
        if (want && !active)
        {
            active = true;
            // Tiếng vút trầm khi vào slow-mo, tiếng vút cao khi ra
            AudioManager.Get().Play("menu_whoosh", 0.7f, 0.6f);
        }
        else if (!want && active)
        {
            active = false;
            AudioManager.Get().Play("menu_whoosh", 0.5f, 1.25f);
        }

        bool grounded = body != null && body.isGrounded;
        // Đang dùng thì trừ năng lượng, không dùng thì hồi lại (trên không hồi chậm để chống lạm dụng)
        if (active) energy = Mathf.Max(0f, energy - dt);
        else energy = Mathf.Min(maxEnergy, energy + dt * (grounded ? rechargeGround : rechargeAir));

        // Tăng/giảm Amount dần dần để vào/ra slow-mo mượt
        Amount = Mathf.MoveTowards(Amount, active ? 1f : 0f, dt * (active ? enterSpeed : exitSpeed));
        if (Amount > 0f || touched)
        {
            // Smoothstep cho đường chuyển mượt
            float k = Amount * Amount * (3f - 2f * Amount);
            float scale = Mathf.Lerp(1f, slowScale, k);
            // timeScale làm chậm mọi thứ dùng Time.deltaTime: nhân vật, bẫy, quái, hạt
            Time.timeScale = scale;
            // Chỉnh fixedDeltaTime theo tỉ lệ để vật lý vẫn mượt, không bị giật
            Time.fixedDeltaTime = baseFixed * scale;
            touched = Amount > 0f;
        }

        bool show = active || energy < maxEnergy - 0.01f;
        barAlpha = Mathf.MoveTowards(barAlpha, show ? 1f : 0f, dt * 3f);
    }

    // Tắt script thì trả thời gian về bình thường
    void OnDisable()
    {
        if (Amount > 0f || touched)
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = baseFixed > 0f ? baseFixed : 0.02f;
        }
        Amount = 0f;
        touched = false;
    }

    // Tạo texture viền tối quanh màn hình bằng code
    static Texture2D Vignette()
    {
        if (vignette != null) return vignette;
        const int n = 128;
        vignette = new Texture2D(n, n, TextureFormat.RGBA32, false);
        vignette.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.45f) / 0.75f);
                vignette.SetPixel(x, y, new Color(1f, 1f, 1f, d * d));
            }
        vignette.Apply();
        return vignette;
    }

    static Texture2D White()
    {
        if (white == null)
        {
            white = new Texture2D(1, 1);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
        }
        return white;
    }

    // Vẽ viền xanh khi slow-mo và thanh năng lượng ở dưới màn hình
    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (Amount > 0.01f)
        {
            GUI.color = new Color(0.35f, 0.65f, 1f, 0.55f * Amount);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Vignette());
            GUI.color = new Color(0.4f, 0.7f, 1f, 0.06f * Amount);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), White());
        }
        if (barAlpha <= 0.01f) return;

        float s = Screen.height / 1080f;
        float w = 360f * s, h = 16f * s;
        float x = (Screen.width - w) * 0.5f, y = Screen.height - 120f * s;
        // Tỉ lệ năng lượng còn lại, quyết định độ dài và màu thanh (đỏ khi sắp hết)
        float k = energy / maxEnergy;
        GUI.color = new Color(0f, 0f, 0f, 0.55f * barAlpha);
        GUI.DrawTexture(new Rect(x - 4f * s, y - 4f * s, w + 8f * s, h + 8f * s), White());
        Color fill = Color.Lerp(new Color(1f, 0.35f, 0.3f), new Color(0.35f, 0.85f, 1f), Mathf.Clamp01(k * 2f));
        fill.a = barAlpha;
        GUI.color = fill;
        GUI.DrawTexture(new Rect(x, y, w * k, h), White());
        GUI.color = new Color(1f, 1f, 1f, 0.9f * barAlpha);
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontStyle = FontStyle.Bold;
        st.fontSize = Mathf.RoundToInt(18f * s);
        GUI.Label(new Rect(x, y - 30f * s, w, 26f * s), active ? "SLOW MOTION" : "HOLD RIGHT MOUSE: SLOW MOTION", st);
        GUI.color = Color.white;
    }
}
