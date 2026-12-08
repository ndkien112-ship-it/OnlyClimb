using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Vòng bo thu hẹp (kiểu battle royale) cho chặng 2. Không cần tách terrain: vòng bo chỉ là một vòng tròn tính bằng khoảng cách.
///  - Nằm chờ cho tới khi nhân vật lên tới đỉnh đồi (Start Point), rồi giới thiệu vòng bo và bắt đầu đếm ngược.
///  - Mỗi "Phase": chờ vài giây, rồi vòng thu nhỏ dần xuống bán kính mới.
///  - Có tường sáng nhìn thấy được, viền đỏ chớp khi ở ngoài vòng, và chết nếu ở ngoài quá Outside Grace Seconds.
///  - Chết thì scene nạp lại, nhân vật hồi sinh ở checkpoint, vòng bo chờ lên đỉnh đồi để bắt đầu lại.
/// Toàn bộ giao diện và tường sáng dựng bằng code. Chọn object này trong Scene để xem các vòng tròn (Gizmos).
/// </summary>
public class ShrinkingZone : MonoBehaviour
{
    [System.Serializable]
    // Một đợt thu hẹp: bán kính mới, thời gian chờ, thời gian thu
    public class Phase
    {
        [Tooltip("Bán kính vùng an toàn sau khi thu hẹp xong (mét)")]
        public float radius = 40f;
        [Tooltip("Chờ bao lâu trước khi bắt đầu thu hẹp (giây)")]
        public float waitSeconds = 10f;
        [Tooltip("Thời gian thu hẹp (giây)")]
        public float shrinkSeconds = 15f;
    }

    [Header("Vị trí")]
    [Tooltip("Tâm của vòng bo. Để trống = dùng chính object này")]
    public Transform center;
    [Tooltip("Bán kính ban đầu, nên phủ hết khu rừng (mét)")]
    public float initialRadius = 90f;

    [Header("Tam vong bo di theo duong leo")]
    // Tâm vòng bo đi theo đường leo (các điểm pathPoints) thay vì đứng yên một chỗ
    public bool followPath = true;
    public bool showBeacons = false;
    public Transform[] pathPoints;

    [Header("Bắt đầu khi nhân vật lên tới đỉnh đồi")]
    [Tooltip("Object rỗng đặt trên đỉnh đồi. Nhân vật tới gần nó thì vòng bo bắt đầu")]
    public Transform startPoint;
    public float startRadius = 6f;
    [Tooltip("Cho phép nhân vật thấp hơn Start Point tối đa bao nhiêu mét (tránh kích hoạt khi đứng dưới chân đồi)")]
    public float startHeightTolerance = 4f;

    [Header("Các đợt thu hẹp")]
    [Tooltip("Thời gian giới thiệu vòng bo trước khi bắt đầu đếm ngược (giây)")]
    public float introSeconds = 6f;
    // 5 đợt mặc định: 90m -> 65 -> 45 -> 30 -> 20 -> 14m, đợt sau ngắn hơn đợt trước
    public Phase[] phases =
    {
        new Phase { radius = 65f, waitSeconds = 45f, shrinkSeconds = 30f },
        new Phase { radius = 45f, waitSeconds = 40f, shrinkSeconds = 30f },
        new Phase { radius = 30f, waitSeconds = 35f, shrinkSeconds = 25f },
        new Phase { radius = 20f, waitSeconds = 30f, shrinkSeconds = 25f },
        new Phase { radius = 14f, waitSeconds = 20f, shrinkSeconds = 20f },
    };

    [Header("Khi ở ngoài vòng")]
    [Tooltip("Ở ngoài vòng quá số giây này thì chết")]
    public float outsideGraceSeconds = 6f;

    // Máy trạng thái của vòng bo: chờ người chơi tới, giới thiệu, chờ, thu hẹp, đợt cuối
    private enum State { Idle, Intro, Waiting, Shrinking, Done }

