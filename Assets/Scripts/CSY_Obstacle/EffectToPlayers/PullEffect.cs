using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PullEffect : MonoBehaviour
{
    [SerializeField, Min(0.1f)]
    float pullInterval = 5f;

    [SerializeField, Min(0f)]
    float pullRadius = 6f;

    [Tooltip("자기장 펄스 직후 만들 중심 방향의 목표 속도")]
    [SerializeField, Min(0f)]
    float pullPower = 5f;

    [Header("Target")]
    [SerializeField]
    LayerMask pullTargetLayer;

    [SerializeField]
    bool useDistanceFallOff = true;

    [Tooltip("Is Trigger가 켜진 콜라이더도 당기기 대상으로 감지합니다.")]
    [SerializeField]
    bool includeTriggerColliders = true;

    public SpriteRenderer targetSpritRender;
    public Sprite[] sprites;

    readonly Collider2D[] hitBuffer = new Collider2D[64];

    readonly HashSet<Rigidbody2D> processedBodies = new();

    ContactFilter2D contactFilter;
    Coroutine pullRoutine;

    private void Awake()
    {
        contactFilter = new ContactFilter2D();
        contactFilter.SetLayerMask(pullTargetLayer);
        contactFilter.useTriggers = includeTriggerColliders;
    }

    void OnEnable()
    {
        pullRoutine = StartCoroutine(PullRoutine());
    }

    void OnDisable()
    {
        if (pullRoutine != null)
        {
            StopCoroutine(pullRoutine);
            pullRoutine = null;
        }
    }

    IEnumerator PullRoutine()
    {
        var wait = new WaitForSeconds(pullInterval);

        while (true)
        {
            yield return wait;
            PullTargets();
        }
    }

    void PullTargets()
    {
        Vector2 center = transform.position;

        int hitCount = Physics2D.OverlapCircle(
            center,
            pullRadius,
            contactFilter,
            hitBuffer
        );

        processedBodies.Clear();

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = hitBuffer[i];

            PullableObject pullable =
                hit.GetComponentInParent<PullableObject>();

            if (pullable == null)
                continue;

            Rigidbody2D body = pullable.Body;

            if (body == null
                || body == GetComponent<Rigidbody2D>()
                || !processedBodies.Add(body))
            {
                continue;
            }

            Vector2 toCenter =
                center - body.worldCenterOfMass;

            float distance = toCenter.magnitude;

            if (distance < 0.01f)
                continue;

            Vector2 direction = toCenter / distance;
            float targetInwardSpeed = pullPower * pullable.PullMultiplier;

            if (useDistanceFallOff)
            {
                float distanceRatio =
                    Mathf.Clamp01(distance / pullRadius);

                targetInwardSpeed *= 1f - distanceRatio;
            }

            // 중심 방향 속도가 목표치보다 낮을 때만 부족한 만큼 보정한다.
            // 바깥으로 이동 중이면 currentInwardSpeed가 음수가 되어
            // 그 속도를 상쇄할 만큼 더 강한 펄스가 적용된다.
            float currentInwardSpeed =
                Vector2.Dot(body.linearVelocity, direction);

            float requiredVelocityChange =
                targetInwardSpeed - currentInwardSpeed;

            if (requiredVelocityChange <= 0f)
                continue;

            body.AddForce(
                direction * requiredVelocityChange * body.mass,
                ForceMode2D.Impulse
            );
        }

        StartCoroutine(OnPullPulse());
    }

    IEnumerator OnPullPulse()
    {
        // 추후 자기장 이펙트, 사운드,
        // 화면 흔들림 등을 실행할 위치

        targetSpritRender.sprite = sprites[1];
        yield return new WaitForSeconds(0.5f);
        targetSpritRender.sprite = sprites[0];
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color =
            new Color(0.2f, 0.7f, 1f, 0.5f);

        Gizmos.DrawWireSphere(
            transform.position,
            pullRadius
        );
    }
#endif
}
