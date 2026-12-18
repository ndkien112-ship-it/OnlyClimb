using System.Collections.Generic;
using UnityEngine;

public class PowerGenerator : MonoBehaviour
{
    public string label = "GEN A";
    public float progress;
    public bool fixedUp;
    public bool working;

    Transform body;
    Transform[] needles = new Transform[2];
    Material lampMat;
    Light statusLight;
    readonly List<Material> cells = new List<Material>();
    ParticleSystem sparks, smoke, exhaust, burst;
    AudioSource hum;
    float sparkTimer;
    float hurtFlash;

    static readonly Color Yellow = new Color(0.93f, 0.68f, 0.1f, 0f);
    static readonly Color YellowDark = new Color(0.62f, 0.43f, 0.06f, 0f);
    static readonly Color Black = new Color(0.08f, 0.08f, 0.09f, 0f);
    static readonly Color Steel = new Color(0.38f, 0.4f, 0.43f, 0f);
    static readonly Color SteelDark = new Color(0.2f, 0.21f, 0.23f, 0f);
    static readonly Color Chrome = new Color(0.75f, 0.77f, 0.8f, 0f);
    static readonly Color Red = new Color(0.7f, 0.1f, 0.07f, 0f);

    public Vector3 PanelPoint { get { return transform.TransformPoint(new Vector3(-0.32f, 0.86f, -0.56f)); } }
    public Vector3 StandPoint { get { return transform.TransformPoint(new Vector3(-0.32f, 0f, -1.15f)); } }
    public int Percent { get { return Mathf.Clamp(Mathf.FloorToInt(progress * 100f), 0, 100); } }

