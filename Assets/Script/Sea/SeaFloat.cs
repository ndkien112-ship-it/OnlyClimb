using UnityEngine;

public class SeaFloat : MonoBehaviour
{
    public float span = 1.5f;
    public float sink = 0.2f;
    public float tilt = 1f;
    public float smooth = 3f;
    public Vector3 drift;
    public float spin;

    Vector3 basePos;
    float lift, pitch, roll;
    bool init;

    void Start()
    {
        basePos = transform.position;
        lift = basePos.y;
        init = true;
    }

    void Update()
    {
        if (!init) return;
        basePos += drift * Time.deltaTime;
        Vector3 f = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
        Vector3 r = Vector3.Cross(Vector3.up, f);
        float hf = OceanSurface.Height(basePos + f * span);
        float hb = OceanSurface.Height(basePos - f * span);
        float hl = OceanSurface.Height(basePos - r * span);
        float hr = OceanSurface.Height(basePos + r * span);
        float k = 1f - Mathf.Exp(-Time.deltaTime * smooth);
        lift = Mathf.Lerp(lift, (hf + hb + hl + hr) * 0.25f - sink, k);
        pitch = Mathf.Lerp(pitch, Mathf.Atan2(hb - hf, span * 2f) * Mathf.Rad2Deg * tilt, k);
        roll = Mathf.Lerp(roll, Mathf.Atan2(hl - hr, span * 2f) * Mathf.Rad2Deg * tilt, k);
        float yaw = transform.eulerAngles.y + spin * Time.deltaTime;
        transform.position = new Vector3(basePos.x, lift, basePos.z);
        transform.rotation = Quaternion.Euler(pitch, yaw, roll);
    }
}
