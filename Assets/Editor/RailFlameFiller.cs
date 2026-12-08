using System.Collections.Generic;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

public static class RailFlameFiller
{
    const float maxDistanceToRail = 10f;
    const float endMargin = 12f;
    const int maxNew = 20;

    struct Sample
    {
        public GameObject go;
        public float dist;
        public Vector3 offset;
        public Quaternion rot;
    }

    [MenuItem("Tools/Minecart/Fill Flamethrowers")]
    static void Fill()
    {
        int cleaned = CleanStrays();
        List<Transform> jets = new List<Transform>();
        foreach (FlameJet j in Object.FindObjectsOfType<FlameJet>())
        {
            Transform root = RootOf(j);
            if (root.name.ToLower().Contains("flamethrower") && !jets.Contains(root)) jets.Add(root);
        }
        if (jets.Count == 0)
        {
            EditorUtility.DisplayDialog("Fill Flamethrowers", "Khong tim thay bay phun lua (FlameJet) nao trong scene.", "OK");
            return;
        }

        SplineContainer bestC = null;
        int bestS = -1;
        float bestScore = float.MaxValue;
        foreach (SplineContainer c in Object.FindObjectsOfType<SplineContainer>())
        {
            for (int s = 0; s < c.Splines.Count; s++)
            {
                if (c.Splines[s].Count < 2) continue;
                float score = 0f;
                int near = 0;
                foreach (Transform j in jets)
                {
                    float d = DistanceTo(c, s, j.transform.position);
                    if (d <= maxDistanceToRail) { near++; score += d; }
                }
                if (near == 0) continue;
                score = score / near - near * 100f;
                if (score < bestScore) { bestScore = score; bestC = c; bestS = s; }
            }
        }
        if (bestC == null)
        {
            EditorUtility.DisplayDialog("Fill Flamethrowers", "Khong co bay phun lua nao nam gan duong ray (trong " + maxDistanceToRail + "m).", "OK");
            return;
        }

        Spline spline = bestC.Splines[bestS];
        float length = spline.GetLength();
        List<Sample> samples = new List<Sample>();
        foreach (Transform j in jets)
        {
            if (DistanceTo(bestC, bestS, j.transform.position) > maxDistanceToRail) continue;
            float3 lp = bestC.transform.InverseTransformPoint(j.transform.position);
            float t;
            float3 nearest;
            SplineUtility.GetNearestPoint(spline, lp, out nearest, out t, 8, 4);
            Vector3 pos;
            Quaternion frame;
            Frame(bestC, spline, t, out pos, out frame);
            Sample sm = new Sample();
            sm.go = j.gameObject;
            sm.dist = spline.ConvertIndexUnit(t, PathIndexUnit.Normalized, PathIndexUnit.Distance);
            sm.offset = Quaternion.Inverse(frame) * (j.transform.position - pos);
            sm.rot = Quaternion.Inverse(frame) * j.transform.rotation;
            samples.Add(sm);
        }
        samples.Sort((a, b) => a.dist.CompareTo(b.dist));

        float spacing = 12f;
        if (samples.Count >= 2)
        {
            List<float> gaps = new List<float>();
            for (int i = 1; i < samples.Count; i++) gaps.Add(samples[i].dist - samples[i - 1].dist);
            gaps.Sort();
            spacing = Mathf.Max(4f, gaps[gaps.Count / 2]);
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        int made = 0;
        float d0 = samples[samples.Count - 1].dist;
        int existing = CountNamed();

        for (int k = 1; k <= maxNew; k++)
        {
            float d = d0 + spacing * k;
            if (d > length - endMargin) break;
            Sample src = samples[(samples.Count - 1 + k) % samples.Count];

            float t = spline.ConvertIndexUnit(d, PathIndexUnit.Distance, PathIndexUnit.Normalized);
            Vector3 pos;
            Quaternion frame;
            Frame(bestC, spline, t, out pos, out frame);

            GameObject copy = Duplicate(src.go);
            if (copy == null) continue;
            copy.transform.SetPositionAndRotation(pos + frame * src.offset, frame * src.rot);
            copy.name = "obstacle flamethrower (" + (existing + made + 1) + ")";
            FlameJet fj = copy.GetComponentInChildren<FlameJet>();
            if (fj != null) fj.startOffset = UnityEngine.Random.Range(0f, fj.restSeconds + fj.warnSeconds + fj.fireSeconds);
            Undo.RegisterCreatedObjectUndo(copy, "Fill Flamethrowers");
            made++;
        }
        Undo.CollapseUndoOperations(group);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        if (cleaned > 0) Debug.Log("Fill Flamethrowers: da xoa " + cleaned + " vong lua thua tu lan chay truoc.");
        Debug.Log("Fill Flamethrowers: co " + samples.Count + " bay mau, them " + made + " bay moi, cach nhau " + spacing.ToString("0.0") + "m. Ctrl+Z de hoan tac.");
        string msg = "Bay mau: " + samples.Count + "\nDa them: " + made + " bay\nKhoang cach: " + spacing.ToString("0.0") + "m\nDuong ray dai: " + length.ToString("0") + "m, bay cuoi dang o met " + d0.ToString("0") + ".";
        if (made == 0) msg += "\n\nKhong con cho trong phia sau bay cuoi cung.";
        EditorUtility.DisplayDialog("Fill Flamethrowers", msg, "OK");
    }

    static Transform RootOf(FlameJet j)
    {
        GameObject r = PrefabUtility.GetOutermostPrefabInstanceRoot(j.gameObject);
        if (r != null) return r.transform;
        Transform t = j.transform;
        while (t.parent != null && t.parent.name.ToLower().Contains("flamethrower")) t = t.parent;
        return t;
    }

    static int CleanStrays()
    {
        int n = 0;
        foreach (FlameJet j in Object.FindObjectsOfType<FlameJet>())
        {
            GameObject g = j.gameObject;
            if (g.transform.parent == null || !g.name.StartsWith("obstacle flamethrower (")) continue;
            if (g.GetComponentInChildren<MeshRenderer>(true) != null || g.GetComponentInChildren<SkinnedMeshRenderer>(true) != null) continue;
            if (PrefabUtility.IsPartOfPrefabInstance(g) && PrefabUtility.GetOutermostPrefabInstanceRoot(g) == g) continue;
            Undo.DestroyObjectImmediate(g);
            n++;
        }
        return n;
    }

    static int CountNamed()
    {
        int n = 0;
        foreach (Transform t in Object.FindObjectsOfType<Transform>())
            if (t.parent == null || !t.parent.name.ToLower().Contains("flamethrower"))
                if (t.name.ToLower().StartsWith("obstacle flamethrower")) n++;
        return n;
    }

    static float DistanceTo(SplineContainer c, int s, Vector3 world)
    {
        float3 lp = c.transform.InverseTransformPoint(world);
        float3 nearest;
        float t;
        SplineUtility.GetNearestPoint(c.Splines[s], lp, out nearest, out t, 6, 3);
        return Vector3.Distance(c.transform.TransformPoint(nearest), world);
    }

    static void Frame(SplineContainer c, Spline spline, float t, out Vector3 pos, out Quaternion frame)
    {
        float3 p, tan, up;
        spline.Evaluate(t, out p, out tan, out up);
        pos = c.transform.TransformPoint(p);
        Vector3 f = c.transform.TransformDirection(tan);
        Vector3 u = c.transform.TransformDirection(up);
        if (f.sqrMagnitude < 1e-6f) f = c.transform.forward;
        if (u.sqrMagnitude < 1e-6f) u = Vector3.up;
        frame = Quaternion.LookRotation(f.normalized, u.normalized);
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
