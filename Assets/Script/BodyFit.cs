using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// BODY FIT: chỉnh kích thước CharacterController (khối va chạm) theo đúng dáng từng hero.
// Hero béo có thân to hơn, hero gầy nhỏ hơn, nên không đi xuyên tường và không bị kẹt oan.
public class BodyFit : MonoBehaviour
{
    public float minRadiusScale = 0.85f;
    public float maxRadiusScale = 1.9f;
    public float padding = 0.03f;
    // Lấy phân vị 93%: bỏ qua 7% điểm lồi nhất (tay, phụ kiện) để bán kính không bị phóng to
    [Range(0.5f, 1f)] public float percentile = 0.93f;

    [Header("Result")]
    public float baseRadius;
    public float baseHeight;
    public float fittedRadius;
    public float fittedHeight;

    CharacterController cc;
    float baseBottom;
    bool captured;
    Coroutine running;
    Mesh baked;

    // Tự gắn vào nhân vật khi load scene
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        Attach();
    }

    static void OnLoaded(Scene s, LoadSceneMode m)
    {
        Attach();
    }

    static void Attach()
    {
        PlayerController p = FindObjectOfType<PlayerController>();
        if (p != null && p.GetComponent<BodyFit>() == null) p.gameObject.AddComponent<BodyFit>();
    }

    // Gọi sau khi đổi hero: đo lại thân hình
    public static void Refit(GameObject player)
    {
        if (player == null || player.GetComponent<CharacterController>() == null) return;
        BodyFit f = player.GetComponent<BodyFit>();
        if (f == null) f = player.AddComponent<BodyFit>();
        f.Schedule();
    }

    void Start()
    {
        Schedule();
    }

    // Lưu kích thước gốc của CharacterController để làm mốc giới hạn
    void Capture()
    {
        if (captured) return;
        cc = GetComponent<CharacterController>();
        if (cc == null) return;
        captured = true;
        baseRadius = cc.radius;
        baseHeight = cc.height;
        baseBottom = cc.center.y - cc.height * 0.5f;
    }

    public void Schedule()
    {
        Capture();
        if (cc == null || !isActiveAndEnabled) return;
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(FitLater());
    }

    // Chờ 3 khung hình cho Animator cập nhật xong tư thế rồi mới đo
    IEnumerator FitLater()
    {
        yield return null;
        yield return null;
        yield return null;
        Fit();
        running = null;
    }

    // Đo thân hình và gán lại radius, height, center cho CharacterController
    void Fit()
    {
        if (cc == null) return;
        if (baked == null) baked = new Mesh();

        Vector3 axis = transform.TransformPoint(new Vector3(cc.center.x, baseBottom, cc.center.z));
        float feetY = axis.y;
        List<Vector3> pts = new List<Vector3>();
        float headY = float.MinValue;

        Animator anim = GetComponentInChildren<Animator>();
        Transform root = anim != null ? anim.transform : transform;
        foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!smr.enabled || smr.sharedMesh == null) continue;
            baked.Clear();
            // BakeMesh: chụp lại lưới 3D của nhân vật ở tư thế hiện tại để lấy toạ độ các đỉnh
            smr.BakeMesh(baked, true);
            Vector3[] v = baked.vertices;
            if (v.Length == 0) continue;
            Matrix4x4 m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            // Chỉ lấy tối đa khoảng 5000 đỉnh cho nhanh
            int step = Mathf.Max(1, v.Length / 5000);
            for (int i = 0; i < v.Length; i += step)
            {
                Vector3 w = m.MultiplyPoint3x4(v[i]);
                pts.Add(w);
                if (w.y > headY) headY = w.y;
            }
        }
        if (pts.Count < 50 || headY <= feetY + 0.3f) return;

        float height = headY - feetY;
        // Chỉ đo phần thân từ 18% đến 86% chiều cao (bỏ bàn chân và đỉnh đầu)
        float lo = feetY + height * 0.18f, hi = feetY + height * 0.86f;
        List<float> dist = new List<float>();
        foreach (Vector3 p in pts)
        {
            if (p.y < lo || p.y > hi) continue;
            float dx = p.x - axis.x, dz = p.z - axis.z;
            dist.Add(Mathf.Sqrt(dx * dx + dz * dz));
        }
        if (dist.Count < 20) return;
        // Sắp xếp khoảng cách các đỉnh tới trục thân, lấy giá trị ở phân vị 93% làm bán kính
        dist.Sort();
        float r = dist[Mathf.Clamp(Mathf.RoundToInt(dist.Count * percentile), 0, dist.Count - 1)];

        Vector3 ls = transform.lossyScale;
        float sxz = Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z)));
        float sy = Mathf.Max(0.0001f, Mathf.Abs(ls.y));
        // Giới hạn bán kính trong khoảng 0.85 đến 1.9 lần bán kính gốc
        float radius = Mathf.Clamp((r + padding) / sxz, baseRadius * minRadiusScale, baseRadius * maxRadiusScale);
        float h = Mathf.Clamp((height + padding) / sy, baseHeight * 0.75f, baseHeight * 1.5f);
        h = Mathf.Max(h, radius * 2f + 0.1f);

        bool was = cc.enabled;
        // Tắt controller, đổi kích thước, bật lại
        cc.enabled = false;
        cc.radius = radius;
        cc.height = h;
        cc.center = new Vector3(cc.center.x, baseBottom + h * 0.5f, cc.center.z);
        cc.skinWidth = Mathf.Clamp(radius * 0.1f, 0.02f, 0.08f);
        cc.stepOffset = Mathf.Min(cc.stepOffset, h * 0.4f);
        cc.enabled = was;
        if (was) cc.Move(Vector3.zero);

        fittedRadius = radius;
        fittedHeight = h;
    }

    void OnDestroy()
    {
        if (baked != null) Destroy(baked);
    }
}
