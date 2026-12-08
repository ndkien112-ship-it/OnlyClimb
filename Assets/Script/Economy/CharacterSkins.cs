using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// CHARACTER SKINS: hero mua được trong Shop. Thêm hero chỉ cần thả file FBX vào Resources/Characters.
// Tên file chứa giá, ví dụ The_Boss_400gem.fbx = 400 gems, Foxy_4000.fbx = 4000 vàng.
public static class CharacterSkins
{
    public const string Prefix = "char_";
    public const string Folder = "Characters";
    public const string Manifest = "characters";
    public const int DefaultPrice = 3000;

    static readonly Dictionary<string, string> files = new Dictionary<string, string>();
    static readonly Dictionary<string, GameObject> loaded = new Dictionary<string, GameObject>();

    static readonly Color[] Palette =
    {
        new Color(1f, 0.55f, 0.2f), new Color(0.35f, 0.75f, 1f), new Color(0.75f, 0.4f, 1f),
        new Color(0.4f, 0.95f, 0.5f), new Color(1f, 0.4f, 0.5f), new Color(1f, 0.85f, 0.3f)
    };

    // Đọc danh sách file hero từ characters.txt rồi tạo món hàng cho từng hero
    public static void Register(List<ShopItem> items)
    {
        // Resources.Load: nạp file nằm trong thư mục Resources lúc game đang chạy
        TextAsset list = Resources.Load<TextAsset>(Folder + "/" + Manifest);
        if (list == null) return;

        int insertAt = items.Count;
        for (int i = 0; i < items.Count; i++)
            if (items[i].category == ShopCategory.Character) insertAt = i + 1;

        List<string> names = new List<string>();
        foreach (string line in list.text.Split('\n'))
        {
            string nm = line.Trim();
            if (nm.Length > 0 && !nm.Contains("@")) names.Add(nm);
        }

        List<ShopItem> made = new List<ShopItem>();
        foreach (string file in names)
        {
            string display;
            CurrencyType currency;
            int price;
            // Tách tên hiển thị, loại tiền, giá từ tên file
            ParseName(file, out display, out currency, out price);
            string id = Prefix + file.ToLowerInvariant().Replace(' ', '_');
            if (files.ContainsKey(id)) continue;
            files[id] = file;
            Color c = Palette[made.Count % Palette.Length];
            made.Add(new ShopItem(id, display, ShopCategory.Character, currency, price, c, "Play as a whole new climber"));
        }

        // Sắp xếp: hero mua bằng vàng trước, rồi theo giá tăng dần
        made.Sort((a, b) =>
        {
            int ca = a.currency.CompareTo(b.currency);
            return ca != 0 ? ca : a.price.CompareTo(b.price);
        });
        items.InsertRange(insertAt, made);
    }

    // Lấy phần sau dấu "_" cuối cùng: có chữ "gem" là gems, số là giá
    static void ParseName(string raw, out string display, out CurrencyType currency, out int price)
    {
        currency = CurrencyType.Gold;
        price = DefaultPrice;
        string nm = raw;
        int cut = raw.LastIndexOf('_');
        if (cut > 0)
        {
            string tail = raw.Substring(cut + 1).ToLowerInvariant();
            bool gems = tail.EndsWith("gem") || tail.EndsWith("gems");
            string digits = tail.TrimEnd('s').Replace("gem", "");
            int v;
            if (int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v >= 0)
            {
                price = v;
                currency = gems ? CurrencyType.Gems : CurrencyType.Gold;
                nm = raw.Substring(0, cut);
            }
        }
        nm = nm.Replace('_', ' ').Replace('-', ' ').Trim();
        display = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(nm.ToLowerInvariant());
    }

    public static bool IsCustom(ShopItem item)
    {
        return item != null && item.category == ShopCategory.Character && files.ContainsKey(item.id);
    }

    // Nạp mô hình hero (có cache); kiểm tra phải là Humanoid mới dùng được animation chung
    public static GameObject ModelFor(ShopItem item)
    {
        if (!IsCustom(item)) return null;
        GameObject g;
        if (loaded.TryGetValue(item.id, out g)) return g;
        g = Resources.Load<GameObject>(Folder + "/" + files[item.id]);
        if (g != null)
        {
            Animator a = g.GetComponentInChildren<Animator>(true);
            if (a == null || a.avatar == null || !a.avatar.isHuman)
            {
                Debug.LogWarning("CharacterSkins: '" + files[item.id] + "' chua phai Humanoid. Chon file -> Rig -> Animation Type: Humanoid -> Apply.");
                g = null;
            }
        }
        loaded[item.id] = g;
        return g;
    }

