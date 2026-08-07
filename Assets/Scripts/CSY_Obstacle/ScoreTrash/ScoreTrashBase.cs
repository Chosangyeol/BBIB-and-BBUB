using UnityEngine;

public class ScoreTrashBase : MonoBehaviour
{
    [SerializeField] bool hasCollected;

    Rigidbody2D rb;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        PlayerController player = collision.GetComponent<PlayerController>();

        if (player == null)
            return;

        if (hasCollected)
            return;

        Debug.Log($"{player.name} : {this.gameObject.name} 수집");
        hasCollected = true;
        Debug.Log($"{TrashManager.Instance.RemainTrashCount()}개 남음");
        this.gameObject.SetActive(false);
    }
}
