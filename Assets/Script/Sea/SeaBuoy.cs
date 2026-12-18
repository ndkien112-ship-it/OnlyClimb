using UnityEngine;
using UnityEngine.SceneManagement;

public class SeaBuoy : MonoBehaviour
{
    public int order = 301;
    public float radius = 9f;
    public string title = "CHECKPOINT";
    public string zoneName = "";
    bool used;
    Light glow;

    void Start()
    {
        used = CheckpointManager.CurrentOrder >= order;
        GameObject lg = new GameObject("Buoy Light");
        lg.transform.SetParent(transform, false);
        lg.transform.localPosition = Vector3.up * 3f;
        glow = lg.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = 14f;
        glow.intensity = 2.5f;
        glow.color = used ? new Color(0.3f, 1f, 0.45f) : new Color(1f, 0.8f, 0.2f);
    }

    void Update()
    {
        if (!used) glow.intensity = 1.5f + Mathf.Sin(Time.time * 4f) * 1f;
        BoatRower b = BoatRower.Instance;
        if (used || b == null || !b.Active) return;
        Vector3 d = b.transform.position - transform.position;
        d.y = 0f;
        if (d.magnitude > radius) return;
        used = true;
        glow.color = new Color(0.3f, 1f, 0.45f);
        glow.intensity = 3f;
        Vector3 p = b.transform.position;
        CheckpointManager.Reach(order, SceneManager.GetActiveScene().name, new Vector3(p.x, 0.5f, p.z), b.transform.eulerAngles.y);
        CheckpointManager.ShowToast(title, string.IsNullOrEmpty(zoneName) ? "PROGRESS SAVED" : "NEXT: " + zoneName);
        b.Play("cp_chime", 0.8f, 1f);
    }
}
