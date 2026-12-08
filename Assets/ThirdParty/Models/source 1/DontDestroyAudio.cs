using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class DontDestroyAudio : MonoBehaviour
{
    private static DontDestroyAudio instance;
    private AudioSource audioSource;
    private float baseTarget = -1f;

    public static void Duck(float amount, float seconds)
    {
        if (instance == null || instance.audioSource == null || instance.baseTarget < 0f) return;
        instance.StopAllCoroutines();
        instance.StartCoroutine(instance.DuckRoutine(amount, seconds));
    }

    IEnumerator DuckRoutine(float amount, float seconds)
    {
        float full = Mathf.Clamp01(baseTarget * GameSettings.MusicGain);
        float low = full * amount;
        float t = 0f;
        while (t < 0.3f)
        {
            t += Time.unscaledDeltaTime;
            audioSource.volume = Mathf.Lerp(full, low, t / 0.3f);
            yield return null;
        }
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, seconds - 1.3f));
        t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime;
            audioSource.volume = Mathf.Lerp(low, Mathf.Clamp01(baseTarget * GameSettings.MusicGain), t);
            yield return null;
        }
    }

    public static void RefreshVolume()
    {
        if (instance == null || instance.audioSource == null || instance.baseTarget < 0f) return;
        instance.StopAllCoroutines();
        instance.audioSource.volume = Mathf.Clamp01(instance.baseTarget * GameSettings.MusicGain);
    }

    [Header("Volume Settings")]
    public float menuVolume = 0.4f;   // Âm lượng ở Main Menu
    public float gameVolume = 0.2f;   // Âm lượng khi vào Game
    public float fadeSpeed = 0.5f;    // Tốc độ giảm âm lượng (càng nhỏ càng mượt)

    [Header("Scene Name")]
    public string mainMenuSceneName = "Main menu"; // Tên chính xác của Scene Menu

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        audioSource = GetComponent<AudioSource>();
        if (audioSource != null)
        {
            baseTarget = audioSource.volume;
            audioSource.volume = Mathf.Clamp01(baseTarget * GameSettings.MusicGain);
        }
    }

    void OnEnable()
    {
        // Đăng ký lắng nghe sự kiện khi chuyển Scene
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        // Hủy đăng ký khi object bị hủy
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (audioSource == null) return;

        // Nếu là scene Main Menu -> Đặt volume 0.4, ngược lại (vào game) -> Giảm xuống 0.2
        if (scene.name == mainMenuSceneName)
        {
            StopAllCoroutines();
            StartCoroutine(FadeVolume(menuVolume));
        }
        else
        {
            StopAllCoroutines();
            StartCoroutine(FadeVolume(gameVolume));
        }
    }

    IEnumerator FadeVolume(float targetVolume)
    {
        baseTarget = targetVolume;
        targetVolume = Mathf.Clamp01(targetVolume * GameSettings.MusicGain);
        while (!Mathf.Approximately(audioSource.volume, targetVolume))
        {
            audioSource.volume = Mathf.MoveTowards(audioSource.volume, targetVolume, fadeSpeed * Time.deltaTime);
            yield return null;
        }
        audioSource.volume = targetVolume;
    }
}