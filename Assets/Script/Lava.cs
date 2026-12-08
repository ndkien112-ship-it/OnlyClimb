using UnityEngine;

// DUNG NHAM DÂNG: mỗi giây nâng mặt dung nham lên riseSpeed mét, ép người chơi phải leo nhanh
public class LavaRiser : MonoBehaviour
{
    public float riseSpeed = 0.8f;

    void Update()
    {
        // Translate dịch chuyển object; nhân deltaTime để tốc độ không phụ thuộc FPS
        transform.Translate(Vector3.up * riseSpeed * Time.deltaTime);
    }
}