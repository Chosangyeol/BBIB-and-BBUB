using UnityEngine;

public enum EThrowingMonsterState
{
    Idle,       //  아무것도 하지 않는 상태. 이 상태에서 플레이어를 찾으면 Aiming으로 넘어갑니다.
    Aiming,     //  조준하는 상태. 이 상태에서 aimDuration이 지나면 Throwing으로 넘어갑니다.
    Throwing,   //  던지고 있는 상태. 이 상태에서 ThrowPoseDuration이 지나면 Recovering으로 넘어갑니다.
    Recovering  //  던지고 나서 회복하는 상태. 이 상태에서 다시 Idle로 돌아갑니다.
                //  맞기 전에 몬스터는 이미 Recovering/Idle로 넘어갈 수 있습니다. 탄은 독립 오브젝트라 몬스터 상태와 상관없습니다.
}

public class ThrowingMonster : MonoBehaviour
{
    [Header("References")]
    [SerializeField] Animator animator;
    [Tooltip("조준 시 회전할 외형. 비우면 자식 Enemy_3를 찾습니다.")]
    [SerializeField] Transform visualRoot;
    [SerializeField] Transform throwPoint;
    [SerializeField] ThrownWeapon projectilePrefab;

    [Header("Targeting")]
    [Tooltip("비우면 PlayerManager에서 두 플레이어를 찾습니다.")]
    [SerializeField] PlayerController player1;
    [Tooltip("비우면 PlayerManager에서 두 플레이어를 찾습니다.")] 
    [SerializeField] PlayerController player2;

    [Tooltip("조준 시 플레이어를 표시할 마커 프리팹. 비우면 표시하지 않습니다.")]
    [Header("Target Marker")]
    [SerializeField] GameObject targetMarkerPrefab;
    [SerializeField] Vector3 markerOffset = new Vector3(0f, 1.5f, 0f);

    [Header("Throw")]
    [Tooltip("조준 후 던지기까지 걸리는 시간. 이 시간 동안 조준 애니메이션이 재생됩니다.")]
    [SerializeField, Min(0f)] float aimDuration = 3f;
    [Tooltip("총알의 속도를 조정합니다.")]
    [SerializeField, Min(0.1f)] float projectileSpeed = 8f;
    [Tooltip("던지는 순간에 던지는 포즈를 유지하는 시간. 이 시간 동안 던지는 애니메이션이 재생됩니다.")]
    [SerializeField, Min(0f)] float throwPoseDuration = 0.2f;
    [Tooltip("던지고 나서 회복하는 시간. 이 시간 동안 회복 애니메이션이 재생됩니다.")]
    [SerializeField, Min(0f)] float recoverDuration = 1f;
    [Tooltip("던지는 순간에 운석(이 오브젝트)의 이동 속도를 무기에 더합니다.")]
    [SerializeField] bool inheritPlatformVelocity = true;

    [Header("Animation Triggers")]
    [SerializeField] string attackBoolName = "isAttacking";
    [SerializeField] string aimTriggerName = "Aim";
    [SerializeField] string throwTriggerName = "Throw";
    [SerializeField] string idleTriggerName = "Idle";

    [Header("Hit")]
    [SerializeField] string deathMessage = "투척 무기에 맞았습니다!";

    EThrowingMonsterState state = EThrowingMonsterState.Idle;
    PlayerController currentTarget;
    float stateElapsed;
    Vector2 lastWorldPosition;
    Vector2 platformVelocity;
    bool throwSpawned;
    bool loggedMissingPrefab;
    bool loggedMissingPlayers;
    Transform activeMarker;

    Vector2 ThrowOrigin => throwPoint != null
        ? (Vector2)throwPoint.position
        : (Vector2)transform.position;

    void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (visualRoot == null)
        {
            Transform enemy = transform.Find("Enemy_3");
            visualRoot = enemy != null
                ? enemy
                : (animator != null ? animator.transform : transform);
        }

