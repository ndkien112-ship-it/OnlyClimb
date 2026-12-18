#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ReportUIPhotographer : MonoBehaviour
{
    public static string Folder { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../BaoCao/shots_ui")); } }
    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    readonly List<string> log = new List<string>();

    public static void Begin()
    {
        if (FindObjectOfType<ReportUIPhotographer>() != null) return;
        GameObject g = new GameObject("ReportUIPhotographer");
        DontDestroyOnLoad(g);
        g.AddComponent<ReportUIPhotographer>();
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(Folder);
        foreach (string f in Directory.GetFiles(Folder, "*.png")) File.Delete(f);
        string done = Path.Combine(Folder, "done.txt");
        if (File.Exists(done)) File.Delete(done);

        if (!SceneManager.GetActiveScene().name.ToLower().Contains("menu"))
        {
            SceneManager.LoadScene("Main menu");
            yield return Wait(1f);
        }
        yield return Wait(3f);
        RewardsUI rewards = RewardsUI.Instance;
        RewardBook.Demo(true);
        if (rewards != null) { rewards.CloseDaily(); rewards.CloseQuests(); }
        yield return Wait(1f);
        yield return Grab("u01_menu");

        ShopUI shop = FindObjectOfType<ShopUI>(true);
        if (shop != null)
        {
            shop.Open();
            yield return Wait(1.5f);
            ShopCategory[] order = { ShopCategory.Character, ShopCategory.Skin, ShopCategory.Trail, ShopCategory.DeathVfx, ShopCategory.Accessory, ShopCategory.Pet, ShopCategory.Item };
            foreach (ShopCategory c in order)
            {
                Call(shop, "SwitchTab", c);
                yield return Wait(1f);
                yield return Grab("u03_shop_" + c);
            }
            ShopItem hero = FindHero("boss");
            if (hero != null)
            {
                Call(shop, "SwitchTab", ShopCategory.Character);
                shop.ShowHero(hero, true);
                yield return Wait(4.5f);
                yield return Grab("u04_showcase");
                Call(shop, "CloseShowcase");
                yield return Wait(0.5f);
            }
            SimulatedAdView.Open(6f, ok => { });
            yield return Wait(1.5f);
            yield return Grab("u05_ad");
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
                yield return Grab("u06_settings_" + i);
            }
            settings.Close();
            yield return Wait(0.5f);
        }

        if (rewards != null)
        {
            rewards.OpenDaily();
            yield return Wait(1.2f);
            yield return Grab("u07_daily");
            rewards.CloseDaily();
            rewards.OpenQuests();
            rewards.ShowQuestTab(0);
            yield return Wait(1.2f);
            yield return Grab("u08_quests");
            rewards.ShowQuestTab(1);
            yield return Wait(1f);
            yield return Grab("u09_achievements");
            rewards.CloseQuests();
            yield return Wait(0.5f);
        }

        QuitDialog.Show();
        yield return Wait(1f);
        yield return Grab("u10_quit");
        QuitDialog qd = FindObjectOfType<QuitDialog>();
        if (qd != null) Call(qd, "Close");
        yield return Wait(0.6f);
        RewardBook.Demo(false);

        SceneManager.LoadScene("SampleScene");
        yield return Wait(2.5f);
        yield return Grab("u11_intro_a");
        yield return Wait(5f);
        yield return Grab("u11_intro_b");
        float timeout = 70f;
        while (IntroCinematic.Playing && timeout > 0f) { timeout -= Time.unscaledDeltaTime; yield return null; }
        yield return Wait(2.5f);
        yield return Grab("u12_hud");

        PlayerController pc = FindObjectOfType<PlayerController>();
        if (pc != null)
        {
            pc.ApplySpeedBoost(1.5f, 14f);
            pc.ArmSpringJump();
            yield return Wait(1.2f);
            yield return Grab("u13_hud_boost");
        }

        CheckpointManager.ShowToast("CHECKPOINT 1", "+50 GOLD");
        yield return Wait(0.9f);
        yield return Grab("u14_toast_checkpoint");
        yield return Wait(3.5f);

        if (RewardsUI.Instance != null)
        {
            RewardsUI.Instance.PreviewToast(RewardBook.DailyPool[0]);
            yield return Wait(0.9f);
            yield return Grab("u15_quest_toast");
            yield return Wait(3.5f);
        }

        PauseMenu pause = FindObjectOfType<PauseMenu>();
        if (pause != null)
        {
            pause.Pause();
            yield return Wait(0.8f);
            yield return Grab("u16_pause");
            pause.Resume();
            yield return Wait(0.5f);
        }

        KeyPickup key = FindObjectOfType<KeyPickup>();
        if (key != null)
        {
            Set(key, "toast", 2.5f);
            yield return Wait(0.4f);
            yield return Grab("u17_key");
            yield return Wait(2.5f);
        }

        if (pc != null)
        {
            CheckpointManager.ShowToast("YOU ESCAPED!", "+500 GOLD");
            Vector3 f = pc.transform.forward;
            f.y = 0f;
            FireworksShow.Launch(pc.transform.position + f.normalized * 25f + Vector3.up * 4f);
            yield return Wait(2.2f);
            yield return Grab("u18_escaped");
            yield return Wait(3f);
        }

        DoorExit door = FindObjectOfType<DoorExit>();
        if (door != null)
        {
            Set(door, "bigText", "LEVEL 3");
            Set(door, "subText", "COMING SOON");
            Set(door, "timeText", "TIME   06:24.64");
            Set(door, "recordText", "NEW RECORD!");
            Set(door, "recordColor", new Color(0.5f, 1f, 0.45f));
            Set(door, "newRecord", true);
            Set(door, "bigTextAlpha", 1f);
            yield return Wait(0.6f);
            yield return Grab("u19_result");
            Set(door, "bigText", null);
            Set(door, "subText", null);
            Set(door, "timeText", null);
            Set(door, "recordText", null);
            Set(door, "bigTextAlpha", 0f);
            yield return Wait(0.3f);
        }

        ShrinkingZone zone = FindObjectOfType<ShrinkingZone>();
        if (zone != null)
        {
            Call(zone, "Begin");
            yield return Wait(2f);
            yield return Grab("u20_zone");
            yield return Wait(5f);
            yield return Grab("u21_zone_warn");
        }

        File.WriteAllText(done, string.Join("\n", log.ToArray()));
        Debug.Log("[ReportUIPhotographer] Done: " + log.Count + " shots in " + Folder);
        Destroy(gameObject);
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

    static void Set(object o, string f, object v)
    {
        FieldInfo fi = o.GetType().GetField(f, Any);
        if (fi != null) fi.SetValue(o, v);
    }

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
}
#endif
