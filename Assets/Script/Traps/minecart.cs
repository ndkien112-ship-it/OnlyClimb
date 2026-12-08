using UnityEngine;

/// <summary>
/// Gắn vào xe goòng (hoặc bất kỳ bục nào đang tự di chuyển/xoay).
/// Nhân vật đứng trên xe sẽ được chở đi theo, kể cả khi xe cua.
/// Không điều khiển xe: chuyển động vẫn do script của asset (spline) lo.
/// </summary>
[DefaultExecutionOrder(50)]
// CART CARRIER: chở người chơi theo xe goòng đang chạy trên ray.
// [DefaultExecutionOrder(50)] ở trên: chạy sau script xe nhưng trước camera, nên camera không bị giật.
public class CartCarrier : MonoBehaviour
{
    [Tooltip("Vùng xe tính từ giữa xe. Để (0,0,0) = tự lấy theo kích thước mô hình")]
    public Vector3 areaSize = Vector3.zero;
    [Tooltip("Cho phép nhân vật đứng cao hơn mặt xe bao nhiêu mét vẫn được chở (khi đang nhảy trên xe)")]
    public float headroom = 2.5f;
    [Tooltip("Xoay nhân vật theo khi xe cua")]
    public bool rotateWithCart = true;

    [Header("Giu nguoi choi trong long xe")]
    public bool keepInside = true;
    [Range(0.1f, 0.9f)] public float safeZone = 0.55f;
    public float airPull = 6f;
    public float groundPull = 3f;

    [Header("Sàn xe")]
    [Tooltip("Tắt mọi collider của xe (thành xe, bánh...) và chỉ tạo một sàn phẳng: nhân vật chạy tự do trong lòng xe, không va thành")]
    public bool flatFloorOnly = true;
    [Tooltip("Độ dày sàn (mét)")]
    public float floorThickness = 0.3f;
    [Tooltip("Cao độ mặt sàn so với đáy mô hình xe (mét). Tăng nếu nhân vật chìm trong xe, giảm nếu nhân vật lơ lửng")]
    public float floorHeight = 0.35f;
    [Tooltip("Thu nhỏ sàn so với chiều rộng xe (1 = bằng xe)")]
    [Range(0.3f, 1f)] public float floorFill = 0.85f;

    [Header("Tường vô hình (chống rơi khỏi xe)")]
    public bool invisibleWalls = true;
    [Tooltip("Chiều cao tường vô hình. Cao hơn cú nhảy để không nhảy ra ngoài")]
    public float wallHeight = 4f;
    [Tooltip("Hai vách DÀI của xe: lùi vào trong bao nhiêu mét (số dương = hẹp hơn, số âm = rộng ra)")]
    public float insetLongSides = 0f;
    [Tooltip("Hai vách NGẮN (đầu và đuôi xe): lùi vào bao nhiêu mét")]
    public float insetShortSides = 0f;

    private Vector3 lastPos;
    private Quaternion lastRot;
    private Bounds localBounds;
    private PlayerController player;
    private CharacterController cc;

    // Đo kích thước mô hình xe để biết lòng xe rộng bao nhiêu
    void Start()
    {
        lastPos = transform.position;
        lastRot = transform.rotation;

        // Kích thước theo mô hình GỐC (8 góc hộp của mesh), không dùng hộp bao thế giới
        // vì hộp đó phình to khi xe đang xoay.
        bool first = true;
        localBounds = new Bounds(Vector3.zero, Vector3.one * 2f);
        MeshFilter[] mfs = GetComponentsInChildren<MeshFilter>();
        for (int i = 0; i < mfs.Length; i++)
        {
            if (mfs[i].sharedMesh == null) continue;
            if (mfs[i].GetComponent<ParticleSystemRenderer>() != null) continue;
            Bounds mb = mfs[i].sharedMesh.bounds;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(
                    (c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f, (c & 4) == 0 ? -1f : 1f));
                Vector3 local = transform.InverseTransformPoint(mfs[i].transform.TransformPoint(corner));
                if (first) { localBounds = new Bounds(local, Vector3.zero); first = false; }
                else localBounds.Encapsulate(local);
            }
        }
        if (areaSize != Vector3.zero) localBounds.size = areaSize;

