using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

public static class MinecartTrackFixer
{
    [MenuItem("Tools/Minecart/Fix Track")]
    static void Fix()
    {
        int smoothed = 0;
        int rebuilt = 0;
        HashSet<SplineContainer> done = new HashSet<SplineContainer>();

        foreach (SplineInstantiate si in Object.FindObjectsOfType<SplineInstantiate>())
        {
            SplineContainer c = si.Container;
            if (c != null && done.Add(c)) smoothed += Smooth(c);

            float len = PieceLength(si);
            Undo.RecordObject(si, "Fix Minecart Track");
            si.InstantiateMethod = SplineInstantiate.Method.LinearDistance;
            if (len > 0.05f)
            {
                si.MinSpacing = len * 0.99f;
                si.MaxSpacing = len * 0.99f;
            }
            si.UpdateInstances();
            EditorUtility.SetDirty(si);
            rebuilt++;
        }

        foreach (SplineAnimate sa in Object.FindObjectsOfType<SplineAnimate>())
        {
            SplineContainer c = sa.Container;
            if (c != null && done.Add(c)) smoothed += Smooth(c);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Minecart track: lam muot " + smoothed + " spline, xep lai " + rebuilt + " doan ray. Ctrl+Z de hoan tac.");
    }

    static int Smooth(SplineContainer c)
    {
        Undo.RecordObject(c, "Fix Minecart Track");
        int n = 0;
        foreach (Spline s in c.Splines)
        {
            if (s.Count < 2) continue;
            s.SetTangentMode(TangentMode.AutoSmooth);
            n++;
        }
        EditorUtility.SetDirty(c);
        return n;
    }

    static float PieceLength(SplineInstantiate si)
    {
        if (si.itemsToInstantiate == null || si.itemsToInstantiate.Length == 0) return 0f;
        GameObject prefab = si.itemsToInstantiate[0].Prefab;
        if (prefab == null) return 0f;

        Transform root = prefab.transform;
        Bounds b = new Bounds();
        bool first = true;
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = m.MultiplyPoint3x4(new Vector3(
                    (i & 1) == 0 ? mb.min.x : mb.max.x,
                    (i & 2) == 0 ? mb.min.y : mb.max.y,
                    (i & 4) == 0 ? mb.min.z : mb.max.z));
                if (first) { b = new Bounds(p, Vector3.zero); first = false; }
                else b.Encapsulate(p);
            }
        }
        if (first) return 0f;

        Vector3 size = Vector3.Scale(b.size, root.localScale);
        string axis = si.ForwardAxis.ToString();
        if (axis.Contains("X")) return Mathf.Abs(size.x);
        if (axis.Contains("Y")) return Mathf.Abs(size.y);
        return Mathf.Abs(size.z);
    }
}
