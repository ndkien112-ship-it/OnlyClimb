using System.Collections;
using UnityEngine;

/// <summary>
/// Màn pháo hoa ăn mừng khi cán đích, dựng hoàn toàn bằng code (không cần prefab, texture hay âm thanh có sẵn):
///  - Quả pháo bay vút lên có vệt đuôi và tia lửa, rồi nổ ở trên trời phía trước camera.
///  - 4 kiểu nổ: Peony (cầu), Ring (vòng tròn quay về phía camera), Willow (liễu rủ vàng có đuôi), Glitter (lấp lánh).
///  - Chớp sáng khi nổ, giấy kim tuyến đủ màu rơi xuống, tiếng vút / nổ / lách tách tự tổng hợp.
///  - Đợt bắn cuối (finale) 5 quả cùng lúc.
/// Dùng: FireworksShow.Launch(viTriBeDich);  (tổng thời lượng khoảng 9 giây)
/// Cần shader Resources/FireworkParticle (đã kèm theo). Không có thì quay về Sprites/Default.
/// </summary>
public class FireworksShow : MonoBehaviour
{
    private enum Kind { Peony, Ring, Willow, Glitter }

    // ---- Chỉnh nhanh ----
    private const int ShellCount = 14;      // số quả bắn trước đợt finale
    private const float SizeScale = 1f;     // phóng to / thu nhỏ cả màn pháo hoa (khi level của bạn rất to hoặc rất nhỏ)

    private static readonly Color[] Palette =
    {
        new Color(1.00f, 0.35f, 0.65f), // hồng
        new Color(1.00f, 0.80f, 0.30f), // vàng
        new Color(0.30f, 0.90f, 1.00f), // cyan
        new Color(0.45f, 1.00f, 0.55f), // xanh lá
        new Color(0.72f, 0.45f, 1.00f), // tím
        new Color(1.00f, 0.45f, 0.20f), // cam
        new Color(1.00f, 0.95f, 0.85f), // trắng ấm
    };

    // Tài nguyên dùng chung (tạo một lần)
    private static Texture2D dotTex, squareTex;
    private static Material additiveMat, alphaMat;
    private static AudioClip boomClip, whooshClip, crackleClip;

    private Vector3 origin, fwd, right;
    private AudioSource audioSource;

    // ------------------------------------------------------------------
    //  API
    // ------------------------------------------------------------------

    public static void Launch(Vector3 goalPosition)
    {
        GameObject go = new GameObject("GoalFireworksShow");
        FireworksShow show = go.AddComponent<FireworksShow>();
        show.Begin(goalPosition);
    }

    /// <summary>Phiên bản nhỏ cho checkpoint: vài quả pháo hoa và giấy kim tuyến (khoảng 4 giây).</summary>
    public static void LaunchMini(Vector3 position)
    {
        GameObject go = new GameObject("CheckpointFireworks");
        FireworksShow show = go.AddComponent<FireworksShow>();
        show.mini = true;
        show.Begin(position);
    }

    private bool mini;

