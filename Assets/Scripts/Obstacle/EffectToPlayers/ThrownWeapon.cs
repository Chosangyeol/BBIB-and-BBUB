using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class ThrownWeapon : MonoBehaviour
{
    [SerializeField, Min(0.1f)] float lifetime = 6f;
    [SerializeField] bool rotateToVelocity = true;
    [SerializeField] string fallbackDeathMessage = "투척 무기에 맞았습니다!";

    Rigidbody2D body;
    Vector2 travelVelocity;
    string deathMessage;
    bool hasHit;
    bool initialized;
    float spawnedAt;

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;

        Collider2D weaponCollider = GetComponent<Collider2D>();
        weaponCollider.isTrigger = true;
    }

    public void Initialize(Vector2 worldVelocity, string message)
    {
        deathMessage = string.IsNullOrWhiteSpace(message)
            ? fallbackDeathMessage
            : message;
        travelVelocity = worldVelocity;
        spawnedAt = Time.time;
        hasHit = false;
        initialized = true;

        if (rotateToVelocity && worldVelocity.sqrMagnitude > 0.0001f)
        {
            float angle = Mathf.Atan2(worldVelocity.y, worldVelocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    void FixedUpdate()
    {
        if (!initialized)
            return;

        body.MovePosition(body.position + travelVelocity * Time.fixedDeltaTime);

        if (Time.time - spawnedAt >= lifetime)
            Destroy(gameObject);
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (hasHit)
            return;

        PlayerController player = collision.GetComponentInParent<PlayerController>();
        if (player == null)
            return;

        hasHit = true;  //  탄에 플레이어가 맞으면 Death()를 호출합니다.
        if (CanvasIngame.Instance != null)
            CanvasIngame.Instance.Death(deathMessage);
        Destroy(gameObject);
    }

    void OnValidate()
    {
        lifetime = Mathf.Max(0.1f, lifetime);
    }
}
