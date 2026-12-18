using UnityEngine;

public class LadderClimbIK : MonoBehaviour
{
    public Vector3 ladderFoot;
    public Vector3 outward = Vector3.forward;
    public float rungSpacing = 0.38f;
    public float topY = 999f;
    public float weight = 1f;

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
        anim.SetBool("IsGrounded", true);
    }

    float Rung(float v, float phase)
    {
        float span = rungSpacing * 2f;
        float u = v / span + phase;
        float n = Mathf.Floor(u);
        float f = u - n;
        float move = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(f / 0.4f));
        return (n + move - phase) * span;
    }

    void LateUpdate()
    {
        if (weight <= 0.001f || hips == null) return;
        Vector3 up = Vector3.up;
        Vector3 n = outward;
        n.y = 0f;
        n.Normalize();
        Vector3 side = Vector3.Cross(up, -n).normalized;
        float rootY = transform.position.y;
        float y = rootY - ladderFoot.y;
        Vector3 plane = new Vector3(ladderFoot.x, 0f, ladderFoot.z);

        if (spine != null) spine.rotation = Quaternion.AngleAxis(-10f * weight, side) * spine.rotation;
        hips.position += n * 0.06f * weight;

        float reach = 1.55f * scale;
        float hl = Mathf.Min(Rung(y + reach, 0f), topY - ladderFoot.y);
        float hr = Mathf.Min(Rung(y + reach, 0.5f), topY - ladderFoot.y);
        float fl = Rung(y + 0.1f * scale, 0.5f);
        float fr = Rung(y + 0.1f * scale, 0f);
        Vector3 hand = plane + n * 0.12f;
        Vector3 foot = plane + n * 0.18f;
        Vector3 shoulder = hips.position + up * 0.5f * scale;
        SolveLimb(upL, lowL, handL, hand - side * 0.22f * scale + up * (ladderFoot.y + hl), shoulder - side * 0.5f * scale + n * 0.3f - up * 0.3f * scale, weight);
        SolveLimb(upR, lowR, handR, hand + side * 0.22f * scale + up * (ladderFoot.y + hr), shoulder + side * 0.5f * scale + n * 0.3f - up * 0.3f * scale, weight);
        Vector3 knee = hips.position - n * 0.5f * scale - up * 0.3f * scale;
        SolveLimb(thighL, shinL, footL, foot - side * 0.13f * scale + up * (ladderFoot.y + fl + 0.05f), knee - side * 0.15f * scale, weight);
        SolveLimb(thighR, shinR, footR, foot + side * 0.13f * scale + up * (ladderFoot.y + fr + 0.05f), knee + side * 0.15f * scale, weight);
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
