using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public enum EPlayerInteractionTarget
{
    Player1,
    Player2,
    Both
}

public static class PlayerInteractionTargetExtensions
{
    public static bool Allows(this EPlayerInteractionTarget target, PlayerId playerId)
    {
        return target == EPlayerInteractionTarget.Both ||
               target == EPlayerInteractionTarget.Player1 && playerId == PlayerId.Player1 ||
               target == EPlayerInteractionTarget.Player2 && playerId == PlayerId.Player2;
    }
}

public enum EButtonType
{
    Hold,
    Once
}

public class ButtonInteract : MonoBehaviour
{
    [SerializeField] EButtonType buttonType;
    [SerializeField] EPlayerInteractionTarget interactionTarget = EPlayerInteractionTarget.Both;
    [FormerlySerializedAs("CanInteract")]
    [SerializeField] bool canInteract = true;
    [SerializeField] Door targetDoor;
    [SerializeField] SpriteRenderer spriteRender;
    [Tooltip("Player1, Player2, Both 순서로 Sprite를 지정합니다.")]
    [SerializeField] Sprite[] interactionSprites = new Sprite[3];
    [Header("Sound")]
    [SerializeField] AudioClip clickClip;

    readonly Dictionary<PlayerController, int> pressingPlayers = new();
    AudioSource clickSfx;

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

    void ApplyInteractionTargetVisual()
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

        if (targetDoor != null)
            targetDoor.SetInteractionTargetVisual(interactionTarget);
    }

    void OnValidate()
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

        Debug.Log($"{targetDoor} : 문 열림");
        if (spriteRender != null)
            spriteRender.color = Color.red;

        if (targetDoor != null)
            targetDoor.PressButton(this);

        if (clickClip != null)
            clickSfx.PlayOneShot(clickClip);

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

        Debug.Log($"{targetDoor} : 문 닫힘");
        if (spriteRender != null)
            spriteRender.color = Color.white;

        if (targetDoor != null)
            targetDoor.ReleaseButton(this);
    }

    void OnDisable()
    {
        pressingPlayers.Clear();

        if (buttonType == EButtonType.Hold && targetDoor != null)
            targetDoor.ReleaseButton(this);
    }
}
