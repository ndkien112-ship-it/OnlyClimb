using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(RowBoat))]
public class BoatRower : MonoBehaviour
{
    public static BoatRower Instance { get; private set; }

    public float maxSpeed = 6.5f;
    public float reverseSpeed = 2.4f;
    public float accel = 3.2f;
    public float drag = 1.1f;
    public float turnRate = 62f;
    public int maxHull = 3;
    public float invulnTime = 1.4f;
    public Transform goal;
    public float goalRadius = 14f;
    public Vector3 routeStart = Vector3.zero;
    public float routeWidth = 40f;
    public int deckCheckpoint = 305;
    public bool startOnDeck = false;

    RowBoat boat;
    PlayerController player;
    Animator anim;
    BoxCollider probe;
    readonly List<Transform> oars = new List<Transform>();
    AudioSource sfx, creak;
    Vector3 velocity;
    Vector3 pull;
    float yawVel;
    float stroke;
    float lastStroke;
    float invuln;
    float flash;
    float shake;
    float hintTime;
    float warnTime;
    string warnText;
    bool active;
    bool sinking;
    bool arrived;
    bool climbing;
    bool climbed;
    float sink;
    readonly Collider[] hits = new Collider[24];

    public int Hull { get; private set; }
    public bool Active { get { return active && !sinking && !arrived; } }
    public Vector3 Velocity { get { return velocity; } }
    public float Speed { get { return velocity.magnitude; } }

