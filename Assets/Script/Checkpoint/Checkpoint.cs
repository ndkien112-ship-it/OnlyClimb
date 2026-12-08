using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gắn vào bệ đích của mỗi chặng (ví dụ AncientRuneStone) để biến nó thành checkpoint.
///  - Nhân vật đứng lên bệ: lưu checkpoint, thưởng Gold, hiện thông báo, bắn pháo hoa nhỏ.
///  - Chết ở dung nham: hồi sinh đúng tại checkpoint gần nhất (xem CheckpointManager).
///  - Tick "Rise After Activate": bệ chở nhân vật bay lên như thang máy rồi dừng ở vùng đất mới.
///    Checkpoint được lưu ở TRÊN cao (khi bệ đã dừng), nên chết rồi vẫn hồi sinh ở vùng mới.
///  - Tick "Is Final" cho bệ đích CUỐI CÙNG: dừng đồng hồ, bắn pháo hoa lớn, rồi quay về Main menu.
/// Vùng nhận nhân vật tự tạo theo kích thước bệ, nên không cần tự đặt collider trigger.
/// </summary>
public class Checkpoint : MonoBehaviour
{
    [Header("Checkpoint")]
    [Tooltip("Thứ tự trong màn chơi: 1, 2, 3... Bệ nào có số lớn hơn thì ghi đè bệ nhỏ hơn.")]
    public int order = 1;
    [Tooltip("Tick cho bệ đích cuối cùng của cả game")]
    public bool isFinal = false;
    [Tooltip("Gold thưởng khi chạm lần đầu")]
    public int bonusGold = 50;

    [Tooltip("Dung nham ngừng dâng ngay khi chạm bệ này (dùng cho bệ cuối chặng, trước khi sang vùng vòng bo thu hẹp)")]
    public bool stopLavaRising = true;

    [Header("Thang máy (tùy chọn)")]
    [Tooltip("Sau khi chạm, bệ chở nhân vật bay lên rồi dừng lại")]
    public bool riseAfterActivate = false;
    [Tooltip("Số mét bệ bay lên")]
    public float riseHeight = 25f;
    [Tooltip("Thời gian bay lên (giây). Càng lớn càng chậm và êm")]
    public float riseDuration = 7f;
    [Tooltip("Chờ bao lâu sau khi chạm thì bắt đầu bay")]
    public float riseDelay = 1.2f;
    [Tooltip("Dòng chữ hiện khi tới nơi (để trống nếu không muốn)")]
    public string arrivalTitle = "LEVEL 2";
    public string arrivalSub = "THE CLIMB CONTINUES";

    [Header("Tùy chọn")]
    [Tooltip("Để trống = hồi sinh ngay chỗ nhân vật đứng lúc chạm. Kéo một object rỗng vào đây nếu muốn hồi sinh đúng một điểm cố định (không dùng với thang máy).")]
    public Transform respawnPoint;
    public Color activeLightColor = new Color(0.4f, 1f, 0.6f);

    [Header("Chỉ dùng cho bệ cuối (Is Final)")]
    public string finalSceneName = "Main menu";
    public float finalDelay = 10f;

    private bool activated;
    private Light stoneLight;
    private Vector3 startPos;
    private Bounds startBounds;

