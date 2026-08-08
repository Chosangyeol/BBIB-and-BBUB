using UnityEngine;

public class KnockbackEffect : MonoBehaviour
{
    [SerializeField, Min(0f)]
    float knockbackPower = 8f;

    [SerializeField]
    bool resetPlayerVelocity = true;

    private void OnCollisionEnter2D(Collision2D collision)
    {
        Debug.Log(
        $"Knockback collision: {collision.gameObject.name}",
        this
    );

        PlayerController player = collision.collider.GetComponentInParent<PlayerController>();

        if (player == null)
            return;

        Rigidbody2D playerrb = player.GetComponent<Rigidbody2D>();

        if (playerrb == null)
            return;

        Vector2 direction =
            ((Vector2)player.transform.position
             - (Vector2)transform.position).normalized;

        if (direction.sqrMagnitude < 0.001f)
        {
            direction = collision.contactCount > 0
                ? collision.GetContact(0).normal
                : Vector2.up;
        }

        if (resetPlayerVelocity)
            playerrb.linearVelocity = Vector2.zero;

        playerrb.AddForce(
            direction * knockbackPower,
            ForceMode2D.Impulse
        );
    }
}
