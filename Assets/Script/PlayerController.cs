using UnityEngine;

[DefaultExecutionOrder(100)]
// PLAYER CONTROLLER: điều khiển nhân vật chính.
// Dùng CharacterController (không dùng Rigidbody) và tự tính trọng lực, nhảy, bị đẩy, bám mép.
// Cài interface ITrapTarget để mọi bẫy/quái tác động lên người chơi qua cùng một "cổng".
// [DefaultExecutionOrder(100)] ở trên: script này chạy Update sau các script thường.
public class PlayerController : MonoBehaviour, ITrapTarget
{
    [Header("Movement")]
    // Thông số di chuyển, chỉnh được trong Inspector
    public float moveSpeed = 5f;
    public float rotationSpeed = 15f;
    public float jumpHeight = 1.5f;
    public float gravity = -20f;
    public Transform cameraTransform;

    [Header("Jump feel")]
    [Tooltip("Cho phép nhảy trong khoảng thời gian này sau khi vừa rời mép bục")]
    // Coyote time: vừa rời mép vẫn được nhảy trong 0.15 giây
    public float coyoteTime = 0.15f;
    [Tooltip("Bấm nhảy hơi sớm trước khi chạm đất vẫn được tính")]
    // Jump buffer: bấm nhảy sớm 0.1 giây trước khi chạm đất vẫn được tính
    public float jumpBufferTime = 0.1f;

    [Header("Power-ups")]
    public float springJumpHeightMultiplier = 2f; // Nấm Lò Xo: nhảy cao gấp đôi, 1 lần

    [Header("Ledge Grab")]
    // Thông số bám mép: tầm với lên trên, tầm với ra trước, thời gian 4 pha leo (bám, kéo, gối, đứng)
    public bool ledgeGrab = true;
    public float ledgeReachAbove = 0.75f;
    public float ledgeMinStep = 0.25f;
    public float ledgeReachForward = 0.75f;
    public float ledgeCatchTime = 0.24f;
    public float ledgePullTime = 0.48f;
    public float ledgeKneeTime = 0.42f;
    public float ledgeStandTime = 0.4f;

    [Header("Knockback")]
    public float knockbackDrag = 9f;

    [Header("Monster Bites")]
    // Số lần bị quái cắn tối đa trước khi chết
    public int maxBites = 3;
    public float biteKnockback = 6f;

    // Biến nội bộ: controller để di chuyển, velocity.y là vận tốc rơi/nhảy, moveVelocity là vận tốc đi bộ
    private CharacterController controller;
    private Animator animator;
    private Vector3 velocity;
    private Vector3 moveVelocity;

    // Bộ đếm ngược cho coyote time và jump buffer
    private float coyoteCounter;
    private float jumpBufferCounter;

    // --- Power-up state ---
    private float speedMultiplier = 1f;
    private float speedBoostTimeLeft = 0f;
    private bool springArmed = false;
    private float launchLock = 0f;
    // Vận tốc từ bên ngoài (bị đẩy lùi), giảm dần mỗi khung hình
    private Vector3 externalVelocity;

    public bool IsSpeedBoosted { get { return speedBoostTimeLeft > 0f; } }
    public float SpeedBoostTimeLeft { get { return speedBoostTimeLeft; } }
    public bool IsSpringArmed { get { return springArmed; } }
    public float VerticalVelocity { get { return velocity.y; } }
    // Bẫy đặt các giá trị này mỗi khung hình (mặt trơn, tốc độ, nhảy, gió), cuối Update reset về mặc định
    public float SurfaceTraction { get; set; } = 1f;
    public float SurfaceSpeedMultiplier { get; set; } = 1f;
    public float SurfaceJumpMultiplier { get; set; } = 1f;
    public Vector3 WindVelocity { get; set; }
    private Vector3 slideVelocity;
    private float stunTimer;
    public bool IsStunned { get { return stunTimer > 0f; } }

    public CharacterController Body { get { if (controller == null) controller = GetComponent<CharacterController>(); return controller; } }
    public bool IsPlayer { get { return true; } }
    // Còn sống và đang điều khiển được (controller đang bật)
    public bool Active { get { return enabled && Body != null && Body.enabled; } }
    public int Bites { get; private set; }

    private float biteFlash;
    private bool killing;

    public bool IsMantling { get { return mantling; } }
    bool mantling;
    float mantleTime;
    float grabCooldown;
    bool climbSoundPlayed;
    Transform ledgeBody;
    Vector3 lStart, lCatch, lPull, lKnee, lEnd, lHandL, lHandR, lStepR, lStepL;
    Vector3 ledgeFwd;
    float footOffset, bodyH;
    Vector3 lastFreeFeet;
    Vector3 kneeFootFrom, standFootFromL;
    bool kneeFootSet, standFootSet;
    Transform hips, spine, upL, lowL, handL, upR, lowR, handR, thighL, shinL, footL, thighR, shinR, footR;
    static AudioClip grabClip, climbClip;
    PlayerAudioController playerAudio;

    // Đăng ký vào danh sách mục tiêu của bẫy khi bật, huỷ đăng ký khi tắt
    void OnEnable()
    {
        TrapTargets.Register(this);
    }