    private static readonly Color SafeColor = new Color(0.25f, 0.85f, 1.0f);
    private static readonly Color ShrinkColor = new Color(1.0f, 0.55f, 0.15f);
    private static readonly Color DangerColor = new Color(1.0f, 0.2f, 0.18f);

    private State state = State.Idle;
    private PlayerController player;
    private bool killed;

    private float radius, timer, fromRadius, toRadius, outsideTimer;
    private int phaseIndex;

    // Tường sáng
    private Transform wall, previewWall;
    private Material wallMat, previewMat;
    private CharacterController playerBody;
    private readonly System.Collections.Generic.List<LineRenderer> beacons = new System.Collections.Generic.List<LineRenderer>();
    private Material beaconMat;

    // Giao diện
    private Image vignette;
    private CanvasGroup warnGroup, statusGroup;
    private TextMeshProUGUI warnTitle, warnTime, statusText;

    private Vector3 Center { get { return center != null ? center.position : transform.position; } }

    private Vector3[] sortedPath;

    // Sắp xếp các điểm đường leo theo độ cao để tra nhanh
    private void CachePath()
    {
        sortedPath = null;
        if (!followPath || pathPoints == null) return;
        System.Collections.Generic.List<Vector3> list = new System.Collections.Generic.List<Vector3>();
        foreach (Transform t in pathPoints) if (t != null) list.Add(t.position);
        if (list.Count < 2) return;
        list.Sort((a, b) => a.y.CompareTo(b.y));
        sortedPath = list.ToArray();
    }