    // Tự tạo vùng trigger phủ mặt trên bệ theo kích thước mô hình, không cần đặt collider bằng tay
    void Awake()
    {
        startPos = transform.position;

        // Kích thước bệ lấy từ các MeshRenderer (bỏ qua hạt / ánh sáng)
        Bounds b = new Bounds(transform.position, Vector3.one * 2f);
        MeshRenderer[] rs = GetComponentsInChildren<MeshRenderer>();
        if (rs.Length > 0)
        {
            b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        }
        startBounds = b;

        // Vùng trigger: phủ mặt trên bệ và cao thêm khoảng 2 mét
        const float height = 2.6f;
        Vector3 worldCenter = new Vector3(b.center.x, b.max.y + height * 0.5f - 0.4f, b.center.z);
        Vector3 s = transform.lossyScale;

        // isTrigger: không chặn người chơi, chỉ báo sự kiện khi có vật đi vào
        BoxCollider trigger = gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = transform.InverseTransformPoint(worldCenter);
        trigger.size = new Vector3(
            Mathf.Max(0.5f, b.size.x * 0.8f) / Mathf.Max(0.0001f, Mathf.Abs(s.x)),
            height / Mathf.Max(0.0001f, Mathf.Abs(s.y)),
            Mathf.Max(0.5f, b.size.z * 0.8f) / Mathf.Max(0.0001f, Mathf.Abs(s.z)));

        stoneLight = GetComponentInChildren<Light>();
    }

    void Start()
    {
        // Sau khi chết và load lại scene: các checkpoint đã qua hiện sẵn ở trạng thái "đã kích hoạt"
        if (!isFinal && CheckpointManager.CurrentOrder >= order)
        {
            activated = true;
            Tint();

            // Dung nham đã dừng từ lúc chạm bệ: giữ nó đứng yên ở độ cao đó
            if (stopLavaRising) CheckpointManager.ApplyFrozenLava();

            // Thang máy đã chạy rồi thì bệ nằm sẵn ở trên cao
            if (riseAfterActivate)
            {
                transform.position = startPos + Vector3.up * riseHeight;
                Physics.SyncTransforms();
            }
        }
    }

    // Unity tự gọi khi có collider đi vào vùng trigger
    void OnTriggerEnter(Collider other)
    {
        if (activated) return;

        // Chỉ phản ứng với người chơi (tìm PlayerController ở object cha)
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player == null) return;

