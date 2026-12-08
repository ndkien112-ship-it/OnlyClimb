using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100)]
// QUÁI ĐUỔI: máy trạng thái Sleep (ngủ) -> Waking (thức) -> Chase (đuổi) -> Attack (cắn) -> Dead.
// Quái cũng cài ITrapTarget nên bẫy đánh được cả quái. Cắn trúng người chơi thì quái biến mất (kiểu cảm tử).
public class ChaserMonster : MonoBehaviour, ITrapTarget
{
    // Tầm phát hiện người chơi, tầm mất dấu, có cần nhìn thấy trực tiếp không
    [Header("Detection")]
    public float wakeRange = 14f;
    public float loseRange = 45f;
    public bool needLineOfSight = true;

    [Header("Movement")]
    public float speed = 4.3f;
    public float acceleration = 14f;
    public float turnSpeed = 540f;
    public float gravity = -20f;
    public float jumpHeight = 1.3f;
    public float knockbackDrag = 9f;
    public float separation = 1.6f;

    [Header("Avoid Traps")]
    // Bật chế độ né bẫy và né vực
    public bool avoidTraps = true;
    public float dangerMargin = 0.35f;
    public float maxDrop = 3f;

    [Header("Bite")]
    public float biteReach = 0.35f;

    [Header("Animation")]
    public AnimationClip idleClip;
    public AnimationClip walkClip;
    public AnimationClip runClip;
    public AnimationClip sleepClip;
    public AnimationClip jumpClip;
    public AnimationClip fallClip;
    public AnimationClip attackClip;
    public GameObject rigModel;
    public float animWalkSpeed = 1.8f;
    public float animRunSpeed = 4.5f;
    public float crossFade = 0.15f;

    [Header("Look")]
    public float hopHeight = 0.22f;
    public float hopRate = 9f;
    public Color zzzColor = new Color(0.75f, 0.85f, 1f);

    [Header("Sound")]
    public AudioClip wakeClip;
    public AudioClip biteClip;
    public AudioClip poofClip;
    [Range(0f, 1f)] public float volume = 0.8f;

    [Header("Debug")]
    [SerializeField] string status = "";

    static AudioClip huh, chomp, poof;
    static Material dotMat;
    static readonly List<ChaserMonster> pack = new List<ChaserMonster>();

    enum State { Sleep, Waking, Chase, Attack, Dead }
    State state = State.Sleep;
    float stateTime;

    CharacterController cc;
    Transform visual;
    Vector3 visualRestPos;
    Vector3 visualRestScale;
    Vector3 velocity;
    Vector3 moveVelocity;
    Vector3 externalVelocity;
    float stunTimer;
    float launchLock;
    float stuckTimer;
    float startY;
    float lostTimer;
    Vector3 lastPos;
    TextMesh[] zzz;
    TextMesh alert;
    PlayerController target;
    CharacterController targetBody;
    AudioSource audioSrc;

    Transform[] bones;
    Vector3[] fromPos;
    Quaternion[] fromRot;
    Vector3[] fromScale;
    AnimationClip curClip, prevClip;
    float curTime, prevTime, curRate = 1f, prevRate = 1f, fade = 1f;
    bool curLoop = true, prevLoop = true;
    float airTime;
    bool blocked;
    float avoidTimer;
    Vector3 avoidDir;
    int avoidSide;
    static readonly int[] avoidAngles = { 30, 55, 80, 105, 135, 165 };
    GameObject animRoot;
    // ClipSampler: phát animation bằng Playables API (chạy được trong bản build)
    ClipSampler sampler;
    Vector3 vPos, vScale;
    Quaternion vRot = Quaternion.identity;
    bool bitten;

    public static bool AnyAwake
    {
        get
        {
            foreach (ChaserMonster m in pack)
                if (m != null && (m.state == State.Waking || m.state == State.Chase || m.state == State.Attack)) return true;
            return false;
        }
    }

    // Có quái nào đang săn gần người chơi không (để hiện HUD vết cắn)
    public static bool HuntingNear(Vector3 pos, float range, float height)
    {
        foreach (ChaserMonster m in pack)
        {
            if (m == null || !(m.state == State.Waking || m.state == State.Chase || m.state == State.Attack)) continue;
            Vector3 d = m.transform.position - pos;
            if (Mathf.Abs(d.y) > height) continue;
            d.y = 0f;
            if (d.sqrMagnitude <= range * range) return true;
        }
        return false;
    }

    public CharacterController Body { get { return cc; } }
    public bool IsPlayer { get { return false; } }
    public bool Active { get { return state != State.Dead && cc != null && cc.enabled; } }
    public float VerticalVelocity { get { return velocity.y; } }
    public float SurfaceTraction { get; set; } = 1f;
    public float SurfaceSpeedMultiplier { get; set; } = 1f;
    public float SurfaceJumpMultiplier { get; set; } = 1f;
    public Vector3 WindVelocity { get; set; }

