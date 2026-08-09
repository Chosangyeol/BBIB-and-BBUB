using System.Collections.Generic;
using UnityEngine;

public enum ESleepingMonsterState
{
    Sleeping,
    Inhaling,
    Biting,
    Recovering
}

[RequireComponent(typeof(Collider2D))]
public class SleepingMonster : MonoBehaviour
{
    [Header("References")]
    [Tooltip("입 위치와 정면 방향을 나타냅니다. Transform의 오른쪽 방향이 몬스터 정면입니다.")]
    [SerializeField] Transform mouthPoint;
    [SerializeField] Animator animator;
    [SerializeField] SpriteRenderer spriteRenderer;

    [Header("Debug State Colors")]
    [SerializeField] bool useDebugStateColor = true;
    [SerializeField] Color sleepingColor = Color.blue;
    [SerializeField] Color inhalingColor = Color.yellow;
    [SerializeField] Color bitingColor = Color.red;
    [SerializeField] Color recoveringColor = Color.gray;

    [Header("Target")]
    [SerializeField] LayerMask playerLayer = ~0;
    [SerializeField, Min(0.1f)] float wakeRadius = 4f;

    [Header("Inhale")]
    [SerializeField, Min(0.1f)] float inhaleRadius = 6f;
    [SerializeField, Range(1f, 360f)] float inhaleAngle = 100f;
    [Tooltip("플레이어가 반대 방향으로 움직여 탈출할 수 있도록 PlayerController의 Thrust보다 낮게 시작하는 것을 권장합니다.")]
    [SerializeField, Min(0f)] float inhaleForce = 25f;
    [SerializeField, Min(0f)] float inhaleDuration = 3f;
    [SerializeField] bool useDistanceFalloff = true;

    [Header("Sound")]
    [SerializeField] AudioClip inhaleClip;

    [Header("Bite")]
    [SerializeField, Min(0.1f)] float biteRadius = 1.2f;
    [SerializeField, Range(1f, 360f)] float biteAngle = 120f;
    [SerializeField, Min(0f)] float biteDuration = 0.35f;
    [Tooltip("활성화하면 Animation Event가 호출되는 프레임에만 물기 판정을 실행합니다.")]
    [SerializeField] bool useAnimationEventForBite = true;
    [SerializeField] string deathMessage = "몬스터에게 물렸습니다!";

    [Header("Recover")]
    [SerializeField, Min(0f)] float recoverDuration = 2f;

    [Header("Animation Triggers")]
    [SerializeField] string wakeTriggerName = "Wake";
    [SerializeField] string inhaleTriggerName = "Inhale";
    [SerializeField] string biteTriggerName = "Bite";
    [SerializeField] string sleepTriggerName = "Sleep";

    readonly Collider2D[] hitBuffer = new Collider2D[32];
    readonly HashSet<Rigidbody2D> processedBodies = new();

    ContactFilter2D playerFilter;
    ESleepingMonsterState state = ESleepingMonsterState.Sleeping;
    float stateElapsed;
    bool playerWasBitten;
    public AudioSource inhaleSfx;
    public AudioSource inhaleBoostSfx;

    public ESleepingMonsterState State => state;

    Vector2 MouthPosition => mouthPoint != null
        ? mouthPoint.position
        : transform.position;

    Vector2 Forward => mouthPoint != null
        ? mouthPoint.right
        : transform.right;

    void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        inhaleSfx = GetComponent<AudioSource>();
        if (inhaleSfx == null)
            inhaleSfx = gameObject.AddComponent<AudioSource>();

        inhaleSfx.playOnAwake = false;
        inhaleSfx.loop = true;
        inhaleSfx.spatialBlend = 0f;

        if (inhaleBoostSfx == null)
            inhaleBoostSfx = gameObject.AddComponent<AudioSource>();

        inhaleBoostSfx.playOnAwake = false;
        inhaleBoostSfx.loop = true;
        inhaleBoostSfx.spatialBlend = 0f;
        inhaleBoostSfx.volume = 0.5f;

        playerFilter = new ContactFilter2D();
        playerFilter.SetLayerMask(playerLayer);
        playerFilter.useTriggers = true;

