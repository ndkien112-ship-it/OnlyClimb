using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CinemachineFreeLook))]
// CAMERA KIỂU "ONLY UP": cấu hình lại Cinemachine FreeLook bằng code cho dễ điều khiển.
// FreeLook có 3 quỹ đạo (trên, giữa, dưới) quay quanh nhân vật; chuột X xoay ngang, chuột Y chọn độ cao.
public class OnlyUpCamera : MonoBehaviour
{
    [Header("Distance")]
    // Khoảng cách camera tới nhân vật, lăn chuột để zoom trong khoảng min..max
    public float distance = 5.5f;
    public float minDistance = 2.8f;
    public float maxDistance = 10f;
    public float zoomStep = 0.8f;

    [Header("Framing")]
    // Điểm camera nhìn vào: ngang vai; vòng dưới nhìn cao thêm để thấy bục phía trên
    public float shoulderHeight = 1.55f;
    public float lookUpExtra = 3.5f;
    public float fov = 62f;
    public float slowMoFovDrop = 7f;

    [Header("Mouse")]
    // Độ nhạy chuột ngang/dọc (nhân thêm độ nhạy trong Settings)
    public float yawSpeed = 2.4f;
    public float pitchSpeed = 0.014f;

    [Header("Smoothing")]
    public float heightDamping = 0.35f;
    public float collisionRadius = 0.3f;

    CinemachineFreeLook fl;
    bool invertBase;
    float zoom;

    // Tự chạy khi game load scene: không cần kéo thả script vào camera trong Inspector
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

    // Tìm mọi FreeLook đang theo dõi nhân vật và gắn script này vào
    static void Attach()
    {
        foreach (CinemachineFreeLook f in FindObjectsOfType<CinemachineFreeLook>())
            if (f.Follow != null && f.GetComponent<OnlyUpCamera>() == null) f.gameObject.AddComponent<OnlyUpCamera>();
    }

    // Lấy component FreeLook, nhớ trạng thái đảo trục Y gốc
    void Awake()
    {
        fl = GetComponent<CinemachineFreeLook>();
        invertBase = fl.m_YAxis.m_InvertInput;
        zoom = distance;
    }

    void Start()
    {
        Setup();
        Apply();
    }

