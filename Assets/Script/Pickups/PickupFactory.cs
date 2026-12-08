using UnityEngine;

/// <summary>
/// Tạo sẵn Coin / Nước Tăng Lực / Nấm Lò Xo bằng primitive, để chạy được
/// mà không cần tự làm prefab. Sau này có model đẹp thì gán prefab riêng vào PlatformSpawner.
/// </summary>
public static class PickupFactory
{
    public static GameObject CreateCoin(Vector3 position)
    {
        GameObject root = new GameObject("Coin");
        root.transform.position = position;

        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        visual.transform.SetParent(root.transform, false);
        visual.transform.localScale = new Vector3(0.5f, 0.05f, 0.5f);
        visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        StripCollider(visual);
        CosmeticUtil.Tint(visual.GetComponent<Renderer>(), new Color(1f, 0.82f, 0.1f));

        SphereCollider col = root.AddComponent<SphereCollider>();
        col.radius = 0.5f;
        col.isTrigger = true;

        root.AddComponent<CoinPickup>();
        return root;
    }

    public static GameObject CreatePowerUp(PowerUpType type, Vector3 position)
    {
        GameObject root = new GameObject(type == PowerUpType.SpeedPotion ? "SpeedPotion" : "SpringMushroom");
        root.transform.position = position;

        if (type == PowerUpType.SpeedPotion)
        {
            // Chai nước: thân xanh lơ + nắp
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.transform.SetParent(root.transform, false);
            body.transform.localScale = new Vector3(0.35f, 0.3f, 0.35f);
            StripCollider(body);
            CosmeticUtil.Tint(body.GetComponent<Renderer>(), new Color(0.1f, 0.8f, 1f));

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0.38f, 0f);
            cap.transform.localScale = new Vector3(0.14f, 0.06f, 0.14f);
            StripCollider(cap);
            CosmeticUtil.Tint(cap.GetComponent<Renderer>(), new Color(0.9f, 0.9f, 0.9f));
        }
        else
        {
            // Nấm: thân trắng + mũ đỏ
            GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.transform.SetParent(root.transform, false);
            stem.transform.localPosition = new Vector3(0f, -0.1f, 0f);
            stem.transform.localScale = new Vector3(0.18f, 0.15f, 0.18f);
            StripCollider(stem);
            CosmeticUtil.Tint(stem.GetComponent<Renderer>(), new Color(0.95f, 0.92f, 0.8f));

            GameObject capTop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            capTop.transform.SetParent(root.transform, false);
            capTop.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            capTop.transform.localScale = new Vector3(0.5f, 0.3f, 0.5f);
            StripCollider(capTop);
            CosmeticUtil.Tint(capTop.GetComponent<Renderer>(), new Color(0.9f, 0.15f, 0.15f));
        }

        SphereCollider col = root.AddComponent<SphereCollider>();
        col.radius = 0.55f;
        col.isTrigger = true;

        PowerUpPickup pickup = root.AddComponent<PowerUpPickup>();
        pickup.type = type;
        return root;
    }

    /// <summary>Điểm giữa mặt trên của một platform (dựa vào Renderer bounds).</summary>
    public static Vector3 GetTopCenter(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return go.transform.position + Vector3.up;

        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return new Vector3(b.center.x, b.max.y, b.center.z);
    }

    private static void StripCollider(GameObject go)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.Destroy(c);
    }
}
