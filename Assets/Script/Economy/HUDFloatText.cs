using TMPro;
using UnityEngine;

/// <summary>Chữ nổi bay lên rồi mờ dần (ví dụ "+10" khi nhặt vàng).</summary>
public class HUDFloatText : MonoBehaviour
{
    private TextMeshProUGUI text;
    private Vector2 velocity;
    private float life;
    private float age;

    public void Init(TextMeshProUGUI t, Vector2 vel, float lifetime)
    {
        text = t;
        velocity = vel;
        life = Mathf.Max(0.1f, lifetime);
    }

    void Update()
    {
        if (text == null) { Destroy(gameObject); return; }

        age += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(age / life);

        ((RectTransform)transform).anchoredPosition += velocity * Time.unscaledDeltaTime;

        Color c = text.color;
        c.a = 1f - k * k;
        text.color = c;

        // nảy to nhẹ lúc mới hiện
        transform.localScale = Vector3.one * (1f + 0.3f * Mathf.Sin(Mathf.Min(k * 3f, 1f) * Mathf.PI * 0.5f));

        if (age >= life) Destroy(gameObject);
    }
}
