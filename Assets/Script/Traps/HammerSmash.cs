using System.Collections;
using UnityEngine;

public class HammerSmash : MonoBehaviour
{
    public enum Side { Forward, Backward }

    [Header("Swing")]
    public Side smashSide = Side.Forward;
    public bool swapAxis = false;
    public float smashAngle = 90f;
    public float windupAngle = 25f;

    [Header("Timing")]
    public float idleTime = 1.8f;
    public float windupTime = 0.6f;
    public float smashTime = 0.18f;
    public float downTime = 0.7f;
    public float riseTime = 1.1f;
    public bool randomOffset = true;
    public float startOffset = 0f;

    [Header("Stun")]
    public float stunDuration = 2f;
    [Range(0f, 1f)] public float headPortion = 0.3f;
    public float hitPadding = 0.2f;

    [Header("Sound")]
    public AudioClip whooshClip;
    public AudioClip impactClip;
    public AudioClip dizzyClip;
    [Range(0f, 1f)] public float volume = 0.9f;

    static AudioClip whoosh, boom, tweet;
    static Material dustMat;

    enum Phase { Idle, Windup, Smash, Down, Rise }

    Transform meshT;
    Bounds meshBounds;
    Quaternion restRot;
    Vector3 swingAxisLocal;
    float angle;
    Phase phase = Phase.Idle;
    float phaseTime;
    readonly System.Collections.Generic.HashSet<ITrapTarget> hitSet = new System.Collections.Generic.HashSet<ITrapTarget>();
    Collider[] cols;
    ParticleSystem dust;
    AudioSource audioSrc;

    ITrapTarget pc;
    CharacterController player;

    void Awake()
    {
        MeshFilter mf = GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) { enabled = false; return; }
        meshT = mf.transform;
        meshBounds = mf.sharedMesh.bounds;

        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;
        foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        cols = GetComponentsInChildren<Collider>();

        restRot = transform.localRotation;

        Vector3 e = meshBounds.extents;
        Vector3 headAxisMesh = e.x >= e.z ? Vector3.right : Vector3.forward;
        Vector3 swingMesh = headAxisMesh == Vector3.right ? Vector3.forward : Vector3.right;
        if (swapAxis) swingMesh = headAxisMesh;
        Vector3 world = meshT.TransformDirection(swingMesh);
        swingAxisLocal = Quaternion.Inverse(transform.rotation) * world;
        swingAxisLocal.Normalize();
        if (smashSide == Side.Backward) swingAxisLocal = -swingAxisLocal;

        phaseTime = randomOffset ? Random.Range(0f, idleTime) : -startOffset;

        if (whoosh == null) whoosh = MakeWhoosh();
        if (boom == null) boom = MakeBoom();
        if (tweet == null) tweet = MakeTweet();

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 1f;
        audioSrc.rolloffMode = AudioRolloffMode.Linear;
        audioSrc.minDistance = 4f;
        audioSrc.maxDistance = 40f;
        TrapAudio.Setup(audioSrc);