    // Chuẩn bị: lấy/tạo CharacterController theo kích thước mô hình, tìm clip animation, âm thanh
    void Awake()
    {
#if UNITY_EDITOR
        FindClips();
#endif
        if (rigModel != null && GetComponentInChildren<SkinnedMeshRenderer>() == null) SwapToRig();
        Bounds b = MeasureLocal();

        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;

        visual = new GameObject("Visual").transform;
        visual.SetParent(transform, false);
        visual.localPosition = new Vector3(b.center.x, b.min.y, b.center.z);
        List<Transform> kids = new List<Transform>();
        foreach (Transform c in transform) if (c != visual) kids.Add(c);
        foreach (Transform c in kids) c.SetParent(visual, true);

        MeshFilter rootMf = GetComponent<MeshFilter>();
        MeshRenderer rootMr = GetComponent<MeshRenderer>();
        if (rootMf != null && rootMr != null && rootMr.enabled)
        {
            GameObject v = new GameObject("Mesh");
            v.layer = gameObject.layer;
            v.transform.SetParent(visual, false);
            v.transform.localPosition = -visual.localPosition;
            v.AddComponent<MeshFilter>().sharedMesh = rootMf.sharedMesh;
            MeshRenderer r = v.AddComponent<MeshRenderer>();
            r.sharedMaterials = rootMr.sharedMaterials;
            r.shadowCastingMode = rootMr.shadowCastingMode;
            rootMr.enabled = false;
        }
        foreach (Animator an in GetComponentsInChildren<Animator>()) an.enabled = false;
        if (animRoot == null) animRoot = visual.gameObject;
        List<Transform> bl = new List<Transform>();
        foreach (Transform t in animRoot.transform.GetComponentsInChildren<Transform>(true))
            if (t != animRoot.transform && t.GetComponent<Renderer>() == null) bl.Add(t);
        bones = bl.ToArray();
        fromPos = new Vector3[bones.Length];
        fromRot = new Quaternion[bones.Length];
        fromScale = new Vector3[bones.Length];

        visualRestPos = visual.localPosition;
        visualRestScale = visual.localScale;
        vPos = visualRestPos;
        vScale = visualRestScale;
        vRot = Quaternion.identity;

        cc = GetComponent<CharacterController>();
        if (cc == null) cc = gameObject.AddComponent<CharacterController>();
        float radius = Mathf.Max(b.extents.x, b.extents.z) * 0.75f;
        cc.radius = Mathf.Max(0.05f, radius);
        cc.height = Mathf.Max(b.size.y, cc.radius * 2f);
        cc.center = new Vector3(b.center.x, b.min.y + cc.height * 0.5f + 0.02f, b.center.z);
        cc.slopeLimit = 55f;
        cc.stepOffset = Mathf.Min(0.35f, cc.height * 0.3f);
        cc.skinWidth = Mathf.Max(0.01f, cc.radius * 0.08f);

        startY = transform.position.y;
        lastPos = transform.position;

        BuildText();
        BuildAudio();
    }

