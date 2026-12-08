using UnityEngine;

public enum PowerUpType
{
    SpeedPotion,    // Nước Tăng Lực
    SpringMushroom  // Nấm Lò Xo
}

/// <summary>Vật phẩm tăng sức mạnh. Chạm vào là áp dụng lên PlayerController.</summary>
public class PowerUpPickup : MonoBehaviour
{
    public PowerUpType type = PowerUpType.SpeedPotion;

    [Header("Speed Potion")]
    public float speedMultiplier = 1.5f;
    public float speedDuration = 10f;

    public float spinSpeed = 90f;
    public float bobHeight = 0.15f;
    public float bobSpeed = 2f;
    public AudioClip pickupSound; // tùy chọn

    private Vector3 startPos;
    private bool collected;

    void Start()
{
    // Đưa tâm hình ảnh về đúng trục xoay (sửa lỗi model import bị lệch tâm)
    Renderer[] rs = GetComponentsInChildren<Renderer>();
    if (rs.Length > 0)
    {
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

        Vector3 off = b.center - transform.position;
        off.y = 0f; // chỉ canh ngang, giữ nguyên độ cao
        foreach (Transform child in transform) child.position -= off;
    }

    startPos = transform.position;

    Collider c = GetComponent<Collider>();
    if (c != null) c.isTrigger = true;
}

    void Update()
    {
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        transform.position = startPos + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobHeight);
    }

    void OnTriggerEnter(Collider other)
    {
        if (collected) return;

        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player == null) return;

        collected = true;
        RewardBook.Report("powerup");

        switch (type)
        {
            case PowerUpType.SpeedPotion:
                player.ApplySpeedBoost(speedMultiplier, speedDuration);
                break;
            case PowerUpType.SpringMushroom:
                player.ArmSpringJump();
                break;
        }

        AudioClip clip = SoundBank.Load(type == PowerUpType.SpringMushroom ? "mushroom_pickup" : "energy_pickup");
        if (clip == null) clip = pickupSound;
        if (clip != null)
            AudioManager.Get().Play(clip, 0.9f);

        Destroy(gameObject);
    }
}
