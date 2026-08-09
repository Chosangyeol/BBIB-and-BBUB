using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[DefaultExecutionOrder(1000)]
[RequireComponent(typeof(Collider2D))]
public class LobbyGate : MonoBehaviour
{
    [Header("Stage Unlock")]
    [SerializeField, Min(1)] int stageId = 1;
    [Tooltip("1스테이지 진입 전에 재생할 컷씬 씬입니다. 비워두면 바로 스테이지로 이동합니다.")]
    [SerializeField] string entryCutsceneSceneName;

    [Header("References")]
    [SerializeField] PlayerManager playerManager;
    [SerializeField] RopeSystem ropeSystem;
    [SerializeField] SceneLoader sceneLoader;
    [SerializeField] Animator gateAnimator;
    [SerializeField] Transform suctionPoint;
    [SerializeField] Collider2D enterCollider;

    [Header("Unlock Debug Color")]
    [SerializeField] SpriteRenderer gateSpriteRenderer;
    [SerializeField] Color unlockedColor = Color.white;
    [SerializeField] Color lockedColor = Color.gray;

    [Header("Enter Floor Visual")]
    [SerializeField] SpriteRenderer enterFloorSpriteRenderer;
    [Tooltip("0: Locked, 1: Unlocked 순서로 Sprite를 지정합니다.")]
    [SerializeField] Sprite[] enterFloorSprites = new Sprite[2];
    [SerializeField] GameObject unlockedArrowObject;

    [Header("Hold")]
    [SerializeField, Min(0f)] float holdDuration = 5f;

    [Header("Gate Animation")]
    [SerializeField] string openTriggerName = "Open";
    [SerializeField, Min(0f)] float openAnimationDelay = 1f;
    [SerializeField] Transform leftDoorObject;
    [SerializeField] Transform rightDoorObject;
    [SerializeField, Min(0f)] float doorScaleOpenDuration = 1f;

    [Header("Suction")]
    [SerializeField, Min(0f)] float suctionDuration = 1.5f;
    [Tooltip("선두 플레이어가 들어간 뒤 로프 길이를 줄여 반대 플레이어를 당기는 시간입니다.")]
    [SerializeField, Min(0f)] float followerSuctionDuration = 1.5f;
    [Tooltip("통로에서 걸렸을 때 무한히 기다리지 않기 위한 최대 대기 시간입니다.")]
    [SerializeField, Min(0.1f)] float followerPullTimeout = 8f;
    [Tooltip("게이트가 로프를 모두 감았을 때의 최대 길이입니다. 0보다 커야 합니다.")]
    [SerializeField, Min(0.1f)] float gateRopeLength = 0.75f;
    [Tooltip("윈치 작동 중 허용할 최대 로프 초과 길이입니다. 값이 너무 크면 플레이어가 떨거나 튕깁니다.")]
    [SerializeField, Min(0.01f)] float maximumRopeOverreach = 0.5f;
    [Tooltip("이 장력에 도달하면 물리 당김을 멈추고 저장한 로프 경로를 따라 이동합니다.")]
    [SerializeField, Min(0f)] float scriptedPullTensionThreshold = 0.1f;
    [Tooltip("저장한 로프 경로의 점 간 최소 간격입니다. 너무 작으면 세그먼트 떨림이 경로에 포함됩니다.")]
    [SerializeField, Min(0.01f)] float ropePathPointSpacing = 0.25f;
    [SerializeField] Vector2 player1SuctionOffset = new(-0.15f, 0f);
    [SerializeField] Vector2 player2SuctionOffset = new(0.15f, 0f);

    [Header("Events")]
    [SerializeField] UnityEvent<float> holdProgressChanged;
    [SerializeField] UnityEvent holdCanceled;
    [SerializeField] UnityEvent gateActivated;
    [SerializeField] UnityEvent<bool> unlockStateChanged;
    [SerializeField] UnityEvent lockedGateTouched;

