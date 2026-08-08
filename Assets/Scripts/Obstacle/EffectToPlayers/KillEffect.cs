using Unity.VisualScripting;
using UnityEngine;

public class KillEffect : MonoBehaviour, IEffectToPlayer
{
    [SerializeField] float speed;
    [SerializeField] Vector2 offset;
    

    void MoveMonster(Vector3 targetPosition, float speed)
    {
        this.gameObject.transform.localPosition = Vector3.MoveTowards
            (
                this.gameObject.transform.localPosition,
                targetPosition,
                speed * Time.deltaTime
            );
    }

    public void OnEnter(PlayerController player)
    {
        Debug.Log("사망");
        CanvasIngame.Instance.Death("그러니까 잠자는 괴물은 건들면 안되죠...");
    }

    public void OnExit(PlayerController player)
    {

    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        PlayerController player = collision.GetComponent<PlayerController>();

        if (player == null) return;

        OnEnter(player);
    }
}
