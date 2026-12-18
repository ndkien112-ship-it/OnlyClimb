using UnityEngine;

public class ZipHangIK : MonoBehaviour
{
    public Vector3 grip;
    public Vector3 travel = Vector3.forward;
    public float tuck;
    public float weight = 1f;
    public bool active = true;

    Animator anim;
    Transform hips, spine, upL, lowL, handL, upR, lowR, handR, thighL, shinL, footL, thighR, shinR, footR;
    float scale = 1f;

    void Awake()
    {
        anim = GetComponentInChildren<Animator>();
        if (anim == null || !anim.isHuman) { enabled = false; return; }
        hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        spine = anim.GetBoneTransform(HumanBodyBones.Spine);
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
        anim.SetBool("IsGrounded", false);
    }

    void LateUpdate()
    {
        weight = Mathf.MoveTowards(weight, active ? 1f : 0f, Time.deltaTime * 4f);
        if (!active && weight <= 0.001f) { Destroy(this); return; }
        if (hips == null) return;
        Vector3 up = transform.up;
        Vector3 f = Vector3.ProjectOnPlane(travel, up).normalized;
        if (f.sqrMagnitude < 0.01f) f = transform.forward;
        Vector3 side = Vector3.Cross(up, f).normalized;
        float sway = Mathf.Sin(Time.time * 3.1f);
        if (spine != null) spine.rotation = Quaternion.AngleAxis(-6f * weight, side) * spine.rotation;
        Vector3 shoulder = hips.position + up * 0.5f * scale;
        SolveLimb(upL, lowL, handL, grip - side * 0.1f * scale, shoulder - side * 0.6f * scale - f * 0.2f, weight);
        SolveLimb(upR, lowR, handR, grip + side * 0.1f * scale, shoulder + side * 0.6f * scale - f * 0.2f, weight);
        Vector3 hipC = hips.position;
        Vector3 dangle = hipC - up * 0.92f * scale - f * 0.15f * scale + side * sway * 0.05f;
        Vector3 tucked = hipC - up * 0.25f * scale + f * 0.55f * scale;
        Vector3 ft = Vector3.Lerp(dangle, tucked, tuck);
        Vector3 knee = hipC + f * 0.8f * scale;
        SolveLimb(thighL, shinL, footL, ft - side * 0.13f * scale + f * Mathf.Sin(Time.time * 6f) * 0.05f * (1f - tuck), knee - side * 0.15f, weight);
        SolveLimb(thighR, shinR, footR, ft + side * 0.13f * scale - f * Mathf.Sin(Time.time * 6f) * 0.05f * (1f - tuck), knee + side * 0.15f, weight);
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
