using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameSettings
{
    public static float Master = 1f;
    public static float Music = 1f;
    public static float Sfx = 1f;
    public static bool MuteUnfocused = true;

    public static bool Fullscreen = true;
    public static int Resolution = -1;
    public static int Quality = -1;
    public static bool VSync = true;
    public static int FpsIndex = 1;
    public static bool PostFX = true;
    public static int Shadows = 2;

    public static float Sensitivity = 1f;
    public static bool InvertY;
    public static bool ShowFps;
    public static bool ShowIntro = true;
    public static bool CameraShake = true;

    const float CameraScale = 0.45f;
    public static readonly int[] FpsOptions = { 30, 60, 120, 144, 0 };
    public static readonly string[] ShadowNames = { "OFF", "HARD", "SOFT" };

    static readonly Dictionary<CinemachineFreeLook, Vector3> camBase = new Dictionary<CinemachineFreeLook, Vector3>();
    static List<Vector2Int> resolutions;

    public static float MusicGain { get { return Music / Mathf.Max(Sfx, 0.03f); } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        Load();
        ApplyAudio();
        ApplyGraphics(false);
        SceneManager.sceneLoaded -= OnScene;
        SceneManager.sceneLoaded += OnScene;
        Application.focusChanged -= OnFocus;
        Application.focusChanged += OnFocus;
        GameObject g = new GameObject("FpsOverlay");
        Object.DontDestroyOnLoad(g);
        g.AddComponent<FpsOverlay>();
    }

    static void OnScene(Scene s, LoadSceneMode m)
    {
        ApplyScene();
    }

    static void OnFocus(bool focus)
    {
        AudioListener.pause = MuteUnfocused && !focus;
    }

    public static List<Vector2Int> Resolutions
    {
        get
        {
            if (resolutions == null)
            {
                resolutions = new List<Vector2Int>();
                foreach (UnityEngine.Resolution r in Screen.resolutions)
                {
                    Vector2Int v = new Vector2Int(r.width, r.height);
                    if (v.x >= 800 && !resolutions.Contains(v)) resolutions.Add(v);
                }
                if (resolutions.Count == 0) resolutions.Add(new Vector2Int(Screen.width, Screen.height));
                resolutions.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            }
            return resolutions;
        }
    }

    public static int CurrentResolution()
    {
        List<Vector2Int> list = Resolutions;
        if (Resolution >= 0 && Resolution < list.Count) return Resolution;
        int best = list.Count - 1;
        for (int i = 0; i < list.Count; i++)
            if (list[i].x == Screen.width && list[i].y == Screen.height) best = i;
        return best;
    }

    public static void ApplyAudio()
    {
        AudioListener.volume = Mathf.Clamp01(Master * Mathf.Max(Sfx, 0.03f));
        DontDestroyAudio.RefreshVolume();
    }

    public static void ApplyGraphics(bool display)
    {
        if (Quality >= 0 && Quality < QualitySettings.names.Length && QualitySettings.GetQualityLevel() != Quality)
            QualitySettings.SetQualityLevel(Quality, true);
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        int fps = FpsOptions[Mathf.Clamp(FpsIndex, 0, FpsOptions.Length - 1)];
        Application.targetFrameRate = fps > 0 ? fps : -1;
        QualitySettings.shadows = (ShadowQuality)Mathf.Clamp(Shadows, 0, 2);
        QualitySettings.pixelLightCount = Mathf.Min(QualitySettings.pixelLightCount, 2);
        QualitySettings.shadowDistance = Mathf.Min(QualitySettings.shadowDistance, 90f);
        if (display)
        {
            Vector2Int r = Resolutions[CurrentResolution()];
            Screen.SetResolution(r.x, r.y, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }
        ApplyScene();
    }

    public static void ApplyScene()
    {
        Camera cam = Camera.main;
        if (cam != null)
            foreach (Behaviour b in cam.GetComponents<Behaviour>())
                if (b != null && b.GetType().Name == "PostProcessLayer") b.enabled = PostFX;

        List<CinemachineFreeLook> dead = new List<CinemachineFreeLook>();
        foreach (CinemachineFreeLook k in camBase.Keys) if (k == null) dead.Add(k);
        foreach (CinemachineFreeLook k in dead) camBase.Remove(k);
        foreach (CinemachineFreeLook fl in Object.FindObjectsOfType<CinemachineFreeLook>())
        {
            OnlyUpCamera ou = fl.GetComponent<OnlyUpCamera>();
            if (ou != null)
            {
                ou.Apply();
                continue;
            }
            Vector3 b;
            if (!camBase.TryGetValue(fl, out b))
            {
                b = new Vector3(fl.m_XAxis.m_MaxSpeed, fl.m_YAxis.m_MaxSpeed, fl.m_YAxis.m_InvertInput ? 1f : 0f);
                camBase[fl] = b;
            }
            fl.m_XAxis.m_MaxSpeed = b.x * Sensitivity * CameraScale;
            fl.m_YAxis.m_MaxSpeed = b.y * Sensitivity * CameraScale;
            fl.m_YAxis.m_InvertInput = (b.z > 0.5f) != InvertY;
        }
    }

    static void Load()
    {
        Master = PlayerPrefs.GetFloat("oc_master", 1f);
        Music = PlayerPrefs.GetFloat("oc_music", 1f);
        Sfx = PlayerPrefs.GetFloat("oc_sfx", 1f);
        MuteUnfocused = PlayerPrefs.GetInt("oc_mute_bg", 1) == 1;
        Fullscreen = PlayerPrefs.GetInt("oc_fullscreen", Screen.fullScreen ? 1 : 0) == 1;
        Resolution = PlayerPrefs.GetInt("oc_resolution", -1);
        Quality = PlayerPrefs.GetInt("oc_quality", -1);
        VSync = PlayerPrefs.GetInt("oc_vsync", 1) == 1;
        FpsIndex = PlayerPrefs.GetInt("oc_fps", 1);
        PostFX = PlayerPrefs.GetInt("oc_postfx", 1) == 1;
        Shadows = PlayerPrefs.GetInt("oc_shadows", 2);
        Sensitivity = PlayerPrefs.GetFloat("oc_sens", 1f);
        InvertY = PlayerPrefs.GetInt("oc_inverty", 0) == 1;
        ShowFps = PlayerPrefs.GetInt("oc_showfps", 0) == 1;
        ShowIntro = PlayerPrefs.GetInt("oc_intro", 1) == 1;
        CameraShake = PlayerPrefs.GetInt("oc_shake", 1) == 1;
    }

    public static void Save()
    {
        PlayerPrefs.SetFloat("oc_master", Master);
        PlayerPrefs.SetFloat("oc_music", Music);
        PlayerPrefs.SetFloat("oc_sfx", Sfx);
        PlayerPrefs.SetInt("oc_mute_bg", MuteUnfocused ? 1 : 0);
        PlayerPrefs.SetInt("oc_fullscreen", Fullscreen ? 1 : 0);
        PlayerPrefs.SetInt("oc_resolution", Resolution);
        PlayerPrefs.SetInt("oc_quality", Quality);
        PlayerPrefs.SetInt("oc_vsync", VSync ? 1 : 0);
        PlayerPrefs.SetInt("oc_fps", FpsIndex);
        PlayerPrefs.SetInt("oc_postfx", PostFX ? 1 : 0);
        PlayerPrefs.SetInt("oc_shadows", Shadows);
        PlayerPrefs.SetFloat("oc_sens", Sensitivity);
        PlayerPrefs.SetInt("oc_inverty", InvertY ? 1 : 0);
        PlayerPrefs.SetInt("oc_showfps", ShowFps ? 1 : 0);
        PlayerPrefs.SetInt("oc_intro", ShowIntro ? 1 : 0);
        PlayerPrefs.SetInt("oc_shake", CameraShake ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void ResetDefaults()
    {
        Master = Music = Sfx = 1f;
        MuteUnfocused = true;
        VSync = true;
        FpsIndex = 1;
        PostFX = true;
        Shadows = 2;
        Sensitivity = 1f;
        InvertY = false;
        ShowFps = false;
        ShowIntro = true;
        CameraShake = true;
        Save();
        ApplyAudio();
        ApplyGraphics(false);
    }
}

public class FpsOverlay : MonoBehaviour
{
    float smooth = 60f;
    GUIStyle style;

    void Update()
    {
        if (Time.unscaledDeltaTime > 0f) smooth = Mathf.Lerp(smooth, 1f / Time.unscaledDeltaTime, 0.08f);
    }

    void OnGUI()
    {
        if (!GameSettings.ShowFps) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.fontStyle = FontStyle.Bold;
        }
        style.fontSize = Mathf.RoundToInt(Screen.height * 0.022f);
        int f = Mathf.RoundToInt(smooth);
        style.normal.textColor = f >= 55 ? new Color(0.5f, 1f, 0.5f) : f >= 30 ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.4f, 0.4f);
        GUI.depth = -200;
        Rect r = new Rect(14f, Screen.height - Screen.height * 0.05f, 220f, Screen.height * 0.04f);
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), f + " FPS", style);
        GUI.color = Color.white;
        GUI.Label(r, f + " FPS", style);
    }
}