        BuildDust();
    }

    void Update()
    {
        if (player == null)
        {
            pc = FindObjectOfType<PlayerController>();
            if (pc != null) player = pc.Body;
        }

        phaseTime += Time.deltaTime;

        switch (phase)
        {
            case Phase.Idle:
                angle = 0f;
                if (phaseTime >= idleTime) Enter(Phase.Windup);
                break;

            case Phase.Windup:
            {
                float k = Mathf.Clamp01(phaseTime / windupTime);
                angle = -windupAngle * Mathf.Sin(k * Mathf.PI * 0.5f) + Mathf.Sin(Time.time * 50f) * 1.2f * k;
                if (phaseTime >= windupTime) Enter(Phase.Smash);
                break;
            }

            case Phase.Smash:
            {
                float k = Mathf.Clamp01(phaseTime / smashTime);
                angle = Mathf.Lerp(-windupAngle, smashAngle, k * k);
                if (k > 0.55f) CheckHit();
                if (phaseTime >= smashTime)
                {
                    angle = smashAngle;
                    Impact();
                    Enter(Phase.Down);
                }
                break;
            }

            case Phase.Down:
                angle = smashAngle - Mathf.Exp(-phaseTime * 14f) * Mathf.Sin(phaseTime * 35f) * 6f;
                if (phaseTime >= downTime) Enter(Phase.Rise);
                break;

            case Phase.Rise:
            {
                float k = Mathf.Clamp01(phaseTime / riseTime);
                angle = Mathf.Lerp(smashAngle, 0f, k * k * (3f - 2f * k));
                if (phaseTime >= riseTime) Enter(Phase.Idle);
                break;
            }
        }

        transform.localRotation = restRot * Quaternion.AngleAxis(angle, swingAxisLocal);
    }

    void Enter(Phase p)
    {
        phase = p;
        phaseTime = 0f;

        bool upright = p == Phase.Idle || p == Phase.Windup;
        foreach (Collider c in cols) if (c != null) c.enabled = upright;

        if (p == Phase.Smash)
        {
            hitSet.Clear();
            Play(whooshClip != null ? whooshClip : whoosh, 0.8f, Random.Range(0.95f, 1.05f));
        }
    }

    void Impact()
    {
        CheckHit();
        Play(impactClip != null ? impactClip : boom, 1f, Random.Range(0.9f, 1.05f));

        if (dust != null)
        {
            dust.transform.position = HeadCenter();
            dust.Emit(40);
        }
    }

    Vector3 HeadCenter()
    {
        float top = meshBounds.max.y;
        float h = meshBounds.size.y * headPortion;
        return meshT.TransformPoint(new Vector3(meshBounds.center.x, top - h * 0.5f, meshBounds.center.z));
    }

    void CheckHit()
    {
        ITrapTarget keepPc = pc;
        CharacterController keepBody = player;
        foreach (ITrapTarget t in TrapTargets.Snapshot())
        {
            if (!t.Active) continue;
            pc = t;
            player = t.Body;
            CheckHitOne();
        }
        pc = keepPc;
        player = keepBody;
    }

    void CheckHitOne()
    {
        if (hitSet.Contains(pc) || player == null || !player.enabled) return;

        Vector3 ls = meshT.lossyScale;
        float s = Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
        float pad = (player.radius * Mathf.Abs(player.transform.lossyScale.x) + hitPadding) / Mathf.Max(0.0001f, s);

        float top = meshBounds.max.y;
        float h = meshBounds.size.y * headPortion;
        Vector3 min = new Vector3(meshBounds.min.x - pad, top - h - pad, meshBounds.min.z - pad);
        Vector3 max = new Vector3(meshBounds.max.x + pad, top + pad, meshBounds.max.z + pad);

        Transform t = player.transform;
        float half = player.height * Mathf.Abs(t.lossyScale.y) * 0.5f;
        Vector3 c = t.TransformPoint(player.center);
        for (int i = 0; i <= 4; i++)
        {
            Vector3 p = meshT.InverseTransformPoint(c + t.up * Mathf.Lerp(-half, half, i / 4f));
            if (p.x >= min.x && p.x <= max.x && p.y >= min.y && p.y <= max.y && p.z >= min.z && p.z <= max.z)
            {
                hitSet.Add(pc);
                pc.Stun(stunDuration);
                StartCoroutine(Stars(stunDuration, player));
                return;
            }
        }
    }

    IEnumerator Stars(float duration, CharacterController player)
    {
        if (dizzyClip != null || tweet != null)
            TrapAudio.PlayAt(dizzyClip != null ? dizzyClip : tweet, player.transform.position, volume);

        GameObject ring = new GameObject("DizzyStars");
        Transform[] stars = new Transform[4];
        for (int i = 0; i < stars.Length; i++)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(ring.transform, false);
            s.transform.localScale = Vector3.one * 0.14f;
            Renderer r = s.GetComponent<Renderer>();
            r.material.color = new Color(1f, 0.85f, 0.15f);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stars[i] = s.transform;
        }

        float t = 0f;
        while (t < duration && player != null)
        {
            t += Time.deltaTime;
            float top = player.height * Mathf.Abs(player.transform.lossyScale.y);
            ring.transform.position = player.transform.TransformPoint(player.center) + Vector3.up * (top * 0.5f + 0.25f);
            for (int i = 0; i < stars.Length; i++)
            {
                float a = t * 6f + i * Mathf.PI * 0.5f;
                stars[i].localPosition = new Vector3(Mathf.Cos(a) * 0.4f, Mathf.Sin(a * 2f) * 0.06f, Mathf.Sin(a) * 0.4f);
                stars[i].localScale = Vector3.one * (0.12f + 0.04f * Mathf.Sin(t * 10f + i));
            }
            yield return null;
        }
        Destroy(ring);
    }

    void Play(AudioClip clip, float vol, float pitch)
    {
        if (audioSrc == null || clip == null) return;
        audioSrc.pitch = pitch;
        TrapAudio.OneShot(audioSrc, clip, vol * volume);
    }

    void BuildDust()
    {
        GameObject g = new GameObject("HammerDust");
        g.transform.SetParent(transform.parent, false);
        dust = g.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule m = dust.main;
        m.playOnAwake = false;
        m.loop = false;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        m.startColor = new Color(0.92f, 0.95f, 1f, 0.8f);
        m.gravityModifier = 0.3f;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.maxParticles = 120;

        ParticleSystem.EmissionModule em = dust.emission;
        em.rateOverTime = 0f;

        ParticleSystem.ShapeModule sh = dust.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 80f;
        sh.radius = 0.6f;
        sh.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.SizeOverLifetimeModule sol = dust.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));

        ParticleSystem.ColorOverLifetimeModule col = dust.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;

        dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetDustMaterial();
    }

    static Material GetDustMaterial()
    {
        if (dustMat != null) return dustMat;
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
        if (sh == null) sh = Shader.Find("OnlyClimb/FX/Firework");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        dustMat = new Material(sh);
        dustMat.mainTexture = tex;
        if (dustMat.HasProperty("_SrcBlend")) dustMat.SetFloat("_SrcBlend", 5f);
        if (dustMat.HasProperty("_DstBlend")) dustMat.SetFloat("_DstBlend", 10f);
        if (dustMat.HasProperty("_Intensity")) dustMat.SetFloat("_Intensity", 1f);
        return dustMat;
    }

    static AudioClip MakeWhoosh()
    {
        AudioClip clip = SoundBank.Load("hammer_whoosh");
        return clip != null ? clip : TrapSounds.HammerWhoosh();
    }

    static AudioClip MakeBoom()
    {
        AudioClip clip = SoundBank.Load("hammer_boom");
        return clip != null ? clip : TrapSounds.HammerBoom();
    }

    static AudioClip MakeTweet()
    {
        AudioClip clip = SoundBank.Load("hammer_tweet");
        return clip != null ? clip : TrapSounds.HammerTweet();
    }

    void OnDrawGizmosSelected()
    {
        MeshFilter mf = GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        Bounds b = mf.sharedMesh.bounds;
        Vector3 e = b.extents;
        Vector3 headAxis = e.x >= e.z ? Vector3.right : Vector3.forward;
        Vector3 swing = headAxis == Vector3.right ? Vector3.forward : Vector3.right;
        if (swapAxis) swing = headAxis;
        Vector3 axisW = mf.transform.TransformDirection(swing).normalized;
        if (smashSide == Side.Backward) axisW = -axisW;

        Vector3 pivot = transform.position;
        Vector3 top = mf.transform.TransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));
        Vector3 down = pivot + Quaternion.AngleAxis(smashAngle, axisW) * (top - pivot);
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.9f);
        Gizmos.DrawLine(pivot, down);
        Gizmos.DrawWireSphere(down, e.y * mf.transform.lossyScale.y * headPortion);
    }
}
