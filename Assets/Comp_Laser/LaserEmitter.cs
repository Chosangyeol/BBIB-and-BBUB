using System.Collections;
using UnityEngine;

public class LaserEmitter : MonoBehaviour
{
    [Header("Button Settings")]
    [Tooltip("기믹 동작에 필요한 양쪽 버튼들")]
    [SerializeField] private LaserButton leftButton;
    [SerializeField] private LaserButton rightButton;

    [Header("Gimmick Settings")]
    [Tooltip("레이저가 꺼진 후 유지되는 총 충전 시간 (초)")]
    [SerializeField] private float rechargeDuration = 10f;
    [Tooltip("파란색이 사라지고 노란색 경고등이 유지되는 시간 (초)")]
    [SerializeField] private float yellowWarningDuration = 1.5f;
    [Tooltip("노란색 경고 동안 불빛이 깜박이는 횟수")]
    [SerializeField] private int yellowBlinkCount = 3;

    [Header("Color Settings (Standard RGB)")]
    [Tooltip("버튼이 눌려 레이저가 꺼졌을 때 (시작: 파란색)")]
    [SerializeField] private Color blueColor = Color.blue;

    [Tooltip("파란색이 점차 어두워지며 소멸할 때의 색상")]
    [SerializeField] private Color fadeColor = new Color(0.05f, 0.05f, 0.15f, 1f);

    [Tooltip("발사 직전 경고 색상 (노란색)")]
    [SerializeField] private Color yellowColor = Color.yellow;

    [Header("HDR Color Settings")]
    [Tooltip("레이저 발사 및 상시 작동")]
    [ColorUsage(true, true)]
    [SerializeField] private Color redHDR = new Color(8f, 0f, 0f, 1f);

    [Header("Components")]
    [SerializeField] private SpriteRenderer emitterBodyRenderer;
    [SerializeField] private LineRenderer laserLineRenderer;
    [SerializeField] private Collider2D laserCollider;

    [Header("Sound")]
    [SerializeField] private AudioClip warningClip;
    [SerializeField] private AudioClip laserOffClip;
    [SerializeField] private AudioClip laserOnClip;

    private Coroutine rechargeCoroutine;
    private AudioSource audioSource;
    private bool isLaserOff = false;

    private void Awake()
    {
        if (emitterBodyRenderer == null)
            emitterBodyRenderer = GetComponent<SpriteRenderer>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        EnableLaser(true);
    }

    /// <summary>
    /// 버튼 상태 변화 시 호출
    /// </summary>
    public void OnButtonStateChanged(LaserButton button, bool isPressed)
    {
        bool isBothPressed = (leftButton != null && leftButton.IsPressed) &&
                             (rightButton != null && rightButton.IsPressed);

        if (isBothPressed && !isLaserOff)
        {
            if (rechargeCoroutine != null)
                StopCoroutine(rechargeCoroutine);

            rechargeCoroutine = StartCoroutine(TurnOffAndRechargeRoutine());
        }
    }

    private IEnumerator TurnOffAndRechargeRoutine()
    {
        isLaserOff = true;

        // 1. 레이저 끄기
        EnableLaser(false);
        if (laserOffClip != null)
            audioSource.PlayOneShot(laserOffClip);

        // 파란색 보간 시간 = 전체 충전 시간 - 노란색 경고 시간
        float bluePhaseDuration = Mathf.Max(0.1f, rechargeDuration - yellowWarningDuration);

        // 2. 파란빛이 점점 옅어지며 어두워지는 구간 (블루 페이드아웃)
        float timer = 0f;
        while (timer < bluePhaseDuration)
        {
            timer += Time.deltaTime;
            float progress = Mathf.Clamp01(timer / bluePhaseDuration);

            if (emitterBodyRenderer != null)
                emitterBodyRenderer.color = Color.Lerp(blueColor, fadeColor, progress);

            yield return null;
        }

        // 3. 발사 직전 노란색 점멸 경고
        if (warningClip != null)
            audioSource.PlayOneShot(warningClip);

        float blinkInterval = yellowWarningDuration / (yellowBlinkCount * 2f);
        for (int i = 0; i < yellowBlinkCount; i++)
        {
            if (emitterBodyRenderer != null)
                emitterBodyRenderer.color = yellowColor; // 켜짐
            yield return new WaitForSeconds(blinkInterval);

            if (emitterBodyRenderer != null)
                emitterBodyRenderer.color = fadeColor;   // 꺼짐
            yield return new WaitForSeconds(blinkInterval);
        }

        // 4. 레이저 재발사
        EnableLaser(true);
        if (laserOnClip != null)
            audioSource.PlayOneShot(laserOnClip);

        isLaserOff = false;
        rechargeCoroutine = null;
    }

    private void EnableLaser(bool enable)
    {
        if (laserLineRenderer != null)
        {
            laserLineRenderer.enabled = enable;
            laserLineRenderer.startColor = redHDR;
            laserLineRenderer.endColor = redHDR;
        }

        if (laserCollider != null)
            laserCollider.enabled = enable;

        if (emitterBodyRenderer != null)
            emitterBodyRenderer.color = enable ? redHDR : blueColor;
    }

        private void OnTriggerEnter2D(Collider2D collision)
    {
        // 1. 레이저가 꺼진 상태면 무시
        if (isLaserOff) return;

        // 2. 부딪힌 대상 또는 그 부모에게서 PlayerController 탐색 (Tag 미사용)
        PlayerController player = collision.GetComponentInParent<PlayerController>();
        if (player == null) return;

        // 3. 사망 처리 호출
        if (CanvasIngame.Instance != null)
        {
            CanvasIngame.Instance.Death("레이저에 지져졌습니다!");
        }
    }
}

