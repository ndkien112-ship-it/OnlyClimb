using UnityEngine;

// BỆ BẬT: đặt chân lên là bị bắn lên cao. Bấm Space đúng lúc chạm bệ ("perfect") thì bay cao hơn 25%.
// Bệ co giãn như lò xo nhờ mô phỏng vật lý lò xo (stiffness, damping).
public class JumpPad : MonoBehaviour
{
    [Header("Bounce")]
    // Độ cao bắn lên (mét) và cửa sổ thời gian bấm perfect: trước 0.2 giây hoặc sau 0.12 giây
    public float launchHeight = 12f;
    public float perfectMultiplier = 1.25f;
    public float perfectWindowBefore = 0.2f;
    public float perfectWindowAfter = 0.12f;
    public float cooldown = 0.35f;

    [Header("Squash")]
    // Thông số lò xo: độ cứng, độ giảm chấn, mức co ngang
    public float squashImpulse = 11f;
    public float stiffness = 320f;
    public float damping = 11f;
    public float widthFactor = 0.45f;

    [Header("FX")]
    public Color glowColor = new Color(0.3f, 0.9f, 1f);
    public Color perfectColor = new Color(1f, 0.8f, 0.2f);
    public float idleGlow = 0.8f;
    public float flashGlow = 6f;
    public AudioClip bounceClip;
    public AudioClip perfectClip;
    [Range(0f, 1f)] public float volume = 0.9f;

    [Header("Gizmo")]
    public float playerSpeed = 5f;
    public float playerGravity = 20f;

    static float lastJumpPress = -10f;
    static int lastPressFrame = -1;
    static AudioClip boing, chime;
    static Material dotMat;

    Vector3 restScale;
    Bounds localBounds;
    float restTopY;
    float squash, squashVel;
    float readyTime;
    float bounceTime;
    ITrapTarget pending;
    float pendingUntil;
    AudioSource audioSrc;
    ParticleSystem burst;
    Light glow;
    float flash;
    Color flashColor;
    float phase;

    void Awake()
    {
        restScale = transform.localScale;
        phase = Random.value * 6.28f;

        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;

        localBounds = CalcLocalBounds();
        Vector3 top = new Vector3(localBounds.center.x, localBounds.max.y, localBounds.center.z);
        restTopY = transform.TransformPoint(top).y;

        EnsureColliders();
        BuildFx(top);
    }

    Bounds CalcLocalBounds()
    {
        Renderer[] rs = GetComponentsInChildren<Renderer>();
        bool any = false;
        Bounds b = new Bounds();

        foreach (Renderer r in rs)
        {
            if (r is ParticleSystemRenderer) continue;
            Bounds wb = r.bounds;
            Vector3 mn = wb.min, mx = wb.max;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = new Vector3((i & 1) == 0 ? mn.x : mx.x, (i & 2) == 0 ? mn.y : mx.y, (i & 4) == 0 ? mn.z : mx.z);
                Vector3 l = transform.InverseTransformPoint(c);
                if (!any) { b = new Bounds(l, Vector3.zero); any = true; }
                else b.Encapsulate(l);
            }
        }

