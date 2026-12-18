using UnityEngine;

public class WaterGeyser : MonoBehaviour
{
    public float launchHeight = 9f;
    public float columnHeight = 12f;
    public float idleTime = 2.6f;
    public float warnTime = 1.1f;
    public float burstTime = 2.2f;
    public float startDelay = 0f;
    public float catchDepth = 1.8f;
    public float catchAbove = 2.5f;
    public float radiusScale = 0.75f;
    public bool aimAtLighthouse = true;
    public bool smoothFlight = true;
    public float flightGravity = 26f;
    public float apexAbove = 8f;
    public Transform aimTarget;
    public bool followObjectTilt = true;
    public Vector3 aimAngles;
    public float radiusOverride = 0f;
    public Vector3 nozzleOffset;

    enum Phase { Idle, Warn, Burst }
    Phase phase;
    float timer;
    Vector3 nozzle;
    Vector3 dir = Vector3.up;
    float radius = 1f;
    ParticleSystem column, mist, drip, bubbles;
    AudioSource audioSrc;
    PlayerController player;
    float launchCooldown;

    public bool Bursting { get { return phase == Phase.Burst; } }

    void Start()
    {
        FindNozzle();
        GameObject root = new GameObject("Geyser FX");
        root.transform.SetParent(transform, true);
        root.transform.position = nozzle;
        root.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
        Material m = new Material(Shader.Find("Sprites/Default")) { mainTexture = SeaMine.SoftDot() };

        float v = Mathf.Sqrt(2f * 9.81f * columnHeight);
        column = Make("Column", root.transform, m, new Color(0.85f, 0.95f, 1f, 0.85f), 0.6f * radius, 1.3f * radius, v * 0.9f, v, 2f * v / 9.81f * 0.9f, 1f, 260f, 4f, radius * 0.55f);
        mist = Make("Mist", root.transform, m, new Color(1f, 1f, 1f, 0.35f), 1.5f * radius, 3f * radius, v * 0.5f, v * 0.75f, 2.2f, 0.45f, 40f, 18f, radius * 0.6f);
        drip = Make("Drip", root.transform, m, new Color(0.8f, 0.92f, 1f, 0.7f), 0.2f, 0.45f, 1f, 2.5f, 0.9f, 1f, 10f, 25f, radius * 0.4f);
        bubbles = Make("Bubbles", root.transform, m, new Color(0.9f, 0.97f, 1f, 0.8f), 0.25f * radius, 0.6f * radius, 2f, 5f, 0.6f, 1f, 60f, 35f, radius * 0.6f);
        drip.Play();

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.spatialBlend = 1f;
        audioSrc.minDistance = 4f;
        audioSrc.maxDistance = 60f;
        audioSrc.rolloffMode = AudioRolloffMode.Linear;

        phase = Phase.Idle;
        timer = idleTime + startDelay;
    }

    public bool TargetPoint(out Vector3 p)
    {
        p = Vector3.zero;
        if (aimTarget != null) { p = aimTarget.position; return true; }
        if (!aimAtLighthouse) return false;
        LighthouseTower lt = FindObjectOfType<LighthouseTower>();
        if (lt == null) return false;
        p = lt.ImpactPoint(transform.position);
        return true;
    }

    Vector3 Aim(Vector3 from)
    {
        Vector3 tp;
        if (TargetPoint(out tp))
        {
            Vector3 flat = new Vector3(tp.x - from.x, 0f, tp.z - from.z);
            float tilt = flat.magnitude / (1.4f * Mathf.Max(1f, launchHeight));
            if (flat.sqrMagnitude < 0.01f) return Vector3.up;
            return (flat.normalized * tilt + Vector3.up).normalized;
        }
        Vector3 d = followObjectTilt ? transform.up : Vector3.up;
        d = Quaternion.Euler(aimAngles) * d;
        if (d.y < 0.15f) d.y = 0.15f;
        return d.normalized;
    }

