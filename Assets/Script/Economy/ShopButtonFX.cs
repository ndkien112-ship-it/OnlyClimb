using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Hiệu ứng cho nút (Shop và các nút menu): phóng to nhẹ khi rê chuột, nhún xuống khi bấm,
/// "thở" nhẹ khi đứng yên, và truyền giá trị hover vào shader.
/// </summary>
public class ShopButtonFX : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public float idleAmount = 0.02f; // biên độ "thở" khi đứng yên

    private Material[] materials;
    private Vector3 baseScale = Vector3.one;
    private float phase;
    private float hover;
    private float targetHover;
    private bool pressed;

    public void Init(params Material[] mats)
    {
        materials = mats;
        baseScale = transform.localScale;
        phase = Random.value * 6.28f;
    }

    public void OnPointerEnter(PointerEventData eventData) { targetHover = 1f; }
    public void OnPointerExit(PointerEventData eventData) { targetHover = 0f; pressed = false; }
    public void OnPointerDown(PointerEventData eventData) { pressed = true; }
    public void OnPointerUp(PointerEventData eventData) { pressed = false; }

    void Update()
    {
        hover = Mathf.MoveTowards(hover, targetHover, Time.unscaledDeltaTime * 6f);

        if (materials != null)
        {
            for (int i = 0; i < materials.Length; i++)
                if (materials[i] != null) materials[i].SetFloat("_Hover", hover);
        }

        float idle = 1f + idleAmount * Mathf.Sin(Time.unscaledTime * 2f + phase);
        float target = Mathf.Lerp(1f, 1.08f, hover) * (pressed ? 0.94f : 1f) * idle;
        transform.localScale = Vector3.Lerp(transform.localScale, baseScale * target, 12f * Time.unscaledDeltaTime);
    }

    void OnDestroy()
    {
        // Material tạo lúc chạy nên phải tự hủy
        if (materials == null) return;
        for (int i = 0; i < materials.Length; i++)
            if (materials[i] != null) Destroy(materials[i]);
    }
}
