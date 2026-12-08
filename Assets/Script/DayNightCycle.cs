using UnityEngine;
using UnityEngine.SceneManagement;

public class DayNightCycle : MonoBehaviour
{
    [Tooltip("Day length in seconds")]
    public float daySeconds = 150f;
    [Tooltip("Night length in seconds")]
    public float nightSeconds = 40f;
    [Range(0f, 180f)] public float morningAngle = 30f;
    private static float timeElapsed = 0f;

    public static bool IsNight { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        timeElapsed = 0f;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    static void OnLoaded(Scene s, LoadSceneMode m)
    {
        if (s.name.ToLower().Contains("menu")) timeElapsed = 0f;
    }

    void Update()
    {
        timeElapsed += Time.deltaTime;
        float day = Mathf.Max(1f, daySeconds);
        float night = Mathf.Max(1f, nightSeconds);
        float t = Mathf.Repeat(timeElapsed + morningAngle / 180f * day, day + night);
        float angle = t < day ? t / day * 180f : 180f + (t - day) / night * 180f;
        IsNight = t >= day;
        transform.localRotation = Quaternion.Euler(angle, 170f, 0f);
    }
}
