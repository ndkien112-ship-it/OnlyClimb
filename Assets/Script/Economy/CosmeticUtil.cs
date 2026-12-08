using UnityEngine;

public static class CosmeticUtil
{
    /// <summary>Đổi màu chính của mọi material trên renderer (URP Lit dùng _BaseColor, built-in dùng _Color).</summary>
    public static void Tint(Renderer r, Color color)
    {
        if (r == null) return;

        Material[] mats = r.materials; // tạo instance riêng, không đụng vào asset gốc
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null) continue;
            if (mats[i].HasProperty("_BaseColor")) mats[i].SetColor("_BaseColor", color);
            if (mats[i].HasProperty("_Color")) mats[i].SetColor("_Color", color);
        }
    }
}
