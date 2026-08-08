using UnityEngine;

[RequireComponent(typeof(Camera))]
public class LobbyCameraController : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] PlayerManager playerManager;

    [Header("Follow")]
    [Tooltip("두 플레이어가 모두 이 영역을 넘어가야 카메라가 움직입니다.")]
    [SerializeField] Vector2 deadZone = new(2.5f, 1.5f);
    [SerializeField, Min(0.01f)] float smoothTime = 0.3f;
    [SerializeField, Min(0f)] float maximumSpeed = 20f;

    [Header("Optional Bounds")]
    [Tooltip("지정하면 카메라 화면이 이 Collider 영역 밖으로 나가지 않습니다.")]
    [SerializeField] Collider2D cameraBounds;

    Camera targetCamera;
    Vector3 targetPosition;
    Vector3 smoothVelocity;
    bool initialized;

    void Awake()
    {
        targetCamera = GetComponent<Camera>();
        targetPosition = transform.position;
    }

    void LateUpdate()
    {
        if (!TryGetPlayerPositions(out Vector2 player1, out Vector2 player2))
            return;

        if (!initialized)
        {
            targetPosition = transform.position;
            initialized = true;
        }

        targetPosition.x = CalculateAxisTarget(
            targetPosition.x,
            player1.x,
            player2.x,
            deadZone.x
        );

        targetPosition.y = CalculateAxisTarget(
            targetPosition.y,
            player1.y,
            player2.y,
            deadZone.y
        );

        ClampTargetToBounds();

        Vector3 nextPosition = Vector3.SmoothDamp(
            transform.position,
            targetPosition,
            ref smoothVelocity,
            smoothTime,
            maximumSpeed,
            Time.deltaTime
        );
        nextPosition.z = transform.position.z;
        transform.position = nextPosition;
    }

    static float CalculateAxisTarget(
        float currentTarget,
        float player1,
        float player2,
        float deadZoneSize)
    {
        float halfDeadZone = Mathf.Max(0f, deadZoneSize);
        float trailingPosition = Mathf.Min(player1, player2);
        float leadingPosition = Mathf.Max(player1, player2);

        // 두 플레이어가 모두 오른쪽/위쪽 경계를 넘었을 때만 전진한다.
        if (trailingPosition > currentTarget + halfDeadZone)
            return trailingPosition - halfDeadZone;

        // 두 플레이어가 모두 왼쪽/아래쪽 경계를 넘었을 때만 후진한다.
        if (leadingPosition < currentTarget - halfDeadZone)
            return leadingPosition + halfDeadZone;

        return currentTarget;
    }

    bool TryGetPlayerPositions(out Vector2 player1, out Vector2 player2)
    {
        player1 = default;
        player2 = default;

        if (playerManager == null ||
            playerManager.Player1 == null ||
            playerManager.Player2 == null)
        {
            return false;
        }

        player1 = playerManager.Player1.transform.position;
        player2 = playerManager.Player2.transform.position;
        return true;
    }

    void ClampTargetToBounds()
    {
        if (cameraBounds == null || targetCamera == null || !targetCamera.orthographic)
            return;

        Bounds bounds = cameraBounds.bounds;
        float verticalExtent = targetCamera.orthographicSize;
        float horizontalExtent = verticalExtent * targetCamera.aspect;

        float minX = bounds.min.x + horizontalExtent;
        float maxX = bounds.max.x - horizontalExtent;
        float minY = bounds.min.y + verticalExtent;
        float maxY = bounds.max.y - verticalExtent;

        targetPosition.x = minX <= maxX
            ? Mathf.Clamp(targetPosition.x, minX, maxX)
            : bounds.center.x;

        targetPosition.y = minY <= maxY
            ? Mathf.Clamp(targetPosition.y, minY, maxY)
            : bounds.center.y;
    }

    void OnValidate()
    {
        deadZone.x = Mathf.Max(0f, deadZone.x);
        deadZone.y = Mathf.Max(0f, deadZone.y);
        smoothTime = Mathf.Max(0.01f, smoothTime);
        maximumSpeed = Mathf.Max(0f, maximumSpeed);
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.7f);
        Gizmos.DrawWireCube(
            transform.position,
            new Vector3(deadZone.x * 2f, deadZone.y * 2f, 0f)
        );
    }
#endif
}
