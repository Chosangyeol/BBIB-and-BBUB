using UnityEngine;
using UnityEngine.Serialization;

public enum EObstacleMoveType
{
    Linear,
    Orbit,
    Alternating
}

[RequireComponent(typeof(Rigidbody2D))]
public class ObstacleMove : MonoBehaviour
{
    [SerializeField] EObstacleMoveType moveType = EObstacleMoveType.Linear;

    [Header("Linear Movement")]
    [FormerlySerializedAs("MovePoints")]
    [SerializeField] Transform[] movePoints;
    [FormerlySerializedAs("MoveSpeed")]
    [SerializeField, Min(0f)] float linearMoveSpeed = 2f;

    [Header("Orbit Movement")]
    [SerializeField] Transform orbitCenter;
    [Tooltip("시작할 때 현재 위치와 중심 사이의 거리를 반지름으로 사용합니다.")]
    [SerializeField] bool useInitialDistanceAsRadius = true;
    [SerializeField, Min(0f)] float orbitRadius = 3f;
    [Tooltip("초당 회전 각도")]
    [SerializeField, Min(0f)] float orbitAngularSpeed = 45f;
    [SerializeField] bool clockwise = true;

    Rigidbody2D rb;
    int targetIndex;
    int linearDirection = 1;
    float orbitAngle;
    float orbitTravelledAngle;
    EObstacleMoveType activeMoveType;
    bool initialized;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    void Start()
    {
        InitializeMovement();
    }

    void FixedUpdate()
    {
        if (!initialized)
            return;

        switch (activeMoveType)
        {
            case EObstacleMoveType.Linear:
                MoveLinear();
                break;

            case EObstacleMoveType.Orbit:
                MoveOrbit();
                break;
        }
    }

    void InitializeMovement()
    {
        activeMoveType = moveType == EObstacleMoveType.Alternating
            ? EObstacleMoveType.Linear
            : moveType;

        switch (moveType)
        {
            case EObstacleMoveType.Linear:
                InitializeLinearMovement();
                break;

            case EObstacleMoveType.Orbit:
                InitializeOrbitMovement();
                break;

            case EObstacleMoveType.Alternating:
                if (!HasValidOrbitCenter())
                    return;
                InitializeLinearMovement();
                break;
        }
    }

    void InitializeLinearMovement()
    {
        if (movePoints == null || movePoints.Length == 0)
        {
            Debug.LogWarning($"{name}: 이동 지점이 설정되지 않았습니다.", this);
            return;
        }

        if (movePoints[0] == null)
        {
            Debug.LogWarning($"{name}: 첫 번째 이동 지점이 비어 있습니다.", this);
            return;
        }

        rb.position = movePoints[0].position;
        targetIndex = movePoints.Length >= 2 ? 1 : 0;
        linearDirection = 1;
        initialized = movePoints.Length >= 2;
    }

    void InitializeOrbitMovement()
    {
        if (orbitCenter == null)
        {
            Debug.LogWarning($"{name}: 원형 이동 중심이 설정되지 않았습니다.", this);
            return;
        }

        Vector2 offset = rb.position - (Vector2)orbitCenter.position;
        if (useInitialDistanceAsRadius)
            orbitRadius = offset.magnitude;

        if (orbitRadius <= 0.001f)
        {
            Debug.LogWarning($"{name}: 원형 이동 반지름이 0입니다.", this);
            return;
        }

        if (offset.sqrMagnitude <= 0.000001f)
            offset = Vector2.right * orbitRadius;

        orbitAngle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
        orbitTravelledAngle = 0f;
        initialized = true;
    }

    void MoveLinear()
    {
        Transform targetPoint = movePoints[targetIndex];
        if (targetPoint == null)
            return;

        Vector2 target = targetPoint.position;
        Vector2 nextPosition = Vector2.MoveTowards(
            rb.position,
            target,
            linearMoveSpeed * Time.fixedDeltaTime
        );

        rb.MovePosition(nextPosition);

        if ((nextPosition - target).sqrMagnitude > 0.0001f)
            return;

        bool completedRoundTrip =
            targetIndex == 0 && linearDirection < 0;

        if (completedRoundTrip && moveType == EObstacleMoveType.Alternating)
        {
            activeMoveType = EObstacleMoveType.Orbit;
            InitializeOrbitMovement();
            return;
        }

        targetIndex += linearDirection;

        if (targetIndex >= movePoints.Length)
        {
            linearDirection = -1;
            targetIndex = movePoints.Length - 2;
        }
        else if (targetIndex < 0)
        {
            linearDirection = 1;
            targetIndex = 1;
        }
    }

    void MoveOrbit()
    {
        if (orbitCenter == null)
            return;

        float direction = clockwise ? -1f : 1f;
        float angleStep = orbitAngularSpeed * Time.fixedDeltaTime;

        if (moveType == EObstacleMoveType.Alternating)
            angleStep = Mathf.Min(angleStep, 360f - orbitTravelledAngle);

        orbitAngle += angleStep * direction;
        orbitTravelledAngle += angleStep;

        float angleRadians = orbitAngle * Mathf.Deg2Rad;
        Vector2 offset = new Vector2(
            Mathf.Cos(angleRadians),
            Mathf.Sin(angleRadians)
        ) * orbitRadius;

        rb.MovePosition((Vector2)orbitCenter.position + offset);

        if (moveType == EObstacleMoveType.Alternating && orbitTravelledAngle >= 360f - 0.001f)
        {
            activeMoveType = EObstacleMoveType.Linear;
            InitializeLinearMovement();
        }
    }

    bool HasValidOrbitCenter()
    {
        if (orbitCenter != null)
            return true;

        Debug.LogWarning($"{name}: 원형 이동 중심이 설정되지 않았습니다.", this);
        return false;
    }

    void OnValidate()
    {
        linearMoveSpeed = Mathf.Max(0f, linearMoveSpeed);
        orbitRadius = Mathf.Max(0f, orbitRadius);
        orbitAngularSpeed = Mathf.Max(0f, orbitAngularSpeed);
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        if ((moveType == EObstacleMoveType.Orbit || moveType == EObstacleMoveType.Alternating) &&
            orbitCenter != null)
        {
            float radius = orbitRadius;
            if (useInitialDistanceAsRadius)
                radius = Vector2.Distance(transform.position, orbitCenter.position);

            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireSphere(orbitCenter.position, radius);
        }
    }
#endif
}
