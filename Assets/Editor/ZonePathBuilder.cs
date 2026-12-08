using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

public static class ZonePathBuilder
{
    const string HolderName = "Zone Path";
    const float MergeHeight = 7f;

    [MenuItem("Tools/Zone/Apply Recommended Settings (Level 2)")]
    static void ApplyMenu()
    {
        ShrinkingZone zone = Object.FindObjectOfType<ShrinkingZone>();
        if (zone == null)
        {
            EditorUtility.DisplayDialog("Zone", "Khong tim thay ShrinkingZone trong scene.", "OK");
            return;
        }
        Apply(zone);
        EditorUtility.DisplayDialog("Zone", "Da ap dung thong so vong bo cho level 2:\n- Ban kinh dau 90m\n- 5 dot: 65m, 45m, 30m, 20m, 14m\n- Tong thoi gian khoang 5 phut\n- Ra ngoai vong duoc 6 giay", "OK");
    }

    static void Apply(ShrinkingZone zone)
    {
        Undo.RecordObject(zone, "Zone Settings");
        zone.initialRadius = 90f;
        zone.introSeconds = 6f;
        zone.outsideGraceSeconds = 6f;
        zone.phases = new[]
        {
            new ShrinkingZone.Phase { radius = 65f, waitSeconds = 45f, shrinkSeconds = 30f },
            new ShrinkingZone.Phase { radius = 45f, waitSeconds = 40f, shrinkSeconds = 30f },
            new ShrinkingZone.Phase { radius = 30f, waitSeconds = 35f, shrinkSeconds = 25f },
            new ShrinkingZone.Phase { radius = 20f, waitSeconds = 30f, shrinkSeconds = 25f },
            new ShrinkingZone.Phase { radius = 14f, waitSeconds = 20f, shrinkSeconds = 20f },
        };
        EditorUtility.SetDirty(zone);
        EditorSceneManager.MarkSceneDirty(zone.gameObject.scene);
    }

    [MenuItem("Tools/Zone/Build Zone Path (Level 2)")]
    static void Build()
    {
        ShrinkingZone zone = Object.FindObjectOfType<ShrinkingZone>();
        if (zone == null)
        {
            EditorUtility.DisplayDialog("Zone Path", "Khong tim thay ShrinkingZone trong scene.", "OK");
            return;
        }

        List<Vector3> pts = new List<Vector3>();
        if (zone.startPoint != null) pts.Add(zone.startPoint.position);
        Add(pts, "SummitPoint");

        GameObject track = Root("track");
        if (track != null)
        {
            SplineContainer best = null;
            float len = 0f;
            foreach (SplineContainer c in track.GetComponentsInChildren<SplineContainer>())
            {
                float l = c.CalculateLength();
                if (l > len) { len = l; best = c; }
            }
            if (best != null)
                for (float d = 0f; d <= len; d += 25f) pts.Add(best.EvaluatePosition(d / len));
        }

        GameObject pads = Root("Jump Pad Course");
        if (pads != null)
            foreach (Transform t in pads.transform)
                if (t.name.StartsWith("Jump Pad")) pts.Add(Center(t.gameObject));

        foreach (GameObject g in Roots())
        {
            string n = g.name;
            if (n.StartsWith("platform-ramp") || n.StartsWith("platform-overhang") || n.StartsWith("ladder-long") || n == "key" || n == "obstacle gyotine" || n == "pipe" || n.StartsWith("crossbow") || n == "block-moving-blue" || n == "brick" || n.StartsWith("brick (")) pts.Add(Center(g));
            if (n.StartsWith("brick step ")) pts.Add(Center(g));
        }

        GameObject door = Root("door-rotate");
        float topY = float.MaxValue;
        if (door != null)
        {
            Vector3 d = Center(door);
            pts.Add(d);
            topY = d.y + 2f;
        }

        float minY = zone.startPoint != null ? zone.startPoint.position.y - 5f : float.MinValue;
        pts.RemoveAll(p => p.y < minY || p.y > topY);
        pts.Sort((a, b) => a.y.CompareTo(b.y));

        List<Vector3> merged = new List<Vector3>();
        int i = 0;
        while (i < pts.Count)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            float y0 = pts[i].y;
            while (i < pts.Count && pts[i].y - y0 < MergeHeight) { sum += pts[i]; n++; i++; }
            merged.Add(sum / n);
        }
        if (door != null && merged.Count > 0)
        {
            Vector3 d = Center(door);
            merged[merged.Count - 1] = d;
        }
        if (merged.Count < 2)
        {
            EditorUtility.DisplayDialog("Zone Path", "Khong du diem moc de dung duong di.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Transform old = zone.transform.Find(HolderName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        GameObject holder = new GameObject(HolderName);
        Undo.RegisterCreatedObjectUndo(holder, "Build Zone Path");
        holder.transform.SetParent(zone.transform, true);

        Transform[] arr = new Transform[merged.Count];
        for (int k = 0; k < merged.Count; k++)
        {
            GameObject p = new GameObject("Point " + (k + 1));
            p.transform.SetParent(holder.transform, true);
            p.transform.position = merged[k];
            arr[k] = p.transform;
        }

        Undo.RecordObject(zone, "Build Zone Path");
        zone.followPath = true;
        zone.pathPoints = arr;
        EditorUtility.SetDirty(zone);
        Apply(zone);
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(zone.gameObject.scene);
        Selection.activeGameObject = zone.gameObject;
        EditorUtility.DisplayDialog("Zone Path", "Da tao " + merged.Count + " diem moc tu chan doi toi cua dich.\nTam vong bo se di theo cac diem nay theo do cao cua nhan vat.\nChon object vong bo de xem duong (Gizmos), keo diem nao lech cho dung duong leo.", "OK");
    }

    static IEnumerable<GameObject> Roots()
    {
        return EditorSceneManager.GetActiveScene().GetRootGameObjects();
    }

    static GameObject Root(string name)
    {
        foreach (GameObject g in Roots())
            if (g.name.Trim() == name) return g;
        return null;
    }

    static void Add(List<Vector3> pts, string name)
    {
        GameObject g = GameObject.Find(name);
        if (g != null) pts.Add(g.transform.position);
    }

    static Vector3 Center(GameObject g)
    {
        Bounds b = new Bounds(g.transform.position, Vector3.zero);
        bool any = false;
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return any ? new Vector3(b.center.x, b.max.y, b.center.z) : g.transform.position;
    }
}