    readonly Dictionary<PlayerController, int> playerColliderCounts = new();
    readonly HashSet<Collider2D> enterContacts = new();

    float currentHoldTime;
    float previousMaximumRopeLength;
    bool isActivating;
    bool isUnlocked;
    bool unlockStateInitialized;
    int openTriggerHash;
    Vector3 leftDoorClosedScale;
    Vector3 rightDoorClosedScale;

    LineRenderer ropeLine;
    List<Vector2> activeVisualPath;
    PlayerController activeVisualFollower;
    int activeVisualSegmentIndex;
    bool overrideRopeVisual;

    public float HoldProgress => holdDuration <= 0f
        ? 1f
        : Mathf.Clamp01(currentHoldTime / holdDuration);

    public bool IsActivating => isActivating;
    public bool IsUnlocked => isUnlocked;
    public bool IsHolding => !isActivating && isUnlocked && playerColliderCounts.Count > 0;
    public int StageId => stageId;

    void Awake()
    {
        SetupEnterCollider();

        if (gateSpriteRenderer == null)
            gateSpriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (leftDoorObject != null)
            leftDoorClosedScale = leftDoorObject.localScale;

        if (rightDoorObject != null)
            rightDoorClosedScale = rightDoorObject.localScale;

        openTriggerHash = Animator.StringToHash(openTriggerName);
    }

    void Start()
    {
        RefreshUnlockState();
    }

    void Update()
    {
        if (isActivating || playerColliderCounts.Count == 0)
            return;

        currentHoldTime += Time.deltaTime;
        holdProgressChanged?.Invoke(HoldProgress);

        if (currentHoldTime >= holdDuration)
            StartCoroutine(ActivateGateRoutine());
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (enterCollider != null && !enterCollider.IsTouching(collision))
            return;

        HandleEnterCollider(collision);
    }

    void OnTriggerExit2D(Collider2D collision)
    {
        HandleExitCollider(collision);
    }

    public void HandleEnterCollider(Collider2D collision)
    {
        if (isActivating || collision == null || !enterContacts.Add(collision))
            return;

        PlayerController player = collision.GetComponentInParent<PlayerController>();
        if (player == null)
        {
            enterContacts.Remove(collision);
            return;
        }

        RefreshUnlockState();
        if (!isUnlocked)
        {
            enterContacts.Remove(collision);
            lockedGateTouched?.Invoke();
            return;
        }

        playerColliderCounts.TryGetValue(player, out int colliderCount);
        playerColliderCounts[player] = colliderCount + 1;
    }

    public void HandleExitCollider(Collider2D collision)
    {
        if (isActivating || collision == null || !enterContacts.Remove(collision))
            return;

        PlayerController player = collision.GetComponentInParent<PlayerController>();
        if (player == null || !playerColliderCounts.TryGetValue(player, out int colliderCount))
            return;

        colliderCount--;
        if (colliderCount > 0)
        {
            playerColliderCounts[player] = colliderCount;
            return;
        }

        playerColliderCounts.Remove(player);
        if (playerColliderCounts.Count == 0)
            ResetHoldProgress();
    }

