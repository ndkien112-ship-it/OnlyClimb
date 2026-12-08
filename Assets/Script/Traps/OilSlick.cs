using System.Collections.Generic;
using UnityEngine;

public class OilSlick : MonoBehaviour
{
    public enum SlickMode { Slippery, Sticky }

    [Header("Mode")]
    public SlickMode mode = SlickMode.Slippery;

    [Header("Slippery")]
    [Range(0f, 1f)] public float traction = 0.05f;
    public float slideSpeedBoost = 1.15f;

    [Header("Sticky")]
    [Range(0.1f, 1f)] public float stickySpeed = 0.45f;
    [Range(0.1f, 1f)] public float stickyJump = 0.6f;

    [Header("Sound")]
    public AudioClip enterClip;
    [Range(0f, 1f)] public float volume = 0.7f;

    static AudioClip squelch;

    readonly HashSet<Collider> own = new HashSet<Collider>();
    readonly RaycastHit[] hits = new RaycastHit[12];
    ITrapTarget pc;
    CharacterController player;
    AudioSource audioSrc;
    bool wasOn;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoAttach()
    {
        foreach (Transform t in Object.FindObjectsOfType<Transform>())
        {
            if (!t.name.ToLower().StartsWith("oil")) continue;
            if (t.parent != null && t.parent.name.ToLower().StartsWith("oil")) continue;
            if (t.GetComponent<OilSlick>() == null) t.gameObject.AddComponent<OilSlick>();
        }
    }

    void Awake()
    {
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Collider c = mf.GetComponent<Collider>();
            if (c == null)
            {
                MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                c = mc;
            }
            own.Add(c);
        }
        foreach (Collider c in GetComponentsInChildren<Collider>()) own.Add(c);

        if (squelch == null) squelch = MakeSquelch();

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0.8f;
        audioSrc.minDistance = 3f;
        audioSrc.maxDistance = 25f;
        TrapAudio.Setup(audioSrc);
    }

    void Update()
    {
        bool playerOn = false;
        foreach (ITrapTarget t in TrapTargets.Snapshot())
        {
            if (!t.Active) continue;
            pc = t;
            player = t.Body;
            if (!OnSlick()) continue;
            if (t.IsPlayer) playerOn = true;
            Apply();
        }
        bool on = playerOn;


        if (on && !wasOn && audioSrc != null)
        {
            audioSrc.transform.position = transform.position;
            audioSrc.pitch = Random.Range(0.9f, 1.1f);
            TrapAudio.OneShot(audioSrc, enterClip != null ? enterClip : squelch, volume);
        }
        wasOn = on;
    }

    void Apply()
    {
        if (mode == SlickMode.Slippery)
        {
            pc.SurfaceTraction = Mathf.Min(pc.SurfaceTraction, traction);
            pc.SurfaceSpeedMultiplier = Mathf.Max(pc.SurfaceSpeedMultiplier, slideSpeedBoost);
        }
        else
        {
            pc.SurfaceSpeedMultiplier = Mathf.Min(pc.SurfaceSpeedMultiplier, stickySpeed);
            pc.SurfaceJumpMultiplier = Mathf.Min(pc.SurfaceJumpMultiplier, stickyJump);
        }
    }

    bool OnSlick()
    {
        Transform t = player.transform;
        float sy = Mathf.Abs(t.lossyScale.y);
        Vector3 origin = t.TransformPoint(player.center);
        float reach = player.height * sy * 0.5f + 0.45f;

        int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, reach, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        float bestOwn = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Collider c = hits[i].collider;
            if (c == player || c.transform.IsChildOf(player.transform)) continue;
            if (hits[i].distance < best) best = hits[i].distance;
            if (own.Contains(c) && hits[i].distance < bestOwn) bestOwn = hits[i].distance;
        }
        return bestOwn < float.MaxValue && bestOwn <= best + 0.2f;
    }

    static AudioClip MakeSquelch()
    {
        AudioClip clip = SoundBank.Load("oil_squelch");
        return clip != null ? clip : TrapSounds.OilSquelch();
    }
}