    void Awake()
    {
        Instance = this;
        boat = GetComponent<RowBoat>();
        Hull = maxHull;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Begin()
    {
        if (active) return;
        player = FindObjectOfType<PlayerController>();
        if (player == null) return;
        if (startOnDeck || CheckpointManager.CurrentOrder >= deckCheckpoint)
        {
            boat.drift = Vector3.zero;
            StartCoroutine(AimCamera(player.transform.eulerAngles.y));
            return;
        }
        if (CheckpointManager.CurrentOrder >= 300)
        {
            Vector3 p = player.transform.position;
            if (Flat(p - transform.position).magnitude > 6f)
            {
                transform.rotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
                boat.SetBase(new Vector3(p.x, 0f, p.z));
                transform.position = new Vector3(p.x, 0f, p.z);
            }
        }
        anim = player.GetComponentInChildren<Animator>();
        CharacterController cc = player.Body;
        player.enabled = false;
        if (cc != null) cc.enabled = false;
        player.transform.SetParent(transform, false);
        player.transform.localPosition = new Vector3(0f, boat.FloorY + 0.02f, -0.45f);
        player.transform.localRotation = Quaternion.identity;
        if (anim != null) anim.speed = 1f;

        GameObject pg = new GameObject("Hull Probe");
        pg.transform.SetParent(transform, false);
        pg.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        probe = pg.AddComponent<BoxCollider>();
        probe.isTrigger = true;
        probe.size = new Vector3(boat.beam * 2.1f, 1.1f, boat.length);

        oars.Clear();
        if (boat.Visual != null)
            foreach (Transform t in boat.Visual)
                if (t.name == "Oar") oars.Add(t);

        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        creak = gameObject.AddComponent<AudioSource>();
        creak.spatialBlend = 0f;
        creak.volume = 0.35f;
        boat.drift = Vector3.zero;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        hintTime = 9f;
        active = true;
        StartCoroutine(AimCamera(transform.eulerAngles.y));
    }

    public static IEnumerator AimCamera(float yaw)
    {
        for (int i = 0; i < 3; i++)
        {
            foreach (CinemachineFreeLook fl in FindObjectsOfType<CinemachineFreeLook>())
            {
                fl.m_XAxis.Value = yaw;
                fl.m_YAxis.Value = 0.55f;
                fl.PreviousStateIsValid = false;
            }
            yield return null;
        }
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    void Update()
    {
        if (!active) return;
        float dt = Time.deltaTime;
        if (!PauseOpen() && Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        if (sinking)
        {
            sink += dt;
            boat.floatOffset = -sink * 1.3f;
            transform.Rotate(0f, 0f, dt * 18f, Space.Self);
            boat.drift = velocity * Mathf.Max(0f, 1f - sink);
            return;
        }
        if (arrived)
        {
            velocity = Vector3.Lerp(velocity, Vector3.zero, dt * 2f);
            boat.drift = velocity;
            if (!climbing && !climbed && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F))) StartCoroutine(Climb());
            return;
        }

        float v = Input.GetAxisRaw("Vertical");
        float h = Input.GetAxisRaw("Horizontal");
        if (PauseOpen()) v = h = 0f;

        Vector3 fwd = Flat(transform.forward).normalized;
        float along = Vector3.Dot(velocity, fwd);
        float target = v > 0f ? maxSpeed : v < 0f ? -reverseSpeed : 0f;
        float a = v != 0f ? accel : drag;
        along = Mathf.MoveTowards(along, target, a * dt);
        Vector3 side = velocity - fwd * Vector3.Dot(velocity, fwd);
        side = Vector3.Lerp(side, Vector3.zero, dt * 2.5f);
        velocity = fwd * along + side;

        float turn = turnRate * (0.45f + 0.55f * Mathf.Clamp01(Mathf.Abs(along) / maxSpeed));
        yawVel = Mathf.Lerp(yawVel, h * turn * (along < -0.2f ? -1f : 1f), dt * 5f);
        transform.Rotate(0f, yawVel * dt, 0f, Space.World);

        velocity += pull * dt;
        pull = Vector3.zero;
        Bound(dt);
        velocity = Vector3.ClampMagnitude(velocity, 16f);
        boat.drift = velocity;

        Collide();
        Oars(v, h, dt);
        CheckGoal();

        invuln -= dt;
        flash = Mathf.Max(0f, flash - dt * 2f);
        hintTime -= dt;
        warnTime -= dt;
        if (shake > 0f && boat.Visual != null)
        {
            shake = Mathf.Max(0f, shake - dt * 3f);
            boat.Visual.localPosition = Random.insideUnitSphere * shake * 0.12f;
        }
        else if (boat.Visual != null) boat.Visual.localPosition = Vector3.zero;
    }

    static bool PauseOpen()
    {
        return Time.timeScale < 0.01f;
    }

    void Bound(float dt)
    {
        if (goal == null) return;
        Vector3 a = Flat(routeStart), b = Flat(goal.position);
        Vector3 p = Flat(transform.position);
        Vector3 ab = b - a;
        Vector3 fw = ab.normalized;
        Vector3 rt = Vector3.Cross(Vector3.up, fw);
        float along = Vector3.Dot(p - a, fw);
        float side = Vector3.Dot(p - a, rt);
        float lim = routeWidth - 1.2f;
        bool hit = false;
        if (Mathf.Abs(side) > lim)
        {
            side = Mathf.Sign(side) * lim;
            float out1 = Vector3.Dot(velocity, rt) * Mathf.Sign(side);
            if (out1 > 0f) velocity -= rt * Mathf.Sign(side) * out1 * 1.6f;
            hit = true;
        }
        if (along < -12f)
        {
            along = -12f;
            float back = Vector3.Dot(velocity, fw);
            if (back < 0f) velocity -= fw * back * 1.6f;
            hit = true;
        }
        if (hit)
        {
            Vector3 np = a + fw * along + rt * side;
            Vector3 push = np - p;
            boat.SetBase(np);
            transform.position += push;
            if (warnTime < 0f) Warn("STRONG CURRENT - STAY BETWEEN THE BUOYS");
        }
    }

    void Collide()
    {
        if (probe == null) return;
        Transform pt = probe.transform;
        Vector3 center = pt.position;
        int n = Physics.OverlapBoxNonAlloc(center, probe.size * 0.5f, hits, pt.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i];
            if (c == null || c == probe) continue;
            Transform ct = c.transform;
            if (ct.IsChildOf(transform)) continue;
            if (player != null && ct.IsChildOf(player.transform)) continue;
            Vector3 dir;
            float dist;
            if (!Physics.ComputePenetration(probe, center, pt.rotation, c, ct.position, ct.rotation, out dir, out dist)) continue;
            dir = Flat(dir);
            if (dir.sqrMagnitude < 1e-4f) dir = -Flat(transform.forward);
            dir.Normalize();
            Vector3 push = dir * (dist + 0.02f);
            boat.SetBase(Flat(transform.position) + push);
            transform.position += push;
            float into = -Vector3.Dot(velocity, dir);
            if (into > 0f)
            {
                velocity += dir * into * 1.5f;
                SeaHazard hz = c.GetComponentInParent<SeaHazard>();
                if (goal != null && ct.IsChildOf(goal)) { Arrive(); return; }
                if (hz != null && hz.hurts && into > hz.minImpact) Hit(ct.position, 1, 3f, hz.label);
                else if (into > 1.2f) Bump(into);
            }
        }
    }