    IEnumerator ActivateGateRoutine()
    {
        if (isActivating)
            yield break;

        RefreshUnlockState();
        if (!isUnlocked)
        {
            ResetHoldProgress();
            yield break;
        }

        if (!ValidateReferences())
        {
            ResetHoldProgress();
            yield break;
        }

        isActivating = true;
        currentHoldTime = holdDuration;
        holdProgressChanged?.Invoke(1f);
        gateActivated?.Invoke();

        PlayerController player1 = playerManager.Player1;
        PlayerController player2 = playerManager.Player2;
        PlayerController leader = SelectLeader(player1, player2);
        PlayerController follower = leader == player1 ? player2 : player1;

        player1.SetInputEnabled(false);
        player2.SetInputEnabled(false);

        yield return PlayGateOpenAnimation();

        Vector2 leaderTarget = GetSuctionTarget(leader, player1);
        yield return MovePlayerStraight(leader, leaderTarget, suctionDuration);

        previousMaximumRopeLength = ropeSystem.MaximumLength;
        yield return PullFollowerWithRope(leader, follower, leaderTarget);

        if (stageId == 1 && !string.IsNullOrWhiteSpace(entryCutsceneSceneName))
        {
            SceneLoader.PrepareCutsceneDestination(sceneLoader.TargetSceneName);
            sceneLoader.LoadScene(entryCutsceneSceneName);
        }
        else
        {
            sceneLoader.LoadTargetScene();
        }

        // 대상 씬이 Build Settings에 없어서 로딩이 시작되지 않았다면 조작을 복구한다.
        if (!sceneLoader.IsLoading)
        {
            ropeSystem.SetMaximumLength(previousMaximumRopeLength);
            overrideRopeVisual = false;
            player1.SetInputEnabled(true);
            player2.SetInputEnabled(true);
            isActivating = false;
            ResetHoldProgress();
        }
    }

    PlayerController SelectLeader(PlayerController player1, PlayerController player2)
    {
        bool player1Inside = playerColliderCounts.ContainsKey(player1);
        bool player2Inside = playerColliderCounts.ContainsKey(player2);

        if (player1Inside && !player2Inside)
            return player1;

        if (player2Inside && !player1Inside)
            return player2;

        Vector2 center = suctionPoint.position;
        float player1Distance = ((Vector2)player1.transform.position - center).sqrMagnitude;
        float player2Distance = ((Vector2)player2.transform.position - center).sqrMagnitude;
        return player1Distance <= player2Distance ? player1 : player2;
    }

    Vector2 GetSuctionTarget(PlayerController player, PlayerController player1)
    {
        Vector2 offset = player == player1
            ? player1SuctionOffset
            : player2SuctionOffset;

        return (Vector2)suctionPoint.position + offset;
    }

    IEnumerator MovePlayerStraight(PlayerController player, Vector2 target, float duration)
    {
        Vector2 start = player.Body.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float ratio = duration <= 0f
                ? 1f
                : Mathf.Clamp01(elapsed / duration);
            float easedRatio = Mathf.SmoothStep(0f, 1f, ratio);

            player.TeleportTo(Vector2.Lerp(start, target, easedRatio));

            yield return null;
        }

