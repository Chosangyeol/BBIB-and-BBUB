using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public enum EButtonType
{
    Hold,
    Once
}

public class ButtonInteract : MonoBehaviour
{
    [SerializeField] EButtonType buttonType;
    [FormerlySerializedAs("CanInteract")]
    [SerializeField] bool canInteract = true;
    [SerializeField] Door targetDoor;
    [SerializeField] SpriteRenderer spriteRender;

    readonly HashSet<Collider2D> pressingColliders = new();

    private void Awake()
    {
        spriteRender = GetComponent<SpriteRenderer>();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!canInteract || !pressingColliders.Add(collision))
            return;

        if (pressingColliders.Count > 1)
            return;

        PlayerController player = collision.GetComponent<PlayerController>();

        if (player == null) return;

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
        pressingColliders.Remove(collision);

        if (buttonType != EButtonType.Hold || pressingColliders.Count > 0)
            return;

        PlayerController player = collision.GetComponent<PlayerController>();

        if (player == null) return;

        Debug.Log($"{targetDoor} : 문 닫힘");
        if (spriteRender != null)
            spriteRender.color = Color.white;

        if (targetDoor != null)
            targetDoor.CloseDoor();
    }
}
