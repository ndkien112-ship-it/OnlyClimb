using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

[InitializeOnLoad]
public static class HeroShowcaseBuilder
{
    const string Folder = "Assets/Resources/Showcase";
    const string ControllerPath = Folder + "/HeroShowcase.controller";
    const string LibraryPath = Folder + "/ShowcaseLibrary.asset";
    const string DoneKey = "oc_showcase_built_v1";

    static readonly string[][] Moves =
    {
        new[] { "Pose", "READY!", "Assets/Character/Aj@Action Idle To Fight Idle.fbx" },
        new[] { "Jump", "JUMP!", "Assets/Character/Aj@Jump.fbx" },
        new[] { "Combo", "COMBO!", "Assets/Character/Aj@Punch Combo.fbx" },
        new[] { "Run", "SPRINT!", "Assets/Character/Fast Run.fbx" },
        new[] { "Leap", "BIG LEAP!", "Assets/Character/Aj@Jumping.fbx" }
    };

    static HeroShowcaseBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(DoneKey, false) && File.Exists(LibraryPath)) return;
            Build();
            EditorPrefs.SetBool(DoneKey, true);
        };
    }

    [MenuItem("Tools/Shop/Rebuild Hero Showcase")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "Showcase");

        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

        var states = new System.Collections.Generic.List<string>();
        var labels = new System.Collections.Generic.List<string>();
        var lengths = new System.Collections.Generic.List<float>();
        foreach (string[] m in Moves)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(m[2]).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null)
            {
                Debug.LogWarning("Hero showcase: khong tim thay animation " + m[2]);
                continue;
            }
            AnimatorState st = sm.AddState(m[0]);
            st.motion = clip;
            states.Add(m[0]);
            labels.Add(m[1]);
            lengths.Add(clip.length);
        }
        if (sm.states.Length > 0) sm.defaultState = sm.states[0].state;

        ShowcaseLibrary lib = AssetDatabase.LoadAssetAtPath<ShowcaseLibrary>(LibraryPath);
        if (lib == null)
        {
            lib = ScriptableObject.CreateInstance<ShowcaseLibrary>();
            AssetDatabase.CreateAsset(lib, LibraryPath);
        }
        lib.controller = ctrl;
        lib.defaultHero = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Character/Aj.fbx");
        lib.states = states.ToArray();
        lib.labels = labels.ToArray();
        lib.lengths = lengths.ToArray();
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        Debug.Log("Hero showcase: da tao " + states.Count + " dong tac trong " + ControllerPath);
    }
}
