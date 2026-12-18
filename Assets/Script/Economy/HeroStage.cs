using System;
using UnityEngine;

public class HeroStage : MonoBehaviour
{
    public RenderTexture Texture { get; private set; }
    public event Action<string, string> OnAction;

    static readonly Vector3 Origin = new Vector3(0f, -3000f, 0f);

    ShowcaseLibrary lib;
    Transform pivot;
    Transform body;
    Animator anim;
    Camera cam;
    Transform ring;
    Material ringMat;
    Vector3 bodyPos;
    Quaternion bodyRot;
    int step = -1;
    float timer;
    float age;
    float idleSpin = 2f;
    float spinVel;
    float yaw = 0f;
    HeroIdle signature;
    string heroId;

    public static HeroStage Create(ShopItem item, int width, int height)
    {
        GameObject prefab = null;
        if (item != null && CharacterSkins.IsCustom(item)) prefab = CharacterSkins.ModelFor(item);
        ShowcaseLibrary lib = ShowcaseLibrary.Get();
        if (prefab == null && lib != null) prefab = lib.defaultHero;
        if (prefab == null) return null;

        GameObject g = new GameObject("HeroStage");
        g.transform.position = Origin;
        HeroStage s = g.AddComponent<HeroStage>();
        s.lib = lib;
        s.heroId = item != null && CharacterSkins.IsCustom(item) ? item.id : null;
        s.Build(prefab, width, height);
        return s;
    }

