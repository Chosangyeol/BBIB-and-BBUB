using UnityEngine;

[RequireComponent(typeof(Camera))]
public class LobbyCameraController : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] PlayerManager playerManager;

    [Header("Follow")]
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

        Vector2 playerCenter = (player1 + player2) * 0.5f;
        targetPosition.x = playerCenter.x;
        targetPosition.y = playerCenter.y;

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
        smoothTime = Mathf.Max(0.01f, smoothTime);
        maximumSpeed = Mathf.Max(0f, maximumSpeed);
    }
}
