using UnityEngine;

public class Shark : MonoBehaviour
{
    public Material material;
    public float patrolRadius = 16f;
    public float territory = 55f;
    public float aggroRange = 30f;
    public float patrolSpeed = 3.5f;
    public float stalkSpeed = 5.2f;
    public float chargeSpeed = 9.5f;
    public float chargeRange = 12f;
    public float biteRange = 2.6f;

    enum State { Patrol, Stalk, Charge, Leap, Retreat }
    State state;
    Vector3 home;
    Vector3 pos;
    float heading;
    float depth = 0.55f;
    float timer;
    float angle;
    float leapT;
    float tailPhase;
    Transform body;
    AudioSource voice;
    static Mesh shared;

    void Start()
    {
        home = transform.position;
        home.y = 0f;
        angle = Random.value * 360f;
        pos = home + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * patrolRadius;
        GameObject g = new GameObject("Shark Body", typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(transform, false);
        g.GetComponent<MeshFilter>().sharedMesh = Shared();
        g.GetComponent<MeshRenderer>().sharedMaterial = material;
        body = g.transform;
        voice = gameObject.AddComponent<AudioSource>();
        voice.spatialBlend = 1f;
        voice.minDistance = 4f;
        voice.maxDistance = 45f;
        voice.rolloffMode = AudioRolloffMode.Linear;
    }

    static Mesh Shared()
    {
        if (shared != null) return shared;
        SeaMesh m = new SeaMesh();
        Color top = new Color(0.33f, 0.38f, 0.44f);
        Color belly = new Color(0.86f, 0.87f, 0.85f);
        float[] zs = { -2.3f, -1.9f, -1.2f, -0.3f, 0.6f, 1.3f, 1.8f, 2.15f, 2.3f };
        float[] rs = { 0.08f, 0.2f, 0.38f, 0.52f, 0.55f, 0.46f, 0.3f, 0.14f, 0.03f };
        int seg = 12;
        Vector3[][] rings = new Vector3[zs.Length][];
        for (int r = 0; r < zs.Length; r++)
        {
            rings[r] = new Vector3[seg];
            for (int k = 0; k < seg; k++)
            {
                float th = k / (float)seg * Mathf.PI * 2f;
                float y = Mathf.Sin(th) * rs[r] * 0.85f;
                if (r >= 6) y -= (r - 5) * 0.04f;
                rings[r][k] = new Vector3(Mathf.Cos(th) * rs[r], y, zs[r]);
            }
        }
        m.Loft(rings, (r, k) => Mathf.Sin((k + 0.5f) / seg * Mathf.PI * 2f) > -0.25f ? top : belly, true, true);
        m.Fin(new Vector3(0f, 0.4f, -0.5f), new Vector3(0f, 0.42f, 0.55f), new Vector3(0f, 1.45f, -0.75f), 0.05f, Vector3.right, top);
        m.Fin(new Vector3(0f, 0f, -2.1f), new Vector3(0f, 0.05f, -2.4f), new Vector3(0f, 1.1f, -3.05f), 0.04f, Vector3.right, top);
        m.Fin(new Vector3(0f, -0.05f, -2.1f), new Vector3(0f, 0f, -2.4f), new Vector3(0f, -0.75f, -2.85f), 0.04f, Vector3.right, top);
        m.Fin(new Vector3(0.4f, -0.2f, 0.3f), new Vector3(0.38f, -0.2f, 0.9f), new Vector3(1.25f, -0.55f, -0.1f), 0.04f, Vector3.up, top);
        m.Fin(new Vector3(-0.4f, -0.2f, 0.3f), new Vector3(-0.38f, -0.2f, 0.9f), new Vector3(-1.25f, -0.55f, -0.1f), 0.04f, Vector3.up, top);
        Color eye = new Color(0.02f, 0.02f, 0.02f);
        m.Tri(new Vector3(0.3f, 0.12f, 1.55f), new Vector3(0.28f, 0.2f, 1.65f), new Vector3(0.31f, 0.1f, 1.72f), eye);
        m.Tri(new Vector3(-0.3f, 0.12f, 1.55f), new Vector3(-0.31f, 0.1f, 1.72f), new Vector3(-0.28f, 0.2f, 1.65f), eye);
        shared = m.Build("Shark");
        return shared;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    void Steer(Vector3 target, float speed, float turn)
    {
        Vector3 to = Flat(target - pos);
        if (to.sqrMagnitude > 0.01f)
        {
            float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            heading = Mathf.MoveTowardsAngle(heading, want, turn * Time.deltaTime);
        }
        pos += Quaternion.Euler(0f, heading, 0f) * Vector3.forward * speed * Time.deltaTime;
    }

    void Growl(float pitch)
    {
        AudioClip c = SoundBank.Load("monster_huh");
        if (c == null) return;
        voice.pitch = pitch;
        voice.PlayOneShot(c, 0.9f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        timer -= dt;
        BoatRower b = BoatRower.Instance;
        bool boatOk = b != null && b.Active;
        Vector3 bp = boatOk ? Flat(b.transform.position) : Vector3.zero;
        float d = boatOk ? Flat(bp - pos).magnitude : 999f;
        bool inside = boatOk && Flat(bp - home).magnitude < territory;
        float targetDepth = 0.55f;
        float speedNow = patrolSpeed;

        switch (state)
        {
            case State.Patrol:
                angle += patrolSpeed / patrolRadius * Mathf.Rad2Deg * dt;
                Steer(home + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * patrolRadius, patrolSpeed, 80f);
                if (inside && d < aggroRange && timer <= 0f)
                {
                    state = State.Stalk;
                    b.Warn("SHARK!");
                    Growl(0.5f);
                }
                break;
            case State.Stalk:
                speedNow = stalkSpeed;
                Steer(bp + b.Velocity * 0.6f, stalkSpeed, 95f);
                targetDepth = 0.45f;
                if (!inside || d > aggroRange * 1.4f) { state = State.Patrol; timer = 2f; }
                else if (d < chargeRange) { state = State.Charge; timer = 2.6f; Growl(0.42f); }
                break;
            case State.Charge:
                speedNow = chargeSpeed;
                Steer(bp + b.Velocity * 0.3f, chargeSpeed, 48f);
                targetDepth = 0.35f;
                if (d < biteRange) { Bite(b); break; }
                Vector3 fw = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
                if (timer <= 0f || Vector3.Dot(fw, Flat(bp - pos).normalized) < -0.4f) { state = State.Retreat; timer = 2.2f; }
                break;
            case State.Leap:
                leapT += dt / 0.9f;
                speedNow = 4f;
                pos += Quaternion.Euler(0f, heading, 0f) * Vector3.forward * 4f * dt;
                if (leapT >= 1f) { state = State.Retreat; timer = 4f; }
                break;
            case State.Retreat:
                speedNow = 6f;
                targetDepth = 1.9f;
                Vector3 away = boatOk ? pos + Flat(pos - bp).normalized * 10f : home;
                Steer(timer > 1.5f ? away : home, 6f, 90f);
                if (timer <= 0f) { state = State.Patrol; timer = 3f; angle = Mathf.Atan2(pos.x - home.x, pos.z - home.z) * Mathf.Rad2Deg; }
                break;
        }

        depth = Mathf.Lerp(depth, targetDepth, dt * 2f);
        float y = OceanSurface.Height(pos) - depth;
        float pitch = 0f;
        if (state == State.Leap)
        {
            float arc = Mathf.Sin(leapT * Mathf.PI);
            y += arc * 2.6f;
            pitch = Mathf.Lerp(-35f, 35f, leapT);
        }
        tailPhase += dt * (2f + speedNow * 0.9f);
        transform.position = new Vector3(pos.x, y, pos.z);
        transform.rotation = Quaternion.Euler(pitch, heading + Mathf.Sin(tailPhase) * 7f, Mathf.Sin(tailPhase * 0.5f) * 4f);
    }

    void Bite(BoatRower b)
    {
        state = State.Leap;
        leapT = 0f;
        b.Hit(transform.position, 1, 7f, "SHARK BITE");
        AudioClip c = SoundBank.Load("monster_chomp");
        if (c != null) { voice.pitch = 0.75f; voice.PlayOneShot(c, 1f); }
        SeaMine.Splash(new Vector3(pos.x, OceanSurface.Height(pos), pos.z));
    }
}
