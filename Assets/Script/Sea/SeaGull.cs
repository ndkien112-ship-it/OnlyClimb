using UnityEngine;

public class SeaGull : MonoBehaviour
{
    public Material material;
    public float radius = 30f;
    public float height = 25f;
    public float speed = 9f;
    public float phase;
    public Vector3 offset;

    Transform wingL, wingR;
    float ang;
    float flap;
    float glide;
    Vector3 anchor;
    static Mesh body, wing;

    void Start()
    {
        ang = phase;
        if (body == null) Build();
        Part("Body", body, transform);
        wingL = Part("Wing L", wing, transform);
        wingR = Part("Wing R", wing, transform);
        wingR.localScale = new Vector3(-1f, 1f, 1f);
        transform.localScale = Vector3.one * Random.Range(0.9f, 1.3f);
        anchor = Target();
    }

    Transform Part(string n, Mesh m, Transform parent)
    {
        GameObject g = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(parent, false);
        g.GetComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g.transform;
    }

    static void Build()
    {
        SeaMesh b = new SeaMesh();
        Color white = new Color(0.97f, 0.97f, 0.97f);
        Color beak = new Color(0.95f, 0.7f, 0.15f);
        b.Blob(Vector3.zero, new Vector3(0.12f, 0.12f, 0.38f), white, new Color(0.85f, 0.86f, 0.88f), 8, 5);
        b.Blob(new Vector3(0f, 0.06f, 0.34f), new Vector3(0.09f, 0.09f, 0.1f), white, white, 8, 5);
        b.Fin(new Vector3(-0.02f, 0.06f, 0.42f), new Vector3(0.02f, 0.06f, 0.42f), new Vector3(0f, 0.04f, 0.56f), 0.02f, Vector3.up, beak);
        b.Fin(new Vector3(-0.08f, 0f, -0.3f), new Vector3(0.08f, 0f, -0.3f), new Vector3(0f, 0f, -0.55f), 0.01f, Vector3.up, white);
        body = b.Build("Gull Body");
        SeaMesh w = new SeaMesh();
        Color grey = new Color(0.62f, 0.66f, 0.72f);
        Color tip = new Color(0.12f, 0.12f, 0.14f);
        w.Quad(new Vector3(0.08f, 0f, 0.12f), new Vector3(0.6f, 0f, 0.1f), new Vector3(0.6f, 0f, -0.12f), new Vector3(0.08f, 0f, -0.1f), grey);
        w.Tri(new Vector3(0.6f, 0f, 0.1f), new Vector3(0.95f, 0f, -0.02f), new Vector3(0.6f, 0f, -0.12f), tip);
        wing = w.Build("Gull Wing");
    }

    Vector3 Target()
    {
        BoatRower b = BoatRower.Instance;
        if (b != null) return b.transform.position + offset;
        Camera c = Camera.main;
        return c != null ? c.transform.position + offset : offset;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        anchor = Vector3.Lerp(anchor, Target(), dt * 0.3f);
        ang += speed / radius * Mathf.Rad2Deg * dt;
        float bob = Mathf.Sin(Time.time * 0.7f + phase) * 3f;
        Vector3 p = anchor + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * radius;
        p.y = height + bob;
        Vector3 dir = Quaternion.Euler(0f, ang + 90f, 0f) * Vector3.forward;
        transform.position = p;
        transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, -18f);
        glide -= dt;
        if (glide < -2.5f) glide = Random.Range(1f, 3f);
        float amp = glide > 0f ? 4f : 32f;
        flap += dt * (glide > 0f ? 2f : 9f);
        float a = Mathf.Sin(flap) * amp;
        wingL.localRotation = Quaternion.Euler(0f, 0f, a);
        wingR.localRotation = Quaternion.Euler(0f, 0f, -a);
    }
}