    void Build(GameObject prefab, int width, int height)
    {
        GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Shader litShader = probe.GetComponent<Renderer>().sharedMaterial.shader;
        DestroyImmediate(probe);

        GameObject floor = Prim(PrimitiveType.Cylinder, transform, new Vector3(0f, -0.05f, 0f), new Vector3(2.4f, 0.05f, 2.4f));
        Material fm = new Material(litShader);
        fm.color = new Color(0.1f, 0.13f, 0.3f);
        if (fm.HasProperty("_Glossiness")) fm.SetFloat("_Glossiness", 0.85f);
        floor.GetComponent<Renderer>().sharedMaterial = fm;

        GameObject rim = Prim(PrimitiveType.Cylinder, transform, new Vector3(0f, -0.07f, 0f), new Vector3(2.6f, 0.04f, 2.6f));
        ringMat = new Material(Shader.Find("Sprites/Default"));
        ringMat.color = new Color(0.3f, 0.9f, 1f);
        rim.GetComponent<Renderer>().sharedMaterial = ringMat;
        ring = rim.transform;

        pivot = new GameObject("Pivot").transform;
        pivot.SetParent(transform, false);

        GameObject model = Instantiate(prefab, pivot);
        model.name = "Hero";
        foreach (MonoBehaviour mb in model.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;

        Bounds b = new Bounds(model.transform.position, Vector3.zero);
        bool any = false;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (!any) b = r.bounds;
            else b.Encapsulate(r.bounds);
            any = true;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (any && b.size.y > 0.01f)
        {
            float k = 1.8f / b.size.y;
            model.transform.localScale = model.transform.localScale * k;
            float footY = (b.min.y - model.transform.position.y) * k;
            model.transform.localPosition = new Vector3(0f, -footY, 0f);
        }

        anim = model.GetComponentInChildren<Animator>();
        if (anim != null && lib != null && lib.controller != null)
        {
            anim.runtimeAnimatorController = lib.controller;
            anim.applyRootMotion = true;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.updateMode = AnimatorUpdateMode.UnscaledTime;
            body = anim.transform;
            bodyPos = body.localPosition;
            bodyRot = body.localRotation;
        }

        Light key = AddLight(LightType.Spot, new Vector3(1.6f, 3.2f, 2.6f), new Color(1f, 0.93f, 0.82f), 3.2f);
        key.spotAngle = 50f;
        Light back = AddLight(LightType.Spot, new Vector3(-1.4f, 2.8f, -2.4f), new Color(0.35f, 0.85f, 1f), 5f);
        back.spotAngle = 55f;
        Light back2 = AddLight(LightType.Spot, new Vector3(1.8f, 2.2f, -2.2f), new Color(1f, 0.5f, 0.25f), 3.5f);
        back2.spotAngle = 55f;
        AddLight(LightType.Point, new Vector3(0f, 1.2f, 3f), new Color(0.75f, 0.8f, 1f), 0.9f);

        Texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        Texture.antiAliasing = 4;
        Texture.Create();

        GameObject cg = new GameObject("StageCamera");
        cg.transform.SetParent(transform, false);
        cg.transform.localPosition = new Vector3(0f, 1.2f, 4.4f);
        cam = cg.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.fieldOfView = 30f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 40f;
        cam.allowHDR = false;
        cam.allowMSAA = true;
        cam.depth = -50f;
        cam.targetTexture = Texture;
        cg.transform.LookAt(transform.position + new Vector3(0f, 0.95f, 0f));

        if (anim != null && heroId != null) signature = HeroIdle.ForStage(anim.gameObject, heroId, cam);

        pivot.localPosition = Vector3.up * 2.6f;
        pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale)
    {
        GameObject g = GameObject.CreatePrimitive(t);
        DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    Light AddLight(LightType type, Vector3 pos, Color c, float intensity)
    {
        GameObject g = new GameObject("Light");
        g.transform.SetParent(transform, false);
        g.transform.localPosition = pos;
        g.transform.LookAt(transform.position + Vector3.up);
        Light l = g.AddComponent<Light>();
        l.type = type;
        l.color = c;
        l.intensity = intensity;
        l.range = 12f;
        l.renderMode = LightRenderMode.ForcePixel;
        l.shadows = LightShadows.None;
        return l;
    }

    public void Drag(float dx)
    {
        spinVel = -dx * 12f;
        yaw -= dx * 0.4f;
        idleSpin = 2.5f;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        age += dt;

        float drop = Mathf.Clamp01(age / 0.55f);
        float bounce = drop < 1f ? (1f - drop) * (1f - drop) * 2.6f : 0f;
        if (drop >= 1f && age < 0.9f) bounce = -Mathf.Sin((age - 0.55f) / 0.35f * Mathf.PI) * 0.05f;
        pivot.localPosition = Vector3.up * bounce;

        if (idleSpin > 0f) idleSpin -= dt;
        else yaw += dt * 16f;
        yaw += spinVel * dt;
        spinVel = Mathf.Lerp(spinVel, 0f, dt * 4f);
        pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);

        float pulse = 0.75f + 0.25f * Mathf.Sin(age * 3f);
        ringMat.color = new Color(0.3f * pulse, 0.9f * pulse, 1f, 1f);
        ring.localScale = new Vector3(2.6f + 0.05f * Mathf.Sin(age * 3f), 0.04f, 2.6f + 0.05f * Mathf.Sin(age * 3f));

        if (cam != null)
        {
            float d = 4.4f - Mathf.Min(age, 1.2f) * 0.35f;
            cam.transform.localPosition = new Vector3(Mathf.Sin(age * 0.4f) * 0.25f, 1.2f, d);
            cam.transform.LookAt(transform.position + new Vector3(0f, 0.95f, 0f));
        }

        if (anim == null || lib == null || lib.states.Length == 0 || age < 0.35f) return;
        timer -= dt;
        if (timer <= 0f) Next();
    }

    void Next()
    {
        step = (step + 1) % lib.states.Length;
        string state = lib.states[step];
        if (signature != null && state == "Pose")
        {
            timer = HeroIdle.LengthFor(signature.Style);
            anim.CrossFadeInFixedTime(state, 0.18f, 0, 0f);
            signature.Play(timer);
            if (OnAction != null) OnAction("Signature", HeroIdle.LabelFor(signature.Style));
            return;
        }
        float len = Mathf.Max(0.6f, lib.lengths[step]);
        if (state == "Run") len = Mathf.Clamp(len * 3f, 2f, 3.2f);
        if (state == "Pose") len = Mathf.Clamp(len, 1.2f, 2.2f);
        timer = len;
        anim.CrossFadeInFixedTime(state, 0.18f, 0, 0f);
        if (OnAction != null) OnAction(state, lib.labels[step]);
    }

    void LateUpdate()
    {
        if (body == null) return;
        Vector3 p = body.localPosition;
        p.x = bodyPos.x;
        p.z = bodyPos.z;
        bool airborne = step >= 0 && (lib.states[step] == "Jump" || lib.states[step] == "Leap");
        p.y = airborne ? Mathf.Max(bodyPos.y, p.y) : Mathf.Lerp(p.y, bodyPos.y, Time.unscaledDeltaTime * 10f);
        body.localPosition = p;
        body.localRotation = bodyRot;
    }

    void OnDestroy()
    {
        if (cam != null) cam.targetTexture = null;
        if (Texture != null)
        {
            Texture.Release();
            Destroy(Texture);
        }
    }
}