    void Bump(float force)
    {
        shake = Mathf.Max(shake, force * 0.25f);
        Play("hull_crash", 0.35f, Random.Range(1.2f, 1.4f));
    }

    public void Push(Vector3 force)
    {
        pull += force;
    }

    public void Impulse(Vector3 v)
    {
        velocity += v;
    }

    public void Hit(Vector3 from, int damage, float knock, string cause)
    {
        if (!Active || invuln > 0f) return;
        invuln = invulnTime;
        Hull -= damage;
        flash = 1f;
        shake = 1.5f;
        Vector3 away = Flat(transform.position - from);
        if (away.sqrMagnitude < 1e-3f) away = -Flat(transform.forward);
        velocity += away.normalized * knock;
        Play("hull_crash", 0.9f, Random.Range(0.9f, 1.05f));
        Splinters();
        if (Hull <= 0) StartCoroutine(Sink(cause));
        else Warn(cause + "!  HULL " + Hull + "/" + maxHull);
    }

    void Splinters()
    {
        GameObject g = new GameObject("Splinters");
        g.transform.position = transform.position + Vector3.up * 0.4f;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop();
        var m = ps.main;
        m.duration = 0.3f;
        m.loop = false;
        m.startLifetime = 1.2f;
        m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        m.startColor = new Color(0.55f, 0.35f, 0.18f);
        m.gravityModifier = 1.4f;
        m.startRotation3D = true;
        var e = ps.emission;
        e.rateOverTime = 0f;
        e.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });
        var s = ps.shape;
        s.shapeType = ParticleSystemShapeType.Hemisphere;
        s.radius = 0.6f;
        ParticleSystemRenderer r = g.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        r.material = new Material(Shader.Find("Standard")) { color = new Color(0.55f, 0.35f, 0.18f) };
        ps.Play();
        Destroy(g, 2.5f);
    }

    IEnumerator Sink(string cause)
    {
        sinking = true;
        Warn("THE BOAT IS SINKING!");
        Play("boat_creak", 1f, 0.7f);
        yield return new WaitForSeconds(1.8f);
        player.transform.SetParent(null, true);
        player.transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        if (player.Body != null) player.Body.enabled = true;
        player.enabled = true;
        player.Kill();
    }

    void Arrive()
    {
        if (arrived) return;
        arrived = true;
        CheckpointManager.ShowToast("YOU REACHED THE SHIP!", "PRESS E TO CLIMB ABOARD");
        Play("arrival_sting", 0.8f, 1f);
    }

    Bounds ShipBounds()
    {
        Collider[] cs = goal.GetComponentsInChildren<Collider>();
        Bounds b = new Bounds(goal.position, Vector3.one);
        bool first = true;
        foreach (Collider c in cs)
        {
            if (first) { b = c.bounds; first = false; }
            else b.Encapsulate(c.bounds);
        }
        return b;
    }

    float LowestDeck(Bounds sb, float ks)
    {
        Dictionary<int, int> bins = new Dictionary<int, int>();
        float bin = 0.1f * ks;
        int total = 0;
        const int N = 70;
        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
            {
                Vector3 p = new Vector3(Mathf.Lerp(sb.min.x, sb.max.x, (i + 0.5f) / N), sb.max.y + 2f, Mathf.Lerp(sb.min.z, sb.max.z, (j + 0.5f) / N));
                RaycastHit h;
                if (!ShipRay(p, Vector3.down, sb.size.y + 10f, out h) || h.normal.y < 0.85f || h.point.y < 0.6f) continue;
                int k = Mathf.RoundToInt(h.point.y / bin);
                int c;
                bins.TryGetValue(k, out c);
                bins[k] = c + 1;
                total++;
            }
        if (total == 0) return sb.min.y + sb.size.y * 0.3f;
        List<int> keys = new List<int>(bins.Keys);
        keys.Sort();
        int need = Mathf.Max(6, Mathf.RoundToInt(total * 0.03f));
        foreach (int k in keys)
        {
            int sum = bins[k];
            int c;
            if (bins.TryGetValue(k + 1, out c)) sum += c;
            if (bins.TryGetValue(k - 1, out c)) sum += c;
            if (sum >= need) return k * bin;
        }
        return keys[0] * bin;
    }

    float ShipScale(Bounds sb)
    {
        return Mathf.Clamp(Mathf.Max(sb.size.x, sb.size.z) / 84f, 0.5f, 6f);
    }

    bool OnShip(RaycastHit h)
    {
        return h.collider != null && h.collider.transform.IsChildOf(goal);
    }

    IEnumerator Climb()
    {
        climbing = true;
        Bounds sb = ShipBounds();
        float ks = ShipScale(sb);
        Vector3 origin = transform.position + Vector3.up * 1.2f;
        Vector3 toShip = Flat(sb.center - origin).normalized;
        Vector3 hull = origin + toShip * 2f;
        Vector3 n = -toShip;
        RaycastHit h;
        if (ShipRay(origin, toShip, 120f, out h))
        {
            hull = h.point;
            n = Flat(h.normal).sqrMagnitude > 0.01f ? Flat(h.normal).normalized : -toShip;
        }
        float deckY = LowestDeck(sb, ks);
        float tol = 0.2f * ks;
        Vector3 edge = new Vector3(hull.x, deckY, hull.z);
        Vector3 scan = hull + n * 8f * ks;
        for (float s = 0f; s < 30f * ks; s += 0.1f * ks)
        {
            Vector3 p = scan - n * s;
            p.y = sb.max.y + 2f;
            foreach (RaycastHit rh in Physics.RaycastAll(p, Vector3.down, sb.size.y + 10f, ~0, QueryTriggerInteraction.Ignore))
                if (OnShip(rh) && rh.normal.y > 0.7f && Mathf.Abs(rh.point.y - deckY) < tol)
                {
                    edge = rh.point;
                    s = 1e9f;
                    break;
                }
        }
        edge.y = deckY;
        Vector3 deck = edge - n * 0.9f;
        deck.y = edge.y;

        float outMost = 0f;
        for (float sy = 0.3f; sy < edge.y; sy += 0.25f)
        {
            Vector3 o = new Vector3(edge.x, sy, edge.z) + n * 10f * ks;
            if (ShipRay(o, -n, 20f * ks, out h)) outMost = Mathf.Max(outMost, Vector3.Dot(Flat(h.point - edge), n));
        }
        Vector3 foot = new Vector3(edge.x, 0f, edge.z) + n * (outMost + 0.3f);
        Ladder(foot, deck.y + 0.5f, n);

        velocity = Vector3.zero;
        Vector3 b0 = Flat(transform.position);
        Vector3 b1 = Flat(foot + n * (boat.beam + 0.9f));
        Quaternion r0 = transform.rotation;
        Quaternion r1 = Quaternion.LookRotation(Vector3.Cross(Vector3.up, n));
        if (Vector3.Dot(r1 * Vector3.forward, transform.forward) < 0f) r1 = Quaternion.LookRotation(-Vector3.Cross(Vector3.up, n));
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.9f)
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            Vector3 bp = Vector3.Lerp(b0, b1, e);
            boat.SetBase(bp);
            transform.rotation = Quaternion.Euler(transform.eulerAngles.x, Quaternion.Slerp(r0, r1, e).eulerAngles.y, transform.eulerAngles.z);
            yield return null;
        }
        boat.SetBase(b1);

        player.transform.SetParent(null, true);
        Quaternion face = Quaternion.LookRotation(-n);
        Vector3 from = player.transform.position;
        Vector3 bottom = foot + n * 0.35f + Vector3.up * 0.6f;
        for (float k = 0f; k < 1f; k += Time.deltaTime / 0.6f)
        {
            player.transform.position = Vector3.Lerp(from, bottom, Mathf.SmoothStep(0f, 1f, k));
            player.transform.rotation = Quaternion.Slerp(player.transform.rotation, face, k);
            yield return null;
        }
        LadderClimbIK ik = player.gameObject.AddComponent<LadderClimbIK>();
        ik.ladderFoot = foot + Vector3.down * 0.4f;
        ik.outward = n;
        ik.rungSpacing = 0.38f;
        ik.topY = deck.y + 0.05f;
        float topY = deck.y - 1.2f;
        float y = bottom.y;
        float cycle = 0f;
        int lastRung = -1;
        while (y < topY)
        {
            cycle += Time.deltaTime / 0.5f;
            float push = Mathf.Sin(cycle * Mathf.PI);
            y = Mathf.Min(topY, y + 1.5f * (0.25f + 1.5f * push * push) * Time.deltaTime);
            int rung = Mathf.FloorToInt((y - ik.ladderFoot.y) / 0.38f);
            if (rung != lastRung)
            {
                lastRung = rung;
                if (rung % 2 == 0) Play("ledge_grab", 0.3f, Random.Range(0.9f, 1.1f));
            }
            player.transform.position = new Vector3(bottom.x, y, bottom.z) + n * Mathf.Sin(cycle * Mathf.PI * 2f) * 0.03f;
            player.transform.rotation = face * Quaternion.Euler(0f, 0f, Mathf.Sin(cycle * Mathf.PI) * 3f);
            yield return null;
        }
        Play("ledge_climb", 0.6f, 1f);
        Vector3 over = player.transform.position;
        Vector3 land = deck + Vector3.up * 0.05f;
        for (float k = 0f; k < 1f; k += Time.deltaTime / 1.1f)
        {
            float e = Mathf.SmoothStep(0f, 1f, k);
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / 0.55f));
            float fwd = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.35f) / 0.65f));
            Vector3 p = new Vector3(Mathf.Lerp(over.x, land.x, fwd), Mathf.Lerp(over.y, land.y + 0.35f, lift) - Mathf.Clamp01((k - 0.7f) / 0.3f) * 0.35f, Mathf.Lerp(over.z, land.z, fwd));
            player.transform.position = p;
            player.transform.rotation = face;
            ik.weight = 1f - Mathf.Clamp01((k - 0.45f) / 0.45f);
            yield return null;
        }
        Destroy(ik);
        player.transform.position = land;
        player.transform.rotation = face;
        if (player.Body != null) player.Body.enabled = true;
        player.enabled = true;
        Physics.SyncTransforms();
        climbing = false;
        climbed = true;
        StartCoroutine(AimCamera(face.eulerAngles.y));
        CheckpointManager.Reach(deckCheckpoint, SceneManager.GetActiveScene().name, land + Vector3.up * 0.2f, face.eulerAngles.y);
        CheckpointManager.ShowToast("ON BOARD!", "SOMETHING IS MOVING BELOW DECK...");
        Play("cp_chime", 0.8f, 1f);
    }

    void Ladder(Vector3 foot, float topY, Vector3 n)
    {
        GameObject g = new GameObject("Rope Ladder");
        g.transform.position = foot;
        g.transform.rotation = Quaternion.LookRotation(-n);
        Material rope = new Material(Shader.Find("Standard")) { color = new Color(0.78f, 0.68f, 0.48f) };
        Material rung = new Material(Shader.Find("Standard")) { color = new Color(0.5f, 0.32f, 0.17f) };
        float hgt = topY - foot.y + 0.6f;
        for (int s = -1; s <= 1; s += 2)
        {
            GameObject r = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(r.GetComponent<Collider>());
            r.transform.SetParent(g.transform, false);
            r.transform.localPosition = new Vector3(s * 0.32f, hgt * 0.5f - 0.6f, 0f);
            r.transform.localScale = new Vector3(0.05f, hgt, 0.05f);
            r.GetComponent<Renderer>().sharedMaterial = rope;
        }
        for (float y = -0.4f; y < hgt - 0.6f; y += 0.38f)
        {
            GameObject r = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(r.GetComponent<Collider>());
            r.transform.SetParent(g.transform, false);
            r.transform.localPosition = new Vector3(0f, y, 0f);
            r.transform.localScale = new Vector3(0.7f, 0.06f, 0.1f);
            r.GetComponent<Renderer>().sharedMaterial = rung;
        }
    }

    bool ShipRay(Vector3 o, Vector3 d, float len, out RaycastHit best)
    {
        best = default(RaycastHit);
        float bd = float.MaxValue;
        foreach (RaycastHit rh in Physics.RaycastAll(o, d, len, ~0, QueryTriggerInteraction.Ignore))
            if (OnShip(rh) && rh.distance < bd) { bd = rh.distance; best = rh; }
        return bd < float.MaxValue;
    }

    float goalCheck;

    void CheckGoal()
    {
        if (goal == null) return;
        goalCheck -= Time.deltaTime;
        if (goalCheck > 0f) return;
        goalCheck = 0.15f;
        Vector3 o = transform.position + Vector3.up * 1.2f;
        Bounds sb = ShipBounds();
        if (Flat(sb.center - o).magnitude > Mathf.Max(sb.extents.x, sb.extents.z) + 40f) return;
        Vector3 d = Flat(sb.center - o).normalized;
        RaycastHit h;
        if (ShipRay(o, d, 8f, out h)) { Arrive(); return; }
        Vector3 f = Flat(transform.forward).normalized;
        if (ShipRay(o, f, 6f, out h)) Arrive();
    }

    void Oars(float v, float h, float dt)
    {
        float drive = Mathf.Clamp01(Mathf.Abs(v) + Mathf.Abs(h) * 0.6f);
        if (drive > 0.05f) stroke += dt * (1.3f + drive * 0.5f) * Mathf.Sign(v == 0f ? 1f : v);
        float ph = stroke * Mathf.PI * 2f;
        for (int i = 0; i < oars.Count; i++)
        {
            Transform o = oars[i];
            float s = o.localPosition.x >= 0f ? 1f : -1f;
            float bias = h * s * 0.5f;
            float sweep = drive > 0.05f ? Mathf.Sin(ph) * 32f * (1f + bias) : 0f;
            float dip = drive > 0.05f ? (Mathf.Cos(ph) > 0f ? -12f : 6f) : 4f;
            Quaternion q = Quaternion.Euler(dip, s * (8f + sweep), s * -18f);
            o.localRotation = Quaternion.Slerp(o.localRotation, q, dt * 10f);
        }
        if (drive > 0.05f)
        {
            float cyc = Mathf.Floor(stroke);
            if (cyc != lastStroke)
            {
                lastStroke = cyc;
                Play("oar_splash", 0.45f, Random.Range(0.9f, 1.15f));
                if (Random.value < 0.25f && creak != null)
                {
                    AudioClip c = SoundBank.Load("boat_creak");
                    if (c != null) creak.PlayOneShot(c, 0.4f);
                }
            }
        }
    }

    public void Play(string name, float vol, float pitch)
    {
        if (sfx == null) return;
        AudioClip c = SoundBank.Load(name);
        if (c == null) return;
        sfx.pitch = pitch;
        sfx.PlayOneShot(c, vol);
    }

    public void Warn(string text)
    {
        warnText = text;
        warnTime = 2.4f;
    }

    void OnGUI()
    {
        if (!active || Level3Intro.Playing || climbed) return;
        float W = Screen.width, H = Screen.height;
        GUI.depth = -40;
        if (flash > 0f)
        {
            GUI.color = new Color(1f, 0.1f, 0.05f, flash * 0.35f);
            GUI.DrawTexture(new Rect(0, 0, W, H), KeyDoorBoot.White);
        }
        float pw = H * 0.05f, gap = H * 0.012f;
        float x0 = W * 0.5f - (maxHull * (pw + gap) - gap) * 0.5f;
        float y0 = H * 0.04f;
        GUIStyle lab = KeyDoorBoot.Style(Mathf.RoundToInt(H * 0.02f), Color.white, TextAnchor.MiddleCenter);
        GUI.color = new Color(0f, 0.08f, 0.15f, 0.55f);
        GUI.DrawTexture(new Rect(x0 - 16f, y0 - H * 0.032f, maxHull * (pw + gap) - gap + 32f, pw + H * 0.045f), KeyDoorBoot.White);
        GUI.color = Color.white;
        KeyDoorBoot.Outline(new Rect(0, y0 - H * 0.03f, W, H * 0.03f), "HULL", lab, new Color(0f, 0f, 0f, 0.8f));
        for (int i = 0; i < maxHull; i++)
        {
            bool on = i < Hull;
            float blink = !on || Hull > 1 ? 1f : 0.6f + 0.4f * Mathf.Sin(Time.time * 10f);
            GUI.color = on ? new Color(0.65f, 0.42f, 0.22f, blink) : new Color(0.2f, 0.2f, 0.2f, 0.6f);
            GUI.DrawTexture(new Rect(x0 + i * (pw + gap), y0, pw, pw * 0.55f), KeyDoorBoot.White);
            GUI.color = on ? new Color(0.9f, 0.7f, 0.4f, blink) : new Color(0.3f, 0.3f, 0.3f, 0.6f);
            GUI.DrawTexture(new Rect(x0 + i * (pw + gap) + pw * 0.1f, y0 + pw * 0.1f, pw * 0.8f, pw * 0.12f), KeyDoorBoot.White);
        }

        float spd = Mathf.Abs(Vector3.Dot(velocity, Flat(transform.forward)));
        float bw = W * 0.16f, bh = H * 0.012f;
        float bx = W * 0.5f - bw * 0.5f, by = y0 + pw * 0.75f;
        GUI.color = new Color(0f, 0f, 0f, 0.5f);
        GUI.DrawTexture(new Rect(bx, by, bw, bh), KeyDoorBoot.White);
        GUI.color = new Color(0.35f, 0.92f, 1f, 0.95f);
        GUI.DrawTexture(new Rect(bx, by, bw * Mathf.Clamp01(spd / maxSpeed), bh), KeyDoorBoot.White);
        GUI.color = Color.white;

        if (goal != null && !arrived)
        {
            float d = Flat(goal.position - transform.position).magnitude;
            GUIStyle ds = KeyDoorBoot.Style(Mathf.RoundToInt(H * 0.026f), new Color(1f, 0.85f, 0.25f), TextAnchor.MiddleCenter);
            Camera c = Camera.main;
            if (c != null)
            {
                Vector3 sp = c.WorldToScreenPoint(goal.position + Vector3.up * 30f);
                if (sp.z > 0f && sp.x > 0 && sp.x < W && sp.y > 0 && sp.y < H)
                    KeyDoorBoot.Outline(new Rect(sp.x - 150, H - sp.y - 20, 300, 40), "SHIP  " + Mathf.RoundToInt(d) + " M", ds, new Color(0f, 0f, 0f, 0.85f));
                else
                    KeyDoorBoot.Outline(new Rect(0, by + bh + 6f, W, H * 0.035f), "SHIP  " + Mathf.RoundToInt(d) + " M", ds, new Color(0f, 0f, 0f, 0.85f));
            }
        }

        if (warnTime > 0f && !string.IsNullOrEmpty(warnText))
        {
            float a = Mathf.Clamp01(warnTime * 2f);
            GUIStyle ws = KeyDoorBoot.Style(Mathf.RoundToInt(H * 0.04f), new Color(1f, 0.35f, 0.25f, a), TextAnchor.MiddleCenter);
            KeyDoorBoot.Outline(new Rect(0, H * 0.26f, W, H * 0.06f), warnText, ws, new Color(0f, 0f, 0f, a));
        }

        if (arrived && !climbing && !climbed)
        {
            float pa = 0.75f + 0.25f * Mathf.Sin(Time.time * 5f);
            GUIStyle ps = KeyDoorBoot.Style(Mathf.RoundToInt(H * 0.045f), new Color(1f, 0.85f, 0.25f, pa), TextAnchor.MiddleCenter);
            GUI.color = new Color(0f, 0.08f, 0.15f, 0.6f);
            GUI.DrawTexture(new Rect(W * 0.32f, H * 0.66f, W * 0.36f, H * 0.08f), KeyDoorBoot.White);
            GUI.color = Color.white;
            KeyDoorBoot.Outline(new Rect(0, H * 0.66f, W, H * 0.08f), "[ E ]   CLIMB ABOARD", ps, new Color(0f, 0f, 0f, 0.9f));
        }

        if (hintTime > 0f)
        {
            float a = Mathf.Clamp01(hintTime);
            GUIStyle hs = KeyDoorBoot.Style(Mathf.RoundToInt(H * 0.026f), new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter);
            KeyDoorBoot.Outline(new Rect(0, H * 0.86f, W, H * 0.04f), "W / S  ROW      A / D  STEER", hs, new Color(0f, 0f, 0f, a));
        }
        GUI.color = Color.white;
    }
}
