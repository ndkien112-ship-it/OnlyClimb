using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Splines;

public static class Level2PickupPlacer
{
    const string RootName = "Level 2 Pickups";
    static readonly string[] Hazards = { "spike", "saw", "blade", "flame", "poison", "crossbow", "gyotine", "hammer", "oil", "barrel", "pipe", "arrow", "character-", "spinner", "punch", "wind", "roller", "trap" };

    static GameObject coinT, potionT, shroomT;
    static Transform root;
    static List<Bounds> danger;
    static int coins, potions, shrooms, skipped;

    [MenuItem("Tools/Level/Place Level 2 Pickups")]
    static void Place()
    {
        coinT = potionT = shroomT = null;
        foreach (GameObject g in Roots())
        {
            if (coinT == null && g.name.StartsWith("Coin_Star") && g.GetComponent<CoinPickup>() != null) coinT = g;
            PowerUpPickup p = g.GetComponent<PowerUpPickup>();
            if (p != null && p.type == PowerUpType.SpeedPotion && potionT == null) potionT = g;
            if (p != null && p.type == PowerUpType.SpringMushroom && shroomT == null) shroomT = g;
        }
        if (coinT == null || potionT == null || shroomT == null)
        {
            EditorUtility.DisplayDialog("Level 2 Pickups", "Can co san it nhat 1 Coin_Star, 1 SpeedPotion va 1 SpringMushroom (cua level 1) trong scene de lam mau.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        GameObject old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        GameObject r = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(r, "Place Level 2 Pickups");
        root = r.transform;
        coins = potions = shrooms = skipped = 0;
        Physics.SyncTransforms();
        CollectDanger();

        Forest();
        Minecart();
        JumpPads();
        Ramps();
        Arena();
        Guillotine();
        Bricks();

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = r;
        EditorUtility.DisplayDialog("Level 2 Pickups", "Da xep: " + coins + " vang, " + shrooms + " nam, " + potions + " nuoc tang luc.\nBo qua " + skipped + " cho bi ket trong vat the.\nTat ca nam trong object '" + RootName + "'. Ctrl+Z de hoan tac.", "OK");
    }

    static IEnumerable<GameObject> Roots()
    {
        return EditorSceneManager.GetActiveScene().GetRootGameObjects();
    }

    static GameObject Find(string name)
    {
        foreach (GameObject g in Roots())
            if (g.name.Trim() == name) return g;
        return null;
    }

    static List<GameObject> FindAll(string prefix)
    {
        List<GameObject> list = new List<GameObject>();
        foreach (GameObject g in Roots())
            if (g.name.StartsWith(prefix)) list.Add(g);
        list.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
        return list;
    }

    static void CollectDanger()
    {
        danger = new List<Bounds>();
        foreach (GameObject g in Roots())
        {
            string n = g.name.ToLower();
            bool bad = false;
            foreach (string h in Hazards) if (n.Contains(h)) { bad = true; break; }
            if (!bad) continue;
            Bounds b;
            if (Measure(g, out b)) danger.Add(b);
        }
    }

    static bool Measure(GameObject g, out Bounds b)
    {
        b = new Bounds();
        bool any = false;
        foreach (Renderer rd in g.GetComponentsInChildren<Renderer>())
        {
            if (rd is ParticleSystemRenderer || rd is TrailRenderer || rd is LineRenderer) continue;
            if (!any) { b = rd.bounds; any = true; }
            else b.Encapsulate(rd.bounds);
        }
        return any;
    }

    static bool NearDanger(Vector3 p, float margin)
    {
        foreach (Bounds b in danger)
        {
            Bounds e = b;
            e.Expand(margin * 2f);
            if (e.Contains(p)) return true;
        }
        return false;
    }

    static bool Surface(GameObject g, Vector2 offset, out Vector3 point)
    {
        Bounds b;
        if (!Measure(g, out b)) { point = g.transform.position; return false; }
        Vector3 from = new Vector3(b.center.x + offset.x * b.extents.x, b.max.y + 3f, b.center.z + offset.y * b.extents.z);
        foreach (RaycastHit h in Sorted(Physics.RaycastAll(from, Vector3.down, b.size.y + 6f, ~0, QueryTriggerInteraction.Ignore)))
        {
            if (h.normal.y < 0.5f) continue;
            if (!h.transform.IsChildOf(g.transform)) continue;
            point = h.point;
            return true;
        }
        point = new Vector3(from.x, b.max.y, from.z);
        return true;
    }

    static RaycastHit[] Sorted(RaycastHit[] hits)
    {
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        return hits;
    }

    static bool Free(Vector3 p)
    {
        foreach (Collider c in Physics.OverlapSphere(p, 0.45f, ~0, QueryTriggerInteraction.Ignore))
            if (c.GetComponentInParent<CoinPickup>() == null && c.GetComponentInParent<PowerUpPickup>() == null) return false;
        return true;
    }

    static GameObject Spawn(GameObject template, Vector3 p, string name)
    {
        if (!Free(p))
        {
            p += Vector3.up * 1f;
            if (!Free(p)) { skipped++; return null; }
        }
        Object[] keep = Selection.objects;
        Selection.objects = new Object[] { template };
        Unsupported.DuplicateGameObjectsUsingPasteboard();
        GameObject copy = Selection.activeGameObject;
        Selection.objects = keep;
        if (copy == null || copy == template) return null;
        copy.transform.SetParent(root, true);
        copy.transform.position = p;
        copy.name = name;
        Undo.RegisterCreatedObjectUndo(copy, "Place Level 2 Pickups");
        return copy;
    }

    static void Coin(Vector3 p, bool checkDanger = true)
    {
        if (checkDanger && NearDanger(p, 1.5f)) { skipped++; return; }
        if (Spawn(coinT, p, "L2 Coin " + (coins + 1)) != null) coins++;
    }

    static void Potion(Vector3 p)
    {
        if (Spawn(potionT, p, "L2 SpeedPotion " + (potions + 1)) != null) potions++;
    }

    static void Shroom(Vector3 p, float rewardHeight)
    {
        if (Spawn(shroomT, p, "L2 SpringMushroom " + (shrooms + 1)) == null) return;
        shrooms++;
        Vector3 c = p + Vector3.up * rewardHeight;
        Coin(c, false);
        for (int i = 0; i < 5; i++)
        {
            float a = i / 5f * Mathf.PI * 2f;
            Coin(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.6f, false);
        }
    }

    static void OnTop(GameObject g, float lift, Vector2 offset = default(Vector2))
    {
        Vector3 s;
        if (g != null && Surface(g, offset, out s)) Coin(s + Vector3.up * lift);
    }

    static void Forest()
    {
        List<GameObject> stones = FindAll("Mobile_forestpack_stone_large_1");
        foreach (GameObject s in stones) OnTop(s, 1.3f);
        if (stones.Count > 0)
        {
            GameObject last = stones[stones.Count - 1];
            Vector3 top;
            if (Surface(last, new Vector2(0.3f, 0.3f), out top)) Shroom(top + Vector3.up * 0.6f, 9.5f);
        }
    }

    static void Minecart()
    {
        GameObject track = Find("track");
        if (track == null) return;
        SplineContainer best = null;
        float len = 0f;
        foreach (SplineContainer c in track.GetComponentsInChildren<SplineContainer>())
        {
            float l = c.CalculateLength();
            if (l > len) { len = l; best = c; }
        }
        if (best == null || len < 20f) return;
        for (float d = 14f; d < len - 8f; d += 9f)
        {
            Vector3 p = best.EvaluatePosition(d / len);
            Vector3 up = best.EvaluateUpVector(d / len);
            if (up.sqrMagnitude < 0.01f) up = Vector3.up;
            Vector3 at = p + up.normalized * 1.5f;
            if (Spawn(coinT, at, "L2 Rail Coin " + (coins + 1)) != null) coins++;
        }
    }

    static void JumpPads()
    {
        GameObject course = Find("Jump Pad Course");
        if (course == null) return;
        foreach (Transform t in course.transform)
        {
            if (!t.name.StartsWith("Jump Pad")) continue;
            Bounds b;
            if (!Measure(t.gameObject, out b)) continue;
            Vector3 c = new Vector3(b.center.x, b.max.y, b.center.z);
            Coin(c + Vector3.up * 3f, false);
            Coin(c + Vector3.up * 5.5f, false);
        }
    }

    static void Ramps()
    {
        string[] names = { "platform-ramp", "platform-ramp (1)", "platform-ramp (2)", "platform-overhang", "platform-overhang (1)", "platform-ramp (3)" };
        foreach (string n in names)
        {
            GameObject g = Find(n);
            if (g == null) continue;
            OnTop(g, 1.3f, new Vector2(-0.35f, 0f));
            OnTop(g, 1.3f, new Vector2(0.35f, 0f));
        }
        GameObject grass = Find("grass");
        if (grass != null)
        {
            Vector3 s;
            if (Surface(grass, Vector2.zero, out s)) Potion(s + Vector3.up * 0.9f);
            OnTop(grass, 1.3f, new Vector2(-0.4f, 0f));
            OnTop(grass, 1.3f, new Vector2(0.4f, 0f));
        }
    }

    static void Arena()
    {
        foreach (GameObject s in FindAll("spring"))
        {
            Bounds b;
            if (!Measure(s, out b)) continue;
            Vector3 c = new Vector3(b.center.x, b.max.y, b.center.z);
            Coin(c + Vector3.up * 4f, false);
            Coin(c + Vector3.up * 7f, false);
        }
        foreach (string n in new[] { "crate", "crate (1)", "block-snow-curve-half" }) OnTop(Find(n), 1.3f);
        GameObject crate2 = Find("crate (2)");
        Vector3 top;
        if (crate2 != null && Surface(crate2, Vector2.zero, out top)) Potion(top + Vector3.up * 0.9f);
        GameObject rocks = Find("rocks");
        if (rocks != null && Surface(rocks, Vector2.zero, out top) && !NearDanger(top, 1f)) Shroom(top + Vector3.up * 0.6f, 10f);
        GameObject key = Find("key");
        if (key != null)
        {
            Bounds kb;
            if (Measure(key, out kb))
                for (int i = 0; i < 3; i++)
                {
                    float a = i / 3f * Mathf.PI * 2f + 0.5f;
                    Coin(kb.center + new Vector3(Mathf.Cos(a), 0.2f, Mathf.Sin(a)) * 3.2f, false);
                }
        }
    }

    static void Guillotine()
    {
        GameObject g = Find("obstacle gyotine");
        if (g == null) return;
        Bounds b;
        if (!Measure(g, out b)) return;
        foreach (RaycastHit h in Sorted(Physics.RaycastAll(new Vector3(b.center.x, b.max.y + 1f, b.center.z), Vector3.down, b.size.y + 20f, ~0, QueryTriggerInteraction.Ignore)))
        {
            if (h.transform.IsChildOf(g.transform) || h.normal.y < 0.5f) continue;
            Vector3 axis = b.size.x > b.size.z ? Vector3.right : Vector3.forward;
            for (int i = -1; i <= 1; i++) Coin(h.point + Vector3.up * 1.2f + axis * i * 1.8f, false);
            break;
        }
    }

    static void Bricks()
    {
        GameObject first = Find("brick");
        Vector3 top;
        if (first != null && Surface(first, Vector2.zero, out top)) Potion(top + Vector3.up * 0.9f);
        List<GameObject> steps = FindAll("brick step ");
        steps.Sort((a, b) => ExtractIndex(a.name).CompareTo(ExtractIndex(b.name)));
        for (int i = 0; i < steps.Count; i++)
        {
            if (i % 2 == 1) OnTop(steps[i], 1.4f);
            if (i == steps.Count / 2 && Surface(steps[i], new Vector2(0.3f, 0.3f), out top)) Shroom(top + Vector3.up * 0.6f, 10f);
        }
    }

    static int ExtractIndex(string n)
    {
        int v;
        return int.TryParse(n.Substring(n.LastIndexOf(' ') + 1), out v) ? v : 0;
    }
}
