using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class RunRecords
{
    static string Key(string scene)
    {
        return "oc_best_" + scene;
    }

    public static float Best(string scene)
    {
        return PlayerPrefs.GetFloat(Key(scene), -1f);
    }

    public static bool Submit(string scene, float time)
    {
        float b = Best(scene);
        if (time <= 0f || (b > 0f && time >= b)) return false;
        PlayerPrefs.SetFloat(Key(scene), time);
        PlayerPrefs.Save();
        return true;
    }

    public static string Format(float t)
    {
        if (t < 0f) return "--:--.--";
        int m = Mathf.FloorToInt(t / 60f);
        int s = Mathf.FloorToInt(t % 60f);
        int cs = Mathf.FloorToInt((t * 100f) % 100f);
        return string.Format("{0:00}:{1:00}.{2:00}", m, s, cs);
    }

    public static string GameScene()
    {
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string n = System.IO.Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
            if (!n.ToLower().Contains("menu")) return n;
        }
        return SceneManager.GetActiveScene().name;
    }
}

public class RecordsHud : MonoBehaviour
{
    static RecordsHud instance;
    CanvasGroup gameGroup, menuGroup;
    TextMeshProUGUI gameText, menuText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        GameObject g = new GameObject("RecordsHud");
        DontDestroyOnLoad(g);
        instance = g.AddComponent<RecordsHud>();
    }

    void Awake()
    {
        GameObject cgo = new GameObject("Records_Canvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);
        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 51;
        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject gp = GameUIKit.Sliced(cgo.transform, "Best", GameUIKit.Frame(22, new Color(0.06f, 0.1f, 0.28f, 0.82f), new Color(1f, 0.8f, 0.3f), 3, 6, new Color(1f, 0.8f, 0.3f)));
        GameUIKit.Place((RectTransform)gp.transform, new Vector2(0f, 1f), new Vector2(264f, -136f), new Vector2(250f, 52f), new Vector2(0f, 1f));
        gameGroup = gp.AddComponent<CanvasGroup>();
        gameGroup.blocksRaycasts = false;
        gameText = GameUIKit.Text(gp.transform, "", 26, TextAlignmentOptions.Center, Color.white, true);
        gameText.richText = true;
        GameUIKit.Stretch(gameText.rectTransform);

        GameObject mp = GameUIKit.Sliced(cgo.transform, "MenuBest", GameUIKit.Frame(24, new Color(0.06f, 0.1f, 0.28f, 0.85f), new Color(1f, 0.8f, 0.3f), 3, 10, new Color(1f, 0.8f, 0.3f)));
        GameUIKit.Place((RectTransform)mp.transform, new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(380f, 96f), new Vector2(0f, 0f));
        menuGroup = mp.AddComponent<CanvasGroup>();
        menuGroup.blocksRaycasts = false;
        menuText = GameUIKit.Text(mp.transform, "", 30, TextAlignmentOptions.Center, Color.white, true);
        menuText.richText = true;
        GameUIKit.Stretch(menuText.rectTransform);
        if (GameUIKit.Font != null) GameUIKit.ApplyFont(cgo);
    }

    void Update()
    {
        bool menu = SceneManager.GetActiveScene().name.ToLower().Contains("menu");
        string scene = menu ? RunRecords.GameScene() : SceneManager.GetActiveScene().name;
        float best = RunRecords.Best(scene);
        bool showGame = !menu && best > 0f && !IntroCinematic.Playing && !PauseMenu.Paused;
        bool showMenu = menu && best > 0f;
        gameGroup.alpha = Mathf.MoveTowards(gameGroup.alpha, showGame ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        menuGroup.alpha = Mathf.MoveTowards(menuGroup.alpha, showMenu ? 1f : 0f, Time.unscaledDeltaTime * 4f);
        if (showGame) gameText.text = "<size=70%><color=#FFD45A>BEST</color></size>  " + RunRecords.Format(best);
        if (showMenu) menuText.text = "<size=60%><color=#FFD45A>BEST RUN</color></size>\n" + RunRecords.Format(best);
    }
}
