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
    [Tooltip("고정 Sprite가 없을 때 Sprite 목록에서 무작위로 선택합니다.")]
    [SerializeField] bool randomizeSpriteFromList;

    private void Start()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer == null)
            return;

        Sprite selectedSprite = trashSprite;
        if (selectedSprite == null && legacySprites != null && legacySprites.Length > 0)
        {
            int startIndex = randomizeSpriteFromList
                ? Random.Range(0, legacySprites.Length)
                : 0;

            // 목록 중 일부가 비어 있어도 다음 유효한 Sprite를 사용한다.
            for (int offset = 0; offset < legacySprites.Length; offset++)
            {
                int index = (startIndex + offset) % legacySprites.Length;
                if (legacySprites[index] == null)
                    continue;

                selectedSprite = legacySprites[index];
                break;
            }
        }

        if (selectedSprite != null)
            spriteRenderer.sprite = selectedSprite;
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
