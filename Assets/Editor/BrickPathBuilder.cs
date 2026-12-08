using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BrickPathBuilder
{
    const string StepName = "brick step ";
    const float MaxRise = 2.2f;
    const float MinGap = 2.5f;
    const int Sweep = 4;

    [MenuItem("Tools/Level/Build Brick Path To Door")]
    static void Build()
    {
        GameObject door = null;
        List<GameObject> bricks = new List<GameObject>();
        List<GameObject> oldSteps = new List<GameObject>();
        foreach (GameObject g in Object.FindObjectsOfType<GameObject>())
        {
            if (g.transform.parent != null) continue;
            string nm = g.name.ToLower();
            if (nm.StartsWith("door-rotate") && door == null) door = g;
            if (nm.StartsWith(StepName)) oldSteps.Add(g);
            else if (nm.StartsWith("brick")) bricks.Add(g);
        }
        if (door == null || bricks.Count == 0)
        {
            EditorUtility.DisplayDialog("Brick Path", "Can tim thay object 'door-rotate' va it nhat 1 'brick' trong scene.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        foreach (GameObject g in oldSteps) Undo.DestroyObjectImmediate(g);

        Bounds plat;
        if (!FindPlatform(door, out plat))
        {
            EditorUtility.DisplayDialog("Brick Path", "Khong tim thay be mat ben duoi cua door-rotate.", "OK");
            return;
        }

        GameObject last = bricks[0];
        foreach (GameObject b in bricks)
            if (WorldBounds(b).max.y > WorldBounds(last).max.y) last = b;
        Bounds lb = WorldBounds(last);
        float height = lb.max.y - last.transform.position.y;
        float size = Mathf.Max(lb.size.x, lb.size.z);

        Vector3 start = new Vector3(lb.center.x, lb.max.y, lb.center.z);
        Vector3 edge = new Vector3(Mathf.Clamp(start.x, plat.min.x, plat.max.x), plat.max.y, Mathf.Clamp(start.z, plat.min.z, plat.max.z));
        Vector3 flatDir = new Vector3(edge.x - start.x, 0f, edge.z - start.z);
        float flatDist = flatDir.magnitude;
        if (flatDist < 0.01f)
        {
            EditorUtility.DisplayDialog("Brick Path", "Brick cuoi cung dang nam ngay duoi cua.", "OK");
            return;
        }
        flatDir /= flatDist;
        Vector3 end = edge - flatDir * (size * 0.5f + 0.3f);
        Vector3 side = Vector3.Cross(Vector3.up, flatDir);

        bricks.Sort((u, v) => WorldBounds(u).max.y.CompareTo(WorldBounds(v).max.y));
        float spacing = 0f, step = 0f;
        int pairs = 0;
        for (int i = 1; i < bricks.Count; i++)
        {
            Bounds p0 = WorldBounds(bricks[i - 1]);
            Bounds p1 = WorldBounds(bricks[i]);
            Vector3 d = p1.center - p0.center;
            d.y = 0f;
            if (d.magnitude < size * 1.5f) continue;
            spacing += d.magnitude;
            step += Mathf.Abs(p1.max.y - p0.max.y);
            pairs++;
        }
        spacing = pairs > 0 ? spacing / pairs : size + MinGap * 2f;
        step = pairs > 0 ? step / pairs : MaxRise;
        spacing = Mathf.Max(spacing, size + MinGap);
        step = Mathf.Clamp(step, 0.8f, MaxRise);

        float rise = plat.max.y - start.y;
        float run = new Vector3(end.x - start.x, 0f, end.z - start.z).magnitude;
        int segs = Mathf.Max(Mathf.CeilToInt(Mathf.Max(0f, rise) / step), Mathf.CeilToInt(run / spacing), 2);
        float fwd = run / segs;
        float lat = Mathf.Sqrt(Mathf.Max(0f, spacing * spacing - fwd * fwd));

        Vector3[] pts = new Vector3[segs + 1];
        float offset = 0f;
        float dir = Vector3.Dot(new Vector3(lb.center.x - WorldBounds(bricks[Mathf.Max(0, bricks.Count - 2)]).center.x, 0f, lb.center.z - WorldBounds(bricks[Mathf.Max(0, bricks.Count - 2)]).center.z), side) >= 0f ? 1f : -1f;
        int run1 = Mathf.Max(1, Sweep / 2);
        int count = 0;
        for (int i = 1; i <= segs; i++)
        {
            offset += dir * lat;
            pts[i] = new Vector3(0f, 0f, fwd * i);
            pts[i].x = offset;
            count++;
            if (count >= run1) { dir = -dir; count = 0; run1 = Sweep; }
        }
        float residual = pts[segs].x;

        int made = 0;
        for (int i = 1; i < segs; i++)
        {
            float k = i / (float)segs;
            float x = pts[i].x - residual * k;
            Vector3 c = start + flatDir * pts[i].z + side * x;
            float top = Mathf.Lerp(start.y, plat.max.y, k);
            GameObject copy = Duplicate(last);
            if (copy == null) continue;
            copy.transform.SetParent(null, true);
            copy.transform.position = new Vector3(c.x, top - height, c.z);
            copy.transform.rotation = last.transform.rotation * Quaternion.Euler(0f, (i % 3) * 7f - 7f, 0f);
            copy.name = StepName + i;
            Undo.RegisterCreatedObjectUndo(copy, "Build Brick Path");
            made++;
        }
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorUtility.DisplayDialog("Brick Path", "Da xep " + made + " bac brick tu '" + last.name + "' len toi cua.\nCach nhau " + spacing.ToString("0.0") + "m, moi bac cao them " + (rise / segs).ToString("0.00") + "m.\nCtrl+Z de hoan tac.", "OK");
    }

    static bool FindPlatform(GameObject door, out Bounds best)
    {
        best = new Bounds();
        bool found = false;
        float area = 0f;
        Vector3 p = door.transform.position;
        foreach (Renderer r in Object.FindObjectsOfType<Renderer>())
        {
            if (r.transform.IsChildOf(door.transform)) continue;
            Bounds b = r.bounds;
            if (p.x < b.min.x - 0.5f || p.x > b.max.x + 0.5f || p.z < b.min.z - 0.5f || p.z > b.max.z + 0.5f) continue;
            if (Mathf.Abs(b.max.y - p.y) > 1.5f) continue;
            float a = b.size.x * b.size.z;
            if (a > area) { area = a; best = b; found = true; }
        }
        return found;
    }

    static Bounds WorldBounds(GameObject g)
    {
        Bounds b = new Bounds(g.transform.position, Vector3.zero);
        bool first = true;
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
        {
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static GameObject Duplicate(GameObject src)
    {
        Object[] keep = Selection.objects;
        Selection.objects = new Object[] { src };
        Unsupported.DuplicateGameObjectsUsingPasteboard();
        GameObject copy = Selection.activeGameObject;
        Selection.objects = keep;
        return copy != src ? copy : null;
    }
}
