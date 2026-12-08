using System.Collections.Generic;
using UnityEngine;

// Các kiểu động tác đứng chờ, mỗi hero một kiểu
public enum IdleStyle { None, Cigar, Dance, Workout, Salute, Curious, Spell, Cheese }

// HERO IDLE: đứng yên 2 giây thì hero làm động tác riêng (The Boss hút xì gà, Doozy ăn phô mai...).
// Không dùng file animation: động tác tính bằng code trong LateUpdate, xoay xương và dùng IK đặt tay.
public class HeroIdle : MonoBehaviour
{
    public float idleDelay = 2f;
    public float blendIn = 1.8f;
    public float blendOut = 9f;
    public float volume = 0.6f;
    public float handClearance = 0.07f;

    // Số đo thân hình hero (đo bằng BakeMesh), hiện trong Inspector để kiểm tra
    [Header("Measured body")]
    public float chestFront;
    public float bellyFront;
    public float chestHalf;
    public float hipHalf;
    public float faceFront;
    public float headTop;
    public bool modelHasCigar;

    public IdleStyle Style { get; private set; }
    public bool Showcase { get; private set; }
    public float Weight { get { return weight; } }

    Animator anim;
    Transform model, hips, spine, chest, neck, head, upL, lowL, handL, upR, lowR, handR, thighL, shinL, footL, thighR, shinR, footR;
    PlayerController pc;
    CharacterController cc;
    Camera viewCam;
    bool ready, measured;
    float s = 1f;
    float still, weight, t, prevT, forced;
    Vector3 fwd, up, side;
    Quaternion headTurn = Quaternion.identity;
    Vector3 cigarTipL, cigarBaseL;
    Mesh bake;

    Transform kit, fx;
    Transform cigar, cigarGlow, bottle, cheese, orb, orbGlow;
    Renderer ember;
    Light orbLight;
    ParticleSystem smoke, notes, sparkles, drops;
    float emitAcc, emitAcc2, biteScale = 1f, flash;

    // Chọn kiểu động tác theo tên hero
    public static IdleStyle StyleFor(string id)
    {
        if (string.IsNullOrEmpty(id)) return IdleStyle.None;
        string k = id.ToLowerInvariant();
        if (k.Contains("boss")) return IdleStyle.Cigar;
        if (k.Contains("vegas")) return IdleStyle.Dance;
        if (k.Contains("granny")) return IdleStyle.Workout;
        if (k.Contains("vanguard")) return IdleStyle.Salute;
        if (k.Contains("foxy")) return IdleStyle.Curious;
        if (k.Contains("elf")) return IdleStyle.Spell;
        if (k.Contains("doozy")) return IdleStyle.Cheese;
        return IdleStyle.None;
    }

    public static string LabelFor(IdleStyle st)
    {
        switch (st)
        {
            case IdleStyle.Cigar: return "CIGAR BREAK";
            case IdleStyle.Dance: return "VEGAS GROOVE";
            case IdleStyle.Workout: return "MORNING WORKOUT";
            case IdleStyle.Salute: return "ATTENTION!";
            case IdleStyle.Curious: return "CURIOUS FOX";
            case IdleStyle.Spell: return "FOREST MAGIC";
            case IdleStyle.Cheese: return "CHEESE TIME";
        }
        return "";
    }

    public static float LengthFor(IdleStyle st)
    {
        switch (st)
        {
            case IdleStyle.Cigar: return 6.2f;
            case IdleStyle.Dance: return 4.3f;
            case IdleStyle.Workout: return 8f;
            case IdleStyle.Salute: return 4.2f;
            case IdleStyle.Curious: return 11.6f;
            case IdleStyle.Spell: return 5.6f;
            case IdleStyle.Cheese: return 4.2f;
        }
        return 0f;
    }

    // Gắn/cập nhật động tác cho người chơi khi đổi hero (CharacterSwap gọi)
    public static HeroIdle Attach(GameObject player, string id)
    {
        IdleStyle st = StyleFor(id);
        HeroIdle h = player.GetComponent<HeroIdle>();
        if (h == null)
        {
            if (st == IdleStyle.None) return null;
            h = player.AddComponent<HeroIdle>();
        }
        h.Setup(st, false, null);
        return h;
    }

    // Dùng trong màn xem trước hero ở Shop
    public static HeroIdle ForStage(GameObject model, string id, Camera cam)
    {
        IdleStyle st = StyleFor(id);
        if (st == IdleStyle.None) return null;
        HeroIdle h = model.AddComponent<HeroIdle>();
        h.Setup(st, true, cam);
        return h;
    }

    public void Play(float seconds)
    {
        forced = seconds;
        t = prevT = 0f;
        biteScale = 1f;
    }

    void Setup(IdleStyle st, bool showcase, Camera cam)
    {
        Style = st;
        Showcase = showcase;
        viewCam = cam;
        ready = measured = false;
        weight = still = t = prevT = 0f;
        biteScale = 1f;
        if (kit != null) Destroy(kit.gameObject);
        if (fx != null) Destroy(fx.gameObject);
        kit = fx = null;
        cigar = cigarGlow = bottle = cheese = orb = orbGlow = null;
        ember = null;
        smoke = notes = sparkles = drops = null;
    }

