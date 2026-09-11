using UnityEngine;
using System.Collections.Generic;
using System.Collections;

public class LaserManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private SpriteRenderer warningSpriteRenderer;
    [SerializeField] private GameObject activeLaserObject; // 진짜 레이저 오브젝트 (KillEffect와 BoxCollider2D가 붙어 있는 오브젝트)
    [SerializeField] private List<Transform> players = new List<Transform>();

    [Header("Arc Settings")]
    [SerializeField] private float arcRadius = 5f;
    [SerializeField] private float arcAngleRange = 90f;

    [Header("Timing & Settings")]
    [SerializeField] private float warningDuration = 3.0f;
    [SerializeField] private float laserActiveDuration = 1.0f;

    private bool isGameActive = true;
    private bool isFiring = false;
    private BoxCollider2D laserCollider;

    void Start()
    {
        if (mainCamera == null)
            mainCamera = Camera.main;

        if (warningSpriteRenderer != null)
            warningSpriteRenderer.gameObject.SetActive(false);

        if (activeLaserObject != null)
        {
            activeLaserObject.SetActive(false);
            laserCollider = activeLaserObject.GetComponent<BoxCollider2D>();
        }

        InvokeRepeating(nameof(TriggerLaserSequence), 5f, 10f);
    }

    public void TriggerLaserSequence()
    {
        if (!isGameActive || isFiring || players.Count < 2) return;
        StartCoroutine(LaserSequenceRoutine());
    }

    private IEnumerator LaserSequenceRoutine()
    {
        isFiring = true;

        Vector2 startPos = GetRandomPointOnArc();
        Transform targetPlayer = players[Random.Range(0, players.Count)];

        if (targetPlayer == null)
        {
            isFiring = false;
            yield break;
        }

        Vector2 lockedTargetPos = targetPlayer.position;

        // 1. 예고 스프라이트 켜기
        if (warningSpriteRenderer != null)
        {
            warningSpriteRenderer.gameObject.SetActive(true);
            UpdateSpriteTransform(warningSpriteRenderer.transform, startPos, lockedTargetPos);
        }

        float timer = 0f;
        while (timer < warningDuration)
        {
            if (!isGameActive) yield break;
            timer += Time.deltaTime;
            yield return null;
        }

        if (warningSpriteRenderer != null)
            warningSpriteRenderer.gameObject.SetActive(false);

        // 2. 진짜 레이저 발사 (KillEffect와 Collider가 포함된 오브젝트 활성화)
        yield return StartCoroutine(FireActualLaser(startPos, lockedTargetPos));

        isFiring = false;
    }

    private IEnumerator FireActualLaser(Vector2 startPos, Vector2 targetPos)
    {
        if (activeLaserObject == null) yield break;

        // 위치 및 스케일 먼저 조절 후 활성화
        UpdateSpriteTransform(activeLaserObject.transform, startPos, targetPos);
        activeLaserObject.SetActive(true); // 이 순간 KillEffect의 OnTriggerEnter2D 판정이 활성화됨

        // 진짜 레이저 유지 시간 동안 대기 (플레이어가 닿으면 KillEffect가 작동하여 Death 호출)[cite: 4]
        float activeTimer = 0f;
        while (activeTimer < laserActiveDuration)
        {
            if (!isGameActive) yield break;
            activeTimer += Time.deltaTime;
            yield return null;
        }

        activeLaserObject.SetActive(false);
    }

    private void UpdateSpriteTransform(Transform targetTransform, Vector2 startPos, Vector2 endPos)
    {
        Vector2 centerPos = (startPos + endPos) / 2f;
        targetTransform.position = new Vector3(centerPos.x, centerPos.y, 0f);

        Vector2 direction = endPos - startPos;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        targetTransform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private Vector2 GetRandomPointOnArc()
    {
        Vector3 camPos = mainCamera.transform.position;
        float randomAngle = Random.Range(-arcAngleRange / 2f, arcAngleRange / 2f) * Mathf.Deg2Rad;
        float x = camPos.x + Mathf.Sin(randomAngle) * arcRadius;
        float y = camPos.y + Mathf.Cos(randomAngle) * arcRadius;
        return new Vector2(x, y);
    }

    public void StopLaserSystem()
    {
        isGameActive = false;
        CancelInvoke(nameof(TriggerLaserSequence));
        if (warningSpriteRenderer) warningSpriteRenderer.gameObject.SetActive(false);
        if (activeLaserObject) activeLaserObject.SetActive(false);
    }

    public void OnEnter(PlayerController player)
    {
        Debug.Log("사망");
        CanvasIngame.Instance.Death("의문의 광선에게 파괴 되었습니다!");
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        PlayerController player = collision.GetComponent<PlayerController>();

        if (player == null) return;

        OnEnter(player);
    }
}