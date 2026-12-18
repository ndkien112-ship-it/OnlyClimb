#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Level3Shots
{
    const int W = 1920, H = 1080;

    static string Folder
    {
        get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../BaoCao/shots_l3")); }
    }

    [MenuItem("Tools/Report/Level 3 Dump Objects")]
    public static void Dump()
    {
        Directory.CreateDirectory(Folder);
        var sb = new StringBuilder();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            Bounds b;
            bool has = Measure(root, out b);
            sb.AppendLine(root.name + " | " + root.transform.position.ToString("F1") + " | " + (has ? b.size.ToString("F1") : "-") + " | children " + root.transform.childCount);
        }
        File.WriteAllText(Path.Combine(Folder, "objects.txt"), sb.ToString());
        Debug.Log("Level3Shots dump done");
    }

    static bool Measure(GameObject go, out Bounds bounds)
    {
        bounds = new Bounds(go.transform.position, Vector3.zero);
        bool has = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!has) { bounds = r.bounds; has = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return has;
    }

    static GameObject Find(string name)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == name) return root;
            Transform t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
            if (t != null) return t.gameObject;
        }
        return null;
    }

    static void Shoot(string file, Vector3 pos, Vector3 look, float fov)
    {
        Camera main = Camera.main;
        GameObject go = new GameObject("shotcam");
        Camera cam = go.AddComponent<Camera>();
        if (main != null) cam.CopyFrom(main);
        cam.fieldOfView = fov;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 4000f;
        cam.transform.position = pos;
        cam.transform.LookAt(look);
        RenderTexture rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(Folder, file + ".png"), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        cam.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
    }

    static void Orbit(string name, string file, float yaw, float pitch, float distMul, float fov)
    {
        GameObject go = Find(name);
        if (go == null) { Debug.LogWarning("Level3Shots missing " + name); return; }
        Bounds b;
        if (!Measure(go, out b)) b = new Bounds(go.transform.position, Vector3.one * 6f);
        float dist = Mathf.Max(b.extents.magnitude * distMul, 8f);
        Quaternion q = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pos = b.center - q * Vector3.forward * dist;
        Shoot(file, pos, b.center, fov);
    }

    [MenuItem("Tools/Report/Level 3 Shoot")]
    public static void Run()
    {
        Directory.CreateDirectory(Folder);
        foreach (string f in Directory.GetFiles(Folder, "*.png")) File.Delete(f);
        Dump();
        Orbit("Lighthouse", "lighthouse_a", 200f, 8f, 1.5f, 55f);
        Orbit("Lighthouse", "lighthouse_b", 130f, 22f, 1.1f, 60f);
        Orbit("Shipwreck Graveyard", "graveyard_a", 20f, 22f, 1.1f, 60f);
        Orbit("Shipwreck Graveyard", "graveyard_b", 160f, 14f, 0.8f, 65f);
        Orbit("Zipline", "zipline_a", 60f, 12f, 1.0f, 60f);
        Orbit("Water Geyser", "geyser_a", 30f, 10f, 2.5f, 60f);
        Orbit("player", "player_a", 160f, 10f, 3.5f, 50f);
        Orbit("Sea Backdrop", "backdrop_a", 90f, 6f, 0.3f, 60f);
        Debug.Log("Level3Shots done");
    }

    static void At(string file, float px, float py, float pz, float lx, float ly, float lz, float fov)
    {
        Shoot(file, new Vector3(px, py, pz), new Vector3(lx, ly, lz), fov);
    }

    [MenuItem("Tools/Report/Level 3 Shoot 2")]
    public static void Run2()
    {
        Directory.CreateDirectory(Folder);
        At("w_geyser", -10f, 105f, -660f, 60f, 95f, -615f, 60f);
        At("w_ladder", 60f, 50f, -680f, 115f, 75f, -607f, 60f);
        At("w_lh_top", 220f, 255f, -585f, 195f, 215f, -604f, 70f);
        At("w_lh_base", 260f, 15f, -660f, 195f, 60f, -604f, 55f);
        At("w_zip", 700f, 50f, -560f, 200f, 200f, -604f, 50f);
        At("w_start", 700f, 60f, -600f, 765f, 25f, -535f, 65f);
        At("w_island", 840f, 45f, -585f, 810f, 15f, -530f, 60f);
        At("w_sea", 400f, 6f, -700f, 195f, 100f, -604f, 55f);
        At("w_top_down", 195f, 420f, -604f, 195f, 0f, -604f, 70f);
        Debug.Log("Level3Shots 2 done");
    }
}
#endif
