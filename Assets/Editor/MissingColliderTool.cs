using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MissingColliderTool
{
    const float MinSize = 0.3f;

    [MenuItem("Tools/Level/1. Find Missing Colliders")]
    static void Find()
    {
        List<MeshRenderer> found, skipped;
        Scan(out found, out skipped);
        List<Object> sel = new List<Object>();
        foreach (MeshRenderer r in found) sel.Add(r.gameObject);
        Selection.objects = sel.ToArray();
        Report("Missing collider", found, skipped);
        EditorUtility.DisplayDialog("Missing Colliders", "Found " + found.Count + " objects without collider (selected in Hierarchy).\nSkipped " + skipped.Count + " objects that have scripts / animation / physics.\n\nSee Console for the full list.", "OK");
    }

    [MenuItem("Tools/Level/2. Add Missing Colliders")]
    static void Add()
    {
        List<MeshRenderer> found, skipped;
        Scan(out found, out skipped);
        if (found.Count == 0)
        {
            EditorUtility.DisplayDialog("Missing Colliders", "Every solid object already has a collider.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Missing Colliders", "Add colliders to " + found.Count + " objects?\n(Ctrl+Z to undo, or Tools > Level > 3. Remove Auto Colliders)", "Add", "Cancel")) return;

        Undo.SetCurrentGroupName("Add Missing Colliders");
        int group = Undo.GetCurrentGroup();
        List<Object> sel = new List<Object>();
        int boxes = 0, meshes = 0;
        foreach (MeshRenderer r in found)
        {
            GameObject g = r.gameObject;
            Mesh m = g.GetComponent<MeshFilter>().sharedMesh;
            if (IsBoxLike(m))
            {
                BoxCollider b = Undo.AddComponent<BoxCollider>(g);
                b.center = m.bounds.center;
                b.size = m.bounds.size;
                boxes++;
            }
            else
            {
                MeshCollider mc = Undo.AddComponent<MeshCollider>(g);
                mc.sharedMesh = m;
                meshes++;
            }
            Undo.AddComponent<AutoCollider>(g);
            sel.Add(g);
        }
        Undo.CollapseUndoOperations(group);
        Selection.objects = sel.ToArray();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Report("Added collider", found, skipped);
        EditorUtility.DisplayDialog("Missing Colliders", "Added " + boxes + " BoxColliders and " + meshes + " MeshColliders.\nPress Ctrl+S to save the scene.", "OK");
    }

    [MenuItem("Tools/Level/3. Remove Auto Colliders")]
    static void Remove()
    {
        AutoCollider[] marks = Object.FindObjectsOfType<AutoCollider>(true);
        Undo.SetCurrentGroupName("Remove Auto Colliders");
        int group = Undo.GetCurrentGroup();
        foreach (AutoCollider a in marks)
        {
            foreach (Collider c in a.GetComponents<Collider>()) Undo.DestroyObjectImmediate(c);
            Undo.DestroyObjectImmediate(a);
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Missing Colliders", "Removed " + marks.Length + " auto colliders.", "OK");
    }

    static void Scan(out List<MeshRenderer> found, out List<MeshRenderer> skipped)
    {
        found = new List<MeshRenderer>();
        skipped = new List<MeshRenderer>();
        foreach (MeshRenderer r in Object.FindObjectsOfType<MeshRenderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (EditorUtility.IsPersistent(r)) continue;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            if (r.GetComponent<Collider>() != null) continue;
            int layer = r.gameObject.layer;
            if (layer == 2 || layer == 4 || layer == 5 || layer == 1) continue;
            string n = r.gameObject.name.ToLowerInvariant();
            if (n.Contains("template") || n.Contains("dust") || n.Contains("smoke") || n.Contains("fx") || n.Contains("glow")) continue;
            Bounds b = r.bounds;
            if (Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) < MinSize) continue;
            if (Covered(r.transform, b)) continue;
            if (Dynamic(r.transform))
            {
                skipped.Add(r);
                continue;
            }
            found.Add(r);
        }
    }

    static bool Covered(Transform t, Bounds rb)
    {
        List<Collider> cols = new List<Collider>();
        Transform p = t.parent;
        for (int i = 0; i < 4 && p != null; i++, p = p.parent) cols.AddRange(p.GetComponents<Collider>());
        cols.AddRange(t.GetComponentsInChildren<Collider>());
        float vol = Mathf.Max(1e-4f, rb.size.x * rb.size.y * rb.size.z);
        foreach (Collider c in cols)
        {
            if (c == null || !c.enabled) continue;
            Bounds cb = c.bounds;
            if (!cb.Intersects(rb)) continue;
            Vector3 lo = Vector3.Max(cb.min, rb.min), hi = Vector3.Min(cb.max, rb.max);
            Vector3 s = hi - lo;
            if (s.x * s.y * s.z / vol > 0.3f) return true;
        }
        return false;
    }

    static bool Dynamic(Transform t)
    {
        for (Transform p = t; p != null; p = p.parent)
        {
            if (p.GetComponent<Rigidbody>() != null || p.GetComponent<Animator>() != null || p.GetComponent<Animation>() != null || p.GetComponent<ParticleSystem>() != null) return true;
            foreach (MonoBehaviour mb in p.GetComponents<MonoBehaviour>())
            {
                if (mb == null || mb is AutoCollider) continue;
                if (mb.GetType().Assembly.GetName().Name == "Assembly-CSharp") return true;
            }
        }
        return false;
    }

    static bool IsBoxLike(Mesh m)
    {
        if (m.vertexCount <= 24) return true;
        string n = m.name.ToLowerInvariant();
        return n == "cube" || n.StartsWith("cube ") || n.Contains("box");
    }

    static void Report(string title, List<MeshRenderer> found, List<MeshRenderer> skipped)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine(title + ": " + found.Count);
        foreach (MeshRenderer r in found) sb.AppendLine("  + " + Path(r.transform));
        sb.AppendLine("Skipped (script / animation / physics): " + skipped.Count);
        foreach (MeshRenderer r in skipped) sb.AppendLine("  - " + Path(r.transform));
        Debug.Log(sb.ToString());
    }

    static string Path(Transform t)
    {
        string s = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            s = t.name + "/" + s;
        }
        return s;
    }
}
