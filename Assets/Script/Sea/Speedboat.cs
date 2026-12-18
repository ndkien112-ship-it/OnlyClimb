using UnityEngine;

public class Speedboat : MonoBehaviour
{
    public Vector3 pointA;
    public Vector3 pointB;
    public float speed = 15f;
    public float pause = 1.2f;
    public float phase;
    public float hitRadius = 2.6f;
    public float length = 6f;

    float s;
    int dir = 1;
    float wait;
    float yaw;
    AudioSource motor;
    float hornTimer;

    void Start()
    {
        float L = Vector3.Distance(pointA, pointB);
        s = Mathf.Repeat(phase, 1f) * L;
        motor = gameObject.AddComponent<AudioSource>();
        motor.clip = SoundBank.Load("motor_loop");
        motor.loop = true;
        motor.spatialBlend = 1f;
        motor.minDistance = 6f;
        motor.maxDistance = 70f;
        motor.rolloffMode = AudioRolloffMode.Linear;
        motor.volume = 0.8f;
        motor.dopplerLevel = 1.2f;
        if (motor.clip != null) motor.Play();
        Vector3 d = pointB - pointA;
        yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        float L = Vector3.Distance(pointA, pointB);
        Vector3 axis = (pointB - pointA) / Mathf.Max(L, 0.01f);
        if (wait > 0f)
        {
            wait -= dt;
            motor.pitch = Mathf.Lerp(motor.pitch, 0.6f, dt * 3f);
        }
        else
        {
            s += dir * speed * dt;
            motor.pitch = Mathf.Lerp(motor.pitch, 1.15f, dt * 3f);
            if (s >= L) { s = L; dir = -1; wait = pause; }
            else if (s <= 0f) { s = 0f; dir = 1; wait = pause; }
        }
        float want = Mathf.Atan2(axis.x * dir, axis.z * dir) * Mathf.Rad2Deg;
        yaw = Mathf.MoveTowardsAngle(yaw, want, (wait > 0f ? 120f : 30f) * dt);
        Vector3 p = pointA + axis * s;
        float h = OceanSurface.Height(p);
        float hf = OceanSurface.Height(p + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 2f);
        transform.position = new Vector3(p.x, h, p.z);
        transform.rotation = Quaternion.Euler(Mathf.Atan2(h - hf, 2f) * Mathf.Rad2Deg - (wait > 0f ? 0f : 6f), yaw, Mathf.Sin(Time.time * 2f + phase * 6f) * 3f);

        BoatRower b = BoatRower.Instance;
        if (b == null || !b.Active) return;
        Vector3 fw = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 bp = b.transform.position;
        bp.y = p.y = 0f;
        Vector3 rel = bp - p;
        float along = Mathf.Clamp(Vector3.Dot(rel, fw), -length * 0.5f, length * 0.5f);
        float side = (rel - fw * along).magnitude;
        if (side < hitRadius && wait <= 0f)
        {
            Vector3 push = Vector3.Cross(Vector3.up, fw) * Mathf.Sign(Vector3.Dot(rel, Vector3.Cross(Vector3.up, fw)));
            b.Hit(p, 1, 0f, "SPEEDBOAT");
            b.Impulse(push * 7f + fw * dir * 4f);
            SeaMine.Splash(transform.position);
        }
        hornTimer -= dt;
        if (rel.magnitude < 20f && hornTimer <= 0f && Vector3.Dot(rel.normalized, fw) > 0.5f)
        {
            hornTimer = 4f;
            b.Warn("SPEEDBOAT!");
        }
    }
}
