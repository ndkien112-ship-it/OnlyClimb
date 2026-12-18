using UnityEngine;

public class SawIK : MonoBehaviour
{
    public Vector3 target;
    public Vector3 facing = Vector3.forward;
    public float weight;
    public bool active = true;

    Animator anim;
    Transform hips, spine, chest, head, upL, lowL, handL, upR, lowR, handR, thighL, shinL, footL, thighR, shinR, footR;
    Vector3 footPosL, footPosR;
    bool feetSet;
    float scale = 1f;
    float t;
    GameObject saw;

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
        BuildSaw();
    }

    void BuildSaw()
    {
        if (handR == null) return;
        SeaMesh m = new SeaMesh();
        Color wood = new Color(0.45f, 0.28f, 0.14f, 0f);
        Color steel = new Color(0.78f, 0.8f, 0.84f, 0f);
        Color teeth = new Color(0.55f, 0.57f, 0.6f, 0f);
        m.Box(new Vector3(-0.016f, -0.04f, -0.014f), new Vector3(0.016f, 0.1f, 0.014f), wood);
        m.Box(new Vector3(-0.004f, 0.1f, -0.03f), new Vector3(0.004f, 0.46f, 0.03f), steel);
        m.Box(new Vector3(-0.006f, 0.1f, 0.03f), new Vector3(0.006f, 0.46f, 0.04f), teeth);
        saw = new GameObject("Saw", typeof(MeshFilter), typeof(MeshRenderer));
        saw.transform.SetParent(handR, false);
        saw.transform.localPosition = new Vector3(0f, 0.04f, 0.02f);
        saw.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        saw.transform.localScale = Vector3.one / Mathf.Max(0.01f, handR.lossyScale.x);
        saw.GetComponent<MeshFilter>().sharedMesh = m.Build("Saw");
        Shader vc = Shader.Find("OnlyClimb/VertexColor");
        Material mat = new Material(vc != null ? vc : Shader.Find("Standard"));
        mat.SetFloat("_Glossiness", 0.6f);
        saw.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    void OnDestroy()
    {
        if (saw != null) Destroy(saw);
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
            Vector3 ff = facing;
            ff.y = 0f;
            ff.Normalize();
            Vector3 sd = Vector3.Cross(Vector3.up, ff);
            footPosL = footL.position + ff * 0.22f * scale - sd * 0.06f * scale;
            footPosR = footR.position - ff * 0.12f * scale + sd * 0.06f * scale;
        }

        Vector3 f = facing;
        f.y = 0f;
        f.Normalize();
        Vector3 up = Vector3.up;
        Vector3 side = Vector3.Cross(up, f).normalized;

        float stroke = Mathf.Sin(t * 19f);
        float crouch = 0.1f * scale * weight;
        hips.position += Vector3.down * crouch + f * 0.06f * scale * weight;
        if (spine != null) spine.rotation = Quaternion.AngleAxis((14f + stroke * 2f) * weight, side) * spine.rotation;
        if (chest != null) chest.rotation = Quaternion.AngleAxis((8f + stroke * 2.5f) * weight, side) * chest.rotation;
        if (head != null) head.rotation = Quaternion.AngleAxis(-8f * weight, side) * head.rotation;

        Vector3 shoulder = hips.position + up * 0.5f * scale;
        Vector3 work = target - f * 0.05f;
        Vector3 sawHand = work + side * stroke * 0.16f * scale + f * stroke * 0.03f * scale + up * 0.03f * scale;
        Vector3 brace = target - f * 0.1f * scale - side * 0.14f * scale - up * 0.12f * scale;
        SolveLimb(upL, lowL, handL, brace, shoulder - side * 0.5f * scale - up * 0.45f * scale, weight);
        SolveLimb(upR, lowR, handR, sawHand, shoulder + side * 0.55f * scale - up * 0.45f * scale, weight);
        if (saw != null) saw.transform.localRotation = Quaternion.Euler(stroke * 4f, 0f, 90f);
        if (feetSet)
        {
            Vector3 knee = hips.position + f * 0.7f * scale - up * 0.2f * scale;
            SolveLimb(thighL, shinL, footL, footPosL, knee - side * 0.2f * scale, weight);
            SolveLimb(thighR, shinR, footR, footPosR, knee + side * 0.2f * scale, weight);
        }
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
