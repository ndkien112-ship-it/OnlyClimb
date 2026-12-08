using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Quản lý checkpoint cho game chạy liền một scene.
///  - Nhớ checkpoint gần nhất (vị trí + hướng nhìn).
///  - Khi scene được load lại (sau khi chết ở dung nham), đưa nhân vật về đúng checkpoint thay vì về đầu màn.
///  - Hiện thông báo "CHECKPOINT" ở giữa trên màn hình.
///  - Quay về Main menu thì xóa checkpoint (lượt chơi mới bắt đầu từ đầu).
/// Tự khởi tạo khi game chạy, không cần gắn vào scene. Đồng hồ và số lần chết vẫn chạy liên tục
/// vì GameManagerUI vốn đã giữ qua các lần load lại.
/// </summary>
// Mẫu SINGLETON + DontDestroyOnLoad: chỉ có 1 bản, sống qua mọi lần load lại scene
public class CheckpointManager : MonoBehaviour
{
    private const string MenuSceneName = "Main menu";

    // ---- Trạng thái checkpoint (giữ qua các lần load lại scene) ----
    // Dữ liệu checkpoint để "static" nên không bị mất khi scene bị load lại sau khi chết
    private static bool has;
    private static int order;
    private static string sceneName;
    private static Vector3 position;
    private static float yaw;

    private static bool planted;
    private static string plantScene;
    private static Vector3 plantPos;
    private static float plantYaw;

    public static bool HasPlanted { get { return planted; } }
    public static string PlantedScene { get { return plantScene; } }
    public static Vector3 PlantedPosition { get { return plantPos; } }

    // Lưu điểm hồi sinh tạm từ cờ cắm tay (phím E)
    public static void Plant(string scene, Vector3 spawnPosition, float spawnYaw)
    {
        planted = true;
        plantScene = scene;
        plantPos = spawnPosition;
        plantYaw = spawnYaw;
    }

    private static CheckpointManager instance;

    /// <summary>Số thứ tự checkpoint cao nhất đã đạt (0 = chưa có).</summary>
    public static int CurrentOrder { get { return has ? order : 0; } }

    // ---- Thông báo ----
    private RectTransform toastRect;
    private CanvasGroup toastGroup;
    private TextMeshProUGUI toastTitle, toastSub;
    private Coroutine toastRoutine;

