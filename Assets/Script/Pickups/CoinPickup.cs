using UnityEngine;

/// <summary>Đồng vàng: xoay, nhấp nhô, nhặt được +value Gold.</summary>
public class CoinPickup : MonoBehaviour
{
    public int value = 10;
    public float spinSpeed = 150f;
    public float bobHeight = 0.12f;
    public float bobSpeed = 2.5f;
    public AudioClip pickupSound; // tùy chọn

    private Vector3 startPos;
    private bool collected;
    private float phase;

    void Start()
    {
        startPos = transform.position;
        phase = Random.value * 6.28f;

        Collider c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    // Xoay tròn và nhấp nhô lên xuống bằng hàm sin
    void Update()
    {
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        transform.position = startPos + Vector3.up * (Mathf.Sin(Time.time * bobSpeed + phase) * bobHeight);
    }

    // Người chơi chạm vào đồng xu
    void OnTriggerEnter(Collider other)
    {
        if (collected) return;
        if (other.GetComponentInParent<PlayerController>() == null) return;

        // Cờ chống nhặt 2 lần trong cùng một khung hình
        collected = true;

        if (CurrencyManager.Instance != null)
            // Cộng vàng
            CurrencyManager.Instance.AddGold(value);

        RewardBook.Report("coin");

        // Phát âm thanh nhặt xu (MP3 trong Resources/Sounds)
        AudioClip clip = SoundBank.Load("coin_pickup");
        if (clip == null) clip = pickupSound;
        if (clip != null)
            AudioManager.Get().Play(clip, 0.8f);

        // Xoá đồng xu khỏi màn chơi
        Destroy(gameObject);
    }
}
