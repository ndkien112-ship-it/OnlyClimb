using UnityEngine;

public class CameraFX : MonoBehaviour
{
    static CameraFX instance;

    float trauma;
    float punch;
    float seed;
    Camera target;
    Vector3 savedPos;
    Quaternion savedRot;
    float savedFov;
    bool applied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        GameObject g = new GameObject("CameraFX");
        DontDestroyOnLoad(g);
        instance = g.AddComponent<CameraFX>();
    }

    public static void Explosion(Vector3 at, float radius)
    {
        if (instance == null || !GameSettings.CameraShake) return;
        PlayerController pc = FindObjectOfType<PlayerController>();
        Vector3 from = pc != null ? pc.transform.position : (Camera.main != null ? Camera.main.transform.position : at);
        float d = Vector3.Distance(from, at);
        float reach = Mathf.Max(6f, radius * 6f);
        if (d > reach) return;
        float k = 1f - d / reach;
        bool hit = d <= radius * 1.3f;
        instance.trauma = Mathf.Clamp01(Mathf.Max(instance.trauma, hit ? 1f : 0.25f + 0.6f * k));
        instance.punch = Mathf.Max(instance.punch, hit ? 1f : k * 0.6f);
    }

    void OnEnable()
    {
        seed = Random.value * 100f;
        Camera.onPreCull += PreCull;
        Camera.onPostRender += PostRender;
    }

    void OnDisable()
    {
        Camera.onPreCull -= PreCull;
        Camera.onPostRender -= PostRender;
    }

    void Update()
    {
        trauma = Mathf.Max(0f, trauma - Time.deltaTime * 1.4f);
        punch = Mathf.Max(0f, punch - Time.deltaTime * 1.6f);
    }

    void PreCull(Camera c)
    {
        if (c != Camera.main || (trauma <= 0f && punch <= 0f) || Time.timeScale <= 0f) return;
        target = c;
        savedPos = c.transform.position;
        savedRot = c.transform.rotation;
        savedFov = c.fieldOfView;
        applied = true;

        float s = trauma * trauma;
        float t = Time.time * 22f;
        Vector3 off = new Vector3(Mathf.PerlinNoise(seed, t) - 0.5f, Mathf.PerlinNoise(seed + 10f, t) - 0.5f, 0f) * 2f * 0.45f * s;
        Vector3 rot = new Vector3(Mathf.PerlinNoise(seed + 20f, t) - 0.5f, Mathf.PerlinNoise(seed + 30f, t) - 0.5f, Mathf.PerlinNoise(seed + 40f, t) - 0.5f) * 2f * 3.5f * s;
        c.transform.position = savedPos + savedRot * off;
        c.transform.rotation = savedRot * Quaternion.Euler(rot);

        float p = punch > 0.75f ? Mathf.InverseLerp(1f, 0.75f, punch) : Mathf.SmoothStep(0f, 1f, punch / 0.75f);
        c.fieldOfView = savedFov * (1f - 0.2f * p);
    }

    void PostRender(Camera c)
    {
        if (!applied || c != target) return;
        applied = false;
        c.transform.SetPositionAndRotation(savedPos, savedRot);
        c.fieldOfView = savedFov;
    }
}
