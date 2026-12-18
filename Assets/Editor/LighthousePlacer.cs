using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LighthousePlacer
{
    [MenuItem("Tools/Level 3/Place Lighthouse At Geyser Landing")]
    public static void Place()
    {
        WaterGeyser geyser = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<WaterGeyser>() : null;
        if (geyser == null) geyser = Object.FindObjectOfType<WaterGeyser>();
        PlayerController pc = Object.FindObjectOfType<PlayerController>();
        if (geyser == null || pc == null)
        {
            EditorUtility.DisplayDialog("Lighthouse", "Cần có 1 object Water Geyser và player trong scene.", "OK");
            return;
        }
        Bounds ship = new Bounds();
        bool hasShip = false;
        GameObject yacht = GameObject.Find("Yacht");
        if (yacht != null)
            foreach (Renderer r in yacht.GetComponentsInChildren<Renderer>())
            {
                if (!hasShip) { ship = r.bounds; hasShip = true; }
                else ship.Encapsulate(r.bounds);
            }

        Undo.RecordObject(geyser, "Aim Geyser");
        Vector3 n, d;
        float rad;
        geyser.Compute(out n, out rad, out d);
        Vector3 away = hasShip ? Flat(n - ship.center) : Flat(d);
        if (away.sqrMagnitude < 0.01f) away = Vector3.right;
        away.Normalize();

        float baseR = 12f, topR = 7f, climb = 70f;
        Vector3 land = Vector3.zero, center = Vector3.zero;
        bool ok = false;
        bool keepAim = geyser.followObjectTilt;
        Vector3 keepAngles = geyser.aimAngles;
        bool keepAuto = geyser.aimAtLighthouse;
        Transform keepTarget = geyser.aimTarget;
        geyser.aimAtLighthouse = false;
        geyser.aimTarget = null;
        geyser.Compute(out n, out rad, out d);
        for (int i = 0; i <= 32; i++)
        {
            if (i > 0)
            {
                float tilt = i * 2f;
                Vector3 want = Quaternion.AngleAxis(tilt, Vector3.Cross(Vector3.up, away)) * Vector3.up;
                geyser.followObjectTilt = false;
                geyser.aimAngles = Quaternion.FromToRotation(Vector3.up, want).eulerAngles;
                geyser.Compute(out n, out rad, out d);
            }
            land = Simulate(n, d, geyser.launchHeight, pc.gravity, pc.knockbackDrag);
            float bY = land.y - 1.2f;
            float rAt = Mathf.Lerp(baseR, topR, Mathf.Clamp01(bY / (bY + climb)));
            Vector3 outDir = hasShip ? Flat(land - ship.center) : away;
            if (outDir.sqrMagnitude < 0.01f) outDir = away;
            outDir.Normalize();
            center = Flat(land) + outDir * (rAt + 2.5f);
            if (!hasShip || !Overlaps(center, baseR * 2.6f + 4f, ship)) { ok = true; break; }
        }
        if (!ok)
        {
            geyser.followObjectTilt = keepAim;
            geyser.aimAngles = keepAngles;
            geyser.aimAtLighthouse = keepAuto;
            geyser.aimTarget = keepTarget;
            EditorUtility.DisplayDialog("Lighthouse", "Không tìm được góc phun để hải đăng nằm ngoài thân tàu. Thử giảm Launch Height hoặc dời ống ra gần mép tàu.", "OK");
            return;
        }
        geyser.followObjectTilt = keepAim;
        geyser.aimAngles = keepAngles;
        geyser.aimTarget = null;
        geyser.aimAtLighthouse = true;
        EditorUtility.SetDirty(geyser);

        GameObject go = GameObject.Find("Lighthouse");
        if (go == null)
        {
            go = new GameObject("Lighthouse");
            Undo.RegisterCreatedObjectUndo(go, "Lighthouse");
        }
        Undo.RecordObject(go.transform, "Lighthouse");
        go.transform.position = center;
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        LighthouseTower tower = go.GetComponent<LighthouseTower>();
        if (tower == null) tower = Undo.AddComponent<LighthouseTower>(go);
        Undo.RecordObject(tower, "Lighthouse");
        tower.baseRadius = baseR;
        tower.topRadius = topR;
        tower.climbHeight = climb;
        tower.balconyY = land.y - 1.2f;
        Vector3 toLand = Flat(land - center).normalized;
        tower.landingAngle = Mathf.Atan2(toLand.z, toLand.x) * Mathf.Rad2Deg;
        KrakenChase kc = go.GetComponent<KrakenChase>();
        if (kc == null) kc = Undo.AddComponent<KrakenChase>(go);
        kc.tower = tower;
        tower.Build();
        EditorUtility.SetDirty(tower);
        EditorUtility.SetDirty(kc);
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        SceneView.lastActiveSceneView?.Frame(new Bounds(center + Vector3.up * tower.balconyY, Vector3.one * 60f), false);
        EditorUtility.DisplayDialog("Lighthouse", "Đã đặt hải đăng: ban công đáp ở độ cao " + tower.balconyY.ToString("0") + " m, leo thêm " + climb + " m tới ngọn đèn." + "\nỐng phun đã bật Aim At Lighthouse: tự nhắm vào ban công.", "OK");
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    static bool Overlaps(Vector3 c, float r, Bounds b)
    {
        float dx = Mathf.Max(b.min.x - c.x, 0f, c.x - b.max.x);
        float dz = Mathf.Max(b.min.z - c.z, 0f, c.z - b.max.z);
        return dx * dx + dz * dz < r * r;
    }

    static Vector3 Simulate(Vector3 n, Vector3 d, float h, float g, float drag)
    {
        Vector3 p = n;
        float vy = Mathf.Sqrt(h * -2f * g);
        Vector3 flat = new Vector3(d.x, 0f, d.z);
        float tilt = flat.magnitude / Mathf.Max(0.2f, d.y);
        Vector3 vh = flat.sqrMagnitude > 0.0001f && tilt > 0.03f ? flat.normalized * Mathf.Sqrt(2f * drag * h * tilt * 1.4f) : Vector3.zero;
        float apex = p.y;
        for (int i = 0; i < 200000; i++)
        {
            float dt = 0.005f;
            p += (vh + Vector3.up * vy) * dt;
            vy += g * dt;
            vh = Vector3.MoveTowards(vh, Vector3.zero, drag * dt);
            apex = Mathf.Max(apex, p.y);
            if (vy < 0f && p.y <= apex - 5f) break;
        }
        return p;
    }
}
