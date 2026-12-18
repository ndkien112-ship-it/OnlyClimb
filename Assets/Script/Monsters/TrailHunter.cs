using System.Collections.Generic;
using UnityEngine;

public class TrailHunter : MonoBehaviour
{
    [Header("Spawn")]
    public Transform lair;
    public Transform[] respawnPoints;
    public int checkpointBase = 100;
    public float wakeDistance = 16f;
    public float wakeTime = 7f;
    public float graceTime = 2.5f;

    [Header("Rubber Band")]
    public float[] baseSpeed = { 5.6f, 6.2f, 6.8f, 7.4f };
    public float[] desiredGap = { 14f, 11f, 8.5f, 6.5f };
    public float bandStrength = 0.35f;
    public float minSpeed = 3.5f;
    public float maxSpeed = 11.5f;
    public float catchDistance = 1.5f;

    [Header("Fall & Recalculate")]
    public float fallDrop = 3.5f;
    public float recalcTime = 1.5f;

    [Header("Look")]
    public GameObject rigModel;
    public AnimationClip idleClip;
    public AnimationClip runClip;
    public AnimationClip sleepClip;
    public float height = 3.2f;
    public float animRunSpeed = 4.5f;

    enum State { Sleep, Grace, Chase, Recalc, Done }
    State state = State.Sleep;
    float stateTime;

    PlayerController player;
    readonly List<Vector3> trail = new List<Vector3>();
    float along;
    float speed;
    float groundY;
    bool airborne;
    int phase;
    int lastOrder;
    float growlTimer = 3f;
    float animTime;
    float danger;
    float gap = 999f;

    Transform model;
    GameObject animRoot;
    ClipSampler sampler;
    AudioSource voice;
    Light eye;

    public static TrailHunter Instance { get; private set; }
    public float Gap { get { return gap; } }
    public bool Hunting { get { return state == State.Chase || state == State.Recalc || state == State.Grace; } }

    void Awake()
    {
        Instance = this;
        BuildVisual();
        voice = gameObject.AddComponent<AudioSource>();
        voice.spatialBlend = 1f;
        voice.minDistance = 4f;
        voice.maxDistance = 45f;
        voice.rolloffMode = AudioRolloffMode.Linear;
    }

    void Start()
    {
        player = FindObjectOfType<PlayerController>();
        lastOrder = CheckpointManager.CurrentOrder;
        phase = Mathf.Clamp(lastOrder - checkpointBase, 0, 3);
        if (phase == 0 || respawnPoints == null || respawnPoints.Length == 0)
        {
            if (lair != null) transform.position = lair.position;
            Enter(State.Sleep);
        }
        else
        {
            Transform p = respawnPoints[Mathf.Min(phase - 1, respawnPoints.Length - 1)];
            transform.position = p.position;
            SeedTrail();
            Enter(State.Grace);
        }
    }