        Activate(player);
    }

    // Kích hoạt checkpoint: đổi màu đèn, thưởng vàng, pháo hoa, lưu điểm hồi sinh
    private void Activate(PlayerController player)
    {
        activated = true;
        Tint();

        if (isFinal)
        {
            StartCoroutine(FinalRoutine());
            return;
        }

        // Checkpoint cũ hơn mốc đã lưu thì không ghi đè (quay lại không bị lùi tiến độ)
        if (order <= CheckpointManager.CurrentOrder) return; // mốc cũ hơn mốc đã lưu -> bỏ qua

        if (stopLavaRising) CheckpointManager.FreezeLava();
        RewardBook.Report("checkpoint");

        if (bonusGold > 0 && CurrencyManager.Instance != null)
            // Thưởng vàng qua singleton CurrencyManager
            CurrencyManager.Instance.AddGold(bonusGold);

        CheckpointManager.ShowToast("CHECKPOINT " + order, bonusGold > 0 ? "+" + bonusGold + " GOLD" : "PROGRESS SAVED");
        FireworksShow.LaunchMini(transform.position);
        CelebrationAudio.PlayFanfare();

        if (riseAfterActivate)
        {
            // Lưu checkpoint khi bệ đã dừng ở trên cao (xem RiseRoutine)
            // Bệ thang máy: chạy coroutine nâng bệ lên rồi mới lưu checkpoint
            StartCoroutine(RiseRoutine(player));
            return;
        }

        Vector3 spawn = respawnPoint != null ? respawnPoint.position : player.transform.position + Vector3.up * 0.1f;
        float yaw = respawnPoint != null ? respawnPoint.eulerAngles.y : player.transform.eulerAngles.y;
        // Lưu điểm hồi sinh vào CheckpointManager
        CheckpointManager.Reach(order, SceneManager.GetActiveScene().name, spawn, yaw);
    }

    // ------------------------------------------------------------------
    //  Thang máy
    // ------------------------------------------------------------------

    // Coroutine thang máy: chờ, rồi mỗi khung hình nâng bệ lên một đoạn trong riseDuration giây
    private IEnumerator RiseRoutine(PlayerController player)
    {
        CharacterController cc = player.GetComponent<CharacterController>();

        yield return new WaitForSeconds(riseDelay);
        CelebrationAudio.PlayRiser();

        Vector3 from = transform.position;
        float prevOffset = 0f;

        // Vòng lặp chạy qua nhiều khung hình nhờ "yield return null" ở cuối
        for (float t = 0f; t < riseDuration; t += Time.deltaTime)
        {
            float u = Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.01f, riseDuration)); // êm lúc bắt đầu và lúc dừng
            float offset = u * riseHeight;
            MoveStone(player, cc, from, offset, offset - prevOffset);
            prevOffset = offset;
            yield return null;
        }
        MoveStone(player, cc, from, riseHeight, riseHeight - prevOffset);

        // Checkpoint mới nằm ngay trên bệ đã lên cao
        Vector3 spawn;
        if (cc != null && IsOnStone(player.transform.position))
        {
            spawn = player.transform.position + Vector3.up * 0.1f;
        }
        else
        {
            spawn = new Vector3(startBounds.center.x, startBounds.max.y + riseHeight + 0.5f, startBounds.center.z);
        }
        float yaw = player.transform.eulerAngles.y;
        CheckpointManager.Reach(order, SceneManager.GetActiveScene().name, spawn, yaw);

        CelebrationAudio.PlaySting();
        if (!string.IsNullOrEmpty(arrivalTitle))
            CheckpointManager.ShowToast(arrivalTitle, arrivalSub);
    }

    /// <summary>
    /// Nâng nhân vật lên trước, rồi nâng bệ, rồi ép nhân vật xuống nhẹ để bám mặt bệ
    /// (giữ trạng thái "đang đứng trên đất" cho PlayerController, không bị rơi hoạt ảnh).
    /// </summary>
    // Nâng người chơi trước, rồi nâng bệ, rồi ép nhẹ xuống để người chơi vẫn được coi là đứng trên đất
    private void MoveStone(PlayerController player, CharacterController cc, Vector3 from, float offset, float step)
    {
        bool carry = cc != null && cc.enabled && IsOnStone(player.transform.position);

        if (carry) cc.Move(Vector3.up * step);

        transform.position = from + Vector3.up * offset;
        Physics.SyncTransforms();

        if (carry) cc.Move(Vector3.down * 0.1f);
    }

    /// <summary>Nhân vật có đang đứng trên mặt bệ (ở vị trí hiện tại của bệ) không?</summary>
    private bool IsOnStone(Vector3 p)
    {
        Vector3 delta = transform.position - startPos;
        Vector3 c = startBounds.center + delta;
        Vector3 e = startBounds.extents;
        float top = startBounds.max.y + delta.y;

        return Mathf.Abs(p.x - c.x) <= e.x * 0.6f + 0.3f
            && Mathf.Abs(p.z - c.z) <= e.z * 0.6f + 0.3f
            && p.y >= top - 0.7f
            && p.y <= top + 2.5f;
    }

    // ------------------------------------------------------------------
    //  Bệ cuối
    // ------------------------------------------------------------------

    // Bệ cuối: dừng đồng hồ, bắn pháo hoa lớn, chờ rồi về Main menu
    private IEnumerator FinalRoutine()
    {
        if (GameManagerUI.instance != null) GameManagerUI.instance.StopTimer();
        RewardBook.Report("level1");

        if (bonusGold > 0 && CurrencyManager.Instance != null)
            CurrencyManager.Instance.AddGold(bonusGold);

        CheckpointManager.ShowToast("YOU ESCAPED!", bonusGold > 0 ? "+" + bonusGold + " GOLD" : "LEVEL CLEARED");
        FireworksShow.Launch(transform.position);
        CelebrationAudio.PlayFanfare();

        yield return new WaitForSeconds(finalDelay);

        CheckpointManager.Clear();
        // Load scene menu chính
        SceneManager.LoadScene(finalSceneName);
    }

    private void Tint()
    {
        if (stoneLight != null) stoneLight.color = activeLightColor;
    }
}
