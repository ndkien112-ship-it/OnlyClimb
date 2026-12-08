using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class SoundOrganizer
{
    const string Root = "Assets/Resources/Sounds";
    const string DoneKey = "oc_sound_organized_v2";

    static readonly string[][] Imported =
    {
        new[] { "287c2e7c29be63944a3cfe8acec7a0cd", "01_Player", "player_jump" },
        new[] { "7ca99cc66e6e9bf48978eb7910f9cfcd", "01_Player", "player_land" },
        new[] { "14203fbed8615f94da9f522772927c62", "01_Player", "player_lava_death" },
        new[] { "1c87150cc6af0894496815f8cf1eee4f", "10_Music", "bgm_synthwave" }
    };

    static SoundOrganizer()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(DoneKey, false)) return;
            Organize(false);
            EditorPrefs.SetBool(DoneKey, true);
        };
    }

    [MenuItem("Tools/Sounds/Organize Sound Folders")]
    static void Menu()
    {
        int n = Organize(true);
        EditorUtility.DisplayDialog("Sounds", "Da sap xep " + n + " file am thanh vao thu muc theo nhom.", "OK");
    }

    static int Organize(bool log)
    {
        if (!AssetDatabase.IsValidFolder(Root)) return 0;
        int moved = 0;
        foreach (string[] m in Imported)
        {
            string from = AssetDatabase.GUIDToAssetPath(m[0]);
            if (string.IsNullOrEmpty(from)) continue;
            string folder = Root + "/" + m[1];
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Root, m[1]);
            string to = folder + "/" + m[2] + Path.GetExtension(from);
            if (from == to) continue;
            string err = AssetDatabase.MoveAsset(from, to);
            if (string.IsNullOrEmpty(err)) moved++;
            else if (log) Debug.LogWarning("SoundOrganizer: " + err);
        }
        foreach (string[] g in SoundBank.Groups)
        {
            string folder = Root + "/" + g[0];
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Root, g[0]);
            for (int i = 1; i < g.Length; i++)
            {
                string src = Root + "/" + g[i] + ".mp3";
                string dst = folder + "/" + g[i] + ".mp3";
                if (File.Exists(src) && !File.Exists(dst))
                {
                    string err = AssetDatabase.MoveAsset(src, dst);
                    if (string.IsNullOrEmpty(err)) moved++;
                    else if (log) Debug.LogWarning("SoundOrganizer: " + err);
                }
                Object a = AssetDatabase.LoadAssetAtPath<Object>(dst);
                if (a != null) AssetDatabase.SetLabels(a, new[] { g[0].Substring(3) });
            }
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return moved;
    }
}