    public void Build(Material mat, Vector3 lampBase)
    {
        SeaMesh m = new SeaMesh();
        for (int s = -1; s <= 1; s += 2)
        {
            m.Box(new Vector3(-1.1f, 0f, s * 0.48f - 0.07f), new Vector3(1.1f, 0.14f, s * 0.48f + 0.07f), SteelDark, Steel);
            for (float x = -1.1f; x < 1.05f; x += 0.22f)
            {
                Color hz = Mathf.RoundToInt((x + 1.1f) / 0.22f) % 2 == 0 ? Yellow : Black;
                m.Box(new Vector3(x, 0.02f, s * 0.55f - 0.005f), new Vector3(x + 0.22f, 0.12f, s * 0.55f + 0.005f), hz);
            }
        }
        for (float x = -0.9f; x <= 0.91f; x += 0.6f) m.Box(new Vector3(x - 0.05f, 0.02f, -0.42f), new Vector3(x + 0.05f, 0.12f, 0.42f), SteelDark);

        m.Box(new Vector3(-0.98f, 0.14f, -0.5f), new Vector3(0.98f, 1.22f, 0.5f), Yellow, Yellow * 1.05f);
        m.Box(new Vector3(-1f, 0.14f, -0.52f), new Vector3(1f, 0.22f, 0.52f), Black);
        m.Box(new Vector3(-0.93f, 1.22f, -0.45f), new Vector3(0.93f, 1.3f, 0.45f), YellowDark, Yellow);
        for (int s = -1; s <= 1; s += 2)
            for (int c = -1; c <= 1; c += 2)
                m.Box(new Vector3(s * 0.98f - 0.04f, 0.14f, c * 0.5f - 0.04f), new Vector3(s * 0.98f + 0.04f, 1.24f, c * 0.5f + 0.04f), Black);

        for (float y = 0.35f; y < 1.1f; y += 0.09f)
        {
            m.Box(new Vector3(0.99f, y, -0.38f), new Vector3(1.03f, y + 0.045f, 0.38f), Black);
            m.Box(new Vector3(-0.8f, y, 0.5f), new Vector3(0.8f, y + 0.045f, 0.535f), Black);
        }

        m.Box(new Vector3(-0.78f, 0.5f, -0.55f), new Vector3(0.12f, 1.12f, -0.5f), SteelDark);
        m.Box(new Vector3(-0.74f, 0.54f, -0.565f), new Vector3(0.08f, 1.08f, -0.55f), new Color(0.12f, 0.13f, 0.15f, 0f));
        for (int g = 0; g < 2; g++)
        {
            Vector3 gc = new Vector3(-0.55f + g * 0.4f, 0.92f, -0.575f);
            m.Blob(gc, new Vector3(0.15f, 0.15f, 0.025f), Chrome, Chrome, 16, 4);
            m.Blob(gc + new Vector3(0f, 0f, -0.012f), new Vector3(0.125f, 0.125f, 0.02f), new Color(0.95f, 0.95f, 0.9f, 0.15f), new Color(0.95f, 0.95f, 0.9f, 0.15f), 16, 4);
            for (int t = 0; t < 9; t++)
            {
                float a = Mathf.Lerp(-120f, 120f, t / 8f) * Mathf.Deg2Rad;
                Vector3 tick = gc + new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * 0.1f + Vector3.forward * -0.035f;
                Color tc = t >= 7 ? new Color(0.8f, 0.1f, 0.05f, 0f) : Black;
                m.Box(tick - new Vector3(0.008f, 0.008f, 0.004f), tick + new Vector3(0.008f, 0.008f, 0.004f), tc);
            }
        }
        for (int b = 0; b < 3; b++)
        {
            Vector3 bc = new Vector3(-0.62f + b * 0.2f, 0.65f, -0.58f);
            Color col = b == 0 ? new Color(0.1f, 0.7f, 0.15f, 0.3f) : b == 1 ? new Color(0.85f, 0.1f, 0.08f, 0.3f) : new Color(0.9f, 0.75f, 0.1f, 0.3f);
            m.Blob(bc, new Vector3(0.045f, 0.045f, 0.03f), col, col * 0.6f, 10, 5);
        }
        m.Box(new Vector3(0.18f, 0.3f, -0.53f), new Vector3(0.9f, 1.15f, -0.5f), YellowDark);
        m.Box(new Vector3(0.21f, 0.33f, -0.535f), new Vector3(0.87f, 1.12f, -0.525f), Yellow * 0.95f);
        m.Box(new Vector3(0.78f, 0.65f, -0.6f), new Vector3(0.82f, 0.85f, -0.54f), Chrome);
        for (float y = 0.42f; y < 1.05f; y += 0.6f)
            for (float x = 0.25f; x < 0.9f; x += 0.58f)
                m.Blob(new Vector3(x, y, -0.54f), Vector3.one * 0.018f, Chrome, Chrome, 6, 3);
        m.Box(new Vector3(0.28f, 0.95f, -0.54f), new Vector3(0.62f, 1.05f, -0.535f), new Color(0.95f, 0.95f, 0.95f, 0f));
        m.Box(new Vector3(0.3f, 0.97f, -0.545f), new Vector3(0.36f, 1.03f, -0.54f), new Color(0.9f, 0.1f, 0.05f, 0f));

        m.Blob(new Vector3(0.15f, 1.52f, 0.18f), new Vector3(0.62f, 0.2f, 0.2f), Red, Red * 0.7f, 18, 10);
        m.Box(new Vector3(-0.35f, 1.3f, 0.12f), new Vector3(-0.3f, 1.44f, 0.24f), Black);
        m.Box(new Vector3(0.6f, 1.3f, 0.12f), new Vector3(0.65f, 1.44f, 0.24f), Black);
        m.Blob(new Vector3(0.55f, 1.73f, 0.18f), new Vector3(0.06f, 0.05f, 0.06f), Black, Black, 8, 4);

        Vector3 ex = new Vector3(-0.78f, 1.3f, 0.28f);
        int seg = 10;
        Vector3[][] pipe = new Vector3[6][];
        for (int r = 0; r < 6; r++)
        {
            pipe[r] = new Vector3[seg];
            float yy = ex.y + r * 0.13f;
            float rad = r == 5 ? 0.1f : 0.075f;
            for (int k = 0; k < seg; k++)
            {
                float a = k / (float)seg * Mathf.PI * 2f;
                pipe[r][k] = new Vector3(ex.x + Mathf.Cos(a) * rad, yy, ex.z + Mathf.Sin(a) * rad);
            }
        }
        System.Array.Reverse(pipe);
        m.Loft(pipe, (r, k) => r == 0 ? Black : SteelDark, true, true);

        GameObject bg = new GameObject("Generator Body", typeof(MeshFilter), typeof(MeshRenderer));
        bg.transform.SetParent(transform, false);
        bg.GetComponent<MeshFilter>().sharedMesh = m.Build("Generator");
        bg.GetComponent<MeshRenderer>().sharedMaterial = mat;
        body = bg.transform;

        BoxCollider bc2 = gameObject.AddComponent<BoxCollider>();
        bc2.center = new Vector3(0f, 0.85f, 0f);
        bc2.size = new Vector3(2.2f, 1.7f, 1.1f);

        Material needleMat = new Material(mat);
        SeaMesh nm = new SeaMesh();
        nm.Box(new Vector3(-0.007f, 0f, -0.004f), new Vector3(0.007f, 0.105f, 0.004f), new Color(0.85f, 0.1f, 0.05f, 0f));
        nm.Blob(Vector3.zero, Vector3.one * 0.018f, Black, Black, 8, 4);
        Mesh needleMesh = nm.Build("Needle");
        for (int g = 0; g < 2; g++)
        {
            GameObject ng = new GameObject("Needle", typeof(MeshFilter), typeof(MeshRenderer));
            ng.transform.SetParent(body, false);
            ng.transform.localPosition = new Vector3(-0.55f + g * 0.4f, 0.92f, -0.605f);
            ng.GetComponent<MeshFilter>().sharedMesh = needleMesh;
            ng.GetComponent<MeshRenderer>().sharedMaterial = needleMat;
            needles[g] = ng.transform;
        }

        lampMat = new Material(mat);
        SeaMesh lm = new SeaMesh();
        lm.Box(new Vector3(-0.09f, 0f, -0.09f), new Vector3(0.09f, 0.06f, 0.09f), Black);
        Color glow = new Color(1f, 1f, 1f, 1f);
        lm.Blob(new Vector3(0f, 0.14f, 0f), new Vector3(0.08f, 0.1f, 0.08f), glow, glow, 12, 8);
        for (int k = 0; k < 4; k++)
        {
            float a = k * Mathf.PI * 0.5f;
            Vector3 p = new Vector3(Mathf.Cos(a) * 0.085f, 0.06f, Mathf.Sin(a) * 0.085f);
            lm.Box(p - new Vector3(0.008f, 0f, 0.008f), p + new Vector3(0.008f, 0.17f, 0.008f), Black);
        }
        GameObject lg = new GameObject("Status Lamp", typeof(MeshFilter), typeof(MeshRenderer));
        lg.transform.SetParent(body, false);
        lg.transform.localPosition = new Vector3(-0.6f, 1.3f, -0.25f);
        lg.GetComponent<MeshFilter>().sharedMesh = lm.Build("Status Lamp");
        lg.GetComponent<MeshRenderer>().sharedMaterial = lampMat;
        GameObject sl = new GameObject("Status Light");
        sl.transform.SetParent(lg.transform, false);
        sl.transform.localPosition = Vector3.up * 0.2f;
        statusLight = sl.AddComponent<Light>();
        statusLight.type = LightType.Point;
        statusLight.range = 4.5f;

        Shader unlit = Shader.Find("Sprites/Default");
        SeaMesh frame = new SeaMesh();
        frame.Box(new Vector3(-0.09f, -0.03f, -0.02f), new Vector3(0.09f, 0.83f, 0.02f), Black);
        frame.Box(new Vector3(-0.06f, 0.84f, -0.02f), new Vector3(0.06f, 0.9f, 0.02f), Chrome);
        GameObject fg = new GameObject("Power Meter", typeof(MeshFilter), typeof(MeshRenderer));
        fg.transform.SetParent(body, false);
        fg.transform.localPosition = new Vector3(-0.92f, 0.3f, -0.57f);
        fg.GetComponent<MeshFilter>().sharedMesh = frame.Build("Meter");
        fg.GetComponent<MeshRenderer>().sharedMaterial = mat;
        SeaMesh cm = new SeaMesh();
        cm.Box(new Vector3(-0.065f, 0f, -0.01f), new Vector3(0.065f, 0.06f, 0.01f), Color.white);
        Mesh cellMesh = cm.Build("Cell");
        for (int i = 0; i < 10; i++)
        {
            GameObject c = new GameObject("Cell", typeof(MeshFilter), typeof(MeshRenderer));
            c.transform.SetParent(fg.transform, false);
            c.transform.localPosition = new Vector3(0f, 0.02f + i * 0.08f, -0.018f);
            c.GetComponent<MeshFilter>().sharedMesh = cellMesh;
            Material cmat = new Material(unlit);
            c.GetComponent<MeshRenderer>().sharedMaterial = cmat;
            cells.Add(cmat);
        }

        Vector3 from = transform.TransformPoint(new Vector3(-0.85f, 0.2f, -0.5f));
        Vector3 to = new Vector3(lampBase.x, transform.position.y + 0.05f, lampBase.z);
        Vector3 mid = Vector3.Lerp(from, to, 0.5f) + Vector3.down * 0.05f;
        int cs = 24, cr = 8;
        Vector3[][] rings = new Vector3[cs + 1][];
        for (int i = 0; i <= cs; i++)
        {
            float s = i / (float)cs;
            Vector3 p = Vector3.Lerp(Vector3.Lerp(from, mid, s), Vector3.Lerp(mid, to, s), s);
            p.y = Mathf.Max(p.y, transform.position.y + 0.05f) + Mathf.Sin(s * 18f) * 0.015f;
            Vector3 tg = (to - from).normalized;
            Vector3 nrm = Vector3.Cross(tg, Vector3.up).normalized;
            Vector3 bin = Vector3.Cross(nrm, tg);
            rings[i] = new Vector3[cr];
            for (int k = 0; k < cr; k++)
            {
                float a = k / (float)cr * Mathf.PI * 2f;
                rings[i][k] = transform.InverseTransformPoint(p + (nrm * Mathf.Cos(a) + bin * Mathf.Sin(a)) * 0.05f);
            }
        }
        SeaMesh cable = new SeaMesh();
        cable.Loft(rings, (r, k) => Black, false, false);
        GameObject cg = new GameObject("Power Cable", typeof(MeshFilter), typeof(MeshRenderer));
        cg.transform.SetParent(transform, false);
        cg.GetComponent<MeshFilter>().sharedMesh = cable.Build("Cable");
        cg.GetComponent<MeshRenderer>().sharedMaterial = mat;

        Material dot = new Material(unlit) { mainTexture = SeaMine.SoftDot() };
        sparks = Fx("Sparks", new Vector3(-0.3f, 0.86f, -0.6f), dot, new Color(1f, 0.85f, 0.35f), 0.03f, 0.08f, 2f, 6f, 0.2f, 0.6f, 1.4f, 0f, 0.04f, 40f);
        smoke = Fx("Black Smoke", new Vector3(-0.78f, 2.05f, 0.28f), dot, new Color(0.08f, 0.08f, 0.08f, 0.55f), 0.4f, 0.9f, 0.6f, 1.4f, 1.5f, 2.8f, -0.06f, 10f, 0.08f, 25f);
        exhaust = Fx("Exhaust", new Vector3(-0.78f, 2.05f, 0.28f), dot, new Color(0.75f, 0.75f, 0.75f, 0.35f), 0.25f, 0.6f, 1f, 2f, 1f, 1.8f, -0.05f, 8f, 0.05f, 25f);
        burst = Fx("Damage Burst", new Vector3(0f, 1f, -0.3f), dot, new Color(1f, 0.6f, 0.2f), 0.06f, 0.18f, 4f, 9f, 0.3f, 0.9f, 1.2f, 0f, 0.3f, 80f);
        smoke.Play();

        hum = gameObject.AddComponent<AudioSource>();
        hum.clip = SoundBank.Load("motor_loop");
        hum.loop = true;
        hum.spatialBlend = 1f;
        hum.minDistance = 2f;
        hum.maxDistance = 25f;
        hum.rolloffMode = AudioRolloffMode.Linear;
        hum.pitch = 0.5f;
        hum.volume = 0f;
        if (hum.clip != null) hum.Play();
    }