    void OnDisable()
    {
        TrapTargets.Unregister(this);
    }

    // Giết người chơi: gọi hiệu ứng chết dung nham trong PlayerAudioController
    public void Kill()
    {
        if (killing || !Active) return;
        killing = true;
        PlayerAudioController pac = GetComponent<PlayerAudioController>();
        if (pac != null) pac.StartCoroutine("HandleLavaDeath");
        // Dự phòng: nếu sau 0.8 giây chưa chết thì tạo một vùng "Lava" ngay chỗ nhân vật để chắc chắn chết
        StartCoroutine(KillFallback());
    }

    System.Collections.IEnumerator KillFallback()
    {
        yield return new WaitForSeconds(0.8f);
        if (Body != null && Body.enabled)
        {
            GameObject k = new GameObject("Kill_Fallback");
            k.tag = "Lava";
            k.transform.position = transform.position + Vector3.up;
            BoxCollider bc = k.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = Vector3.one * 3f;
            Destroy(k, 2f);
        }
        killing = false;
    }

    // Bị quái cắn: tăng số vết cắn, đủ 3 lần thì chết, chưa đủ thì bị hất lùi ra xa quái
    public void Bite(Vector3 from)
    {
        if (!Active) return;
        Bites++;
        biteFlash = 1f;
        if (Bites >= maxBites)
        {
            Kill();
            return;
        }
        Vector3 away = transform.position - from;
        away.y = 0f;
        if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
        // Đẩy người chơi ra xa con quái và nảy lên một chút
        Knockback(away.normalized * biteKnockback, 0.8f);
    }

    static Texture2D dotTex, ringTex, panelTex;
    static GUIStyle titleStyle, warnStyle, xStyle;
    float hudAlpha;

