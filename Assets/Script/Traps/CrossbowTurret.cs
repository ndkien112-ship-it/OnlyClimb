using System.Collections.Generic;
using UnityEngine;

public class CrossbowTurret : MonoBehaviour
{
    public enum Difficulty { Easy, Normal, Hard, Custom, Insane }

    [Header("Difficulty")]
    public Difficulty difficulty = Difficulty.Hard;
    [Range(0f, 1f)] public float leadFactor = 0.85f;

    [Header("Aim")]
    public float attackRange = 60f;
    public float turnSpeed = 110f;
    public float pitchLimit = 80f;
    public float aimError = 0.35f;
    [Range(0.5f, 0.95f)] public float headCut = 0.74f;
    public bool flipForward = false;

    [Header("Fire")]
    public float fireInterval = 2.6f;
    public float chargeTime = 0.9f;
    public float lockTime = 0.35f;
    public float arrowSpeed = 16f;
    public float hitPadding = 0.3f;
    public float reloadTime = 0.7f;

    [Header("Knockback")]
    public float nearDistance = 4f;
    public float maxForce = 16f;
    public float minForce = 5f;
    public float maxUp = 2.2f;
    public float minUp = 0.6f;

    [Header("Stop When Passed")]
    public float passMargin = 1f;

    [Header("Laser")]
    public Color laserColor = new Color(1f, 0.15f, 0.1f);
    public float laserWidth = 0.08f;

    [Header("Debug")]
    [SerializeField] string status = "";

    [Header("Sound")]
    public AudioClip fireClip;
    public AudioClip hitClip;
    [Range(0f, 1f)] public float volume = 0.9f;

    struct Arrow
    {
        public Transform t;
        public Vector3 vel;
        public float life;
        public bool stuck;
        public float travelled;
    }

    static AudioClip twang, thunk, tick;
    static Material laserMat;

    Transform body;
    Transform arrowRest;
    Transform pivot;
    Vector3 pivotRest;
    Vector3 restForward;
    Vector3 arrowAxis;
    Vector3 arrowTip;
    Vector3 arrowCenter;
    float headCutY;
    float headFront;
    float headTop;
    Vector3 lastPlayerPos;
    Vector3 playerVel;
    bool hasLastPos;
    Vector3 aimPoint;
    Vector3 arrowRestScale;

    float yaw, pitch;
    float timer;
    float reloadAt = -1f;
    float recoil;
    bool passed;
    public bool Passed { get { return passed; } }
    bool seenInFront;
    string blocker = "";
    bool charging;
    bool ready;

    PlayerController pc;
    CharacterController player;
    LineRenderer laser;
    AudioSource audioSrc;
    readonly List<Arrow> arrows = new List<Arrow>();
    readonly HashSet<Collider> own = new HashSet<Collider>();
    readonly RaycastHit[] hits = new RaycastHit[16];

    void Awake()
    {
        MeshFilter bodyMf = null, arrowMf = null;
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            if (mf.name.ToLower().Contains("arrow")) arrowMf = mf;
            else if (bodyMf == null || mf.sharedMesh.vertexCount > bodyMf.sharedMesh.vertexCount) bodyMf = mf;
        }

        if (bodyMf == null || !bodyMf.sharedMesh.isReadable)
        {
            Debug.LogWarning("CrossbowTurret: thieu model hoac chua bat Read/Write.", this);
            status = "Loi: thieu model hoac chua bat Read/Write";
            enabled = false;
            return;
        }

        ApplyDifficulty();