    ParticleSystem Fx(string n, Vector3 local, Material mat, Color col, float s0, float s1, float v0, float v1, float l0, float l1, float grav, float rate, float radius, float angle)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(body, false);
        g.transform.localPosition = local;
        g.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        ParticleSystem ps = g.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(l0, l1);
        main.startSpeed = new ParticleSystem.MinMaxCurve(v0, v1);
        main.startSize = new ParticleSystem.MinMaxCurve(s0, s1);
        main.startColor = col;
        main.gravityModifier = grav;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        var em = ps.emission;
        em.rateOverTime = rate;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = angle;
        sh.radius = radius;
        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, rate > 0f ? 2.2f : 0.3f));
        var cl = ps.colorOverLifetime;
        cl.enabled = true;
        Gradient gr = new Gradient();
        gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        cl.color = gr;
        g.GetComponent<ParticleSystemRenderer>().material = mat;
        return ps;
    }

    public void SparkBurst(int n)
    {
        if (sparks != null) sparks.Emit(n);
    }

    public void Damage(float amount)
    {
        progress = Mathf.Max(0f, progress - amount);
        fixedUp = false;
        hurtFlash = 1f;
        if (burst != null) burst.Emit(60);
        if (sparks != null) sparks.Emit(40);
        if (smoke != null) { smoke.Emit(25); if (!smoke.isPlaying) smoke.Play(); }
        if (exhaust != null) exhaust.Stop();
        AudioClip c = SoundBank.Load("mine_blast");
        if (c != null) AudioSource.PlayClipAtPoint(c, transform.position, 0.6f);
    }

    public void SetFixed()
    {
        progress = 1f;
        fixedUp = true;
        if (smoke != null) smoke.Stop();
        if (exhaust != null) exhaust.Play();
        if (burst != null) burst.Emit(30);
    }

    void Update()
    {
        float t = Time.time;
        float dt = Time.deltaTime;
        hurtFlash = Mathf.Max(0f, hurtFlash - dt * 1.5f);
        int lit = Mathf.CeilToInt(progress * 10f - 0.001f);
        for (int i = 0; i < cells.Count; i++)
        {
            Color c;
            if (fixedUp) c = new Color(0.25f, 1f, 0.45f, 0.9f + 0.1f * Mathf.Sin(t * 3f + i));
            else if (i < lit)
            {
                bool top = i == lit - 1;
                float pulse = working && top ? 0.55f + 0.45f * Mathf.Sin(t * 12f) : 1f;
                c = Color.Lerp(new Color(1f, 0.55f, 0.1f), new Color(0.3f, 0.85f, 1f), i / 9f) * pulse;
                c.a = 1f;
            }
            else c = (progress <= 0.001f && i == 0 && Mathf.Repeat(t * 2f, 1f) < 0.5f) ? new Color(1f, 0.1f, 0.05f, 1f) : new Color(0.06f, 0.07f, 0.08f, 1f);
            if (hurtFlash > 0f) c = Color.Lerp(c, new Color(1f, 0.15f, 0.05f, 1f), hurtFlash * (Mathf.Repeat(t * 10f, 1f) < 0.5f ? 1f : 0.3f));
            cells[i].color = c;
        }
        for (int g = 0; g < 2; g++)
        {
            if (needles[g] == null) continue;
            float target = Mathf.Lerp(-120f, 120f, g == 0 ? progress : Mathf.Clamp01(progress * 1.1f));
            float jitter = working ? Mathf.Sin(t * 37f + g) * 6f : fixedUp ? Mathf.Sin(t * 23f + g) * 1.5f : 0f;
            needles[g].localRotation = Quaternion.Slerp(needles[g].localRotation, Quaternion.Euler(0f, 0f, -(target + jitter)), dt * 8f);
        }
        Color lampC;
        if (fixedUp) lampC = new Color(0.2f, 1f, 0.35f);
        else if (working) lampC = Mathf.Repeat(t * 4f, 1f) < 0.5f ? new Color(1f, 0.75f, 0.1f) : new Color(0.25f, 0.15f, 0.02f);
        else lampC = Mathf.Repeat(t * 1.6f, 1f) < 0.5f ? new Color(1f, 0.08f, 0.04f) : new Color(0.2f, 0.02f, 0.01f);
        lampMat.SetColor("_Emission", lampC * 3f);
        lampMat.SetColor("_Color", Color.Lerp(lampC, Color.white, 0.2f));
        statusLight.color = lampC;
        statusLight.intensity = lampC.maxColorComponent * 2.5f;

        if (fixedUp)
        {
            body.localPosition = new Vector3(Mathf.Sin(t * 61f) * 0.004f, Mathf.Abs(Mathf.Sin(t * 47f)) * 0.004f, 0f);
            hum.volume = Mathf.MoveTowards(hum.volume, 0.35f, dt);
        }
        else
        {
            body.localPosition = hurtFlash > 0f ? Random.insideUnitSphere * 0.03f * hurtFlash : Vector3.zero;
            hum.volume = Mathf.MoveTowards(hum.volume, working ? 0.15f : 0f, dt);
            sparkTimer -= dt;
            if (sparkTimer <= 0f)
            {
                sparkTimer = working ? Random.Range(0.15f, 0.35f) : Random.Range(0.6f, 1.6f);
                if (sparks != null) sparks.Emit(working ? Random.Range(8, 18) : Random.Range(4, 10));
            }
        }
    }
}
