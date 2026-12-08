using System.Collections.Generic;
using UnityEngine;

// Hai loại tiền và các loại hàng trong Shop
public enum CurrencyType { Gold, Gems }

public enum ShopCategory { Skin, Trail, DeathVfx, Accessory, Pet, Item, Character }

// Một món hàng: id, tên hiển thị, loại, loại tiền, giá, màu, mô tả
public class ShopItem
{
    public string id;
    public string displayName;
    public ShopCategory category;
    public CurrencyType currency;
    public int price;      // 0 = miễn phí / mặc định
    public Color color;    // màu skin / màu vệt đuôi / màu hiệu ứng chết
    public string description;

    public ShopItem(string id, string displayName, ShopCategory category,
                    CurrencyType currency, int price, Color color, string description = "")
    {
        this.description = description;
        this.id = id;
        this.displayName = displayName;
        this.category = category;
        this.currency = currency;
        this.price = price;
        this.color = color;
    }
}

/// <summary>
/// Danh sách hàng hóa. Tất cả đều là đồ thẩm mỹ (không ảnh hưởng vật lý / hitbox).
/// Muốn thêm món mới chỉ cần thêm 1 dòng vào đây.
/// </summary>
public static class ShopCatalog
{
    public static readonly string DefaultSkinId = "skin_default";
    public static readonly string DefaultTrailId = "trail_none";
    public static readonly string DefaultDeathVfxId = "death_default";
    public static readonly string DefaultAccessoryId = "acc_none";
    public static readonly string DefaultPetId = "pet_none";
    public static readonly string DefaultCharacterId = "char_default";

