using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SkyLifeMenu
{
    [MenuItem("Tools/Sky Life/Create In Scene")]
    static void Create()
    {
        SkyLife existing = Object.FindObjectOfType<SkyLife>();
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            return;
        }
        GameObject go = new GameObject("Sky Life");
        go.AddComponent<SkyLife>();
        Undo.RegisterCreatedObjectUndo(go, "Create Sky Life");
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
    }
}
