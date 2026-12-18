using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class UsedModelRenderer
{
    const int Size = 512;
    const int Layer = 31;

    [MenuItem("Tools/Report/Render Used Models")]
    public static void Run()
    {
        var roots = new List<string>();
        roots.AddRange(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path));
        roots.AddRange(AssetDatabase.FindAssets("", new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.Contains("/Resources/") && !AssetDatabase.IsValidFolder(p)));

        var users = new Dictionary<string, HashSet<string>>();
        foreach (var r in roots.Distinct())
        {
            foreach (var d in AssetDatabase.GetDependencies(r, true))
            {
                if (!(AssetImporter.GetAtPath(d) is ModelImporter)) continue;
                if (!users.TryGetValue(d, out var set)) users[d] = set = new HashSet<string>();
                set.Add(Path.GetFileNameWithoutExtension(r));
            }
        }

        string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "BaoCao", "models");
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir, "*.png")) File.Delete(f);

        var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        var camGo = new GameObject("ModelCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.cullingMask = 1 << Layer;
        cam.fieldOfView = 28f;
        cam.targetTexture = rt;
        cam.enabled = false;
        cam.allowHDR = false;

        var key = MakeLight("Key", 1.15f);
        var fill = MakeLight("Fill", 0.55f);
        var rim = MakeLight("Rim", 0.6f);

        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;

        var black = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        var white = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        var csv = new StringBuilder("file,model,path,used_by\n");
        int i = 0, done = 0;

        try
        {
            foreach (var kv in users.OrderBy(k => Path.GetFileNameWithoutExtension(k.Key)))
            {
                i++;
                if (EditorUtility.DisplayCancelableProgressBar("Render Used Models", kv.Key, i / (float)users.Count)) break;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(kv.Key);
                if (prefab == null) continue;

                var go = Object.Instantiate(prefab);
                go.hideFlags = HideFlags.HideAndDontSave;
                go.transform.position = new Vector3(0f, -5000f, 0f);
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                foreach (var a in go.GetComponentsInChildren<Animator>(true)) a.enabled = false;

                var rends = go.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
                if (rends.Length == 0) { Object.DestroyImmediate(go); continue; }

                var b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                float rad = b.extents.magnitude;
                if (rad < 1e-4f) { Object.DestroyImmediate(go); continue; }

                cam.transform.rotation = Quaternion.Euler(22f, 145f, 0f);
                float dist = rad / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
                cam.transform.position = b.center - cam.transform.forward * dist;
                cam.nearClipPlane = Mathf.Max(0.001f, dist - rad * 2f);
                cam.farClipPlane = dist + rad * 2f;
                key.transform.rotation = cam.transform.rotation * Quaternion.Euler(30f, -35f, 0f);
                fill.transform.rotation = cam.transform.rotation * Quaternion.Euler(10f, 40f, 0f);
                rim.transform.rotation = cam.transform.rotation * Quaternion.Euler(20f, 170f, 0f);

                Grab(cam, rt, Color.black, black);
                Grab(cam, rt, Color.white, white);
                Object.DestroyImmediate(go);

                var outTex = Compose(black, white);
                if (outTex == null) continue;

                string name = Path.GetFileNameWithoutExtension(kv.Key);
                string file = $"{++done:000}_{Sanitize(name)}.png";
                File.WriteAllBytes(Path.Combine(dir, file), outTex.EncodeToPNG());
                Object.DestroyImmediate(outTex);
                csv.AppendLine($"{file},{name},{kv.Key},{string.Join(" ", kv.Value.Take(6))}");
            }
        }
        finally
        {
            RenderSettings.fog = fog;
            EditorUtility.ClearProgressBar();
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(key.gameObject);
            Object.DestroyImmediate(fill.gameObject);
            Object.DestroyImmediate(rim.gameObject);
            rt.Release();
            Object.DestroyImmediate(black);
            Object.DestroyImmediate(white);
        }

        File.WriteAllText(Path.Combine(dir, "models.csv"), csv.ToString());
        File.WriteAllText(Path.Combine(dir, "done.txt"), $"{done} models rendered from {users.Count} used model files");
        Debug.Log($"[UsedModelRenderer] {done} PNG -> {dir}");
        EditorUtility.RevealInFinder(Path.Combine(dir, "done.txt"));
    }

    static Light MakeLight(string n, float intensity)
    {
        var go = new GameObject("ModelLight_" + n) { hideFlags = HideFlags.HideAndDontSave };
        var l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = intensity;
        l.cullingMask = 1 << Layer;
        l.shadows = LightShadows.None;
        return l;
    }

    static void Grab(Camera cam, RenderTexture rt, Color bg, Texture2D into)
    {
        cam.backgroundColor = bg;
        cam.Render();
        RenderTexture.active = rt;
        into.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        into.Apply();
    }

    static Texture2D Compose(Texture2D black, Texture2D white)
    {
        var pb = black.GetPixels32();
        var pw = white.GetPixels32();
        var res = new Color32[pb.Length];
        int minX = Size, minY = Size, maxX = -1, maxY = -1;
        for (int k = 0; k < pb.Length; k++)
        {
            float diff = ((pw[k].r - pb[k].r) + (pw[k].g - pb[k].g) + (pw[k].b - pb[k].b)) / (3f * 255f);
            float a = Mathf.Clamp01(1f - diff);
            if (a < 0.02f) { res[k] = new Color32(0, 0, 0, 0); continue; }
            res[k] = new Color32(
                (byte)Mathf.Clamp(pb[k].r / a, 0, 255),
                (byte)Mathf.Clamp(pb[k].g / a, 0, 255),
                (byte)Mathf.Clamp(pb[k].b / a, 0, 255),
                (byte)(a * 255));
            int x = k % Size, y = k / Size;
            if (x < minX) minX = x; if (x > maxX) maxX = x;
            if (y < minY) minY = y; if (y > maxY) maxY = y;
        }
        if (maxX < 0) return null;
        int pad = 8;
        minX = Mathf.Max(0, minX - pad); minY = Mathf.Max(0, minY - pad);
        maxX = Mathf.Min(Size - 1, maxX + pad); maxY = Mathf.Min(Size - 1, maxY + pad);
        int w = maxX - minX + 1, h = maxY - minY + 1;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var crop = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                crop[y * w + x] = res[(y + minY) * Size + x + minX];
        tex.SetPixels32(crop);
        tex.Apply();
        return tex;
    }

    static string Sanitize(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_');
    }
}