    void BuildVisual()
    {
        GameObject src = rigModel;
        if (src != null)
        {
            GameObject m = Instantiate(src, transform);
            m.name = "HunterModel";
            foreach (Collider c in m.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (MonoBehaviour mb in m.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
            model = m.transform;
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            Renderer[] rs = m.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                float k = height / Mathf.Max(0.01f, b.size.y);
                model.localScale *= k;
                model.localPosition = new Vector3(0f, (transform.position.y - b.min.y) * k, 0f);
                foreach (Renderer r in rs)
                    foreach (Material mat in r.materials)
                        if (mat.HasProperty("_Color")) mat.color = Color.Lerp(mat.color, new Color(0.35f, 0.05f, 0.08f), 0.55f);
            }
            animRoot = m;
        }
        else
        {
            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(transform, false);
            cap.transform.localScale = new Vector3(1.4f, height * 0.5f, 1.4f);
            cap.transform.localPosition = Vector3.up * height * 0.5f;
            cap.GetComponent<Renderer>().material.color = new Color(0.25f, 0.03f, 0.05f);
            model = cap.transform;
        }

        GameObject l = new GameObject("EyeGlow");
        l.transform.SetParent(transform, false);
        l.transform.localPosition = new Vector3(0f, height * 0.85f, 0.6f);
        eye = l.AddComponent<Light>();
        eye.type = LightType.Point;
        eye.color = new Color(1f, 0.15f, 0.1f);
        eye.range = 9f;
        eye.intensity = 3.5f;
        eye.shadows = LightShadows.None;
    }

    Vector3 Feet()
    {
        Vector3 p = player.transform.position;
        if (player.Body != null) p.y = player.Body.bounds.min.y;
        return p;
    }

    void SeedTrail()
    {
        trail.Clear();
        along = 0f;
        trail.Add(transform.position);
        if (player != null) trail.Add(Feet());
    }

    void Enter(State s)
    {
        state = s;
        stateTime = 0f;
        if (s == State.Grace) Roar(0.75f);
    }

    void Update()
    {
        if (player == null) player = FindObjectOfType<PlayerController>();
        if (player == null) return;
        float dt = Time.deltaTime;
        stateTime += dt;

        int order = CheckpointManager.CurrentOrder;
        if (order != lastOrder)
        {
            lastOrder = order;
            int np = Mathf.Clamp(order - checkpointBase, 0, 3);
            if (np > phase)
            {
                phase = np;
                if (Hunting) Sanctuary();
            }
        }

        switch (state)
        {
            case State.Sleep:
                Animate(sleepClip != null ? sleepClip : idleClip, 1f);
                float d = lair != null ? Vector3.Distance(player.transform.position, lair.position) : 0f;
                if (d > wakeDistance || stateTime > wakeTime && d > 6f)
                {
                    SeedTrail();
                    CheckpointManager.ShowToast("IT'S AWAKE", "RUN!");
                    Enter(State.Grace);
                }
                break;
            case State.Grace:
                Record();
                Animate(idleClip, 1f);
                Face(player.transform.position - transform.position);
                if (stateTime >= graceTime) Enter(State.Chase);
                break;
            case State.Recalc:
                Record();
                Animate(idleClip, 1.4f);
                if (stateTime >= recalcTime) Enter(State.Chase);
                break;
            case State.Chase:
                Record();
                Chase(dt);
                break;
        }

        WatchFall();
        Growl(dt);
        float target = Hunting ? Mathf.Clamp01((14f - gap) / 11f) : 0f;
        danger = Mathf.MoveTowards(danger, target, dt * 2f);
        if (eye != null) eye.intensity = 2.5f + danger * 4f + Mathf.Sin(Time.time * 9f) * 0.6f * danger;
    }

    void Record()
    {
        Vector3 p = Feet();
        if (trail.Count == 0 || (trail[trail.Count - 1] - p).sqrMagnitude > 0.09f) trail.Add(p);
        gap = Remaining();
    }

    float Remaining()
    {
        if (trail.Count < 2) return Vector3.Distance(transform.position, Feet());
        float total = 0f;
        float walked = along;
        for (int i = 0; i < trail.Count - 1; i++)
        {
            float seg = Vector3.Distance(trail[i], trail[i + 1]);
            if (walked >= seg) { walked -= seg; continue; }
            total += seg - walked;
            walked = 0f;
        }
        return total + Vector3.Distance(trail[trail.Count - 1], Feet());
    }

    void Chase(float dt)
    {
        float v0 = baseSpeed[Mathf.Clamp(phase, 0, baseSpeed.Length - 1)];
        float g0 = desiredGap[Mathf.Clamp(phase, 0, desiredGap.Length - 1)];
        float want = Mathf.Clamp(v0 + bandStrength * (gap - g0), minSpeed, maxSpeed);
        speed = Mathf.MoveTowards(speed, want, dt * 9f);

        float step = speed * dt;
        Vector3 before = transform.position;
        while (step > 0f && trail.Count >= 2)
        {
            float seg = Vector3.Distance(trail[0], trail[1]);
            float left = seg - along;
            if (step < left)
            {
                along += step;
                step = 0f;
            }
            else
            {
                step -= left;
                along = 0f;
                trail.RemoveAt(0);
            }
        }
        if (trail.Count >= 2)
        {
            float seg = Mathf.Max(0.0001f, Vector3.Distance(trail[0], trail[1]));
            transform.position = Vector3.Lerp(trail[0], trail[1], along / seg);
        }
        else if (trail.Count == 1) transform.position = Vector3.MoveTowards(transform.position, trail[0], speed * dt);

        Face(transform.position - before);
        Animate(runClip != null ? runClip : idleClip, Mathf.Clamp(speed / animRunSpeed, 0.7f, 2f));

        if (Vector3.Distance(transform.position, Feet()) <= catchDistance && player.Active) Catch();
    }

    void WatchFall()
    {
        bool grounded = player.Body != null && player.Body.isGrounded;
        if (grounded)
        {
            if (airborne && state == State.Chase && groundY - player.transform.position.y > fallDrop)
            {
                Enter(State.Recalc);
                CheckpointManager.ShowToast("IT LOST YOU", "SWITCH ROUTE!");
            }
            airborne = false;
            groundY = player.transform.position.y;
        }
        else airborne = true;
    }

    void Sanctuary()
    {
        Vector3 back = transform.position - player.transform.position;
        back.y = 0f;
        if (back.sqrMagnitude < 1f) back = -player.transform.forward;
        transform.position = Feet() + back.normalized * desiredGap[Mathf.Clamp(phase, 0, desiredGap.Length - 1)] * 1.4f;
        SeedTrail();
        Enter(State.Grace);
    }

    void Catch()
    {
        AudioClip c = SoundBank.Load("monster_chomp");
        if (c != null) AudioSource.PlayClipAtPoint(c, player.transform.position, 1f);
        state = State.Done;
        player.Kill();
    }

    void Growl(float dt)
    {
        if (!Hunting) return;
        growlTimer -= dt;
        if (growlTimer > 0f) return;
        growlTimer = Random.Range(3.5f, 6f) * (1f - danger * 0.5f);
        Roar(0.45f + danger * 0.4f);
    }

    void Roar(float vol)
    {
        AudioClip c = SoundBank.Load("monster_huh");
        if (c == null || voice == null) return;
        voice.pitch = Random.Range(0.45f, 0.6f);
        voice.PlayOneShot(c, vol);
    }

    void Face(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-4f) return;
        Quaternion want = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 720f * Time.deltaTime);
    }

    void Animate(AnimationClip clip, float rate)
    {
        if (clip == null || animRoot == null) return;
        if (sampler == null) sampler = ClipSampler.For(animRoot);
        animTime += Time.deltaTime * rate;
        sampler.Sample(clip, Mathf.Repeat(animTime, Mathf.Max(0.01f, clip.length)));
    }

    void OnGUI()
    {
        if (danger < 0.01f || state == State.Done) return;
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * (6f + danger * 6f));
        Color c = new Color(0.85f, 0.05f, 0.05f, danger * 0.55f * pulse);
        GUI.color = c;
        float w = Screen.width, h = Screen.height, t = h * 0.09f * (0.6f + danger * 0.4f);
        Texture2D tex = KeyDoorBoot.White;
        for (int i = 0; i < 6; i++)
        {
            float k = t * (1f - i / 6f);
            GUI.color = new Color(c.r, c.g, c.b, c.a / 6f * 2f);
            GUI.DrawTexture(new Rect(0, 0, w, k), tex);
            GUI.DrawTexture(new Rect(0, h - k, w, k), tex);
            GUI.DrawTexture(new Rect(0, 0, k, h), tex);
            GUI.DrawTexture(new Rect(w - k, 0, k, h), tex);
        }
        GUI.color = Color.white;
        if (gap < 30f)
        {
            GUIStyle s = KeyDoorBoot.Style(Mathf.RoundToInt(h * 0.03f), new Color(1f, 0.35f, 0.3f), TextAnchor.MiddleCenter);
            KeyDoorBoot.Outline(new Rect(0, h * 0.12f, w, h * 0.05f), "IT'S " + Mathf.CeilToInt(gap) + " M BEHIND YOU", s, Color.black);
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
