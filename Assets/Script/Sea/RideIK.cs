using UnityEngine;

public class RideIK : MonoBehaviour
{
    public Transform body;
    public bool active = true;
    public float weight;

    Animator anim;
    Transform hips, spine, chest, head, upL, lowL, handL, upR, lowR, handR, thighL, shinL, footL, thighR, shinR, footR;
    float scale = 1f;
    float t;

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
    }

    void Update()
    {
        if (anim == null) return;
        anim.SetBool("IsMoving", false);
        anim.SetBool("IsGrounded", true);
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        weight = Mathf.MoveTowards(weight, active ? 1f : 0f, dt * 6f);
        if (!active && weight <= 0.001f) { Destroy(this); return; }
        if (hips == null || body == null || weight <= 0.001f) return;
        t += dt;

        Vector3 fwd = body.forward;
        Vector3 right = body.right;
        Vector3 up = body.up;

        Vector3 seat = body.TransformPoint(new Vector3(0f, 0.62f, -0.78f));
        hips.position = Vector3.Lerp(hips.position, seat, weight);
        float sway = Mathf.Sin(t * 1.4f) * 0.5f;
        if (spine != null) spine.rotation = Quaternion.AngleAxis(20f * weight, right) * spine.rotation;
        if (chest != null) chest.rotation = Quaternion.AngleAxis((10f + sway) * weight, right) * chest.rotation;
        if (head != null) head.rotation = Quaternion.AngleAxis(-12f * weight, right) * head.rotation;

        Vector3 shoulder = hips.position + up * 0.5f * scale + fwd * 0.12f * scale;
        Vector3 gripL = body.TransformPoint(new Vector3(-0.06f, 0.86f, -0.42f));
        Vector3 gripR = body.TransformPoint(new Vector3(0.06f, 0.86f, -0.42f));
        SolveLimb(upL, lowL, handL, gripL, shoulder - right * 0.7f * scale - up * 0.2f, weight);
        SolveLimb(upR, lowR, handR, gripR, shoulder + right * 0.7f * scale - up * 0.2f, weight);

        Vector3 dangleL = body.TransformPoint(new Vector3(-0.72f, -0.3f, -0.45f));
        Vector3 dangleR = body.TransformPoint(new Vector3(0.72f, -0.3f, -0.45f));
        Vector3 kneeL = hips.position + fwd * 0.4f * scale - right * 0.65f * scale + up * 0.1f * scale;
        Vector3 kneeR = hips.position + fwd * 0.4f * scale + right * 0.65f * scale + up * 0.1f * scale;
        SolveLimb(thighL, shinL, footL, dangleL, kneeL, weight);
        SolveLimb(thighR, shinR, footR, dangleR, kneeR, weight);
        if (footL != null) footL.rotation = Quaternion.Slerp(footL.rotation, Quaternion.LookRotation(fwd - up * 0.5f, up), weight * 0.7f);
        if (footR != null) footR.rotation = Quaternion.Slerp(footR.rotation, Quaternion.LookRotation(fwd - up * 0.5f, up), weight * 0.7f);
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
