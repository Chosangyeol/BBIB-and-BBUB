using UnityEngine;
using UnityEngine.Serialization;

public class ScoreTrashBase : MonoBehaviour
{
    [SerializeField] bool hasCollected;
    [SerializeField] EPlayerInteractionTarget interactionTarget = EPlayerInteractionTarget.Both;

    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] Sprite trashSprite;
    [FormerlySerializedAs("sprites")]
    [SerializeField, HideInInspector] Sprite[] legacySprites;

    private void Start()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer == null)
            return;

        if (trashSprite != null)
        {
            spriteRenderer.sprite = trashSprite;
        }
        else if (legacySprites != null && legacySprites.Length > 0)
        {
            // 기존 프리팹은 랜덤 선택하지 않고 첫 번째 Sprite를 고정 사용한다.
            spriteRenderer.sprite = legacySprites[0];
        }
    }

    public void SwitchEnable(bool isEnable)
    {
        if (isEnable)
            hasCollected = false;

        gameObject.SetActive(isEnable);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        PlayerController player = collision.GetComponentInParent<PlayerController>();

        if (player == null || !interactionTarget.Allows(player.Id))
            return;

        if (hasCollected)
            return;

        if (TrashManager.Instance == null)
        {
            Debug.LogWarning("TrashManager가 씬에 없습니다.");
            return;
        }

        Debug.Log($"{player.name} : {this.gameObject.name} 수집");
        hasCollected = true;
        TrashManager.Instance.CollectTrash(this);
        Debug.Log($"{TrashManager.Instance.RemainTrashCount()}개 남음");
        this.gameObject.SetActive(false);
    }
}
