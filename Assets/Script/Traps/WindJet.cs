using UnityEngine;

public class WindJet : MonoBehaviour
{
    [Header("Direction")]
    public bool reverse = false;
    public Vector3 nozzleOffset = Vector3.zero;

    [Header("Shape (blows along blue Z arrow)")]
    public float windLength = 14f;
    public float windWidth = 1.2f;
    public float windHeight = 1.4f;

    [Header("Force")]
    public float strength = 9f;
    [Range(0f, 1f)] public float endStrength = 0.35f;
    public float rampUp = 0.25f;

    [Header("Rhythm")]
    public bool continuous = true;
    public float restSeconds = 2f;
    public float warnSeconds = 0.7f;
    public float blowSeconds = 2.5f;
    public float startOffset = 0f;

    [Header("Look")]
    public Color windColor = new Color(0.45f, 0.78f, 1f, 0.85f);
    public int particlesPerSecond = 180;
    public bool showRings = true;
    [Range(0.5f, 5f)] public float density = 2.5f;

    [Header("Sound")]
    public AudioClip windClip;
    [Range(0f, 1f)] public float volume = 0.6f;

    static AudioClip gust;
    static Material streakMat;

    enum State { Rest, Warn, Blow }
    State state = State.Rest;
    float timer;
    float power;

    Transform origin;
    ParticleSystem streaks;
    ParticleSystem mist;
    ParticleSystem rings;
    static Material ringMat;
    ParticleSystem puffs;
    AudioSource audioSrc;
    ITrapTarget pc;
    CharacterController player;

    void Start()
    {
        origin = new GameObject("WindOrigin").transform;
        origin.SetParent(transform, false);
        origin.localPosition = nozzleOffset;
        origin.localRotation = reverse ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        Build();
        timer = -startOffset;
        SetState(continuous ? State.Blow : State.Rest);
    }

    void Update()
    {
        if (player == null)
        {
            pc = FindObjectOfType<PlayerController>();
            if (pc != null) player = pc.Body;
        }

        timer += Time.deltaTime;
        if (!continuous)
        {
            switch (state)
            {
                case State.Rest: if (timer >= restSeconds) SetState(State.Warn); break;
                case State.Warn: if (timer >= warnSeconds) SetState(State.Blow); break;
                case State.Blow: if (timer >= blowSeconds) SetState(State.Rest); break;
            }
        }

        float target = state == State.Blow ? 1f : 0f;
        power = Mathf.MoveTowards(power, target, Time.deltaTime / Mathf.Max(0.01f, rampUp));

        if (audioSrc != null)
        {
            float v = state == State.Warn ? 0.25f * Mathf.Clamp01(timer / warnSeconds) : power;
            audioSrc.volume = (v * volume) * TrapAudio.Volume;
            audioSrc.pitch = 0.85f + 0.3f * power;
        }

        if (power > 0.01f)
        {
            ITrapTarget keepPc = pc;
            CharacterController keepBody = player;
            foreach (ITrapTarget t in TrapTargets.Snapshot())
            {
                if (!t.Active) continue;
                pc = t;
                player = t.Body;
                Push();
            }
            pc = keepPc;
            player = keepBody;
        }
    }

