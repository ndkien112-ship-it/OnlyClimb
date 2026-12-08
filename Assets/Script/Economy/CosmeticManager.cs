using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Quản lý đồ đã mua / đang trang bị (lưu PlayerPrefs) và áp dụng lên Player mỗi khi vào scene.
/// </summary>
public class CosmeticManager : MonoBehaviour
{
    public static CosmeticManager Instance { get; private set; }

    private const string OwnedKey = "oc_owned";
    private const string EquippedKeyPrefix = "oc_equipped_";

    // owned: tập id món đã mua (HashSet tra nhanh); equipped: món đang mặc theo từng loại
    private readonly HashSet<string> owned = new HashSet<string>();
    private readonly Dictionary<ShopCategory, string> equipped = new Dictionary<ShopCategory, string>();

    public event Action OnChanged;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        Load();
    }

    // Đăng ký sự kiện sceneLoaded để mỗi lần vào màn chơi tự mặc lại đồ cho nhân vật
    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        // Scene đầu tiên đã load trước khi manager này được tạo
        ApplyToPlayer();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyToPlayer();
    }

    // ---------------- Dữ liệu ----------------

    // Đã sở hữu chưa (món giá 0 là mặc định, luôn có)
    public bool IsOwned(ShopItem item)
    {
        return item.price <= 0 || owned.Contains(item.id);
    }

    public bool IsEquipped(ShopItem item)
    {
        string id;
        return equipped.TryGetValue(item.category, out id) && id == item.id;
    }

    public ShopItem GetEquipped(ShopCategory category)
    {
        string id;
        if (!equipped.TryGetValue(category, out id)) id = ShopCatalog.DefaultIdFor(category);
        return ShopCatalog.Get(id) ?? ShopCatalog.Get(ShopCatalog.DefaultIdFor(category));
    }

    /// <summary>Mua món đồ (nếu đủ tiền) và tự trang bị luôn.</summary>
    public bool TryBuy(ShopItem item)
    {
        if (IsOwned(item)) return true;
        if (CurrencyManager.Instance == null) return false;
        // Trừ tiền; không đủ tiền thì mua thất bại
        if (!CurrencyManager.Instance.TrySpend(item.currency, item.price)) return false;

        owned.Add(item.id);
        RewardBook.Report("buy");
        Equip(item);
        return true;
    }

    // Mặc món đồ: lưu lại, áp dụng lên nhân vật, báo UI cập nhật
    public void Equip(ShopItem item)
    {
        if (!IsOwned(item)) return;

        equipped[item.category] = item.id;
        Save();

        ApplyToPlayer();
        if (OnChanged != null) OnChanged();
    }

    // Đọc dữ liệu: danh sách đã mua lưu dạng chuỗi "id1,id2,..." trong PlayerPrefs
    private void Load()
    {
        string ownedCsv = PlayerPrefs.GetString(OwnedKey, "");
        if (!string.IsNullOrEmpty(ownedCsv))
        {
            foreach (string id in ownedCsv.Split(','))
                if (!string.IsNullOrEmpty(id)) owned.Add(id);
        }

        foreach (ShopCategory cat in Enum.GetValues(typeof(ShopCategory)))
        {
            string id = PlayerPrefs.GetString(EquippedKeyPrefix + cat, ShopCatalog.DefaultIdFor(cat));
            ShopItem item = ShopCatalog.Get(id);

            // Nếu dữ liệu cũ trỏ tới món không còn / chưa sở hữu thì về mặc định
            if (item == null || !IsOwned(item)) id = ShopCatalog.DefaultIdFor(cat);
            equipped[cat] = id;
        }
    }

    // Ghi dữ liệu xuống PlayerPrefs
    private void Save()
    {
        PlayerPrefs.SetString(OwnedKey, string.Join(",", new List<string>(owned).ToArray()));
        foreach (KeyValuePair<ShopCategory, string> kv in equipped)
            PlayerPrefs.SetString(EquippedKeyPrefix + kv.Key, kv.Value);
        PlayerPrefs.Save();
    }

    // ---------------- Áp dụng lên Player ----------------

    // Áp dụng mọi đồ đang mặc lên nhân vật: hero, skin, vệt đuôi, phụ kiện, thú cưng
    public void ApplyToPlayer()
    {
        PlayerController player = FindObjectOfType<PlayerController>();
        if (player == null) return;

        // Đổi hero (mô hình 3D)
        CharacterSkins.Apply(player.gameObject, GetEquipped(ShopCategory.Character));
        ApplySkin(player.gameObject);
        ApplyTrail(player.gameObject);
        CosmeticAccessory.Apply(player.gameObject, GetEquipped(ShopCategory.Accessory));
        CosmeticPet.Apply(player.gameObject, GetEquipped(ShopCategory.Pet));
    }

    private void ApplySkin(GameObject player)
    {
        CosmeticFX.ApplySkin(player, GetEquipped(ShopCategory.Skin));
    }

    private void ApplyTrail(GameObject player)
    {
        CosmeticFX.ApplyTrail(player, GetEquipped(ShopCategory.Trail));
    }

    public GameObject PlayDeathVfx(Vector3 position)
    {
        return CosmeticFX.PlayDeath(position, GetEquipped(ShopCategory.DeathVfx));
    }

    public float DeathVfxDuration()
    {
        return CosmeticFX.DeathDuration(GetEquipped(ShopCategory.DeathVfx));
    }
}
