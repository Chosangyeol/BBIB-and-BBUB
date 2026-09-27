using System.Collections.Generic;
using UnityEngine;

public enum EThrowingMonsterState
{
    Idle,       //  아무것도 하지 않는 상태. 왼쪽을 보고, 이 상태에서 플레이어를 찾으면 Aiming으로 넘어갑니다.
    Aiming,     //  조준하는 상태. 타겟을 주시하다가 aimDuration이 지나면 Throwing으로 넘어갑니다.
    Throwing,   //  던지고 있는 상태. throwPoseDuration이 지나면 Idle로 돌아갑니다.
    Recovering  //  호환용. 현재는 Throw 후 바로 Idle로 돌아갑니다.
}

public class ThrowingMonster : MonoBehaviour
{
    [Header("References")]
    [SerializeField] Animator animator;
    [Tooltip("조준 시 사용할 외형. 비우면 자식 Enemy_4 또는 Enemy_3를 찾습니다.")]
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
    [Tooltip("던지는 순간에 던지는 포즈를 유지하는 시간. Attack 클립 길이에 맞춥니다.")]
    [SerializeField, Min(0f)] float throwPoseDuration = 0.85f;
    [Tooltip("Idle로 돌아온 뒤 다음 조준까지 대기하는 시간입니다.")]
    [SerializeField, Min(0f)] float recoverDuration = 1f;
    [Tooltip("던지는 순간에 운석(이 오브젝트)의 이동 속도를 무기에 더합니다.")]
    [SerializeField] bool inheritPlatformVelocity = true;

    [Header("Animation Triggers")]
    [SerializeField] string attackBoolName = "isAttacking";
    [SerializeField] string lookIndexName = "LookIndex";
    [SerializeField] string aimTriggerName = "Aim";
    [SerializeField] string throwTriggerName = "Throw";
    [SerializeField] string idleTriggerName = "Idle";

    [Header("Head Look")]
    [Tooltip("오른쪽 바깥. 레이어 17.")]
    [SerializeField] GameObject headRight17;
    [Tooltip("오른쪽 중간. 레이어 19.")]
    [SerializeField] GameObject headRight19;
    [Tooltip("오른쪽 안쪽. 레이어 20.")]
    [SerializeField] GameObject headRight20;
    [Tooltip("왼쪽 바깥. 레이어 17_1. Idle 기본 머리입니다.")]
    [SerializeField] GameObject headLeft17;
    [Tooltip("왼쪽 중간. 레이어 19_1.")]
    [SerializeField] GameObject headLeft19;
    [Tooltip("왼쪽 안쪽. 레이어 20_1.")]
    [SerializeField] GameObject headLeft20;
    [Tooltip("이 각도보다 낮으면 바깥 머리(17 / 17_1)를 사용합니다.")]
    [SerializeField, Range(0f, 90f)] float headMidAngle = 30f;
    [Tooltip("이 각도보다 높으면 안쪽 머리(20 / 20_1)를 사용합니다.")]
    [SerializeField, Range(0f, 90f)] float headInnerAngle = 60f;

    [Header("Hit")]
    [SerializeField] string deathMessage = "투척 무기에 맞았습니다!";

    EThrowingMonsterState state = EThrowingMonsterState.Idle;
    PlayerController currentTarget;
    float stateElapsed;
    float idleCooldown;
    Vector2 lastWorldPosition;
    Vector2 platformVelocity;
    bool throwSpawned;
    bool loggedMissingPrefab;
    bool loggedMissingPlayers;
    bool loggedMissingHeads;
    Transform activeMarker;
    GameObject[] headObjects;
    GameObject activeHead;
    int currentOutwardIndex = -1;
    int currentSide = -1;
    int appliedLookIndex = -1;
    bool appliedAttacking;
    bool useLookIndexAnimator;

    Vector2 ThrowOrigin => throwPoint != null
        ? (Vector2)throwPoint.position
        : (Vector2)transform.position;

    bool ShouldLookAtTarget =>
        (state == EThrowingMonsterState.Aiming || state == EThrowingMonsterState.Throwing) &&
        IsValidTarget(currentTarget);

    void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (visualRoot == null)
        {
            Transform enemy = transform.Find("Enemy_4");
            if (enemy == null)
                enemy = transform.Find("Enemy_3");
            visualRoot = enemy != null
                ? enemy
                : (animator != null ? animator.transform : transform);
        }