    private void Begin(Vector3 goalPosition)
    {
        origin = goalPosition;
        EnsureAssets();

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        // Hướng "ra xa camera" để pháo hoa nổ phía trước mắt người chơi
        fwd = Vector3.forward;
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 d = origin - cam.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f)
            {
                d = cam.transform.forward;
                d.y = 0f;
            }
            if (d.sqrMagnitude > 0.0001f) fwd = d.normalized;
        }
        right = Vector3.Cross(Vector3.up, fwd);

        StartCoroutine(Show());
    }

    // ------------------------------------------------------------------
    //  Kịch bản
    // ------------------------------------------------------------------

    private IEnumerator Show()
    {
        SpawnConfetti();
        yield return new WaitForSeconds(0.15f);

        int count = mini ? 4 : ShellCount;
        for (int i = 0; i < count; i++)
        {
            FireShell(RandomSkyPoint(), PickKind());
            yield return new WaitForSeconds(Random.Range(0.18f, 0.5f));

            if (!mini && i % 5 == 4) // thỉnh thoảng bắn 2 quả liền
            {
                FireShell(RandomSkyPoint(), PickKind());
                FireShell(RandomSkyPoint(), PickKind());
                yield return new WaitForSeconds(0.45f);
            }
        }

        if (mini)
        {
            Destroy(gameObject, 6f);
            yield break;
        }

        yield return new WaitForSeconds(0.5f);

        // Finale
        Kind[] finale = { Kind.Willow, Kind.Peony, Kind.Glitter, Kind.Peony, Kind.Willow };
        for (int k = 0; k < finale.Length; k++)
        {
            float x = Mathf.Lerp(-9f, 9f, k / (float)(finale.Length - 1));
            Vector3 p = origin + fwd * Random.Range(6f, 10f) * SizeScale + right * x * SizeScale
                      + Vector3.up * Random.Range(11f, 17f) * SizeScale;
            FireShell(p, finale[k]);
            yield return new WaitForSeconds(0.1f);
        }

        Destroy(gameObject, 8f);
    }

    private Vector3 RandomSkyPoint()
    {
        return origin
             + fwd * Random.Range(4f, 11f) * SizeScale
             + right * Random.Range(-9f, 9f) * SizeScale
             + Vector3.up * Random.Range(9f, 17f) * SizeScale;
    }

    private static Kind PickKind()
    {
        float r = Random.value;
        if (r < 0.40f) return Kind.Peony;
        if (r < 0.60f) return Kind.Ring;
        if (r < 0.80f) return Kind.Willow;
        return Kind.Glitter;
    }

    private void FireShell(Vector3 burstPos, Kind kind)
    {
        Vector3 from = origin + right * Random.Range(-4f, 4f) + fwd * Random.Range(0f, 4f) + Vector3.up * 0.3f;
        StartCoroutine(ShellRoutine(from, burstPos, kind));
    }

    // ------------------------------------------------------------------
    //  Quả pháo bay lên
    // ------------------------------------------------------------------

    private IEnumerator ShellRoutine(Vector3 from, Vector3 to, Kind kind)
    {
        GameObject shell = new GameObject("Shell");
        shell.transform.SetParent(transform, false);
        shell.transform.position = from;

        // Vệt đuôi
        TrailRenderer tr = shell.AddComponent<TrailRenderer>();
        tr.sharedMaterial = additiveMat;
        tr.time = 0.45f;
        tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        tr.widthMultiplier = 0.28f * SizeScale;
        tr.minVertexDistance = 0.05f;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.2f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        tr.colorGradient = g;

        // Tia lửa rơi lả tả theo quả pháo
        ParticleSystem sparks = NewSystem("Sparks", shell.transform, from, additiveMat, 1f);
        ParticleSystem.MainModule sm = sparks.main;
        sm.loop = true;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.4f);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.1f * SizeScale, 0.18f * SizeScale);
        sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.4f), new Color(1f, 0.5f, 0.2f));
        sm.gravityModifier = 0.6f;
        ParticleSystem.EmissionModule se = sparks.emission;
        se.rateOverTime = 90f;
        ParticleSystem.ShapeModule ss = sparks.shape;
        ss.enabled = true;
        ss.shapeType = ParticleSystemShapeType.Sphere;
        ss.radius = 0.05f;
        ParticleSystem.ColorOverLifetimeModule sc = sparks.colorOverLifetime;
        sc.enabled = true;
        sc.color = new ParticleSystem.MinMaxGradient(FadeGradient(false));
        sparks.Play();

        Play(whooshClip, 0.35f);

        float dur = Random.Range(0.8f, 1.15f);
        float seed = Random.value * 10f;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float u = t / dur;
            float e = 1f - (1f - u) * (1f - u); // nhanh lúc đầu, chậm dần khi lên cao
            Vector3 p = Vector3.Lerp(from, to, e) + right * (Mathf.Sin(u * 9f + seed) * 0.15f * (1f - u));
            shell.transform.position = p;
            yield return null;
        }
        shell.transform.position = to;

        ParticleSystem.EmissionModule off = sparks.emission;
        off.enabled = false;
        tr.emitting = false;

        Explode(to, kind);

        Destroy(shell, 1.5f);
    }

    // ------------------------------------------------------------------
    //  Nổ
    // ------------------------------------------------------------------

    private void Explode(Vector3 pos, Kind kind)
    {
        Color c1 = Palette[Random.Range(0, Palette.Length)];
        Color c2 = Random.value < 0.5f ? Palette[Random.Range(0, Palette.Length)] : c1;

        // Chớp sáng
        ParticleSystem flash = NewSystem("Flash", transform, pos, additiveMat, 0.3f);
        ParticleSystem.MainModule fm = flash.main;
        fm.startLifetime = 0.22f;
        fm.startSize = 9f * SizeScale;
        fm.startColor = Color.Lerp(Color.white, c1, 0.5f);
        ParticleSystem.EmissionModule fe = flash.emission;
        fe.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)1) });
        ParticleSystem.ColorOverLifetimeModule fc = flash.colorOverLifetime;
        fc.enabled = true;
        fc.color = new ParticleSystem.MinMaxGradient(FadeGradient(false));
        flash.Play();
        Destroy(flash.gameObject, 1f);

        ParticleSystem ps = NewSystem("Burst_" + kind, transform, pos, additiveMat, 0.5f);
        ParticleSystem.MainModule main = ps.main;
        ParticleSystem.EmissionModule em = ps.emission;
        ParticleSystem.ShapeModule shape = ps.shape;
        ParticleSystem.LimitVelocityOverLifetimeModule lim = ps.limitVelocityOverLifetime;
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;

        shape.enabled = true;
        shape.radius = 0.15f;
        shape.radiusThickness = 0f; // phát ra từ mặt cầu -> nổ tròn đều
        lim.enabled = true;
        col.enabled = true;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.25f));

        float life;

        switch (kind)
        {
            case Kind.Ring:
                {
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.arc = 360f;
                    // Mặt phẳng vòng tròn hướng về camera, nghiêng ngẫu nhiên một chút
                    ps.transform.rotation = Quaternion.LookRotation(fwd) *
                                            Quaternion.Euler(Random.Range(-35f, 35f), Random.Range(-35f, 35f), 0f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(8f * SizeScale, 9f * SizeScale);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.0f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.3f * SizeScale, 0.42f * SizeScale);
                    main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
                    main.gravityModifier = 0.22f;
                    em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)70) });
                    lim.limit = 1.8f * SizeScale;
                    lim.dampen = 0.025f;
                    col.color = new ParticleSystem.MinMaxGradient(FadeGradient(false));
                    life = 2.1f;
                    break;
                }

            case Kind.Willow:
                {
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    Color gold = new Color(1f, 0.78f, 0.3f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(5f * SizeScale, 9f * SizeScale);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 3.6f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.22f * SizeScale, 0.32f * SizeScale);
                    main.startColor = new ParticleSystem.MinMaxGradient(gold, new Color(1f, 0.55f, 0.2f));
                    main.gravityModifier = 0.22f;
                    em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)80) });
                    lim.limit = 1.6f * SizeScale;
                    lim.dampen = 0.025f;
                    col.color = new ParticleSystem.MinMaxGradient(FadeGradient(false));

                    // Đuôi sáng kéo theo từng hạt -> hiệu ứng liễu rủ
                    ParticleSystem.TrailModule trail = ps.trails;
                    trail.enabled = true;
                    trail.ratio = 1f;
                    trail.lifetime = new ParticleSystem.MinMaxCurve(0.5f);
                    trail.minVertexDistance = 0.12f;
                    trail.worldSpace = true;
                    trail.dieWithParticles = true;
                    trail.inheritParticleColor = true;
                    trail.widthOverTrail = new ParticleSystem.MinMaxCurve(0.8f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
                    life = 4.2f;
                    Invoke(nameof(PlayCrackle), 0.35f);
                    break;
                }

            case Kind.Glitter:
                {
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(6f * SizeScale, 13f * SizeScale);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.9f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.14f * SizeScale, 0.24f * SizeScale);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.7f), c1);
                    main.gravityModifier = 0.3f;
                    em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)170) });
                    lim.limit = 2.0f * SizeScale;
                    lim.dampen = 0.03f;
                    col.color = new ParticleSystem.MinMaxGradient(FadeGradient(true)); // nhấp nháy lấp lánh
                    life = 2.3f;
                    Invoke(nameof(PlayCrackle), 0.25f);
                    break;
                }

            default: // Peony
                {
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(7f * SizeScale, 12f * SizeScale);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.0f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.28f * SizeScale, 0.45f * SizeScale);
                    main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
                    main.gravityModifier = 0.35f;
                    em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)110) });
                    lim.limit = 2.0f * SizeScale;
                    lim.dampen = 0.025f;
                    col.color = new ParticleSystem.MinMaxGradient(FadeGradient(false));
                    life = 2.1f;
                    break;
                }
        }

        ps.Play();
        Destroy(ps.gameObject, life + 1f);

        Play(boomClip, Random.Range(0.45f, 0.7f));
    }

    private void PlayCrackle()
    {
        Play(crackleClip, 0.35f);
    }

    // ------------------------------------------------------------------
    //  Giấy kim tuyến
    // ------------------------------------------------------------------

    private void SpawnConfetti()
    {
        Vector3 pos = origin + fwd * 4f * SizeScale + Vector3.up * 9f * SizeScale;
        ParticleSystem ps = NewSystem("Confetti", transform, pos, alphaMat, 3.5f);

        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
        main.gravityModifier = 0.18f;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(0.14f * SizeScale, 0.22f * SizeScale);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.3f * SizeScale, 0.5f * SizeScale);
        main.startSizeZ = 1f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);

        Gradient colors = new Gradient();
        colors.mode = GradientMode.Fixed;
        GradientColorKey[] keys = new GradientColorKey[6];
        for (int i = 0; i < keys.Length; i++)
            keys[i] = new GradientColorKey(Palette[i], (i + 1) / (float)keys.Length);
        colors.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        ParticleSystem.MinMaxGradient mg = new ParticleSystem.MinMaxGradient(colors);
        mg.mode = ParticleSystemGradientMode.RandomColor;
        main.startColor = mg;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 55f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(18f * SizeScale, 1f, 14f * SizeScale);

        ParticleSystem.LimitVelocityOverLifetimeModule lim = ps.limitVelocityOverLifetime;
        lim.enabled = true;
        lim.limit = 1.6f * SizeScale;
        lim.dampen = 0.1f;

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.8f;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.4f;

        ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);

        ps.Play();
        Destroy(ps.gameObject, 11f);
    }

    // ------------------------------------------------------------------
    //  Tiện ích
    // ------------------------------------------------------------------

    /// <summary>Tạo một ParticleSystem trống (đã dừng, không phát gì), sẵn sàng để cấu hình rồi Play().</summary>
    private static ParticleSystem NewSystem(string name, Transform parent, Vector3 worldPos, Material mat, float duration)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = worldPos;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.trailMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;

        ParticleSystem.MainModule main = ps.main;
        main.duration = duration;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        main.maxParticles = 1000;

        ParticleSystem.EmissionModule em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;

        return ps;
    }

    private static Gradient FadeGradient(bool twinkle)
    {
        GradientAlphaKey[] alpha;
        if (twinkle)
        {
            alpha = new[]
            {
                new GradientAlphaKey(1f, 0f),    new GradientAlphaKey(0.25f, 0.15f),
                new GradientAlphaKey(1f, 0.30f), new GradientAlphaKey(0.30f, 0.45f),
                new GradientAlphaKey(1f, 0.60f), new GradientAlphaKey(0.35f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            };
        }
        else
        {
            alpha = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) };
        }

        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.88f, 0.7f), 1f) },
            alpha);
        return g;
    }

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null && audioSource != null) audioSource.PlayOneShot(clip, volume);
    }

    // ------------------------------------------------------------------
    //  Tạo texture / material / âm thanh bằng code
    // ------------------------------------------------------------------

    private static void EnsureAssets()
    {
        if (dotTex == null)
        {
            const int n = 64;
            dotTex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            dotTex.wrapMode = TextureWrapMode.Clamp;
            dotTex.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float v = Mathf.Pow(Mathf.Clamp01(1f - d), 2.5f);
                    v = Mathf.Clamp01(v + Mathf.Pow(Mathf.Clamp01(1f - d * 3f), 2f)); // lõi sáng
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(v * 255f));
                }
            }
            dotTex.SetPixels32(px);
            dotTex.Apply();
        }

        if (squareTex == null)
        {
            squareTex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            squareTex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            squareTex.SetPixels32(px);
            squareTex.Apply();
        }

        if (additiveMat == null) additiveMat = MakeMaterial(dotTex, true, 1.6f);
        if (alphaMat == null) alphaMat = MakeMaterial(squareTex, false, 1f);

        if (boomClip == null) boomClip = MakeBoom();
        if (whooshClip == null) whooshClip = MakeWhoosh();
        if (crackleClip == null) crackleClip = MakeCrackle();
    }

    private static Material MakeMaterial(Texture2D tex, bool additive, float intensity)
    {
        Shader sh = Resources.Load<Shader>("FireworkParticle");
        if (sh == null) sh = Shader.Find("Sprites/Default");

        Material m = new Material(sh);
        m.mainTexture = tex;
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", 5f);                    // SrcAlpha
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", additive ? 1f : 10f);   // One / OneMinusSrcAlpha
        if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", intensity);
        return m;
    }

    private static AudioClip MakeBoom()
    {
        AudioClip clip = SoundBank.Load("fw_boom");
        return clip != null ? clip : FireworkSounds.FwBoom();
    }

    private static AudioClip MakeWhoosh()
    {
        AudioClip clip = SoundBank.Load("fw_whoosh");
        return clip != null ? clip : FireworkSounds.FwWhoosh();
    }

    private static AudioClip MakeCrackle()
    {
        AudioClip clip = SoundBank.Load("fw_crackle");
        return clip != null ? clip : FireworkSounds.FwCrackle();
    }
}
