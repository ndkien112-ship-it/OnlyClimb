using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class PetLibraryBuilder
{
    const string AssetPath = "Assets/Resources/PetLibrary.asset";

    static readonly string[] Models = { "oodi", "oobi", "oopi", "ooli", "oozi" };

    [MenuItem("Tools/Shop/Rebuild Pet Library")]
    static void Rebuild()
    {
        Build(true);
    }

    static void Build(bool force)
    {
        PetLibrary lib = AssetDatabase.LoadAssetAtPath<PetLibrary>(AssetPath);
        if (lib != null && !force && lib.entries.Count >= Models.Length) return;

        if (lib == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            lib = ScriptableObject.CreateInstance<PetLibrary>();
            AssetDatabase.CreateAsset(lib, AssetPath);
        }
        lib.entries.Clear();

        foreach (string m in Models)
        {
            string path = FindFbx("character-" + m);
            if (path == null) continue;
            PetLibrary.Entry e = new PetLibrary.Entry();
            e.id = "pet_" + m;
            e.model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                AnimationClip c = o as AnimationClip;
                if (c == null || c.name.StartsWith("__preview__")) continue;
                switch (c.name)
                {
                    case "idle": e.idle = c; break;
                    case "walk": e.walk = c; break;
                    case "sprint": e.run = c; break;
                    case "jump": e.jump = c; break;
                    case "emote-yes": e.happy = c; break;
                }
            }
            lib.entries.Add(e);
        }

        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        if (force) Debug.Log("Pet Library: " + lib.entries.Count + " pet.");
    }

    static string FindFbx(string name)
    {
        foreach (string guid in AssetDatabase.FindAssets(name))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.ToLower().EndsWith("/" + name + ".fbx")) return p;
        }
        return null;
    }
}
