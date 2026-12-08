using UnityEngine;
using System.Collections;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(AudioSource))]
public class PlayerAudioController : MonoBehaviour
{
    [Header("Audio SFX Clips")]
    public AudioClip jumpSound;       
    public AudioClip landSound;       
    public AudioClip lavaDeathSound;  

    [Header("Vapor Effect")]
    public GameObject vaporEffectPrefab;

    private AudioSource audioSource;
    private CharacterController controller;
    private bool wasInAir = false;
    private float airTime = 0f;
    private float lastLandTime = -10f;

    [Header("Land Sound Filter")]
    public float minAirTime = 0.18f;
    public float landCooldown = 0.3f;
    private bool isDead = false;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        controller = GetComponent<CharacterController>();

        if (audioSource != null)
        {
            audioSource.spatialBlend = 0f;
        }
    }

    void Update()
    {
        if (isDead) return;

        if (controller != null)
        {
            if (!controller.isGrounded)
            {
                airTime += Time.deltaTime;
                if (airTime >= minAirTime) wasInAir = true;
            }
            else
            {
                if (wasInAir && Time.time - lastLandTime >= landCooldown)
                {
                    PlayLandSound();
                    lastLandTime = Time.time;
                }
                wasInAir = false;
                airTime = 0f;
            }
        }
    }

    public void PlayJumpSound()
    {
        if (jumpSound != null)
            AudioManager.Get().Play(jumpSound, audioSource != null ? audioSource.volume : 1f);
    }

    public void PlayLandSound()
    {
        if (landSound != null)
            AudioManager.Get().Play(landSound, audioSource != null ? audioSource.volume : 1f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Lava") && !isDead)
        {
            StartCoroutine(HandleLavaDeath());
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.CompareTag("Lava") && !isDead)
        {
            StartCoroutine(HandleLavaDeath());
        }
        else if (collision.gameObject.CompareTag("Ground") && wasInAir)
        {
            PlayLandSound();
            wasInAir = false;
        }
    }

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.gameObject.CompareTag("Lava") && !isDead)
        {
            StartCoroutine(HandleLavaDeath());
        }
    }

    IEnumerator HandleLavaDeath()
    {
        isDead = true;

        if (GameManagerUI.instance != null)
        {
            GameManagerUI.instance.AddDeath();
        }

        if (controller != null)
        {
            controller.enabled = false;
        }

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        foreach (Renderer r in renderers)
        {
            r.enabled = false;
        }

        Vector3 fxPos = transform.position;
        Transform lavaBody;
        float surface;
        bool inLava = FindLavaSurface(fxPos, out surface, out lavaBody) && fxPos.y < surface + 0.6f;
        if (inLava)
        {
            fxPos.y = surface + 0.05f;
            BuildFloat(fxPos, lavaBody);
        }

        if (vaporEffectPrefab != null)
        {
            GameObject vapor = Instantiate(vaporEffectPrefab, fxPos, Quaternion.identity);
            if (inLava) RideLava.Attach(vapor.transform, lavaBody);
            Destroy(vapor, 2.0f);
        }

        if (CosmeticManager.Instance != null)
        {
            GameObject fx = CosmeticManager.Instance.PlayDeathVfx(fxPos);
            if (inLava && fx != null) RideLava.Attach(fx.transform, lavaBody);
        }

        if (lavaDeathSound != null)
        {
            AudioManager.Get().Play(lavaDeathSound, 1f);
        }

        float delayTime = (lavaDeathSound != null) ? lavaDeathSound.length : 0.8f;
        if (CosmeticManager.Instance != null) delayTime = Mathf.Max(delayTime, CosmeticManager.Instance.DeathVfxDuration());
        yield return new WaitForSeconds(delayTime);

        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    bool FindLavaSurface(Vector3 p, out float surface, out Transform body)
    {
        surface = float.NegativeInfinity;
        body = null;
        RaycastHit[] hits = Physics.RaycastAll(p + Vector3.up * 80f, Vector3.down, 400f, ~0, QueryTriggerInteraction.Collide);
        foreach (RaycastHit h in hits)
        {
            if (!h.collider.CompareTag("Lava")) continue;
            Bounds cb = h.collider.bounds;
            if (cb.size.x < 15f || cb.size.z < 15f) continue;
            float y = h.point.y;
            Renderer r = h.collider.GetComponent<Renderer>();
            if (r != null && r.enabled && r.bounds.size.y < 4f) y = r.bounds.max.y;
            if (y > surface)
            {
                surface = y;
                body = h.collider.transform;
            }
        }
        return body != null;
    }

    void BuildFloat(Vector3 at, Transform lavaBody)
    {
        GameObject f = new GameObject("Death Float");
        f.transform.position = at - Vector3.up * 0.1f;
        BoxCollider bc = f.AddComponent<BoxCollider>();
        bc.size = new Vector3(14f, 0.2f, 14f);
        Rigidbody rb = f.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        RideLava.Attach(f.transform, lavaBody);
        Destroy(f, 4f);
    }
}

public class RideLava : MonoBehaviour
{
    Transform lava;
    float offset;

    public static void Attach(Transform t, Transform lavaBody)
    {
        if (t == null || lavaBody == null) return;
        RideLava r = t.gameObject.AddComponent<RideLava>();
        r.lava = lavaBody;
        r.offset = t.position.y - lavaBody.position.y;
    }

    void LateUpdate()
    {
        if (lava == null) return;
        Vector3 p = transform.position;
        p.y = lava.position.y + offset;
        transform.position = p;
    }
}
