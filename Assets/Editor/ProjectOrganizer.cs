using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class ProjectOrganizer
{
    const string DoneKey = "OnlyClimb_Organized_v1";

    static readonly string[,] Moves =
    {
        { "Assets/GameIcon.png", "Assets/Art/UI" },
        { "Assets/giao diện chính.png", "Assets/Art/UI" },
        { "Assets/Goal_Mat.mat", "Assets/Materials" },
        { "Assets/Ground_mat.mat", "Assets/Materials" },
        { "Assets/Lava_mat.mat", "Assets/Materials" },
        { "Assets/RailMat.mat", "Assets/Materials" },
        { "Assets/GoalCheck.cs", "Assets/Script/Level" },
        { "Assets/PlayerGoalDetector.cs", "Assets/Script/Level" },
        { "Assets/PlatformSpawner.cs", "Assets/Script/Level" },
        { "Assets/LavaTextureScroll.cs", "Assets/Script/World" },
        { "Assets/MainMenuManager.cs", "Assets/Script/Menu" },
        { "Assets/GoalPlatform.prefab", "Assets/Prefabs" },
        { "Assets/PlayerAnimator.controller", "Assets/Character/Animators" },
        { "Assets/Scenes/New Animator Controller.controller", "Assets/Character/Animators" },
        { "Assets/Matcha World SDF.asset", "Assets/Fonts" },
        { "Assets/Matcha World.otf", "Assets/Fonts" },
        { "Assets/UniversalRenderPipelineGlobalSettings.asset", "Assets/Settings" },
        { "Assets/Scene/Main menu.unity", "Assets/Scenes" },
        { "Assets/EmaceArt", "Assets/ThirdParty" },
        { "Assets/ithappy", "Assets/ThirdParty" },
        { "Assets/Megapoly.Art", "Assets/ThirdParty" },
        { "Assets/Obstacle Pack", "Assets/ThirdParty" },
        { "Assets/OnePotatoKingdom_PipeDreamPack", "Assets/ThirdParty" },
        { "Assets/OnlyClimb_Mechanics_Shop", "Assets/ThirdParty" },
        { "Assets/PolyKebap", "Assets/ThirdParty" },
        { "Assets/Skyden_Games", "Assets/ThirdParty" },
        { "Assets/Soda by Poly by Google - 2w4Av7jJ2_B", "Assets/ThirdParty" },
        { "Assets/Supercyan Free Forest Sample", "Assets/ThirdParty" },
        { "Assets/TrueTrackSystem", "Assets/ThirdParty" },
        { "Assets/UnityTechnologies", "Assets/ThirdParty" },
        { "Assets/WC", "Assets/ThirdParty" },
        { "Assets/source", "Assets/ThirdParty/Models" },
        { "Assets/source 1", "Assets/ThirdParty/Models" },
        { "Assets/textures", "Assets/ThirdParty/Models" },
        { "Assets/textures 1", "Assets/ThirdParty/Models" },
    };

    static ProjectOrganizer()
    {
        if (EditorPrefs.GetBool(Key, false)) return;
        EditorApplication.delayCall += TryAuto;
    }

    static string Key { get { return DoneKey + "_" + Application.dataPath.GetHashCode(); } }

    static void TryAuto()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryAuto;
            return;
        }
        Organize();
    }

    [MenuItem("Tools/Project/Organize Assets")]
    public static void Organize()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[ProjectOrganizer] Stop Play mode first.");
            return;
        }
        List<string> log = new List<string>();
        int moved = 0;
        for (int i = 0; i < Moves.GetLength(0); i++)
        {
            string src = Moves[i, 0], dir = Moves[i, 1];
            if (!File.Exists(src) && !Directory.Exists(src)) continue;
            EnsureFolder(dir);
            string dst = dir + "/" + Path.GetFileName(src);
            if (File.Exists(dst) || Directory.Exists(dst))
            {
                log.Add("skip (exists): " + dst);
                continue;
            }
            string err = AssetDatabase.MoveAsset(src, dst);
            if (string.IsNullOrEmpty(err))
            {
                moved++;
                log.Add(src + "  ->  " + dst);
            }
            else log.Add("FAILED " + src + ": " + err);
        }
        if (AssetDatabase.IsValidFolder("Assets/Scene") && AssetDatabase.FindAssets("", new[] { "Assets/Scene" }).Length == 0)
            AssetDatabase.DeleteAsset("Assets/Scene");

        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        for (int i = 0; i < scenes.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(scenes[i].guid.ToString());
            if (!string.IsNullOrEmpty(path)) scenes[i] = new EditorBuildSettingsScene(path, scenes[i].enabled);
        }
        EditorBuildSettings.scenes = scenes;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorPrefs.SetBool(Key, true);
        Debug.Log("[ProjectOrganizer] Moved " + moved + " items.\n" + string.Join("\n", log.ToArray()));
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