    // Lấy các xương Humanoid cần dùng: hông, cột sống, ngực, cổ, đầu, tay, chân
    bool Cache()
    {
        anim = GetComponentInChildren<Animator>();
        if (anim == null || !anim.isHuman) return false;
        model = anim.transform;
        hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        spine = anim.GetBoneTransform(HumanBodyBones.Spine);
        chest = anim.GetBoneTransform(HumanBodyBones.UpperChest);
        if (chest == null) chest = anim.GetBoneTransform(HumanBodyBones.Chest);
        neck = anim.GetBoneTransform(HumanBodyBones.Neck);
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
        if (hips == null || spine == null || head == null || upL == null || lowL == null || handL == null || upR == null || lowR == null || handR == null) return false;
        // Tỉ lệ s của hero tính từ chiều dài cánh tay, để mọi khoảng cách co giãn theo hero to hay nhỏ
        float arm = Vector3.Distance(upR.position, lowR.position) + Vector3.Distance(lowR.position, handR.position);
        s = Mathf.Clamp(arm / 0.53f, 0.2f, 5f);
        pc = GetComponent<PlayerController>();
        cc = GetComponent<CharacterController>();
        return true;
    }

    // Tạo đạo cụ (bình nước, phô mai, quả cầu) và hệ thống hạt (khói, nốt nhạc, lấp lánh) theo kiểu động tác
    void BuildKit()
    {
        kit = new GameObject("HeroIdleProps").transform;
        kit.SetParent(transform, false);
        fx = new GameObject("HeroIdleFX").transform;
        fx.SetParent(transform, false);
        bool u = Showcase;
        switch (Style)
        {
            case IdleStyle.Cigar:
                if (modelHasCigar)
                {
                    cigarGlow = HeroProps.Glow(kit, new Color(1f, 0.4f, 0.1f, 0.8f), 1f);
                    cigarGlow.name = "CigarEmber";
                }
                else cigar = HeroProps.Cigar(kit, out ember, out cigarGlow);
                smoke = HeroProps.Smoke(fx, s, u);
                break;
            case IdleStyle.Dance:
                notes = HeroProps.Notes(fx, s, u);
                break;
            case IdleStyle.Workout:
                bottle = HeroProps.Bottle(kit);
                drops = HeroProps.Drops(fx, s, u, new Color(0.6f, 0.85f, 1f, 0.9f), 0.5f);
                break;
            case IdleStyle.Spell:
                orb = HeroProps.Orb(kit, out orbGlow, out orbLight);
                sparkles = HeroProps.Sparkles(fx, s, u, new Color(0.35f, 1f, 0.5f));
                break;
            case IdleStyle.Cheese:
                cheese = HeroProps.Cheese(kit);
                drops = HeroProps.Drops(fx, s, u, new Color(1f, 0.8f, 0.3f), 0.9f);
                break;
        }
        int layer = model.gameObject.layer;
        foreach (Transform c in kit.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = layer;
        foreach (Transform c in fx.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = layer;
        kit.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (kit != null) Destroy(kit.gameObject);
        if (fx != null) Destroy(fx.gameObject);
        if (bake != null) Destroy(bake);
    }

    float Dt { get { return Showcase ? Time.unscaledDeltaTime : Time.deltaTime; } }

    // Điều kiện đứng chờ: đang sống, không leo mép, chạm đất, không di chuyển, không bấm phím
    bool WantsIdle()
    {
        if (Showcase) return forced > 0f;
        if (pc == null || cc == null || !pc.Active || pc.IsMantling || !cc.enabled) return false;
        if (Time.timeScale < 0.5f) return false;
        if (!cc.isGrounded) return false;
        Vector3 v = cc.velocity;
        v.y = 0f;
        if (v.sqrMagnitude > 0.04f) return false;
        if (Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.1f || Mathf.Abs(Input.GetAxisRaw("Vertical")) > 0.1f) return false;
        if (Input.GetButton("Jump") || Input.GetMouseButton(1)) return false;
        return true;
    }

    void Frame()
    {
        fwd = model.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
        fwd.Normalize();
        up = Vector3.up;
        side = Vector3.Cross(up, fwd).normalized;
        headTurn = Quaternion.identity;
    }

    // LATEUPDATE: chạy sau Animator nên chỉnh xương ở đây mới không bị animation ghi đè
    void LateUpdate()
    {
        if (Style == IdleStyle.None) return;
        if (!ready)
        {
            ready = Cache();
            if (!ready) return;
        }
        if (model == null || head == null)
        {
            ready = false;
            return;
        }

        float dt = Dt;
        if (forced > 0f) forced -= dt;
        bool want = WantsIdle();
        if (want) still += dt;
        else still = 0f;
        bool on = Showcase ? want : still >= idleDelay;
        // weight 0..1: trộn dần động tác vào (mượt), bấm phím thì rút ra nhanh
        weight = on ? Mathf.MoveTowards(weight, 1f, dt * blendIn) : Mathf.MoveTowards(weight, 0f, dt * blendOut);

        if (weight <= 0.001f)
        {
            t = prevT = 0f;
            biteScale = 1f;
            if (kit != null && kit.gameObject.activeSelf) kit.gameObject.SetActive(false);
            return;
        }

        Frame();
        // Lần đầu: đo thân hình rồi tạo đạo cụ
        if (!measured)
        {
            Measure();
            BuildKit();
        }
        if (!kit.gameObject.activeSelf) kit.gameObject.SetActive(true);
        prevT = t;
        t += dt;

        float w = Ease(weight);
        SquareUp(w);
        // Chạy hàm tạo dáng của từng hero
        switch (Style)
        {
            case IdleStyle.Cigar: PoseCigar(w); break;
            case IdleStyle.Dance: PoseDance(w); break;
            case IdleStyle.Workout: PoseWorkout(w); break;
            case IdleStyle.Salute: PoseSalute(w); break;
            case IdleStyle.Curious: PoseCurious(w); break;
            case IdleStyle.Spell: PoseSpell(w); break;
            case IdleStyle.Cheese: PoseCheese(w); break;
        }
        float pop = Mathf.Clamp01(weight * 1.6f);
        float inv = 1f / Mathf.Max(0.0001f, transform.lossyScale.x);
        kit.localScale = Vector3.one * inv;
        fx.localScale = Vector3.one * inv;
        foreach (Transform c in kit)
        {
            if (c == cigarGlow && modelHasCigar) continue;
            c.localScale = Vector3.one * s * pop * (c == cheese ? biteScale : 1f);
        }
        FaceGlow(cigarGlow);
        FaceGlow(orbGlow);
    }

    // Đo thân hình: tạm dang thẳng tay, BakeMesh lấy các đỉnh lưới, chia vùng ngực/bụng/hông/mặt/đầu
    void Measure()
    {
        measured = true;
        chestFront = 0.13f * s;
        bellyFront = 0.12f * s;
        chestHalf = 0.17f * s;
        hipHalf = 0.16f * s;
        faceFront = 0.1f * s;
        headTop = 0.2f * s;
        modelHasCigar = false;

        Transform[] bones = { spine, chest, upL, lowL, upR, lowR };
        Quaternion[] saved = new Quaternion[bones.Length];
        for (int i = 0; i < bones.Length; i++) if (bones[i] != null) saved[i] = bones[i].localRotation;
        SquareUp(1f);
        float reach = (Vector3.Distance(upR.position, lowR.position) + Vector3.Distance(lowR.position, handR.position)) * 0.98f;
        SolveLimb(upR, lowR, handR, upR.position + side * reach + up * 0.1f * s, upR.position + side * reach * 0.5f - fwd * 0.3f * s, 1f);
        SolveLimb(upL, lowL, handL, upL.position - side * reach + up * 0.1f * s, upL.position - side * reach * 0.5f - fwd * 0.3f * s, 1f);

        Vector3 hp = hips.position, hd = head.position;
        Vector3 top = neck != null ? neck.position : hd - up * 0.1f * s;
        Vector3 eL = handL.position + (handL.position - lowL.position).normalized * 0.1f * s;
        Vector3 eR = handR.position + (handR.position - lowR.position).normalized * 0.1f * s;
        Vector3 aL0 = upL.position, aL1 = lowL.position, aR0 = upR.position, aR1 = lowR.position;

        List<float> cf = new List<float>(), bf = new List<float>(), ch = new List<float>(), hh = new List<float>(), ff = new List<float>(), ht = new List<float>();
        Vector3 tipW = Vector3.zero, baseW = Vector3.zero;
        float tipD = -1f, baseD = float.MaxValue;
        if (bake == null) bake = new Mesh();

        foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!smr.enabled || !smr.gameObject.activeInHierarchy || smr.sharedMesh == null) continue;
            bake.Clear();
            smr.BakeMesh(bake, true);
            Vector3[] v = bake.vertices;
            if (v.Length == 0) continue;
            Matrix4x4 m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            int step = Mathf.Max(1, v.Length / 9000);
            for (int i = 0; i < v.Length; i += step)
            {
                Vector3 p = m.MultiplyPoint3x4(v[i]);
                if (p.y < hp.y - 0.06f * s) continue;
                Vector3 c = ClosestOnSeg(hp, hd, p);
                float dAxis = Vector3.Distance(p, c);
                float dArm = Mathf.Min(Mathf.Min(SegDist(aL0, aL1, p), SegDist(aL1, eL, p)), Mathf.Min(SegDist(aR0, aR1, p), SegDist(aR1, eR, p)));
                // Bỏ đỉnh thuộc cánh tay (gần xương tay hơn trục thân)
                if (dArm < dAxis * 0.8f) continue;
                Vector3 d = p - c;
                float f = Vector3.Dot(d, fwd), x = Mathf.Abs(Vector3.Dot(d, side));
                if (p.y <= top.y)
                {
                    float k = (p.y - hp.y) / Mathf.Max(0.01f, top.y - hp.y);
                    if (k > 0.5f) { cf.Add(f); ch.Add(x); }
                    else { bf.Add(f); hh.Add(x); }
                }
                else if (p.y > hd.y - 0.03f * s)
                {
                    Vector3 dh = p - hd;
                    float xh = Mathf.Abs(Vector3.Dot(dh, side));
                    if (xh < 0.07f * s && p.y < hd.y + 0.14f * s) ff.Add(Vector3.Dot(dh, fwd));
                    ht.Add(p.y - hd.y);
                }
            }

            bool whole = smr.name.ToLowerInvariant().Contains("cigar");
            Material[] mats = smr.sharedMaterials;
            for (int k = 0; k < bake.subMeshCount; k++)
            {
                // Tìm điếu xì gà có sẵn trên mô hình The Boss (vật liệu tên Cigar) để gắn đốm lửa đúng đầu điếu
                bool cig = whole || (k < mats.Length && mats[k] != null && mats[k].name.ToLowerInvariant().Contains("cigar"));
                if (!cig) continue;
                int[] tri = bake.GetTriangles(k);
                for (int j = 0; j < tri.Length; j++)
                {
                    Vector3 p = m.MultiplyPoint3x4(v[tri[j]]);
                    float dd = Vector3.Distance(p, hd);
                    if (dd > tipD) { tipD = dd; tipW = p; }
                    if (dd < baseD) { baseD = dd; baseW = p; }
                }
            }
        }

        // Lấy phân vị 92% làm số đo (bỏ đỉnh lồi bất thường)
        chestFront = Pick(cf, 0.92f, chestFront, 0.06f, 0.5f);
        bellyFront = Pick(bf, 0.92f, bellyFront, 0.06f, 0.55f);
        chestHalf = Pick(ch, 0.92f, chestHalf, 0.1f, 0.5f);
        hipHalf = Pick(hh, 0.92f, hipHalf, 0.1f, 0.5f);
        faceFront = Pick(ff, 0.9f, faceFront, 0.05f, 0.25f);
        headTop = Pick(ht, 0.97f, headTop, 0.1f, 0.45f);
        if (tipD > 0f && tipD < 0.6f * s)
        {
            modelHasCigar = true;
            cigarTipL = head.InverseTransformPoint(tipW);
            cigarBaseL = head.InverseTransformPoint(baseW);
        }

        // Trả lại tư thế cũ sau khi đo
        for (int i = 0; i < bones.Length; i++) if (bones[i] != null) bones[i].localRotation = saved[i];
    }