    // Tự tạo object quản lý khi game chạy, đánh dấu DontDestroyOnLoad để không bị xoá khi đổi scene
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        GameObject go = new GameObject("OnlyClimb_Checkpoints");
        DontDestroyOnLoad(go);
        go.AddComponent<CheckpointManager>();
    }

    // ------------------------------------------------------------------
    //  API
    // ------------------------------------------------------------------

    // Gọi khi chạm checkpoint: ghi lại scene, vị trí, hướng nhìn để hồi sinh
    public static void Reach(int checkpointOrder, string scene, Vector3 spawnPosition, float spawnYaw)
    {
        has = true;
        order = checkpointOrder;
        sceneName = scene;
        position = spawnPosition;
        yaw = spawnYaw;

        // Đã leo cao hơn cờ cắm tay thì thu hồi cờ, trả lại cờ cho người chơi
        if (planted && scene == plantScene && spawnPosition.y >= plantPos.y - 0.5f)
        {
            planted = false;
            PortableCheckpoint.Refund();
        }
    }

    // Về menu thì xoá hết, lượt chơi mới bắt đầu từ đầu
    public static void Clear()
    {
        has = false;
        order = 0;
        sceneName = null;
        planted = false;
        frozenLava.Clear();
    }

    // ---- Dung nham ngừng dâng ----
    private static readonly System.Collections.Generic.Dictionary<string, float> frozenLava =
        new System.Collections.Generic.Dictionary<string, float>();

    /// <summary>Dừng mọi LavaRiser đang dâng và nhớ độ cao hiện tại của chúng.</summary>
    // Dừng dung nham: tắt mọi LavaRiser và nhớ độ cao của chúng vào Dictionary (theo tên object)
    public static void FreezeLava()
    {
        LavaRiser[] lavas = FindObjectsOfType<LavaRiser>();
        for (int i = 0; i < lavas.Length; i++)
        {
            lavas[i].enabled = false;
            frozenLava[lavas[i].gameObject.name] = lavas[i].transform.position.y;
        }
        Debug.Log("[Checkpoint] Đã dừng " + lavas.Length + " dung nham (LavaRiser)");
    }

    /// <summary>Sau khi load lại scene: giữ dung nham đứng yên ở độ cao đã dừng (không dâng lại từ đầu).</summary>
    // Sau khi load lại scene: đặt dung nham về đúng độ cao đã dừng
    public static void ApplyFrozenLava()
    {
        if (frozenLava.Count == 0) return;

        LavaRiser[] lavas = FindObjectsOfType<LavaRiser>();
        for (int i = 0; i < lavas.Length; i++)
        {
            float y;
            if (!frozenLava.TryGetValue(lavas[i].gameObject.name, out y)) continue;

            lavas[i].enabled = false;
            Vector3 p = lavas[i].transform.position;
            lavas[i].transform.position = new Vector3(p.x, y, p.z);
        }
        Physics.SyncTransforms();
    }

    // Hiện thông báo lớn giữa màn hình (CHECKPOINT, ARRIVED...)
    public static void ShowToast(string title, string sub)
    {
        if (instance != null) instance.StartToast(title, sub);
    }

    // ------------------------------------------------------------------
    //  Vòng đời
    // ------------------------------------------------------------------

    // Nếu đã có bản khác thì tự huỷ (singleton); đăng ký sự kiện sceneLoaded
    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        BuildToast();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            instance = null;
        }
    }

    // Sự kiện mỗi lần scene load xong: quyết định đặt nhân vật ở đâu
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == MenuSceneName)
        {
            Clear(); // về menu = bắt đầu lượt chơi mới
            return;
        }

        // Ưu tiên hồi sinh ở cờ cắm tay nếu có
        if (planted && scene.name == plantScene)
        {
            planted = false;
            RespawnAt(plantPos, plantYaw);
            PortableCheckpoint.MarkUsed(plantPos);
            return;
        }

        // Không có cờ thì hồi sinh ở checkpoint đã lưu
        if (has && scene.name == sceneName) Respawn();
    }

    /// <summary>
    /// Đưa nhân vật về checkpoint ngay lúc scene vừa load (trước khung hình đầu tiên)
    /// nên camera không bị lướt dài từ điểm xuất phát.
    /// </summary>
    private static void Respawn()
    {
        RespawnAt(position, yaw);
    }

    // Đặt nhân vật về điểm hồi sinh
    private static void RespawnAt(Vector3 position, float yaw)
    {
        PlayerController player = FindObjectOfType<PlayerController>();
        if (player == null) return;

        CharacterController cc = player.GetComponent<CharacterController>();
        // Phải tắt CharacterController trước khi dịch chuyển, nếu không nó sẽ ghi đè vị trí
        if (cc != null) cc.enabled = false;

        player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        if (cc != null) cc.enabled = true;
        // Đồng bộ ngay vị trí mới cho hệ thống vật lý
        Physics.SyncTransforms();
    }

    // ------------------------------------------------------------------
    //  Thông báo trên màn hình
    // ------------------------------------------------------------------

    // Dựng giao diện thông báo bằng code (Canvas, TextMeshPro)
    private void BuildToast()
    {
        GameObject cgo = new GameObject("Toast_Canvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);

        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;

        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        Vector2 size = new Vector2(600f, 104f);

        GameObject pill = new GameObject("Toast_Pill", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        pill.transform.SetParent(cgo.transform, false);
        toastRect = (RectTransform)pill.transform;
        toastRect.anchorMin = toastRect.anchorMax = new Vector2(0.5f, 1f);
        toastRect.pivot = new Vector2(0.5f, 0.5f);
        toastRect.sizeDelta = size;
        toastRect.anchoredPosition = new Vector2(0f, -100f);
        toastGroup = pill.GetComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;
        toastGroup.interactable = false;

        Image img = pill.GetComponent<Image>();
        img.raycastTarget = false;

        // Khung kính cùng phong cách với HUD (nếu có shader), không thì nền tối đơn giản
        Shader shader = Resources.Load<Shader>("LavaButtonUI");
        if (shader != null)
        {
            Material mat = new Material(shader);
            mat.SetFloat("_Mode", 3f);
            mat.SetFloat("_Aspect", size.x / size.y);
            mat.SetFloat("_Radius", 0.5f);
            mat.SetFloat("_BorderWidth", 0.045f);
            mat.SetColor("_BorderLight", new Color(0.7f, 1f, 0.78f));
            mat.SetColor("_BorderDark", new Color(0.08f, 0.5f, 0.28f));
            img.material = mat;
            img.color = Color.white;
        }
        else
        {
            img.color = new Color(0f, 0f, 0f, 0.7f);
        }

        toastTitle = MakeText(pill.transform, "Toast_Title", 42f, new Color(0.85f, 1f, 0.88f));
        RectTransform tr = toastTitle.rectTransform;
        tr.anchorMin = new Vector2(0f, 0.45f);
        tr.anchorMax = new Vector2(1f, 1f);
        tr.offsetMin = new Vector2(20f, 0f);
        tr.offsetMax = new Vector2(-20f, -8f);

        toastSub = MakeText(pill.transform, "Toast_Sub", 30f, new Color(1f, 0.85f, 0.35f));
        RectTransform sr = toastSub.rectTransform;
        sr.anchorMin = new Vector2(0f, 0f);
        sr.anchorMax = new Vector2(1f, 0.5f);
        sr.offsetMin = new Vector2(20f, 8f);
        sr.offsetMax = new Vector2(-20f, 0f);
    }

    private static TextMeshProUGUI MakeText(Transform parent, string name, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = ""; // KHÔNG để null: GameManagerUI.FindUITexts() đọc t.text.Contains(...) trên mọi chữ trong scene
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        t.characterSpacing = 4f;
        t.outlineWidth = 0.22f;
        t.outlineColor = new Color32(8, 24, 14, 255);
        return t;
    }

    private void StartToast(string title, string sub)
    {
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastTitle.text = title;
        toastSub.text = sub;
        toastRoutine = StartCoroutine(ToastRoutine());
    }

    // Coroutine: hiện thông báo, chờ 2.6 giây (thời gian thật), rồi mờ dần
    private IEnumerator ToastRoutine()
    {
        const float restY = -100f;
        const float startY = 40f;

        // Trượt xuống và hiện dần
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            float u = t / 0.4f;
            float e = 1f - (1f - u) * (1f - u);
            toastGroup.alpha = e;
            toastRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(startY, restY, e));
            toastRect.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, e);
            yield return null;
        }
        toastGroup.alpha = 1f;
        toastRect.anchoredPosition = new Vector2(0f, restY);
        toastRect.localScale = Vector3.one;

        yield return new WaitForSecondsRealtime(2.6f);

        // Mờ dần và trượt lên
        for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
        {
            float u = t / 0.5f;
            toastGroup.alpha = 1f - u;
            toastRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(restY, restY + 30f, u));
            yield return null;
        }
        toastGroup.alpha = 0f;
        toastRoutine = null;
    }
}