    Bounds MeasureLocal()
    {
        Bounds b = new Bounds();
        bool first = true;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = new Vector3(
                    (i & 1) == 0 ? mb.min.x : mb.max.x,
                    (i & 2) == 0 ? mb.min.y : mb.max.y,
                    (i & 4) == 0 ? mb.min.z : mb.max.z);
                Vector3 l = transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (first) { b = new Bounds(l, Vector3.zero); first = false; }
                else b.Encapsulate(l);
            }
        }
        foreach (SkinnedMeshRenderer sm in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            Bounds wb = sm.bounds;
            Vector3 l1 = transform.InverseTransformPoint(wb.min), l2 = transform.InverseTransformPoint(wb.max);
            if (first) { b = new Bounds(l1, Vector3.zero); first = false; }
            b.Encapsulate(l1);
            b.Encapsulate(l2);
        }
        if (first) b = new Bounds(Vector3.up * 0.5f, Vector3.one);
        return b;
    }

    void SwapToRig()
    {
        Bounds old = MeasureLocal();
        MeshRenderer own = GetComponent<MeshRenderer>();
        if (own != null) own.enabled = false;
        MeshFilter ownMf = GetComponent<MeshFilter>();
        if (ownMf != null) ownMf.sharedMesh = null;
        foreach (Transform c in transform)
        {
            c.gameObject.SetActive(false);
            Destroy(c.gameObject);
        }

        Transform holder = new GameObject("Rig").transform;
        holder.SetParent(transform, false);
        GameObject rig = Instantiate(rigModel, holder);
        rig.transform.localPosition = Vector3.zero;
        rig.transform.localRotation = Quaternion.identity;
        rig.name = rigModel.name;
        animRoot = rig;

        Bounds nb = MeasureLocal();
        float k = nb.size.y > 0.0001f ? old.size.y / nb.size.y : 1f;
        holder.localScale = Vector3.one * k;
        nb = MeasureLocal();
        holder.localPosition += new Vector3(old.center.x - nb.center.x, old.min.y - nb.min.y, old.center.z - nb.center.z);
    }

    // Đăng ký vào TrapTargets (để bẫy tác động được) và vào danh sách đàn quái
    void OnEnable()
    {
        TrapTargets.Register(this);
        if (!pack.Contains(this)) pack.Add(this);
    }

    void OnDisable()
    {
        TrapTargets.Unregister(this);
        pack.Remove(this);
    }

    // UPDATE: chạy máy trạng thái, rồi tính di chuyển giống người chơi (CharacterController + trọng lực)
    void Update()
    {
        if (state == State.Dead) return;
        float dt = Time.deltaTime;

        if (target == null)
        {
            // Tìm người chơi một lần rồi nhớ lại
            target = FindObjectOfType<PlayerController>();
            if (target != null) targetBody = target.Body;
        }

        stateTime += dt;
        if (stunTimer > 0f) stunTimer -= dt;
        if (launchLock > 0f) launchLock -= dt;

        Vector3 desired = Vector3.zero;
        bool canSeeTarget = target != null && target.Active;
        float dist = canSeeTarget ? Vector3.Distance(transform.position, target.transform.position) : float.MaxValue;

        // Mỗi trạng thái là một case
        switch (state)
        {
            // Ngủ: người chơi vào tầm wakeRange và nhìn thấy được (HasSight) thì thức dậy
            case State.Sleep:
                status = "Sleeping";
                if (canSeeTarget && dist <= wakeRange && (!needLineOfSight || HasSight())) Enter(State.Waking);
                break;

            // Thức dậy 0.7 giây (nhảy lên giật mình, hiện dấu "!") rồi bắt đầu đuổi
            case State.Waking:
                status = "Waking up!";
                if (stateTime >= 0.7f) Enter(State.Chase);
                break;

            // Đuổi: mất dấu quá 3 giây thì ngủ lại
            case State.Chase:
                if (!canSeeTarget || dist > loseRange)
                {
                    lostTimer += dt;
                    status = "Lost target";
                    if (lostTimer > 3f) Enter(State.Sleep);
                }
                else
                {
                    lostTimer = 0f;
                    status = "Chasing (" + dist.ToString("0") + "m)";
                    // Hướng muốn đi = hướng tới người chơi (bỏ trục Y)
                    Vector3 to = target.transform.position - transform.position;
                    to.y = 0f;
                    if (to.sqrMagnitude > 0.01f) desired = to.normalized;
                    // Cộng lực đẩy tách khỏi quái khác để không chồng lên nhau
                    desired += Separation();
                    if (desired.sqrMagnitude > 1f) desired.Normalize();
                    // Đổi hướng nếu phía trước có bẫy hoặc vực
                    if (avoidTraps) desired = AvoidDanger(desired, dt);
                    // Đủ gần thì chuyển sang cắn
                    if (stunTimer <= 0f && InReach(0f)) Enter(State.Attack);
                }
                break;

            // Cắn: quay mặt về người chơi, tới đúng khung hình cắn thì kiểm tra trúng
            case State.Attack:
                status = "Dang can!";
                if (canSeeTarget)
                {
                    Vector3 face = target.transform.position - transform.position;
                    face.y = 0f;
                    if (face.sqrMagnitude > 0.001f)
                        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face), turnSpeed * 1.5f * dt);
                }
                float hitAt = attackClip != null ? Mathf.Clamp(attackClip.length * 0.4f, 0.12f, 0.35f) : 0.2f;
                if (!bitten && stateTime >= hitAt)
                {
                    bitten = true;
                    if (canSeeTarget && stunTimer <= 0f && InReach(biteReach + 0.6f))
                    {
                        // Trúng: người chơi bị tính một vết cắn, quái biến mất
                        DoBite();
                        return;
                    }
                }
                float endAt = attackClip != null ? Mathf.Max(hitAt + 0.1f, attackClip.length * 0.8f) : 0.45f;
                // Cắn hụt thì quay lại đuổi
                if (stateTime >= endAt) Enter(State.Chase);
                break;
        }

        if (state == State.Dead) return;

        if (stunTimer > 0f || state == State.Attack) desired = Vector3.zero;

        // Tăng tốc dần tới vận tốc mong muốn (MoveTowards), mặt trơn thì tăng tốc chậm hơn
        Vector3 wantVel = desired * speed * SurfaceSpeedMultiplier;
        float accel = acceleration * Mathf.Lerp(0.12f, 1f, SurfaceTraction);
        moveVelocity = Vector3.MoveTowards(moveVelocity, wantVel, accel * dt);

        if (moveVelocity.sqrMagnitude > 0.05f)
        {
            Quaternion look = Quaternion.LookRotation(new Vector3(moveVelocity.x, 0f, moveVelocity.z));
            // Xoay dần về hướng đang chạy với tốc độ góc giới hạn
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * dt);
        }

        bool grounded = cc.isGrounded;
        airTime = grounded ? 0f : airTime + dt;
        if (grounded && velocity.y < 0f && launchLock <= 0f) velocity.y = -2f;

        // Phát hiện bị kẹt: 0.35 giây mà đi không được 1/4 quãng mong muốn thì tự nhảy qua vật cản
        if (state == State.Chase && grounded && stunTimer <= 0f && wantVel.sqrMagnitude > 1f && !blocked)
        {
            Vector3 moved = transform.position - lastPos;
            moved.y = 0f;
            stuckTimer = moved.magnitude < speed * dt * 0.25f ? stuckTimer + dt : 0f;
            if (stuckTimer > 0.35f)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * SurfaceJumpMultiplier * -2f * gravity);
                launchLock = 0.2f;
                stuckTimer = 0f;
            }
        }
        lastPos = transform.position;

        // Trọng lực giống người chơi
        velocity.y += gravity * dt;
        externalVelocity = Vector3.MoveTowards(externalVelocity, Vector3.zero, knockbackDrag * dt);

        blocked = false;
        // Phanh gấp: bước tiếp theo rơi vào vùng nguy hiểm thì dừng lại
        if (avoidTraps && grounded && state != State.Sleep && externalVelocity.sqrMagnitude < 1f && launchLock <= 0f)
        {
            Vector3 hv = new Vector3(moveVelocity.x, 0f, moveVelocity.z);
            if (hv.sqrMagnitude > 0.01f)
            {
                Vector3 c = transform.TransformPoint(cc.center);
                Vector3 ahead = c + hv.normalized * (BodyRadius() * 0.5f + hv.magnitude * dt + 0.2f);
                if (!Unsafe(c) && Unsafe(ahead))
                {
                    moveVelocity.x = 0f;
                    moveVelocity.z = 0f;
                    blocked = true;
                }
            }
        }

        Vector3 move = moveVelocity + externalVelocity + WindVelocity + Vector3.up * velocity.y;
        // Di chuyển quái
        cc.Move(move * dt);

        SurfaceTraction = 1f;
        SurfaceSpeedMultiplier = 1f;
        SurfaceJumpMultiplier = 1f;
        WindVelocity = Vector3.zero;

        // Rơi quá sâu thì tự huỷ
        if (transform.position.y < startY - 80f) Die(false);

        Animate(dt, grounded);
    }

    float BodyRadius()
    {
        return cc.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
    }

    // Một điểm không an toàn nếu nằm trong vùng bẫy đánh dấu (TrapDanger) hoặc bên dưới không có đất
    bool Unsafe(Vector3 center)
    {
        if (TrapDanger.At(center, BodyRadius() + dangerMargin)) return true;
        return GroundBad(center);
    }

    // Bắn tia xuống: không có đất trong maxDrop mét, hoặc dưới là dung nham, thì là vực
    bool GroundBad(Vector3 center)
    {
        float half = cc.height * Mathf.Abs(transform.lossyScale.y) * 0.5f;
        RaycastHit[] hits = Physics.RaycastAll(center, Vector3.down, half + maxDrop, ~0, QueryTriggerInteraction.Collide);
        float best = float.MaxValue;
        float lava = float.MaxValue;
        foreach (RaycastHit h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            if (h.collider.CompareTag("Lava")) { lava = Mathf.Min(lava, h.distance); continue; }
            if (h.collider.isTrigger || h.collider.GetComponentInParent<ITrapTarget>() != null) continue;
            best = Mathf.Min(best, h.distance);
        }
        return best == float.MaxValue || lava <= best + 0.05f;
    }

    // Kiểm tra 3 điểm phía trước theo một hướng xem có an toàn không
    bool PathSafe(Vector3 dir, bool escaping)
    {
        Vector3 c = transform.TransformPoint(cc.center);
        float look = Mathf.Max(1.2f, speed * 0.45f);
        float r = BodyRadius();
        for (int i = 1; i <= 3; i++)
        {
            float d = r * 0.5f + look * i / 3f;
            if (escaping && i < 3) continue;
            if (Unsafe(c + dir * d)) return false;
        }
        return true;
    }

    // Né nguy hiểm: hướng thẳng không an toàn thì thử lần lượt các góc lệch sang trái/phải
    Vector3 AvoidDanger(Vector3 want, float dt)
    {
        if (want.sqrMagnitude < 0.0001f) return want;
        avoidTimer -= dt;
        if (avoidTimer > 0f) return avoidDir * want.magnitude;
        // Chỉ tính lại 10 lần/giây cho nhẹ máy
        avoidTimer = 0.1f;

        Vector3 w = new Vector3(want.x, 0f, want.z).normalized;
        bool escaping = Unsafe(transform.TransformPoint(cc.center));
        if (PathSafe(w, escaping))
        {
            avoidDir = w;
            avoidSide = 0;
            return want;
        }

        int first = avoidSide != 0 ? avoidSide : (Random.value < 0.5f ? 1 : -1);
        foreach (int a in avoidAngles)
        {
            for (int k = 0; k < 2; k++)
            {
                int side = k == 0 ? first : -first;
                Vector3 d = Quaternion.Euler(0f, a * side, 0f) * w;
                if (PathSafe(d, escaping))
                {
                    avoidDir = d;
                    avoidSide = side;
                    return d * want.magnitude;
                }
            }
        }
        avoidDir = Vector3.zero;
        return Vector3.zero;
    }

    // Lực đẩy giữa các quái: càng gần càng đẩy mạnh
    Vector3 Separation()
    {
        Vector3 push = Vector3.zero;
        foreach (ChaserMonster m in pack)
        {
            if (m == this || m == null || m.state == State.Dead) continue;
            Vector3 d = transform.position - m.transform.position;
            d.y = 0f;
            float mag = d.magnitude;
            if (mag > 0.001f && mag < separation) push += d / mag * (1f - mag / separation);
        }
        return push * 0.8f;
    }

    // Tầm nhìn: bắn tia từ quái tới người chơi, vật đầu tiên trúng phải là người chơi (không bị tường che)
    bool HasSight()
    {
        Vector3 from = transform.TransformPoint(cc.center);
        Vector3 to = target.transform.TransformPoint(targetBody.center);
        Vector3 d = to - from;
        RaycastHit[] hits = Physics.RaycastAll(from, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool clear = true;
        foreach (RaycastHit h in hits)
        {
            if (h.collider == cc || h.collider.transform.IsChildOf(transform)) continue;
            if (h.distance < best)
            {
                best = h.distance;
                clear = h.collider.GetComponentInParent<PlayerController>() != null;
            }
        }
        return clear;
    }

    // Đủ gần để cắn: khoảng cách ngang nhỏ hơn tổng bán kính + tầm cắn, chênh độ cao nhỏ hơn chiều cao
    bool InReach(float extra)
    {
        if (targetBody == null) return false;
        Vector3 a = transform.TransformPoint(cc.center);
        Vector3 bpos = target.transform.TransformPoint(targetBody.center);
        Vector3 flat = bpos - a;
        float vertical = Mathf.Abs(flat.y);
        flat.y = 0f;

        float myR = cc.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
        float theirR = targetBody.radius * Mathf.Max(Mathf.Abs(target.transform.lossyScale.x), Mathf.Abs(target.transform.lossyScale.z));
        float myH = cc.height * Mathf.Abs(transform.lossyScale.y) * 0.5f;
        float theirH = targetBody.height * Mathf.Abs(target.transform.lossyScale.y) * 0.5f;

        if (flat.magnitude > myR + theirR + biteReach + extra) return false;
        return vertical <= myH + theirH;
    }

    // Cắn: phát tiếng, gọi target.Bite() (người chơi đủ 3 vết là chết), rồi quái biến mất
    void DoBite()
    {
        Vector3 bpos = target.transform.TransformPoint(targetBody.center);
        if (biteClip != null || chomp != null)
            AudioSource.PlayClipAtPoint(biteClip != null ? biteClip : chomp, bpos, volume);
        target.Bite(transform.position);
        Die(true);
    }

    // Chuyển trạng thái: reset thời gian, phát âm thanh, nhảy giật mình khi thức dậy
    void Enter(State s)
    {
        state = s;
        stateTime = 0f;

        if (s == State.Waking)
        {
            Play(wakeClip != null ? wakeClip : huh, 1f);
            velocity.y = Mathf.Sqrt(0.6f * -2f * gravity);
            launchLock = 0.15f;
        }
        if (s == State.Sleep) lostTimer = 0f;
        if (s == State.Attack)
        {
            bitten = false;
            moveVelocity *= 0.3f;
        }

        if (alert != null) alert.gameObject.SetActive(s == State.Waking);
    }

    // Chọn animation theo trạng thái (ngủ, chạy, cắn) và tốc độ
    void Animate(float dt, bool grounded)
    {
        float t = Time.time;
        Vector3 pos = visualRestPos;
        Vector3 scale = visualRestScale;
        Quaternion rot = Quaternion.identity;
        bool clips = idleClip != null && walkClip != null;

        if (clips)
        {
            PoseClips(dt);
            if (state == State.Sleep)
            {
                float breathe = Mathf.Sin(t * 1.8f) * 0.02f;
                scale = new Vector3(visualRestScale.x * (1f + breathe * 0.5f), visualRestScale.y * (1f + breathe), visualRestScale.z * (1f + breathe * 0.5f));
                if (sleepClip == null) rot = Quaternion.Euler(12f, 0f, 6f);
            }
            else if (stunTimer > 0f)
            {
                rot = Quaternion.Euler(Mathf.Sin(t * 7f) * 6f, 0f, Mathf.Cos(t * 7f) * 6f);
            }
        }
        else if (state == State.Sleep)
        {
            float breathe = Mathf.Sin(t * 2.2f) * 0.04f;
            scale = new Vector3(visualRestScale.x * (1f + breathe * 0.5f), visualRestScale.y * (0.92f + breathe), visualRestScale.z * (1f + breathe * 0.5f));
            rot = Quaternion.Euler(14f, 0f, 10f);
        }
        else if (state == State.Waking)
        {
            float k = Mathf.Clamp01(stateTime / 0.7f);
            float s = 1f + Mathf.Sin(k * Mathf.PI) * 0.18f;
            scale = new Vector3(visualRestScale.x / Mathf.Sqrt(s), visualRestScale.y * s, visualRestScale.z / Mathf.Sqrt(s));
            rot = Quaternion.Euler(0f, Mathf.Sin(t * 40f) * 8f * (1f - k), 0f);
        }
        else if (stunTimer > 0f)
        {
            rot = Quaternion.Euler(Mathf.Sin(t * 9f) * 12f, 0f, Mathf.Cos(t * 9f) * 12f);
        }
        else
        {
            float speedK = Mathf.Clamp01(new Vector3(moveVelocity.x, 0f, moveVelocity.z).magnitude / Mathf.Max(0.1f, speed));
            float hop = Mathf.Abs(Mathf.Sin(t * hopRate)) * hopHeight * speedK * (grounded ? 1f : 0f);
            float squash = 1f - (1f - Mathf.Abs(Mathf.Sin(t * hopRate))) * 0.1f * speedK;
            pos += Vector3.up * hop / Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
            scale = new Vector3(visualRestScale.x / Mathf.Sqrt(squash), visualRestScale.y * squash, visualRestScale.z / Mathf.Sqrt(squash));
            rot = Quaternion.Euler(10f * speedK, 0f, 0f);
        }

        vPos = Vector3.Lerp(vPos, pos, 1f - Mathf.Exp(-dt * 20f));
        vScale = Vector3.Lerp(vScale, scale, 1f - Mathf.Exp(-dt * 15f));
        vRot = Quaternion.Slerp(vRot, rot, 1f - Mathf.Exp(-dt * 10f));
        visual.localPosition = vPos;
        visual.localScale = vScale;
        visual.localRotation = vRot;

        Camera cam = Camera.main;
        if (zzz != null)
        {
            bool sleeping = state == State.Sleep;
            for (int i = 0; i < zzz.Length; i++)
            {
                TextMesh z = zzz[i];
                z.gameObject.SetActive(sleeping);
                if (!sleeping) continue;
                float ph = Mathf.Repeat(t * 0.45f + i / (float)zzz.Length, 1f);
                z.transform.position = TopPoint() + new Vector3(Mathf.Sin(ph * 6f + i) * 0.25f, ph * 1.1f, 0f);
                z.characterSize = 0.05f + ph * 0.05f;
                Color c = zzzColor;
                c.a = Mathf.Sin(ph * Mathf.PI);
                z.color = c;
                if (cam != null) z.transform.rotation = Quaternion.LookRotation(z.transform.position - cam.transform.position);
            }
        }
        if (alert != null && alert.gameObject.activeSelf)
        {
            float k = Mathf.Clamp01(stateTime / 0.15f);
            alert.transform.position = TopPoint() + Vector3.up * 0.35f;
            alert.characterSize = 0.12f * (0.5f + 0.5f * k) + Mathf.Sin(t * 30f) * 0.008f;
            if (cam != null) alert.transform.rotation = Quaternion.LookRotation(alert.transform.position - cam.transform.position);
        }
    }

    void PoseClips(float dt)
    {
        float hv = new Vector3(moveVelocity.x + externalVelocity.x, 0f, moveVelocity.z + externalVelocity.z).magnitude;
        AnimationClip want = idleClip;
        float rate = 1f;
        bool loop = true;

        if (state == State.Sleep)
        {
            want = sleepClip != null ? sleepClip : idleClip;
            rate = sleepClip != null ? 1f : 0.35f;
        }
        else if (state == State.Waking)
        {
            want = jumpClip != null ? jumpClip : idleClip;
            loop = jumpClip == null;
            rate = jumpClip != null ? Mathf.Max(1f, jumpClip.length / 0.7f) : 1.5f;
        }
        else if (state == State.Attack)
        {
            want = attackClip != null ? attackClip : idleClip;
            loop = attackClip == null;
            rate = 1.2f;
        }
        else if (airTime > 0.15f && (jumpClip != null || fallClip != null))
        {
            bool up = velocity.y > 0.5f && jumpClip != null;
            want = up || fallClip == null ? jumpClip : fallClip;
            loop = want == fallClip;
        }
        else if (stunTimer > 0f)
        {
            want = idleClip;
            rate = 0.5f;
        }
        else if (hv > 0.25f)
        {
            bool run = runClip != null && hv > (animWalkSpeed + animRunSpeed) * 0.5f;
            want = run ? runClip : walkClip;
            rate = Mathf.Clamp(hv / (run ? animRunSpeed : animWalkSpeed), 0.6f, 1.8f);
        }

        if (want != curClip)
        {
            prevClip = curClip;
            prevTime = curTime;
            prevRate = curRate;
            prevLoop = curLoop;
            curClip = want;
            curTime = 0f;
            fade = prevClip != null ? 0f : 1f;
        }
        curRate = rate;
        curLoop = loop;

        curTime += dt * curRate;
        if (prevClip != null && fade < 1f) prevTime += dt * prevRate;
        fade = Mathf.MoveTowards(fade, 1f, dt / Mathf.Max(0.01f, crossFade));

        if (sampler == null) sampler = ClipSampler.For(animRoot);
        if (prevClip != null && fade < 1f)
            // Trộn mượt 2 clip khi đổi animation
            sampler.Blend(prevClip, ClipTime(prevClip, prevTime, prevLoop), curClip, ClipTime(curClip, curTime, curLoop), fade);
        else
            sampler.Sample(curClip, ClipTime(curClip, curTime, curLoop));
    }

    static float ClipTime(AnimationClip c, float t, bool loop)
    {
        float len = Mathf.Max(0.01f, c.length);
        return loop ? Mathf.Repeat(t, len) : Mathf.Min(t, len);
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (!Application.isPlaying && FindClips()) UnityEditor.EditorUtility.SetDirty(this);
    }

    bool FindClips()
    {
        if (idleClip != null && walkClip != null && runClip != null) return false;
        Object src = UnityEditor.PrefabUtility.GetCorrespondingObjectFromOriginalSource(gameObject);
        if (src == null) return false;
        string path = UnityEditor.AssetDatabase.GetAssetPath(src);
        if (string.IsNullOrEmpty(path)) return false;
        bool found = false;
        if (!path.ToLower().EndsWith(".fbx"))
        {
            string file = System.IO.Path.GetFileNameWithoutExtension(path) + ".fbx";
            string fbx = null;
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets(System.IO.Path.GetFileNameWithoutExtension(path)))
            {
                string pth = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileName(pth).ToLower() == file.ToLower()) { fbx = pth; break; }
            }
            if (fbx == null) return false;
            path = fbx;
            if (rigModel == null)
            {
                rigModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                found = rigModel != null;
            }
        }
        foreach (Object o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
        {
            AnimationClip c = o as AnimationClip;
            if (c == null || c.name.StartsWith("__preview__")) continue;
            switch (c.name)
            {
                case "idle": if (idleClip == null) { idleClip = c; found = true; } break;
                case "walk": if (walkClip == null) { walkClip = c; found = true; } break;
                case "sprint": if (runClip == null) { runClip = c; found = true; } break;
                case "sit": if (sleepClip == null) { sleepClip = c; found = true; } break;
                case "jump": if (jumpClip == null) { jumpClip = c; found = true; } break;
                case "fall": if (fallClip == null) { fallClip = c; found = true; } break;
                case "attack-melee-right": if (attackClip == null) { attackClip = c; found = true; } break;
            }
        }
        return found;
    }