        foreach (Animator a in GetComponentsInChildren<Animator>()) a.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) own.Add(c);

        body = bodyMf.transform;
        SplitBody(bodyMf);

        if (arrowMf != null)
        {
            arrowRest = arrowMf.transform;
            arrowRest.SetParent(pivot, true);
            arrowRestScale = arrowRest.localScale;
            SetupArrowAxis(arrowMf.sharedMesh);
            SnapArrowIfMisplaced();
        }
        else
        {
            Debug.LogWarning("CrossbowTurret: khong tim thay mui ten (object ten 'arrow').", this);
        }

        timer = Random.Range(0f, fireInterval * 0.6f);
        BuildLaser();
        BuildAudio();
        ready = true;
    }

    void SplitBody(MeshFilter mf)
    {
        Mesh src = mf.sharedMesh;
        Vector3[] v = src.vertices;
        int[] tris = src.triangles;

        float minY = float.MaxValue, maxY = float.MinValue;
        foreach (Vector3 p in v)
        {
            minY = Mathf.Min(minY, p.y);
            maxY = Mathf.Max(maxY, p.y);
        }
        float cut = Mathf.Lerp(minY, maxY, headCut);
        headCutY = cut;

        List<int> baseTris = new List<int>();
        List<int> headTris = new List<int>();
        for (int t = 0; t < tris.Length; t += 3)
        {
            float cy = (v[tris[t]].y + v[tris[t + 1]].y + v[tris[t + 2]].y) / 3f;
            List<int> dst = cy > cut ? headTris : baseTris;
            dst.Add(tris[t]);
            dst.Add(tris[t + 1]);
            dst.Add(tris[t + 2]);
        }

        Vector3 pole = Vector3.zero;
        int n = 0;
        float poleLo = Mathf.Lerp(minY, maxY, headCut - 0.15f);
        foreach (Vector3 p in v)
        {
            if (p.y > poleLo && p.y < cut) { pole += p; n++; }
        }
        pole = n > 0 ? pole / n : Vector3.zero;
        pivotRest = new Vector3(pole.x, cut, pole.z);

        Vector3 top = Vector3.zero;
        int m = 0;
        float topLo = Mathf.Lerp(minY, maxY, 0.95f);
        foreach (Vector3 p in v)
        {
            if (p.y >= topLo) { top += p; m++; }
        }
        top = m > 0 ? top / m : pivotRest + Vector3.forward;
        restForward = new Vector3(top.x - pivotRest.x, 0f, top.z - pivotRest.z);
        if (restForward.sqrMagnitude < 1e-6f) restForward = Vector3.forward;
        restForward.Normalize();
        if (flipForward) restForward = -restForward;

        Vector3 lateral = Vector3.Cross(Vector3.up, restForward);
        float width = 0f;
        foreach (Vector3 p in v)
        {
            if (p.y <= cut) continue;
            width = Mathf.Max(width, Mathf.Abs(Vector3.Dot(p - pivotRest, lateral)));
        }
        headFront = 0f;
        headTop = cut;
        foreach (Vector3 p in v)
        {
            if (p.y <= cut) continue;
            Vector3 o = p - pivotRest;
            headFront = Mathf.Max(headFront, Vector3.Dot(o, restForward));
            if (Mathf.Abs(Vector3.Dot(o, lateral)) < width * 0.12f) headTop = Mathf.Max(headTop, p.y);
        }

        MeshRenderer mr = mf.GetComponent<MeshRenderer>();
        Mesh baseMesh = Copy(src, baseTris, src.name + "_Base");
        Mesh headMesh = Copy(src, headTris, src.name + "_Head");

        Part("Base", body, baseMesh, mr);

        pivot = new GameObject("HeadPivot").transform;
        pivot.SetParent(body, false);
        pivot.localPosition = pivotRest;

        Transform head = Part("Head", pivot, headMesh, mr);
        head.localPosition = -pivotRest;

        mr.enabled = false;
    }

    void SetupArrowAxis(Mesh mesh)
    {
        Bounds b = mesh.bounds;
        Vector3 e = b.extents;
        Vector3 axis = e.x >= e.y && e.x >= e.z ? Vector3.right : (e.y >= e.z ? Vector3.up : Vector3.forward);
        float half = Vector3.Dot(e, axis);

        Vector3 fw = body.TransformDirection(restForward);
        if (Vector3.Dot(arrowRest.TransformDirection(axis), fw) < 0f) axis = -axis;
        arrowAxis = axis;
        arrowTip = b.center + axis * half;
        arrowCenter = b.center;
    }

    void SnapArrowIfMisplaced()
    {
        Vector3 c = body.InverseTransformPoint(arrowRest.TransformPoint(arrowCenter));
        if (c.y > headCutY) return;

        Vector3 fw = body.TransformDirection(restForward);
        arrowRest.rotation = Quaternion.FromToRotation(arrowRest.TransformDirection(arrowAxis), fw) * arrowRest.rotation;

        float bodyScale = Mathf.Max(0.0001f, body.lossyScale.x);
        float halfLen = Vector3.Distance(arrowRest.TransformPoint(arrowTip), arrowRest.TransformPoint(arrowCenter)) / bodyScale;
        Vector3 want = new Vector3(pivotRest.x, headTop, pivotRest.z) + restForward * Mathf.Max(halfLen * 0.6f, headFront - halfLen * 1.35f);

        arrowRest.position += body.TransformPoint(want) - arrowRest.TransformPoint(arrowCenter);
    }

    void ApplyDifficulty()
    {
        switch (difficulty)
        {
            case Difficulty.Easy:
                Preset(2.6f, 0.9f, 0.35f, 16f, 110f, 0.35f, 0f);
                break;
            case Difficulty.Normal:
                Preset(2.0f, 0.7f, 0.25f, 22f, 170f, 0.15f, 0.5f);
                break;
            case Difficulty.Hard:
                Preset(1.6f, 0.55f, 0.15f, 28f, 260f, 0.05f, leadFactor);
                break;
            case Difficulty.Insane:
                Preset(1.2f, 0.45f, 0.1f, 34f, 360f, 0f, 1f);
                break;
        }
    }

    void Preset(float interval, float charge, float lockT, float speed, float turn, float error, float lead)
    {
        fireInterval = interval;
        chargeTime = charge;
        lockTime = lockT;
        arrowSpeed = speed;
        turnSpeed = turn;
        aimError = error;
        leadFactor = lead;
    }

    Vector3 Predict(Vector3 target)
    {
        if (leadFactor <= 0f) return target;
        Vector3 v = new Vector3(playerVel.x, playerVel.y * 0.3f, playerVel.z);
        Vector3 p = target;
        for (int i = 0; i < 2; i++)
        {
            float t = Vector3.Distance(MuzzlePoint(), p) / Mathf.Max(1f, arrowSpeed);
            p = target + v * t * leadFactor;
        }
        return p;
    }

    void TrackVelocity()
    {
        if (player == null || Time.deltaTime <= 0f) return;
        Vector3 p = player.transform.position;
        if (hasLastPos)
        {
            Vector3 raw = (p - lastPlayerPos) / Time.deltaTime;
            if (raw.sqrMagnitude > 2500f) raw = Vector3.zero;
            playerVel = Vector3.Lerp(playerVel, raw, Mathf.Clamp01(Time.deltaTime * 10f));
        }
        lastPlayerPos = p;
        hasLastPos = true;
    }

    static Mesh Copy(Mesh src, List<int> tris, string name)
    {
        Mesh m = new Mesh();
        m.name = name;
        m.indexFormat = src.indexFormat;
        m.vertices = src.vertices;
        m.normals = src.normals;
        if (src.uv.Length > 0) m.uv = src.uv;
        if (src.tangents.Length > 0) m.tangents = src.tangents;
        if (src.colors.Length > 0) m.colors = src.colors;
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    static Transform Part(string name, Transform parent, Mesh mesh, MeshRenderer like)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.layer = like.gameObject.layer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = like.sharedMaterials;
        r.shadowCastingMode = like.shadowCastingMode;
        r.receiveShadows = like.receiveShadows;
        return go.transform;
    }

    void Update()
    {
        if (!ready) return;

        UpdateArrows();

        if (player == null)
        {
            pc = FindObjectOfType<PlayerController>();
            if (pc != null) player = pc.GetComponent<CharacterController>();
        }

        bool active = false;
        Vector3 target = Vector3.zero;

        if (player == null) status = "Khong tim thay PlayerController";
        else if (!player.enabled) status = "Player dang chet";
        else if (passed) status = "Da vuot qua - ngung ban";

        if (player != null && player.enabled && !passed)
        {
            Vector3 fwFlat = body.TransformDirection(restForward);
            fwFlat.y = 0f;
            Vector3 toPlayer = player.transform.position - body.position;
            toPlayer.y = 0f;
            float side = Vector3.Dot(toPlayer, fwFlat.normalized);

            if (side > passMargin) seenInFront = true;

            if (seenInFront && side < -passMargin)
            {
                passed = true;
                status = "Da vuot qua - ngung ban";
            }
            else
            {
                Vector3 center = player.transform.TransformPoint(player.center);
                Vector3 head = center + player.transform.up * (player.height * 0.4f * player.transform.lossyScale.y);
                float dist = Vector3.Distance(center, pivot.position);

                if (dist > attackRange)
                {
                    status = "Ngoai tam ban (" + dist.ToString("0") + "m > " + attackRange.ToString("0") + "m)";
                }
                else if (HasSight(center))
                {
                    target = center;
                    active = true;
                }
                else if (HasSight(head))
                {
                    target = head;
                    active = true;
                }
                else
                {
                    status = "Bi che boi " + blocker + " (" + dist.ToString("0") + "m)";
                }

                if (active) status = "Dang ngam (" + dist.ToString("0") + "m)";
            }
        }

        TrackVelocity();

        bool locked = charging && timer >= fireInterval - lockTime;
        if (active && !locked)
        {
            Vector3 lead = Predict(target);
            AimAt(HasSight(lead) ? lead : target);
        }
        else if (!active) Relax();

        ApplyRotation();
        UpdateFire(active);
        UpdateReload();
    }

    bool HasSight(Vector3 target)
    {
        Vector3 from = MuzzlePoint();
        Vector3 d = target - from;
        int count = Physics.RaycastNonAlloc(from, d.normalized, hits, d.magnitude, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool isPlayer = true;
        for (int i = 0; i < count; i++)
        {
            if (own.Contains(hits[i].collider)) continue;
            ITrapTarget tt = hits[i].collider.GetComponentInParent<ITrapTarget>();
            if (tt != null && !tt.IsPlayer) continue;
            if (hits[i].distance < best)
            {
                best = hits[i].distance;
                isPlayer = hits[i].collider.GetComponentInParent<PlayerController>() != null;
                blocker = hits[i].collider.name;
            }
        }
        return isPlayer;
    }

    void AimAt(Vector3 target)
    {
        aimPoint = target;

        Vector3 cur = body.InverseTransformDirection(ArrowDir());
        Vector3 want = body.InverseTransformDirection(target - MuzzlePoint());
        Vector3 curFlat = new Vector3(cur.x, 0f, cur.z);
        Vector3 wantFlat = new Vector3(want.x, 0f, want.z);
        if (wantFlat.sqrMagnitude < 1e-4f || curFlat.sqrMagnitude < 1e-4f) return;

        float dYaw = Vector3.SignedAngle(curFlat, wantFlat, Vector3.up);
        float dPitch = Mathf.Atan2(want.y, wantFlat.magnitude) * Mathf.Rad2Deg - Mathf.Atan2(cur.y, curFlat.magnitude) * Mathf.Rad2Deg;

        float step = turnSpeed * Time.deltaTime;
        yaw = Mathf.MoveTowardsAngle(yaw, yaw + dYaw, step);
        pitch = Mathf.Clamp(Mathf.MoveTowards(pitch, pitch + dPitch, step), -pitchLimit, pitchLimit);
    }

    Vector3 ArrowDir()
    {
        if (arrowRest != null) return arrowRest.TransformDirection(arrowAxis).normalized;
        return body.TransformDirection(pivot.localRotation * restForward).normalized;
    }

    void Relax()
    {
        float step = turnSpeed * 0.5f * Time.deltaTime;
        yaw = Mathf.MoveTowardsAngle(yaw, 0f, step);
        pitch = Mathf.MoveTowardsAngle(pitch, passed ? -25f : 0f, step);
    }

    void ApplyRotation()
    {
        Vector3 right = Vector3.Cross(Vector3.up, restForward);
        pivot.localRotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(-pitch, right);

        recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 1.2f);
        Vector3 back = -(pivot.localRotation * restForward) * (recoil * recoil) * 0.25f / Mathf.Max(0.01f, body.lossyScale.x);
        pivot.localPosition = pivotRest + back;
    }

    void UpdateFire(bool active)
    {
        if (!active)
        {
            charging = false;
            timer = Mathf.Min(timer, fireInterval - chargeTime - 0.2f);
            SetLaser(0f);
            return;
        }

        timer += Time.deltaTime;
        float chargeStart = fireInterval - chargeTime;

        if (timer >= chargeStart)
        {
            if (!charging)
            {
                charging = true;
                Play(tick, 0.5f, 1f);
            }

            float k = Mathf.Clamp01((timer - chargeStart) / chargeTime);
            bool blink = timer >= fireInterval - lockTime;
            float alpha = blink ? (Mathf.Repeat(Time.time * 14f, 1f) < 0.5f ? 1f : 0.35f) : k * 0.7f;
            SetLaser(alpha);
        }
        else
        {
            SetLaser(0f);
        }

        if (timer >= fireInterval)
        {
            timer = 0f;
            charging = false;
            SetLaser(0f);
            Fire();
        }
    }

    void Fire()
    {
        if (arrowRest == null || !arrowRest.gameObject.activeSelf) return;

        Vector3 from = MuzzlePoint();
        Vector3 dir = (aimPoint + Random.insideUnitSphere * aimError - from).normalized;
        if (Vector3.Dot(dir, ArrowDir()) < 0.5f) dir = ArrowDir();

        GameObject a = Instantiate(arrowRest.gameObject, arrowRest.position, arrowRest.rotation);
        a.name = "Arrow";
        a.transform.localScale = arrowRest.lossyScale;
        a.transform.rotation = Quaternion.FromToRotation(a.transform.TransformDirection(arrowAxis), dir) * a.transform.rotation;
        a.transform.position += from - a.transform.TransformPoint(arrowTip);
        foreach (Collider c in a.GetComponentsInChildren<Collider>()) Destroy(c);

        arrows.Add(new Arrow { t = a.transform, vel = dir * arrowSpeed });

        arrowRest.gameObject.SetActive(false);
        reloadAt = Time.time + reloadTime;
        recoil = 1f;
        Play(fireClip != null ? fireClip : twang, volume, Random.Range(0.95f, 1.05f));
    }

    void UpdateReload()
    {
        if (arrowRest == null) return;

        if (reloadAt > 0f && Time.time >= reloadAt)
        {
            reloadAt = -1f;
            arrowRest.gameObject.SetActive(true);
            arrowRest.localScale = arrowRestScale * 0.2f;
        }

        if (arrowRest.gameObject.activeSelf)
            arrowRest.localScale = Vector3.MoveTowards(arrowRest.localScale, arrowRestScale, arrowRestScale.magnitude * Time.deltaTime * 4f);
    }

    void UpdateArrows()
    {
        float dt = Time.deltaTime;
        for (int i = arrows.Count - 1; i >= 0; i--)
        {
            Arrow a = arrows[i];
            if (a.t == null) { arrows.RemoveAt(i); continue; }

            a.life += dt;

            if (a.stuck)
            {
                if (a.life > 4f) { Destroy(a.t.gameObject); arrows.RemoveAt(i); continue; }
                arrows[i] = a;
                continue;
            }

            Vector3 dir = a.vel.normalized;
            float step = a.vel.magnitude * dt;
            Vector3 tip = a.t.TransformPoint(arrowTip);

            bool wall = CastArrow(tip, dir, step, out RaycastHit hit);
            float reach = wall ? hit.distance : step;

            ITrapTarget victim = null;
            foreach (ITrapTarget tt in TrapTargets.Snapshot())
            {
                if (tt.Active && TouchesPlayer(tt.Body, tip, tip + dir * reach)) { victim = tt; break; }
            }

            if (victim != null)
            {
                HitPlayer(victim, dir);
                Destroy(a.t.gameObject);
                arrows.RemoveAt(i);
                continue;
            }

            if (wall)
            {
                a.t.position += dir * Mathf.Max(0f, hit.distance + 0.15f);
                a.stuck = true;
                a.life = 0f;
                arrows[i] = a;
                continue;
            }

            a.t.position += dir * step;
            a.travelled += step;
            if (a.travelled > attackRange * 1.6f) { Destroy(a.t.gameObject); arrows.RemoveAt(i); continue; }
            arrows[i] = a;
        }
    }

    bool CastArrow(Vector3 from, Vector3 dir, float dist, out RaycastHit result)
    {
        result = default;
        int count = Physics.RaycastNonAlloc(from, dir, hits, dist, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            Collider c = hits[i].collider;
            if (own.Contains(c)) continue;
            if (c.GetComponentInParent<ITrapTarget>() != null) continue;
            if (hits[i].distance < best)
            {
                best = hits[i].distance;
                result = hits[i];
                found = true;
            }
        }
        return found;
    }

    bool TouchesPlayer(CharacterController player, Vector3 a, Vector3 b)
    {
        Transform t = player.transform;
        float sy = Mathf.Abs(t.lossyScale.y);
        float r = player.radius * Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.z));
        float half = Mathf.Max(0f, player.height * sy * 0.5f - r);
        Vector3 c = t.TransformPoint(player.center);
        Vector3 p1 = c + t.up * half;
        Vector3 p2 = c - t.up * half;
        return SegmentDistance(a, b, p1, p2) <= r + hitPadding;
    }

    static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
        float s, t;
        if (a <= 1e-6f && e <= 1e-6f) return r.magnitude;
        if (a <= 1e-6f)
        {
            s = 0f;
            t = Mathf.Clamp01(f / e);
        }
        else
        {
            float c = Vector3.Dot(d1, r);
            if (e <= 1e-6f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else
            {
                float b = Vector3.Dot(d1, d2);
                float den = a * e - b * b;
                s = den != 0f ? Mathf.Clamp01((b * f - c * e) / den) : 0f;
                t = (b * s + f) / e;
                if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
            }
        }
        return ((p1 + d1 * s) - (p2 + d2 * t)).magnitude;
    }

    void HitPlayer(ITrapTarget hitPc, Vector3 dir)
    {
        float dist = Vector3.Distance(body.position, hitPc.Body.transform.position);
        float t = Mathf.Clamp01((dist - nearDistance) / Mathf.Max(0.1f, attackRange - nearDistance));
        float force = Mathf.Lerp(maxForce, minForce, t);
        float up = Mathf.Lerp(maxUp, minUp, t);

        Vector3 push = new Vector3(dir.x, 0f, dir.z);
        if (push.sqrMagnitude < 1e-4f) push = -body.TransformDirection(restForward);
        hitPc.Knockback(push.normalized * force, up);

        TrapAudio.PlayAt(hitClip != null ? hitClip : thunk, hitPc.Body.transform.position, volume);
    }

    Vector3 MuzzlePoint()
    {
        if (arrowRest != null)
            return arrowRest.TransformPoint(arrowTip);
        return pivot.position;
    }

    void SetLaser(float alpha)
    {
        if (laser == null) return;

        if (alpha <= 0.01f || arrowRest == null || !arrowRest.gameObject.activeSelf)
        {
            laser.enabled = false;
            return;
        }

        Vector3 from = MuzzlePoint();
        Vector3 dir = arrowRest.TransformDirection(arrowAxis).normalized;
        float len = attackRange;
        int count = Physics.RaycastNonAlloc(from, dir, hits, attackRange, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (own.Contains(hits[i].collider)) continue;
            len = Mathf.Min(len, hits[i].distance);
        }

        laser.enabled = true;
        laser.SetPosition(0, from);
        laser.SetPosition(1, from + dir * len);
        Color c = laserColor;
        c.a = alpha;
        Color end = c;
        end.a = alpha * 0.25f;
        laser.startColor = c;
        laser.endColor = end;
    }

    void BuildLaser()
    {
        if (laserMat == null)
        {
            Shader sh = Resources.Load<Shader>("FireworkParticle");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            laserMat = new Material(sh);
            if (laserMat.HasProperty("_SrcBlend")) laserMat.SetFloat("_SrcBlend", 5f);
            if (laserMat.HasProperty("_DstBlend")) laserMat.SetFloat("_DstBlend", 1f);
            if (laserMat.HasProperty("_Intensity")) laserMat.SetFloat("_Intensity", 1.5f);
        }

        GameObject go = new GameObject("AimLaser");
        go.transform.SetParent(transform, false);
        laser = go.AddComponent<LineRenderer>();
        laser.useWorldSpace = true;
        laser.positionCount = 2;
        laser.startWidth = laserWidth;
        laser.endWidth = laserWidth * 0.6f;
        laser.sharedMaterial = laserMat;
        laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        laser.receiveShadows = false;
        laser.enabled = false;
    }

    void BuildAudio()
    {
        if (twang == null) twang = MakeTwang();
        if (thunk == null) thunk = MakeThunk();
        if (tick == null) tick = MakeTick();

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0.8f;
        audioSrc.minDistance = 4f;
        audioSrc.maxDistance = 45f;
        TrapAudio.Setup(audioSrc);
        audioSrc.rolloffMode = AudioRolloffMode.Linear;
    }

    void Play(AudioClip clip, float vol, float pitchValue)
    {
        if (audioSrc == null || clip == null) return;
        audioSrc.pitch = pitchValue;
        TrapAudio.OneShot(audioSrc, clip, vol);
    }

    static AudioClip MakeTwang()
    {
        AudioClip clip = SoundBank.Load("crossbow_twang");
        return clip != null ? clip : TrapSounds.CrossbowTwang();
    }

    static AudioClip MakeThunk()
    {
        AudioClip clip = SoundBank.Load("crossbow_thunk");
        return clip != null ? clip : TrapSounds.CrossbowThunk();
    }

    static AudioClip MakeTick()
    {
        AudioClip clip = SoundBank.Load("crossbow_tick");
        return clip != null ? clip : TrapSounds.CrossbowTick();
    }

    void OnDestroy()
    {
        foreach (Arrow a in arrows)
            if (a.t != null) Destroy(a.t.gameObject);
    }

    void OnDrawGizmosSelected()
    {
        if (ready && player != null)
        {
            Gizmos.color = status.StartsWith("Dang") ? Color.green : Color.red;
            Gizmos.DrawLine(MuzzlePoint(), player.transform.TransformPoint(player.center));
        }

        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
