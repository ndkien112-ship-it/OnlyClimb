using UnityEditor;
using UnityEngine;

public class LeviathanImport : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.Contains("Leviathan/Reaper")) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Legacy;
        mi.importAnimation = true;
        mi.importCameras = false;
        mi.importLights = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("Leviathan/Reaper")) return;
        TextureImporter ti = (TextureImporter)assetImporter;
        if (assetPath.Contains("_normal")) ti.textureType = TextureImporterType.NormalMap;
        ti.maxTextureSize = 2048;
        ti.mipmapEnabled = true;
    }
}