    public void Compute(out Vector3 n, out float r, out Vector3 d)
    {
        Renderer[] rs = GetComponentsInChildren<Renderer>();
        foreach (Renderer x in rs) if (x is ParticleSystemRenderer) { rs = System.Array.FindAll(rs, y => !(y is ParticleSystemRenderer)); break; }
        Vector3 roughTop = transform.position;
        if (rs.Length > 0)
        {
            Bounds rb = rs[0].bounds;
            foreach (Renderer x in rs) rb.Encapsulate(x.bounds);
            roughTop = new Vector3(rb.center.x, rb.max.y, rb.center.z);
        }
        d = Aim(roughTop);
        if (rs.Length == 0)
        {
            n = transform.position + nozzleOffset;
            r = radiusOverride > 0f ? radiusOverride : 1.2f;
            return;
        }
        Bounds b = rs[0].bounds;
        foreach (Renderer x in rs) b.Encapsulate(x.bounds);
        float reach = Mathf.Abs(d.x) * b.extents.x + Mathf.Abs(d.y) * b.extents.y + Mathf.Abs(d.z) * b.extents.z;
        n = b.center + d * reach + nozzleOffset;
        Vector3 e = b.extents;
        float across = Mathf.Min(e.x * (1f - Mathf.Abs(d.x)) + e.z * Mathf.Abs(d.x), e.z * (1f - Mathf.Abs(d.z)) + e.x * Mathf.Abs(d.z));
        r = radiusOverride > 0f ? radiusOverride : Mathf.Max(0.5f, across * radiusScale);
    }

    void FindNozzle()
    {
        Compute(out nozzle, out radius, out dir);
    }

