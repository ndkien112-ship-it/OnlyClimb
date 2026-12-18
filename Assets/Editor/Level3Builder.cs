using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Level3Builder
{
    const string Source = "Assets/Scenes/SampleScene.unity";
    const string Target = "Assets/Scenes/Level 3.unity";
    const string MatDir = "Assets/Materials/Level3";

    static readonly HashSet<string> Keep = new HashSet<string>
    {
        "AudioManager", "Canvas", "Directional Light", "EventSystem", "FreeLook Camera", "GameManager",
        "Main Camera", "PostFX Volume", "player"
    };

    static Dictionary<string, GameObject> templates;

    [MenuItem("Tools/Level 3/Build Level 3 Scene (Lost at Sea)")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Target) != null)
        {
            if (!EditorUtility.DisplayDialog("Level 3", "Scene \"Level 3\" đã tồn tại. Dựng lại từ đầu (ghi đè)?", "Dựng lại", "Hủy")) return;
            AssetDatabase.DeleteAsset(Target);
        }
        if (!AssetDatabase.CopyAsset(Source, Target))
        {
            EditorUtility.DisplayDialog("Level 3", "Không copy được SampleScene.", "OK");
            return;
        }
        Scene scene = EditorSceneManager.OpenScene(Target, OpenSceneMode.Single);
        GameObject[] roots = scene.GetRootGameObjects();
        templates = new Dictionary<string, GameObject>();
        foreach (GameObject g in roots)
        {
            string n = Regex.Replace(g.name, @"\s*\(\d+\)$", "");
            if (!templates.ContainsKey(n)) templates[n] = g;
        }

        Directory.CreateDirectory(MatDir);
        Material ocean = MatAsset("Ocean", Shader.Find("OnlyClimb/Ocean"), null);
        Material sky = MatAsset("Sky", Shader.Find("Skybox/Procedural"), null);
        sky.SetFloat("_SunSize", 0.045f);
        sky.SetFloat("_SunSizeConvergence", 6f);
        sky.SetFloat("_AtmosphereThickness", 1.05f);
        sky.SetColor("_SkyTint", new Color(0.46f, 0.58f, 0.74f));
        sky.SetColor("_GroundColor", new Color(0.12f, 0.27f, 0.36f));
        sky.SetFloat("_Exposure", 1.3f);
        Material wood = MatAsset("Wood", null, new Color(0.5f, 0.3f, 0.16f), 0.25f);
        Material woodLight = MatAsset("Wood Light", null, new Color(0.72f, 0.52f, 0.32f), 0.2f);
        Material rope = MatAsset("Rope", null, new Color(0.85f, 0.78f, 0.6f), 0.1f);
        AssetDatabase.SaveAssets();

        GameObject root = new GameObject("LEVEL 3 - LOST AT SEA");

        GameObject oc = new GameObject("Ocean");
        oc.transform.SetParent(root.transform, false);
        OceanSurface os = oc.AddComponent<OceanSurface>();
        os.material = ocean;

        GameObject boatGo = new GameObject("Lifeboat");
        boatGo.transform.SetParent(root.transform, false);
        boatGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        RowBoat boat = boatGo.AddComponent<RowBoat>();
        boat.wood = wood;
        boat.woodLight = woodLight;
        boat.rope = rope;
        boat.drift = new Vector3(0f, 0f, -0.35f);

        Material vcol = MatAsset("Vertex Color", Shader.Find("OnlyClimb/VertexColor"), null);
        vcol.SetFloat("_Glossiness", 0.15f);
        AssetDatabase.SaveAssets();
        dir = (new Vector3(60f, 0f, -620f)).normalized;
        right = Vector3.Cross(Vector3.up, dir);
        boatGo.transform.rotation = Quaternion.LookRotation(dir);

        GameObject yachtGo = Kenney("ship-ocean-liner", root.transform, P(623f, 0f), Mathf.Atan2(right.x, right.z) * Mathf.Rad2Deg, 82f, 0.16f, true);
        yachtGo.name = "Yacht";
        BoatRower rower = boatGo.AddComponent<BoatRower>();
        rower.goal = yachtGo.transform;
        rower.routeStart = Vector3.zero;
        rower.routeWidth = Lane;

        Transform hz = new GameObject("Sea Hazards").transform;
        hz.SetParent(root.transform, false);
        Random.InitState(3301);

        Container(hz, P(14f, 7f), 30f);
        Container(hz, P(22f, -9f), 110f);
        Rock(hz, vcol, P(45f, 12f), 4.5f);
        Rock(hz, vcol, P(58f, -3f), 3.5f);
        Rock(hz, vcol, P(70f, -16f), 5f);
        Buoy(hz, P(92f, 0f), 301, "THE REEF");

        List<Vector3> reef = Scatter(70, 100f, 212f, Lane - 3f, 10f);
        foreach (Vector3 p in reef) Rock(hz, vcol, p, Random.Range(2.5f, 4.6f));
        GameObject ghost = Kenney("ship-small-ghost", hz, P(158f, Lane + 14f), 35f, 30f, 0.45f, true);
        ghost.transform.rotation = Quaternion.Euler(8f, 35f, -18f);
        ghost.name = "Ghost Wreck";
        Pool(hz, P(205f, -24f), 12f);
        Buoy(hz, P(218f, 4f), 302, "THE MINEFIELD");

        for (int i = 0; i < 4; i++) Kenney("buoy", hz, P(232f, -30f + i * 20f), 0f, 1.6f, 0.3f, false).AddComponent<SeaFloat>();
        for (float a = 242f; a <= 330f; a += 8f)
            for (float s = -(Lane - 2f); s <= Lane - 2f; s += 8f)
            {
                if (Random.value < 0.45f) continue;
                SeaMine m = new GameObject("Sea Mine").AddComponent<SeaMine>();
                m.transform.SetParent(hz, false);
                m.transform.position = P(a + Random.Range(-2f, 2f), s + Random.Range(-2f, 2f));
                m.transform.rotation = Quaternion.LookRotation(right);
                m.material = vcol;
                if (Random.value < 0.25f) { m.sway = Random.Range(3f, 6f); m.swaySpeed = Random.Range(0.3f, 0.6f); }
            }
        Buoy(hz, P(346f, 0f), 303, "THE SHIPPING LANE");

        float[] lanes = { 370f, 396f, 422f };
        float[] spd = { 13f, 16f, 19f };
        string[] boats = { "boat-speed-a", "boat-speed-c", "boat-speed-e", "boat-speed-g", "boat-speed-i", "boat-speed-j" };
        for (int l = 0; l < lanes.Length; l++)
        {
            for (int k = 0; k < 2; k++)
            {
                GameObject sb = Kenney(boats[(l * 2 + k) % boats.Length], hz, P(lanes[l], 0f), 0f, 6.5f, 0.2f, false);
                Speedboat s = sb.AddComponent<Speedboat>();
                s.pointA = P(lanes[l], -(Lane + 8f));
                s.pointB = P(lanes[l], Lane + 8f);
                s.speed = spd[l];
                s.phase = k * 0.5f + l * 0.17f;
                s.length = 6.5f;
            }
            Kenney("buoy-flag", hz, P(lanes[l], -(Lane + 11f)), 0f, 2f, 0.3f, false).AddComponent<SeaFloat>();
            Kenney("buoy-flag", hz, P(lanes[l], Lane + 11f), 0f, 2f, 0.3f, false).AddComponent<SeaFloat>();
        }
        for (int i = 0; i < 5; i++)
        {
            GameObject c = Container(hz, P(Random.Range(380f, 438f), Random.Range(-(Lane - 4f), Lane - 4f)), Random.Range(0f, 360f));
            c.GetComponent<SeaFloat>().drift = right * Random.Range(-0.6f, 0.6f);
        }
        Buoy(hz, P(456f, 0f), 304, "SHARK WATERS");

        Shark(hz, vcol, P(505f, 8f));
        Shark(hz, vcol, P(560f, -14f));
        Pool(hz, P(522f, -30f), 12f);
        Pool(hz, P(575f, 27f), 11f);
        foreach (Vector3 p in Scatter(10, 470f, 598f, Lane - 3f, 14f)) Rock(hz, vcol, p, Random.Range(2.5f, 4.6f));

        Transform edge = new GameObject("Boundary Buoys").transform;
        edge.SetParent(root.transform, false);
        for (float a = 0f; a <= 610f; a += 18f)
            for (int sd = -1; sd <= 1; sd += 2)
            {
                GameObject bb = Kenney("buoy", edge, P(a, sd * (Lane + 1.5f)), 0f, 1.8f, 0.3f, false);
                bb.transform.localScale = Vector3.one * 1.3f;
                bb.AddComponent<SeaFloat>().span = 0.8f;
            }

        GameObject introGo = new GameObject("Level 3 Intro");
        introGo.transform.SetParent(root.transform, false);
        Level3Intro intro = introGo.AddComponent<Level3Intro>();
        intro.boat = boat;
        intro.yacht = yachtGo.transform;
        intro.markerHeight = 34f;
        intro.titleFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Matcha World.otf");

        GameObject player = templates.ContainsKey("player") ? templates["player"] : null;
        if (player != null)
        {
            Vector3 oldPos = player.transform.position;
            Vector3 spawn = boatGo.transform.TransformPoint(new Vector3(0f, 0.05f, -0.45f));
            player.transform.position = spawn;
            player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (string cam in new[] { "Main Camera", "FreeLook Camera" })
                if (templates.ContainsKey(cam))
                {
                    Transform t = templates[cam].transform;
                    t.position = spawn + new Vector3(0f, 2.6f, 5.5f);
                    t.LookAt(spawn + Vector3.up * 1.2f);
                }
        }

        foreach (GameObject g in roots)
            if (g != null && !Keep.Contains(g.name)) Object.DestroyImmediate(g);

        foreach (GameObject g in scene.GetRootGameObjects())
            if (g.name == "Directional Light")
            {
                foreach (DayNightCycle d in g.GetComponents<DayNightCycle>()) Object.DestroyImmediate(d);
                g.transform.rotation = Quaternion.Euler(16f, -35f, 0f);
                Light l = g.GetComponent<Light>();
                if (l != null)
                {
                    l.color = new Color(1f, 0.88f, 0.74f);
                    l.intensity = 1.25f;
                    l.shadows = LightShadows.Soft;
                    RenderSettings.sun = l;
                }
            }

        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1.1f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.66f, 0.75f, 0.83f);
        RenderSettings.fogStartDistance = 90f;
        RenderSettings.fogEndDistance = 1400f;
        DynamicGI.UpdateEnvironment();

        AddToBuild();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeObject = null;
        EditorUtility.DisplayDialog("Level 3", "Đã dựng xong scene Level 3 (Lost at Sea) và thêm vào Build Settings.\nBấm Play để xem đoạn mở đầu.", "OK");
    }

    const float Lane = 40f;

    static List<Vector3> Scatter(int count, float a0, float a1, float side, float minDist)
    {
        List<Vector3> pts = new List<Vector3>();
        float d = minDist;
        int tries = 0;
        while (pts.Count < count && d > 4f)
        {
            Vector3 p = P(Random.Range(a0, a1), Random.Range(-side, side));
            bool ok = true;
            foreach (Vector3 q in pts) if ((q - p).sqrMagnitude < d * d) { ok = false; break; }
            if (ok) pts.Add(p);
            if (++tries > 4000) { tries = 0; d *= 0.92f; }
        }
        return pts;
    }

    const string Kit = "Assets/ThirdParty/Sea/Models/FBX format/";
    static Vector3 dir, right;

    static Vector3 P(float along, float side)
    {
        return dir * along + right * side;
    }

    static GameObject Kenney(string model, Transform parent, Vector3 pos, float yaw, float length, float sinkFrac, bool meshColliders)
    {
        GameObject holder = new GameObject(model);
        holder.transform.SetParent(parent, false);
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + model + ".fbx");
        if (src == null)
        {
            Debug.LogWarning("Level3Builder: missing " + Kit + model + ".fbx");
            holder.transform.position = pos;
            return holder;
        }
        GameObject g = (GameObject)PrefabUtility.InstantiatePrefab(src);
        g.transform.SetParent(holder.transform, false);
        g.transform.localPosition = Vector3.zero;
        g.transform.localRotation = Quaternion.identity;
        g.transform.localScale = Vector3.one;
        Bounds b = Measure(g);
        float longest = Mathf.Max(b.size.x, b.size.z);
        float k = longest > 0.001f ? length / longest : 1f;
        g.transform.localScale = Vector3.one * k;
        if (b.size.x > b.size.z) g.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        b = Measure(g);
        g.transform.localPosition = new Vector3(-b.center.x, -b.min.y - b.size.y * sinkFrac, -b.center.z);
        if (meshColliders)
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        holder.transform.position = pos;
        holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return holder;
    }

    static Bounds Measure(GameObject g)
    {
        Renderer[] rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(g.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static GameObject Container(Transform parent, Vector3 pos, float yaw)
    {
        string[] names = { "cargo-container-a", "cargo-container-b", "cargo-container-c" };
        GameObject c = Kenney(names[Random.Range(0, names.Length)], parent, pos, yaw, 6f, 0.55f, false);
        Bounds b = Measure(c);
        BoxCollider bc = c.AddComponent<BoxCollider>();
        bc.center = c.transform.InverseTransformPoint(b.center);
        bc.size = new Vector3(2.4f, Mathf.Max(1.2f, b.size.y), 6f);
        SeaHazard h = c.AddComponent<SeaHazard>();
        h.minImpact = 3f;
        h.label = "CARGO CRASH";
        SeaFloat f = c.AddComponent<SeaFloat>();
        f.span = 2.5f;
        f.sink = 0.1f;
        return c;
    }

    static void Rock(Transform parent, Material m, Vector3 pos, float size)
    {
        GameObject g = new GameObject("Sea Rock");
        g.transform.SetParent(parent, false);
        g.transform.position = pos + Vector3.down * size * 0.25f;
        g.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        SeaRock r = g.AddComponent<SeaRock>();
        r.seed = Random.Range(1, 99999);
        r.size = new Vector3(size * Random.Range(0.8f, 1.3f), size * Random.Range(0.6f, 1f), size * Random.Range(0.8f, 1.3f));
        r.material = m;
        SeaHazard h = g.AddComponent<SeaHazard>();
        h.minImpact = 2.6f;
        h.label = "ROCKS";
    }

    static void Buoy(Transform parent, Vector3 pos, int order, string next)
    {
        GameObject b = Kenney("buoy-flag", parent, pos, 0f, 2.6f, 0.3f, false);
        b.name = "Checkpoint Buoy " + order;
        b.transform.localScale = Vector3.one * 1.6f;
        b.AddComponent<SeaFloat>();
        SeaBuoy sb = b.AddComponent<SeaBuoy>();
        sb.order = order;
        sb.zoneName = next;
    }

    static void Pool(Transform parent, Vector3 pos, float radius)
    {
        GameObject g = new GameObject("Whirlpool");
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        g.AddComponent<Whirlpool>().radius = radius;
    }

    static void Shark(Transform parent, Material m, Vector3 home)
    {
        GameObject g = new GameObject("Shark");
        g.transform.SetParent(parent, false);
        g.transform.position = home;
        g.AddComponent<Shark>().material = m;
    }

    static Material MatAsset(string name, Shader shader, Color? color, float gloss = 0.3f)
    {
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader != null ? shader : Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        else if (shader != null && m.shader != shader) m.shader = shader;
        if (color.HasValue)
        {
            m.color = color.Value;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static void AddToBuild()
    {
        List<EditorBuildSettingsScene> list = EditorBuildSettings.scenes.ToList();
        if (list.Any(s => s.path == Target)) return;
        list.Add(new EditorBuildSettingsScene(Target, true));
        EditorBuildSettings.scenes = list.ToArray();
    }
}
