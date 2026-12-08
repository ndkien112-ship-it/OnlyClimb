using System.Collections;
using UnityEngine;

/// <summary>
/// Vòi phun lửa NẰM NGANG. Đặt cạnh đường ray (đứng yên), xe chạy ngang qua.
/// Chu kỳ: nghỉ -> báo trước (tia lửa nhỏ + đèn đỏ) -> phun -> nghỉ...
/// Lửa chỉ cao một đoạn sát sàn: nhân vật đứng/chạy bị cháy, nhảy lên cao hơn thì né được.
/// Hình lửa tự dựng bằng code (hạt), không cần asset. Gắn vào một object rỗng, mũi tên xanh (trục Z) là hướng phun.
/// </summary>
public class FlameJet : MonoBehaviour
{
    [Header("Hình dạng lửa")]
    [Tooltip("Độ dài tia lửa (mét), phun theo trục Z (mũi tên xanh) của object")]
    public float length = 6f;
    [Tooltip("Bề rộng tia lửa (mét)")]
    public float width = 1.6f;
    [Tooltip("Lửa cao bao nhiêu tính từ vị trí object. Nhân vật phải nhảy cao hơn mức này để né. Thử 0.9")]
    public float height = 0.9f;

    [Header("Dùng lửa của asset khác (tùy chọn)")]
    [Tooltip("Tick = FlameJet tự dựng lửa bằng code. Bỏ tick nếu bạn dùng hạt lửa có sẵn trong mô hình (đầu rồng...)")]
    public bool buildOwnFlame = true;
    [Tooltip("Kéo các Particle System lửa của mô hình vào đây. FlameJet sẽ bật khi phun và tắt khi nghỉ")]
    public ParticleSystem[] externalFlames;
    [Tooltip("Hạt báo trước (tùy chọn): chỉ bật trong lúc báo trước")]
    public ParticleSystem[] externalWarning;

    [Header("Nhịp phun")]
    public float restSeconds = 2.2f;
    [Tooltip("Thời gian báo trước (tia lửa nhỏ + ánh đỏ) để người chơi kịp canh")]
    public float warnSeconds = 0.9f;
    public float fireSeconds = 1.4f;
    [Tooltip("Lệch pha để nhiều vòi không phun cùng lúc")]
    public float startOffset = 0f;

    [Header("Âm thanh")]
    [Range(0f, 1f)] public float volume = 0.5f;

    private enum State { Rest, Warn, Fire }
    private State state = State.Rest;
    private float timer;

    private ParticleSystem flame, pilot;
    private Light glow;
    private AudioSource audioSrc;
    private PlayerController player;
    private CharacterController cc;
    private bool killed;

    private static Material flameMat;
    private static AudioClip whooshClip;

    void Start()
    {
        BuildVisual();
        timer = -startOffset; // âm = chờ thêm lúc đầu
        SetState(State.Rest);
    }

    void Update()
    {
        timer += Time.deltaTime;

        switch (state)
        {
            case State.Rest: if (timer >= restSeconds) SetState(State.Warn); break;
            case State.Warn: if (timer >= warnSeconds) SetState(State.Fire); break;
            case State.Fire: if (timer >= fireSeconds) SetState(State.Rest); break;
        }

        // Ánh đèn nhấp nháy
        if (glow != null)
        {
            float target = state == State.Fire ? 2.5f + Random.value * 1.2f : (state == State.Warn ? 0.6f + 0.4f * Mathf.Sin(Time.time * 25f) : 0f);
            glow.intensity = Mathf.MoveTowards(glow.intensity, target, Time.deltaTime * 14f);
        }

        if (state == State.Fire && !killed) CheckPlayer();
    }

