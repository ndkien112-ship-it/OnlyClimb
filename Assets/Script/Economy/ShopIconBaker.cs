#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

public class ShopIconBaker : MonoBehaviour
{
    public const string RunFlag = "ShopIconBaker.Run";
    public const string DoneFlag = "ShopIconBaker.Done";
    public const string CountKey = "ShopIconBaker.Count";
    const int Layer = 31;
    const int Size = 256;

    Camera cam;
    RenderTexture rt;
    Texture2D read;
    Light key, rim;
    PlayerController pc;
    GameObject player;
    Animator anim;
    Transform model;
    readonly Vector3 studio = new Vector3(0f, 5000f, 0f);
    string folder;
    int baked;
    int total;
    string status = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!UnityEditor.SessionState.GetBool(RunFlag, false)) return;
        UnityEditor.SessionState.SetBool(RunFlag, false);
        new GameObject("ShopIconBaker").AddComponent<ShopIconBaker>();
    }

    IEnumerator Start()
    {
        status = "Preparing...";
        yield return new WaitForSeconds(1.2f);
        pc = FindObjectOfType<PlayerController>();
        if (pc == null)
        {
            Debug.LogError("ShopIconBaker: khong tim thay PlayerController trong scene.");
            UnityEditor.EditorApplication.isPlaying = false;
            yield break;
        }
        player = pc.gameObject;
        foreach (LavaRiser l in FindObjectsOfType<LavaRiser>()) l.enabled = false;
        pc.enabled = false;
        if (pc.Body != null) pc.Body.enabled = false;
        anim = player.GetComponentInChildren<Animator>();
        model = anim != null ? anim.transform : player.transform;
        player.transform.position = studio;
        Idle();
        Face(Vector3.forward);

        folder = Path.Combine(Application.dataPath, "Resources/ShopIcons");
        Directory.CreateDirectory(folder);
        rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 8;
        read = new Texture2D(Size, Size, TextureFormat.RGBA32, false);

        cam = new GameObject("Icon Camera").AddComponent<Camera>();
        cam.enabled = false;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.cullingMask = 1 << Layer;
        cam.fieldOfView = 26f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 300f;
        cam.allowHDR = false;
        cam.targetTexture = rt;

        key = StudioLight("Key", new Color(1f, 0.96f, 0.9f), 1.25f);
        rim = StudioLight("Rim", new Color(0.6f, 0.8f, 1f), 1.1f);

        foreach (ShopItem it in ShopCatalog.Items)
            if (Bakeable(it)) total++;

        foreach (ShopItem item in ShopCatalog.Items)
        {
            if (!Bakeable(item)) continue;
            status = item.displayName;
            ResetLook();
            switch (item.category)
            {
                case ShopCategory.Skin: yield return StartCoroutine(BakeSkin(item)); break;
                case ShopCategory.Character: yield return StartCoroutine(BakeCharacter(item)); break;
                case ShopCategory.Accessory: yield return StartCoroutine(BakeAccessory(item)); break;
                case ShopCategory.Pet: yield return StartCoroutine(BakePet(item)); break;
                case ShopCategory.Trail: yield return StartCoroutine(BakeTrail(item)); break;
                case ShopCategory.DeathVfx: yield return StartCoroutine(BakeDeath(item)); break;
            }
        }

        status = "Done!";
        UnityEditor.SessionState.SetBool(DoneFlag, true);
        UnityEditor.SessionState.SetInt(CountKey, baked);
        yield return new WaitForSeconds(0.5f);
        UnityEditor.EditorApplication.isPlaying = false;
    }

    static bool Bakeable(ShopItem it)
    {
        if (it.category == ShopCategory.Character && File.Exists("Assets/Resources/ShopIcons/" + it.id + ".png")) return false;
        return !it.id.EndsWith("_none") && it.id != ShopCatalog.DefaultDeathVfxId && it.category != ShopCategory.Item;
    }

    Light StudioLight(string n, Color c, float intensity)
    {
        Light l = new GameObject(n).AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = c;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        l.cullingMask = 1 << Layer;
        return l;
    }

    void ResetLook()
    {
        CharacterSkins.Apply(player, null);
        CosmeticFX.ApplySkin(player, ShopCatalog.Get(ShopCatalog.DefaultSkinId));
        CosmeticFX.ApplyTrail(player, ShopCatalog.Get(ShopCatalog.DefaultTrailId));
        CosmeticAccessory.Apply(player, ShopCatalog.Get(ShopCatalog.DefaultAccessoryId));
        CosmeticPet.Apply(player, ShopCatalog.Get(ShopCatalog.DefaultPetId));
        player.transform.position = studio;
        Face(Vector3.forward);
    }

    void Idle()
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in anim.parameters)
        {
            string n = p.name.ToLower();
            if (p.type == AnimatorControllerParameterType.Float) anim.SetFloat(p.name, 0f);
            else if (p.type == AnimatorControllerParameterType.Bool) anim.SetBool(p.name, n.Contains("ground"));
        }
    }

    void Face(Vector3 dir)
    {
        Vector3 f = CosmeticAccessory.TrueForward(anim, model);
        f.y = 0f;
        dir.y = 0f;
        if (f.sqrMagnitude < 1e-4f || dir.sqrMagnitude < 1e-4f) return;
        player.transform.Rotate(0f, Vector3.SignedAngle(f, dir, Vector3.up), 0f, Space.World);
    }

    static void SetLayer(GameObject g, int layer)
    {
        foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    static bool Measure(GameObject root, bool meshes, bool effects, out Bounds b)
    {
        b = new Bounds();
        bool any = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            bool fx = r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer;
            if (fx ? !effects : !meshes) continue;
            if (r.bounds.size.sqrMagnitude < 1e-6f) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return any;
    }

    IEnumerator Settle(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        yield return new WaitForEndOfFrame();
    }

    void Capture(string id, Bounds b, Vector3 dir, float tight = 1f)
    {
        dir.Normalize();
        float radius = Mathf.Max(0.1f, b.extents.magnitude);
        float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.92f * tight;
        cam.transform.position = b.center + dir * dist;
        cam.transform.LookAt(b.center);
        Vector3 right = cam.transform.right;
        key.transform.rotation = Quaternion.LookRotation((-dir + Vector3.down * 0.8f - right * 0.6f).normalized);
        rim.transform.rotation = Quaternion.LookRotation((dir * 1.2f + Vector3.down * 0.4f + right * 0.7f).normalized);

        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;
        cam.Render();
        RenderSettings.fog = fog;

        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        read.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        read.Apply();
        RenderTexture.active = prev;

        Color[] px = read.GetPixels();
        for (int i = 0; i < px.Length; i++)
        {
            Color c = px[i];
            float a = Mathf.Clamp01(Mathf.Max(c.a, Mathf.Max(c.r, Mathf.Max(c.g, c.b))));
            if (a > 0.002f) c = new Color(Mathf.Clamp01(c.r / a), Mathf.Clamp01(c.g / a), Mathf.Clamp01(c.b / a), a);
            else c = Color.clear;
            px[i] = c;
        }
        read.SetPixels(px);
        read.Apply();
        File.WriteAllBytes(Path.Combine(folder, id + ".png"), read.EncodeToPNG());
        baked++;
    }

    Bounds PlayerBounds()
    {
        Bounds b;
        if (!Measure(player, true, false, out b)) b = new Bounds(player.transform.position + Vector3.up, Vector3.one * 2f);
        return b;
    }

    IEnumerator BakeCharacter(ShopItem item)
    {
        CharacterSkins.Apply(player, item);
        yield return Settle(0.8f);
        SetLayer(player, Layer);
        Capture(item.id, PlayerBounds(), new Vector3(0.45f, 0.18f, 1f), 0.95f);
        SetLayer(player, 0);
    }

    IEnumerator BakeSkin(ShopItem item)
    {
        CosmeticFX.ApplySkin(player, item);
        yield return Settle(0.6f);
        SetLayer(player, Layer);
        Capture(item.id, PlayerBounds(), new Vector3(0.45f, 0.18f, 1f), 0.95f);
        SetLayer(player, 0);
    }

    IEnumerator BakeAccessory(ShopItem item)
    {
        CosmeticAccessory.Apply(player, item);
        bool back = item.id.Contains("wings") || item.id.Contains("jetpack") || item.id.Contains("scarf");
        if (back) Face(Vector3.back);
        yield return Settle(0.7f);
        SetLayer(player, Layer);
        Bounds pb = PlayerBounds();
        Transform acc = player.transform.Find(CosmeticAccessory.ObjectName);
        Bounds fb = new Bounds(new Vector3(pb.center.x, pb.max.y - pb.size.y * 0.3f, pb.center.z), new Vector3(pb.size.x, pb.size.y * 0.6f, pb.size.z));
        Bounds ab;
        if (acc != null && Measure(acc.gameObject, true, true, out ab)) fb.Encapsulate(ab);
        Capture(item.id, fb, back ? new Vector3(0.6f, 0.3f, 1f) : new Vector3(0.45f, 0.3f, 1f), 0.95f);
        SetLayer(player, 0);
    }

    IEnumerator BakePet(ShopItem item)
    {
        CosmeticPet.Apply(player, item);
        yield return Settle(1.4f);
        CosmeticPet pet = FindObjectOfType<CosmeticPet>();
        if (pet == null) yield break;
        SetLayer(pet.gameObject, Layer);
        Bounds b;
        if (!Measure(pet.gameObject, true, false, out b)) { SetLayer(pet.gameObject, 0); yield break; }
        Transform body = pet.transform.Find("Body");
        Vector3 f = body != null ? body.forward : pet.transform.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
        f.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, f);
        Capture(item.id, b, f + side * 0.75f + Vector3.up * 0.35f, 0.9f);
        SetLayer(pet.gameObject, 0);
    }

    IEnumerator BakeTrail(ShopItem item)
    {
        CosmeticFX.ApplyTrail(player, item);
        Vector3 a = studio + Vector3.left * 3f;
        Vector3 c = studio + Vector3.right * 1.2f;
        player.transform.position = a;
        Face(Vector3.right);
        yield return null;
        float t = 0f;
        while (t < 0.8f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 0.8f);
            player.transform.position = Vector3.Lerp(a, c, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.2f;
            yield return null;
        }
        Face(new Vector3(1f, 0f, 0.6f));
        yield return new WaitForEndOfFrame();
        SetLayer(player, Layer);
        Bounds b = PlayerBounds();
        Bounds fx;
        if (Measure(player, false, true, out fx))
        {
            fx.SetMinMax(Vector3.Max(fx.min, b.center - new Vector3(4.5f, 2.5f, 2.5f)), Vector3.Min(fx.max, b.center + new Vector3(4.5f, 3f, 2.5f)));
            b.Encapsulate(fx);
        }
        Capture(item.id, b, new Vector3(0.1f, 0.2f, 1f), 0.85f);
        SetLayer(player, 0);
    }

    IEnumerator BakeDeath(ShopItem item)
    {
        Vector3 at = studio + Vector3.right * 30f;
        CosmeticFX.PlayDeath(at, item);
        GameObject fx = GameObject.Find("DeathVFX_" + item.id);
        float wait = 0.3f;
        if (item.id.Contains("firework")) wait = 1.3f;
        else if (item.id.Contains("tomb")) wait = 1.3f;
        else if (item.id.Contains("blackhole")) wait = 0.9f;
        else if (item.id.Contains("soul")) wait = 0.8f;
        else if (item.id.Contains("lightning")) wait = 0.2f;
        else if (item.id.Contains("voxel") || item.id.Contains("stone")) wait = 0.2f;
        yield return Settle(wait);
        if (fx == null) yield break;
        SetLayer(fx, Layer);
        Bounds b;
        if (!Measure(fx, true, true, out b)) b = new Bounds(at + Vector3.up, Vector3.one * 2.5f);
        Vector3 lim = new Vector3(3.5f, 4f, 3.5f);
        Vector3 mid = b.center;
        b.SetMinMax(Vector3.Max(b.min, mid - lim), Vector3.Min(b.max, mid + lim));
        if (b.extents.magnitude < 0.8f) b.extents = Vector3.one * 0.8f;
        Capture(item.id, b, new Vector3(0.3f, 0.3f, 1f), 0.9f);
        Destroy(fx);
    }

    void OnGUI()
    {
        GUI.color = new Color(0f, 0f, 0f, 0.75f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUIStyle s = new GUIStyle(GUI.skin.label);
        s.fontSize = Mathf.RoundToInt(Screen.height * 0.04f);
        s.alignment = TextAnchor.MiddleCenter;
        s.normal.textColor = Color.white;
        GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "BAKING SHOP ICONS  " + baked + "/" + total + "\n" + status, s);
    }
}
#endif
