using System.Collections;
using UnityEngine;

public class ObstacleMove : MonoBehaviour
{
    [SerializeField] Transform[] MovePoints;
    [SerializeField] float MoveSpeed = 2f;

    Rigidbody2D rb;
    Coroutine moveRoutine;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    private void Start()
    {
        if (MovePoints.Length == 0)
        {
            Debug.LogWarning($"{this} : 이동지점 설정 안됨");
            return;
        }

        rb.position = MovePoints[0].position;

        if (MovePoints.Length >= 2)
            moveRoutine = StartCoroutine(CorMoveRoutine());
    }

    private IEnumerator CorMoveRoutine()
    {
        int targetIndex = 1;
        int direction = 1;

        var waitForFixedUpdate = new WaitForFixedUpdate();

        while (true)
        {
            Vector2 target = MovePoints[targetIndex].position;

            Vector2 nextPosition = Vector2.MoveTowards(
                rb.position,
                target,
                MoveSpeed * Time.fixedDeltaTime
            );

            rb.MovePosition(nextPosition);

            if ((nextPosition - target).sqrMagnitude
                <= 0.0001f)
            {
                rb.position = target;

                targetIndex += direction;

                if (targetIndex >= MovePoints.Length)
                {
                    direction = -1;
                    targetIndex = MovePoints.Length - 2;
                }
                else if (targetIndex < 0)
                {
                    direction = 1;
                    targetIndex = 1;
                }
            }

            yield return waitForFixedUpdate;
        }
    }

    private void OnDisable()
    {
        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
            moveRoutine = null;
        }
    }

    void OnEnable()
    {
        if (rb != null
            && moveRoutine == null
            && MovePoints != null
            && MovePoints.Length >= 2)
        {
            moveRoutine = StartCoroutine(CorMoveRoutine());
        }
    }

}