    // Cấu hình FreeLook: đọc chuột trực tiếp, không tăng tốc, không tự xoay về sau lưng nhân vật
    void Setup()
    {
        // WorldSpace: camera giữ hướng theo thế giới, nhân vật quay người thì camera không bị quay theo
        fl.m_BindingMode = CinemachineTransposer.BindingMode.WorldSpace;
        fl.m_SplineCurvature = 0.5f;
        fl.m_RecenterToTargetHeading.m_enabled = false;
        fl.m_YAxisRecentering.m_enabled = false;

        // InputValueGain + AccelTime 0: chuột di bao nhiêu camera xoay bấy nhiêu, không trễ, không trôi
        fl.m_XAxis.m_SpeedMode = AxisState.SpeedMode.InputValueGain;
        fl.m_XAxis.m_AccelTime = 0f;
        fl.m_XAxis.m_DecelTime = 0f;
        fl.m_XAxis.m_InputAxisName = "Mouse X";
        fl.m_YAxis.m_SpeedMode = AxisState.SpeedMode.InputValueGain;
        fl.m_YAxis.m_AccelTime = 0f;
        fl.m_YAxis.m_DecelTime = 0f;
        fl.m_YAxis.m_InputAxisName = "Mouse Y";
        if (fl.m_YAxis.Value < 0.3f || fl.m_YAxis.Value > 0.8f) fl.m_YAxis.Value = 0.55f;

        fl.m_Lens.FieldOfView = fov;

        // Chỉnh từng quỹ đạo: độ trễ đi theo (damping) và điểm nhìn trên màn hình
        for (int i = 0; i < 3; i++)
        {
            CinemachineVirtualCamera rig = fl.GetRig(i);
            if (rig == null) continue;
            CinemachineOrbitalTransposer body = rig.GetCinemachineComponent<CinemachineOrbitalTransposer>();
            if (body != null)
            {
                body.m_XDamping = 0f;
                body.m_YDamping = heightDamping;
                body.m_ZDamping = 0.12f;
                body.m_YawDamping = 0f;
            }
            CinemachineComposer aim = rig.GetCinemachineComponent<CinemachineComposer>();
            if (aim != null)
            {
                aim.m_TrackedObjectOffset = new Vector3(0f, i == 2 ? shoulderHeight + lookUpExtra : shoulderHeight, 0f);
                aim.m_LookaheadTime = 0f;
                aim.m_HorizontalDamping = 0f;
                aim.m_VerticalDamping = 0.12f;
                aim.m_DeadZoneWidth = 0f;
                aim.m_DeadZoneHeight = 0f;
                aim.m_SoftZoneWidth = 0.8f;
                aim.m_SoftZoneHeight = 0.8f;
                aim.m_ScreenX = 0.5f;
                aim.m_ScreenY = i == 0 ? 0.5f : (i == 1 ? 0.56f : 0.72f);
            }
        }
        // Đặt bán kính 3 quỹ đạo theo khoảng cách zoom hiện tại
        Orbits(zoom);

        // Thêm CinemachineCollider: gặp tường thì kéo camera lại gần, không chui vào trong tường
        CinemachineCollider col = GetComponent<CinemachineCollider>();
        if (col == null) col = gameObject.AddComponent<CinemachineCollider>();
        int mask = ~0;
        // Bỏ qua layer Ignore Raycast và layer của nhân vật để camera không va vào chính người chơi
        mask &= ~(1 << 2);
        Transform target = fl.Follow;
        if (target != null)
        {
            mask &= ~(1 << target.gameObject.layer);
            if (!target.CompareTag("Untagged")) col.m_IgnoreTag = target.tag;
        }
        col.m_CollideAgainst = mask;
        col.m_AvoidObstacles = true;
        col.m_DistanceLimit = 0f;
        col.m_MinimumDistanceFromTarget = 0.6f;
        col.m_CameraRadius = collisionRadius;
        // Bị che thì kéo camera về phía trước
        col.m_Strategy = CinemachineCollider.ResolutionStrategy.PullCameraForward;
        col.m_MaximumEffort = 4;
        col.m_SmoothingTime = 0.05f;
        col.m_Damping = 0.3f;
        col.m_DampingWhenOccluded = 0.05f;
    }

    // Tính 3 quỹ đạo theo bán kính r: vòng trên cao và hẹp, vòng giữa ngang vai, vòng dưới sát đất
    void Orbits(float r)
    {
        fl.m_Orbits[0] = new CinemachineFreeLook.Orbit(shoulderHeight + r * 1.05f, r * 0.28f);
        fl.m_Orbits[1] = new CinemachineFreeLook.Orbit(shoulderHeight + 0.35f, r);
        fl.m_Orbits[2] = new CinemachineFreeLook.Orbit(0.35f, r * 0.62f);
    }

    // Áp dụng độ nhạy chuột và đảo trục Y từ menu Settings
    public void Apply()
    {
        if (fl == null) fl = GetComponent<CinemachineFreeLook>();
        float s = GameSettings.Sensitivity;
        fl.m_XAxis.m_MaxSpeed = yawSpeed * s;
        fl.m_YAxis.m_MaxSpeed = pitchSpeed * s;
        fl.m_YAxis.m_InvertInput = invertBase != GameSettings.InvertY;
    }

    // Mỗi khung hình: đọc lăn chuột để zoom, đổi FOV khi slow motion
    void Update()
    {
        if (Time.timeScale > 0f && !PauseMenu.Paused)
        {
            // Lăn chuột: đổi khoảng cách, giới hạn bằng Mathf.Clamp
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f) distance = Mathf.Clamp(distance - wheel * zoomStep, minDistance, maxDistance);
        }
        float dt = Time.unscaledDeltaTime;
        if (Mathf.Abs(zoom - distance) > 0.001f)
        {
            // Zoom mượt bằng Lerp; dùng unscaledDeltaTime nên slow-mo không làm zoom chậm theo
            zoom = Mathf.Lerp(zoom, distance, dt * 10f);
            Orbits(zoom);
        }
        // Khi slow motion, thu hẹp góc nhìn (FOV) để tạo cảm giác tập trung
        fl.m_Lens.FieldOfView = Mathf.Lerp(fov, fov - slowMoFovDrop, SlowMotion.Amount);
    }
}