    private void SetState(State s)
    {
        state = s;
        timer = 0f;

        if (flame != null)
        {
            if (s == State.Fire) { flame.Play(); PlayWhoosh(); }
            else flame.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        else if (s == State.Fire) PlayWhoosh();

        if (pilot != null)
        {
            if (s == State.Warn) pilot.Play();
            else pilot.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        SetExternal(externalFlames, s == State.Fire);
        SetExternal(externalWarning, s == State.Warn);
    }

    private static void SetExternal(ParticleSystem[] list, bool on)
    {
        if (list == null) return;
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] == null) continue;
            if (on) { if (!list[i].isPlaying) list[i].Play(true); }
            else list[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    // ------------------------------------------------------------------
    //  Va chạm: kiểm tra vài điểm ở chân và gối nhân vật có nằm trong hộp lửa không
    // ------------------------------------------------------------------

    private void CheckPlayer()
    {
        if (player == null)
        {
            player = FindObjectOfType<PlayerController>();
            if (player != null) cc = player.GetComponent<CharacterController>();
            if (player == null || cc == null) return;
        }
        if (!cc.enabled) return;

        Bounds b = cc.bounds;
        float footY = b.min.y;
        Vector3[] pts =
        {
            new Vector3(b.center.x, footY + 0.05f, b.center.z),
            new Vector3(b.center.x, footY + 0.45f, b.center.z),
        };

        for (int i = 0; i < pts.Length; i++)
        {
            Vector3 l = transform.InverseTransformPoint(pts[i]);
            if (Mathf.Abs(l.x) <= width * 0.5f && l.z >= 0f && l.z <= length && l.y >= -0.2f && l.y <= height)
            {
                Kill();
                return;
            }
        }
    }

    private void Kill()
    {
        killed = true;
        PlayerAudioController pac = player.GetComponent<PlayerAudioController>();
        if (pac != null) pac.StartCoroutine("HandleLavaDeath"); // cùng hiệu ứng chết như dung nham
        StartCoroutine(KillFallback());
    }

    private IEnumerator KillFallback()
    {
        yield return new WaitForSeconds(0.8f);
        if (cc != null && cc.enabled)
        {
            GameObject k = new GameObject("Flame_Kill");
            k.tag = "Lava";
            k.transform.position = player.transform.position + Vector3.up;
            BoxCollider bc = k.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = Vector3.one * 3f;
            Destroy(k, 2f);
        }
    }

    // ------------------------------------------------------------------
    //  Dựng hình
    // ------------------------------------------------------------------

    private void BuildVisual()
    {
        if (buildOwnFlame)
        {
            Material mat = GetFlameMaterial();

            // Lửa chính
            GameObject fgo = new GameObject("Flame");
            fgo.transform.SetParent(transform, false);
            flame = fgo.AddComponent<ParticleSystem>();
            ConfigureFlame(flame, mat, false);

            // Tia báo trước (nhỏ, tối hơn)
            GameObject pgo = new GameObject("Pilot");
            pgo.transform.SetParent(transform, false);
            pilot = pgo.AddComponent<ParticleSystem>();
            ConfigureFlame(pilot, mat, true);
        }

        // Tắt lửa có sẵn của asset ngay từ đầu (FlameJet sẽ bật đúng nhịp)
        PrepareExternal(externalFlames);
        PrepareExternal(externalWarning);

        // Ánh sáng
        GameObject lgo = new GameObject("Glow");
        lgo.transform.SetParent(transform, false);
        lgo.transform.localPosition = new Vector3(0f, height * 0.5f, Mathf.Min(length * 0.35f, 2.5f));
        glow = lgo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.5f, 0.15f);
        glow.range = 7f;
        glow.intensity = 0f;
        glow.shadows = LightShadows.None;

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.spatialBlend = 1f;
        audioSrc.minDistance = 3f;
        audioSrc.maxDistance = 30f;
        TrapAudio.Setup(audioSrc);
        audioSrc.playOnAwake = false;
        audioSrc.volume = volume;
    }

    private static void PrepareExternal(ParticleSystem[] list)
    {
        if (list == null) return;
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] == null) continue;
            list[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void ConfigureFlame(ParticleSystem ps, Material mat, bool warn)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        float life = warn ? 0.35f : 0.55f;
        float reach = warn ? length * 0.25f : length;

        var main = ps.main;
        main.duration = 1f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life * 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(reach / life * 0.9f, reach / life * 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(height * (warn ? 0.35f : 0.8f), height * (warn ? 0.55f : 1.2f));
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 600;
        main.gravityModifier = -0.05f;

        var em = ps.emission;
        em.rateOverTime = warn ? 18f : 160f;

        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(width * 0.25f, height * 0.4f, 0.1f);
        sh.position = new Vector3(0f, height * 0.4f, 0f);
        sh.rotation = Vector3.zero; // hạt bay theo +Z cục bộ

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] {
                new GradientColorKey(new Color(1f, 0.95f, 0.65f), 0f),
                new GradientColorKey(new Color(1f, 0.55f, 0.12f), 0.35f),
                new GradientColorKey(new Color(0.9f, 0.15f, 0.05f), 0.75f),
                new GradientColorKey(new Color(0.2f, 0.05f, 0.03f), 1f) },
            new[] {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(warn ? 0.6f : 1f, 0.12f),
                new GradientAlphaKey(0.6f, 0.7f),
                new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.55f), new Keyframe(0.5f, 1f), new Keyframe(1f, 1.5f)));

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = mat;
        r.sortingFudge = 0f;
    }

    private static Material GetFlameMaterial()
    {
        if (flameMat != null) return flameMat;

        Shader sh = Resources.Load<Shader>("FireworkParticle");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");

        flameMat = new Material(sh);
        flameMat.mainTexture = MakeSoftTexture();
        if (flameMat.HasProperty("_Intensity")) flameMat.SetFloat("_Intensity", 1.6f);
        if (flameMat.HasProperty("_SrcBlend")) flameMat.SetFloat("_SrcBlend", 5f); // SrcAlpha
        if (flameMat.HasProperty("_DstBlend")) flameMat.SetFloat("_DstBlend", 1f); // One (cộng sáng)
        return flameMat;
    }

    private static Texture2D MakeSoftTexture()
    {
        const int n = 64;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                float a = d * d * (3f - 2f * d);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return t;
    }

    // ------------------------------------------------------------------
    //  Âm thanh (tiếng gió phụt, tự tạo)
    // ------------------------------------------------------------------

    private void PlayWhoosh()
    {
        if (audioSrc == null) return;
        if (whooshClip == null) whooshClip = SoundBank.Load("FlameWhoosh");
        if (whooshClip == null) whooshClip = TrapSounds.FlameWhoosh();
        audioSrc.pitch = 0.9f + Random.value * 0.2f;
        TrapAudio.OneShot(audioSrc, whooshClip, volume);
    }

    // ------------------------------------------------------------------
    //  Gizmo để căn chỉnh trong Scene View
    // ------------------------------------------------------------------

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.9f);
        Gizmos.DrawWireCube(new Vector3(0f, height * 0.5f - 0.1f, length * 0.5f), new Vector3(width, height + 0.2f, length));
        Gizmos.color = new Color(1f, 0.9f, 0.2f, 1f);
        Gizmos.DrawLine(new Vector3(-width * 0.5f, height, 0f), new Vector3(-width * 0.5f, height, length));
        Gizmos.DrawLine(new Vector3(width * 0.5f, height, 0f), new Vector3(width * 0.5f, height, length));
    }
}