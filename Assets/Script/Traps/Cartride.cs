using TMPro;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.UI;

/// <summary>
/// Gắn vào xe goòng (cùng object với Spline Animate và Cart Carrier).
///  - Xe đứng im ở vạch xuất phát. Nhân vật tới gần -> hiện chỉ dẫn phím F. Bấm F: vào xe, xe chạy.
///  - Tới cuối đường (Loop Mode = Once): xe dừng, hiện chỉ dẫn "F - GET OFF". Bấm F: nhân vật bước xuống.
/// Chỉ dẫn tự dựng bằng code (không cần asset hay UI trong scene).
/// </summary>
[RequireComponent(typeof(SplineAnimate))]
// CART RIDE: điều khiển việc lên/xuống xe goòng, xe chạy trên ray bằng package Unity Splines (SplineAnimate).
// Dùng máy trạng thái 4 bước: Idle (chờ) -> Riding (đang chạy) -> Arrived (tới nơi) -> Done (đã xuống).
public class CartRide : MonoBehaviour
{
    [Header("Điều khiển")]
    public KeyCode rideKey = KeyCode.F;
    [Tooltip("Nhân vật cách xe tối đa bao nhiêu mét (tính từ mép xe) thì hiện chỉ dẫn")]
    public float promptRange = 3.5f;
    public float promptHeight = 3f;

    [Header("Chữ trên chỉ dẫn")]
    public string promptTitle = "MINECART";
    public string rideAction = "RIDE";
    public string exitAction = "GET OFF";

    [Header("Khi tới nơi (Loop Mode của Spline Animate = Once)")]
    public string arrivedTitle = "ARRIVED";
    public string arrivedSub = "KEEP CLIMBING";
    [Tooltip("Nơi nhân vật đứng khi xuống xe. Để trống = phía trước xe một đoạn (xem Exit Distance)")]
    public Transform exitPoint;
    public float exitDistance = 2.8f;

    // Các trạng thái của xe
    private enum State { Idle, Riding, Arrived, Done }
    private State state = State.Idle;

    private SplineAnimate animate;
    private CartCarrier carrier;
    private PlayerController player;
    private CharacterController cc;
    private bool initialized;

    // ---- giao diện chỉ dẫn ----
    private GameObject uiRoot;
    private CanvasGroup uiGroup;
    private RectTransform panel, keyTop, ring;
    private Image ringImage;
    private TextMeshProUGUI titleText, actionText;
    private float uiAlpha;
    private float pressTimer;
    private bool uiExitMode;

    private static readonly Color Amber = new Color(1f, 0.78f, 0.2f);

    void Awake()
    {
        animate = GetComponent<SplineAnimate>();
        carrier = GetComponent<CartCarrier>();
    }

    // Dựng giao diện "bấm F", đưa xe về đầu ray
    void Start()
    {
        BuildPrompt();
        animate.Restart(false);   // về vạch xuất phát, không tự chạy
        // Đăng ký sự kiện: SplineAnimate chạy hết ray thì tự gọi OnCompleted
        animate.Completed += OnCompleted;
    }

    void OnDestroy()
    {
        if (animate != null) animate.Completed -= OnCompleted;
        if (uiRoot != null) Destroy(uiRoot);
    }

    // Mỗi khung hình: tìm người chơi, kiểm tra có đứng gần xe không để hiện nút F
    void Update()
    {
        if (!initialized)
        {
            initialized = true;
            if (carrier != null) carrier.SetWalls(false);
            animate.Pause();
        }

        if (player == null)
        {
            player = FindObjectOfType<PlayerController>();
            if (player != null) cc = player.GetComponent<CharacterController>();
        }

        bool show = false;
        if (player != null && cc != null && cc.enabled && (state == State.Idle || state == State.Arrived))
        {
            // Hiện chỉ dẫn khi người chơi ở gần xe theo chiều ngang và chiều cao
            show = HorizontalDistanceToCart(player.transform.position) <= promptRange && VerticalDistanceToCart(player.transform.position) <= promptHeight;

            if (show && Input.GetKeyDown(rideKey))
            {
                pressTimer = 0.18f;
                // Bấm F: đang chờ thì lên xe, đã tới nơi thì xuống xe
                if (state == State.Idle) Board(); else GetOff();
            }
        }

        UpdatePrompt(show, state == State.Arrived);
    }

    private float VerticalDistanceToCart(Vector3 p)
    {
        Vector3 c = carrier != null ? carrier.FloorCenterWorld() : transform.position;
        return Mathf.Abs(p.y - c.y);
    }

