#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class Level3Seq
{
    const string KeyMode = "L3Seq.mode";
    const string KeyOrig = "L3Seq.orig";
    static double t0, nextShot, limit;
    static int shotIndex;
    static bool swapped;
    static string folder;

    static Level3Seq()
    {
        EditorApplication.playModeStateChanged += OnState;
        EditorApplication.update += Tick;
    }

    static string Folder
    {
        get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../BaoCao/shots_l3/seq")); }
    }

    static void Begin(string mode, int start, double seconds)
    {
        if (EditorApplication.isPlaying) return;
        Zipline z = Object.FindObjectOfType<Zipline>();
        if (z == null) return;
        SessionState.SetInt(KeyOrig, (int)z.testStart);
        z.testStart = (Zipline.TestStart)start;
        SessionState.SetString(KeyMode, mode);
        limit = seconds;
        SessionState.SetInt("L3Seq.limit", (int)seconds);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Tools/Report/Seq Hermit Intro")]
    public static void Hermit() { Begin("hermit", 2, 34); }

    [MenuItem("Tools/Report/Seq Serpent Ending")]
    public static void Serpent() { Begin("serpent", 0, 60); }

    [MenuItem("Tools/Report/Seq Kraken Intro")]
    public static void Kraken() { Begin("kraken", 0, 36); }

    [MenuItem("Tools/Report/Seq Level 3 Start")]
    public static void StartSeq() { Begin("start", 0, 40); }

    static void OnState(PlayModeStateChange s)
    {
        string mode = SessionState.GetString(KeyMode, "");
        if (s == PlayModeStateChange.EnteredPlayMode && mode != "")
        {
            folder = Path.Combine(Folder, mode);
            Directory.CreateDirectory(folder);
            foreach (string f in Directory.GetFiles(folder, "*.png")) File.Delete(f);
            t0 = EditorApplication.timeSinceStartup;
            nextShot = 0.5;
            shotIndex = 0;
            swapped = false;
            limit = SessionState.GetInt("L3Seq.limit", 30);
        }
        if (s == PlayModeStateChange.EnteredEditMode && mode != "")
        {
            Zipline z = Object.FindObjectOfType<Zipline>();
            if (z != null) z.testStart = (Zipline.TestStart)SessionState.GetInt(KeyOrig, 0);
            SessionState.SetString(KeyMode, "");
            File.WriteAllText(Path.Combine(Folder, mode + "_done.txt"), "done");
        }
    }

    static void Tick()
    {
        string mode = SessionState.GetString(KeyMode, "");
        if (mode == "" || !EditorApplication.isPlaying || EditorApplication.isPaused) return;
        double t = EditorApplication.timeSinceStartup - t0;
        if (mode == "serpent" && !swapped && t > 2.0)
        {
            swapped = true;
            ShipGraveyard yard = Object.FindObjectOfType<ShipGraveyard>();
            if (yard != null)
            {
                Vector3 h = yard.HomeDir;
                CheckpointManager.Reach(460, SceneManager.GetActiveScene().name, yard.NestPoint + Vector3.up * 0.3f - h * 2f, Mathf.Atan2(h.x, h.z) * Mathf.Rad2Deg);
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                t0 = EditorApplication.timeSinceStartup;
                return;
            }
        }
        if (mode == "kraken" && !swapped && t > 2.0)
        {
            swapped = true;
            LighthouseTower tw = Object.FindObjectOfType<LighthouseTower>();
            KrakenChase kc = Object.FindObjectOfType<KrakenChase>();
            PlayerController pc = Object.FindObjectOfType<PlayerController>();
            if (tw != null && pc != null)
            {
                if (kc != null) kc.alwaysIntro = true;
                float a = tw.landingAngle * Mathf.Deg2Rad;
                Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 p = tw.Axis + o * (tw.RadiusAt(tw.balconyY) + 2f);
                p.y = tw.balconyY + 0.6f;
                CharacterController cc = pc.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                pc.transform.position = p;
                if (cc != null) cc.enabled = true;
                Physics.SyncTransforms();
            }
        }
        if (t >= nextShot)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "f" + shotIndex.ToString("D3") + ".png"), 2);
            shotIndex++;
            nextShot += 0.5;
        }
        if (t > limit) EditorApplication.isPlaying = false;
    }
}
#endif