        if (throwPoint == null)
            throwPoint = visualRoot != null ? visualRoot : transform;

        lastWorldPosition = transform.position;
        useLookIndexAnimator = HasAnimatorParameter(lookIndexName, AnimatorControllerParameterType.Int);
        if (!useLookIndexAnimator)
        {
            BindMissingHeads();
            CacheHeadObjects();
        }

        LookIdleLeft();
    }

    void LateUpdate()
    {
        if (activeMarker != null && currentTarget != null)
            activeMarker.position = currentTarget.transform.position + markerOffset;

        UpdateHeadLook();
    }

    void OnDisable()
    {
        SetAnimatorBool(attackBoolName, false);
        HideTargetMarker();
        LookIdleLeft();
    }

    void FixedUpdate()
    {
        if (inheritPlatformVelocity)
            UpdatePlatformVelocity();

        switch (state)
        {
            case EThrowingMonsterState.Idle:
                if (idleCooldown > 0f)
                {
                    idleCooldown -= Time.fixedDeltaTime;
                    break;
                }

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
                    ReturnToIdle();
                break;

            case EThrowingMonsterState.Recovering:
                ReturnToIdle();
                break;
        }
    }

    void BeginAim()
    {
        state = EThrowingMonsterState.Aiming;
        stateElapsed = 0f;
        throwSpawned = false;
        SetAnimatorBool(attackBoolName, false);
        SetAnimatorTrigger(aimTriggerName);
        ShowTargetMarker();
    }

    void BeginThrow()
    {
        state = EThrowingMonsterState.Throwing;
        stateElapsed = 0f;
        ApplyLookPose(Mathf.Max(appliedLookIndex, 0), true);
        SetAnimatorTrigger(throwTriggerName);
        SpawnProjectile();
    }

    void ReturnToIdle()
    {
        HideTargetMarker();
        state = EThrowingMonsterState.Idle;
        stateElapsed = 0f;
        idleCooldown = recoverDuration;
        currentTarget = null;
        SetAnimatorBool(attackBoolName, false);
        SetAnimatorTrigger(idleTriggerName);
        LookIdleLeft();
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

    void SetAnimatorInt(string parameterName, int value)
    {
        if (animator == null || animator.runtimeAnimatorController == null ||
            string.IsNullOrWhiteSpace(parameterName) ||
            !HasAnimatorParameter(parameterName, AnimatorControllerParameterType.Int))
        {
            return;
        }

        animator.SetInteger(parameterName, value);
    }

    bool HasAnimatorParameter(string parameterName, AnimatorControllerParameterType type)
    {
        if (animator == null || animator.runtimeAnimatorController == null ||
            string.IsNullOrWhiteSpace(parameterName))
        {
            return false;
        }

        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            AnimatorControllerParameter parameter = parameters[i];
            if (parameter.type == type && parameter.name == parameterName)
                return true;
        }

        return false;
    }

    void UpdateHeadLook()
    {
        if (state == EThrowingMonsterState.Throwing)
        {
            ApplyLookPose(Mathf.Max(appliedLookIndex, 0), true);
            return;
        }

        if (!ShouldLookAtTarget)
        {
            LookIdleLeft();
            return;
        }

        LookAtWorldPosition(currentTarget.transform.position);
    }

    void LookIdleLeft()
    {
        currentOutwardIndex = 0;
        currentSide = 0;
        ApplyLookPose(0, false);
    }

    void LookAtWorldPosition(Vector3 worldPosition)
    {
        Vector2 dir = (Vector2)worldPosition - ThrowOrigin;
        if (dir.sqrMagnitude < 0.0001f)
        {
            LookIdleLeft();
            return;
        }

        int side = PickSide(dir.x);
        int outward = PickOutwardIndex(ElevationFromHorizontal(dir));
        currentSide = side;
        currentOutwardIndex = outward;
        ApplyLookPose(LookIndexFrom(side, outward), false);
    }

    static int LookIndexFrom(int side, int outward)
    {
        outward = Mathf.Clamp(outward, 0, 2);
        if (side == 0)
            return outward;

        return 5 - outward;
    }

    void ApplyLookPose(int lookIndex, bool attacking)
    {
        lookIndex = Mathf.Clamp(lookIndex, 0, 5);
        if (appliedLookIndex == lookIndex && appliedAttacking == attacking)
            return;

        appliedLookIndex = lookIndex;
        appliedAttacking = attacking;

        if (useLookIndexAnimator)
        {
            SetAnimatorInt(lookIndexName, lookIndex);
            SetAnimatorBool(attackBoolName, attacking);
            return;
        }

        SetActiveHead(HeadForLookIndex(lookIndex));
    }

    GameObject HeadForLookIndex(int lookIndex)
    {
        int side = lookIndex <= 2 ? 0 : 1;
        int outward = lookIndex <= 2 ? lookIndex : 5 - lookIndex;
        return HeadFor(side, outward);
    }

    int PickSide(float dirX)
    {
        const float deadZone = 0.12f;
        if (currentSide >= 0 && Mathf.Abs(dirX) < deadZone)
            return currentSide;

        return dirX > 0f ? 1 : 0;
    }

    int PickOutwardIndex(float elevation)
    {
        float mid = Mathf.Min(headMidAngle, headInnerAngle);
        float inner = Mathf.Max(headMidAngle, headInnerAngle);
        const float hysteresis = 4f;

        if (currentOutwardIndex == 0)
            return elevation < mid + hysteresis ? 0 : (elevation < inner ? 1 : 2);
        if (currentOutwardIndex == 1)
            return elevation < mid - hysteresis ? 0 : (elevation < inner + hysteresis ? 1 : 2);
        if (currentOutwardIndex == 2)
            return elevation < mid ? 0 : (elevation < inner - hysteresis ? 1 : 2);

        if (elevation < mid)
            return 0;
        if (elevation < inner)
            return 1;
        return 2;
    }

    static float ElevationFromHorizontal(Vector2 dir)
    {
        return Mathf.Atan2(Mathf.Abs(dir.y), Mathf.Abs(dir.x)) * Mathf.Rad2Deg;
    }

    GameObject HeadFor(int side, int outward)
    {
        if (side == 1)
        {
            if (outward <= 0)
                return FirstAvailable(headRight17, headRight19, headRight20);
            if (outward == 1)
                return FirstAvailable(headRight19, headRight17, headRight20);
            return FirstAvailable(headRight20, headRight19, headRight17);
        }

        if (outward <= 0)
            return FirstAvailable(headLeft17, headLeft19, headLeft20);
        if (outward == 1)
            return FirstAvailable(headLeft19, headLeft17, headLeft20);
        return FirstAvailable(headLeft20, headLeft19, headLeft17);
    }

    static GameObject FirstAvailable(GameObject first, GameObject second, GameObject third, GameObject fourth = null)
    {
        if (first != null)
            return first;
        if (second != null)
            return second;
        if (third != null)
            return third;
        return fourth;
    }

    void SetActiveHead(GameObject head)
    {
        if (headObjects == null || headObjects.Length == 0)
            return;

        if (head != null && activeHead == head && head.activeSelf)
            return;

        for (int i = 0; i < headObjects.Length; i++)
        {
            GameObject candidate = headObjects[i];
            if (candidate == null)
                continue;

            bool shouldEnable = candidate == head;
            if (candidate.activeSelf != shouldEnable)
                candidate.SetActive(shouldEnable);
        }

        activeHead = head;
    }

    void BindMissingHeads()
    {
        if (visualRoot == null || HasAllHeads())
            return;

        var grouped = new Dictionary<int, List<SpriteRenderer>>();
        SpriteRenderer[] renderers = visualRoot.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];
            if (!TryParseHead(renderer, out int number, out bool? namedLeft))
                continue;

            if (!grouped.TryGetValue(number, out List<SpriteRenderer> list))
            {
                list = new List<SpriteRenderer>(2);
                grouped[number] = list;
            }

            list.Add(renderer);
            if (namedLeft == true)
                AssignNamedHead(number, renderer.gameObject);
        }

        AssignPairByPosition(17, grouped, ref headLeft17, ref headRight17);
        AssignPairByPosition(19, grouped, ref headLeft19, ref headRight19);
        AssignPairByPosition(20, grouped, ref headLeft20, ref headRight20);

        if (!HasAllHeads())
            LogMissingHeadsOnce();
    }

    bool HasAllHeads()
    {
        return headRight17 != null && headRight19 != null && headRight20 != null &&
               headLeft17 != null && headLeft19 != null && headLeft20 != null;
    }

    void AssignNamedHead(int number, GameObject head)
    {
        if (number == 17)
            headLeft17 = headLeft17 != null ? headLeft17 : head;
        else if (number == 19)
            headLeft19 = headLeft19 != null ? headLeft19 : head;
        else if (number == 20)
            headLeft20 = headLeft20 != null ? headLeft20 : head;
    }

    static void AssignPairByPosition(
        int number,
        Dictionary<int, List<SpriteRenderer>> grouped,
        ref GameObject left,
        ref GameObject right)
    {
        if (!grouped.TryGetValue(number, out List<SpriteRenderer> list) || list.Count == 0)
            return;

        list.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));

        if (left == null)
            left = list[0].gameObject;

        if (right == null)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].gameObject != left)
                {
                    right = list[i].gameObject;
                    break;
                }
            }

            if (right == null)
                right = left;
        }
    }

    static bool TryParseHead(SpriteRenderer renderer, out int number, out bool? namedLeft)
    {
        number = 0;
        namedLeft = null;

        string spriteName = renderer.sprite != null ? renderer.sprite.name : string.Empty;
        string objectName = renderer.gameObject.name;
        if (TryParseHeadName(objectName, out number, out namedLeft) ||
            TryParseHeadName(spriteName, out number, out namedLeft))
        {
            return true;
        }

        if (renderer.sprite == null)
            return false;

        float width = renderer.sprite.rect.width;
        if (IsNear(width, 835f))
        {
            number = 17;
            return true;
        }

        if (IsNear(width, 788f))
        {
            number = 19;
            return true;
        }

        if (IsNear(width, 672f))
        {
            number = 20;
            return true;
        }

        return false;
    }

    static bool TryParseHeadName(string name, out int number, out bool? namedLeft)
    {
        number = 0;
        namedLeft = null;
        if (string.IsNullOrEmpty(name))
            return false;

        if (ContainsLayerId(name, "17_1"))
        {
            number = 17;
            namedLeft = true;
            return true;
        }

        if (ContainsLayerId(name, "19_1"))
        {
            number = 19;
            namedLeft = true;
            return true;
        }

        if (ContainsLayerId(name, "20_1"))
        {
            number = 20;
            namedLeft = true;
            return true;
        }

        if (ContainsLayerId(name, "17"))
        {
            number = 17;
            return true;
        }

        if (ContainsLayerId(name, "19"))
        {
            number = 19;
            return true;
        }

        if (ContainsLayerId(name, "20"))
        {
            number = 20;
            return true;
        }

        return false;
    }

    static bool ContainsLayerId(string name, string id)
    {
        int index = name.IndexOf(id, System.StringComparison.Ordinal);
        if (index < 0)
            return false;

        int after = index + id.Length;
        if (after < name.Length && (char.IsDigit(name[after]) || name[after] == '_'))
            return false;

        return true;
    }

    static bool IsNear(float value, float target)
    {
        return Mathf.Abs(value - target) <= 24f;
    }

    void CacheHeadObjects()
    {
        headObjects = new[]
        {
            headLeft17,
            headLeft19,
            headLeft20,
            headRight20,
            headRight19,
            headRight17
        };
    }

    void LogMissingHeadsOnce()
    {
        if (loggedMissingHeads)
            return;

        loggedMissingHeads = true;
        Debug.LogWarning(
            "ThrowingMonster: 머리 레이어 17/19/20과 17_1/19_1/20_1을 모두 찾지 못했습니다. " +
            "Inspector의 Head Look 슬롯을 확인하세요.",
            this);
    }

    void OnValidate()
    {
        aimDuration = Mathf.Max(0f, aimDuration);
        projectileSpeed = Mathf.Max(0.1f, projectileSpeed);
        throwPoseDuration = Mathf.Max(0f, throwPoseDuration);
        recoverDuration = Mathf.Max(0f, recoverDuration);
        headMidAngle = Mathf.Clamp(headMidAngle, 0f, 90f);
        headInnerAngle = Mathf.Clamp(Mathf.Max(headInnerAngle, headMidAngle), 0f, 90f);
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