    // Mặc hero cho người chơi, hoặc trả về Aj mặc định nếu món không phải hero
    public static void Apply(GameObject player, ShopItem item)
    {
        CharacterSwap swap = player.GetComponent<CharacterSwap>();
        GameObject model = ModelFor(item);
        if (model == null)
        {
            if (swap != null) swap.Restore();
            return;
        }
        if (swap == null) swap = player.AddComponent<CharacterSwap>();
        swap.Wear(item.id, model);
    }
}

// CHARACTER SWAP: thay mô hình 3D của nhân vật mà vẫn giữ nguyên Animator và bộ animation
public class CharacterSwap : MonoBehaviour
{
    Animator anim;
    Avatar originalAvatar;
    Vector3 originalScale;
    float originalHumanScale = 1f;
    readonly List<GameObject> originalParts = new List<GameObject>();
    readonly List<GameObject> wornParts = new List<GameObject>();
    string wornId;
    bool captured;
    Transform stash;

    // Lần đầu: ghi nhớ avatar, tỉ lệ và các phần mô hình gốc của Aj để có thể trả lại
    void Capture()
    {
        if (captured) return;
        anim = GetComponentInChildren<Animator>();
        if (anim == null) return;
        captured = true;
        originalAvatar = anim.avatar;
        originalScale = anim.transform.localScale;
        originalHumanScale = anim.isHuman ? anim.humanScale : 1f;
        Transform hips = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
        foreach (Transform c in anim.transform)
        {
            bool part = c.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
            if (!part && hips != null && (hips == c || hips.IsChildOf(c))) part = true;
            if (part) originalParts.Add(c.gameObject);
        }
    }

    public void Wear(string id, GameObject model)
    {
        Capture();
        if (anim == null || wornId == id) return;
        ClearWorn();

        Animator src = model.GetComponentInChildren<Animator>(true);
        // Tạo bản sao mô hình hero, chuyển các phần mesh của nó sang dưới Animator của người chơi
        GameObject shell = Instantiate(model);
        Animator shellAnim = shell.GetComponentInChildren<Animator>(true);
        Transform root = shellAnim != null ? shellAnim.transform : shell.transform;
        List<Transform> kids = new List<Transform>();
        foreach (Transform c in root) kids.Add(c);
        foreach (Transform c in kids)
        {
            c.SetParent(anim.transform, false);
            SetLayer(c.gameObject, anim.gameObject.layer);
            foreach (SkinnedMeshRenderer smr in c.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            wornParts.Add(c.gameObject);
        }
        Destroy(shell);

        if (stash == null)
        {
            stash = new GameObject("Original Model").transform;
            stash.SetParent(anim.transform.parent, false);
            stash.gameObject.SetActive(false);
        }
        // Cất mô hình Aj vào object "Original Model" đang tắt
        foreach (GameObject g in originalParts) if (g != null) g.transform.SetParent(stash, false);

        // Đổi Avatar (bản đồ xương Humanoid) rồi Rebind: animation của Aj tự chạy trên xương của hero mới (retargeting)
        anim.avatar = src.avatar;
        anim.Rebind();
        if (anim.transform != transform)
        {
            // Chỉnh tỉ lệ theo humanScale để hero cao hay thấp đều vừa với khối va chạm
            float k = Mathf.Clamp(originalHumanScale / Mathf.Max(0.01f, anim.humanScale), 0.4f, 2.5f);
            anim.transform.localScale = originalScale * k;
        }
        wornId = id;
        // Đo lại khối va chạm theo dáng hero và gắn động tác đứng chờ riêng
        BodyFit.Refit(gameObject);
        HeroIdle.Attach(gameObject, id);
    }

    // Trả lại mô hình Aj gốc
    public void Restore()
    {
        if (!captured || wornId == null) return;
        ClearWorn();
        foreach (GameObject g in originalParts) if (g != null) g.transform.SetParent(anim.transform, false);
        anim.avatar = originalAvatar;
        anim.transform.localScale = originalScale;
        anim.Rebind();
        BodyFit.Refit(gameObject);
        HeroIdle.Attach(gameObject, null);
    }

    void OnDestroy()
    {
        if (stash != null) Destroy(stash.gameObject);
    }

    void ClearWorn()
    {
        foreach (GameObject g in wornParts)
            if (g != null)
            {
                g.transform.SetParent(null, false);
                Destroy(g);
            }
        wornParts.Clear();
        wornId = null;
    }

    static void SetLayer(GameObject g, int layer)
    {
        g.layer = layer;
        foreach (Transform c in g.transform) SetLayer(c.gameObject, layer);
    }
}
