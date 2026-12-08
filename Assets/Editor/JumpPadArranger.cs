using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class JumpPadArranger
{
    const string GroupName = "Jump Pad Course";
    static readonly float[] Distances = { 6.5f, 7f, 7.5f, 8f };
    static readonly float[] Rises = { 2.5f, 3f, 3.5f, 4f };
    const float Zigzag = 35f;

    [MenuItem("Tools/Jump Pads/Xep 5 be nhay")]
    static void Arrange()
    {
        GameObject source = FindSource();
        if (source == null)
        {
            EditorUtility.DisplayDialog("Jump Pads", "Khong tim thay be mau. Chon be jump trong Hierarchy roi chay lai.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Arrange Jump Pads");
        int undoGroup = Undo.GetCurrentGroup();

        Transform group = source.transform.parent;
        if (group == null || group.name != GroupName)
        {
            GameObject g = new GameObject(GroupName);
            Undo.RegisterCreatedObjectUndo(g, "Create Jump Pad Course");
            g.transform.position = source.transform.position;
            if (source.transform.parent != null) Undo.SetTransformParent(g.transform, source.transform.parent, "Parent group");
            Undo.SetTransformParent(source.transform, g.transform, "Group pads");
            group = g.transform;
        }

        for (int i = group.childCount - 1; i >= 0; i--)
        {
            Transform c = group.GetChild(i);
            if (c != source.transform) Undo.DestroyObjectImmediate(c.gameObject);
        }

        Undo.RecordObject(source, "Rename pad");
        source.name = "Jump Pad 1";

        JumpPad srcPad = source.GetComponent<JumpPad>();
        if (srcPad == null) srcPad = Undo.AddComponent<JumpPad>(source);

        Vector3 forward = FindDirection(source.transform);
        Vector3 pos = source.transform.position;

        for (int i = 0; i < Distances.Length; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, i % 2 == 0 ? Zigzag : -Zigzag, 0f) * forward;
            pos += dir * Distances[i] + Vector3.up * Rises[i];

            GameObject pad = Clone(source, group);
            Undo.RegisterCreatedObjectUndo(pad, "Create pad");
            pad.name = "Jump Pad " + (i + 2);
            pad.transform.SetPositionAndRotation(pos, source.transform.rotation);
            pad.transform.localScale = source.transform.localScale;

            JumpPad p = pad.GetComponent<JumpPad>();
            if (p == null) p = pad.AddComponent<JumpPad>();
            EditorUtility.CopySerialized(srcPad, p);
        }

        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = group.gameObject;
        EditorGUIUtility.PingObject(group.gameObject);
        EditorSceneManager.MarkSceneDirty(source.scene);
    }

    static GameObject FindSource()
    {
        GameObject sel = Selection.activeGameObject;
        if (sel != null && sel.scene.IsValid())
        {
            JumpPad jp = sel.GetComponentInParent<JumpPad>();
            if (jp != null) return jp.gameObject;
            GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(sel);
            if (root == null) root = sel;
            if (root.name.ToLower().Contains("jump")) return root;
        }

        GameObject fallback = null;
        foreach (Transform t in Object.FindObjectsOfType<Transform>(true))
        {
            if (t.name == "Jump Pad 1") return t.gameObject;
            if (fallback == null && t.name.ToLower() == "jump trap") fallback = t.gameObject;
        }
        return fallback;
    }

    static Vector3 FindDirection(Transform pad)
    {
        Vector3 p = pad.position;
        Transform best = null;
        float bestDist = 40f;

        foreach (GameObject root in pad.gameObject.scene.GetRootGameObjects())
        {
            if (!root.name.StartsWith("Pipe")) continue;
            Vector3 d = root.transform.position - p;
            d.y = 0f;
            float m = d.magnitude;
            if (m < bestDist)
            {
                bestDist = m;
                best = root.transform;
            }
        }

        Vector3 dir = best != null ? p - best.position : pad.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
        return dir.normalized;
    }

    static GameObject Clone(GameObject source, Transform parent)
    {
        if (PrefabUtility.IsAnyPrefabInstanceRoot(source))
        {
            Object asset = PrefabUtility.GetCorrespondingObjectFromSource(source);
            if (asset != null)
            {
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
                if (inst != null) return inst;
            }
        }
        return Object.Instantiate(source, parent);
    }
}
