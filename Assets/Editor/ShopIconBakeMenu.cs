using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ShopIconBakeMenu
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";

    static ShopIconBakeMenu()
    {
        EditorApplication.playModeStateChanged += OnMode;
    }

    [MenuItem("Tools/Shop/Bake 3D Icons")]
    static void Bake()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Shop Icons", "Hay tat Play mode truoc.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
        SessionState.SetBool(ShopIconBaker.RunFlag, true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Tools/Shop/Clear 3D Icons")]
    static void Clear()
    {
        if (AssetDatabase.IsValidFolder("Assets/Resources/ShopIcons") && EditorUtility.DisplayDialog("Shop Icons", "Xoa toan bo icon 3D da chup?", "Xoa", "Huy"))
            AssetDatabase.DeleteAsset("Assets/Resources/ShopIcons");
    }

    static void OnMode(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(ShopIconBaker.DoneFlag, false)) return;
        SessionState.SetBool(ShopIconBaker.DoneFlag, false);
        AssetDatabase.Refresh();
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/ShopIcons" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            bool dirty = false;
            if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }
        EditorUtility.DisplayDialog("Shop Icons", "Da chup " + SessionState.GetInt(ShopIconBaker.CountKey, 0) + " icon 3D vao Assets/Resources/ShopIcons.\nMo shop o main menu de xem.", "OK");
    }
}
