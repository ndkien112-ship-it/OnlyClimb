using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class AvatarFix
{
    const string Folder = "Assets/Character";
    const string BaseModel = "Assets/Character/Aj.fbx";
    const string DoneKey = "oc_avatarfix_v1";

    static AvatarFix()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(DoneKey, false)) return;
            if (Run(false) >= 0) EditorPrefs.SetBool(DoneKey, true);
        };
    }

    [MenuItem("Tools/Character/Fix Leg Twist (Share Aj Avatar)")]
    static void Menu()
    {
        int n = Run(true);
        if (n >= 0) EditorUtility.DisplayDialog("Fix Leg Twist", "Da cap nhat " + n + " file animation dung chung Avatar cua Aj.", "OK");
    }

    static int Run(bool log)
    {
        Avatar avatar = null;
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(BaseModel))
            if (o is Avatar) { avatar = (Avatar)o; break; }
        if (avatar == null || !avatar.isHuman)
        {
            if (log) Debug.LogError("AvatarFix: khong tim thay Avatar Humanoid trong " + BaseModel);
            return -1;
        }

        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path == BaseModel || !path.ToLowerInvariant().EndsWith(".fbx")) continue;
            if (Path.GetDirectoryName(path).Replace('\\', '/') != Folder) continue;
            ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null || mi.animationType != ModelImporterAnimationType.Human) continue;
            if (mi.avatarSetup == ModelImporterAvatarSetup.CopyFromOther && mi.sourceAvatar == avatar) continue;
            mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            mi.sourceAvatar = avatar;
            mi.SaveAndReimport();
            changed++;
            if (log) Debug.Log("AvatarFix: " + path);
        }
        return changed;
    }
}
