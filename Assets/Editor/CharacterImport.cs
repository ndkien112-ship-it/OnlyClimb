using System.Collections.Generic;
using System.IO;
using UnityEditor;

[InitializeOnLoad]
public class CharacterImport : AssetPostprocessor
{
    const string Dir = "Assets/Resources/Characters";
    const string TexDir = Dir + "/Textures";
    const string Mark = "oc_tex_extracted";

    static readonly List<string> pending = new List<string>();

    static CharacterImport()
    {
        EditorApplication.delayCall += () =>
        {
            if (!Directory.Exists(Dir)) return;
            foreach (string f in Directory.GetFiles(Dir, "*.fbx"))
            {
                string p = f.Replace('\\', '/');
                ModelImporter mi = AssetImporter.GetAtPath(p) as ModelImporter;
                if (mi != null && mi.userData != Mark && !pending.Contains(p)) pending.Add(p);
            }
            if (pending.Count > 0) ExtractPending();
        };
    }

    static bool InFolder(string path)
    {
        return path.Replace('\\', '/').StartsWith(Dir + "/");
    }

    void OnPreprocessModel()
    {
        if (!InFolder(assetPath)) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        mi.materialSearch = ModelImporterMaterialSearch.Local;
    }

    void OnPreprocessTexture()
    {
        if (!InFolder(assetPath)) return;
        TextureImporter ti = (TextureImporter)assetImporter;
        if (ti.maxTextureSize > 2048) ti.maxTextureSize = 2048;
        string lower = assetPath.ToLowerInvariant();
        if (lower.Contains("normal")) ti.textureType = TextureImporterType.NormalMap;
    }

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        bool touched = false;
        foreach (string[] group in new[] { imported, deleted, moved, movedFrom })
            foreach (string p in group)
                if (InFolder(p) && p.ToLowerInvariant().EndsWith(".fbx")) touched = true;
        if (touched) WriteManifest();

        foreach (string p in imported)
        {
            if (!InFolder(p) || !p.ToLowerInvariant().EndsWith(".fbx")) continue;
            ModelImporter mi = AssetImporter.GetAtPath(p) as ModelImporter;
            if (mi != null && mi.userData != Mark && !pending.Contains(p)) pending.Add(p);
        }
        if (pending.Count > 0)
        {
            EditorApplication.delayCall -= ExtractPending;
            EditorApplication.delayCall += ExtractPending;
        }
    }

    static void ExtractPending()
    {
        List<string> todo = new List<string>(pending);
        pending.Clear();
        if (!Directory.Exists(TexDir)) Directory.CreateDirectory(TexDir);
        foreach (string p in todo)
        {
            ModelImporter mi = AssetImporter.GetAtPath(p) as ModelImporter;
            if (mi == null) continue;
            mi.ExtractTextures(TexDir);
            mi.userData = Mark;
        }
        AssetDatabase.Refresh();
        foreach (string p in todo)
        {
            ModelImporter mi = AssetImporter.GetAtPath(p) as ModelImporter;
            if (mi != null) mi.SaveAndReimport();
        }
    }

    [MenuItem("Tools/Shop/Fix Character Textures")]
    static void FixAll()
    {
        if (!Directory.Exists(Dir)) return;
        foreach (string f in Directory.GetFiles(Dir, "*.fbx"))
        {
            string p = f.Replace('\\', '/');
            if (!pending.Contains(p)) pending.Add(p);
        }
        ExtractPending();
    }

    [MenuItem("Tools/Shop/Refresh Character List")]
    public static void WriteManifest()
    {
        if (!Directory.Exists(Dir)) return;
        List<string> names = new List<string>();
        foreach (string f in Directory.GetFiles(Dir, "*.fbx"))
        {
            string n = Path.GetFileNameWithoutExtension(f);
            if (!n.Contains("@")) names.Add(n);
        }
        names.Sort();
        string path = Dir + "/" + CharacterSkins.Manifest + ".txt";
        string text = string.Join("\n", names.ToArray());
        if (File.Exists(path) && File.ReadAllText(path) == text) return;
        File.WriteAllText(path, text);
        AssetDatabase.ImportAsset(path);
    }
}
