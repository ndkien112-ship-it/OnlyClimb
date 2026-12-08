using System.Collections.Generic;
using UnityEngine;

public class GuillotineTrap : MonoBehaviour
{
    public enum Trigger { Timed, PlayerUnder }
    public enum HitMode { Kill, Knockback }

    [Header("Mode")]
    public Trigger trigger = Trigger.Timed;
    public HitMode hitMode = HitMode.Kill;
    public float triggerRange = 2.5f;

    [Header("Timing")]
    public float idleTime = 2f;
    public float warnTime = 0.6f;
    public float slamTime = 0.14f;
    public float holdTime = 0.8f;
    public float riseTime = 1.6f;
    public bool randomOffset = true;
    public float startOffset = 0f;

    [Header("Drop")]
    public bool slamToFloor = true;
    public float floorGap = 0.03f;
    public float warnLift = 0.06f;
    public float cylinderTurns = 350f;

    [Header("Knockback")]
    public float pushForce = 9f;
    public float pushUp = 1.2f;
    public float stunTime = 0.8f;
    public float hitPadding = 0.05f;

    [Header("Sound")]
    public AudioClip creakClip;
    public AudioClip slamClip;
    public AudioClip clickClip;
    [Range(0f, 1f)] public float volume = 0.9f;

    static AudioClip creak, slam, click;
    static Material dustMat;

    enum Phase { Idle, Warn, Slam, Hold, Rise }
    Phase phase = Phase.Idle;
    float phaseTime;

    SkinnedMeshRenderer blade;
    Transform bladeT;
    Transform cylinder;
    Quaternion cylinderRest;
    Bounds bladeBox;
    float dropPer100 = 1.3f;
    float fullWeight = 100f;
    float weight;
    float prevWeight;
    float clickAcc;
    BoxCollider bladeCol;
    ParticleSystem dust;
    AudioSource audioSrc;
    PlayerController player;
    readonly HashSet<ITrapTarget> hitSet = new HashSet<ITrapTarget>();

    void Awake()
    {
        blade = GetComponentInChildren<SkinnedMeshRenderer>();
        if (blade == null || blade.sharedMesh == null || blade.sharedMesh.blendShapeCount == 0) { enabled = false; return; }
        bladeT = blade.transform;

        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;
        foreach (Animation a in GetComponentsInChildren<Animation>()) { a.Stop(); a.enabled = false; }

        foreach (Transform t in GetComponentsInChildren<Transform>())
            if (t != transform && t.name.ToLower().Contains("cylinder")) { cylinder = t; break; }
        if (cylinder != null) cylinderRest = cylinder.localRotation;

        MeasureBlade();

        if (slamToFloor)
        {
            float floor = FindFloor();
            if (!float.IsNaN(floor) && dropPer100 > 0.0001f)
            {
                float need = bladeBox.min.y - (floor + floorGap);
                if (need > 0.01f) fullWeight = need / dropPer100 * 100f;
            }
        }

        GameObject cg = new GameObject("BladeCollider");
        cg.transform.SetParent(bladeT, false);
        bladeCol = cg.AddComponent<BoxCollider>();
        bladeCol.size = bladeBox.size;
        bladeCol.center = bladeBox.center;

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 1f;
        audioSrc.minDistance = 4f;
        audioSrc.maxDistance = 45f;
        TrapAudio.Setup(audioSrc);
        audioSrc.rolloffMode = AudioRolloffMode.Linear;

        if (creak == null) creak = MakeCreak();
        if (slam == null) slam = MakeSlam();
        if (click == null) click = MakeClick();

        BuildDust();
        phaseTime = randomOffset ? Random.Range(0f, idleTime) : -startOffset;
        SetWeight(0f);
    }

