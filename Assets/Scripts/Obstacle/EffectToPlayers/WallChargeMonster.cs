using UnityEngine;

public enum EWallChargeMonsterState
{
    Idle,
    Windup,
    Charging,
    Hidden,
    Returning
}

public enum EWallChargeDirection
{
    Right,
    Left,
    Up,
    Down
}

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class WallChargeMonster : MonoBehaviour
{
    [Header("References")]
    [Tooltip("지정하면 이 위치까지 이동합니다. 비워두면 정면 방향으로 Charge Distance만큼 이동합니다.")]
    [SerializeField] Transform mapEndPoint;
    [SerializeField] Animator animator;
    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] Collider2D monsterCollider;
    [Tooltip("Animator가 On/Off하는 모든 Sprite의 공통 부모를 지정합니다.")]
    [SerializeField] Transform visualRoot;

    [Header("Detection")]
    [SerializeField] LayerMask playerLayer = ~0;
    [SerializeField, Min(0.1f)] float detectionRadius = 4f;
    [SerializeField] bool detectOnlyInFront;
    [SerializeField, Range(1f, 360f)] float detectionAngle = 120f;

    [Header("Charge")]
    [Tooltip("몬스터의 로컬 오른쪽 방향이 정면입니다.")]
    [SerializeField] EWallChargeDirection chargeDirection = EWallChargeDirection.Right;
    [SerializeField, Min(0.1f)] float chargeDistance = 15f;
    [SerializeField, Min(0f)] float windupDuration = 0.5f;
    [SerializeField, Min(0.1f)] float chargeSpeed = 12f;
    [SerializeField, Min(0.001f)] float arrivalDistance = 0.05f;

    [Header("Respawn")]
    [SerializeField, Min(0f)] float respawnDelay = 2f;
    [Tooltip("벽 바깥에서 다시 나타날 위치입니다. 비워두면 시작 위치의 뒤쪽을 사용합니다.")]
    [SerializeField] Transform respawnPoint;
    [SerializeField, Min(0.1f)] float respawnBackOffset = 2f;
    [SerializeField, Min(0.1f)] float returnSpeed = 4f;

    [Header("Hit")]
    [SerializeField] bool killPlayerOnHit = true;
    [SerializeField] string deathMessage = "돌진하는 몬스터에게 부딪혔습니다!";

    [Header("Debug State Colors")]
    [SerializeField] bool useDebugStateColor = true;
    [SerializeField] Color idleColor = Color.blue;
    [SerializeField] Color windupColor = Color.yellow;
    [SerializeField] Color chargingColor = Color.red;
    [SerializeField] Color returningColor = Color.cyan;

    [Header("Animation Triggers")]
    [SerializeField] string windupTriggerName = "Windup";
    [SerializeField] string chargeTriggerName = "Charge";
    [SerializeField] string idleTriggerName = "Idle";

    readonly Collider2D[] hitBuffer = new Collider2D[16];

    Rigidbody2D body;
    ContactFilter2D playerFilter;
    Vector2 startPosition;
    Vector2 chargeTargetPosition;
    float stateElapsed;
    bool playerWasHit;
    EWallChargeMonsterState state = EWallChargeMonsterState.Idle;
    Vector3 baseVisualScale;
    Quaternion baseVisualRotation;

    public EWallChargeMonsterState State => state;
    Vector2 Forward => chargeDirection switch
    {
        EWallChargeDirection.Left => Vector2.left,
        EWallChargeDirection.Up => Vector2.up,
        EWallChargeDirection.Down => Vector2.down,
        _ => Vector2.right
    };

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;

        if (monsterCollider == null)
            monsterCollider = GetComponent<Collider2D>();

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (visualRoot == null)
            visualRoot = animator != null ? animator.transform : spriteRenderer?.transform;

        if (visualRoot != null)
        {
            baseVisualScale = visualRoot.localScale;
            baseVisualRotation = visualRoot.localRotation;
            ApplyVisualDirection();
        }

        startPosition = body.position;

        playerFilter = new ContactFilter2D();
        playerFilter.SetLayerMask(playerLayer);
        playerFilter.useTriggers = true;

        ApplyDebugStateColor();
        SetAnimatorTrigger(idleTriggerName);
    }

    void FixedUpdate()
    {
        switch (state)
        {
            case EWallChargeMonsterState.Idle:
                CheckForPlayer();
                break;

            case EWallChargeMonsterState.Windup:
                stateElapsed += Time.fixedDeltaTime;
                if (stateElapsed >= windupDuration)
                    BeginCharge();
                break;

            case EWallChargeMonsterState.Charging:
                MoveForward();
                break;

            case EWallChargeMonsterState.Hidden:
                stateElapsed += Time.fixedDeltaTime;
                if (stateElapsed >= respawnDelay)
                    BeginReturn();
                break;

            case EWallChargeMonsterState.Returning:
                MoveToStartPosition();
                break;
        }
    }

    void CheckForPlayer()
    {
        int hitCount = Physics2D.OverlapCircle(
            body.position,
            detectionRadius,
            playerFilter,
            hitBuffer
        );

        for (int i = 0; i < hitCount; i++)
        {
            PlayerController player = GetPlayer(hitBuffer[i]);
            if (player == null)
                continue;

            if (detectOnlyInFront && !IsInsideFrontArc(player.transform.position))
                continue;

            BeginWindup();
            return;
        }
    }

    void BeginWindup()
    {
        if (state != EWallChargeMonsterState.Idle)
            return;

        state = EWallChargeMonsterState.Windup;
        stateElapsed = 0f;
        playerWasHit = false;
        ApplyDebugStateColor();
        SetAnimatorTrigger(windupTriggerName);
    }

    void BeginCharge()
    {
        state = EWallChargeMonsterState.Charging;
        stateElapsed = 0f;
        chargeTargetPosition = mapEndPoint != null
            ? mapEndPoint.position
            : startPosition + Forward.normalized * chargeDistance;

        ApplyDebugStateColor();
        SetAnimatorTrigger(chargeTriggerName);
    }

    void MoveForward()
    {
        Vector2 nextPosition = Vector2.MoveTowards(
            body.position,
            chargeTargetPosition,
            chargeSpeed * Time.fixedDeltaTime
        );

        body.MovePosition(nextPosition);

        if ((nextPosition - chargeTargetPosition).sqrMagnitude <=
            arrivalDistance * arrivalDistance)
        {
            body.position = chargeTargetPosition;
            HideMonster();
        }
    }

    void HideMonster()
    {
        state = EWallChargeMonsterState.Hidden;
        stateElapsed = 0f;

        if (spriteRenderer != null)
            spriteRenderer.enabled = false;

        if (monsterCollider != null)
            monsterCollider.enabled = false;
    }

    void BeginReturn()
    {
        Vector2 returnStartPosition = respawnPoint != null
            ? respawnPoint.position
            : startPosition - Forward.normalized * respawnBackOffset;

        body.position = returnStartPosition;
        transform.position = returnStartPosition;
        body.linearVelocity = Vector2.zero;

        if (spriteRenderer != null)
            spriteRenderer.enabled = true;

        if (monsterCollider != null)
            monsterCollider.enabled = true;

        state = EWallChargeMonsterState.Returning;
        stateElapsed = 0f;
        ApplyDebugStateColor();
    }

    void MoveToStartPosition()
    {
        Vector2 nextPosition = Vector2.MoveTowards(
            body.position,
            startPosition,
            returnSpeed * Time.fixedDeltaTime
        );

        body.MovePosition(nextPosition);

        if ((nextPosition - startPosition).sqrMagnitude >
            arrivalDistance * arrivalDistance)
        {
            return;
        }

        body.position = startPosition;
        transform.position = startPosition;
        state = EWallChargeMonsterState.Idle;
        stateElapsed = 0f;
        playerWasHit = false;
        ApplyDebugStateColor();
        SetAnimatorTrigger(idleTriggerName);
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        TryHitPlayer(GetPlayer(collision));
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        TryHitPlayer(GetPlayer(collision.collider));
    }

    void TryHitPlayer(PlayerController player)
    {
        if (state != EWallChargeMonsterState.Charging ||
            !killPlayerOnHit || playerWasHit || player == null)
        {
            return;
        }

        playerWasHit = true;

        if (CanvasIngame.Instance != null)
            CanvasIngame.Instance.Death(deathMessage);
        else
            Debug.LogWarning("WallChargeMonster: CanvasIngame이 없어 게임오버를 표시할 수 없습니다.", this);
    }

    bool IsInsideFrontArc(Vector2 targetPosition)
    {
        Vector2 direction = targetPosition - body.position;
        if (direction.sqrMagnitude <= 0.0001f || detectionAngle >= 359.9f)
            return true;

        float minimumDot = Mathf.Cos(detectionAngle * 0.5f * Mathf.Deg2Rad);
        return Vector2.Dot(Forward.normalized, direction.normalized) >= minimumDot;
    }

    static PlayerController GetPlayer(Collider2D target)
    {
        return target != null
            ? target.GetComponentInParent<PlayerController>()
            : null;
    }

    void SetAnimatorTrigger(string triggerName)
    {
        if (animator == null || animator.runtimeAnimatorController == null ||
            string.IsNullOrWhiteSpace(triggerName))
        {
            return;
        }

        animator.SetTrigger(triggerName);
    }

    void ApplyDebugStateColor()
    {
        if (!useDebugStateColor || spriteRenderer == null)
            return;

        spriteRenderer.color = state switch
        {
            EWallChargeMonsterState.Idle => idleColor,
            EWallChargeMonsterState.Windup => windupColor,
            EWallChargeMonsterState.Charging => chargingColor,
            EWallChargeMonsterState.Returning => returningColor,
            _ => spriteRenderer.color
        };
    }

    void ApplyVisualDirection()
    {
        if (visualRoot == null)
            return;

        // 원본 Sprite가 왼쪽을 바라보는 것을 기준으로 한다.
        visualRoot.localScale = chargeDirection == EWallChargeDirection.Right
            ? new Vector3(-baseVisualScale.x, baseVisualScale.y, baseVisualScale.z)
            : baseVisualScale;

        float rotationOffset = chargeDirection switch
        {
            EWallChargeDirection.Up => -90f,
            EWallChargeDirection.Down => 90f,
            _ => 0f
        };

        visualRoot.localRotation = baseVisualRotation * Quaternion.Euler(0f, 0f, rotationOffset);
    }

    void Reset()
    {
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        monsterCollider = GetComponent<Collider2D>();
        visualRoot = animator != null ? animator.transform : spriteRenderer?.transform;
    }

    void OnValidate()
    {
        detectionRadius = Mathf.Max(0.1f, detectionRadius);
        chargeDistance = Mathf.Max(0.1f, chargeDistance);
        windupDuration = Mathf.Max(0f, windupDuration);
        chargeSpeed = Mathf.Max(0.1f, chargeSpeed);
        arrivalDistance = Mathf.Max(0.001f, arrivalDistance);
        respawnDelay = Mathf.Max(0f, respawnDelay);
        respawnBackOffset = Mathf.Max(0.1f, respawnBackOffset);
        returnSpeed = Mathf.Max(0.1f, returnSpeed);
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Vector2 origin = Application.isPlaying && body != null
            ? body.position
            : (Vector2)transform.position;

        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.55f);
        Gizmos.DrawWireSphere(origin, detectionRadius);

        Vector2 target = mapEndPoint != null
            ? mapEndPoint.position
            : origin + Forward.normalized * chargeDistance;

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
        Gizmos.DrawLine(origin, target);
        Gizmos.DrawWireSphere(target, 0.2f);

        Vector2 returnStart = respawnPoint != null
            ? respawnPoint.position
            : origin - Forward.normalized * respawnBackOffset;

        Gizmos.color = new Color(0.2f, 1f, 1f, 0.8f);
        Gizmos.DrawLine(returnStart, origin);
        Gizmos.DrawWireSphere(returnStart, 0.2f);
    }
#endif
}