    ParticleSystem Make(string name, Transform parent, Material mat, Color col, float size0, float size1, float speed0, float speed1, float life, float gravity, float rate, float angle, float shapeRadius)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.8f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed0, speed1);
        main.startSize = new ParticleSystem.MinMaxCurve(size0, size1);
        main.startColor = col;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 1200;
        main.playOnAwake = false;
        var e = ps.emission;
        e.rateOverTime = rate;
        var s = ps.shape;
        s.shapeType = ParticleSystemShapeType.Cone;
        s.angle = angle;
        s.radius = shapeRadius;
        s.rotation = new Vector3(-90f, 0f, 0f);
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.8f));
        var c = ps.colorOverLifetime;
        c.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
        c.color = gr;
        g.GetComponent<ParticleSystemRenderer>().material = mat;
        return ps;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        timer -= dt;
        launchCooldown -= dt;
        switch (phase)
        {
            case Phase.Idle:
                if (timer <= 0f)
                {
                    phase = Phase.Warn;
                    timer = warnTime;
                    bubbles.Play();
                    Play("geyser_rumble", 0.7f);
                }
                break;
            case Phase.Warn:
                if (timer <= 0f)
                {
                    phase = Phase.Burst;
                    timer = burstTime;
                    bubbles.Stop();
                    drip.Stop();
                    column.Play();
                    mist.Play();
                    Play("geyser_burst", 1f);
                }
                break;
            case Phase.Burst:
                TryLaunch();
                if (timer <= 0f)
                {
                    phase = Phase.Idle;
                    timer = idleTime;
                    column.Stop();
                    mist.Stop();
                    drip.Play();
                }
                break;
        }
    }

    void TryLaunch()
    {
        if (launchCooldown > 0f) return;
        if (player == null) player = FindObjectOfType<PlayerController>();
        if (player == null || !player.Active) return;
        Vector3 p = player.transform.position;
        if (player.Body != null) p.y = player.Body.bounds.min.y + 0.3f;
        Vector3 rel = p - nozzle;
        float along = Vector3.Dot(rel, dir);
        float perp = (rel - dir * along).magnitude;
        if (perp > radius + 0.4f) return;
        if (along < -catchDepth || along > catchAbove) return;
        Vector3 tp;
        if (smoothFlight && TargetPoint(out tp))
        {
            launchCooldown = 999f;
            StartCoroutine(Fly(tp));
            Play("geyser_burst", 0.6f);
            return;
        }
        Vector3 flat = new Vector3(dir.x, 0f, dir.z);
        float tilt = flat.magnitude / Mathf.Max(0.2f, dir.y);
        if (flat.sqrMagnitude > 0.0001f && tilt > 0.03f)
        {
            float reachDist = launchHeight * tilt * 1.4f;
            player.Knockback(flat.normalized * Mathf.Sqrt(2f * player.knockbackDrag * reachDist), launchHeight);
        }
        else player.Launch(launchHeight);
        launchCooldown = 0.6f;
        Play("geyser_burst", 0.6f);
    }

    System.Collections.IEnumerator Fly(Vector3 target)
    {
        PlayerController pc = player;
        CharacterController cc = pc.Body;
        Animator anim = pc.GetComponentInChildren<Animator>();
        pc.enabled = false;
        if (cc != null) cc.enabled = false;
        Vector3 p0 = pc.transform.position;
        float feetOff = cc != null ? p0.y - cc.bounds.min.y : 0f;
        Vector3 p1 = target + Vector3.up * (feetOff + 0.05f);
        float g = Mathf.Max(5f, flightGravity);
        float apex = Mathf.Max(p0.y + launchHeight, p1.y + apexAbove);
        float tUp = Mathf.Sqrt(2f * (apex - p0.y) / g);
        float tDown = Mathf.Sqrt(2f * Mathf.Max(0.01f, apex - p1.y) / g);
        float T = tUp + tDown;
        float vUp = g * tUp;
        Vector3 flat = new Vector3(p1.x - p0.x, 0f, p1.z - p0.z);
        Quaternion face = flat.sqrMagnitude > 0.01f ? Quaternion.LookRotation(flat.normalized) : pc.transform.rotation;
        if (anim != null)
        {
            anim.SetBool("IsGrounded", false);
            anim.SetBool("IsMoving", false);
            anim.SetTrigger("JumpRequested");
        }
        ParticleSystem trail = Make("Flight Spray", pc.transform, column.GetComponent<ParticleSystemRenderer>().sharedMaterial, new Color(0.85f, 0.95f, 1f, 0.7f), 0.3f, 0.8f, 0.5f, 2f, 0.8f, 0.6f, 80f, 30f, 0.3f);
        trail.transform.localPosition = Vector3.zero;
        trail.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
        trail.Play();
        float t = 0f;
        float radiusCast = cc != null ? cc.radius * 0.9f : 0.4f;
        float centerUp = cc != null ? cc.center.y : 0.9f;
        Vector3 bounce = Vector3.zero;
        bool hit = false;
        Vector3 last = p0;
        while (t < T * 1.6f)
        {
            t += Time.deltaTime;
            float y = t < tUp ? p0.y + vUp * t - 0.5f * g * t * t : apex - 0.5f * g * (t - tUp) * (t - tUp);
            Vector3 h = Vector3.LerpUnclamped(new Vector3(p0.x, 0f, p0.z), new Vector3(p1.x, 0f, p1.z), t / T);
            Vector3 next = new Vector3(h.x, y, h.z);
            if (t > 0.5f)
            {
                Vector3 a = last + Vector3.up * centerUp, b = next + Vector3.up * centerUp;
                Vector3 step = b - a;
                RaycastHit rh;
                if (step.sqrMagnitude > 1e-6f && Physics.SphereCast(a, radiusCast, step.normalized, out rh, step.magnitude, ~0, QueryTriggerInteraction.Ignore) && !rh.collider.transform.IsChildOf(pc.transform))
                {
                    Vector3 nrm = rh.normal;
                    next = a + step.normalized * Mathf.Max(0f, rh.distance - 0.05f) - Vector3.up * centerUp + nrm * 0.15f;
                    bounce = new Vector3(nrm.x, 0f, nrm.z) * 3f;
                    hit = true;
                }
            }
            pc.transform.position = next;
            last = next;
            pc.transform.rotation = Quaternion.Slerp(pc.transform.rotation, face, Time.deltaTime * 6f);
            if (hit) break;
            if (t > T - 0.35f && trail.isEmitting) trail.Stop();
            yield return null;
        }
        if (trail.isEmitting) trail.Stop();
        if (hit) Play("hull_crash", 0.5f);
        pc.transform.rotation = face;
        Physics.SyncTransforms();
        if (cc != null) cc.enabled = true;
        pc.enabled = true;
        pc.Stun(0.25f);
        if (hit && bounce.sqrMagnitude > 0.01f) pc.Knockback(bounce, 0f);
        if (anim != null) anim.SetBool("IsGrounded", true);
        Destroy(trail.gameObject, 1.5f);
        launchCooldown = 1f;
    }

    void Play(string clip, float vol)
    {
        AudioClip c = SoundBank.Load(clip);
        if (c != null && audioSrc != null) audioSrc.PlayOneShot(c, vol);
    }

    void OnDrawGizmosSelected()
    {
        Vector3 n, d;
        float r;
        if (Application.isPlaying) { n = nozzle; r = radius; d = dir; }
        else Compute(out n, out r, out d);
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.9f);
        Gizmos.matrix = Matrix4x4.TRS(n, Quaternion.FromToRotation(Vector3.up, d), Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(r * 2f, 0.05f, r * 2f));
        Gizmos.matrix = Matrix4x4.identity;
        Vector3 flat = new Vector3(d.x, 0f, d.z);
        float tilt = flat.magnitude / Mathf.Max(0.2f, d.y);
        Vector3 top = n + Vector3.up * launchHeight + (flat.sqrMagnitude > 0.0001f ? flat.normalized * launchHeight * tilt : Vector3.zero);
        Gizmos.DrawLine(n, top);
        Gizmos.DrawWireSphere(top, 0.6f);
        Vector3 tp;
        if (TargetPoint(out tp))
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            Gizmos.DrawLine(top, tp);
            Gizmos.DrawWireSphere(tp, 1.5f);
        }
    }
}
