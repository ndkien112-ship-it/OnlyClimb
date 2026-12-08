using System.Collections.Generic;
using UnityEngine;

public class BombMortar : MonoBehaviour
{
    public enum HitMode { Knockback, Kill }

    [Header("Bomb")]
    public GameObject bombModel;
    public float bombSize = 0f;
    public int maxBombs = 3;

    [Header("Targeting")]
    public float range = 28f;
    public float minRange = 3f;
    public float fireInterval = 3.5f;
    public bool randomOffset = true;
    public float lead = 0.6f;
    public float spread = 1.2f;
    public float minFlightTime = 1.1f;
    public float maxFlightTime = 2f;
    public float gravity = 20f;

    [Header("Pipe")]
    public float chargeTime = 0.55f;
    public float bulge = 0.3f;
    public float popTime = 0.12f;
    public float recoverTime = 0.45f;

    [Header("Fuse")]
    public float fuseTime = 2.5f;
    public float bounce = 0.3f;
    public float rollFriction = 4f;
    public bool showBlastRing = true;

    [Header("Explosion")]
    public HitMode hitMode = HitMode.Knockback;
    public float blastRadius = 4f;
    public float pushForce = 15f;
    public float pushUp = 2.2f;
    public float stunTime = 1f;

    [Header("Sound")]
    public AudioClip fireClip;
    public AudioClip landClip;
    public AudioClip beepClip;
    public AudioClip boomClip;
    [Range(0f, 1f)] public float volume = 0.9f;

    [Header("Stop With Crossbows")]
    public bool stopWithCrossbows = true;
    public float crossbowLinkRange = 70f;
    public CrossbowTurret[] linkedCrossbows;

    static AudioClip thoomp, thud, beep, boom;
    static Material addMat, alphaMat;

    class Bomb
    {
        public Transform shell;
        public Transform spin;
        public Vector3 vel;
        public float radius;
        public bool landed;
        public float fuse;
        public float life;
        public float beepTimer;
        public Vector3 spinAxis;
        public Vector3 baseScale;
        public Renderer[] rends;
        public LineRenderer ring;
        public ParticleSystem spark;
        public AudioSource audio;
    }

    enum Phase { Idle, Charge, Pop, Recover }
    Phase phase = Phase.Idle;
    float phaseTime;
    float cooldown;
    Vector3 restScale;
    Vector3 muzzleLocal;
    float pipeRadius;
    PlayerController player;
    Vector3 lastPlayerPos;
    Vector3 playerVel;
    AudioSource audioSrc;
    ParticleSystem smoke;
    MaterialPropertyBlock mpb;
    readonly List<Bomb> bombs = new List<Bomb>();
    readonly HashSet<Collider> ownCols = new HashSet<Collider>();

    void Awake()
    {
        restScale = transform.localScale;
        mpb = new MaterialPropertyBlock();

        if (bombModel == null)
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t != transform && t.name.ToLower().Contains("bomb")) { bombModel = t.gameObject; break; }
        if (bombModel != null && bombModel.scene.IsValid()) bombModel.SetActive(false);

        Bounds b = new Bounds();
        bool first = true;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            if (bombModel != null && mf.transform.IsChildOf(bombModel.transform)) continue;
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
        if (first) b = new Bounds(Vector3.up * 0.5f, Vector3.one);
        muzzleLocal = new Vector3(b.center.x, b.max.y, b.center.z);
        pipeRadius = Mathf.Max(b.extents.x, b.extents.z);

        foreach (Collider c in GetComponentsInChildren<Collider>()) ownCols.Add(c);

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 1f;
        audioSrc.minDistance = 5f;
        audioSrc.maxDistance = 60f;
        TrapAudio.Setup(audioSrc);
        audioSrc.rolloffMode = AudioRolloffMode.Linear;

        if (thoomp == null) thoomp = MakeThoomp();
        if (thud == null) thud = MakeThud();
        if (beep == null) beep = MakeBeep();
        if (boom == null) boom = MakeBoom();