#endif

    Vector3 TopPoint()
    {
        float h = cc.height * Mathf.Abs(transform.lossyScale.y);
        return transform.TransformPoint(cc.center) + Vector3.up * (h * 0.5f + 0.1f);
    }

    // Các hàm của interface ITrapTarget: bẫy gọi những hàm này lên quái
    public void Launch(float height)
    {
        velocity.y = Mathf.Sqrt(height * -2f * gravity);
        launchLock = 0.25f;
    }

    public void Knockback(Vector3 push, float upHeight)
    {
        externalVelocity = new Vector3(push.x, 0f, push.z);
        moveVelocity = Vector3.zero;
        if (upHeight > 0f) Launch(upHeight);
        if (state == State.Sleep && target != null && Vector3.Distance(transform.position, target.transform.position) <= wakeRange * 1.5f) Enter(State.Waking);
    }

    public void Stun(float seconds)
    {
        stunTimer = Mathf.Max(stunTimer, seconds);
        externalVelocity = Vector3.zero;
        moveVelocity = Vector3.zero;
    }

    // Bị bẫy giết
    public void Kill()
    {
        Die(true);
    }

    // Chết: nổ khói, huỷ đăng ký khỏi TrapTargets và đàn, xoá object
    void Die(bool effect)
    {
        if (state == State.Dead) return;
        state = State.Dead;
        status = "Da bien mat";

        if (effect)
        {
            Vector3 p = transform.TransformPoint(cc.center);
            if (poofClip != null || poof != null)
                AudioSource.PlayClipAtPoint(poofClip != null ? poofClip : poof, p, volume);
            SpawnPoof(p);
        }

        TrapTargets.Unregister(this);
        pack.Remove(this);
        cc.enabled = false;
        Destroy(gameObject);
    }

    // Chạm dung nham thì chết
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.gameObject.CompareTag("Lava")) Die(true);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Lava")) Die(true);
    }

    void SpawnPoof(Vector3 p)
    {
        GameObject g = new GameObject("MonsterPoof");
        g.transform.position = p;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule m = ps.main;
        m.playOnAwake = false;
        m.loop = false;
        m.duration = 1f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        m.startColor = new Color(0.85f, 0.8f, 0.95f, 0.9f);
        m.gravityModifier = -0.15f;
        m.simulationSpace = ParticleSystemSimulationSpace.World;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;

        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = 0.3f;

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;

        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetDotMaterial();
        ps.Emit(30);
        Destroy(g, 1.5f);
    }

    static Material GetDotMaterial()
    {
        if (dotMat != null) return dotMat;
        int n = 32;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float v = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(v * v * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();

        Shader sh = Resources.Load<Shader>("FireworkParticle");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        dotMat = new Material(sh);
        dotMat.mainTexture = tex;
        if (dotMat.HasProperty("_SrcBlend")) dotMat.SetFloat("_SrcBlend", 5f);
        if (dotMat.HasProperty("_DstBlend")) dotMat.SetFloat("_DstBlend", 10f);
        if (dotMat.HasProperty("_Intensity")) dotMat.SetFloat("_Intensity", 1f);
        return dotMat;
    }

    void BuildText()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) return;

        zzz = new TextMesh[3];
        for (int i = 0; i < zzz.Length; i++)
        {
            zzz[i] = MakeText("Z", font, zzzColor, 0.07f);
        }
        alert = MakeText("!", font, new Color(1f, 0.25f, 0.2f), 0.12f);
        alert.gameObject.SetActive(false);
    }

    TextMesh MakeText(string text, Font font, Color color, float size)
    {
        GameObject g = new GameObject("Txt_" + text);
        g.transform.SetParent(transform, false);
        TextMesh tm = g.AddComponent<TextMesh>();
        tm.text = text;
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = size;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = color;
        MeshRenderer r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = font.material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return tm;
    }

    void BuildAudio()
    {
        if (huh == null) huh = MakeHuh();
        if (chomp == null) chomp = MakeChomp();
        if (poof == null) poof = MakePoof();

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 1f;
        audioSrc.rolloffMode = AudioRolloffMode.Linear;
        audioSrc.minDistance = 3f;
        audioSrc.maxDistance = 35f;
    }

    void Play(AudioClip clip, float vol)
    {
        if (audioSrc == null || clip == null) return;
        audioSrc.pitch = Random.Range(0.9f, 1.15f);
        audioSrc.PlayOneShot(clip, vol * volume);
    }

    static AudioClip MakeHuh()
    {
        AudioClip clip = SoundBank.Load("monster_huh");
        return clip != null ? clip : MonsterSounds.MonsterHuh();
    }

    static AudioClip MakeChomp()
    {
        AudioClip clip = SoundBank.Load("monster_chomp");
        return clip != null ? clip : MonsterSounds.MonsterChomp();
    }

    static AudioClip MakePoof()
    {
        AudioClip clip = SoundBank.Load("monster_poof");
        return clip != null ? clip : MonsterSounds.MonsterPoof();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, wakeRange);
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, loseRange);
    }
}
