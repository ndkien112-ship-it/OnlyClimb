using UnityEngine;

public class RepairIK : MonoBehaviour
{
    public Vector3 panel;
    public Vector3 facing = Vector3.forward;
    public float weight;
    public bool active = true;

    Animator anim;
    Transform hips, spine, chest, head, upL, lowL, handL, upR, lowR, handR, thighL, shinL, footL, thighR, shinR, footR;
    Vector3 footPosL, footPosR;
    bool feetSet;
    float scale = 1f;
    float t;
    GameObject wrench;
    AudioSource clank;
    float lastBang;

    void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        if (anim == null || !anim.isHuman) { enabled = false; return; }
        hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        spine = anim.GetBoneTransform(HumanBodyBones.Spine);
        chest = anim.GetBoneTransform(HumanBodyBones.Chest);
        head = anim.GetBoneTransform(HumanBodyBones.Head);
        upL = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        lowL = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        handL = anim.GetBoneTransform(HumanBodyBones.LeftHand);
        upR = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
        lowR = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
        handR = anim.GetBoneTransform(HumanBodyBones.RightHand);
        thighL = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
        shinL = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
        footL = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
        thighR = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        shinR = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        footR = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        if (hips != null && footL != null) scale = Mathf.Max(0.3f, (hips.position.y - footL.position.y) / 0.95f);
        anim.SetBool("IsMoving", false);
        anim.SetBool("IsGrounded", true);
        BuildWrench();
        clank = gameObject.AddComponent<AudioSource>();
        clank.spatialBlend = 0f;
    }

    void BuildWrench()
    {
        if (handR == null) return;
        SeaMesh m = new SeaMesh();
        Color steel = new Color(0.72f, 0.74f, 0.78f, 0f);
        Color grip = new Color(0.75f, 0.1f, 0.08f, 0f);
        m.Box(new Vector3(-0.012f, -0.02f, -0.006f), new Vector3(0.012f, 0.16f, 0.006f), steel);
        m.Box(new Vector3(-0.016f, -0.02f, -0.01f), new Vector3(0.016f, 0.07f, 0.01f), grip);
        m.Box(new Vector3(-0.035f, 0.16f, -0.007f), new Vector3(-0.01f, 0.2f, 0.007f), steel);
        m.Box(new Vector3(0.01f, 0.16f, -0.007f), new Vector3(0.035f, 0.2f, 0.007f), steel);
        m.Box(new Vector3(-0.035f, 0.155f, -0.007f), new Vector3(0.035f, 0.17f, 0.007f), steel);
        wrench = new GameObject("Wrench", typeof(MeshFilter), typeof(MeshRenderer));
        wrench.transform.SetParent(handR, false);
        wrench.transform.localPosition = new Vector3(0f, 0.06f, 0.02f);
        wrench.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        wrench.transform.localScale = Vector3.one / Mathf.Max(0.01f, handR.lossyScale.x);
        wrench.GetComponent<MeshFilter>().sharedMesh = m.Build("Wrench");
        Shader vc = Shader.Find("OnlyClimb/VertexColor");
        Material mat = new Material(vc != null ? vc : Shader.Find("Standard"));
        mat.SetFloat("_Glossiness", 0.7f);
        wrench.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    void OnDestroy()
    {
        if (wrench != null) Destroy(wrench);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        weight = Mathf.MoveTowards(weight, active ? 1f : 0f, dt * 5f);
        if (!active && weight <= 0.001f) { Destroy(this); return; }
        if (hips == null || weight <= 0.001f) return;
        t += dt * weight;
        if (!feetSet && footL != null && footR != null)
        {
            feetSet = true;
            footPosL = footL.position;
            footPosR = footR.position;
        }

        Vector3 f = facing;
        f.y = 0f;
        f.Normalize();
        Vector3 up = Vector3.up;
        Vector3 side = Vector3.Cross(up, f).normalized;

        float cycle = t * 1.25f;
        bool bang = Mathf.Repeat(cycle, 3f) > 2.2f;
        float crouch = (0.32f + 0.04f * Mathf.Sin(t * 9f)) * scale * weight;
        hips.position += Vector3.down * crouch - f * 0.08f * scale * weight;
        if (spine != null) spine.rotation = Quaternion.AngleAxis(22f * weight, side) * spine.rotation;
        if (chest != null) chest.rotation = Quaternion.AngleAxis((8f + Mathf.Sin(t * 9f) * 3f) * weight, side) * chest.rotation;

        Vector3 shoulder = hips.position + up * 0.5f * scale;
        Vector3 holdL = panel - side * 0.32f * scale + up * (0.12f + Mathf.Sin(t * 2f) * 0.02f) * scale - f * 0.02f;
        Vector3 work = panel + side * 0.1f * scale - f * 0.06f;
        Vector3 handTarget;
        if (bang)
        {
            float b = Mathf.Repeat(cycle, 3f) - 2.2f;
            float strike = Mathf.Abs(Mathf.Sin(b * Mathf.PI * 4f));
            handTarget = work + up * strike * 0.22f * scale - f * strike * 0.12f;
            if (strike < 0.12f && Time.time - lastBang > 0.18f)
            {
                lastBang = Time.time;
                AudioClip c = SoundBank.Load("hull_crash");
                if (c != null) { clank.pitch = Random.Range(2.2f, 2.8f); clank.PlayOneShot(c, 0.25f); }
                PowerGenerator g = FindNearestGenerator();
                if (g != null) g.SparkBurst(10);
            }
        }
        else
        {
            float a = t * 7f;
            handTarget = work + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * 0.08f * scale;
            if (wrench != null) wrench.transform.localRotation = Quaternion.Euler(Mathf.Sin(a) * 25f, 0f, 90f);
        }
        SolveLimb(upL, lowL, handL, holdL, shoulder - side * 0.5f * scale - up * 0.4f * scale, weight);
        SolveLimb(upR, lowR, handR, handTarget, shoulder + side * 0.55f * scale - up * 0.45f * scale - f * 0.1f, weight);
        if (feetSet)
        {
            Vector3 knee = hips.position + f * 0.7f * scale - up * 0.2f * scale;
            SolveLimb(thighL, shinL, footL, footPosL, knee - side * 0.2f * scale, weight);
            SolveLimb(thighR, shinR, footR, footPosR, knee + side * 0.2f * scale, weight);
        }
    }

    PowerGenerator nearest;
    PowerGenerator FindNearestGenerator()
    {
        if (nearest != null) return nearest;
        float best = 9f;
        foreach (PowerGenerator g in FindObjectsOfType<PowerGenerator>())
        {
            float d = (g.PanelPoint - panel).sqrMagnitude;
            if (d < best) { best = d; nearest = g; }
        }
        return nearest;
    }

    static void SolveLimb(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint, float w)
    {
        if (a == null || b == null || c == null) return;
        float la = Vector3.Distance(a.position, b.position);
        float lb = Vector3.Distance(b.position, c.position);
        Vector3 toT = target - a.position;
        float d = Mathf.Clamp(toT.magnitude, 0.01f, (la + lb) * 0.999f);
        Vector3 dir = toT.normalized;
        Vector3 bend = Vector3.ProjectOnPlane(hint - a.position, dir);
        if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(b.position - a.position, dir);
        bend.Normalize();
        float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
        float ang = Mathf.Acos(cosA);
        Vector3 elbow = a.position + dir * Mathf.Cos(ang) * la + bend * Mathf.Sin(ang) * la;
        Vector3 end = a.position + dir * d;
        Quaternion ra = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
        a.rotation = Quaternion.Slerp(a.rotation, ra, w);
        Quaternion rb = Quaternion.FromToRotation(c.position - b.position, end - b.position) * b.rotation;
        b.rotation = Quaternion.Slerp(b.rotation, rb, w);
    }
}
