using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SeaSolids : MonoBehaviour
{
    static readonly string[] Skip = { "template", "dust", "smoke", "fx", "glow", "ocean", "water", "sky", "near", "far", "beam", "light", "spout", "foam", "splash", "wake", "cloud", "gull", "star", "rope", "cable", "wire", "flag", "zip", "ladder", "island", "palm", "bush", "wrench", "saw", "shadow", "bubble", "mist", "fog", "rain", "ring", "halo" };
    readonly HashSet<int> done = new HashSet<int>();
    PlayerController player;

    IEnumerator Start()
    {
        yield return new WaitForSeconds(2f);
        while (true)
        {
            if (player == null) player = FindObjectOfType<PlayerController>();
            MeshRenderer[] all = FindObjectsOfType<MeshRenderer>();
            int n = 0, added = 0;
            foreach (MeshRenderer r in all)
            {
                if (r == null) continue;
                if (Process(r)) added++;
                if (++n % 150 == 0 || added >= 5) { added = 0; yield return null; }
            }
            yield return new WaitForSeconds(4f);
        }
    }

    bool Process(MeshRenderer r)
    {
        int id = r.GetInstanceID();
        if (done.Contains(id)) return false;
        if (!r.enabled || !r.gameObject.activeInHierarchy) return false;
        if (player != null && Vector3.Distance(r.bounds.center, player.transform.position) > 350f) return false;
        done.Add(id);
        for (Transform a = r.transform.parent; a != null; a = a.parent)
        {
            string an = a.name.ToLowerInvariant();
            if (an.Contains("island") || an.Contains("obstacle")) return false;
        }
        MeshFilter mf = r.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return false;
        if (r.GetComponent<Collider>() != null) return false;
        int layer = r.gameObject.layer;
        if (layer == 2 || layer == 4 || layer == 5 || layer == 1) return false;
        string n = r.gameObject.name.ToLowerInvariant();
        for (int i = 0; i < Skip.Length; i++) if (n.Contains(Skip[i])) return false;
        Bounds b = r.bounds;
        float big = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (big < 0.35f || big > 400f) return false;
        if (Dynamic(r.transform)) return false;
        if (Covered(r.transform, b)) return false;
        Mesh m = mf.sharedMesh;
        Vector3 ls = r.transform.lossyScale;
        if (ls.x <= 0f || ls.y <= 0f || ls.z <= 0f)
        {
            if (m.isReadable && m.vertexCount <= 20000) r.gameObject.AddComponent<MeshCollider>().sharedMesh = m;
            return false;
        }
        if (!m.isReadable || m.vertexCount > 8000)
        {
            BoxCollider bc = r.gameObject.AddComponent<BoxCollider>();
            bc.center = m.bounds.center;
            bc.size = m.bounds.size;
            return true;
        }
        if (m.vertexCount <= 24)
        {
            BoxCollider bc = r.gameObject.AddComponent<BoxCollider>();
            bc.center = m.bounds.center;
            bc.size = m.bounds.size;
        }
        else
        {
            MeshCollider mc = r.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = m;
        }
        return true;
    }

    static bool Dynamic(Transform t)
    {
        for (Transform p = t; p != null; p = p.parent)
        {
            if (p.GetComponent<Rigidbody>() != null || p.GetComponent<Animator>() != null || p.GetComponent<Animation>() != null || p.GetComponent<ParticleSystem>() != null || p.GetComponent<PlayerController>() != null || p.GetComponent<Camera>() != null) return true;
            if (p.GetComponent<OceanSurface>() != null) return true;
        }
        return false;
    }

    static bool Covered(Transform t, Bounds rb)
    {
        List<Collider> cols = new List<Collider>();
        Transform p = t.parent;
        for (int i = 0; i < 3 && p != null; i++, p = p.parent) cols.AddRange(p.GetComponents<Collider>());
        cols.AddRange(t.GetComponentsInChildren<Collider>());
        float vol = Mathf.Max(1e-4f, rb.size.x * rb.size.y * rb.size.z);
        foreach (Collider c in cols)
        {
            if (c == null || !c.enabled || c.isTrigger) continue;
            Bounds cb = c.bounds;
            if (!cb.Intersects(rb)) continue;
            Vector3 lo = Vector3.Max(cb.min, rb.min), hi = Vector3.Min(cb.max, rb.max);
            Vector3 s = hi - lo;
            if (s.x * s.y * s.z / vol > 0.3f) return true;
        }
        return false;
    }
}