    void SetState(State s)
    {
        state = s;
        timer = 0f;

        foreach (ParticleSystem ps in new[] { streaks, mist, rings })
        {
            if (ps == null) continue;
            if (s == State.Blow) ps.Play();
            else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        if (puffs != null)
        {
            if (s == State.Warn) puffs.Play();
            else puffs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    void Push()
    {
        if (player == null || !player.enabled) return;

        Vector3 local = origin.InverseTransformPoint(player.transform.TransformPoint(player.center));
        Vector3 s = origin.lossyScale;
        float lx = windWidth * 0.5f / Mathf.Max(0.0001f, Mathf.Abs(s.x));
        float ly = windHeight * 0.5f / Mathf.Max(0.0001f, Mathf.Abs(s.y));
        float lz = windLength / Mathf.Max(0.0001f, Mathf.Abs(s.z));

        if (local.z < 0f || local.z > lz) return;
        if (Mathf.Abs(local.x) > lx || Mathf.Abs(local.y) > ly + player.height * 0.5f / Mathf.Max(0.0001f, Mathf.Abs(s.y))) return;

        float along = Mathf.Clamp01(local.z / lz);
        float f = strength * Mathf.Lerp(1f, endStrength, along) * power;

        Vector3 dir = origin.forward;
        dir.y = Mathf.Max(0f, dir.y);
        pc.WindVelocity += dir.normalized * f;
    }

    void Build()
    {
        if (streakMat == null)
        {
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
            streakMat = new Material(sh);
            streakMat.mainTexture = tex;
            if (streakMat.HasProperty("_SrcBlend")) streakMat.SetFloat("_SrcBlend", 5f);
            if (streakMat.HasProperty("_DstBlend")) streakMat.SetFloat("_DstBlend", 10f);
            if (streakMat.HasProperty("_Intensity")) streakMat.SetFloat("_Intensity", 1.2f);
        }

        float speed = Mathf.Max(8f, windLength * 1.8f);
        float life = windLength / speed;
        float thick = 1f + 0.2f * (density - 1f);
        Color dense = new Color(windColor.r, windColor.g, windColor.b, Mathf.Clamp01(windColor.a * (0.8f + 0.12f * density)));
        streaks = MakeSystem("WindStreaks", streakMat, speed, life, Mathf.RoundToInt(particlesPerSecond * density), ParticleSystemRenderMode.Stretch, 0.04f * thick, 0.08f * thick, dense, 0.8f, 0.7f);
        ParticleSystemRenderer sr = streaks.GetComponent<ParticleSystemRenderer>();
        sr.velocityScale = 0.05f;
        sr.lengthScale = 5f;
        ParticleSystem.NoiseModule nz = streaks.noise;
        nz.enabled = true;
        nz.strength = 0.35f;
        nz.frequency = 0.6f;
        nz.scrollSpeed = 1.5f;

        mist = MakeSystem("WindMist", streakMat, speed * 0.85f, life * 1.1f, Mathf.RoundToInt(25 * density), ParticleSystemRenderMode.Billboard, 0.5f, 0.9f, new Color(windColor.r, windColor.g, windColor.b, Mathf.Clamp01(0.12f + 0.05f * density)), 0.6f, 0.5f);

        if (showRings)
        {
            rings = MakeSystem("WindRings", GetRingMaterial(), speed * 0.9f, life, Mathf.Max(2, Mathf.RoundToInt(4 * Mathf.Sqrt(density))), ParticleSystemRenderMode.Billboard, 0.7f, 0.7f, new Color(windColor.r, windColor.g, windColor.b, 0.55f), 0.05f, 0.05f);
            ParticleSystemRenderer rr = rings.GetComponent<ParticleSystemRenderer>();
            rr.alignment = ParticleSystemRenderSpace.Local;
            ParticleSystem.MainModule rm = rings.main;
            rm.startSize = Mathf.Min(windWidth, windHeight) * 0.6f;
            ParticleSystem.SizeOverLifetimeModule rs = rings.sizeOverLifetime;
            rs.enabled = true;
            rs.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));
        }

        puffs = MakeSystem("WindWarn", streakMat, speed * 0.2f, 0.6f, 25, ParticleSystemRenderMode.Billboard, 0.15f, 0.35f, windColor, 0.6f, 0.6f);

        if (gust == null) gust = MakeGust();
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.clip = windClip != null ? windClip : gust;
        audioSrc.loop = true;
        audioSrc.spatialBlend = 1f;
        audioSrc.rolloffMode = AudioRolloffMode.Linear;
        audioSrc.minDistance = 3f;
        audioSrc.maxDistance = Mathf.Max(20f, windLength * 2f);
        TrapAudio.Setup(audioSrc);
        audioSrc.volume = 0f;
        audioSrc.Play();
    }

    ParticleSystem MakeSystem(string name, Material mat, float speed, float life, int rate, ParticleSystemRenderMode mode, float sizeMin, float sizeMax, Color color, float spreadX, float spreadY)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(origin, false);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule m = ps.main;
        m.playOnAwake = false;
        m.loop = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life * 1.1f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.8f, speed * 1.1f);
        m.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        m.startColor = color;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.scalingMode = ParticleSystemScalingMode.Shape;
        m.maxParticles = 2000;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = rate;

        Vector3 s = origin.lossyScale;
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(windWidth * spreadX / Mathf.Max(0.0001f, Mathf.Abs(s.x)), windHeight * spreadY / Mathf.Max(0.0001f, Mathf.Abs(s.y)), 0.1f);

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.7f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;

        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = mode;
        return ps;
    }

    static Material GetRingMaterial()
    {
        if (ringMat != null) return ringMat;
        int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float v = Mathf.Clamp01(1f - Mathf.Abs(d - 0.8f) / 0.12f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(v * v * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        ringMat = new Material(streakMat);
        ringMat.mainTexture = tex;
        return ringMat;
    }

    static AudioClip MakeGust()
    {
        AudioClip clip = SoundBank.Load("wind_gust");
        return clip != null ? clip : TrapSounds.WindGust();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.5f, 0.9f, 1f, 0.8f);
        Quaternion rot = transform.rotation * (reverse ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);
        Matrix4x4 m = Matrix4x4.TRS(transform.TransformPoint(nozzleOffset), rot, Vector3.one);
        Gizmos.matrix = m;
        Gizmos.DrawWireCube(new Vector3(0f, 0f, windLength * 0.5f), new Vector3(windWidth, windHeight, windLength));
        Gizmos.DrawLine(Vector3.zero, Vector3.forward * windLength);
    }
}