        player.TeleportTo(target);
    }

    IEnumerator PullFollowerWithRope(
        PlayerController leader,
        PlayerController follower,
        Vector2 leaderTarget)
    {
        float elapsed = 0f;
        var waitForFixedUpdate = new WaitForFixedUpdate();
        float winchSpeed = followerSuctionDuration <= 0f
            ? float.PositiveInfinity
            : Mathf.Abs(previousMaximumRopeLength - gateRopeLength) /
              followerSuctionDuration;

        while (elapsed < followerPullTimeout &&
               ropeSystem.Tension < scriptedPullTensionThreshold)
        {
            elapsed += Time.fixedDeltaTime;

            leader.TeleportTo(leaderTarget);

            float woundLength = float.IsPositiveInfinity(winchSpeed)
                ? gateRopeLength
                : Mathf.MoveTowards(
                    ropeSystem.MaximumLength,
                    gateRopeLength,
                    winchSpeed * Time.fixedDeltaTime
                );

            // 현재 경로보다 최대 길이를 과도하게 작게 만들면 장력이 폭발한다.
            // 작은 초과량만 유지해 RopeSystem의 힘으로 안정적으로 끌어당긴다.
            float minimumStableLength = Mathf.Max(
                gateRopeLength,
                ropeSystem.CurrentPathLength - maximumRopeOverreach
            );

            ropeSystem.SetMaximumLength(Mathf.Max(woundLength, minimumStableLength));

            yield return waitForFixedUpdate;
        }

        leader.TeleportTo(leaderTarget);

        // LateUpdate에서 LineRenderer가 갱신된 뒤 한 번만 경로를 저장한다.
        yield return new WaitForEndOfFrame();

        List<Vector2> ropePath = CaptureRopePath(follower, leaderTarget);
        yield return MoveFollowerAlongCapturedPath(
            leader,
            follower,
            leaderTarget,
            ropePath
        );
    }

    List<Vector2> CaptureRopePath(PlayerController follower, Vector2 target)
    {
        var path = new List<Vector2> { follower.Body.position };
        LineRenderer line = ropeSystem.GetComponent<LineRenderer>();

        if (line == null || line.positionCount < 2)
        {
            path.Add(target);
            return path;
        }

        var positions = new Vector3[line.positionCount];
        line.GetPositions(positions);

        Vector2 first = ToWorldPosition(line, positions[0]);
        Vector2 last = ToWorldPosition(line, positions[^1]);
        bool followerAtFirst =
            (follower.Body.position - first).sqrMagnitude <=
            (follower.Body.position - last).sqrMagnitude;

        if (followerAtFirst)
        {
            for (int i = 1; i < positions.Length; i++)
                TryAddPathPoint(path, ToWorldPosition(line, positions[i]));
        }
        else
        {
            for (int i = positions.Length - 2; i >= 0; i--)
                TryAddPathPoint(path, ToWorldPosition(line, positions[i]));
        }

        if ((path[^1] - target).sqrMagnitude > 0.0001f)
            path.Add(target);

        return path;
    }

    void TryAddPathPoint(List<Vector2> path, Vector2 point)
    {
        float minimumSqrDistance = ropePathPointSpacing * ropePathPointSpacing;
        if ((path[^1] - point).sqrMagnitude >= minimumSqrDistance)
            path.Add(point);
    }

    IEnumerator MoveFollowerAlongCapturedPath(
        PlayerController leader,
        PlayerController follower,
        Vector2 leaderTarget,
        List<Vector2> path)
    {
        if (path == null || path.Count < 2)
            yield break;

        var cumulativeLengths = new float[path.Count];
        for (int i = 1; i < path.Count; i++)
        {
            cumulativeLengths[i] = cumulativeLengths[i - 1] +
                Vector2.Distance(path[i - 1], path[i]);
        }

        float totalLength = cumulativeLengths[^1];
        if (totalLength <= 0.0001f || followerSuctionDuration <= 0f)
        {
            follower.TeleportTo(path[^1]);
            yield break;
        }

        follower.Body.linearVelocity = Vector2.zero;
        ropeLine = ropeSystem.GetComponent<LineRenderer>();
        activeVisualPath = path;
        activeVisualFollower = follower;
        activeVisualSegmentIndex = 1;
        overrideRopeVisual = ropeLine != null;
        float moveElapsed = 0f;
        int segmentIndex = 1;

        while (moveElapsed < followerSuctionDuration)
        {
            moveElapsed += Time.deltaTime;
            float ratio = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(moveElapsed / followerSuctionDuration)
            );
            float distance = totalLength * ratio;

            while (segmentIndex < path.Count - 1 &&
                   cumulativeLengths[segmentIndex] < distance)
            {
                segmentIndex++;
            }
            activeVisualSegmentIndex = segmentIndex;

            float startDistance = cumulativeLengths[segmentIndex - 1];
            float segmentLength = cumulativeLengths[segmentIndex] - startDistance;
            float segmentRatio = segmentLength <= 0.0001f
                ? 1f
                : (distance - startDistance) / segmentLength;

            leader.TeleportTo(leaderTarget);
            follower.Body.linearVelocity = Vector2.zero;
            follower.TeleportTo(Vector2.Lerp(
                path[segmentIndex - 1],
                path[segmentIndex],
                Mathf.Clamp01(segmentRatio)
            ));

            yield return null;
        }

        follower.Body.linearVelocity = Vector2.zero;
        follower.TeleportTo(path[^1]);
    }

    void LateUpdate()
    {
        if (!overrideRopeVisual || ropeLine == null ||
            activeVisualPath == null || activeVisualPath.Count < 2 ||
            activeVisualFollower == null)
        {
            return;
        }

        int remainingPointCount = activeVisualPath.Count - activeVisualSegmentIndex;
        int linePointCount = Mathf.Max(2, remainingPointCount + 1);
        var points = new Vector3[linePointCount];

        points[0] = activeVisualFollower.Body.position;
        int writeIndex = 1;
        for (int i = activeVisualSegmentIndex;
             i < activeVisualPath.Count && writeIndex < points.Length;
             i++)
        {
            points[writeIndex++] = activeVisualPath[i];
        }

        while (writeIndex < points.Length)
            points[writeIndex++] = activeVisualPath[^1];

        // RopeSystem의 LineRenderer는 Player1에서 Player2 순서로 그린다.
        if (activeVisualFollower.Id == PlayerId.Player2)
            System.Array.Reverse(points);

        ropeLine.useWorldSpace = true;
        ropeLine.positionCount = points.Length;
        ropeLine.SetPositions(points);
    }

    static Vector2 ToWorldPosition(LineRenderer line, Vector3 position)
    {
        return line.useWorldSpace
            ? position
            : line.transform.TransformPoint(position);
    }

    bool ValidateReferences()
    {
        if (playerManager == null || playerManager.Player1 == null || playerManager.Player2 == null)
        {
            Debug.LogError("LobbyGate: PlayerManager 또는 플레이어 참조가 없습니다.", this);
            return false;
        }

        if (sceneLoader == null)
        {
            Debug.LogError("LobbyGate: SceneLoader 참조가 없습니다.", this);
            return false;
        }

        if (ropeSystem == null)
        {
            Debug.LogError("LobbyGate: RopeSystem 참조가 없습니다.", this);
            return false;
        }

        if (suctionPoint == null)
        {
            Debug.LogError("LobbyGate: SuctionPoint 참조가 없습니다.", this);
            return false;
        }

        return true;
    }

    public void RefreshUnlockState()
    {
        bool newUnlockedState;

        if (UserDataManager.Instance != null)
        {
            newUnlockedState = UserDataManager.Instance.IsStageUnlocked(stageId);
        }
        else
        {
            // Lobby 씬만 직접 실행하는 테스트에서는 첫 스테이지만 기본 개방한다.
            newUnlockedState = stageId == 1;
        }

        if (unlockStateInitialized && isUnlocked == newUnlockedState)
            return;

        isUnlocked = newUnlockedState;
        unlockStateInitialized = true;
        ApplyUnlockColor();
        unlockStateChanged?.Invoke(isUnlocked);

        if (!isUnlocked && playerColliderCounts.Count > 0)
        {
            playerColliderCounts.Clear();
            ResetHoldProgress();
        }
    }

    void ApplyUnlockColor()
    {
        if (gateSpriteRenderer != null)
            gateSpriteRenderer.color = isUnlocked ? unlockedColor : lockedColor;

        if (unlockedArrowObject != null)
            unlockedArrowObject.SetActive(isUnlocked);

        ApplyEnterFloorSprite();
    }

    void ApplyEnterFloorSprite()
    {
        if (enterFloorSpriteRenderer == null && enterCollider != null)
            enterFloorSpriteRenderer = enterCollider.GetComponentInChildren<SpriteRenderer>(true);

        int spriteIndex = isUnlocked ? 1 : 0;
        if (enterFloorSpriteRenderer == null ||
            enterFloorSprites == null ||
            spriteIndex >= enterFloorSprites.Length ||
            enterFloorSprites[spriteIndex] == null)
        {
            return;
        }

        enterFloorSpriteRenderer.sprite = enterFloorSprites[spriteIndex];
    }

    void ResetHoldProgress()
    {
        currentHoldTime = 0f;
        holdProgressChanged?.Invoke(0f);
        holdCanceled?.Invoke();
    }

    void SetupEnterCollider()
    {
        if (enterCollider == null)
            enterCollider = GetComponent<Collider2D>();

        if (enterCollider == null)
            return;

        enterCollider.isTrigger = true;

        if (enterCollider.gameObject == gameObject)
            return;

        LobbyGateEnterColliderRelay relay =
            enterCollider.GetComponent<LobbyGateEnterColliderRelay>();

        if (relay == null)
            relay = enterCollider.gameObject.AddComponent<LobbyGateEnterColliderRelay>();

        relay.Bind(this);
    }

    IEnumerator PlayGateOpenAnimation()
    {
        bool hasAnimatorAnimation =
            gateAnimator != null &&
            gateAnimator.runtimeAnimatorController != null &&
            !string.IsNullOrWhiteSpace(openTriggerName);

        if (hasAnimatorAnimation)
            gateAnimator.SetTrigger(openTriggerHash);

        bool hasScaleAnimation = leftDoorObject != null || rightDoorObject != null;
        float elapsed = 0f;

        if (hasScaleAnimation)
        {
            if (doorScaleOpenDuration <= 0f)
            {
                ApplyDoorOpenScale(1f);
            }
            else
            {
                while (elapsed < doorScaleOpenDuration)
                {
                    elapsed += Time.deltaTime;
                    ApplyDoorOpenScale(Mathf.Clamp01(elapsed / doorScaleOpenDuration));
                    yield return null;
                }
            }
        }

        float remainingDelay = openAnimationDelay - elapsed;
        if ((hasAnimatorAnimation || hasScaleAnimation) && remainingDelay > 0f)
            yield return new WaitForSeconds(remainingDelay);
    }

    void ApplyDoorOpenScale(float progress)
    {
        if (leftDoorObject != null)
        {
            Vector3 scale = leftDoorClosedScale;
            scale.x = Mathf.Lerp(leftDoorClosedScale.x, 0f, progress);
            leftDoorObject.localScale = scale;
        }

        if (rightDoorObject != null)
        {
            Vector3 scale = rightDoorClosedScale;
            scale.x = Mathf.Lerp(rightDoorClosedScale.x, 0f, progress);
            rightDoorObject.localScale = scale;
        }
    }

    void Reset()
    {
        Collider2D trigger = GetComponent<Collider2D>();
        if (trigger != null)
            trigger.isTrigger = true;

        gateAnimator = GetComponent<Animator>();
    }

    void OnValidate()
    {
        stageId = Mathf.Max(1, stageId);
        holdDuration = Mathf.Max(0f, holdDuration);
        openAnimationDelay = Mathf.Max(0f, openAnimationDelay);
        doorScaleOpenDuration = Mathf.Max(0f, doorScaleOpenDuration);
        suctionDuration = Mathf.Max(0f, suctionDuration);
        followerSuctionDuration = Mathf.Max(0f, followerSuctionDuration);
        followerPullTimeout = Mathf.Max(0.1f, followerPullTimeout);
        gateRopeLength = Mathf.Max(0.1f, gateRopeLength);
        maximumRopeOverreach = Mathf.Max(0.01f, maximumRopeOverreach);
        scriptedPullTensionThreshold = Mathf.Max(0f, scriptedPullTensionThreshold);
        ropePathPointSpacing = Mathf.Max(0.01f, ropePathPointSpacing);
        openTriggerHash = Animator.StringToHash(openTriggerName);
    }
}

/// <summary>
/// 자식 Enter Collider의 Trigger 이벤트를 부모 LobbyGate로 전달합니다.
/// </summary>
public class LobbyGateEnterColliderRelay : MonoBehaviour
{
    LobbyGate targetGate;

    public void Bind(LobbyGate gate)
    {
        targetGate = gate;
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (targetGate != null)
            targetGate.HandleEnterCollider(collision);
    }

    void OnTriggerExit2D(Collider2D collision)
    {
        if (targetGate != null)
            targetGate.HandleExitCollider(collision);
    }
}
