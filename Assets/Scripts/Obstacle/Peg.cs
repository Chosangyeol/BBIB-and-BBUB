using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 밧줄이 감길 수 있는 Peg.
/// 충돌/감기 판정은 Collider2D + Physics2D 레이캐스트로 수행한다.
/// </summary>
[DisallowMultipleComponent]
public class Peg : MonoBehaviour
{
    [Tooltip("시작 시 이 Peg에 감을 바퀴 수. 0이면 시작 감김 없음.")]
    [FormerlySerializedAs("wrapOnStart")]
    [SerializeField, Min(0)] int wrapTurnsOnStart;

    [Tooltip("No(체크 해제): 시계방향 / Yes(체크): 반시계방향")]
    [SerializeField] bool wrapCounterClockwise;

    [Tooltip("비우면 PolygonCollider2D → 기타 Collider2D 순으로 자동 탐색")]
    [SerializeField] Collider2D pegCollider;

    /// <summary>시작 시 감김 바퀴 수 (0이면 감지 않음).</summary>
    public int WrapTurnsOnStart => Mathf.Max(0, wrapTurnsOnStart);

    /// <summary>시작 시 한 바퀴 이상 감는 Peg인지.</summary>
    public bool WrapOnStart => WrapTurnsOnStart > 0;

    /// <summary>true면 반시계, false면 시계방향.</summary>
    public bool WrapCounterClockwise => wrapCounterClockwise;

    public Vector2 Center => Collider != null ? (Vector2)Collider.bounds.center : (Vector2)transform.position;

    public Collider2D Collider
    {
        get
        {
            if (pegCollider == null)
                pegCollider = GetComponent<PolygonCollider2D>();
            if (pegCollider == null)
                pegCollider = GetComponent<Collider2D>();
            return pegCollider;
        }
    }

    public void SetWrapTurnsOnStart(int turns) => wrapTurnsOnStart = Mathf.Max(0, turns);

    public void SetWrapCounterClockwise(bool counterClockwise) => wrapCounterClockwise = counterClockwise;

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        Collider2D col = Collider;
        if (col == null)
            return;

        Gizmos.color = WrapOnStart ? new Color(1f, 0.7f, 0.2f, 0.95f) : new Color(0.75f, 0.55f, 0.25f, 0.7f);
        Bounds b = col.bounds;
        Gizmos.DrawWireCube(b.center, b.size);
    }
#endif
}
