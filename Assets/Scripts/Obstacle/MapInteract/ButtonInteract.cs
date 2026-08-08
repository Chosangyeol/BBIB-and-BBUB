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

    readonly Dictionary<PlayerController, int> pressingPlayers = new();

    private void Awake()
    {
        spriteRender = GetComponent<SpriteRenderer>();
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
            targetDoor.OpenDoor();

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
            targetDoor.CloseDoor();
    }
}
