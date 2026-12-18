#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ReportMediaCapture : MonoBehaviour
{
    public static string Folder { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../BaoCao/media")); } }
    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    const int W = 1600, H = 900, Fps = 25;

    static readonly string[] Landmarks =
    {
        "Checkpoint", "JumpPad", "HammerSmash", "BladeSpinner", "SawRunner", "CrossbowTurret", "BombMortar", "WindJet",
        "GuillotineTrap", "SpikeRoller", "RollingBarrelSpawner", "SpringLauncher", "OilSlick", "PunchTrap", "SpinBlade",
        "SpikeBlockSpinner", "FlameJet", "CartRide", "KeyPickup", "DoorExit", "SpikeTrap", "ChaserMonster"
    };

    readonly List<string> log = new List<string>();
    Camera cam;
    PlayerController pc;
    FileStream video;

    public static void Begin()
    {
        if (FindObjectOfType<ReportMediaCapture>() != null) return;
        GameObject g = new GameObject("ReportMediaCapture");
        DontDestroyOnLoad(g);
        g.AddComponent<ReportMediaCapture>();
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(Folder);
        foreach (string f in Directory.GetFiles(Folder)) File.Delete(f);
        string scene = "SampleScene";
        string bestKey = "oc_best_" + scene;
        bool hadBest = PlayerPrefs.HasKey(bestKey);
        float best = PlayerPrefs.GetFloat(bestKey, -1f);
        int reached = PlayerPrefs.GetInt("oc_level_reached", 0);
        bool hadReached = PlayerPrefs.HasKey("oc_level_reached");
        RewardBook.Demo(true);

        Time.captureFramerate = Fps;
        OpenVideo("intro");
        SceneManager.LoadScene(scene);
        yield return null;
        yield return null;
        float guard = 90f;
        float after = 1.5f;
        float elapsed = 0f;
        bool seen = false;
        while (guard > 0f)
        {
            yield return RecordFrame();
            guard -= 1f / Fps;
            elapsed += 1f / Fps;
            if (IntroCinematic.Playing) seen = true;
            if ((seen || elapsed > 4f) && !IntroCinematic.Playing)
            {
                after -= 1f / Fps;
                if (after <= 0f) break;
            }
        }
        CloseVideo();
        Time.captureFramerate = 0;
        yield return Wait(1f);

        pc = FindObjectOfType<PlayerController>();
        cam = Rig();
        yield return Pickups();
        yield return Tour();

        DoorExit door = FindObjectOfType<DoorExit>();
        if (door != null && pc != null)
        {
            Bounds b = (Bounds)door.GetType().GetField("bounds", Any).GetValue(door);
            Vector3 spot = StandSpot(door, b);
            CharacterController cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.transform.position = spot;
            Vector3 look = new Vector3(b.center.x, spot.y, b.center.z) - spot;
            if (look.sqrMagnitude > 0.01f) pc.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            if (cc != null) cc.enabled = true;
            yield return Wait(0.5f);
            Time.captureFramerate = Fps;
            OpenVideo("door");
            for (int i = 0; i < Fps * 2; i++) yield return RecordFrame();
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(Folder, "s_door_prompt.png"), shot.EncodeToPNG());
            Destroy(shot);
            KeyDoorBoot.HasKey = true;
            IEnumerator open = Call(door, "Open") as IEnumerator;
            if (open != null) door.StartCoroutine(open);
            string start = SceneManager.GetActiveScene().name;
            float t = 0f;
            while (t < 25f && SceneManager.GetActiveScene().name == start && door != null)
            {
                yield return RecordFrame();
                t += 1f / Fps;
            }
            CloseVideo();
            Time.captureFramerate = 0;
        }

        if (hadBest) PlayerPrefs.SetFloat(bestKey, best); else PlayerPrefs.DeleteKey(bestKey);
        if (hadReached) PlayerPrefs.SetInt("oc_level_reached", reached); else PlayerPrefs.DeleteKey("oc_level_reached");
        PlayerPrefs.Save();
        RewardBook.Demo(false);
        File.WriteAllText(Path.Combine(Folder, "done.txt"), string.Join("\n", log.ToArray()));
        Debug.Log("[ReportMediaCapture] Done: " + log.Count + " items in " + Folder);
        if (cam != null) Destroy(cam.gameObject);
        Destroy(gameObject);
    }

    Vector3 StandSpot(DoorExit door, Bounds b)
    {
        Vector3 f = door.transform.forward;
        f.y = 0f;
        f.Normalize();
        float r = Mathf.Max(b.extents.x, b.extents.z) + 1.6f;
        Vector3 best = b.center + f * r;
        float bestErr = float.MaxValue;
        foreach (Vector3 dir in new[] { f, -f, door.transform.right, -door.transform.right })
        {
            Vector3 d = dir;
            d.y = 0f;
            Vector3 probe = new Vector3(b.center.x, b.min.y + 3f, b.center.z) + d.normalized * r;
            RaycastHit hit;
            if (!Physics.Raycast(probe, Vector3.down, out hit, 10f, ~0, QueryTriggerInteraction.Ignore)) continue;
            float err = Mathf.Abs(hit.point.y - b.min.y);
            if (err < bestErr) { bestErr = err; best = hit.point + Vector3.up * 0.1f; }
        }
        return best;
    }

    IEnumerator Pickups()
    {
        if (pc == null) yield break;
        List<Component> coins = Find("CoinPickup");
        List<Component> powers = Find("PowerUpPickup");
        int n = 0;
        foreach (Component c in Spread(coins, 2)) { Close(c, "s_coin_" + (++n)); yield return null; }
        n = 0;
        foreach (Component c in Spread(powers.Where(p => ((PowerUpPickup)p).type == PowerUpType.SpeedPotion).ToList(), 2)) { Close(c, "s_energy_" + (++n)); yield return null; }
        n = 0;
        foreach (Component c in Spread(powers.Where(p => ((PowerUpPickup)p).type == PowerUpType.SpringMushroom).ToList(), 2)) { Close(c, "s_mushroom_" + (++n)); yield return null; }
    }

    void Close(Component c, string name)
    {
        Bounds b = BoundsOf(c.transform);
        float r = Mathf.Max(0.4f, b.extents.magnitude);
        Vector3 to = pc != null ? Flat(pc.transform.position - b.center) : Vector3.forward;
        Vector3 pos = b.center + Quaternion.Euler(0f, 35f, 0f) * to * Mathf.Clamp(r * 4.5f, 2.2f, 8f) + Vector3.up * r * 1.2f;
        Look(pos, b.center + Vector3.up * r * 0.1f);
        cam.fieldOfView = 40f;
        Shoot(name);
        Vector3 wide = b.center + Quaternion.Euler(0f, -50f, 0f) * to * Mathf.Clamp(r * 14f, 7f, 20f) + Vector3.up * Mathf.Clamp(r * 5f, 2.5f, 8f);
        Look(wide, b.center);
        cam.fieldOfView = 55f;
        Shoot(name + "_wide");
    }

    IEnumerator Tour()
    {
        List<Component> all = new List<Component>();
        foreach (string t in Landmarks) all.AddRange(Find(t));
        if (all.Count == 0) yield break;
        all.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
        Bounds world = new Bounds(all[0].transform.position, Vector3.one);
        foreach (Component c in all) world.Encapsulate(c.transform.position);
        Vector3 axis = world.center;
        float span = Mathf.Max(world.size.x, world.size.z, world.size.y * 0.6f);

        for (int i = 0; i < 6; i++)
        {
            float ang = i * 60f + 20f;
            Vector3 dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
            float hgt = Mathf.Lerp(world.min.y, world.max.y, i % 2 == 0 ? 0.35f : 0.75f);
            Look(axis + dir * span * 0.95f + Vector3.up * (hgt - axis.y + span * 0.12f), new Vector3(axis.x, hgt, axis.z));
            cam.fieldOfView = 60f;
            Shoot("t_orbit_" + (i + 1));
            yield return null;
        }

        int count = Mathf.Min(18, all.Count);
        for (int i = 0; i < count; i++)
        {
            Component c = all[Mathf.RoundToInt(i * (all.Count - 1f) / Mathf.Max(1, count - 1))];
            Bounds b = BoundsOf(c.transform);
            Vector3 outward = Flat(b.center - axis);
            float d = Mathf.Clamp(b.extents.magnitude * 3.2f, 9f, 28f);
            Vector3 side = Quaternion.Euler(0f, i % 2 == 0 ? 35f : -35f, 0f) * outward;
            Vector3 pos = b.center + side * d + Vector3.up * d * 0.45f;
            Look(pos, b.center + Vector3.up * 1f);
            cam.fieldOfView = 55f;
            Shoot(string.Format("t_route_{0:00}_{1}", i + 1, c.GetType().Name));
            yield return null;
        }

        List<Component> cps = Find("Checkpoint");
        cps.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
        for (int i = 0; i + 1 < cps.Count && i < 6; i++)
        {
            Vector3 a = cps[i].transform.position, b = cps[i + 1].transform.position;
            Vector3 dir = Flat(b - a);
            Look(a - dir * 5f + Vector3.up * 3f, Vector3.Lerp(a, b, 0.6f) + Vector3.up * 2f);
            cam.fieldOfView = 62f;
            Shoot("t_path_" + (i + 1));
            yield return null;
        }

        DayNightCycle dn = FindObjectOfType<DayNightCycle>();
        if (dn != null && pc != null)
        {
            FieldInfo te = typeof(DayNightCycle).GetField("timeElapsed", Any);
            if (te != null)
            {
                float day = Mathf.Max(1f, dn.daySeconds), night = Mathf.Max(1f, dn.nightSeconds);
                te.SetValue(null, day + night * 0.5f - dn.morningAngle / 180f * day);
                yield return Wait(0.8f);
                Vector3 p = pc.transform.position, f = Flat(pc.transform.forward);
                Look(p - f * 16f + Vector3.up * 9f, p + f * 8f + Vector3.up * 3f);
                Shoot("t_night_1");
                Look(axis + Vector3.forward * span + Vector3.up * span * 0.3f, axis);
                Shoot("t_night_2");
                te.SetValue(null, 0f);
                yield return Wait(0.5f);
            }
        }
    }

    static List<Component> Find(string type)
    {
        Type t = Type.GetType(type + ", Assembly-CSharp");
        List<Component> r = new List<Component>();
        if (t == null) return r;
        foreach (UnityEngine.Object o in FindObjectsOfType(t))
        {
            Component c = o as Component;
            if (c != null && c.gameObject.activeInHierarchy) r.Add(c);
        }
        return r;
    }

    static List<Component> Spread(List<Component> list, int n)
    {
        list.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
        List<Component> r = new List<Component>();
        if (list.Count == 0) return r;
        for (int i = 0; i < n && i < list.Count; i++) r.Add(list[Mathf.RoundToInt(i * (list.Count - 1f) / Mathf.Max(1, n - 1))]);
        return r.Distinct().ToList();
    }

    void OpenVideo(string name)
    {
        video = new FileStream(Path.Combine(Folder, name + ".mjpeg"), FileMode.Create);
        log.Add(name + ".mjpeg");
    }

    void CloseVideo()
    {
        if (video == null) return;
        video.Flush();
        video.Close();
        video = null;
    }

    IEnumerator RecordFrame()
    {
        yield return new WaitForEndOfFrame();
        if (video == null) yield break;
        Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
        byte[] jpg = t.EncodeToJPG(72);
        video.Write(jpg, 0, jpg.Length);
        Destroy(t);
    }

    static object Call(object o, string m, params object[] a)
    {
        MethodInfo mi = o.GetType().GetMethod(m, Any);
        return mi != null ? mi.Invoke(o, a) : null;
    }

    static IEnumerator Wait(float s)
    {
        float t = 0f;
        while (t < s) { t += Time.unscaledDeltaTime; yield return null; }
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized; }

    static Bounds BoundsOf(Transform t)
    {
        bool has = false;
        Bounds b = new Bounds(t.position, Vector3.one);
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || !r.enabled) continue;
            if (r.bounds.size.magnitude > 150f) continue;
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    Camera Rig()
    {
        Camera src = Camera.main;
        GameObject go = Instantiate(src.gameObject);
        go.name = "MediaCam";
        foreach (Behaviour b in go.GetComponentsInChildren<Behaviour>(true))
        {
            if (b is Camera) continue;
            if (b.GetType().Name == "PostProcessLayer") continue;
            b.enabled = false;
        }
        foreach (AudioListener l in go.GetComponentsInChildren<AudioListener>(true)) Destroy(l);
        Camera c = go.GetComponent<Camera>();
        c.enabled = false;
        c.farClipPlane = Mathf.Max(c.farClipPlane, 4000f);
        DontDestroyOnLoad(go);
        return c;
    }

    void Look(Vector3 from, Vector3 at)
    {
        cam.transform.position = from;
        cam.transform.rotation = Quaternion.LookRotation((at - from).normalized, Vector3.up);
    }

    void Shoot(string name)
    {
        RenderTexture rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
        cam.targetTexture = rt;
        cam.aspect = (float)W / H;
        cam.Render();
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D t = new Texture2D(W, H, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        t.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
        Destroy(t);
        log.Add(name);
    }
}
#endif
