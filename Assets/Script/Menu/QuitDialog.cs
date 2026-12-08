using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class QuitDialog : MonoBehaviour
{
    static QuitDialog instance;

    GameObject overlay;
    CanvasGroup group;
    RectTransform panel;
    Image fade;
    bool leaving;

    public static void Show()
    {
        if (instance == null)
        {
            GameObject g = new GameObject("QuitDialog");
            DontDestroyOnLoad(g);
            instance = g.AddComponent<QuitDialog>();
            instance.Build();
        }
        instance.Open();
    }

    void Build()
    {
        GameObject cgo = new GameObject("Quit_Canvas", typeof(RectTransform));
        cgo.transform.SetParent(transform, false);
        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;
        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();

        overlay = GameUIKit.MakeImage(cgo.transform, "Quit_Dim", new Color(0.01f, 0.02f, 0.08f, 0.8f));
        GameUIKit.Stretch((RectTransform)overlay.transform);
        group = overlay.AddComponent<CanvasGroup>();

        panel = (RectTransform)GameUIKit.Panel(overlay.transform, "Quit_Panel", new Vector2(860f, 500f)).transform;

        TextMeshProUGUI title = GameUIKit.Text(panel, "QUIT GAME?", 80, TextAlignmentOptions.Center, GameUIKit.Cyan, true);
        GameUIKit.Glow(title, new Color(0f, 0.35f, 0.6f));
        GameUIKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(760f, 110f), new Vector2(0.5f, 0.5f));

        TextMeshProUGUI body = GameUIKit.Text(panel, "Are you sure you want to leave the climb?\n<size=80%><color=#9FB8FF>Your coins and items are saved.</color></size>", 34, TextAlignmentOptions.Center, Color.white);
        body.enableWordWrapping = true;
        GameUIKit.Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(720f, 120f), new Vector2(0.5f, 0.5f));

        Button stay = GameUIKit.Pill(panel, "STAY", new Color(0.05f, 0.35f, 0.6f), GameUIKit.Cyan, 40, Close);
        GameUIKit.Place((RectTransform)stay.transform, new Vector2(0.5f, 0f), new Vector2(-170f, 95f), new Vector2(300f, 96f), new Vector2(0.5f, 0.5f));
        Button quit = GameUIKit.Pill(panel, "QUIT", new Color(0.7f, 0.12f, 0.12f), new Color(1f, 0.55f, 0.45f), 40, Quit);
        GameUIKit.Place((RectTransform)quit.transform, new Vector2(0.5f, 0f), new Vector2(170f, 95f), new Vector2(300f, 96f), new Vector2(0.5f, 0.5f));

        fade = GameUIKit.MakeImage(cgo.transform, "Fade", new Color(0f, 0f, 0f, 0f)).GetComponent<Image>();
        GameUIKit.Stretch(fade.rectTransform);
        fade.raycastTarget = false;
        if (GameUIKit.Font != null) GameUIKit.ApplyFont(cgo);
    }

    void Open()
    {
        if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        leaving = false;
        overlay.SetActive(true);
        StopAllCoroutines();
        StartCoroutine(Pop());
    }

    void Close()
    {
        if (leaving) return;
        overlay.SetActive(false);
    }

    void Quit()
    {
        if (leaving) return;
        leaving = true;
        StartCoroutine(FadeAndQuit());
    }

    void Update()
    {
        if (overlay == null || !overlay.activeSelf || leaving) return;
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    IEnumerator Pop()
    {
        float t = 0f;
        while (t < 0.28f)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / 0.28f);
            panel.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, k) * (1f + 0.05f * Mathf.Sin(k * Mathf.PI));
            group.alpha = k;
            yield return null;
        }
        panel.localScale = Vector3.one;
        group.alpha = 1f;
    }

    IEnumerator FadeAndQuit()
    {
        PlayerPrefs.Save();
        float t = 0f;
        while (t < 0.5f)
        {
            t += Time.unscaledDeltaTime;
            fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / 0.5f));
            AudioListener.volume = Mathf.Lerp(AudioListener.volume, 0f, 0.15f);
            yield return null;
        }
        MenuActions.QuitNow();
        yield return new WaitForSecondsRealtime(0.3f);
        fade.color = new Color(0f, 0f, 0f, 0f);
        overlay.SetActive(false);
        GameSettings.ApplyAudio();
        leaving = false;
    }
}