    // Tâm vòng bo tại độ cao y: tìm 2 điểm đường leo kẹp độ cao đó, nội suy mượt giữa chúng (SmoothStep)
    public Vector3 CenterAt(float y)
    {
        if (sortedPath == null || sortedPath.Length < 2)
        {
            if (!Application.isPlaying) CachePath();
            if (sortedPath == null || sortedPath.Length < 2) return Center;
        }
        if (y <= sortedPath[0].y) return new Vector3(sortedPath[0].x, y, sortedPath[0].z);
        for (int i = 1; i < sortedPath.Length; i++)
        {
            if (y > sortedPath[i].y) continue;
            Vector3 a = sortedPath[i - 1], b = sortedPath[i];
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.y, b.y, y));
            return new Vector3(Mathf.Lerp(a.x, b.x, k), y, Mathf.Lerp(a.z, b.z, k));
        }
        Vector3 top = sortedPath[sortedPath.Length - 1];
        return new Vector3(top.x, y, top.z);
    }

    void OnDestroy()
    {
        if (wall != null) Destroy(wall.gameObject);
        if (previewWall != null) Destroy(previewWall.gameObject);
        foreach (LineRenderer b in beacons) if (b != null) Destroy(b.gameObject);
    }

    void Start()
    {
        CachePath();
        player = FindObjectOfType<PlayerController>();

        if (startPoint == null)
            Debug.LogWarning("[ShrinkingZone] Chưa gán Start Point (object rỗng đặt trên đỉnh đồi) nên vòng bo sẽ không bao giờ bắt đầu.");
    }

    // Mỗi khung hình: chạy máy trạng thái, kiểm tra người chơi ở ngoài vòng, cập nhật tường sáng
    void Update()
    {
        if (player == null)
        {
            player = FindObjectOfType<PlayerController>();
            if (player == null) return;
        }

        float dt = Time.deltaTime;

        switch (state)
        {
            // Chờ người chơi lên tới đỉnh đồi (Start Point) mới bắt đầu
            case State.Idle:
                if (ReachedStart()) Begin();
                return;

            case State.Intro:
                timer -= dt;
                SetStatus("SAFE ZONE ACTIVE", SafeColor);
                if (timer <= 0f) EnterWaiting(0);
                break;

            // Đếm ngược tới đợt thu hẹp tiếp theo
            case State.Waiting:
                timer -= dt;
                SetStatus("ZONE CLOSING IN " + Mathf.CeilToInt(Mathf.Max(0f, timer)) + "s", SafeColor);
                if (timer <= 0f) StartShrinking();
                break;

            // Thu hẹp: bán kính giảm dần từ fromRadius về toRadius bằng Mathf.Lerp theo tiến độ u (0..1)
            case State.Shrinking:
                timer -= dt;
                {
                    Phase ph = phases[phaseIndex];
                    float u = 1f - Mathf.Clamp01(timer / Mathf.Max(0.01f, ph.shrinkSeconds));
                    radius = Mathf.Lerp(fromRadius, toRadius, u);
                    SetStatus("ZONE SHRINKING!", ShrinkColor);
                    if (timer <= 0f)
                    {
                        radius = toRadius;
                        // Hết các đợt thì dừng ở vòng cuối
                        if (phaseIndex + 1 >= phases.Length)
                        {
                            state = State.Done;
                        }
                        else
                        {
                            EnterWaiting(phaseIndex + 1);
                        }
                    }
                }
                break;

            case State.Done:
                SetStatus("FINAL ZONE", ShrinkColor);
                break;
        }

        UpdateOutside(dt);
        UpdateWall();
    }

    // ------------------------------------------------------------------
    //  Điều khiển các giai đoạn
    // ------------------------------------------------------------------

    // Người chơi đã tới gần Start Point chưa (hoặc đã leo cao hơn nó 10 m)
    private bool ReachedStart()
    {
        if (startPoint == null) return false;

        Vector3 p = player.transform.position;
        Vector3 s = startPoint.position;
        float dx = p.x - s.x;
        float dz = p.z - s.z;
        if (p.y > s.y + 10f) return true;
        return Mathf.Sqrt(dx * dx + dz * dz) <= startRadius && p.y >= s.y - startHeightTolerance;
    }

    // Bắt đầu vòng bo: dựng tường sáng, dựng giao diện, hiện thông báo
    private void Begin()
    {
        radius = initialRadius;
        timer = introSeconds;
        state = State.Intro;

        BuildWall();
        BuildUI();

        CheckpointManager.ShowToast("SAFE ZONE", "STAY INSIDE THE CIRCLE");
    }

    private void EnterWaiting(int index)
    {
        phaseIndex = index;
        timer = phases[index].waitSeconds;
        state = State.Waiting;
    }

    // Ghi nhớ bán kính đầu và cuối của đợt này rồi chuyển sang thu hẹp
    private void StartShrinking()
    {
        fromRadius = radius;
        toRadius = phases[phaseIndex].radius;
        timer = phases[phaseIndex].shrinkSeconds;
        state = State.Shrinking;

        CheckpointManager.ShowToast("ZONE SHRINKING", "MOVE TO THE SAFE ZONE");
    }

    // ------------------------------------------------------------------
    //  Ngoài vòng
    // ------------------------------------------------------------------

    // Kiểm tra người chơi ở ngoài vòng: so khoảng cách ngang tới tâm với bán kính
    private void UpdateOutside(float dt)
    {
        Vector3 p = player.transform.position;
        Vector3 c = CenterAt(p.y);
        float dx = p.x - c.x;
        float dz = p.z - c.z;
        float dist = Mathf.Sqrt(dx * dx + dz * dz);
        bool outside = dist > radius;

        // Ở ngoài thì đếm thời gian, vào trong thì giảm dần
        if (outside) outsideTimer += dt;
        else outsideTimer = Mathf.Max(0f, outsideTimer - dt * 2f);

        // Ngoài vòng quá 6 giây thì chết (dùng lại hiệu ứng chết dung nham)
        if (outside && !killed && outsideTimer >= outsideGraceSeconds)
        {
            killed = true;
            PlayerAudioController pac = player.GetComponent<PlayerAudioController>();
            if (pac != null) pac.StartCoroutine("HandleLavaDeath"); // dùng lại đúng hiệu ứng chết như dung nham
            StartCoroutine(KillFallback());
        }

        // Hiệu ứng viền đỏ + cảnh báo
        // Mức nguy hiểm 0..1: viền màn hình đỏ dần và nhấp nháy nhanh dần
        float danger = Mathf.Clamp01(outsideTimer / Mathf.Max(0.1f, outsideGraceSeconds));
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (6f + 10f * danger));

        if (vignette != null)
        {
            float a = outside ? 0.15f + 0.35f * danger + 0.1f * pulse : danger * 0.3f;
            vignette.color = new Color(1f, 0.1f, 0.08f, Mathf.Clamp01(a));
        }

        if (warnGroup != null)
        {
            warnGroup.alpha = Mathf.MoveTowards(warnGroup.alpha, outside ? 1f : 0f, dt * 6f);
            if (outside)
            {
                warnTitle.text = "OUT OF ZONE";
                // Hiện số mét cần chạy vào và số giây còn lại
                warnTime.text = "MOVE IN " + Mathf.CeilToInt(dist - radius) + "m   " + Mathf.Max(0f, outsideGraceSeconds - outsideTimer).ToString("0.0") + "s";
                warnTitle.rectTransform.localScale = Vector3.one * (1f + 0.06f * pulse);
            }
        }

        if (wallMat != null) wallMat.SetFloat("_Pulse", outside ? 1f : 0f);
    }

    /// <summary>Nếu cách trên không làm nhân vật chết, đặt một vùng trigger tag Lava ngay chỗ nhân vật (dung nham thật cũng giết theo cách đó).</summary>
    private IEnumerator KillFallback()
    {
        yield return new WaitForSeconds(0.8f);

        CharacterController cc = player != null ? player.GetComponent<CharacterController>() : null;
        if (cc != null && cc.enabled)
        {
            GameObject k = new GameObject("Zone_Kill");
            k.tag = "Lava";
            k.transform.position = player.transform.position + Vector3.up;
            BoxCollider b = k.AddComponent<BoxCollider>();
            b.isTrigger = true;
            b.size = Vector3.one * 3f;
            Destroy(k, 2f);
        }
    }

    // ------------------------------------------------------------------
    //  Tường sáng
    // ------------------------------------------------------------------

    private void BuildWall()
    {
        Mesh mesh = BuildCylinderMesh(160);
        Shader sh = Resources.Load<Shader>("ZoneWallV2");
        if (sh == null) sh = Resources.Load<Shader>("ZoneWall");
        if (sh == null) sh = Shader.Find("Sprites/Default");

        wallMat = new Material(sh);
        wallMat.SetColor("_Color", SafeColor);
        wall = MakeShell("Zone_Wall", mesh, wallMat);

        previewMat = new Material(sh);
        previewMat.SetFloat("_Preview", 1f);
        previewWall = MakeShell("Zone_NextRing", mesh, previewMat);
        previewWall.gameObject.SetActive(false);

        beaconMat = new Material(Shader.Find("Sprites/Default"));
        if (sortedPath != null)
            foreach (Vector3 p in sortedPath)
            {
                GameObject g = new GameObject("Zone_Beacon");
                LineRenderer lr = g.AddComponent<LineRenderer>();
                lr.sharedMaterial = beaconMat;
                lr.positionCount = 2;
                lr.useWorldSpace = true;
                lr.SetPosition(0, p);
                lr.SetPosition(1, p + Vector3.up * 7f);
                lr.widthCurve = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 0.05f));
                lr.numCapVertices = 4;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                beacons.Add(lr);
            }

        UpdateWall();
    }

    private Transform MakeShell(string name, Mesh mesh, Material mat)
    {
        GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go.transform;
    }

    private float FeetY()
    {
        if (player == null) return Center.y;
        if (playerBody == null) playerBody = player.GetComponent<CharacterController>();
        return playerBody != null && playerBody.enabled ? playerBody.bounds.min.y : player.transform.position.y;
    }

    // Tường sáng: scale theo bán kính, chỉnh thông số shader (_Tiles, _FadeDist, _Color) mỗi khung hình
    private void UpdateWall()
    {
        if (wall == null) return;

        float feet = FeetY();
        Vector3 c = player != null && sortedPath != null ? CenterAt(feet) : Center;
        const float height = 140f;
        Vector3 pos = new Vector3(c.x, c.y - 40f, c.z);
        Vector4 pp = player != null ? new Vector4(player.transform.position.x, feet, player.transform.position.z, 0f) : new Vector4(c.x, c.y, c.z, 0f);

        wall.position = pos;
        wall.localScale = new Vector3(radius, height, radius);
        wallMat.SetFloat("_Tiles", Mathf.Max(8f, 2f * Mathf.PI * radius / 3f));
        wallMat.SetVector("_PlayerPos", pp);
        wallMat.SetFloat("_FadeDist", Mathf.Clamp(radius * 0.6f, 8f, 22f));
        wallMat.SetFloat("_Band", 9f);

        Color target = outsideTimer > 0.05f ? DangerColor : (state == State.Shrinking || state == State.Done ? ShrinkColor : SafeColor);
        Color cur = wallMat.GetColor("_Color");
        wallMat.SetColor("_Color", Color.Lerp(cur, target, Time.deltaTime * 4f));

        float next = -1f;
        if (state == State.Waiting) next = phases[phaseIndex].radius;
        else if (state == State.Shrinking) next = toRadius;
        bool showNext = next > 0f && next < radius - 0.5f;
        previewWall.gameObject.SetActive(showNext);
        if (showNext)
        {
            previewWall.position = pos;
            previewWall.localScale = new Vector3(next, height, next);
            previewMat.SetFloat("_Tiles", Mathf.Max(8f, 2f * Mathf.PI * next / 3f));
            previewMat.SetVector("_PlayerPos", pp);
            previewMat.SetFloat("_Band", 9f);
        }

        int shown = 0;
        float beat = 0.75f + 0.25f * Mathf.Sin(Time.time * 3f);
        for (int i = 0; i < beacons.Count; i++)
        {
            LineRenderer lr = beacons[i];
            if (lr == null) continue;
            bool ahead = showBeacons && sortedPath[i].y > feet + 2f && shown < 2;
            lr.enabled = ahead;
            if (!ahead) continue;
            float strength = (shown == 0 ? 0.75f : 0.4f) * beat;
            Color col = Color.Lerp(SafeColor, Color.white, 0.35f);
            lr.startColor = new Color(col.r, col.g, col.b, strength);
            lr.endColor = new Color(col.r, col.g, col.b, 0f);
            shown++;
        }
    }

    private static Mesh BuildCylinderMesh(int segments)
    {
        Vector3[] v = new Vector3[(segments + 1) * 2];
        Vector2[] uv = new Vector2[v.Length];
        int[] tris = new int[segments * 6];

        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float a = u * Mathf.PI * 2f;
            float x = Mathf.Cos(a);
            float z = Mathf.Sin(a);
            v[i * 2] = new Vector3(x, 0f, z);
            v[i * 2 + 1] = new Vector3(x, 1f, z);
            uv[i * 2] = new Vector2(u, 0f);
            uv[i * 2 + 1] = new Vector2(u, 1f);
        }

        for (int i = 0; i < segments; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            int t = i * 6;
            tris[t] = a; tris[t + 1] = b; tris[t + 2] = c;
            tris[t + 3] = c; tris[t + 4] = b; tris[t + 5] = d;
        }

        Mesh m = new Mesh();
        m.name = "ZoneCylinder";
        m.vertices = v;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateBounds();
        return m;
    }

    // ------------------------------------------------------------------
    //  Giao diện
    // ------------------------------------------------------------------

    private void BuildUI()
    {
        GameObject cgo = new GameObject("Zone_Canvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);

        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 55;

        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Viền đỏ toàn màn hình khi ở ngoài vòng
        GameObject vg = new GameObject("Zone_Vignette", typeof(RectTransform), typeof(Image));
        vg.transform.SetParent(cgo.transform, false);
        RectTransform vr = (RectTransform)vg.transform;
        vr.anchorMin = Vector2.zero;
        vr.anchorMax = Vector2.one;
        vr.offsetMin = vr.offsetMax = Vector2.zero;
        vignette = vg.GetComponent<Image>();
        vignette.sprite = MakeVignetteSprite();
        vignette.color = new Color(1f, 0.1f, 0.08f, 0f);
        vignette.raycastTarget = false;

        // Cảnh báo giữa màn hình
        GameObject wg = new GameObject("Zone_Warning", typeof(RectTransform), typeof(CanvasGroup));
        wg.transform.SetParent(cgo.transform, false);
        RectTransform wr = (RectTransform)wg.transform;
        wr.anchorMin = wr.anchorMax = new Vector2(0.5f, 0.68f);
        wr.pivot = new Vector2(0.5f, 0.5f);
        wr.sizeDelta = new Vector2(800f, 180f);
        warnGroup = wg.GetComponent<CanvasGroup>();
        warnGroup.alpha = 0f;
        warnGroup.blocksRaycasts = false;
        warnGroup.interactable = false;

        warnTitle = MakeText(wg.transform, "Warn_Title", 72f, new Color(1f, 0.3f, 0.25f));
        RectTransform t1 = warnTitle.rectTransform;
        t1.anchorMin = new Vector2(0f, 0.45f);
        t1.anchorMax = new Vector2(1f, 1f);
        t1.offsetMin = t1.offsetMax = Vector2.zero;

        warnTime = MakeText(wg.transform, "Warn_Count", 56f, Color.white);
        RectTransform t2 = warnTime.rectTransform;
        t2.anchorMin = new Vector2(0f, 0f);
        t2.anchorMax = new Vector2(1f, 0.5f);
        t2.offsetMin = t2.offsetMax = Vector2.zero;

        // Thẻ trạng thái bên trái (dưới đồng hồ và số lần chết)
        Vector2 size = new Vector2(430f, 72f);
        GameObject sg = new GameObject("Zone_Status", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        sg.transform.SetParent(cgo.transform, false);
        RectTransform sr = (RectTransform)sg.transform;
        sr.anchorMin = sr.anchorMax = new Vector2(0f, 1f);
        sr.pivot = new Vector2(0.5f, 0.5f);
        sr.sizeDelta = size;
        sr.anchoredPosition = new Vector2(30f + size.x * 0.5f, -(222f + size.y * 0.5f));
        statusGroup = sg.GetComponent<CanvasGroup>();
        statusGroup.blocksRaycasts = false;
        statusGroup.interactable = false;

        Image simg = sg.GetComponent<Image>();
        simg.raycastTarget = false;
        Shader shader = Resources.Load<Shader>("LavaButtonUI");
        if (shader != null)
        {
            Material mat = new Material(shader);
            mat.SetFloat("_Mode", 3f);
            mat.SetFloat("_Aspect", size.x / size.y);
            mat.SetFloat("_Radius", 0.5f);
            mat.SetFloat("_BorderWidth", 0.045f);
            mat.SetColor("_BorderLight", new Color(0.7f, 0.95f, 1f));
            mat.SetColor("_BorderDark", new Color(0.1f, 0.4f, 0.65f));
            simg.material = mat;
            simg.color = Color.white;
        }
        else
        {
            simg.color = new Color(0f, 0f, 0f, 0.65f);
        }

        statusText = MakeText(sg.transform, "Status_Value", 34f, Color.white);
        RectTransform st = statusText.rectTransform;
        st.anchorMin = Vector2.zero;
        st.anchorMax = Vector2.one;
        st.offsetMin = new Vector2(16f, 0f);
        st.offsetMax = new Vector2(-16f, 0f);
    }

    private void SetStatus(string text, Color color)
    {
        if (statusText == null) return;
        statusText.text = text;
        statusText.color = color;
    }

    private static TextMeshProUGUI MakeText(Transform parent, string name, float size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = ""; // không để null (GameManagerUI.FindUITexts đọc t.text.Contains(...) trên mọi chữ trong scene)
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.raycastTarget = false;
        t.enableWordWrapping = false;
        t.characterSpacing = 4f;
        t.outlineWidth = 0.22f;
        t.outlineColor = new Color32(20, 6, 6, 255);
        return t;
    }

    private static Sprite vignetteSprite;

    private static Sprite MakeVignetteSprite()
    {
        if (vignetteSprite != null) return vignetteSprite;

        const int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((d - 0.45f) / 0.75f);
                a *= a;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        vignetteSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        return vignetteSprite;
    }

    // ------------------------------------------------------------------
    //  Gizmos: chọn object này trong Scene để xem các vòng tròn
    // ------------------------------------------------------------------

    void OnDrawGizmosSelected()
    {
        Vector3 c = Center;
        DrawCircle(c, initialRadius, new Color(1f, 1f, 1f, 0.9f));

        if (phases != null)
        {
            for (int i = 0; i < phases.Length; i++)
            {
                float k = (i + 1f) / phases.Length;
                DrawCircle(c, phases[i].radius, Color.Lerp(Color.yellow, Color.red, k));
            }
        }

        if (startPoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(startPoint.position, startRadius);
        }

        CachePath();
        if (sortedPath != null)
        {
            float last = phases != null && phases.Length > 0 ? phases[phases.Length - 1].radius : 6f;
            for (int i = 0; i < sortedPath.Length; i++)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawSphere(sortedPath[i], 1.2f);
                if (i > 0) Gizmos.DrawLine(sortedPath[i - 1], sortedPath[i]);
                RingAt(sortedPath[i], initialRadius, new Color(1f, 1f, 1f, 0.35f));
                RingAt(sortedPath[i], last, new Color(1f, 0.3f, 0.2f, 0.8f));
            }
        }
    }

    private static void RingAt(Vector3 c, float r, Color col)
    {
        Gizmos.color = col;
        Vector3 prev = c + new Vector3(r, 0f, 0f);
        for (int i = 1; i <= 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;
            Vector3 next = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }

    /// <summary>Vẽ vòng tròn bám theo mặt Terrain (cao hơn mặt đất một chút) để luôn nhìn thấy, không bị chôn dưới đồi.</summary>
    private static void DrawCircle(Vector3 c, float r, Color col)
    {
        Gizmos.color = col;
        const int steps = 96;
        Vector3 prev = GroundPoint(c, r, 0f);
        for (int i = 1; i <= steps; i++)
        {
            Vector3 next = GroundPoint(c, r, i / (float)steps);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }

    private static Vector3 GroundPoint(Vector3 c, float r, float t)
    {
        float a = t * Mathf.PI * 2f;
        Vector3 p = new Vector3(c.x + Mathf.Cos(a) * r, c.y, c.z + Mathf.Sin(a) * r);

        Terrain[] terrains = Terrain.activeTerrains;
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain tr = terrains[i];
            if (tr == null || tr.terrainData == null) continue;

            Vector3 tp = tr.transform.position;
            Vector3 size = tr.terrainData.size;
            if (p.x >= tp.x && p.x <= tp.x + size.x && p.z >= tp.z && p.z <= tp.z + size.z)
            {
                p.y = tr.SampleHeight(p) + tp.y + 0.6f;
                return p;
            }
        }
        return p; // ngoài phạm vi Terrain: giữ độ cao của tâm
    }
}
