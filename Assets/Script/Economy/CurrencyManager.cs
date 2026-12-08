using System;
using UnityEngine;

/// <summary>
/// Soft currency (Gold) và hard currency (Gems). Lưu bằng PlayerPrefs.
/// Gold: nhặt trong map / qua màn. Gems: dành cho đồ cao cấp (sau này nối với In-app Purchase).
/// </summary>
public class CurrencyManager : MonoBehaviour
{
    // Singleton: các script khác gọi CurrencyManager.Instance để cộng/trừ tiền
    public static CurrencyManager Instance { get; private set; }

    // Khoá lưu trong PlayerPrefs
    private const string GoldKey = "oc_gold";
    private const string GemsKey = "oc_gems";

    public int Gold { get; private set; }
    public int Gems { get; private set; }

    // Sự kiện (mẫu Observer): HUD và Shop đăng ký để tự cập nhật số khi tiền thay đổi
    public event Action OnChanged;

    // Đảm bảo chỉ có 1 bản, đọc số tiền đã lưu
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        Gold = PlayerPrefs.GetInt(GoldKey, 0);
        Gems = PlayerPrefs.GetInt(GemsKey, 0);
    }

    // Cộng vàng (bỏ qua số âm)
    public void AddGold(int amount)
    {
        if (amount <= 0) return;
        Gold += amount;
        Changed();
    }

    public void AddGems(int amount)
    {
        if (amount <= 0) return;
        Gems += amount;
        Changed();
    }

    public int GetBalance(CurrencyType type)
    {
        return type == CurrencyType.Gold ? Gold : Gems;
    }

    // Đủ tiền để mua không
    public bool CanAfford(CurrencyType type, int price)
    {
        return GetBalance(type) >= price;
    }

    // Thử tiêu tiền: không đủ thì trả về false, đủ thì trừ và trả về true
    public bool TrySpend(CurrencyType type, int price)
    {
        if (price < 0 || !CanAfford(type, price)) return false;

        if (type == CurrencyType.Gold) Gold -= price;
        else Gems -= price;

        Changed();
        return true;
    }

    // Lưu xuống PlayerPrefs và phát sự kiện OnChanged
    private void Changed()
    {
        PlayerPrefs.SetInt(GoldKey, Gold);
        PlayerPrefs.SetInt(GemsKey, Gems);
        PlayerPrefs.Save();

        // Gọi tất cả hàm đã đăng ký (cập nhật giao diện)
        if (OnChanged != null) OnChanged();
    }

    void OnApplicationQuit()
    {
        PlayerPrefs.Save();
    }
}
