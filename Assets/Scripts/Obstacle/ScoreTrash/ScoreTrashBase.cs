using UnityEditor.Rendering;
using UnityEngine;

public class ScoreTrashBase : MonoBehaviour
{
    [SerializeField] bool hasCollected;

    public SpriteRenderer spriteRenderer;
    public Sprite[] sprites;

    Rigidbody2D rb;

    private void Start()
    {
        int index = Random.Range(0,sprites.Length);
        spriteRenderer.sprite = sprites[index];
    }

    public void SwitchEnable(bool isEnable)
    {
        gameObject.SetActive(isEnable);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        PlayerController player = collision.GetComponent<PlayerController>();

        if (player == null)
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