    private float HorizontalDistanceToCart(Vector3 p)
    {
        Vector3 c = carrier != null ? carrier.FloorCenterWorld() : transform.position;
        return Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z)) - 1.2f;
    }

    // ------------------------------------------------------------------
    //  Lên và xuống xe
    // ------------------------------------------------------------------

    // Lên xe: dịch chuyển người chơi vào giữa lòng xe, bật tường, cho xe chạy
    private void Board()
    {
        state = State.Riding;

        Vector3 spot = carrier != null ? carrier.FloorCenterWorld() : transform.position + Vector3.up;
        Teleport(spot, transform.eulerAngles.y);

        if (carrier != null) carrier.SetWalls(true);
        // Bắt đầu chạy theo đường spline
        animate.Play();
    }

    // Xe tới cuối ray: tắt tường, hiện thông báo ARRIVED
    private void OnCompleted()
    {
        if (state != State.Riding) return;
        state = State.Arrived;
        RewardBook.Report("cart");
        if (carrier != null) carrier.SetWalls(false);
        CheckpointManager.ShowToast(arrivedTitle, arrivedSub);
    }

    // Xuống xe: đặt người chơi xuống đất phía trước xe
    private void GetOff()
    {
        state = State.Done;

        Vector3 target;
        float yaw = transform.eulerAngles.y;
        if (exitPoint != null)
        {
            target = exitPoint.position;
            yaw = exitPoint.eulerAngles.y;
        }
        else
        {
            Vector3 flat = transform.forward; flat.y = 0f; flat.Normalize();
            target = FindGround(transform.position + flat * exitDistance);
        }

        Teleport(target, yaw);
    }

    /// <summary>Tìm mặt đất dưới điểm cho trước (bỏ qua chính chiếc xe).</summary>
    // Bắn tia xuống tìm mặt đất (bỏ qua chính chiếc xe và người chơi)
    private Vector3 FindGround(Vector3 around)
    {
        Vector3 start = around + Vector3.up * 4f;
        RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 point = around + Vector3.up * 0.3f;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider.transform.IsChildOf(transform)) continue;
            if (player != null && hits[i].collider.transform.IsChildOf(player.transform)) continue;
            if (hits[i].distance < best) { best = hits[i].distance; point = hits[i].point + Vector3.up * 0.1f; found = true; }
        }
        if (!found && carrier != null) point = new Vector3(around.x, carrier.FloorCenterWorld().y, around.z);
        return point;
    }

    // Tắt CharacterController, đặt vị trí, bật lại (bắt buộc khi dịch chuyển CharacterController)
    private void Teleport(Vector3 pos, float yaw)
    {
        cc.enabled = false;
        player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        cc.enabled = true;
        Physics.SyncTransforms();
    }

    // ------------------------------------------------------------------
    //  Chỉ dẫn "Bấm F"
    // ------------------------------------------------------------------

    // Hiệu ứng giao diện: mờ dần, trượt lên, phím lún khi bấm, vòng sáng lan ra
    private void UpdatePrompt(bool show, bool exitMode)
    {
        if (uiGroup == null) return;

        if (exitMode != uiExitMode)
        {
            uiExitMode = exitMode;
            actionText.text = exitMode ? exitAction : rideAction;
        }

        uiAlpha = Mathf.MoveTowards(uiAlpha, show ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        uiGroup.alpha = uiAlpha;

        // Trượt lên khi hiện
        float e = 1f - (1f - uiAlpha) * (1f - uiAlpha);
        panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(150f, 190f, e));
        panel.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);

        // Phím lún xuống khi bấm
        pressTimer = Mathf.Max(0f, pressTimer - Time.unscaledDeltaTime);
        float down = pressTimer > 0f ? 6f : 0f;
        keyTop.anchoredPosition = new Vector2(0f, 6f - down);

        // Vòng sáng lan ra
        float c = (Time.unscaledTime * 0.9f) % 1f;
        ring.localScale = Vector3.one * Mathf.Lerp(0.9f, 1.7f, c);
        ringImage.color = new Color(Amber.r, Amber.g, Amber.b, (1f - c) * 0.55f);
    }

    private void BuildPrompt()
    {
        Sprite round = MakeRoundedSprite(64, 22);
        Sprite ringSprite = MakeRingSprite(128, 0.82f);

        uiRoot = new GameObject("Ride_Prompt_Canvas", typeof(RectTransform));
        Canvas canvas = uiRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 55;
        CanvasScaler scaler = uiRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        Vector2 size = new Vector2(430f, 104f);

        // Khung chung (có CanvasGroup để mờ dần)
        GameObject root = new GameObject("Ride_Panel", typeof(RectTransform), typeof(CanvasGroup));
        root.transform.SetParent(uiRoot.transform, false);
        panel = (RectTransform)root.transform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = size;
        panel.anchoredPosition = new Vector2(0f, 150f);
        uiGroup = root.GetComponent<CanvasGroup>();
        uiGroup.alpha = 0f;
        uiGroup.blocksRaycasts = false;
        uiGroup.interactable = false;

        // Bóng đổ
        Slice(root.transform, "Shadow", round, new Color(0f, 0f, 0f, 0.35f), size + new Vector2(18f, 18f), new Vector2(0f, -8f));
        // Viền vàng
        Slice(root.transform, "Border", round, new Color(Amber.r, Amber.g, Amber.b, 0.95f), size + new Vector2(4f, 4f), Vector2.zero);
        // Nền kính tối
        Slice(root.transform, "Back", round, new Color(0.06f, 0.075f, 0.11f, 0.92f), size, Vector2.zero);
        // Vệt sáng mờ phía trên (cảm giác kính)
        Slice(root.transform, "Shine", round, new Color(1f, 1f, 1f, 0.06f), new Vector2(size.x - 14f, size.y * 0.45f), new Vector2(0f, size.y * 0.22f));

        // ---- Phím F ----
        GameObject keyHolder = new GameObject("Ride_KeyHolder", typeof(RectTransform));
        keyHolder.transform.SetParent(root.transform, false);
        RectTransform kh = (RectTransform)keyHolder.transform;
        kh.anchorMin = kh.anchorMax = new Vector2(0f, 0.5f);
        kh.pivot = new Vector2(0.5f, 0.5f);
        kh.sizeDelta = new Vector2(70f, 70f);
        kh.anchoredPosition = new Vector2(62f, 0f);

        // vòng sáng
        GameObject rg = new GameObject("Ride_Ring", typeof(RectTransform), typeof(Image));
        rg.transform.SetParent(keyHolder.transform, false);
        ring = (RectTransform)rg.transform;
        ring.sizeDelta = new Vector2(84f, 84f);
        ringImage = rg.GetComponent<Image>();
        ringImage.sprite = ringSprite;
        ringImage.raycastTarget = false;

        // thân phím (tối) + mặt phím (sáng) tạo cảm giác nổi
        Slice(keyHolder.transform, "KeyBase", round, new Color(0.62f, 0.38f, 0.05f), new Vector2(64f, 64f), new Vector2(0f, -1f));
        keyTop = Slice(keyHolder.transform, "KeyTop", round, new Color(1f, 0.84f, 0.32f), new Vector2(64f, 62f), new Vector2(0f, 6f));

        TextMeshProUGUI keyText = MakeText(keyTop, "Ride_KeyText", 42f, new Color(0.25f, 0.13f, 0f), TextAlignmentOptions.Center);
        keyText.text = rideKey.ToString();
        keyText.outlineWidth = 0f;
        keyText.characterSpacing = 0f;
        Stretch(keyText.rectTransform, 0f, 2f);

        // ---- Chữ ----
        titleText = MakeText(root.transform, "Ride_Title", 20f, new Color(0.7f, 0.78f, 0.9f), TextAlignmentOptions.BottomLeft);
        titleText.text = promptTitle;
        titleText.fontStyle = FontStyles.Normal;
        titleText.characterSpacing = 8f;
        titleText.outlineWidth = 0f;
        RectTransform tr = titleText.rectTransform;
        tr.anchorMin = new Vector2(0f, 0.5f); tr.anchorMax = new Vector2(1f, 1f);
        tr.offsetMin = new Vector2(120f, 0f); tr.offsetMax = new Vector2(-24f, -10f);

        actionText = MakeText(root.transform, "Ride_Action", 40f, Color.white, TextAlignmentOptions.TopLeft);
        actionText.text = rideAction;
        actionText.characterSpacing = 6f;
        RectTransform ar = actionText.rectTransform;
        ar.anchorMin = new Vector2(0f, 0f); ar.anchorMax = new Vector2(1f, 0.55f);
        ar.offsetMin = new Vector2(120f, 8f); ar.offsetMax = new Vector2(-24f, 0f);
    }

    private static RectTransform Slice(Transform parent, string name, Sprite sprite, Color color, Vector2 size, Vector2 pos)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform r = (RectTransform)go.transform;
        r.sizeDelta = size;
        r.anchoredPosition = pos;
        Image im = go.GetComponent<Image>();
        im.sprite = sprite;
        im.type = Image.Type.Sliced;
        im.color = color;
        im.raycastTarget = false;
        return r;
    }

    private static void Stretch(RectTransform r, float x, float y)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(x, y); r.offsetMax = new Vector2(-x, y);
    }

    private static TextMeshProUGUI MakeText(Transform parent, string name, float size, Color color, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = ""; // KHÔNG để null: GameManagerUI.FindUITexts() đọc t.text.Contains(...) trên mọi chữ
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        t.characterSpacing = 3f;
        t.outlineWidth = 0.18f;
        t.outlineColor = new Color32(10, 12, 20, 255);
        return t;
    }

    // ------------------------------------------------------------------
    //  Sprite tự vẽ
    // ------------------------------------------------------------------

    private static Sprite MakeRoundedSprite(int n, int radius)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float cx = Mathf.Clamp(px, radius, n - radius);
                float cy = Mathf.Clamp(py, radius, n - radius);
                float d = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                float a = Mathf.Clamp01(radius - d + 0.5f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
            new Vector4(radius, radius, radius, radius));
    }

    private static Sprite MakeRingSprite(int n, float inner)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        float r = n * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float edge = Mathf.Clamp01((1f - d) * 18f);
                float inside = Mathf.Clamp01((d - inner) * 18f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, edge * inside));
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.9f);
        Vector3 p;
        if (exitPoint != null) p = exitPoint.position;
        else { Vector3 f = transform.forward; f.y = 0f; p = transform.position + f.normalized * exitDistance; }
        Gizmos.DrawWireSphere(p, 0.4f);
        Gizmos.DrawLine(transform.position, p);
    }
}