        // Thay collider gồ ghề của xe bằng sàn phẳng + tường vô hình
        if (flatFloorOnly) BuildFloor();

        player = FindObjectOfType<PlayerController>();
        if (player != null) cc = player.GetComponent<CharacterController>();
    }

    // Tắt mọi collider gốc của xe, tạo một BoxCollider làm sàn phẳng trong lòng xe
    private void BuildFloor()
    {
        Collider[] old = GetComponentsInChildren<Collider>();
        for (int i = 0; i < old.Length; i++) old[i].enabled = false;

        GameObject f = new GameObject("CartFloor");
        f.transform.SetParent(transform, false);
        BoxCollider bc = f.AddComponent<BoxCollider>();
        bc.isTrigger = false;

        Vector3 sc = transform.lossyScale;
        float sx = Mathf.Max(0.0001f, Mathf.Abs(sc.x));
        float sy = Mathf.Max(0.0001f, Mathf.Abs(sc.y));
        float sz = Mathf.Max(0.0001f, Mathf.Abs(sc.z));

        // Mặt trên của sàn nằm ở: đáy mô hình + floorHeight
        float topLocal = localBounds.min.y + floorHeight / sy;
        float thickLocal = floorThickness / sy;
        bc.center = new Vector3(localBounds.center.x, topLocal - thickLocal * 0.5f, localBounds.center.z);
        bc.size = new Vector3(localBounds.size.x * floorFill, thickLocal, localBounds.size.z * floorFill);

        // Mặt sàn dùng để tính "đang đứng trên xe"
        floorTopLocalY = topLocal;

        if (invisibleWalls) BuildWalls(topLocal, sx, sy, sz);
    }

    // Tạo 4 bức tường vô hình quanh lòng xe để không văng ra ngoài khi xe cua
    private void BuildWalls(float topLocal, float sx, float sy, float sz)
    {
        // Vật liệu trơn: không ma sát nên nhân vật trượt dọc tường, không bị "dính" hay giật
        // Vật liệu ma sát 0: va vào tường thì trượt dọc, không bị dính
        PhysicMaterial slick = new PhysicMaterial("CartSlick");
        slick.dynamicFriction = 0f;
        slick.staticFriction = 0f;
        slick.frictionCombine = PhysicMaterialCombine.Minimum;
        slick.bounciness = 0f;

        GameObject w = new GameObject("CartWalls");
        w.transform.SetParent(transform, false);
        wallsObj = w;

        // Vách nào ứng với trục nào tuỳ chiều xe: trục dài hơn là "vách dài"
        bool xIsLong = localBounds.size.x * sx >= localBounds.size.z * sz;
        float insX = (xIsLong ? insetShortSides : insetLongSides);
        float insZ = (xIsLong ? insetLongSides : insetShortSides);
        float halfX = localBounds.size.x * floorFill * 0.5f - insX / sx;
        float halfZ = localBounds.size.z * floorFill * 0.5f - insZ / sz;
        float cx = localBounds.center.x;
        float cz = localBounds.center.z;
        float t = 0.3f;                       // độ dày tường (mét)
        float hLocal = wallHeight / sy;
        float yMid = topLocal + hLocal * 0.5f;
        // Nửa bề rộng lòng xe (trục hẹp hơn), dùng để thu nhỏ khối va chạm người chơi khi đi xe
        innerHalf = Mathf.Min(Mathf.Abs(halfX * sx), Mathf.Abs(halfZ * sz));

        MakeWall(w.transform, slick, new Vector3(cx + halfX + t * 0.5f / sx, yMid, cz), new Vector3(t / sx, hLocal, halfZ * 2f + 2f * t / sz));
        MakeWall(w.transform, slick, new Vector3(cx - halfX - t * 0.5f / sx, yMid, cz), new Vector3(t / sx, hLocal, halfZ * 2f + 2f * t / sz));
        MakeWall(w.transform, slick, new Vector3(cx, yMid, cz + halfZ + t * 0.5f / sz), new Vector3(halfX * 2f, hLocal, t / sz));
        MakeWall(w.transform, slick, new Vector3(cx, yMid, cz - halfZ - t * 0.5f / sz), new Vector3(halfX * 2f, hLocal, t / sz));
    }

    private static void MakeWall(Transform parent, PhysicMaterial mat, Vector3 center, Vector3 size)
    {
        BoxCollider bc = parent.gameObject.AddComponent<BoxCollider>();
        bc.center = center;
        bc.size = size;
        bc.sharedMaterial = mat;
    }

    private float floorTopLocalY = float.NaN;
    private GameObject wallsObj;
    private float innerHalf = float.NaN;
    private float savedRadius = -1f;
    private float savedSkin = -1f;

    /// <summary>Bật/tắt tường vô hình (CartRide dùng: tắt khi xe đứng yên hoặc đã tới nơi để người chơi ra vào).</summary>
    // Bật tường khi đang đi xe, tắt khi xe đứng yên để người chơi ra vào
    public void SetWalls(bool on)
    {
        if (wallsObj != null) wallsObj.SetActive(on);
        FitRider(on);
    }

    // Khối va chạm của hero to hơn lòng xe sẽ bị kẹt giữa 2 tường, nên khi lên xe thu nhỏ bán kính lại, xuống xe trả lại như cũ
    private void FitRider(bool riding)
    {
        if (player == null)
        {
            player = FindObjectOfType<PlayerController>();
            if (player != null) cc = player.GetComponent<CharacterController>();
        }
        if (cc == null) return;
        if (riding)
        {
            if (float.IsNaN(innerHalf) || !invisibleWalls) return;
            Vector3 ls = cc.transform.lossyScale;
            float k = Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z)));
            float maxR = Mathf.Max(0.15f, (innerHalf * 0.8f - 0.05f) / k);
            if (cc.radius <= maxR) return;
            savedRadius = cc.radius;
            savedSkin = cc.skinWidth;
            cc.radius = maxR;
            cc.skinWidth = Mathf.Min(cc.skinWidth, maxR * 0.1f);
        }
        else if (savedRadius > 0f)
        {
            cc.radius = savedRadius;
            cc.skinWidth = savedSkin;
            savedRadius = -1f;
        }
    }

    /// <summary>Điểm giữa sàn xe (toạ độ thế giới), cao hơn mặt sàn một chút. Dùng để đặt nhân vật vào xe.</summary>
    // Điểm giữa sàn xe, dùng để đặt người chơi vào xe khi bấm F
    public Vector3 FloorCenterWorld()
    {
        float top = float.IsNaN(floorTopLocalY) ? localBounds.max.y : floorTopLocalY;
        return transform.TransformPoint(new Vector3(localBounds.center.x, top + 0.15f, localBounds.center.z));
    }

    // Mỗi khung hình: tính xe đã di chuyển và xoay bao nhiêu so với khung trước
    void Update()
    {
        if (player == null)
        {
            player = FindObjectOfType<PlayerController>();
            if (player != null) cc = player.GetComponent<CharacterController>();
        }

        Vector3 delta = transform.position - lastPos;
        // Phép xoay thay đổi = góc hiện tại nhân nghịch đảo góc cũ
        Quaternion dRot = transform.rotation * Quaternion.Inverse(lastRot);
        bool moved = delta.sqrMagnitude > 1e-10f || Quaternion.Angle(lastRot, transform.rotation) > 1e-4f;

        // Người chơi đang ở trên xe: dời người chơi theo đúng độ lệch và góc xoay của xe
        if (moved && player != null && cc != null && cc.enabled && OnCart(player.transform.position))
        {
            Vector3 rel = player.transform.position - lastPos;
            // Vị trí mới = vị trí xe + khoảng cách cũ tới xe (đã xoay theo xe)
            player.transform.position = transform.position + (rotateWithCart ? dRot * rel : rel);
            if (rotateWithCart) player.transform.Rotate(0f, dRot.eulerAngles.y, 0f, Space.World);
        }

        // Kéo người chơi về giữa xe nếu lệch ra mép
        bool pulled = keepInside && Riding() && player != null && cc != null && cc.enabled && KeepInside();

        if (moved || pulled) Physics.SyncTransforms();

        // Lưu lại vị trí/góc của xe cho khung hình sau
        lastPos = transform.position;
        lastRot = transform.rotation;
    }

    private bool NearFloor(Vector3 worldPos)
    {
        Vector3 local = Quaternion.Inverse(transform.rotation) * (worldPos - transform.position);
        float top = float.IsNaN(floorTopLocalY) ? 0f : floorTopLocalY * transform.lossyScale.y;
        return local.y <= top + 0.12f;
    }

    // Người chơi có đang ở trong hộp lòng xe không (tính theo vị trí xe ở khung trước)
    private bool OnCart(Vector3 worldPos)
    {
        // Dùng trạng thái của xe ở khung hình TRƯỚC để biết nhân vật có đang đứng trên xe không
        Vector3 rel = worldPos - lastPos;
        Vector3 local = Quaternion.Inverse(lastRot) * rel;
        Vector3 ext = localBounds.extents;
        Vector3 ctr = Vector3.Scale(localBounds.center, transform.lossyScale);
        ext = Vector3.Scale(ext, transform.lossyScale);

        float top = float.IsNaN(floorTopLocalY) ? ctr.y + ext.y : floorTopLocalY * transform.lossyScale.y;
        return Mathf.Abs(local.x - ctr.x) <= ext.x * 0.9f
            && Mathf.Abs(local.z - ctr.z) <= ext.z * 0.9f
            && local.y >= top - 0.6f
            && local.y <= top + (Riding() ? headroom + wallHeight : headroom);
    }

    private bool Riding()
    {
        return wallsObj != null && wallsObj.activeSelf;
    }

    // Đổi vị trí người chơi sang toạ độ của xe; ra quá vùng an toàn thì kéo dần vào giữa
    private bool KeepInside()
    {
        if (float.IsNaN(floorTopLocalY)) return false;
        Vector3 sc = transform.lossyScale;
        float sy = Mathf.Max(0.0001f, Mathf.Abs(sc.y));
        Vector3 local = transform.InverseTransformPoint(player.transform.position);
        if (local.y < floorTopLocalY - 0.6f / sy || local.y > floorTopLocalY + (headroom + wallHeight + 1f) / sy) return false;

        Vector3 c = localBounds.center;
        float hx = Mathf.Max(0.0001f, localBounds.extents.x * floorFill);
        float hz = Mathf.Max(0.0001f, localBounds.extents.z * floorFill);
        float px = (local.x - c.x) / hx;
        float pz = (local.z - c.z) / hz;

        bool high = (local.y - floorTopLocalY) * sy > 0.5f;
        bool air = !cc.isGrounded || high;
        float limit = air ? safeZone * 0.6f : safeZone;
        float ex = Mathf.Max(0f, Mathf.Abs(px) - limit) * Mathf.Sign(px);
        float ez = Mathf.Max(0f, Mathf.Abs(pz) - limit) * Mathf.Sign(pz);
        if (ex == 0f && ez == 0f) return false;

        Vector3 pull = transform.TransformVector(new Vector3(-ex * hx, 0f, -ez * hz));
        float rate = air ? airPull : groundPull;
        if (high && cc.isGrounded) rate *= 3f;
        // Kéo từ từ (trên không kéo mạnh hơn để không rơi khỏi xe)
        player.transform.position += pull * Mathf.Clamp01(rate * Time.deltaTime);
        return true;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 1f, 0.5f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(localBounds.center, localBounds.size);
        if (flatFloorOnly)
        {
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 1f);
            float sy = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
            float topY = localBounds.min.y + floorHeight / sy;
            Gizmos.DrawWireCube(new Vector3(localBounds.center.x, topY, localBounds.center.z),
                new Vector3(localBounds.size.x * floorFill, 0.02f, localBounds.size.z * floorFill));
        }
    }
}