    float Pick(List<float> list, float pct, float fallback, float min, float max)
    {
        if (list.Count < 12) return fallback;
        list.Sort();
        float v = list[Mathf.Clamp(Mathf.RoundToInt((list.Count - 1) * pct), 0, list.Count - 1)];
        return Mathf.Clamp(v, min * s, max * s);
    }

    static Vector3 ClosestOnSeg(Vector3 a, Vector3 b, Vector3 p)
    {
        Vector3 ab = b - a;
        float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
        return a + ab * k;
    }

    static float SegDist(Vector3 a, Vector3 b, Vector3 p)
    {
        return Vector3.Distance(p, ClosestOnSeg(a, b, p));
    }

    static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }
    static float Seg(float c, float a, float b) { return Ease((c - a) / (b - a)); }

    // Kiểm tra thời điểm "at" trong chu kỳ vừa đi qua ở khung hình này (để phát âm thanh đúng nhịp)
    bool Cross(float at, float period)
    {
        if (t <= prevT) return false;
        float a = prevT % period, b = t % period;
        if (b >= a) return a < at && b >= at;
        return a < at || b >= at;
    }

    // Phát âm thanh: ở Shop phát 2D, trong game phát 3D tại đầu nhân vật
    void Snd(string name, float vol, float pitch)
    {
        if (weight < 0.5f) return;
        AudioClip c = SoundBank.Load(name);
        if (c == null) return;
        if (Showcase) AudioManager.Get().Play(c, vol * volume, pitch);
        else AudioManager.Get().PlayAt(c, head.position, vol * volume, pitch);
    }

    float Sd(bool right) { return right ? 1f : -1f; }
    Vector3 Sh(bool right) { return (right ? upR : upL).position; }
    float TopY { get { return neck != null ? neck.position.y : head.position.y - 0.1f * s; } }
    float ChestY { get { return Mathf.Lerp(hips.position.y, TopY, 0.72f); } }
    float BellyY { get { return Mathf.Lerp(hips.position.y, TopY, 0.3f); } }

    Vector3 Axis(float y)
    {
        Vector3 a = hips.position, b = neck != null ? neck.position : head.position;
        float k = Mathf.Clamp01((y - a.y) / Mathf.Max(0.01f, b.y - a.y));
        Vector3 p = Vector3.Lerp(a, b, k);
        p.y = y;
        return p;
    }

    float FrontAt(float y)
    {
        float k = Mathf.Clamp01((y - hips.position.y) / Mathf.Max(0.01f, TopY - hips.position.y));
        return Mathf.Max(bellyFront, chestFront) * 0.35f + Mathf.Lerp(bellyFront, chestFront, k) * 0.65f;
    }

    float HalfAt(float y)
    {
        float k = Mathf.Clamp01((y - hips.position.y) / Mathf.Max(0.01f, TopY - hips.position.y));
        return Mathf.Lerp(hipHalf, chestHalf, k);
    }

    Vector3 Body(float x, float y, float f) { return Axis(y) + side * x + fwd * f; }
    Vector3 Front(float y, float extra, float x) { return Body(x * s, y, FrontAt(y) + extra * s); }
    Vector3 Face(float f, float u, float x) { return head.position + headTurn * (fwd * (faceFront + f * s) + up * u * s + side * x * s); }
    Vector3 Mouth(float f, float x) { return Face(f, 0.28f * headTop / s, x); }
    Vector3 Crown(float x) { return head.position + headTurn * (up * (headTop + 0.03f * s) + side * x * s); }
    Vector3 Palm(bool r) { Transform h = r ? handR : handL, l = r ? lowR : lowL; return h.position + (h.position - l.position).normalized * 0.075f * s; }

    Vector3 Rest(bool r) { return Body(Sd(r) * (hipHalf + 0.07f * s), Sh(r).y - 0.5f * s, 0.03f * s); }
    Vector3 RestHint(bool r) { return Sh(r) - up * 0.25f * s - fwd * 0.4f * s + side * Sd(r) * 0.12f * s; }
    Vector3 Hip(bool r) { return Body(Sd(r) * (hipHalf + 0.06f * s), hips.position.y + 0.08f * s, -0.02f * s); }
    Vector3 HipHint(bool r) { return Sh(r) + side * Sd(r) * (chestHalf + 0.35f * s) - up * 0.15f * s - fwd * 0.15f * s; }
    Vector3 Out(bool r, float down, float outward, float back) { return Sh(r) - up * down * s + side * Sd(r) * (chestHalf + outward * s) - fwd * back * s; }

    // Chống tay chọc vào người: nếu điểm đích nằm trong hình elip quanh thân thì đẩy ra ngoài bề mặt
    Vector3 Clear(Vector3 tgt)
    {
        float lo = hips.position.y - 0.12f * s, hi = TopY + 0.04f * s;
        if (tgt.y < lo || tgt.y > hi) return tgt;
        Vector3 c = Axis(tgt.y);
        Vector3 d = tgt - c;
        float f = Vector3.Dot(d, fwd), x = Vector3.Dot(d, side);
        float m = handClearance * s;
        float a = HalfAt(tgt.y) + m;
        float b = (f >= 0f ? FrontAt(tgt.y) : FrontAt(tgt.y) * 0.85f) + m;
        float e = (x * x) / (a * a) + (f * f) / (b * b);
        if (e >= 1f) return tgt;
        if (e < 1e-5f) { f = b; x = 0f; e = 1f; }
        float k = 1f / Mathf.Sqrt(e);
        return c + side * x * k + fwd * f * k;
    }

    // Đặt bàn tay vào điểm đích bằng IK 2 khớp
    void Arm(bool right, Vector3 target, Vector3 hint, float w)
    {
        target = Clear(target);
        if (right) SolveLimb(upR, lowR, handR, target, hint, w);
        else SolveLimb(upL, lowL, handL, target, hint, w);
    }

    // Xoay thân cho vai ngang lại (tư thế gốc của Aj là thủ thế, người hơi xoay nghiêng)
    void SquareUp(float w)
    {
        Vector3 sh = upR.position - upL.position;
        sh.y = 0f;
        if (sh.sqrMagnitude < 1e-5f) return;
        float ang = Vector3.SignedAngle(side, sh, up);
        Twist(-ang * 0.85f * w);
    }

    void Twist(float deg)
    {
        Quaternion q = Quaternion.AngleAxis(deg * 0.5f, up);
        spine.rotation = q * spine.rotation;
        if (chest != null) chest.rotation = q * chest.rotation;
        else spine.rotation = q * spine.rotation;
    }

    void Lean(float forwardDeg, float rightDeg, float w)
    {
        Quaternion q = Quaternion.AngleAxis(forwardDeg * 0.5f * w, side) * Quaternion.AngleAxis(-rightDeg * 0.5f * w, fwd);
        spine.rotation = q * spine.rotation;
        if (chest != null) chest.rotation = q * chest.rotation;
        else spine.rotation = q * spine.rotation;
    }

    // Xoay đầu và cổ: quay ngang, ngẩng/cúi, nghiêng
    void Look(float yaw, float pitchUp, float tilt, float w)
    {
        Quaternion q = Quaternion.AngleAxis(yaw * w, up) * Quaternion.AngleAxis(-pitchUp * w, side) * Quaternion.AngleAxis(-tilt * w, fwd);
        Quaternion half = Quaternion.Slerp(Quaternion.identity, q, 0.35f);
        if (neck != null) neck.rotation = half * neck.rotation;
        Quaternion rest = neck != null ? Quaternion.Slerp(Quaternion.identity, q, 0.65f) : q;
        head.rotation = rest * head.rotation;
        headTurn = q;
    }

    // Nhún hông lên xuống nhưng giữ bàn chân đứng yên trên đất bằng IK chân
    void Bob(Vector3 offset, float w)
    {
        if (offset.sqrMagnitude * w < 1e-10f) return;
        bool legs = footL != null && footR != null && thighL != null && thighR != null && shinL != null && shinR != null;
        Vector3 pl = Vector3.zero, pr = Vector3.zero;
        Quaternion rl = Quaternion.identity, rr = Quaternion.identity;
        if (legs)
        {
            pl = footL.position; rl = footL.rotation;
            pr = footR.position; rr = footR.rotation;
        }
        hips.position += offset * w;
        if (!legs) return;
        SolveLimb(thighL, shinL, footL, pl, shinL.position + fwd * 0.4f * s, 1f);
        SolveLimb(thighR, shinR, footR, pr, shinR.position + fwd * 0.4f * s, 1f);
        footL.rotation = rl;
        footR.rotation = rr;
    }

    void Breathe(float w, float rate)
    {
        Bob(up * Mathf.Sin(t * rate) * 0.006f * s, w);
        Lean(Mathf.Sin(t * rate) * -1.2f, 0f, w);
    }

    // THE BOSS: 2 tay chống hông, định kỳ đưa tay lên điếu xì gà, rít (đầu điếu sáng lên), phả khói
    void PoseCigar(float w)
    {
        float c = t % 7f;
        // Seg tạo đường cong 0 -> 1 trong khoảng thời gian cho từng cử động trong chu kỳ 7 giây
        float raise = Seg(c, 1.2f, 2.0f) * (1f - Seg(c, 3.0f, 3.8f));
        float drag = Seg(c, 2.0f, 2.3f) * (1f - Seg(c, 2.9f, 3.2f));
        float exhale = Seg(c, 3.7f, 4.0f) * (1f - Seg(c, 5.2f, 5.8f));
        Breathe(w, 1.6f);
        Lean(-4f, 0f, w);
        Look(Mathf.Sin(t * 0.4f) * 10f * (1f - raise), 4f + exhale * 12f - raise * 4f, 4f, w);

        Vector3 hintR = Out(true, 0.35f, 0.15f, 0.05f);
        Vector3 lowSpot = Hip(true);
        if (modelHasCigar)
        {
            Vector3 tip = head.TransformPoint(cigarTipL), root = head.TransformPoint(cigarBaseL);
            Vector3 mid = Vector3.Lerp(root, tip, 0.55f);
            Vector3 pinch = mid - up * 0.075f * s + side * 0.02f * s;
            Arm(true, Vector3.Lerp(lowSpot, pinch, raise), Vector3.Lerp(HipHint(true), hintR, raise), w);
            Arm(false, Hip(false), HipHint(false), w);
            float heat = 0.35f + 0.65f * drag + 0.08f * Mathf.Sin(t * 13f);
            cigarGlow.position = tip;
            cigarGlow.localScale = Vector3.one * (0.04f + 0.07f * heat) * s * Mathf.Clamp01(weight * 1.6f);
            emitAcc += Dt * 5f * weight;
            Emit(smoke, tip, up, ref emitAcc);
        }
        else
        {
            Vector3 hold = Front(BellyY + 0.08f * s, 0.06f, 0.1f);
            Arm(true, Vector3.Lerp(hold, Mouth(0.07f, 0.06f), raise), hintR, w);
            Arm(false, Hip(false), HipHint(false), w);
            if (cigar != null)
            {
                Vector3 handDir = (handR.position - lowR.position).normalized;
                Vector3 dir = Vector3.Slerp((fwd + side * 0.45f).normalized, (fwd + side * 0.25f - up * 0.25f).normalized, raise);
                cigar.position = handR.position + handDir * 0.05f * s - side * 0.025f * s;
                cigar.rotation = Quaternion.LookRotation(dir, up);
                float heat = 0.45f + 0.55f * drag + 0.1f * Mathf.Sin(t * 13f);
                ember.sharedMaterial.color = Color.Lerp(new Color(0.5f, 0.12f, 0.05f), new Color(1f, 0.55f, 0.15f), heat);
                cigarGlow.localScale = Vector3.one * (0.05f + 0.06f * heat);
                Vector3 tip = cigar.position + dir * 0.135f * s * Mathf.Clamp01(weight * 1.6f);
                emitAcc += Dt * 5f * weight;
                Emit(smoke, tip, up, ref emitAcc);
            }
        }
        if (exhale > 0.25f)
        {
            emitAcc2 += Dt * 34f * exhale;
            Emit(smoke, Mouth(0.03f, 0f), (fwd * 0.8f + up * 0.5f).normalized, ref emitAcc2);
        }
        if (Cross(3.75f, 7f)) Snd("idle_puff", 0.8f, Random.Range(0.92f, 1.05f));
    }

    // BIG VEGAS: nhún nhảy đúng nhịp 116 BPM, đấm tay lên trời rồi đổi kiểu disco, nốt nhạc bay lên
    void PoseDance(float w)
    {
        float b = t * 116f / 60f;
        float ph = b * Mathf.PI;
        float bounce = (1f - Mathf.Cos(2f * ph)) * 0.5f;
        Bob(-up * bounce * 0.045f * s + side * Mathf.Sin(ph) * 0.04f * s, w);
        Lean(bounce * 3f, Mathf.Sin(ph) * 6f, w);
        Twist(Mathf.Sin(ph) * 10f * w);
        Look(Mathf.Sin(ph) * 8f, -bounce * 8f + 4f, -Mathf.Sin(ph) * 7f, w);

        bool disco = Mathf.FloorToInt(b / 8f) % 2 == 1;
        if (!disco)
        {
            float pr = Mathf.Max(0f, Mathf.Sin(ph)), pl = Mathf.Max(0f, -Mathf.Sin(ph));
            Arm(true, Front(ChestY, 0.14f, 0.12f) + up * (-0.12f + 0.5f * pr) * s, Out(true, 0.3f, 0.2f, 0.1f), w);
            Arm(false, Front(ChestY, 0.14f, -0.12f) + up * (-0.12f + 0.5f * pl) * s, Out(false, 0.3f, 0.2f, 0.1f), w);
        }
        else
        {
            float k = (Mathf.Sin(ph) + 1f) * 0.5f;
            Vector3 hi = Sh(true) + up * 0.5f * s + side * (chestHalf + 0.15f * s) + fwd * 0.15f * s;
            Vector3 lo = Front(BellyY, 0.12f, -0.12f);
            Arm(true, Vector3.Lerp(lo, hi, k), Out(true, 0.1f, 0.3f, 0f), w);
            Arm(false, Hip(false), HipHint(false), w);
        }

        float beat = 60f / 116f;
        if (Cross(0.01f, beat))
        {
            notes.transform.position = Crown(Random.Range(-0.25f, 0.25f));
            notes.transform.rotation = Quaternion.LookRotation(up, fwd);
            notes.Emit(1);
        }
        if (Cross(0.02f, beat * 4f)) Snd("idle_beat", 0.55f, 1f);
    }

    // SPORTY GRANNY: vươn vai -> uống nước -> xoay tay chạy tại chỗ (chu kỳ 12 giây)
    void PoseWorkout(float w)
    {
        float c = t % 12f;
        float a = Seg(c, 0.2f, 0.9f) * (1f - Seg(c, 3.6f, 4.2f));
        float d = Seg(c, 4.3f, 5.1f) * (1f - Seg(c, 7.2f, 7.9f));
        float cir = Seg(c, 8.2f, 8.8f) * (1f - Seg(c, 11.4f, 12f));
        float sway = Mathf.Sin((c - 0.9f) * Mathf.PI / 1.4f) * a;

        Bob(up * Mathf.Abs(Mathf.Sin(c * Mathf.PI * 3.2f)) * 0.03f * s * cir, w);
        Breathe(w * (1f - cir), 2.2f);
        Lean(0f, sway * 14f, w);
        Look(0f, a * 10f + d * 24f, -sway * 6f, w);

        float ang = (c - 8.2f) * Mathf.PI * 2.2f;
        for (int i = 0; i < 2; i++)
        {
            bool r = i == 0;
            Vector3 baseT = r ? Front(BellyY, 0.1f, 0.14f) : Rest(false);
            Vector3 baseH = r ? Out(true, 0.35f, 0.15f, 0.08f) : RestHint(false);
            Vector3 over = Crown(Sd(r) * 0.08f) + up * 0.12f * s + fwd * 0.02f * s;
            Vector3 overH = Sh(r) + side * Sd(r) * 0.5f * s + up * 0.3f * s;
            Vector3 drink = r ? Mouth(0.1f, 0.05f) - up * 0.06f * s : Hip(false);
            Vector3 drinkH = r ? Out(true, 0.2f, 0.25f, 0f) : HipHint(false);
            Vector3 circle = Sh(r) + side * Sd(r) * (chestHalf + 0.28f * s) + (up * Mathf.Cos(ang) + fwd * Mathf.Sin(ang)) * 0.2f * s;
            Vector3 circleH = Sh(r) + side * Sd(r) * 0.3f * s - fwd * 0.4f * s;
            Vector3 tgt = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(baseT, over, a), drink, d), circle, cir);
            Vector3 hint = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(baseH, overH, a), drinkH, d), circleH, cir);
            Arm(r, tgt, hint, w);
        }

        if (bottle != null)
        {
            float tip = d * Seg(c, 4.6f, 5.2f);
            Vector3 axis = Vector3.Slerp(up, (-fwd * 0.75f + up * -0.35f).normalized, tip);
            axis = Vector3.Slerp(axis, (up + side * 0.6f).normalized, a * 0.5f);
            Vector3 palm = Palm(true);
            bottle.position = palm - side * 0.03f * s - axis * 0.03f * s;
            bottle.rotation = Quaternion.FromToRotation(Vector3.up, axis);
        }
        if (Cross(5.2f, 12f)) Snd("idle_gulp", 0.75f, 1f);
        if (Cross(6.1f, 12f)) Snd("idle_gulp", 0.7f, 1.08f);
        if (Cross(3.2f, 12f) || Cross(10.8f, 12f))
        {
            drops.transform.position = Face(0f, 0.1f, Random.Range(-0.08f, 0.08f));
            drops.transform.rotation = Quaternion.LookRotation(up, fwd);
            drops.Emit(4);
        }
    }

    // VANGUARD: đứng nghiêm, ưỡn ngực, đưa tay lên chân mày chào, phát tiếng dập gót
    void PoseSalute(float w)
    {
        float c = t % 6.5f;
        float sal = Seg(c, 1.0f, 1.3f) * (1f - Seg(c, 3.6f, 3.85f));
        Breathe(w, 1.3f);
        Lean(-5f, 0f, w);
        Look(0f, 3f, 0f, w);
        Vector3 brow = Face(-0.01f, 0.13f, 0.11f);
        Arm(true, Vector3.Lerp(Rest(true), brow, sal), Vector3.Lerp(RestHint(true), Sh(true) + side * (chestHalf + 0.4f * s) + fwd * 0.12f * s, sal), w);
        Arm(false, Rest(false), RestHint(false), w);
        if (Cross(0.95f, 6.5f)) Snd("idle_salute", 0.85f, 1f);
    }

    // FOXY: nhìn trái phải, gãi đầu, ngáp vươn tay
    void PoseCurious(float w)
    {
        float c = t % 12f;
        float yaw = -45f * Seg(c, 0.3f, 0.9f) + 90f * Seg(c, 1.8f, 2.4f) - 45f * Seg(c, 3.3f, 3.9f);
        float sc = Seg(c, 4.2f, 4.7f) * (1f - Seg(c, 7.1f, 7.6f));
        float yawn = Seg(c, 7.8f, 8.6f) * (1f - Seg(c, 10.4f, 11.3f));
        Breathe(w, 1.5f);
        Lean(-7f * yawn, 0f, w);
        Twist(yaw * 0.25f * w);
        Look(yaw * 0.75f, -6f * sc + 22f * yawn + (c < 4f ? 4f : 0f), 12f * sc, w);

        Vector3 jitter = (fwd * Mathf.Sin(c * 28f) * 0.025f + side * Mathf.Cos(c * 28f) * 0.015f) * s;
        Vector3 scratch = Crown(0.06f) + up * 0.04f * s + jitter;
        for (int i = 0; i < 2; i++)
        {
            bool r = i == 0;
            Vector3 tgt = Hip(r), hint = HipHint(r);
            if (r)
            {
                tgt = Vector3.Lerp(tgt, scratch, sc);
                hint = Vector3.Lerp(hint, Sh(true) + side * (chestHalf + 0.4f * s) + up * 0.25f * s, sc);
            }
            tgt = Vector3.Lerp(tgt, Crown(Sd(r) * 0.32f) + up * 0.1f * s, yawn);
            hint = Vector3.Lerp(hint, Sh(r) + side * Sd(r) * 0.6f * s, yawn);
            Arm(r, tgt, hint, w);
        }
        if (Cross(0.3f, 12f)) Snd("idle_whistle", 0.7f, 1f);
        if (Cross(8.0f, 12f)) Snd("idle_yawn", 0.75f, Random.Range(0.95f, 1.05f));
    }

    // FOREST ELF: hai tay xoay quanh quả cầu phép, rồi giơ lên tung phép (loé sáng, hạt lấp lánh)
    void PoseSpell(float w)
    {
        float c = t % 6f;
        float cast = Seg(c, 3.4f, 3.8f) * (1f - Seg(c, 4.6f, 5.4f));
        Bob(up * Mathf.Sin(t * 2f) * 0.012f * s, w);
        Lean(4f * (1f - cast) - 6f * cast, 0f, w);
        Look(0f, -14f * (1f - cast) + 10f * cast, 0f, w);

        Vector3 low = Front(ChestY - 0.05f * s, 0.2f, 0f);
        Vector3 high = Face(0.3f, 0.14f, 0f);
        Vector3 center = Vector3.Lerp(low, high, cast);
        float a = t * 1.4f;
        Vector3 off = (side * (0.6f + Mathf.Cos(a) * 0.4f) + up * Mathf.Sin(a) * 0.35f).normalized * 0.13f * s * (1f + 0.5f * cast);
        Arm(true, center + off - fwd * 0.04f * s, Out(true, 0.35f, 0.15f, 0.05f), w);
        Arm(false, center - off - fwd * 0.04f * s, Out(false, 0.35f, 0.15f, 0.05f), w);

        if (orb != null)
        {
            Vector3 mid = (Palm(true) + Palm(false)) * 0.5f + fwd * 0.05f * s;
            orb.position = mid + up * Mathf.Sin(t * 3f) * 0.015f * s;
            if (Cross(3.55f, 6f))
            {
                flash = 1f;
                Snd("idle_magic", 0.75f, Random.Range(0.95f, 1.05f));
                sparkles.transform.position = orb.position;
                sparkles.Emit(30);
            }
            flash = Mathf.MoveTowards(flash, 0f, Dt * 1.5f);
            float pulse = 1f + 0.12f * Mathf.Sin(t * 6f);
            orbGlow.localScale = Vector3.one * (0.35f * pulse + 0.6f * flash);
            orbLight.intensity = (1.2f + 2.5f * flash) * weight;
            orbLight.range = 2.5f * s;
            emitAcc += Dt * 12f * weight;
            Emit(sparkles, orb.position, up, ref emitAcc);
        }
    }

    // DOOZY: cầm phô mai cắn từng miếng, mỗi miếng phô mai nhỏ đi 10%, vụn rơi
    void PoseCheese(float w)
    {
        float c = t % 6f;
        bool eating = c < 3.9f;
        float k = (c % 1.3f) / 1.3f;
        float nib = !eating ? 0f : k < 0.25f ? Ease(k / 0.25f) : k < 0.5f ? 1f - Ease((k - 0.25f) / 0.25f) : 0f;
        float rest = Seg(c, 3.9f, 4.4f) * (1f - Seg(c, 5.5f, 6f));
        float chew = eating && k > 0.3f ? Mathf.Sin((k - 0.3f) * Mathf.PI * 9f) * 3f : 0f;
        Breathe(w, 2f);
        Lean(5f * (1f - rest), 0f, w);
        Look(rest * Mathf.Sin((c - 3.9f) * 2.2f) * 30f, -8f + chew - nib * 4f + rest * 6f, 0f, w);

        Vector3 hold = Mouth(0.16f, 0f) - up * 0.07f * s;
        Vector3 bite = Mouth(0.08f, 0f) - up * 0.03f * s;
        Vector3 lap = Front(ChestY, 0.12f, 0f);
        Vector3 center = Vector3.Lerp(Vector3.Lerp(hold, bite, nib), lap, rest);
        float gap = 0.07f * s;
        Arm(true, center + side * gap - fwd * 0.06f * s - up * 0.03f * s, Out(true, 0.35f, 0.15f, 0.1f), w);
        Arm(false, center - side * gap - fwd * 0.06f * s - up * 0.03f * s, Out(false, 0.35f, 0.15f, 0.1f), w);

        if (cheese != null)
        {
            cheese.position = (Palm(true) + Palm(false)) * 0.5f + fwd * 0.02f * s - up * 0.03f * s;
            cheese.rotation = Quaternion.LookRotation(-fwd, up) * Quaternion.Euler(-12f, 0f, 0f);
        }
        if (eating && Cross(0.32f, 1.3f))
        {
            Snd("idle_chew", 0.7f, Random.Range(0.9f, 1.12f));
            drops.transform.position = Mouth(0.04f, 0f);
            drops.transform.rotation = Quaternion.LookRotation(fwd, up);
            drops.Emit(7);
            biteScale *= 0.9f;
            if (biteScale < 0.5f) biteScale = 1f;
        }
    }

    // Phát hạt theo tốc độ đều mỗi giây (cộng dồn phần lẻ qua các khung hình)
    void Emit(ParticleSystem ps, Vector3 pos, Vector3 dir, ref float acc)
    {
        if (ps == null) return;
        int n = Mathf.FloorToInt(acc);
        if (n <= 0) return;
        acc -= n;
        ps.transform.position = pos;
        ps.transform.rotation = Quaternion.LookRotation(dir, Mathf.Abs(Vector3.Dot(dir, up)) > 0.95f ? fwd : up);
        ps.Emit(n);
    }

    void FaceGlow(Transform g)
    {
        if (g == null) return;
        Camera cam = viewCam != null ? viewCam : Camera.main;
        if (cam == null) return;
        Vector3 d = g.position - cam.transform.position;
        if (d.sqrMagnitude > 1e-6f) g.rotation = Quaternion.LookRotation(d);
    }

    // IK 2 khớp bằng định lý cosin (giống trong PlayerController)
    static void SolveLimb(Transform up, Transform low, Transform end, Vector3 target, Vector3 hint, float w)
    {
        if (up == null || low == null || end == null || w <= 0.001f) return;
        float a = Vector3.Distance(up.position, low.position);
        float b = Vector3.Distance(low.position, end.position);
        Vector3 toT = target - up.position;
        float c = Mathf.Clamp(toT.magnitude, 0.01f, (a + b) * 0.995f);
        Vector3 dirT = toT.normalized;
        Vector3 n = Vector3.Cross(dirT, hint - up.position);
        if (n.sqrMagnitude < 1e-6f) n = Vector3.Cross(dirT, Vector3.forward);
        n.Normalize();
        float cosA = Mathf.Clamp((a * a + c * c - b * b) / (2f * a * c), -1f, 1f);
        Vector3 elbow = up.position + Quaternion.AngleAxis(Mathf.Acos(cosA) * Mathf.Rad2Deg, n) * dirT * a;
        Quaternion r1 = Quaternion.FromToRotation(low.position - up.position, elbow - up.position);
        up.rotation = Quaternion.Slerp(up.rotation, r1 * up.rotation, w);
        Quaternion r2 = Quaternion.FromToRotation(end.position - low.position, target - low.position);
        low.rotation = Quaternion.Slerp(low.rotation, r2 * low.rotation, w);
    }
}