    void MeasureBlade()
    {
        Mesh m = blade.sharedMesh;
        bool done = false;
        if (m.isReadable)
        {
            Vector3[] verts = m.vertices;
            Vector3[] delta = new Vector3[verts.Length];
            int frame = m.GetBlendShapeFrameCount(0) - 1;
            m.GetBlendShapeFrameVertices(0, frame, delta, null, null);
            float frameW = m.GetBlendShapeFrameWeight(0, frame);
            float maxDrop = 0f;
            for (int i = 0; i < delta.Length; i++) maxDrop = Mathf.Max(maxDrop, -delta[i].y);
            if (maxDrop > 0.0001f)
            {
                bool first = true;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (-delta[i].y < maxDrop * 0.9f) continue;
                    if (first) { bladeBox = new Bounds(verts[i], Vector3.zero); first = false; }
                    else bladeBox.Encapsulate(verts[i]);
                }
                dropPer100 = maxDrop * 100f / Mathf.Max(0.0001f, frameW);
                done = !first;
            }
        }
        if (!done)
        {
            Bounds b = m.bounds;
            float h = b.size.y;
            bladeBox = new Bounds();
            bladeBox.SetMinMax(b.min, new Vector3(b.max.x, b.min.y + h * 0.59f, b.max.z));
            dropPer100 = h * 0.577f;
        }
    }

    float FindFloor()
    {
        float best = float.NaN;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.transform == cylinder) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = new Vector3(
                    (i & 1) == 0 ? mb.min.x : mb.max.x,
                    (i & 2) == 0 ? mb.min.y : mb.max.y,
                    (i & 4) == 0 ? mb.min.z : mb.max.z);
                float y = bladeT.InverseTransformPoint(mf.transform.TransformPoint(c)).y;
                if (float.IsNaN(best) || y < best) best = y;
            }
        }
        return best;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        phaseTime += dt;
        prevWeight = weight;
        if (hitMode == HitMode.Kill) MarkDanger();

        switch (phase)
        {
            case Phase.Idle:
                SetWeight(0f);
                if (trigger == Trigger.Timed ? phaseTime >= idleTime : phaseTime >= 0.3f && PlayerNear()) Enter(Phase.Warn);
                break;

            case Phase.Warn:
            {
                float k = Mathf.Clamp01(phaseTime / warnTime);
                float lift = -warnLift * Mathf.Sin(k * Mathf.PI * 0.5f) * 100f;
                float shake = Mathf.Sin(phaseTime * 70f) * warnLift * 15f * k;
                SetWeight(lift + shake);
                if (phaseTime >= warnTime) Enter(Phase.Slam);
                break;
            }

            case Phase.Slam:
            {
                float k = Mathf.Clamp01(phaseTime / slamTime);
                SetWeight(fullWeight * k * k);
                CheckHits();
                if (k >= 1f)
                {
                    Impact();
                    Enter(Phase.Hold);
                }
                break;
            }

            case Phase.Hold:
            {
                float bounce = Mathf.Sin(Mathf.Min(phaseTime, 0.25f) / 0.25f * Mathf.PI) * 2.5f * Mathf.Exp(-phaseTime * 8f);
                SetWeight(fullWeight - bounce);
                if (phaseTime < 0.06f) CheckHits();
                if (phaseTime >= holdTime) Enter(Phase.Rise);
                break;
            }

            case Phase.Rise:
            {
                float k = Mathf.Clamp01(phaseTime / riseTime);
                float e = k * k * (3f - 2f * k);
                SetWeight(fullWeight * (1f - e));
                clickAcc += Mathf.Abs(prevWeight - weight);
                if (clickAcc > fullWeight / 9f)
                {
                    clickAcc = 0f;
                    Play(clickClip != null ? clickClip : click, 0.5f, Random.Range(0.9f, 1.1f));
                }
                if (k >= 1f) Enter(Phase.Idle);
                break;
            }
        }
    }

    void MarkDanger()
    {
        float bottom = bladeBox.min.y - dropPer100 * fullWeight / 100f;
        Bounds w = new Bounds(bladeT.TransformPoint(new Vector3(bladeBox.min.x, bottom, bladeBox.min.z)), Vector3.zero);
        for (int i = 1; i < 8; i++)
            w.Encapsulate(bladeT.TransformPoint(new Vector3(
                (i & 1) == 0 ? bladeBox.min.x : bladeBox.max.x,
                (i & 2) == 0 ? bottom : bladeBox.max.y,
                (i & 4) == 0 ? bladeBox.min.z : bladeBox.max.z)));
        w.Expand(0.5f);
        TrapDanger.Mark(w);
    }

    void Enter(Phase p)
    {
        phase = p;
        phaseTime = 0f;
        if (p == Phase.Warn) Play(creakClip != null ? creakClip : creak, 0.7f, Random.Range(0.9f, 1.1f));
        if (p == Phase.Slam) hitSet.Clear();
        if (p == Phase.Rise) clickAcc = 0f;
    }

    void SetWeight(float w)
    {
        weight = w;
        blade.SetBlendShapeWeight(0, w);
        if (cylinder != null) cylinder.localRotation = cylinderRest * Quaternion.Euler(cylinderTurns * w / 100f, 0f, 0f);
        if (bladeCol != null)
        {
            Vector3 c = bladeBox.center;
            c.y -= dropPer100 * w / 100f;
            bladeCol.center = c;
        }
    }

    void Impact()
    {
        Play(slamClip != null ? slamClip : slam, 1f, Random.Range(0.92f, 1.05f));
        if (dust != null)
        {
            Vector3 bottom = new Vector3(bladeBox.center.x, bladeBox.min.y - dropPer100 * fullWeight / 100f, bladeBox.center.z);
            dust.transform.position = bladeT.TransformPoint(bottom);
            dust.transform.rotation = Quaternion.identity;
            ParticleSystem.ShapeModule sh = dust.shape;
            sh.radius = Mathf.Max(0.3f, bladeT.TransformVector(Vector3.right * bladeBox.size.x).magnitude * 0.4f);
            dust.Emit(45);
        }
    }

    bool PlayerNear()
    {
        if (player == null) player = FindObjectOfType<PlayerController>();
        if (player == null || !player.Active) return false;
        Vector3 l = bladeT.InverseTransformPoint(player.transform.position);
        Vector3 s = bladeT.lossyScale;
        float rx = triggerRange / Mathf.Max(0.0001f, Mathf.Abs(s.x));
        float rz = triggerRange / Mathf.Max(0.0001f, Mathf.Abs(s.z));
        return l.x > bladeBox.min.x - rx && l.x < bladeBox.max.x + rx && l.z > bladeBox.min.z - rz && l.z < bladeBox.max.z + rz;
    }

    void CheckHits()
    {
        float yTop = bladeBox.max.y - dropPer100 * Mathf.Min(prevWeight, weight) / 100f;
        float yBottom = bladeBox.min.y - dropPer100 * weight / 100f;
        Vector3 bmin = new Vector3(bladeBox.min.x, yBottom, bladeBox.min.z);
        Vector3 bmax = new Vector3(bladeBox.max.x, yTop, bladeBox.max.z);

        foreach (ITrapTarget t in TrapTargets.Snapshot())
        {
            if (!t.Active || t.Body == null || hitSet.Contains(t)) continue;
            if (!Touches(t.Body, bmin, bmax)) continue;
            hitSet.Add(t);
            Hit(t);
        }
    }

    bool Touches(CharacterController body, Vector3 bmin, Vector3 bmax)
    {
        Transform bt = body.transform;
        float r = body.radius * Mathf.Max(Mathf.Abs(bt.lossyScale.x), Mathf.Abs(bt.lossyScale.z)) + hitPadding;
        float half = Mathf.Max(0f, body.height * Mathf.Abs(bt.lossyScale.y) * 0.5f - r);
        Vector3 c = bt.TransformPoint(body.center);
        Vector3 a = c + bt.up * half;
        Vector3 b = c - bt.up * half;
        for (int i = 0; i <= 6; i++)
        {
            Vector3 p = Vector3.Lerp(a, b, i / 6f);
            Vector3 l = bladeT.InverseTransformPoint(p);
            Vector3 q = new Vector3(Mathf.Clamp(l.x, bmin.x, bmax.x), Mathf.Clamp(l.y, bmin.y, bmax.y), Mathf.Clamp(l.z, bmin.z, bmax.z));
            if ((bladeT.TransformPoint(q) - p).sqrMagnitude <= r * r) return true;
        }
        return false;
    }

    void Hit(ITrapTarget t)
    {
        if (hitMode == HitMode.Kill)
        {
            t.Kill();
            return;
        }
        Vector3 n = bladeT.TransformDirection(Vector3.forward);
        n.y = 0f;
        if (n.sqrMagnitude < 0.001f) n = transform.forward;
        n.Normalize();
        Vector3 rel = t.Body.transform.position - bladeT.TransformPoint(bladeBox.center);
        if (Vector3.Dot(rel, n) < 0f) n = -n;
        t.Stun(stunTime);
        t.Knockback(n * pushForce, pushUp);
    }

    void Play(AudioClip clip, float vol, float pitch)
    {
        if (audioSrc == null || clip == null) return;
        audioSrc.pitch = pitch;
        TrapAudio.OneShot(audioSrc, clip, vol * volume);
    }

    void BuildDust()
    {
        GameObject g = new GameObject("GuillotineDust");
        g.transform.SetParent(transform.parent, false);
        dust = g.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule m = dust.main;
        m.playOnAwake = false;
        m.loop = false;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
        m.startColor = new Color(0.92f, 0.95f, 1f, 0.8f);
        m.gravityModifier = 0.25f;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.scalingMode = ParticleSystemScalingMode.Local;
        m.maxParticles = 120;

        ParticleSystem.EmissionModule em = dust.emission;
        em.rateOverTime = 0f;

        ParticleSystem.ShapeModule sh = dust.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 85f;
        sh.radius = 0.8f;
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

    static AudioClip MakeCreak()
    {
        AudioClip clip = SoundBank.Load("guillotine_creak");
        return clip != null ? clip : TrapSounds.GuillotineCreak();
    }

    static AudioClip MakeSlam()
    {
        AudioClip clip = SoundBank.Load("guillotine_slam");
        return clip != null ? clip : TrapSounds.GuillotineSlam();
    }

    static AudioClip MakeClick()
    {
        AudioClip clip = SoundBank.Load("guillotine_click");
        return clip != null ? clip : TrapSounds.GuillotineClick();
    }

    void OnDrawGizmosSelected()
    {
        SkinnedMeshRenderer s = blade != null ? blade : GetComponentInChildren<SkinnedMeshRenderer>();
        if (s == null || s.sharedMesh == null) return;
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.6f);
        Gizmos.matrix = s.transform.localToWorldMatrix;
        Bounds b = Application.isPlaying ? bladeBox : s.sharedMesh.bounds;
        Gizmos.DrawWireCube(b.center, b.size);
    }
}