        ApplyDebugStateColor();
    }

    void FixedUpdate()
    {
        switch (state)
        {
            case ESleepingMonsterState.Sleeping:
                CheckWakeRange();
                break;

            case ESleepingMonsterState.Inhaling:
                ApplyInhaleForce();
                AdvanceStateTimer(inhaleDuration, BeginBite);
                break;

            case ESleepingMonsterState.Biting:
                if (!useAnimationEventForBite)
                    CheckBiteTargets();

                AdvanceStateTimer(biteDuration, BeginRecover);
                break;

            case ESleepingMonsterState.Recovering:
                AdvanceStateTimer(recoverDuration, ReturnToSleep);
                break;
        }
    }

    void CheckWakeRange()
    {
        int hitCount = OverlapPlayers(transform.position, wakeRadius);
        for (int i = 0; i < hitCount; i++)
        {
            if (GetPlayer(hitBuffer[i]) != null)
            {
                BeginInhale();
                return;
            }
        }
    }

    void ApplyInhaleForce()
    {
        Vector2 mouth = MouthPosition;
        int hitCount = OverlapPlayers(mouth, inhaleRadius);
        processedBodies.Clear();

        for (int i = 0; i < hitCount; i++)
        {
            PlayerController player = GetPlayer(hitBuffer[i]);
            if (player == null)
                continue;

            Rigidbody2D body = player.Body;
            if (body == null || !processedBodies.Add(body))
                continue;

            Vector2 toMouth = mouth - body.worldCenterOfMass;
            float distance = toMouth.magnitude;
            if (distance <= 0.01f || !IsInsideFrontArc(body.worldCenterOfMass, inhaleAngle))
                continue;

            float forceMultiplier = 1f;
            if (useDistanceFalloff)
                forceMultiplier = 1f - Mathf.Clamp01(distance / inhaleRadius);

            body.AddForce(
                toMouth.normalized * inhaleForce * forceMultiplier,
                ForceMode2D.Force
            );
        }
    }

    void CheckBiteTargets()
    {
        if (playerWasBitten)
            return;

        int hitCount = OverlapPlayers(MouthPosition, biteRadius);
        for (int i = 0; i < hitCount; i++)
        {
            PlayerController player = GetPlayer(hitBuffer[i]);
            if (player == null || !IsInsideFrontArc(player.Body.worldCenterOfMass, biteAngle))
                continue;

            playerWasBitten = true;

            if (CanvasIngame.Instance != null)
                CanvasIngame.Instance.Death(deathMessage);
            else
                Debug.LogWarning("SleepingMonster: CanvasIngame이 없어 게임오버를 표시할 수 없습니다.", this);

            return;
        }
    }

    /// <summary>
    /// Bite 애니메이션의 실제 공격 프레임에서 Animation Event로 호출합니다.
    /// </summary>
    public void AnimationEvent_Bite()
    {
        if (!useAnimationEventForBite || state != ESleepingMonsterState.Biting)
            return;

        CheckBiteTargets();
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (state == ESleepingMonsterState.Sleeping && GetPlayer(collision) != null)
            BeginInhale();
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (state == ESleepingMonsterState.Sleeping && GetPlayer(collision.collider) != null)
            BeginInhale();
    }

    void BeginInhale()
    {
        if (state != ESleepingMonsterState.Sleeping)
            return;

        state = ESleepingMonsterState.Inhaling;
        stateElapsed = 0f;
        playerWasBitten = false;
        ApplyDebugStateColor();
        SetAnimatorTrigger(wakeTriggerName);
        SetAnimatorTrigger(inhaleTriggerName);
        PlayInhaleSound();
    }

    void BeginBite()
    {
        StopInhaleSound();
        state = ESleepingMonsterState.Biting;
        stateElapsed = 0f;
        ApplyDebugStateColor();
        SetAnimatorTrigger(biteTriggerName);
    }

    void BeginRecover()
    {
        state = ESleepingMonsterState.Recovering;
        stateElapsed = 0f;
        ApplyDebugStateColor();
    }

    void ReturnToSleep()
    {
        state = ESleepingMonsterState.Sleeping;
        stateElapsed = 0f;
        playerWasBitten = false;
        ApplyDebugStateColor();
        SetAnimatorTrigger(sleepTriggerName);
    }

    void PlayInhaleSound()
    {
        if (inhaleSfx == null || inhaleClip == null)
            return;

        inhaleSfx.clip = inhaleClip;
        inhaleBoostSfx.clip = inhaleClip;
        inhaleSfx.Play();
        inhaleBoostSfx.Play();
    }

    void StopInhaleSound()
    {
        if (inhaleSfx != null && inhaleSfx.isPlaying)
            inhaleSfx.Stop();
        if (inhaleBoostSfx != null && inhaleBoostSfx.isPlaying)
            inhaleBoostSfx.Stop();
    }

    void OnDisable()
    {
        StopInhaleSound();
    }

    void AdvanceStateTimer(float duration, System.Action onComplete)
    {
        stateElapsed += Time.fixedDeltaTime;
        if (stateElapsed < duration)
            return;

        onComplete?.Invoke();
    }

    int OverlapPlayers(Vector2 center, float radius)
    {
        return Physics2D.OverlapCircle(center, radius, playerFilter, hitBuffer);
    }

    bool IsInsideFrontArc(Vector2 targetPosition, float angle)
    {
        Vector2 direction = targetPosition - MouthPosition;
        if (direction.sqrMagnitude <= 0.0001f || angle >= 359.9f)
            return true;

        float minimumDot = Mathf.Cos(angle * 0.5f * Mathf.Deg2Rad);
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
            ESleepingMonsterState.Sleeping => sleepingColor,
            ESleepingMonsterState.Inhaling => inhalingColor,
            ESleepingMonsterState.Biting => bitingColor,
            ESleepingMonsterState.Recovering => recoveringColor,
            _ => Color.white
        };
    }

    void Reset()
    {
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        mouthPoint = transform;
    }

    void OnValidate()
    {
        wakeRadius = Mathf.Max(0.1f, wakeRadius);
        inhaleRadius = Mathf.Max(0.1f, inhaleRadius);
        inhaleForce = Mathf.Max(0f, inhaleForce);
        inhaleDuration = Mathf.Max(0f, inhaleDuration);
        biteRadius = Mathf.Max(0.1f, biteRadius);
        biteDuration = Mathf.Max(0f, biteDuration);
        recoverDuration = Mathf.Max(0f, recoverDuration);
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.45f);
        Gizmos.DrawWireSphere(transform.position, wakeRadius);

        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.55f);
        Gizmos.DrawWireSphere(MouthPosition, inhaleRadius);

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.7f);
        Gizmos.DrawWireSphere(MouthPosition, biteRadius);

        Vector2 forward = Forward.normalized;
        DrawArcEdge(forward, inhaleAngle, inhaleRadius);
    }

    void DrawArcEdge(Vector2 forward, float angle, float radius)
    {
        float halfAngle = angle * 0.5f;
        Vector2 left = Quaternion.Euler(0f, 0f, halfAngle) * forward;
        Vector2 right = Quaternion.Euler(0f, 0f, -halfAngle) * forward;
        Gizmos.DrawLine(MouthPosition, MouthPosition + left * radius);
        Gizmos.DrawLine(MouthPosition, MouthPosition + right * radius);
    }
#endif
}