    // Vẽ texture hình tròn bằng code (dùng cho HUD vết cắn), không cần file ảnh
    static Texture2D Disc(int n, float inner, float soft)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01((1f - d) / soft);
                if (inner > 0f) a *= Mathf.Clamp01((d - inner) / soft);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return t;
    }

    static Texture2D Rounded(int w, int h, int r)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(r - x, x - (w - 1 - r)));
                float dy = Mathf.Max(0f, Mathf.Max(r - y, y - (h - 1 - r)));
                float a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return t;
    }

    void BuildHudAssets()
    {
        if (dotTex != null) return;
        dotTex = Disc(64, 0f, 0.06f);
        ringTex = Disc(64, 0.78f, 0.06f);
        panelTex = Rounded(64, 64, 24);
        titleStyle = new GUIStyle(GUI.skin.label);
        titleStyle.alignment = TextAnchor.MiddleLeft;
        titleStyle.fontStyle = FontStyle.Bold;
        warnStyle = new GUIStyle(titleStyle);
        warnStyle.alignment = TextAnchor.MiddleCenter;
        xStyle = new GUIStyle(titleStyle);
        xStyle.alignment = TextAnchor.MiddleCenter;
    }

    // HUD "MONSTER BITES" vẽ bằng OnGUI: hiện khi bị cắn hoặc có quái đang săn gần
    void OnGUI()
    {
        if (maxBites <= 0) return;
        bool show = Bites > 0 || biteFlash > 0f || ChaserMonster.HuntingNear(transform.position, 30f, 10f);
        hudAlpha = Mathf.MoveTowards(hudAlpha, show ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        if (hudAlpha <= 0.01f && biteFlash <= 0f) return;
        BuildHudAssets();

        float k = Screen.height / 1080f;
        float slot = 54f * k, gap = 16f * k, padX = 26f * k;
        float titleW = 250f * k;
        float w = padX * 2f + titleW + maxBites * slot + (maxBites - 1) * gap;
        float h = 84f * k;
        float pulse = 1f + biteFlash * 0.12f;
        Rect r = new Rect((Screen.width - w * pulse) * 0.5f, 20f * k, w * pulse, h * pulse);
        Color old = GUI.color;

        bool danger = Bites >= maxBites - 1 && Bites > 0;
        Color edge = Color.Lerp(new Color(1f, 0.35f, 0.3f), new Color(1f, 0.1f, 0.1f), danger ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f) : 0f);
        GUI.color = new Color(edge.r, edge.g, edge.b, 0.9f * hudAlpha);
        GUI.DrawTexture(new Rect(r.x - 4f * k, r.y - 4f * k, r.width + 8f * k, r.height + 8f * k), panelTex);
        GUI.color = new Color(0.08f, 0.04f, 0.1f, 0.88f * hudAlpha);
        GUI.DrawTexture(r, panelTex);

        float s = pulse;
        titleStyle.fontSize = Mathf.RoundToInt(28f * k * s);
        Rect tr = new Rect(r.x + padX * s, r.y, titleW * s, r.height);
        GUI.color = new Color(0f, 0f, 0f, 0.6f * hudAlpha);
        GUI.Label(new Rect(tr.x + 2f, tr.y + 2f, tr.width, tr.height), "MONSTER BITES", titleStyle);
        GUI.color = new Color(1f, 0.92f, 0.85f, hudAlpha);
        GUI.Label(tr, "MONSTER BITES", titleStyle);

        xStyle.fontSize = Mathf.RoundToInt(30f * k * s);
        float x0 = tr.xMax;
        for (int i = 0; i < maxBites; i++)
        {
            Rect sr = new Rect(x0 + i * (slot + gap) * s, r.y + (r.height - slot * s) * 0.5f, slot * s, slot * s);
            if (i < Bites)
            {
                bool fresh = i == Bites - 1 && biteFlash > 0f;
                float grow = fresh ? 1f + biteFlash * 0.4f : 1f;
                Rect gr = new Rect(sr.center.x - sr.width * grow * 0.5f, sr.center.y - sr.height * grow * 0.5f, sr.width * grow, sr.height * grow);
                GUI.color = new Color(0.9f, 0.08f, 0.08f, hudAlpha);
                GUI.DrawTexture(gr, dotTex);
                GUI.color = new Color(1f, 0.55f, 0.5f, hudAlpha);
                GUI.DrawTexture(gr, ringTex);
                GUI.color = new Color(1f, 1f, 1f, hudAlpha);
                GUI.Label(gr, "X", xStyle);
            }
            else
            {
                GUI.color = new Color(1f, 1f, 1f, 0.12f * hudAlpha);
                GUI.DrawTexture(sr, dotTex);
                GUI.color = new Color(1f, 1f, 1f, 0.75f * hudAlpha);
                GUI.DrawTexture(sr, ringTex);
            }
        }

        if (danger)
        {
            warnStyle.fontSize = Mathf.RoundToInt(24f * k);
            float blink = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 8f);
            Rect wr = new Rect(r.x, r.yMax + 8f * k, r.width, 34f * k);
            GUI.color = new Color(0f, 0f, 0f, 0.7f * hudAlpha);
            GUI.Label(new Rect(wr.x + 2f, wr.y + 2f, wr.width, wr.height), Bites >= maxBites ? "YOU WERE EATEN!" : "ONE MORE BITE AND YOU'RE DONE!", warnStyle);
            GUI.color = new Color(1f, 0.3f, 0.25f, blink * hudAlpha);
            GUI.Label(wr, Bites >= maxBites ? "YOU WERE EATEN!" : "ONE MORE BITE AND YOU'RE DONE!", warnStyle);
        }

        if (biteFlash > 0f)
        {
            GUI.color = new Color(1f, 0f, 0f, biteFlash * 0.35f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        }
        GUI.color = old;
    }

    // Choáng: khoá điều khiển trong vài giây, xoá mọi lực đang tác động
    public void Stun(float seconds)
    {
        stunTimer = Mathf.Max(stunTimer, seconds);
        externalVelocity = Vector3.zero;
        slideVelocity = Vector3.zero;
        jumpBufferCounter = 0f;
    }

    // Lấy component, tìm camera chính để đi theo hướng camera
    void Start()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        // Khoá và ẩn chuột khi chơi
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // ---------- Power-up API (được PowerUpPickup gọi) ----------

    /// <summary>Nước Tăng Lực: nhân tốc độ chạy trong một khoảng thời gian.</summary>
    public void ApplySpeedBoost(float multiplier, float duration)
    {
        speedMultiplier = multiplier;
        speedBoostTimeLeft = duration; // nhặt thêm thì làm mới thời gian
    }

    /// <summary>Nấm Lò Xo: lần nhảy kế tiếp cao hơn.</summary>
    // Nấm lò xo: đánh dấu lần nhảy kế tiếp được nhân đôi độ cao
    public void ArmSpringJump()
    {
        springArmed = true;
    }

    // Bắn người chơi lên cao (bệ bật, lò xo, bị nổ hất)
    public void Launch(float height)
    {
        // Công thức vật lý v = căn(2gh): tính vận tốc ban đầu để bay lên đúng độ cao height
        velocity.y = Mathf.Sqrt(height * -2f * gravity);
        // Khoá 0.25 giây để không bị coi là "đang đứng đất" ngay khi vừa bật lên
        launchLock = 0.25f;
        coyoteCounter = 0f;
        jumpBufferCounter = 0f;

        if (animator != null)
        {
            animator.ResetTrigger("JumpRequested");
            animator.SetTrigger("JumpRequested");
        }
    }

    // Bị đẩy lùi theo phương ngang, có thể kèm nảy lên
    public void Knockback(Vector3 push, float upHeight)
    {
        externalVelocity = new Vector3(push.x, 0f, push.z);
        if (upHeight > 0f) Launch(upHeight);
    }

    // UPDATE: chạy mỗi khung hình, xử lý toàn bộ di chuyển của nhân vật
    void Update()
    {
        // Controller bị tắt khi nhân vật chết (HandleLavaDeath) -> không gọi Move()
        if (controller == null || !controller.enabled) return;

        if (grabCooldown > 0f) grabCooldown -= Time.deltaTime;
        // Đang leo mép thì chỉ chạy phần leo, bỏ qua di chuyển thường
        if (mantling)
        {
            UpdateMantle();
            return;
        }

        // Kiểm tra nhân vật có đang chạm đất không (CharacterController tự tính)
        bool isGrounded = controller.isGrounded;

        // Hết hạn Nước Tăng Lực
        if (speedBoostTimeLeft > 0f)
        {
            speedBoostTimeLeft -= Time.deltaTime;
            if (speedBoostTimeLeft <= 0f)
            {
                speedBoostTimeLeft = 0f;
                speedMultiplier = 1f;
            }
        }

        // Coyote time + jump buffer
        if (launchLock > 0f) launchLock -= Time.deltaTime;

        // Chạm đất thì nạp lại coyote time, trên không thì trừ dần
        if (isGrounded && launchLock <= 0f) coyoteCounter = coyoteTime;
        else coyoteCounter -= Time.deltaTime;

        if (stunTimer > 0f) stunTimer -= Time.deltaTime;
        if (biteFlash > 0f) biteFlash = Mathf.Max(0f, biteFlash - Time.deltaTime * 2f);

        // Bấm Space thì ghi nhớ lần bấm trong jumpBufferTime giây
        if (Input.GetButtonDown("Jump") && stunTimer <= 0f) jumpBufferCounter = jumpBufferTime;
        else jumpBufferCounter -= Time.deltaTime;

        // Đang đứng đất: giữ một lực ép nhẹ xuống (-2) để nhân vật bám mặt đất, đi xuống dốc không bị nảy
        if (isGrounded && velocity.y < 0 && launchLock <= 0f)
        {
            velocity.y = -2f;
        }

        float moveX = stunTimer > 0f ? 0f : Input.GetAxisRaw("Horizontal");
        float moveZ = stunTimer > 0f ? 0f : Input.GetAxisRaw("Vertical");

        // Hướng phím bấm WASD, chuẩn hoá để đi chéo không nhanh hơn
        Vector3 inputDir = new Vector3(moveX, 0f, moveZ).normalized;

        if (inputDir.magnitude >= 0.1f)
        {
            // Đổi hướng phím thành góc, cộng góc xoay của camera: bấm W là đi về phía camera đang nhìn
            float targetAngle = Mathf.Atan2(inputDir.x, inputDir.z) * Mathf.Rad2Deg + cameraTransform.eulerAngles.y;
            Vector3 moveDir = Quaternion.Euler(0f, targetAngle, 0f) * Vector3.forward;

            Quaternion targetRotation = Quaternion.LookRotation(moveDir);
            // Xoay mượt nhân vật về hướng đang đi
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);

            // Vận tốc đi = hướng x tốc độ x buff nước tăng lực x hệ số mặt đường
            moveVelocity = moveDir * (moveSpeed * speedMultiplier * SurfaceSpeedMultiplier);

            // Báo cho Animator chuyển sang animation chạy
            if (animator != null) animator.SetBool("IsMoving", true);
        }
        else
        {
            moveVelocity = Vector3.zero;
            if (animator != null) animator.SetBool("IsMoving", false);
        }

        // Đang ở trên không mà bấm nhảy: thử bám mép phía trước
        if (ledgeGrab && !isGrounded && coyoteCounter <= 0f && jumpBufferCounter > 0f && stunTimer <= 0f && grabCooldown <= 0f && !killing)
        {
            Vector3 dir = inputDir.magnitude >= 0.1f ? moveVelocity.normalized : transform.forward;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            if (TryStartMantle(dir)) return;
        }

        // ĐIỀU KIỆN NHẢY: có lần bấm nhảy còn hiệu lực VÀ còn đứng đất (hoặc trong coyote time)
        if (jumpBufferCounter > 0f && coyoteCounter > 0f)
        {
            float height = jumpHeight * SurfaceJumpMultiplier;
            // Có nấm lò xo thì nhảy cao gấp đôi, dùng một lần
            if (springArmed)
            {
                height *= springJumpHeightMultiplier;
                springArmed = false; // chỉ dùng 1 lần
            }

            // Vận tốc nhảy tính theo công thức v = căn(2gh)
            velocity.y = Mathf.Sqrt(height * -2f * gravity);
            jumpBufferCounter = 0f;
            coyoteCounter = 0f;
            if (playerAudio == null) playerAudio = GetComponent<PlayerAudioController>();
            // Phát âm thanh nhảy
            if (playerAudio != null) playerAudio.PlayJumpSound();

            if (animator != null)
            {
                animator.ResetTrigger("JumpRequested");
                animator.SetTrigger("JumpRequested");
            }
        }

        if (animator != null)
        {
            // Báo Animator đang đứng đất hay đang bay để chọn animation
            animator.SetBool("IsGrounded", isGrounded);
        }

        // Trọng lực: mỗi giây vận tốc rơi tăng thêm 20 m/s
        velocity.y += gravity * Time.deltaTime;

        // Lực đẩy lùi giảm dần về 0 (như ma sát không khí)
        externalVelocity = Vector3.MoveTowards(externalVelocity, Vector3.zero, knockbackDrag * Time.deltaTime);

        // Mặt trơn (dầu, băng): vận tốc thay đổi từ từ nên nhân vật bị trượt
        if (SurfaceTraction < 0.999f && isGrounded)
        {
            float accel = Mathf.Lerp(1.5f, 60f, SurfaceTraction);
            slideVelocity = Vector3.MoveTowards(slideVelocity, moveVelocity, accel * Time.deltaTime);
        }
        else
        {
            slideVelocity = moveVelocity;
        }

        // Cộng tất cả vận tốc: đi bộ + bị đẩy + gió + rơi/nhảy
        Vector3 finalMove = slideVelocity + externalVelocity + WindVelocity + Vector3.up * velocity.y;
        // Di chuyển nhân vật đúng một lần mỗi khung hình, nhân deltaTime để chạy đều ở mọi FPS
        controller.Move(finalMove * Time.deltaTime);

        // Reset các hệ số bẫy, khung hình sau bẫy nào còn tác động sẽ đặt lại
        SurfaceTraction = 1f;
        SurfaceSpeedMultiplier = 1f;
        SurfaceJumpMultiplier = 1f;
        WindVelocity = Vector3.zero;
    }

    // Độ cao lòng bàn chân (đáy của CharacterController)
    float FeetY()
    {
        return transform.TransformPoint(controller.center).y - controller.height * 0.5f * transform.lossyScale.y;
    }

    // Collider có tính là vật cứng để bám không (bỏ qua trigger, dung nham, chính mình, quái)
    bool Solid(Collider c)
    {
        if (c == null || c.isTrigger) return false;
        if (c.transform.IsChildOf(transform)) return false;
        if (c.CompareTag("Lava")) return false;
        if (c.GetComponentInParent<ChaserMonster>() != null) return false;
        return true;
    }

    // Kiểm tra một vị trí có đủ chỗ đứng không bằng Physics.OverlapCapsule (hình viên thuốc bằng thân người)
    bool Blocked(Vector3 feet, float radius, float height)
    {
        Vector3 a = feet + Vector3.up * (radius + 0.06f);
        Vector3 b = feet + Vector3.up * Mathf.Max(radius + 0.07f, height - radius);
        foreach (Collider c in Physics.OverlapCapsule(a, b, radius, ~0, QueryTriggerInteraction.Ignore))
            if (Solid(c)) return true;
        return false;
    }

    // Bắn tia Raycast từ trên xuống để tìm mặt trên của bục (mặt phẳng, pháp tuyến hướng lên)
    bool TopAt(Vector3 xz, float feet, float h, out RaycastHit hit)
    {
        Vector3 origin = new Vector3(xz.x, feet + h + ledgeReachAbove, xz.z);
        float len = h + ledgeReachAbove - ledgeMinStep;
        if (Physics.Raycast(origin, Vector3.down, out hit, len, ~0, QueryTriggerInteraction.Ignore) && Solid(hit.collider) && hit.normal.y >= 0.7f && hit.distance > 0.05f)
            return true;
        return false;
    }

    // BÁM MÉP: dò xem phía trước có mép bục để leo lên không
    bool TryStartMantle(Vector3 dir)
    {
        float h = controller.height * transform.lossyScale.y;
        float r = controller.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);
        float feet = FeetY();
        Vector3 basePos = transform.position;
        // Thử 5 hướng: thẳng, lệch 25 độ và 50 độ hai bên
        float[] yaws = { 0f, -25f, 25f, -50f, 50f };

        foreach (float yaw in yaws)
        {
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * dir;
            fwd.y = 0f;
            fwd.Normalize();
            for (float d = r + 0.05f; d <= r + ledgeReachForward; d += 0.1f)
            {
                RaycastHit hit;
                // Đi dần ra trước từng 10 cm, tìm điểm có mặt bục
                if (!TopAt(basePos + fwd * d, feet, h, out hit)) continue;
                float top = hit.point.y;
                // Mép quá thấp (bước lên được) hoặc quá cao (với không tới) thì bỏ qua
                if (top - feet < ledgeMinStep || top - feet > h + ledgeReachAbove) continue;

                float lo = Mathf.Max(0f, d - 0.1f), hi = d;
                // Tìm kiếm nhị phân 5 vòng để xác định chính xác vị trí mép bục
                for (int i = 0; i < 5; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    RaycastHit mh;
                    if (TopAt(basePos + fwd * mid, feet, h, out mh) && Mathf.Abs(mh.point.y - top) < 0.15f) hi = mid; else lo = mid;
                }
                float edgeD = hi;

                Vector3 here = new Vector3(basePos.x, feet, basePos.z);
                // Điểm đứng sau khi leo xong: trên mặt bục, cách mép một thân người
                Vector3 endFeet = new Vector3(basePos.x, top + 0.04f, basePos.z) + fwd * (edgeD + r + 0.12f);
                RaycastHit endHit;
                if (Physics.Raycast(endFeet + Vector3.up * 0.6f, Vector3.down, out endHit, 1.2f, ~0, QueryTriggerInteraction.Ignore) && Solid(endHit.collider))
                    endFeet.y = endHit.point.y + 0.04f;
                else
                    continue;
                // Chỗ đứng bị vướng thì không leo
                if (Blocked(endFeet, r * 0.9f, h)) continue;
                // Trên đầu có trần chặn thì không leo
                if (Physics.SphereCast(here + Vector3.up * (h - r), r * 0.85f, Vector3.up, out endHit, top - feet + 0.15f, ~0, QueryTriggerInteraction.Ignore) && Solid(endHit.collider)) continue;

                // Đủ điều kiện: bắt đầu leo
                BeginMantle(hit.collider.transform, fwd, here, top, edgeD, endFeet, h, r);
                return true;
            }
        }
        return false;
    }

    // Chuẩn bị leo: tính các điểm chân qua từng pha, vị trí đặt hai tay trên mép
    void BeginMantle(Transform body, Vector3 fwd, Vector3 here, float top, float edgeD, Vector3 endFeet, float h, float r)
    {
        mantling = true;
        mantleTime = 0f;
        climbSoundPlayed = false;
        kneeFootSet = standFootSet = false;
        ledgeFwd = fwd;
        ledgeBody = body;
        bodyH = h;
        footOffset = transform.position.y - FeetY();

        Vector3 side = Vector3.Cross(Vector3.up, fwd).normalized;
        Vector3 wallSide = here + fwd * Mathf.Max(0f, edgeD - r - 0.04f);
        Vector3 edge = new Vector3(here.x, top, here.z) + fwd * edgeD;

        Vector3 catchFeet = wallSide + Vector3.down * 0.14f;
        catchFeet.y = Mathf.Max(here.y - 0.14f, top - h * 1.12f);
        Vector3 pullFeet = wallSide;
        pullFeet.y = Mathf.Max(catchFeet.y + 0.05f, top - h * 0.55f);
        Vector3 kneeFeet = new Vector3(wallSide.x, top - 0.12f * h, wallSide.z);
        lastFreeFeet = here;

        // Lưu các điểm theo toạ độ cục bộ của bục: bục đang di chuyển thì điểm leo vẫn đi theo bục
        lStart = body.InverseTransformPoint(here);
        lCatch = body.InverseTransformPoint(catchFeet);
        lPull = body.InverseTransformPoint(pullFeet);
        lKnee = body.InverseTransformPoint(kneeFeet);
        lEnd = body.InverseTransformPoint(endFeet);
        lHandL = body.InverseTransformPoint(edge - side * 0.2f * h / 1.8f + fwd * 0.06f + Vector3.up * 0.03f);
        lHandR = body.InverseTransformPoint(edge + side * 0.2f * h / 1.8f + fwd * 0.06f + Vector3.up * 0.03f);
        lStepR = body.InverseTransformPoint(edge + fwd * 0.2f + side * 0.1f + Vector3.up * 0.02f);
        lStepL = body.InverseTransformPoint(endFeet - side * 0.11f + Vector3.up * 0.02f);

        // Xoá mọi vận tốc để không bị rơi trong lúc leo
        velocity = Vector3.zero;
        externalVelocity = Vector3.zero;
        slideVelocity = Vector3.zero;
        moveVelocity = Vector3.zero;
        jumpBufferCounter = 0f;
        coyoteCounter = 0f;
        transform.rotation = Quaternion.LookRotation(fwd);

        // Lấy các xương tay chân (Humanoid) để làm IK
        hips = spine = upL = lowL = handL = upR = lowR = handR = thighL = shinL = footL = thighR = shinR = footR = null;
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman)
        {
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            upL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            lowL = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            handL = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            upR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            lowR = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
            thighL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            shinL = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            footL = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            thighR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            shinR = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            footR = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            animator.SetBool("IsMoving", false);
            animator.SetBool("IsGrounded", false);
        }

        // Âm thanh bám tay vào mép
        if (grabClip == null) grabClip = SoundBank.Load("ledge_grab");
        PlayClimbSound(grabClip, 0.9f);
    }

    void PlayClimbSound(AudioClip c, float vol)
    {
        if (c != null) AudioManager.Get().Play(c, vol);
    }

    // Hàm smoothstep k²(3-2k): chuyển động nhanh dần rồi chậm dần cho mượt
    static float Smooth(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }
    static float EaseOut(float k) { k = Mathf.Clamp01(k); return 1f - (1f - k) * (1f - k); }

    // Từ thời gian đã leo, tính đang ở pha nào (0 bám, 1 kéo, 2 gối, 3 đứng) và tiến độ k trong pha
    void Phase(out int ph, out float k)
    {
        float a = ledgeCatchTime, b = a + ledgePullTime, c = b + ledgeKneeTime, d = c + ledgeStandTime;
        float t = mantleTime;
        if (t < a) { ph = 0; k = t / a; }
        else if (t < b) { ph = 1; k = (t - a) / ledgePullTime; }
        else if (t < c) { ph = 2; k = (t - b) / ledgeKneeTime; }
        else { ph = 3; k = Mathf.Clamp01((t - c) / ledgeStandTime); }
    }

    // Đổi điểm cục bộ của bục sang toạ độ thế giới
    Vector3 W(Vector3 local) { return ledgeBody.TransformPoint(local); }

    // Mỗi khung hình khi đang leo: di chuyển chân nhân vật theo từng pha
    void UpdateMantle()
    {
        if (ledgeBody == null || killing)
        {
            EndMantle();
            return;
        }
        mantleTime += Time.deltaTime;
        int ph;
        float k;
        Phase(out ph, out k);

        Vector3 feet;
        // Pha 0: bám vào mép, người hơi chùng xuống
        if (ph == 0)
        {
            float sag = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * 0.06f;
            feet = Vector3.Lerp(W(lStart), W(lCatch), EaseOut(k * 1.4f)) + Vector3.down * sag;
        }
        // Pha 1: kéo người lên
        else if (ph == 1)
        {
            float e = k < 0.15f ? 0f : Smooth((k - 0.15f) / 0.85f);
            feet = Vector3.Lerp(W(lCatch), W(lPull), e);
        }
        // Pha 2: đưa gối lên mép, phát tiếng leo
        else if (ph == 2)
        {
            if (!climbSoundPlayed)
            {
                climbSoundPlayed = true;
                if (climbClip == null) climbClip = SoundBank.Load("ledge_climb");
                PlayClimbSound(climbClip, 0.85f);
            }
            feet = Vector3.Lerp(W(lPull), W(lKnee), Smooth(k));
        }
        else
        {
            float e = Smooth(k);
            Vector3 a = W(lKnee), b = W(lEnd);
            float v = EaseOut(Mathf.Clamp01(k / 0.45f));
            float hz = Smooth(Mathf.Clamp01((k - 0.25f) / 0.75f));
            feet = new Vector3(Mathf.Lerp(a.x, b.x, hz), Mathf.Lerp(a.y, b.y, v), Mathf.Lerp(a.z, b.z, hz)) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.06f;
        }

        // Chống xuyên vật thể: nếu vị trí mới bị vướng thì đẩy lên/lùi ra cho tới chỗ trống
        feet = ResolveFeet(feet, ph);
        // CharacterController không cho gán vị trí trực tiếp, nên tắt, đặt vị trí, rồi bật lại
        controller.enabled = false;
        transform.position = feet + Vector3.up * footOffset;
        controller.enabled = true;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(ledgeFwd), 20f * Time.deltaTime);

        // Hết pha 3 thì kết thúc leo
        if (ph == 3 && k >= 1f) EndMantle();
    }

    // Tìm vị trí gần nhất không bị vướng: thử nhích lên từng 5 cm và lùi ra từng 4 cm
    Vector3 ResolveFeet(Vector3 feet, int ph)
    {
        float r = controller.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z) * 0.97f;
        float h = controller.height * transform.lossyScale.y;
        if (!Blocked(feet, r, h))
        {
            lastFreeFeet = feet;
            return feet;
        }
        Vector3 back = -ledgeFwd;
        for (int i = 1; i <= 14; i++)
        {
            Vector3 up = feet + Vector3.up * (0.05f * i);
            Vector3 bk = feet + back * (0.04f * i);
            if (ph >= 2 && !Blocked(up, r, h)) return lastFreeFeet = up;
            if (!Blocked(bk, r, h)) return lastFreeFeet = bk;
            if (ph < 2 && !Blocked(up, r, h)) return lastFreeFeet = up;
        }
        return lastFreeFeet;
    }

    // Kết thúc leo: trả lại điều khiển, chờ 0.25 giây mới cho bám tiếp
    void EndMantle()
    {
        mantling = false;
        grabCooldown = 0.25f;
        velocity.y = -2f;
        ledgeBody = null;
        if (animator != null) animator.SetBool("IsGrounded", true);
    }

    // LATEUPDATE: chạy SAU Animator, chỉnh xương bằng IK để tay đặt lên mép, chân đạp tường
    void LateUpdate()
    {
        if (!mantling || ledgeBody == null) return;
        int ph;
        float k;
        Phase(out ph, out k);
        float s = bodyH / 1.8f;
        Vector3 up = Vector3.up;
        Vector3 side = Vector3.Cross(up, ledgeFwd).normalized;

        // Theo từng pha: hạ hông bao nhiêu, nghiêng người bao nhiêu, trọng số IK tay/chân
        float crouch, lean, arms, legR, legL;
        if (ph == 0) { crouch = 0f; lean = Mathf.Lerp(0f, 12f, k); arms = Smooth(k * 2.5f); legR = 0.5f * Smooth(k); legL = 0.5f * Smooth(k); }
        else if (ph == 1) { crouch = 0f; lean = Mathf.Lerp(12f, 30f, Smooth(k)); arms = 1f; legR = 0.5f; legL = 0.5f; }
        else if (ph == 2) { crouch = 0.42f * s * Smooth(k); lean = Mathf.Lerp(30f, 38f, k); arms = 1f; legR = Mathf.Lerp(0.5f, 1f, Smooth(k * 2f)); legL = 0.6f; }
        else { crouch = 0.42f * s * (1f - Smooth(k)); lean = Mathf.Lerp(38f, 0f, Smooth(k)); arms = 1f - Smooth(k * 1.6f); legR = 1f - Smooth((k - 0.75f) / 0.25f); legL = legR; }

        if (hips != null && crouch > 0f) hips.position += Vector3.down * crouch + ledgeFwd * crouch * 0.25f;
        if (spine != null && lean > 0.01f) spine.rotation = Quaternion.AngleAxis(lean, side) * spine.rotation;

        Vector3 root = transform.position - Vector3.up * footOffset;
        // IK hai tay: đặt bàn tay lên mép bục, khuỷu tay hướng ra ngoài
        if (arms > 0.001f)
        {
            Vector3 hintL = root + up * 1.0f * s - side * 0.6f * s - ledgeFwd * 0.3f * s;
            Vector3 hintR = root + up * 1.0f * s + side * 0.6f * s - ledgeFwd * 0.3f * s;
            SolveLimb(upL, lowL, handL, W(lHandL), hintL, arms);
            SolveLimb(upR, lowR, handR, W(lHandR), hintR, arms);
        }

        if (hips == null) return;
        Vector3 kneeHint = hips.position + ledgeFwd * 0.8f * s + up * 0.2f * s;
        Vector3 dangle = root - ledgeFwd * 0.12f * s;

        // IK chân phải: lúc bám thì đung đưa, lúc gối thì đưa chân lên mép theo đường cong
        if (legR > 0.001f && footR != null)
        {
            Vector3 tgt;
            if (ph <= 1)
                tgt = dangle + side * 0.11f * s + up * (0.18f * s + 0.08f * s * Mathf.Sin(mantleTime * 9f));
            else if (ph == 2)
            {
                if (!kneeFootSet) { kneeFootSet = true; kneeFootFrom = footR.position; }
                float e = Smooth(k * 1.25f);
                Vector3 a = kneeFootFrom, c = W(lStepR);
                Vector3 mid = Vector3.Lerp(a, c, 0.5f) + up * 0.45f * s - ledgeFwd * 0.15f * s;
                tgt = Vector3.Lerp(Vector3.Lerp(a, mid, e), Vector3.Lerp(mid, c, e), e);
            }
            else
            {
                float e = Smooth((k - 0.45f) / 0.45f);
                Vector3 endR = W(lEnd) + side * 0.11f * s + up * 0.02f;
                tgt = Vector3.Lerp(W(lStepR), endR, e) + up * Mathf.Sin(e * Mathf.PI) * 0.15f * s;
            }
            SolveLimb(thighR, shinR, footR, tgt, kneeHint + side * 0.15f * s, legR);
        }

        // IK chân trái: đung đưa rồi bước lên đứng
        if (legL > 0.001f && footL != null)
        {
            Vector3 tgt;
            if (ph <= 2)
                tgt = dangle - side * 0.11f * s + up * (0.08f * s + 0.06f * s * Mathf.Sin(mantleTime * 9f + 1.5f));
            else
            {
                if (!standFootSet) { standFootSet = true; standFootFromL = footL.position; }
                float e = Smooth(k / 0.6f);
                Vector3 a = standFootFromL, c = W(lStepL);
                Vector3 mid = Vector3.Lerp(a, c, 0.5f) + up * 0.4f * s;
                tgt = Vector3.Lerp(Vector3.Lerp(a, mid, e), Vector3.Lerp(mid, c, e), e);
            }
            SolveLimb(thighL, shinL, footL, tgt, kneeHint - side * 0.15f * s, legL);
        }
    }

    // IK 2 KHỚP tự viết (tay: vai-khuỷu-cổ tay, chân: hông-gối-cổ chân)
    // Biết độ dài 2 đoạn xương và điểm đích, dùng định lý cosin tính góc khớp giữa
    static void SolveLimb(Transform up, Transform low, Transform end, Vector3 target, Vector3 hint, float w)
    {
        if (up == null || low == null || end == null) return;
        float a = Vector3.Distance(up.position, low.position);
        float b = Vector3.Distance(low.position, end.position);
        Vector3 toT = target - up.position;
        // Khoảng cách tới đích, giới hạn để không duỗi quá dài
        float c = Mathf.Clamp(toT.magnitude, 0.01f, (a + b) * 0.995f);
        Vector3 dirT = toT.normalized;
        // Mặt phẳng gập khớp, xác định bởi điểm gợi ý (hint): khuỷu/gối gập về phía hint
        Vector3 n = Vector3.Cross(dirT, hint - up.position);
        if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(dirT, Vector3.forward);
        n.Normalize();
        // Định lý cosin: cos A = (a² + c² - b²) / 2ac, ra góc ở vai/hông
        float cosA = Mathf.Clamp((a * a + c * c - b * b) / (2f * a * c), -1f, 1f);
        // Vị trí khuỷu tay/đầu gối cần đạt
        Vector3 elbow = up.position + Quaternion.AngleAxis(Mathf.Acos(cosA) * Mathf.Rad2Deg, n) * dirT * a;
        // Xoay xương trên để khuỷu tới đúng chỗ, w là mức trộn với animation gốc
        Quaternion r1 = Quaternion.FromToRotation(low.position - up.position, elbow - up.position);
        up.rotation = Quaternion.Slerp(up.rotation, r1 * up.rotation, w);
        // Xoay xương dưới để cổ tay/cổ chân chạm đúng điểm đích
        Quaternion r2 = Quaternion.FromToRotation(end.position - low.position, target - low.position);
        low.rotation = Quaternion.Slerp(low.rotation, r2 * low.rotation, w);
    }
}
