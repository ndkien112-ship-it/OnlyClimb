using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ShipGraveyardPlacer
{
    [MenuItem("Tools/Level 3/Place Shipwreck Graveyard + Zipline")]
    public static void Place()
    {
        LighthouseTower tower = Object.FindObjectOfType<LighthouseTower>();
        if (tower == null)
        {
            EditorUtility.DisplayDialog("Graveyard", "Chưa có Lighthouse trong scene.", "OK");
            return;
        }
        Vector3 axis = tower.Axis;
        Vector3 dir = Vector3.forward;
        GameObject yacht = GameObject.Find("Yacht");
        if (yacht != null)
        {
            Bounds b = new Bounds();
            bool has = false;
            foreach (Renderer r in yacht.GetComponentsInChildren<Renderer>())
            {
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            if (has)
            {
                Vector3 d = axis - b.center;
                d.y = 0f;
                if (d.sqrMagnitude > 1f) dir = d.normalized;
            }
        }

        foreach (string n in new[] { "Shipwreck Graveyard", "Zipline" })
        {
            GameObject old = GameObject.Find(n);
            if (old != null) Undo.DestroyObjectImmediate(old);
        }

        float dist = 620f;
        Vector3 center = axis + dir * dist;
        GameObject gy = new GameObject("Shipwreck Graveyard");
        Undo.RegisterCreatedObjectUndo(gy, "Graveyard");
        gy.transform.position = center;
        ShipGraveyard g = gy.AddComponent<ShipGraveyard>();
        g.approach = dir;
        g.landing = center - dir * g.nodeRadius + Vector3.up * 30f;
        g.Build();

        GameObject zg = new GameObject("Zipline");
        Undo.RegisterCreatedObjectUndo(zg, "Zipline");
        zg.transform.position = axis;
        Zipline z = zg.AddComponent<Zipline>();
        float galleryR = tower.RadiusAt(tower.TopY);
        z.start = axis + dir * (galleryR + 2.5f) + Vector3.up * (tower.TopY + 3.5f);
        z.end = g.landing + Vector3.up * 4f - dir * 2f;
        z.Build();

        SeaShipList list = Resources.Load<SeaShipList>("SeaShips");
        if (list != null && list.ships != null && list.ships.Length > 0)
        {
            GameObject wrecks = new GameObject("Wrecks");
            wrecks.transform.SetParent(gy.transform, false);
            Random.State keep = Random.state;
            Random.InitState(g.seed * 31);
            int k = 0;
            for (int i = 1; i < g.nodePoints.Count; i++)
            {
                Vector3 p = g.nodePoints[i];
                Vector3 prev = g.nodePoints[i - 1];
                Vector3 mid = Vector3.Lerp(prev, p, 0.5f);
                Vector3 seg = p - prev;
                seg.y = 0f;
                Vector3 side = Vector3.Cross(Vector3.up, seg.normalized);
                float la = Random.Range(45f, 65f), lb = Random.Range(35f, 50f);
                Wreck(list, k++, wrecks.transform, new Vector3(mid.x, 0f, mid.z) + side * (la * 0.32f + 9f), mid.y + Random.Range(2f, 8f), la, dir);
                Wreck(list, k++, wrecks.transform, new Vector3(mid.x, 0f, mid.z) - side * (lb * 0.32f + 9f), mid.y + Random.Range(-4f, 4f), lb, dir);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                Vector3 q = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(70f, 110f);
                Wreck(list, k++, wrecks.transform, q, Random.Range(8f, 22f), Random.Range(40f, 80f), dir);
            }
            Random.state = keep;
        }
        else Debug.LogWarning("Không tìm thấy Resources/SeaShips - bỏ qua xác tàu Kenney.");

        Selection.activeGameObject = null;
        EditorSceneManager.MarkSceneDirty(gy.scene);
    }

    static void Wreck(SeaShipList list, int k, Transform parent, Vector3 at, float topY, float length, Vector3 dir)
    {
        GameObject prefab = list.ships[k % list.ships.Length];
        if (prefab == null) return;
        GameObject w = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        w.name = "Wreck " + k;
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + Random.Range(-70f, 70f) + (k % 2 == 0 ? 90f : 0f);
        w.transform.rotation = Quaternion.Euler(Random.Range(-22f, 18f), yaw, Random.Range(-35f, 35f));
        w.transform.localScale = Vector3.one;
        Bounds b = Measure(w);
        float len = Mathf.Max(b.size.x, b.size.z);
        if (len > 0.01f) w.transform.localScale = Vector3.one * (length / len);
        b = Measure(w);
        w.transform.position += new Vector3(at.x - b.center.x, topY - b.max.y, at.z - b.center.z);
        foreach (MeshFilter mf in w.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
            mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }
    }

    static Bounds Measure(GameObject w)
    {
        Bounds b = new Bounds(w.transform.position, Vector3.zero);
        bool has = false;
        foreach (Renderer r in w.GetComponentsInChildren<Renderer>())
        {
            if (!has) { b = r.bounds; has = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }
}
