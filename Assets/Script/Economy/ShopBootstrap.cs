using UnityEngine;

/// <summary>
/// Tự tạo toàn bộ hệ thống tiền / shop / HUD khi game chạy, không cần kéo thả gì trong scene.
/// </summary>
public static class ShopBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        if (CurrencyManager.Instance != null) return;

        GameObject go = new GameObject("OnlyClimb_Systems");
        Object.DontDestroyOnLoad(go);

        go.AddComponent<CurrencyManager>();
        go.AddComponent<CosmeticManager>();
        go.AddComponent<ShopUI>();
        go.AddComponent<GameHUD>();
        go.AddComponent<SettingsUI>();
        go.AddComponent<RewardsUI>();
    }
}