        if (throwPoint == null)
            throwPoint = visualRoot != null ? visualRoot : transform;

        lastWorldPosition = transform.position;
    }

    void LateUpdate()
    {
        if (activeMarker == null || currentTarget == null)
            return;

        activeMarker.position = currentTarget.transform.position + markerOffset;
    }

    void OnDisable()
    {
        SetAnimatorBool(attackBoolName, false);
        HideTargetMarker();
    }

    void FixedUpdate()
    {
        if (inheritPlatformVelocity)
            UpdatePlatformVelocity();

        switch (state)
        {
            case EThrowingMonsterState.Idle:
                if (SelectRandomTarget() != null)
                    BeginAim();
                else
                    LogMissingPlayersOnce();
                break;

            case EThrowingMonsterState.Aiming:
                if (!RefreshTargetOrIdle())
                    break;
                if (TickState(aimDuration))
                    BeginThrow();
                break;

            case EThrowingMonsterState.Throwing:
                if (TickState(throwPoseDuration))
                    BeginRecover();
                break;

            case EThrowingMonsterState.Recovering:
                if (TickState(recoverDuration))
                    ReturnToIdle();
                break;
        }
    }

    void BeginAim()
    {
        state = EThrowingMonsterState.Aiming;
        stateElapsed = 0f;
        throwSpawned = false;
        SetAnimatorBool(attackBoolName, true);
        SetAnimatorTrigger(aimTriggerName);
        ShowTargetMarker();
    }

    void BeginThrow()
    {
        state = EThrowingMonsterState.Throwing;
        stateElapsed = 0f;
        SetAnimatorTrigger(throwTriggerName);
        SpawnProjectile();
    }

    void BeginRecover()
    {
        HideTargetMarker();
        state = EThrowingMonsterState.Recovering;
        stateElapsed = 0f;
        currentTarget = null;
        SetAnimatorBool(attackBoolName, false);
    }

    void ReturnToIdle()
    {
        HideTargetMarker();
        state = EThrowingMonsterState.Idle;
        stateElapsed = 0f;
        SetAnimatorBool(attackBoolName, false);
        SetAnimatorTrigger(idleTriggerName);
    }

    bool RefreshTargetOrIdle()
    {
        if (IsValidTarget(currentTarget))
            return true;

        if (SelectRandomTarget() != null)
        {
            ShowTargetMarker();
            return true;
        }

        ReturnToIdle();
        return false;
    }

    PlayerController SelectRandomTarget()
    {
        ResolvePlayers();

        bool p1Alive = IsValidTarget(player1);
        bool p2Alive = IsValidTarget(player2);

        if (p1Alive && p2Alive)
            currentTarget = Random.value < 0.5f ? player1 : player2;
        else if (p1Alive)
            currentTarget = player1;
        else if (p2Alive)
            currentTarget = player2;
        else
            currentTarget = null;

        return currentTarget;
    }

    void SpawnProjectile()
    {
        if (throwSpawned)
            return;

        throwSpawned = true;
        HideTargetMarker();

        if (projectilePrefab == null)
        {
            if (!loggedMissingPrefab)
            {
                Debug.LogWarning("ThrowingMonster: Projectile Prefab이 없습니다.", this);
                loggedMissingPrefab = true;
            }
            return;
        }

        if (currentTarget == null)
            return;

        Vector2 origin = ThrowOrigin;
        Vector2 toTarget = (Vector2)currentTarget.transform.position - origin;
        if (toTarget.sqrMagnitude < 0.0001f)
            toTarget = Vector2.right;

        Vector2 velocity = toTarget.normalized * projectileSpeed;
        if (inheritPlatformVelocity)
            velocity += platformVelocity;

        Instantiate(projectilePrefab, origin, Quaternion.identity)
            .Initialize(velocity, deathMessage);
    }

    void ResolvePlayers()
    {
        if (IsValidTarget(player1) && IsValidTarget(player2))
            return;

        if (!IsSceneInstance(player1))
            player1 = null;
        if (!IsSceneInstance(player2))
            player2 = null;

        if (PlayerManager.Instance != null)
        {
            if (player1 == null)
                player1 = PlayerManager.Instance.Player1;
            if (player2 == null)
                player2 = PlayerManager.Instance.Player2;
        }

        if (player1 != null && player2 != null)
            return;

        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
        {
            PlayerController player = players[i];
            if (!IsSceneInstance(player))
                continue;

            if (player.Id == PlayerId.Player1 && player1 == null)
                player1 = player;
            else if (player.Id == PlayerId.Player2 && player2 == null)
                player2 = player;
            else if (player1 == null)
                player1 = player;
            else if (player2 == null && player != player1)
                player2 = player;
        }
    }

    void ShowTargetMarker()
    {
        HideTargetMarker();
        if (targetMarkerPrefab == null || currentTarget == null)
            return;

        activeMarker = Instantiate(
            targetMarkerPrefab,
            currentTarget.transform.position + markerOffset,
            Quaternion.identity
        ).transform;
    }

    void HideTargetMarker()
    {
        if (activeMarker == null)
            return;

        Destroy(activeMarker.gameObject);
        activeMarker = null;
    }

    void LogMissingPlayersOnce()
    {
        if (loggedMissingPlayers)
            return;

        loggedMissingPlayers = true;
        Debug.LogWarning(
            "ThrowingMonster: 씬 안의 PlayerController를 찾지 못했습니다. " +
            "프리팹 에셋이 아니라 씬에 배치된 Player1/Player2를 넣거나, PlayerManager가 있어야 합니다.",
            this);
    }

    static bool IsValidTarget(PlayerController player)
    {
        return IsSceneInstance(player) && player.isActiveAndEnabled;
    }

    static bool IsSceneInstance(PlayerController player)
    {
        return player != null && player.gameObject.scene.IsValid();
    }

    void UpdatePlatformVelocity()
    {
        Vector2 current = transform.position;
        float dt = Time.fixedDeltaTime;
        platformVelocity = dt > 0f ? (current - lastWorldPosition) / dt : Vector2.zero;
        lastWorldPosition = current;
    }

    bool TickState(float duration)
    {
        stateElapsed += Time.fixedDeltaTime;
        return stateElapsed >= duration;
    }

    void SetAnimatorTrigger(string triggerName)
    {
        if (animator == null || animator.runtimeAnimatorController == null ||
            string.IsNullOrWhiteSpace(triggerName) ||
            !HasAnimatorParameter(triggerName, AnimatorControllerParameterType.Trigger))
        {
            return;
        }

        animator.SetTrigger(triggerName);
    }

    void SetAnimatorBool(string parameterName, bool value)
    {
        if (animator == null || animator.runtimeAnimatorController == null ||
            string.IsNullOrWhiteSpace(parameterName) ||
            !HasAnimatorParameter(parameterName, AnimatorControllerParameterType.Bool))
        {
            return;
        }

        animator.SetBool(parameterName, value);
    }

    bool HasAnimatorParameter(string parameterName, AnimatorControllerParameterType type)
    {
        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter parameter = parameters[i];
            if (parameter.type == type && parameter.name == parameterName)
                return true;
        }

        return false;
    }

    void OnValidate()
    {
        aimDuration = Mathf.Max(0f, aimDuration);
        projectileSpeed = Mathf.Max(0.1f, projectileSpeed);
        throwPoseDuration = Mathf.Max(0f, throwPoseDuration);
        recoverDuration = Mathf.Max(0f, recoverDuration);
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Vector3 origin = throwPoint != null ? throwPoint.position : transform.position;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(origin, 0.15f);

        if (currentTarget != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(origin, currentTarget.transform.position);
        }
    }
#endif
}
