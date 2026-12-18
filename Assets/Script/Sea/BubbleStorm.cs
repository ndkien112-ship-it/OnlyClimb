using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BubbleStorm : MonoBehaviour
{
    public static bool Trapped;

    public int count = 11;
    public int aimed = 1;
    public Vector2 radius = new Vector2(2.4f, 3.8f);
    public float fallSpeed = 15f;
    public float dropHeight = 40f;
    public Vector2 trapTime = new Vector2(1f, 2f);
    public float liftHeight = 8f;
    public float aimError = 1.5f;

    class Bubble
    {
        public Transform tr, mark;
        public Material markMat;
        public Vector3 start, apex, target;
        public float r, t, riseTime, seed, size;
        public bool falling, aim, trapped;
        public float drift;
    }

    ShipGraveyard yard;
    PlayerController player;
    Material bubbleMat, ringMat;
    Material[] tints;
    readonly List<Bubble> bubbles = new List<Bubble>();
    Coroutine trap;
    Bubble trapBubble;
    bool dead;

    void Awake()
    {
        Trapped = false;
    }

    void OnDestroy()
    {
        Trapped = false;
    }

    public void Setup(ShipGraveyard y, PlayerController p)
    {
        yard = y;
        player = p;
        Shader sh = Shader.Find("Sprites/Default");
        Texture2D bt = BubbleTexture();
        Color[] cols = { new Color(0.45f, 0.95f, 1f), new Color(1f, 0.5f, 0.9f), new Color(0.7f, 1f, 0.45f), new Color(1f, 0.85f, 0.35f) };
        tints = new Material[cols.Length];
        for (int i = 0; i < cols.Length; i++)
        {
            tints[i] = new Material(sh);
            tints[i].mainTexture = bt;
            tints[i].color = cols[i];
            tints[i].renderQueue = 3100;
        }
        bubbleMat = tints[0];
        ringMat = new Material(sh);
        ringMat.mainTexture = RingTexture();
        ringMat.renderQueue = 3150;
    }

    static float Ss(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    Texture2D BubbleTexture()
    {
        int n = 128;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 1f) { px[y * n + x] = new Color32(0, 0, 0, 0); continue; }
                float rim = Ss(0.62f, 0.93f, r) * (1f - Ss(0.95f, 1f, r));
                float edge = Ss(0.9f, 0.97f, r) * (1f - Ss(0.97f, 1f, r));
                float hl = Mathf.Exp(-(Mathf.Pow(u + 0.42f, 2f) + Mathf.Pow(v - 0.46f, 2f)) * 24f);
                float sw = Mathf.Exp(-(Mathf.Pow(u - 0.38f, 2f) + Mathf.Pow(v + 0.5f, 2f)) * 34f) * 0.6f;
                float a = Mathf.Clamp01(0.34f + rim * 0.5f + edge * 0.6f + hl + sw);
                float g = Mathf.Clamp01(0.78f + hl + sw + edge * 0.3f);
                Color c = new Color(g, g, g);
                px[y * n + x] = new Color(c.r, c.g, c.b, a);
            }
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    Texture2D RingTexture()
    {
        int n = 128;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float ring = Ss(0.8f, 0.86f, r) * (1f - Ss(0.97f, 1f, r));
                float fill = r < 0.97f ? 0.34f : 0f;
                float dot = r < 0.1f ? 1f : 0f;
                float a = Mathf.Clamp01(Mathf.Max(ring, Mathf.Max(fill, dot)));
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        }
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    public void Spew(Transform a, Transform c)
    {
        if (dead || yard == null || player == null) return;
        StartCoroutine(SpewRoutine(a, c));
    }

    ParticleSystem Jet()
    {
        GameObject g = new GameObject("Bubble Jet");
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(30f, 48f);
        main.startSize = new ParticleSystem.MinMaxCurve(1f, 2.8f);
        main.startColor = new Color(1f, 1f, 1f, 0.95f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 70f;
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 12f;
        sh.radius = 1.2f;
        ParticleSystem.SizeOverLifetimeModule so = ps.sizeOverLifetime;
        so.enabled = true;
        so.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.3f)));
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new GradientColorKey[] { new GradientColorKey(new Color(0.7f, 1f, 1f), 0f), new GradientColorKey(new Color(1f, 0.7f, 0.95f), 1f) }, new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        g.GetComponent<ParticleSystemRenderer>().sharedMaterial = bubbleMat;
        g.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        return ps;
    }

    IEnumerator SpewRoutine(Transform ta, Transform tb)
    {
        Vector3 mouth = (ta.position + tb.position) * 0.5f;
        Play("oil_squelch", 1f, 0.8f, mouth);
        GameObject big = GameObject.CreatePrimitive(PrimitiveType.Quad);
        big.name = "Mouth Bubble";
        Destroy(big.GetComponent<Collider>());
        big.GetComponent<MeshRenderer>().sharedMaterial = tints[1];
        Camera cam = Camera.main;
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            mouth = (ta.position + tb.position) * 0.5f;
            float k = t / 0.8f;
            float sz = Mathf.Lerp(1f, 8f, k * k) * (1f + 0.08f * Mathf.Sin(t * 30f));
            big.transform.position = mouth + Vector3.up * sz * 0.35f;
            big.transform.localScale = Vector3.one * sz * 2f;
            if (cam != null) big.transform.rotation = Quaternion.LookRotation(big.transform.position - cam.transform.position);
            yield return null;
        }
        Pop(big.transform.position, 8f);
        Destroy(big);
        Play("mine_blast", 0.35f, 2f, mouth);
        ParticleSystem jet = Jet();
        jet.Play();
        HashSet<int> aim = new HashSet<int>();
        int guard = 0;
        while (aim.Count < Mathf.Min(aimed, count - 3) && guard++ < 50) aim.Add(Random.Range(3, count));
        for (int i = 0; i < count; i++)
        {
            if (dead) { Destroy(jet.gameObject); yield break; }
            mouth = (ta.position + tb.position) * 0.5f;
            jet.transform.position = mouth;
            Make(mouth + Random.insideUnitSphere * 1.5f, aim.Contains(i));
            if (i % 3 == 0) Play("oil_squelch", 0.5f, Random.Range(1.2f, 1.8f), mouth);
            float wait = Random.Range(0.12f, 0.2f);
            for (float w = 0f; w < wait; w += Time.deltaTime)
            {
                jet.transform.position = (ta.position + tb.position) * 0.5f;
                yield return null;
            }
        }
        jet.Stop();
        Destroy(jet.gameObject, 2f);
    }

    void Make(Vector3 start, bool aim)
    {
        Bubble b = new Bubble();
        b.r = Random.Range(radius.x, radius.y);
        b.seed = Random.value * 10f;
        b.start = start;
        bool onPlayer = aim && player.Active;
        b.aim = onPlayer;
        Vector3 tgt = onPlayer ? player.transform.position : PickTarget();
        b.target = tgt;
        float apexY = Mathf.Max(tgt.y + dropHeight + Random.Range(0f, 10f), start.y + 18f);
        b.apex = new Vector3(tgt.x, apexY, tgt.z);
        b.riseTime = Mathf.Clamp((apexY - start.y) / 50f, 1.1f, 3.4f);
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Quad);
        g.name = "Bubble";
        Destroy(g.GetComponent<Collider>());
        g.GetComponent<MeshRenderer>().sharedMaterial = tints[Random.Range(0, tints.Length)];
        g.transform.position = start;
        g.transform.localScale = Vector3.one * 2f;
        b.tr = g.transform;
        bubbles.Add(b);
    }

    Vector3 PickTarget()
    {
        Vector3 c = yard.transform.position;
        Vector3 p;
        if (yard.pieces.Count > 0 && Random.value < 0.6f)
        {
            ShipGraveyard.Piece pc = yard.pieces[Random.Range(0, yard.pieces.Count)];
            Vector2 o = Random.insideUnitCircle * 2.5f;
            p = new Vector3(pc.center.x + o.x, 0f, pc.center.z + o.y);
        }
        else
        {
            Vector2 o = Random.insideUnitCircle * (yard.nodeRadius + 14f);
            p = new Vector3(c.x + o.x, 0f, c.z + o.y);
        }
        p.y = SurfaceY(p);
        return p;
    }

    float SurfaceY(Vector3 p)
    {
        float y = Mathf.Max(yard.GroundY(p), -2f);
        Vector3 from = new Vector3(p.x, yard.NestPoint.y + 90f, p.z);
        float best = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 500f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (player != null && h.collider.transform.IsChildOf(player.transform)) continue;
            if (h.distance < best) { best = h.distance; y = h.point.y; }
        }
        return y;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Camera cam = Camera.main;
        for (int i = bubbles.Count - 1; i >= 0; i--)
        {
            Bubble b = bubbles[i];
            if (b.tr == null) { bubbles.RemoveAt(i); continue; }
            if (!b.trapped) Step(b, dt);
            if (cam != null && b.tr != null)
            {
                Vector3 d = b.tr.position - cam.transform.position;
                if (d.sqrMagnitude > 0.01f) b.tr.rotation = Quaternion.LookRotation(d);
            }
        }
    }

    void Step(Bubble b, float dt)
    {
        b.t += dt;
        float wob = 1f + 0.05f * Mathf.Sin(Time.time * 5f + b.seed);
        if (!b.falling)
        {
            float k = Mathf.Clamp01(b.t / b.riseTime);
            float e = 1f - (1f - k) * (1f - k);
            Vector3 p = Vector3.Lerp(b.start, b.apex, e);
            p.x += Mathf.Sin(b.t * 2.3f + b.seed) * 0.6f;
            p.z += Mathf.Cos(b.t * 1.9f + b.seed) * 0.6f;
            b.tr.position = p;
            b.size = b.r * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(b.t * 1.2f));
            b.tr.localScale = Vector3.one * b.size * 2f * wob;
            if (k >= 1f) BeginFall(b);
            return;
        }
        Vector3 pos = b.tr.position;
        pos.y -= fallSpeed * dt;
        Vector3 flat = Vector3.MoveTowards(new Vector3(pos.x, 0f, pos.z), new Vector3(b.target.x, 0f, b.target.z), b.drift * dt);
        pos.x = flat.x;
        pos.z = flat.z;
        b.tr.position = pos;
        b.tr.localScale = Vector3.one * b.r * 2f * wob;
        if (b.markMat != null)
        {
            float urgency = 1f - Mathf.Clamp01((pos.y - b.target.y) / Mathf.Max(1f, b.apex.y - b.target.y));
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(8f, 26f, urgency));
            Color c = b.aim ? new Color(1f, 0.25f, 0.15f) : new Color(1f, 0.8f, 0.4f);
            c.a = Mathf.Lerp(0.25f, 0.95f, urgency) * (0.65f + 0.35f * pulse);
            b.markMat.color = c;
            float s = b.r * 2.2f * (1f + 0.04f * pulse);
            b.mark.localScale = new Vector3(s, s, 1f);
        }
        if (!Trapped && !dead && player != null && player.Active)
        {
            Vector3 d = pos - (player.transform.position + Vector3.up * 0.9f);
            if (new Vector2(d.x, d.z).magnitude < b.r * 0.95f && Mathf.Abs(d.y) < b.r + 0.9f)
            {
                Catch(b);
                return;
            }
        }
        if (pos.y <= b.target.y + b.r * 0.55f) Burst(b);
    }

    void BeginFall(Bubble b)
    {
        b.falling = true;
        if (b.aim && player != null)
        {
            Vector2 e = Random.insideUnitCircle * aimError;
            b.target = new Vector3(player.transform.position.x + e.x, player.transform.position.y, player.transform.position.z + e.y);
        }
        float fallTime = Mathf.Max(0.5f, (b.tr.position.y - b.target.y) / fallSpeed);
        Vector2 dist = new Vector2(b.target.x - b.tr.position.x, b.target.z - b.tr.position.z);
        b.drift = dist.magnitude / fallTime;
        GameObject m = GameObject.CreatePrimitive(PrimitiveType.Quad);
        m.name = "Bubble Marker";
        Destroy(m.GetComponent<Collider>());
        b.markMat = new Material(ringMat);
        m.GetComponent<MeshRenderer>().sharedMaterial = b.markMat;
        m.transform.position = b.target + Vector3.up * 0.25f;
        m.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        m.transform.localScale = new Vector3(b.r * 2.2f, b.r * 2.2f, 1f);
        b.mark = m.transform;
    }

    void Burst(Bubble b)
    {
        Pop(b.tr.position, b.r);
        Remove(b);
    }

    void Remove(Bubble b)
    {
        if (b.mark != null) Destroy(b.mark.gameObject);
        if (b.markMat != null) Destroy(b.markMat);
        if (b.tr != null) Destroy(b.tr.gameObject);
        bubbles.Remove(b);
    }

    void Pop(Vector3 p, float r)
    {
        GameObject g = new GameObject("Bubble Pop");
        g.transform.position = p;
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(r * 1.2f, r * 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
        main.gravityModifier = 0.25f;
        main.startColor = new Color(0.8f, 0.97f, 1f, 0.9f);
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 16) });
        ParticleSystem.ShapeModule sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = r * 0.7f;
        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = gr;
        g.GetComponent<ParticleSystemRenderer>().sharedMaterial = tints[Random.Range(0, tints.Length)];
        ps.Play();
        Destroy(g, 2f);
        Play("pad_boing", 0.28f, Random.Range(1.9f, 2.5f), p);
    }

    void Catch(Bubble b)
    {
        if (b.mark != null) Destroy(b.mark.gameObject);
        if (b.markMat != null) Destroy(b.markMat);
        b.mark = null;
        b.markMat = null;
        b.trapped = true;
        Trapped = true;
        trapBubble = b;
        trap = StartCoroutine(TrapRoutine(b));
    }

    float Ceiling(Vector3 from, float max)
    {
        float best = max;
        foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.up, max, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.transform.IsChildOf(player.transform)) continue;
            if (h.distance < best) best = h.distance;
        }
        return best;
    }

    IEnumerator TrapRoutine(Bubble b)
    {
        player.enabled = false;
        if (player.Body != null) player.Body.enabled = false;
        Play("spring_boing", 0.8f, 1.3f, b.tr.position);
        Play("wind_gust", 0.5f, 1.2f, b.tr.position);
        float dur = Random.Range(trapTime.x, trapTime.y);
        Vector3 p0 = player.transform.position;
        float lift = Mathf.Clamp(Ceiling(p0 + Vector3.up * 1.9f, liftHeight + 3f) + 1.2f, 3.2f, liftHeight);
        Vector2 dr = Random.insideUnitCircle.normalized * 1.4f;
        Vector3 drift = new Vector3(dr.x, 0f, dr.y);
        float size = b.size;
        for (float t = 0f; t < dur; t += Time.deltaTime)
        {
            float k = t / dur;
            float e = Mathf.SmoothStep(0f, 1f, k);
            Vector3 p = p0 + Vector3.up * lift * e + drift * e;
            player.transform.position = p;
            size = Mathf.MoveTowards(size, Mathf.Max(b.r, 2.7f), Time.deltaTime * 6f);
            float wob = 1f + 0.06f * Mathf.Sin(Time.time * 9f);
            b.tr.position = Vector3.Lerp(b.tr.position, p + Vector3.up * 0.9f, Time.deltaTime * 14f);
            b.tr.localScale = Vector3.one * size * 2f * wob;
            yield return null;
        }
        trap = null;
        Release(true);
    }

    void Release(bool boing)
    {
        if (!Trapped) return;
        Trapped = false;
        Bubble b = trapBubble;
        trapBubble = null;
        Physics.SyncTransforms();
        if (player != null)
        {
            if (player.Body != null) player.Body.enabled = true;
            player.enabled = true;
            if (boing) player.Knockback(Vector3.zero, 0.3f);
        }
        if (b != null && b.tr != null)
        {
            Pop(b.tr.position, Mathf.Max(b.r, 2.7f));
            Remove(b);
        }
    }

    public void ForcePop()
    {
        if (!Trapped) return;
        if (trap != null) { StopCoroutine(trap); trap = null; }
        Release(false);
    }

    public void Shutdown()
    {
        dead = true;
        StopAllCoroutines();
        trap = null;
        if (Trapped) Release(false);
        for (int i = bubbles.Count - 1; i >= 0; i--) Remove(bubbles[i]);
    }

    void Play(string clip, float vol, float pitch, Vector3 at)
    {
        AudioClip c = SoundBank.Load(clip);
        if (c == null) return;
        GameObject g = new GameObject("Bubble Sfx");
        g.transform.position = at;
        AudioSource a = g.AddComponent<AudioSource>();
        a.spatialBlend = 0.8f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = 12f;
        a.maxDistance = 160f;
        a.pitch = pitch;
        a.volume = vol;
        a.clip = c;
        a.Play();
        Destroy(g, c.length / Mathf.Max(0.1f, pitch) + 0.2f);
    }
}