        smoke = MakeParticles("MortarSmoke", transform.parent, false);
        if (linkedCrossbows == null || linkedCrossbows.Length == 0)
        {
            List<CrossbowTurret> near = new List<CrossbowTurret>();
            foreach (CrossbowTurret c in FindObjectsOfType<CrossbowTurret>())
                if (Vector3.Distance(c.transform.position, transform.position) <= crossbowLinkRange) near.Add(c);
            linkedCrossbows = near.ToArray();
        }
        cooldown = randomOffset ? Random.Range(0.5f, fireInterval) : 0.5f;
    }

    void OnDestroy()
    {
        foreach (Bomb bm in bombs)
            if (bm.shell != null) Destroy(bm.shell.gameObject);
    }

    Vector3 Muzzle()
    {
        return transform.TransformPoint(muzzleLocal);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        TrackPlayer(dt);
        UpdatePipe(dt);
        for (int i = bombs.Count - 1; i >= 0; i--) UpdateBomb(bombs[i], i, dt);
    }

    void TrackPlayer(float dt)
    {
        if (player == null)
        {
            player = FindObjectOfType<PlayerController>();
            if (player != null) lastPlayerPos = player.transform.position;
            return;
        }
        Vector3 p = player.transform.position;
        if (dt > 0f)
        {
            Vector3 v = (p - lastPlayerPos) / dt;
            v.y = 0f;
            if (v.sqrMagnitude > 400f) v = Vector3.zero;
            playerVel = Vector3.Lerp(playerVel, v, 1f - Mathf.Exp(-dt * 6f));
        }
        lastPlayerPos = p;
    }

    bool CanShoot()
    {
        if (player == null || !player.Active || bombModel == null) return false;
        if (CrossbowsDone()) return false;
        if (bombs.Count >= maxBombs) return false;
        Vector3 d = player.transform.position - transform.position;
        float dist = d.magnitude;
        return dist <= range && new Vector2(d.x, d.z).magnitude >= minRange;
    }

    bool CrossbowsDone()
    {
        if (!stopWithCrossbows || linkedCrossbows == null) return false;
        int alive = 0;
        foreach (CrossbowTurret c in linkedCrossbows)
        {
            if (c == null || !c.isActiveAndEnabled) continue;
            alive++;
            if (!c.Passed) return false;
        }
        return alive > 0;
    }

    void UpdatePipe(float dt)
    {
        phaseTime += dt;
        Vector3 s = Vector3.one;

        switch (phase)
        {
            case Phase.Idle:
                cooldown -= dt;
                if (cooldown <= 0f && CanShoot()) Enter(Phase.Charge);
                break;

            case Phase.Charge:
            {
                float k = Mathf.Clamp01(phaseTime / chargeTime);
                float e = k * k;
                float shake = Mathf.Sin(phaseTime * 60f) * 0.03f * k;
                s = new Vector3(1f + bulge * e + shake, 1f - bulge * 0.45f * e, 1f + bulge * e - shake);
                if (k >= 1f)
                {
                    Fire();
                    Enter(Phase.Pop);
                }
                break;
            }

            case Phase.Pop:
            {
                float k = Mathf.Clamp01(phaseTime / popTime);
                float w = Mathf.Lerp(1f + bulge, 1f - bulge * 0.35f, k);
                float h = Mathf.Lerp(1f - bulge * 0.45f, 1f + bulge * 0.6f, k);
                s = new Vector3(w, h, w);
                if (k >= 1f) Enter(Phase.Recover);
                break;
            }

            case Phase.Recover:
            {
                float k = Mathf.Clamp01(phaseTime / recoverTime);
                float wob = Mathf.Sin(k * Mathf.PI * 3f) * (1f - k);
                s = new Vector3(1f - bulge * 0.35f * wob, 1f + bulge * 0.6f * wob, 1f - bulge * 0.35f * wob);
                if (k >= 1f)
                {
                    Enter(Phase.Idle);
                    cooldown = fireInterval;
                }
                break;
            }
        }

        transform.localScale = Vector3.Scale(restScale, s);
    }

    void Enter(Phase p)
    {
        phase = p;
        phaseTime = 0f;
    }

    void Fire()
    {
        if (!CanShoot()) return;

        Vector3 from = Muzzle();
        Vector3 target = player.transform.position;
        float dist = Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(target.x, 0f, target.z));
        float t = Mathf.Lerp(minFlightTime, maxFlightTime, Mathf.InverseLerp(minRange, range, dist));
        target += playerVel * t * lead;
        Vector2 rnd = Random.insideUnitCircle * spread;
        target += new Vector3(rnd.x, 0f, rnd.y);
        target = GroundAt(target);

        Bomb bm = SpawnBomb(from);
        if (bm == null) return;
        target.y += bm.radius;
        Vector3 d = target - from;
        bm.vel = (d - 0.5f * Vector3.down * gravity * t * t) / t;
        bombs.Add(bm);

        Play(audioSrc, fireClip != null ? fireClip : thoomp, 1f, Random.Range(0.9f, 1.05f));
        if (smoke != null)
        {
            smoke.transform.position = from;
            ParticleSystem.MainModule m = smoke.main;
            m.startColor = new Color(0.85f, 0.85f, 0.88f, 0.75f);
            ParticleSystem.ShapeModule sh = smoke.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 25f;
            sh.radius = Mathf.Max(0.2f, pipeRadius * Mathf.Abs(transform.lossyScale.x) * 0.6f);
            sh.rotation = new Vector3(-90f, 0f, 0f);
            smoke.Emit(22);
        }
    }

    Vector3 GroundAt(Vector3 p)
    {
        RaycastHit[] hits = Physics.RaycastAll(p + Vector3.up * 4f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 g = p;
        foreach (RaycastHit h in hits)
        {
            if (Ignore(h.collider)) continue;
            if (h.distance < best) { best = h.distance; g = h.point; }
        }
        return g;
    }

    bool Ignore(Collider c)
    {
        if (ownCols.Contains(c)) return true;
        if (c.GetComponentInParent<ITrapTarget>() != null) return true;
        foreach (Bomb bm in bombs)
            if (bm.shell != null && c.transform.IsChildOf(bm.shell)) return true;
        return false;
    }

    Bomb SpawnBomb(Vector3 at)
    {
        GameObject shell = new GameObject("MortarBomb");
        shell.transform.position = at;
        GameObject spin = new GameObject("Spin");
        spin.transform.SetParent(shell.transform, false);

        GameObject model = Instantiate(bombModel);
        model.SetActive(true);
        foreach (Collider c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (Rigidbody rb in model.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        foreach (Animator an in model.GetComponentsInChildren<Animator>()) an.enabled = false;

        Bounds wb = new Bounds();
        bool first = true;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (first) { wb = r.bounds; first = false; }
            else wb.Encapsulate(r.bounds);
        }
        float size = first ? 1f : Mathf.Max(wb.size.x, Mathf.Max(wb.size.y, wb.size.z));
        if (bombSize > 0f && size > 0.0001f) model.transform.localScale *= bombSize / size;
        if (bombSize > 0f) size = bombSize;

        Vector3 offset = first ? Vector3.zero : model.transform.position - wb.center;
        if (bombSize > 0f && !first) offset *= bombSize / Mathf.Max(0.0001f, Mathf.Max(wb.size.x, Mathf.Max(wb.size.y, wb.size.z)));
        model.transform.SetParent(spin.transform, true);
        model.transform.localPosition = offset;

        Bomb bm = new Bomb();
        bm.shell = shell.transform;
        bm.spin = spin.transform;
        bm.radius = size * 0.5f;
        bm.fuse = fuseTime;
        bm.spinAxis = Random.onUnitSphere;
        bm.baseScale = Vector3.one;
        bm.rends = model.GetComponentsInChildren<Renderer>();

        bm.audio = shell.AddComponent<AudioSource>();
        bm.audio.playOnAwake = false;
        bm.audio.spatialBlend = 1f;
        bm.audio.minDistance = 3f;
        bm.audio.maxDistance = 40f;
        TrapAudio.Setup(bm.audio);
        bm.audio.rolloffMode = AudioRolloffMode.Linear;

        bm.spark = MakeParticles("Fuse", shell.transform, true);
        bm.spark.transform.localPosition = Vector3.up * bm.radius;
        ParticleSystem.MainModule sm = bm.spark.main;
        sm.loop = true;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3f);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.4f), new Color(1f, 0.45f, 0.1f));
        sm.gravityModifier = 0.6f;
        ParticleSystem.EmissionModule em = bm.spark.emission;
        em.rateOverTime = 40f;
        ParticleSystem.ShapeModule ss = bm.spark.shape;
        ss.shapeType = ParticleSystemShapeType.Sphere;
        ss.radius = 0.05f;
        bm.spark.Play();

        if (showBlastRing)
        {
            GameObject rg = new GameObject("BlastRing");
            bm.ring = rg.AddComponent<LineRenderer>();
            bm.ring.loop = true;
            bm.ring.useWorldSpace = true;
            bm.ring.positionCount = 48;
            bm.ring.widthMultiplier = 0.12f;
            bm.ring.sharedMaterial = GetMaterial(true);
            bm.ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bm.ring.enabled = false;
        }
        return bm;
    }

    void UpdateBomb(Bomb bm, int index, float dt)
    {
        if (bm.shell == null) { bombs.RemoveAt(index); return; }
        bm.life += dt;

        Vector3 p = bm.shell.position;
        if (!bm.landed)
        {
            bm.vel += Vector3.down * gravity * dt;
            Vector3 step = bm.vel * dt;
            RaycastHit hit;
            if (Cast(p, step, bm.radius, out hit))
            {
                p += step.normalized * Mathf.Max(0f, hit.distance - 0.01f);
                Vector3 n = hit.normal;
                Vector3 vn = Vector3.Project(bm.vel, n);
                Vector3 vt = bm.vel - vn;
                Play(bm.audio, landClip != null ? landClip : thud, Mathf.Clamp01(vn.magnitude / 12f), Random.Range(0.9f, 1.1f));
                bm.vel = vt * 0.6f - vn * bounce;
                if (n.y > 0.5f && bm.vel.y < 2.5f)
                {
                    bm.landed = true;
                    bm.vel.y = 0f;
                    if (bm.ring != null) bm.ring.enabled = true;
                }
            }
            else p += step;
            bm.spin.Rotate(bm.spinAxis, 360f * dt, Space.World);
            if (bm.life > 8f) { Explode(bm, index); return; }
        }
        else
        {
            Vector3 flat = new Vector3(bm.vel.x, 0f, bm.vel.z);
            flat = Vector3.MoveTowards(flat, Vector3.zero, rollFriction * dt);
            bm.vel = flat;
            Vector3 step = flat * dt;
            RaycastHit hit;
            if (step.sqrMagnitude > 0f && Cast(p, step, bm.radius, out hit)) bm.vel = Vector3.Reflect(bm.vel, hit.normal) * 0.4f;
            else p += step;

            Vector3 g = GroundAt(p);
            if (g.y < p.y - bm.radius - 0.5f)
            {
                bm.landed = false;
                if (bm.ring != null) bm.ring.enabled = false;
            }
            else p.y = Mathf.Lerp(p.y, g.y + bm.radius, 1f - Mathf.Exp(-dt * 20f));

            if (flat.sqrMagnitude > 0.01f)
            {
                Vector3 ax = Vector3.Cross(Vector3.up, flat.normalized);
                bm.spin.Rotate(ax, flat.magnitude / Mathf.Max(0.05f, bm.radius) * Mathf.Rad2Deg * dt, Space.World);
            }

            bm.fuse -= dt;
            if (hitMode == HitMode.Kill) TrapDanger.Mark(new Bounds(p, Vector3.one * blastRadius * 2f));
            float k = 1f - Mathf.Clamp01(bm.fuse / Mathf.Max(0.01f, fuseTime));
            float rate = Mathf.Lerp(0.5f, 0.07f, k);
            bm.beepTimer -= dt;
            if (bm.beepTimer <= 0f)
            {
                bm.beepTimer = rate;
                Play(bm.audio, beepClip != null ? beepClip : beep, 0.55f, 1f + k * 0.4f);
            }
            float flash = Mathf.Clamp01(1f - (bm.beepTimer / rate) * 2.5f);
            Tint(bm, flash * (0.4f + 0.6f * k));
            float puff = 1f + flash * 0.12f * (0.5f + k) + k * 0.15f;
            bm.spin.localScale = bm.baseScale * puff;

            if (bm.ring != null) DrawRing(bm, p, k, flash);
            if (bm.fuse <= 0f) { bm.shell.position = p; Explode(bm, index); return; }
        }
        bm.shell.position = p;
    }

    bool Cast(Vector3 p, Vector3 step, float r, out RaycastHit best)
    {
        best = new RaycastHit();
        float len = step.magnitude;
        if (len < 0.0001f) return false;
        RaycastHit[] hits = Physics.SphereCastAll(p, r * 0.9f, step / len, len, ~0, QueryTriggerInteraction.Ignore);
        float min = float.MaxValue;
        bool found = false;
        foreach (RaycastHit h in hits)
        {
            if (Ignore(h.collider) || h.distance <= 0f) continue;
            if (h.distance < min) { min = h.distance; best = h; found = true; }
        }
        return found;
    }

    void Tint(Bomb bm, float amount)
    {
        Color c = Color.Lerp(Color.white, new Color(1f, 0.15f, 0.1f), amount);
        Color e = new Color(1f, 0.1f, 0.05f) * amount * 2f;
        foreach (Renderer r in bm.rends)
        {
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_Color", c);
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_EmissionColor", e);
            r.SetPropertyBlock(mpb);
        }
    }

    void DrawRing(Bomb bm, Vector3 center, float k, float flash)
    {
        float r = blastRadius * Mathf.Lerp(0.7f, 1f, Mathf.Sqrt(k));
        float y = center.y - bm.radius + 0.06f;
        for (int i = 0; i < bm.ring.positionCount; i++)
        {
            float a = i / (float)bm.ring.positionCount * Mathf.PI * 2f;
            bm.ring.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * r, y, center.z + Mathf.Sin(a) * r));
        }
        Color col = new Color(1f, 0.2f, 0.1f, 0.35f + 0.5f * Mathf.Max(k, flash));
        bm.ring.startColor = col;
        bm.ring.endColor = col;
        bm.ring.widthMultiplier = 0.08f + 0.1f * flash;
    }

    void Explode(Bomb bm, int index)
    {
        Vector3 c = bm.shell.position;
        bombs.RemoveAt(index);
        if (bm.ring != null) Destroy(bm.ring.gameObject);
        Destroy(bm.shell.gameObject);

        TrapAudio.PlayAt(boomClip != null ? boomClip : boom, c, volume);
        SpawnExplosion(c);
        CameraFX.Explosion(c, blastRadius);

        foreach (ITrapTarget t in TrapTargets.Snapshot())
        {
            if (!t.Active || t.Body == null) continue;
            Transform bt = t.Body.transform;
            Vector3 bc = bt.TransformPoint(t.Body.center);
            float br = t.Body.radius * Mathf.Max(Mathf.Abs(bt.lossyScale.x), Mathf.Abs(bt.lossyScale.z));
            float half = Mathf.Max(0f, t.Body.height * Mathf.Abs(bt.lossyScale.y) * 0.5f - br);
            Vector3 a = bc + bt.up * half, b = bc - bt.up * half;
            Vector3 ab = b - a;
            float s = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector3.Dot(c - a, ab) / ab.sqrMagnitude) : 0f;
            Vector3 near = a + ab * s;
            float dist = Vector3.Distance(near, c) - br;
            if (dist > blastRadius) continue;

            if (hitMode == HitMode.Kill)
            {
                t.Kill();
                continue;
            }
            float fall = Mathf.Lerp(1f, 0.45f, Mathf.Clamp01(dist / blastRadius));
            Vector3 away = bt.position - c;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere;
            away.y = 0f;
            if (stunTime > 0f) t.Stun(stunTime * fall);
            t.Knockback(away.normalized * pushForce * fall, pushUp * fall);
        }
    }

    void SpawnExplosion(Vector3 c)
    {
        GameObject root = new GameObject("BombExplosion");
        root.transform.position = c;

        ParticleSystem fire = MakeParticles("Fire", root.transform, true);
        ParticleSystem.MainModule fm = fire.main;
        fm.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        fm.startSpeed = new ParticleSystem.MinMaxCurve(3f, blastRadius * 2.2f);
        fm.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
        fm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.35f, 0.05f));
        fm.gravityModifier = -0.2f;
        ParticleSystem.ShapeModule fs = fire.shape;
        fs.shapeType = ParticleSystemShapeType.Sphere;
        fs.radius = 0.4f;
        fire.Emit(45);

        ParticleSystem sm = MakeParticles("Smoke", root.transform, false);
        ParticleSystem.MainModule smm = sm.main;
        smm.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2f);
        smm.startSpeed = new ParticleSystem.MinMaxCurve(1f, blastRadius);
        smm.startSize = new ParticleSystem.MinMaxCurve(1f, 2.4f);
        smm.startColor = new Color(0.25f, 0.24f, 0.24f, 0.75f);
        smm.gravityModifier = -0.12f;
        ParticleSystem.ShapeModule ss = sm.shape;
        ss.shapeType = ParticleSystemShapeType.Hemisphere;
        ss.radius = 0.6f;
        sm.Emit(30);

        ParticleSystem sp = MakeParticles("Sparks", root.transform, true);
        ParticleSystem.MainModule spm = sp.main;
        spm.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        spm.startSpeed = new ParticleSystem.MinMaxCurve(6f, 14f);
        spm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        spm.startColor = new Color(1f, 0.8f, 0.4f);
        spm.gravityModifier = 1.5f;
        ParticleSystem.ShapeModule sps = sp.shape;
        sps.shapeType = ParticleSystemShapeType.Hemisphere;
        sps.radius = 0.3f;
        sp.Emit(40);

        GameObject lg = new GameObject("Flash");
        lg.transform.SetParent(root.transform, false);
        lg.transform.localPosition = Vector3.up * 0.5f;
        Light l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.6f, 0.25f);
        l.range = blastRadius * 3f;
        l.intensity = 6f;
        root.AddComponent<BombFlashFade>().flashLight = l;

        Destroy(root, 2.5f);
    }

    ParticleSystem MakeParticles(string name, Transform parent, bool additive)
    {
        GameObject g = new GameObject(name);
        if (parent != null) g.transform.SetParent(parent, false);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule m = ps.main;
        m.playOnAwake = false;
        m.loop = false;
        m.duration = 1f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.scalingMode = ParticleSystemScalingMode.Local;
        m.maxParticles = 150;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;

        ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, additive ? AnimationCurve.Linear(0f, 1f, 1f, 0.2f) : AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;

        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetMaterial(additive);
        return ps;
    }

    static Material GetMaterial(bool additive)
    {
        if (additive && addMat != null) return addMat;
        if (!additive && alphaMat != null) return alphaMat;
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
        Material m = new Material(sh);
        m.mainTexture = tex;
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", 5f);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", additive ? 1f : 10f);
        if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", additive ? 1.6f : 1f);
        if (additive) addMat = m; else alphaMat = m;
        return m;
    }

    void Play(AudioSource src, AudioClip clip, float vol, float pitch)
    {
        if (src == null || clip == null) return;
        src.pitch = pitch;
        TrapAudio.OneShot(src, clip, vol * volume);
    }

    static AudioClip MakeThoomp()
    {
        AudioClip clip = SoundBank.Load("mortar_thoomp");
        return clip != null ? clip : BombSounds.MortarThoomp();
    }

    static AudioClip MakeThud()
    {
        AudioClip clip = SoundBank.Load("mortar_thud");
        return clip != null ? clip : BombSounds.MortarThud();
    }

    static AudioClip MakeBeep()
    {
        AudioClip clip = SoundBank.Load("bomb_beep");
        return clip != null ? clip : BombSounds.BombBeep();
    }

    static AudioClip MakeBoom()
    {
        AudioClip clip = SoundBank.Load("bomb_boom");
        return clip != null ? clip : BombSounds.BombBoom();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, range);
    }
}

public class BombFlashFade : MonoBehaviour
{
    public Light flashLight;
    float t;

    void Update()
    {
        if (flashLight == null) return;
        t += Time.deltaTime;
        flashLight.intensity = Mathf.Lerp(6f, 0f, t / 0.35f);
        if (t > 0.35f) flashLight.enabled = false;
    }
}
