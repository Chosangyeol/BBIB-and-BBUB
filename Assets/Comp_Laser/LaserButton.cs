using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class LaserButton : MonoBehaviour
{
    [SerializeField] private EButtonType buttonType = EButtonType.Hold;
    [SerializeField] private EPlayerInteractionTarget interactionTarget = EPlayerInteractionTarget.Both;
    [SerializeField] private bool canInteract = true;

    [Header("Target Laser Emitter")]
    [Tooltip("이 버튼과 연결된 레이저 발사기 스크립트")]
    [SerializeField] private LaserEmitter targetLaserEmitter;

    [Header("Visual & Sound")]
    [SerializeField] private SpriteRenderer spriteRender;
    [Tooltip("Player1, Player2, Both 순서로 Sprite를 지정합니다.")]
    [SerializeField] private Sprite[] interactionSprites = new Sprite[3];
    [SerializeField] private AudioClip clickClip;

    private readonly Dictionary<PlayerController, int> pressingPlayers = new();
    private AudioSource clickSfx;

    // 현재 버튼이 눌려있는 상태인지 여부
    public bool IsPressed => pressingPlayers.Count > 0;

    private void Awake()
    {
        if (spriteRender == null)
            spriteRender = GetComponentInChildren<SpriteRenderer>();

        clickSfx = GetComponent<AudioSource>();
        if (clickSfx == null)
            clickSfx = gameObject.AddComponent<AudioSource>();

        clickSfx.playOnAwake = false;
        clickSfx.spatialBlend = 0f;

        ApplyInteractionTargetVisual();
    }

    private void ApplyInteractionTargetVisual()
    {
        int spriteIndex = (int)interactionTarget;

        if (spriteRender != null &&
            interactionSprites != null &&
            spriteIndex >= 0 &&
            spriteIndex < interactionSprites.Length &&
            interactionSprites[spriteIndex] != null)
        {
            spriteRender.sprite = interactionSprites[spriteIndex];
        }
    }

    private void OnValidate()
    {
        if (spriteRender == null)
            spriteRender = GetComponentInChildren<SpriteRenderer>();

        ApplyInteractionTargetVisual();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!canInteract)
            return;

        PlayerController player = collision.GetComponentInParent<PlayerController>();
        if (player == null || !interactionTarget.Allows(player.Id))
            return;

        pressingPlayers.TryGetValue(player, out int colliderCount);
        pressingPlayers[player] = colliderCount + 1;

        if (colliderCount > 0 || pressingPlayers.Count > 1)
            return;

        // 버튼 눌림 시각적 처리 (빨간색 변경)
        if (spriteRender != null)
            spriteRender.color = Color.red;

        if (clickClip != null)
            clickSfx.PlayOneShot(clickClip);

        // 레이저 발사기에 버튼 눌림 신호 전달
        if (targetLaserEmitter != null)
            targetLaserEmitter.OnButtonStateChanged(this, true);

        if (buttonType == EButtonType.Once)
            canInteract = false;
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        PlayerController player = collision.GetComponentInParent<PlayerController>();
        if (player == null || !pressingPlayers.TryGetValue(player, out int colliderCount))
            return;

        colliderCount--;
        if (colliderCount > 0)
        {
            pressingPlayers[player] = colliderCount;
            return;
        }

        pressingPlayers.Remove(player);

        if (buttonType != EButtonType.Hold || pressingPlayers.Count > 0)
            return;

        // 버튼 떼어짐 시각적 처리 (원래 색상 복구)
        if (spriteRender != null)
            spriteRender.color = Color.white;

        // 레이저 발사기에 버튼 떼어짐 신호 전달
        if (targetLaserEmitter != null)
            targetLaserEmitter.OnButtonStateChanged(this, false);
    }

    private void OnDisable()
    {
        pressingPlayers.Clear();

        if (buttonType == EButtonType.Hold && targetLaserEmitter != null)
            targetLaserEmitter.OnButtonStateChanged(this, false);
    }
}