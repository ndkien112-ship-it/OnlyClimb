using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseMenu : MonoBehaviour
{
    static PauseMenu instance;
    public static bool Paused { get; private set; }

    GameObject overlay;
    CanvasGroup group;
    RectTransform panel;
    TextMeshProUGUI stats;
    TextMeshProUGUI restartLabel, menuLabel;
    float restartArm, menuArm;
    float savedScale = 1f;
    CursorLockMode savedLock;
    bool savedVisible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        GameObject g = new GameObject("PauseMenu");
        DontDestroyOnLoad(g);
        instance = g.AddComponent<PauseMenu>();
    }

    void Awake()
    {
        Build();
        overlay.SetActive(false);
        SceneManager.sceneLoaded += (s, m) => { if (Paused) Resume(); };
    }

    static bool InGame()
    {
        return !SceneManager.GetActiveScene().name.ToLower().Contains("menu") && FindObjectOfType<PlayerController>() != null;
    }

    bool Blocked()
    {
        if (IntroCinematic.Playing || DoorExit.Busy) return true;
        if (SettingsUI.IsOpen || SettingsUI.ClosedFrame == Time.frameCount) return true;
        return false;
    }

    void Update()
    {
        if (Paused)
        {
            if (restartArm > 0f) { restartArm -= Time.unscaledDeltaTime; if (restartArm <= 0f) restartLabel.text = "RESTART LEVEL"; }
            if (menuArm > 0f) { menuArm -= Time.unscaledDeltaTime; if (menuArm <= 0f) menuLabel.text = "MAIN MENU"; }
            RefreshStats();
        }
        if (!Input.GetKeyDown(KeyCode.Escape) || Blocked()) return;
        if (Paused) Resume();
        else if (InGame()) Pause();
    }

    public void Pause()
    {
        if (Paused) return;
        Paused = true;
        savedScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        AudioManager.Get().PauseAll();
        savedLock = Cursor.lockState;
        savedVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        restartArm = menuArm = 0f;
        restartLabel.text = "RESTART LEVEL";
        menuLabel.text = "MAIN MENU";
        RefreshStats();
        overlay.SetActive(true);
        StopAllCoroutines();
        StartCoroutine(Pop());
    }

    public void Resume()
    {
        if (!Paused) return;
        Paused = false;
        overlay.SetActive(false);
        Time.timeScale = savedScale;
        AudioManager.Get().ResumeAll();
        Cursor.lockState = savedLock;
        Cursor.visible = savedVisible;
    }

    void Leave()
    {
        Paused = false;
        overlay.SetActive(false);
        Time.timeScale = 1f;
        AudioManager.Get().ResumeAll();
    }

    void Respawn()
    {
        Leave();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void Restart()
    {
        if (restartArm <= 0f)
        {
            restartArm = 2.5f;
            restartLabel.text = "CLICK AGAIN TO CONFIRM";
            return;
        }
        Leave();
        CheckpointManager.Clear();
        if (GameManagerUI.instance != null) GameManagerUI.instance.ResetRun();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void ToMenu()
    {
        if (menuArm <= 0f)
        {
            menuArm = 2.5f;
            menuLabel.text = "CLICK AGAIN TO CONFIRM";
            return;
        }
        Leave();
        SceneManager.LoadScene(0);
    }

    void OpenSettings()
    {
        if (SettingsUI.Instance != null) SettingsUI.Instance.Open();
    }

    void RefreshStats()
    {
        GameManagerUI gm = GameManagerUI.instance;
        float t = gm != null ? gm.Elapsed : 0f;
        int d = gm != null ? gm.Deaths : 0;
        float best = RunRecords.Best(SceneManager.GetActiveScene().name);
        stats.text = "TIME  <color=#FFFFFF>" + RunRecords.Format(t) + "</color>     DEATHS  <color=#FFFFFF>" + d + "</color>     BEST  <color=#FFD45A>" + RunRecords.Format(best) + "</color>";
    }

    IEnumerator Pop()
    {
        float t = 0f;
        while (t < 0.25f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.25f);
            panel.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, k) * (1f + 0.04f * Mathf.Sin(k * Mathf.PI));
            group.alpha = k;
            yield return null;
        }
        panel.localScale = Vector3.one;
        group.alpha = 1f;
    }

    void Build()
    {
        GameObject cgo = new GameObject("Pause_Canvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);
        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 105;
        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();

        overlay = GameUIKit.MakeImage(cgo.transform, "Pause_Dim", new Color(0.01f, 0.02f, 0.08f, 0.72f));
        GameUIKit.Stretch((RectTransform)overlay.transform);
        group = overlay.AddComponent<CanvasGroup>();

        panel = (RectTransform)GameUIKit.Panel(overlay.transform, "Pause_Panel", new Vector2(900f, 900f)).transform;

        TextMeshProUGUI title = GameUIKit.Text(panel, "PAUSED", 96, TextAlignmentOptions.Center, GameUIKit.Cyan, true);
        GameUIKit.Glow(title, new Color(0f, 0.35f, 0.6f));
        GameUIKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(800f, 120f), new Vector2(0.5f, 0.5f));

        stats = GameUIKit.Text(panel, "", 26, TextAlignmentOptions.Center, GameUIKit.Soft, true);
        stats.richText = true;
        GameUIKit.Place(stats.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(820f, 40f), new Vector2(0.5f, 0.5f));

        float y = -270f;
        Btn("RESUME", GameUIKit.Green, GameUIKit.GreenEdge, Resume, ref y);
        Btn("BACK TO CHECKPOINT", new Color(0.05f, 0.35f, 0.6f), GameUIKit.Cyan, Respawn, ref y);
        restartLabel = Btn("RESTART LEVEL", new Color(0.05f, 0.35f, 0.6f), GameUIKit.Cyan, Restart, ref y);
        Btn("SETTINGS", new Color(0.2f, 0.22f, 0.35f), new Color(0.45f, 0.5f, 0.75f), OpenSettings, ref y);
        menuLabel = Btn("MAIN MENU", new Color(0.7f, 0.12f, 0.12f), new Color(1f, 0.55f, 0.45f), ToMenu, ref y);

        TextMeshProUGUI hint = GameUIKit.Text(panel, "PRESS  ESC  TO RESUME", 22, TextAlignmentOptions.Center, new Color(1f, 1f, 1f, 0.55f), true);
        GameUIKit.Place(hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(600f, 30f), new Vector2(0.5f, 0.5f));
        if (GameUIKit.Font != null) GameUIKit.ApplyFont(cgo);
    }

    TextMeshProUGUI Btn(string label, Color fill, Color edge, UnityEngine.Events.UnityAction a, ref float y)
    {
        Button b = GameUIKit.Pill(panel, label, fill, edge, 36, a);
        GameUIKit.Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(560f, 92f), new Vector2(0.5f, 0.5f));
        y -= 112f;
        return b.GetComponentInChildren<TextMeshProUGUI>();
    }
}