        if (!any) b = new Bounds(Vector3.up * 0.5f, Vector3.one);
        return b;
    }

    void EnsureColliders()
    {
        bool solid = false;
        foreach (Collider c in GetComponentsInChildren<Collider>())
        {
            if (!c.isTrigger) { solid = true; break; }
        }

        if (!solid)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.center = localBounds.center;
            box.size = localBounds.size;
        }

        float sy = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.y));
        float h = 0.7f / sy;
        BoxCollider sensor = gameObject.AddComponent<BoxCollider>();
        sensor.isTrigger = true;
        sensor.center = new Vector3(localBounds.center.x, localBounds.max.y + h * 0.5f - 0.15f / sy, localBounds.center.z);
        sensor.size = new Vector3(localBounds.size.x * 0.92f, h, localBounds.size.z * 0.92f);
    }

    // Có vật đi vào hoặc đang đứng trong vùng trigger trên mặt bệ
    void OnTriggerEnter(Collider other)
    {
        TryBounce(other);
    }

    void OnTriggerStay(Collider other)
    {
        TryBounce(other);
    }

    void TryBounce(Collider other)
    {
        if (Time.time < readyTime) return;

        // Lấy mục tiêu qua interface: người chơi hoặc quái đều bật được
        ITrapTarget pc = other.GetComponentInParent<ITrapTarget>();
        if (pc == null || !pc.Active) return;
        // Đang bay lên thì không bật (tránh bật 2 lần)
        if (pc.VerticalVelocity > 0.5f) return;
        if (other.bounds.min.y < restTopY - 0.4f) return;

        // Bấm Space ngay trước khi chạm bệ = perfect
        bool perfect = pc.IsPlayer && Time.time - lastJumpPress <= perfectWindowBefore;
        Bounce(pc, perfect);

        if (!perfect && pc.IsPlayer)
        {
            // Chưa perfect: chờ thêm 0.12 giây, nếu người chơi bấm kịp thì vẫn tính perfect
            pending = pc;
            pendingUntil = Time.time + perfectWindowAfter;
        }
    }

    void Bounce(ITrapTarget pc, bool perfect)
    {
        readyTime = Time.time + cooldown;
        bounceTime = Time.time;
        // Bắn lên qua interface: dùng công thức v = căn(2gh) trong PlayerController.Launch
        pc.Launch(launchHeight * (perfect ? perfectMultiplier : 1f));
        if (pc is PlayerController) RewardBook.Report("jumppad");
        // Đạp bệ lún xuống, lò xo sẽ tự bật lại
        squashVel = -squashImpulse * (perfect ? 1.25f : 1f);
        PlayFx(perfect);
    }

    // Ghi lại thời điểm bấm Space để xét perfect
    void Update()
    {
        if (Input.GetButtonDown("Jump") && lastPressFrame != Time.frameCount)
        {
            lastPressFrame = Time.frameCount;
            lastJumpPress = Time.time;
        }

        if (pending != null)
        {
            if (Time.time > pendingUntil)
            {
                pending = null;
            }
            else if (lastJumpPress >= bounceTime)
            {
                pending.Launch(launchHeight * perfectMultiplier);
                squashVel -= squashImpulse * 0.4f;
                PlayFx(true);
                pending = null;
            }
        }
    }

    // Mô phỏng lò xo: lực = -độ cứng x độ lún - giảm chấn x vận tốc (định luật Hooke)
    void LateUpdate()
    {
        float dt = Time.deltaTime;
        // Chia nhỏ bước tính (mỗi bước 0.01 giây) để lò xo ổn định ở mọi FPS
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.01f));
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            squashVel += (-stiffness * squash - damping * squashVel) * h;
            squash += squashVel * h;
        }
        squash = Mathf.Clamp(squash, -0.6f, 0.5f);

        float sxz = 1f - squash * widthFactor;
        // Lún xuống thì bệ thấp lại và phình ngang (hiệu ứng squash & stretch)
        transform.localScale = new Vector3(restScale.x * sxz, restScale.y * (1f + squash), restScale.z * sxz);

        if (glow != null)
        {
            flash = Mathf.MoveTowards(flash, 0f, dt * 2.5f);
            float idle = idleGlow * (0.7f + 0.3f * Mathf.Sin(Time.time * 3f + phase));
            // Đèn phát sáng nhấp nháy nhẹ, loé mạnh khi bật
            glow.intensity = idle + flash * flash * flashGlow;
            glow.color = Color.Lerp(glowColor, flashColor, flash);
        }
    }

    void PlayFx(bool perfect)
    {
        flash = 1f;
        flashColor = perfect ? perfectColor : glowColor;

        if (burst != null)
        {
            ParticleSystem.MainModule m = burst.main;
            m.startColor = new ParticleSystem.MinMaxGradient(perfect ? perfectColor : glowColor, Color.white);
            burst.Emit(perfect ? 45 : 26);
        }

        if (audioSrc != null)
        {
            AudioClip b = bounceClip != null ? bounceClip : boing;
            audioSrc.pitch = perfect ? 1.18f : Random.Range(0.94f, 1.06f);
            TrapAudio.OneShot(audioSrc, b, volume);

            if (perfect)
            {
                AudioClip c = perfectClip != null ? perfectClip : chime;
                TrapAudio.OneShot(audioSrc, c, volume * 0.7f);
            }
        }
    }

    void BuildFx(Vector3 top)
    {
        if (boing == null) boing = MakeBoing();
        if (chime == null) chime = MakeChime();

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0.6f;
        audioSrc.minDistance = 6f;
        audioSrc.maxDistance = 60f;
        TrapAudio.Setup(audioSrc);

        Vector3 s = transform.lossyScale;
        float sy = Mathf.Max(0.01f, Mathf.Abs(s.y));
        float sx = Mathf.Max(0.01f, Mathf.Abs(s.x));
        float radiusWorld = Mathf.Max(localBounds.extents.x * Mathf.Abs(s.x), localBounds.extents.z * Mathf.Abs(s.z));

        GameObject lg = new GameObject("PadGlow");
        lg.transform.SetParent(transform, false);
        lg.transform.localPosition = top + Vector3.up * (0.6f / sy);
        glow = lg.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = Mathf.Max(4f, radiusWorld * 3f);
        glow.shadows = LightShadows.None;
        glow.color = glowColor;
        glow.intensity = idleGlow;

        GameObject pg = new GameObject("PadBurst");
        pg.transform.SetParent(transform, false);
        pg.transform.localPosition = top;
        burst = pg.AddComponent<ParticleSystem>();
        burst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = burst.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.32f);
        main.gravityModifier = 1.2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = 200;

        ParticleSystem.EmissionModule em = burst.emission;
        em.rateOverTime = 0f;

        ParticleSystem.ShapeModule sh = burst.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 70f;
        sh.radius = radiusWorld / sx;
        sh.radiusThickness = 0.2f;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.SizeOverLifetimeModule sol = burst.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        ParticleSystem.ColorOverLifetimeModule col = burst.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        ParticleSystemRenderer pr = pg.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = GetDotMaterial();
    }

    static Material GetDotMaterial()
    {
        if (dotMat != null) return dotMat;

        int n = 32;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float v = Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f) + Mathf.Pow(Mathf.Clamp01(1f - d * 3f), 2f));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(v * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();

        Shader sh = Resources.Load<Shader>("FireworkParticle");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");

        dotMat = new Material(sh);
        dotMat.mainTexture = tex;
        if (dotMat.HasProperty("_SrcBlend")) dotMat.SetFloat("_SrcBlend", 5f);
        if (dotMat.HasProperty("_DstBlend")) dotMat.SetFloat("_DstBlend", 1f);
        if (dotMat.HasProperty("_Intensity")) dotMat.SetFloat("_Intensity", 1.6f);
        return dotMat;
    }

    static AudioClip MakeBoing()
    {
        AudioClip clip = SoundBank.Load("pad_boing");
        return clip != null ? clip : TrapSounds.PadBoing();
    }

    static AudioClip MakeChime()
    {
        AudioClip clip = SoundBank.Load("pad_chime");
        return clip != null ? clip : TrapSounds.PadChime();
    }

    void OnDrawGizmosSelected()
    {
        Bounds b = Application.isPlaying ? localBounds : CalcLocalBounds();
        Vector3 top = transform.TransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));
        float g = Mathf.Max(0.1f, playerGravity);

        DrawReach(top, launchHeight, 0f, g, new Color(0.3f, 0.9f, 1f));
        DrawReach(top, launchHeight, 3f, g, new Color(0.3f, 0.9f, 1f, 0.5f));
        DrawReach(top, launchHeight * perfectMultiplier, 3f, g, new Color(1f, 0.8f, 0.2f, 0.6f));

        Gizmos.color = new Color(1f, 1f, 1f, 0.4f);
        Gizmos.DrawLine(top, top + Vector3.up * launchHeight);
    }

    void DrawReach(Vector3 top, float height, float rise, float g, Color c)
    {
        if (rise >= height) return;
        float v = Mathf.Sqrt(2f * g * height);
        float time = v / g + Mathf.Sqrt(2f * (height - rise) / g);
        float r = playerSpeed * time;
        Vector3 center = top + Vector3.up * rise;

        Gizmos.color = c;
        Vector3 prev = center + new Vector3(r, 0f, 0f);
        for (int i = 1; i <= 48; i++)
        {
            float a = i / 48f * Mathf.PI * 2f;
            Vector3 p = center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            Gizmos.DrawLine(prev, p);
            prev = p;
        }
    }
}