    public static readonly List<ShopItem> Items = new List<ShopItem>
    {
        new ShopItem("skin_default", "Default",     ShopCategory.Skin, CurrencyType.Gold, 0,   Color.white, "The original climber"),
        new ShopItem("skin_ninja",   "Ninja",       ShopCategory.Skin, CurrencyType.Gold, 100, new Color(0.12f, 0.12f, 0.15f), "Matte black suit, faint shadow wisps"),
        new ShopItem("skin_robot",   "Robot",       ShopCategory.Skin, CurrencyType.Gold, 150, new Color(0.55f, 0.65f, 0.75f), "Polished chrome with data pixels"),
        new ShopItem("skin_anime",   "Anime",       ShopCategory.Skin, CurrencyType.Gold, 200, new Color(1f, 0.55f, 0.75f), "Pastel pink with sparkles"),
        new ShopItem("skin_frost",   "Frost",       ShopCategory.Skin, CurrencyType.Gold, 250, new Color(0.75f, 0.9f, 1f), "Glossy ice body, falling snowflakes"),
        new ShopItem("skin_lava",    "Lava Walker", ShopCategory.Skin, CurrencyType.Gold, 300, new Color(1f, 0.35f, 0.05f), "Glowing magma body with embers"),
        new ShopItem("skin_shadow",  "Shadow",      ShopCategory.Skin, CurrencyType.Gold, 350, new Color(0.35f, 0.05f, 0.6f), "Void black with a purple aura"),
        new ShopItem("skin_neon",    "Neon",        ShopCategory.Skin, CurrencyType.Gems, 40,  new Color(0f, 1f, 0.85f), "Pulsing color-shifting glow"),
        new ShopItem("skin_gold",    "Golden",      ShopCategory.Skin, CurrencyType.Gems, 60,  new Color(1f, 0.8f, 0.2f), "Pure shiny gold with glitter"),
        new ShopItem("skin_rainbow", "Rainbow",     ShopCategory.Skin, CurrencyType.Gems, 80,  new Color(1f, 0.4f, 0.8f), "Cycles through every color"),

        new ShopItem("char_default", "Aj", ShopCategory.Character, CurrencyType.Gold, 0, new Color(0.55f, 0.75f, 1f), "The original climber"),

        new ShopItem("trail_none",      "None",         ShopCategory.Trail, CurrencyType.Gold, 0,   new Color(0f, 0f, 0f, 0f), "No trail"),
        new ShopItem("trail_fire",      "Fire",         ShopCategory.Trail, CurrencyType.Gold, 80,  new Color(1f, 0.45f, 0.1f), "Blazing flames and sparks"),
        new ShopItem("trail_smoke",     "Dark Smoke",   ShopCategory.Trail, CurrencyType.Gold, 120, new Color(0.3f, 0.1f, 0.4f), "Billowing shadow smoke"),
        new ShopItem("trail_stardust",  "Stardust",     ShopCategory.Trail, CurrencyType.Gold, 150, new Color(0.75f, 0.85f, 1f), "Twinkling stars behind you"),
        new ShopItem("trail_sakura",    "Sakura",       ShopCategory.Trail, CurrencyType.Gold, 180, new Color(1f, 0.72f, 0.85f), "Drifting cherry blossom petals"),
        new ShopItem("trail_frost",     "Frost Wind",   ShopCategory.Trail, CurrencyType.Gold, 200, new Color(0.6f, 0.85f, 1f), "Icy ribbon and snowflakes"),
        new ShopItem("trail_glitch",    "Glitch",       ShopCategory.Trail, CurrencyType.Gems, 25,  new Color(0f, 1f, 0.8f), "Broken RGB signal"),
        new ShopItem("trail_rainbow",   "Rainbow",      ShopCategory.Trail, CurrencyType.Gems, 45,  new Color(1f, 0.5f, 0.9f), "Flowing rainbow ribbon"),
        new ShopItem("trail_lightning", "Lightning",    ShopCategory.Trail, CurrencyType.Gems, 60,  new Color(0.5f, 0.75f, 1f), "Crackling electric bolt"),

        new ShopItem("death_default",   "Steam (default)", ShopCategory.DeathVfx, CurrencyType.Gold, 0,   Color.white, "Classic puff of steam"),
        new ShopItem("death_voxel",     "Voxel Burst",     ShopCategory.DeathVfx, CurrencyType.Gold, 100, new Color(0.4f, 0.9f, 0.4f), "Explode into bouncing blocks"),
        new ShopItem("death_confetti",  "Confetti Pop",    ShopCategory.DeathVfx, CurrencyType.Gold, 120, new Color(1f, 0.6f, 0.3f), "Party time, even in death"),
        new ShopItem("death_stone",     "Shattered Stone", ShopCategory.DeathVfx, CurrencyType.Gold, 150, new Color(0.55f, 0.55f, 0.55f), "Crumble into rock and dust"),
        new ShopItem("death_soul",      "Soul Ascend",     ShopCategory.DeathVfx, CurrencyType.Gold, 180, new Color(0.6f, 0.8f, 1f), "Your spirit floats away"),
        new ShopItem("death_firework",  "Firework",        ShopCategory.DeathVfx, CurrencyType.Gold, 250, new Color(1f, 0.3f, 0.4f), "Launch up and burst in the sky"),
        new ShopItem("death_tomb",      "Tombstone",       ShopCategory.DeathVfx, CurrencyType.Gems, 30,  new Color(0.7f, 0.7f, 0.7f), "A grave rises from the ground"),
        new ShopItem("death_lightning", "Thunder Strike",  ShopCategory.DeathVfx, CurrencyType.Gems, 50,  new Color(0.6f, 0.8f, 1f), "Struck down by lightning"),
        new ShopItem("death_blackhole", "Black Hole",      ShopCategory.DeathVfx, CurrencyType.Gems, 70,  new Color(0.5f, 0.2f, 0.9f), "Sucked into the void"),

        new ShopItem("acc_none",      "None",          ShopCategory.Accessory, CurrencyType.Gold, 0,   new Color(0f, 0f, 0f, 0f), "No accessory"),
        new ShopItem("acc_halo",      "Angel Halo",    ShopCategory.Accessory, CurrencyType.Gold, 150, new Color(1f, 0.9f, 0.5f), "Glowing ring floating above your head"),
        new ShopItem("acc_orbs",      "Spirit Orbs",   ShopCategory.Accessory, CurrencyType.Gold, 180, new Color(0.2f, 0.9f, 1f), "Three glowing orbs circle around you"),
        new ShopItem("acc_scarf",     "Hero Scarf",    ShopCategory.Accessory, CurrencyType.Gold, 220, new Color(0.85f, 0.1f, 0.12f), "Long red scarf flowing in the wind"),
        new ShopItem("acc_crown",     "Floating Crown", ShopCategory.Accessory, CurrencyType.Gold, 300, new Color(1f, 0.78f, 0.2f), "Gold crown hovering above your head"),
        new ShopItem("acc_wings",     "Angel Wings",   ShopCategory.Accessory, CurrencyType.Gold, 450, new Color(0.95f, 0.95f, 1f), "Feathered wings that flap when you jump"),
        new ShopItem("acc_batwings",  "Demon Wings",   ShopCategory.Accessory, CurrencyType.Gems, 50,  new Color(0.5f, 0.05f, 0.08f), "Dark leathery wings"),
        new ShopItem("acc_jetpack",   "Jetpack",       ShopCategory.Accessory, CurrencyType.Gems, 70,  new Color(1f, 0.5f, 0.15f), "Rocket boosters blast fire on every jump"),

        new ShopItem("pet_none",   "None",         ShopCategory.Pet, CurrencyType.Gold, 0,   new Color(0f, 0f, 0f, 0f), "No pet"),
        new ShopItem("pet_slime",  "Jelly Slime",  ShopCategory.Pet, CurrencyType.Gold, 150, new Color(0.45f, 0.85f, 1f), "Bouncy jelly that hops after you"),
        new ShopItem("pet_spirit", "Fire Spirit",  ShopCategory.Pet, CurrencyType.Gold, 200, new Color(1f, 0.45f, 0.1f), "A tiny living flame"),
        new ShopItem("pet_ice",    "Ice Spirit",   ShopCategory.Pet, CurrencyType.Gold, 200, new Color(0.45f, 0.8f, 1f), "Chilly wisp sprinkling snowflakes"),
        new ShopItem("pet_leaf",   "Nature Spirit", ShopCategory.Pet, CurrencyType.Gold, 200, new Color(0.4f, 0.95f, 0.4f), "Leafy wisp full of life"),
        new ShopItem("pet_ghost",  "Boo Ghost",    ShopCategory.Pet, CurrencyType.Gold, 250, new Color(0.85f, 0.9f, 1f), "A friendly little ghost"),
        new ShopItem("pet_drone",  "Mini Drone",   ShopCategory.Pet, CurrencyType.Gold, 300, new Color(0.2f, 0.8f, 1f), "Hovering robot drone"),
        new ShopItem("pet_dino",   "Baby Dino",    ShopCategory.Pet, CurrencyType.Gold, 400, new Color(0.35f, 0.75f, 0.3f), "Tiny T-rex waddling behind you"),
        new ShopItem("pet_lion",   "Lion Cub",     ShopCategory.Pet, CurrencyType.Gold, 450, new Color(0.95f, 0.72f, 0.35f), "Brave little king of the climb"),
        new ShopItem("pet_eagle",  "Eagle",        ShopCategory.Pet, CurrencyType.Gems, 50,  new Color(0.42f, 0.26f, 0.14f), "Majestic eagle soaring above"),
        new ShopItem("item_checkpoint", "Portable Checkpoint", ShopCategory.Item, CurrencyType.Gold, 800, new Color(0.3f, 1f, 0.75f), "Hold E anywhere to plant it. Respawn there once."),

        new ShopItem("pet_ship",   "Starship",     ShopCategory.Pet, CurrencyType.Gems, 70,  new Color(0.9f, 0.2f, 0.25f), "Mini spaceship escort with jet engine"),
    };

    // Hàm khởi tạo tĩnh: chạy 1 lần, thêm các hero đọc từ thư mục Resources/Characters vào danh sách
    static ShopCatalog()
    {
        CharacterSkins.Register(Items);
    }

    // Tìm món hàng theo id
    public static ShopItem Get(string id)
    {
        for (int i = 0; i < Items.Count; i++)
            if (Items[i].id == id) return Items[i];
        return null;
    }

    // Món mặc định của từng loại (khi chưa mua gì)
    public static string DefaultIdFor(ShopCategory category)
    {
        switch (category)
        {
            case ShopCategory.Skin: return DefaultSkinId;
            case ShopCategory.Trail: return DefaultTrailId;
            case ShopCategory.Accessory: return DefaultAccessoryId;
            case ShopCategory.Pet: return DefaultPetId;
            case ShopCategory.Item: return "";
            case ShopCategory.Character: return DefaultCharacterId;
            default: return DefaultDeathVfxId;
        }
    }
}
