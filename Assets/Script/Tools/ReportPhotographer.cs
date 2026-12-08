#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ReportPhotographer : MonoBehaviour
{
    public static string Folder { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../BaoCao/shots")); } }
    const int W = 1600, H = 900;
    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    static readonly string[] Targets =
    {
        "SpikeTrap", "JumpPad", "HammerSmash", "BladeSpinner", "SawRunner", "CrossbowTurret", "BombMortar",
        "WindJet", "GuillotineTrap", "SpikeRoller", "RollingBarrelSpawner", "SpringLauncher", "OilSlick",
        "PunchTrap", "SpinBlade", "SpikeBlockSpinner", "FlameJet", "CartRide", "KeyDoor",
        "Checkpoint", "ChaserMonster", "CoinPickup", "PowerUpPickup"
    };

    Camera cam;
    Transform player;
    readonly List<string> log = new List<string>();

    public static bool RewardsOnly;

    public static void BeginRewards()
    {
        RewardsOnly = true;
        Begin();
    }

    public static void Begin()
    {
        if (FindObjectOfType<ReportPhotographer>() != null) return;
        GameObject g = new GameObject("ReportPhotographer");
        DontDestroyOnLoad(g);
        g.AddComponent<ReportPhotographer>();
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(Folder);
        if (RewardsOnly)
        {
            RewardsOnly = false;
            yield return RewardShots();
            yield break;
        }
        foreach (string f in Directory.GetFiles(Folder, "*.png")) File.Delete(f);
        string done = Path.Combine(Folder, "done.txt");
        if (File.Exists(done)) File.Delete(done);

        if (!SceneManager.GetActiveScene().name.ToLower().Contains("menu"))
        {
            SceneManager.LoadScene("Main menu");
            yield return Wait(1f);
        }
        yield return Wait(3f);
        yield return Grab("01_main_menu");

        ShopUI shop = FindObjectOfType<ShopUI>(true);
        if (shop != null)
        {
            shop.Open();
            yield return Wait(1.5f);
            yield return Grab("02_shop");
            foreach (string key in new[] { "boss", "doozy", "vegas" })
            {
                ShopItem hero = FindHero(key);
                if (hero == null) continue;
                shop.ShowHero(hero, true);
                yield return Wait(key == "boss" ? 4.5f : 3.5f);
                yield return Grab("03_showcase_" + key);
                Call(shop, "CloseShowcase");
                yield return Wait(0.5f);
            }
            SimulatedAdView.Open(6f, ok => { });
            yield return Wait(1.2f);
            yield return Grab("04_ad_view");
            SimulatedAdView ad = FindObjectOfType<SimulatedAdView>();
            if (ad != null) Call(ad, "Close", false);
            yield return Wait(0.5f);
            shop.Close();
            yield return Wait(0.5f);
        }

        SettingsUI settings = SettingsUI.Instance;
        if (settings != null)
        {
            settings.Open();
            for (int i = 0; i < 4; i++)
            {
                Call(settings, "ShowTab", i);
                yield return Wait(0.8f);
                yield return Grab("05_settings_tab" + i);
            }
            settings.Close();
            yield return Wait(0.5f);
        }

        SceneManager.LoadScene("SampleScene");
        yield return Wait(2.5f);
        yield return Grab("06_intro_a");
        yield return Wait(4f);
        yield return Grab("06_intro_b");
        yield return Wait(4f);
        yield return Grab("06_intro_c");
        float timeout = 70f;
        while (IntroCinematic.Playing && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
        yield return Wait(2.5f);

        PlayerController pc = FindObjectOfType<PlayerController>();
        player = pc != null ? pc.transform : null;
        yield return Grab("07_gameplay_hud");

        PauseMenu pause = FindObjectOfType<PauseMenu>();
        if (pause != null)
        {
            pause.Pause();
            yield return Wait(0.8f);
            yield return Grab("08_pause");
            pause.Resume();
            yield return Wait(0.5f);
        }

        cam = Rig();
        if (player != null)
        {
            Vector3 p = player.position, f = Flat(player.forward);
            Look(p - f * 16f + Vector3.up * 9f, p + f * 8f + Vector3.up * 3f);
            Shoot("10_level1_overview");
            Look(p - f * 3.5f + Vector3.up * 2.2f, p + f * 25f + Vector3.up * 14f);
            Shoot("10_level1_route");
            Look(p + f * 3.2f + Vector3.up * 1.6f, p + Vector3.up * 1.1f);
            Shoot("11_player_front");
        }

        foreach (string t in Targets)
        {
            Type type = Type.GetType(t + ", Assembly-CSharp");
            if (type == null) continue;
            UnityEngine.Object[] all = FindObjectsOfType(type);
            if (all.Length == 0) continue;
            Component best = null;
            float bestD = float.MaxValue;
            foreach (UnityEngine.Object o in all)
            {
                Component c = o as Component;
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                float d = player != null ? Vector3.Distance(c.transform.position, player.position) : 0f;
                if (d < bestD) { bestD = d; best = c; }
            }
            if (best == null) continue;
            Bounds b = BoundsOf(best.transform);
            float mul = t == "ChaserMonster" || t == "CoinPickup" || t == "PowerUpPickup" ? 4.5f : 2.4f;
            Frame(b, best.transform, 22f, mul);
            yield return Wait(0.15f);
            Shoot("20_" + t);
        }

        yield return HeroIdle("boss");
        yield return HeroIdle("doozy");
        yield return HeroIdle("elf");
        ShopItem def = ShopCatalog.Get(ShopCatalog.DefaultIdFor(ShopCategory.Character));
        if (player != null) CharacterSkins.Apply(player.gameObject, def);

        SkyLife sky = FindObjectOfType<SkyLife>();
        if (sky != null && player != null)
        {
            Call(sky, "SpawnFlock");
            yield return Wait(5f);
            Component flock = FindAny("SkyFlock");
            if (flock != null) { Look(player.position + Vector3.up * 2f, BoundsOf(flock.transform).center); Shoot("30_birds"); }
            Call(sky, "SpawnPlane");
            yield return Wait(9f);
            Component plane = FindAny("SkyPlane");
            if (plane != null) { Look(player.position + Vector3.up * 2f, plane.transform.position); Shoot("31_plane"); }
            SkyMeteor.Launch(sky, player);
            yield return Wait(9f);
            Component met = FindAny("SkyMeteor");
            if (met != null) { Look(player.position + Vector3.up * 2f, met.transform.position); Shoot("32_meteor_fall"); }
            float wait = 25f;
            Component impact = null;
            while (wait > 0f && (impact = FindAny("SkyMeteorImpact")) == null) { wait -= 0.25f; yield return Wait(0.25f); }
            if (impact != null)
            {
                yield return Wait(1.6f);
                Look(player.position + Vector3.up * 2f, impact.transform.position + Vector3.up * 60f);
                Shoot("33_meteor_impact");
            }
        }

        ShrinkingZone zone = FindObjectOfType<ShrinkingZone>();
        if (zone != null)
        {
            Call(zone, "Begin");
            yield return Wait(1.5f);
            Vector3 c = zone.center != null ? zone.center.position : zone.transform.position;
            Vector3 s = zone.startPoint != null ? zone.startPoint.position : c;
            Look(s + new Vector3(-30f, 25f, -30f), s + Vector3.up * 5f);
            Shoot("40_level2_overview");
            Look(c + new Vector3(0f, 90f, -110f), c);
            Shoot("41_shrinking_zone");
        }

        DayNightCycle dn = FindObjectOfType<DayNightCycle>();
        if (dn != null && player != null)
        {
            FieldInfo te = typeof(DayNightCycle).GetField("timeElapsed", Any);
            float day = Mathf.Max(1f, dn.daySeconds), night = Mathf.Max(1f, dn.nightSeconds);
            te.SetValue(null, day + night * 0.5f - dn.morningAngle / 180f * day);
            yield return Wait(0.6f);
            Vector3 p = player.position, f = Flat(player.forward);
            Look(p - f * 16f + Vector3.up * 9f, p + f * 8f + Vector3.up * 3f);
            Shoot("50_night");
            te.SetValue(null, 0f);
        }

        File.WriteAllText(done, string.Join("\n", log.ToArray()));
        Debug.Log("[ReportPhotographer] Done: " + log.Count + " shots in " + Folder);
        Destroy(cam.gameObject);
        Destroy(gameObject);
    }

    IEnumerator RewardShots()
    {
        string done = Path.Combine(Folder, "done.txt");
        if (File.Exists(done)) File.Delete(done);
        if (!SceneManager.GetActiveScene().name.ToLower().Contains("menu"))
        {
            SceneManager.LoadScene("Main menu");
            yield return Wait(1f);
        }
        yield return Wait(3f);
        RewardsUI ui = RewardsUI.Instance;
        if (ui != null)
        {
            RewardBook.Demo(true);
            ui.CloseDaily();
            ui.CloseQuests();
            yield return Wait(1f);
            yield return Grab("60_menu_tiles");
            ui.OpenDaily();
            yield return Wait(1.2f);
            yield return Grab("61_daily");
            ui.CloseDaily();
            ui.OpenQuests();
            ui.ShowQuestTab(0);
            yield return Wait(1.2f);
            yield return Grab("62_quests_daily");
            ui.ShowQuestTab(1);
            yield return Wait(1f);
            yield return Grab("63_achievements");
            ui.CloseQuests();
            ui.PreviewToast(RewardBook.Achievements[7]);
            yield return Wait(0.9f);
            yield return Grab("64_toast");
            yield return Wait(3f);
            RewardBook.Demo(false);
        }
        File.WriteAllText(done, string.Join("\n", log.ToArray()));
        Debug.Log("[ReportPhotographer] Done: " + log.Count + " reward shots in " + Folder);
        Destroy(gameObject);
    }

    IEnumerator HeroIdle(string key)
    {
        ShopItem hero = FindHero(key);
        if (hero == null || player == null) yield break;
        CharacterSkins.Apply(player.gameObject, hero);
        yield return Wait(5.5f);
        Vector3 p = player.position, f = Flat(player.forward);
        Look(p + f * 3f + Flat(player.right) * 0.8f + Vector3.up * 1.7f, p + Vector3.up * 1.15f);
        Shoot("25_idle_" + key);
    }

    static ShopItem FindHero(string key)
    {
        foreach (ShopItem i in ShopCatalog.Items)
            if (i.category == ShopCategory.Character && i.id.ToLowerInvariant().Contains(key)) return i;
        return null;
    }

    static object Call(object o, string m, params object[] a)
    {
        MethodInfo mi = o.GetType().GetMethod(m, Any);
        return mi != null ? mi.Invoke(o, a) : null;
    }

    static Component FindAny(string type)
    {
        Type t = Type.GetType(type + ", Assembly-CSharp");
        return t != null ? FindObjectOfType(t) as Component : null;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized; }

    static IEnumerator Wait(float s)
    {
        float t = 0f;
        while (t < s) { t += Time.unscaledDeltaTime; yield return null; }
    }

    IEnumerator Grab(string name)
    {
        yield return new WaitForEndOfFrame();
        Texture2D t = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(Folder, name + ".png"), t.EncodeToPNG());
        Destroy(t);
        log.Add(name);
    }

    Camera Rig()
    {
        Camera src = Camera.main;
        GameObject go = Instantiate(src.gameObject);
        go.name = "ReportCam";
        foreach (Behaviour b in go.GetComponentsInChildren<Behaviour>(true))
        {
            if (b is Camera) continue;
            if (b.GetType().Name == "PostProcessLayer") continue;
            b.enabled = false;
        }
        foreach (AudioListener l in go.GetComponentsInChildren<AudioListener>(true)) Destroy(l);
        Camera c = go.GetComponent<Camera>();
        c.enabled = false;
        c.fieldOfView = 55f;
        c.farClipPlane = Mathf.Max(c.farClipPlane, 3000f);
        DontDestroyOnLoad(go);
        return c;
    }

    void Look(Vector3 from, Vector3 at)
    {
        cam.transform.position = from;
        cam.transform.rotation = Quaternion.LookRotation((at - from).normalized, Vector3.up);
    }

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

    void Frame(Bounds b, Transform root, float pitch, float mul)
    {
        float r = Mathf.Max(0.6f, b.extents.magnitude);
        float d = Mathf.Clamp(r * mul, 3.5f, 60f);
        Vector3 c = b.center;
        float baseYaw = 0f;
        if (player != null)
        {
            Vector3 tp = Flat(player.position - c);
            baseYaw = Mathf.Atan2(tp.x, tp.z) * Mathf.Rad2Deg;
        }
        Vector3 pick = Vector3.zero;
        bool found = false;
        for (int i = 0; i < 8 && !found; i++)
        {
            float yaw = baseYaw + (i % 2 == 0 ? 1 : -1) * 45f * ((i + 1) / 2);
            Vector3 dir = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
            Vector3 pos = c - dir * d;
            if (i == 0) pick = pos;
            if (Physics.CheckSphere(pos, 0.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
            RaycastHit hit;
            if (Physics.Linecast(pos, c, out hit, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(root) && (player == null || !hit.transform.IsChildOf(player))) continue;
            pick = pos;
            found = true;
        }
        Look(pick, c);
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
