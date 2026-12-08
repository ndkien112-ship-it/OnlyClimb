using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AudioManagerMenu
{
    [MenuItem("Tools/Audio/Create AudioManager In Scene")]
    static void Create()
    {
        AudioManager existing = Object.FindObjectOfType<AudioManager>();
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            return;
        }
        GameObject g = new GameObject("AudioManager");
        g.AddComponent<AudioManager>();
        Undo.RegisterCreatedObjectUndo(g, "Create AudioManager");
        Selection.activeGameObject = g;
        EditorSceneManager.MarkSceneDirty(g.scene);
    }
}
