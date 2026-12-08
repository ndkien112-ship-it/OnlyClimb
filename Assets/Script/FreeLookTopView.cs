using Cinemachine;
using UnityEngine;

[RequireComponent(typeof(CinemachineFreeLook))]
public class FreeLookTopView : MonoBehaviour
{
    [Header("Top Rig")]
    public float topHeight = 13f;
    public float topRadius = 1.2f;

    [Header("Middle Rig")]
    public float middleHeight = 4f;
    public float middleRadius = 7f;

    [Header("Bottom Rig")]
    public float bottomHeight = 0.4f;
    public float bottomRadius = 3.5f;
    public float lookUpOffset = 5f;
    [Range(0f, 1f)] public float bottomScreenY = 0.7f;

    [Header("Quick Views")]
    public KeyCode topViewKey = KeyCode.V;
    public KeyCode skyViewKey = KeyCode.C;
    public float blendSpeed = 3f;

    CinemachineFreeLook cam;
    int mode;
    bool blending;
    float target;
    float savedY = 0.5f;

    void Awake()
    {
        cam = GetComponent<CinemachineFreeLook>();
        cam.m_Orbits[0] = new CinemachineFreeLook.Orbit(topHeight, topRadius);
        cam.m_Orbits[1] = new CinemachineFreeLook.Orbit(middleHeight, middleRadius);
        cam.m_Orbits[2] = new CinemachineFreeLook.Orbit(bottomHeight, bottomRadius);

        CinemachineVirtualCamera bottom = cam.GetRig(2);
        if (bottom != null)
        {
            CinemachineComposer composer = bottom.GetCinemachineComponent<CinemachineComposer>();
            if (composer != null)
            {
                composer.m_TrackedObjectOffset += Vector3.up * lookUpOffset;
                composer.m_ScreenY = bottomScreenY;
            }
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(topViewKey)) Toggle(1, 1f);
        if (Input.GetKeyDown(skyViewKey)) Toggle(2, 0f);

        if (!blending) return;

        if (Mathf.Abs(Input.GetAxis("Mouse Y")) > 0.3f)
        {
            blending = false;
            mode = 0;
            return;
        }

        cam.m_YAxis.Value = Mathf.MoveTowards(cam.m_YAxis.Value, target, blendSpeed * Time.deltaTime);
        if (Mathf.Abs(cam.m_YAxis.Value - target) < 0.001f) blending = false;
    }

    void Toggle(int newMode, float value)
    {
        if (mode == newMode)
        {
            mode = 0;
            target = savedY;
        }
        else
        {
            if (mode == 0) savedY = cam.m_YAxis.Value;
            mode = newMode;
            target = value;
        }
        blending = true;
    }
}
