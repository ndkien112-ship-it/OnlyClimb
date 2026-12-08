using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

public static class AmbienceSetup
{
    const string ProfilePath = "Assets/Settings/AmbienceProfile.asset";

    [MenuItem("Tools/Scene/Setup World Ambience")]
    static void Setup()
    {
        WorldAmbience wa = Object.FindObjectOfType<WorldAmbience>();
        if (wa == null)
        {
            GameObject g = new GameObject("World Ambience");
            Undo.RegisterCreatedObjectUndo(g, "Setup World Ambience");
            wa = g.AddComponent<WorldAmbience>();
        }

        PostProcessProfile profile = GetProfile();

        Camera cam = Camera.main;
        if (cam != null)
        {
            Undo.RecordObject(cam, "Setup World Ambience");
            cam.allowHDR = true;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 6000f);

            PostProcessLayer layer = cam.GetComponent<PostProcessLayer>();
            if (layer == null) layer = Undo.AddComponent<PostProcessLayer>(cam.gameObject);
            PostProcessResources res = FindResources();
            layer.Init(res);
            layer.volumeTrigger = cam.transform;
            layer.volumeLayer = 1 << 0;
            layer.antialiasingMode = PostProcessLayer.Antialiasing.FastApproximateAntialiasing;
            layer.fastApproximateAntialiasing.fastMode = true;
            EditorUtility.SetDirty(layer);
        }

        PostProcessVolume vol = null;
        foreach (PostProcessVolume v in Object.FindObjectsOfType<PostProcessVolume>())
            if (v.isGlobal && v.sharedProfile == profile) { vol = v; break; }
        if (vol == null)
        {
            GameObject vg = new GameObject("PostFX Volume");
            vg.layer = 0;
            Undo.RegisterCreatedObjectUndo(vg, "Setup World Ambience");
            vol = vg.AddComponent<PostProcessVolume>();
        }
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.sharedProfile = profile;
        EditorUtility.SetDirty(vol);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = wa.gameObject;
        EditorUtility.DisplayDialog("World Ambience", "Da them World Ambience va hieu ung hau ky (Bloom, Color Grading, Vignette).\nBam Play de xem, roi Ctrl+S de luu scene.", "OK");
    }

    static PostProcessProfile GetProfile()
    {
        PostProcessProfile p = AssetDatabase.LoadAssetAtPath<PostProcessProfile>(ProfilePath);
        if (p != null) return p;

        if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
        p = ScriptableObject.CreateInstance<PostProcessProfile>();
        AssetDatabase.CreateAsset(p, ProfilePath);

        Bloom bloom = p.AddSettings<Bloom>();
        bloom.enabled.Override(true);
        bloom.intensity.Override(1.4f);
        bloom.threshold.Override(1.05f);
        bloom.softKnee.Override(0.55f);
        bloom.diffusion.Override(7f);

        ColorGrading cg = p.AddSettings<ColorGrading>();
        cg.enabled.Override(true);
        cg.gradingMode.Override(GradingMode.HighDefinitionRange);
        cg.tonemapper.Override(Tonemapper.ACES);
        cg.postExposure.Override(0.35f);
        cg.saturation.Override(8f);
        cg.contrast.Override(8f);

        Vignette vig = p.AddSettings<Vignette>();
        vig.enabled.Override(true);
        vig.intensity.Override(0.24f);
        vig.smoothness.Override(0.45f);

        foreach (PostProcessEffectSettings s in p.settings) AssetDatabase.AddObjectToAsset(s, p);
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }

    static PostProcessResources FindResources()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:PostProcessResources"))
        {
            PostProcessResources r = AssetDatabase.LoadAssetAtPath<PostProcessResources>(AssetDatabase.GUIDToAssetPath(guid));
            if (r != null) return r;
        }
        return null;
    }
}
