using UnityEngine;

/// <summary>
/// 자식 Animator의 Animation Event를 부모 SleepingMonster로 전달합니다.
/// </summary>
public class SleepingMonsterAnimationEventRelay : MonoBehaviour
{
    [SerializeField] SleepingMonster targetMonster;

    void Awake()
    {
        FindTargetMonster();
    }

    public void AnimationEvent_Bite()
    {
        if (targetMonster == null)
            FindTargetMonster();

        if (targetMonster != null)
            targetMonster.AnimationEvent_Bite();
        else
            Debug.LogWarning("부모에서 SleepingMonster를 찾을 수 없습니다.", this);
    }

    void FindTargetMonster()
    {
        if (targetMonster == null)
            targetMonster = GetComponentInParent<SleepingMonster>();
    }

    void Reset()
    {
        FindTargetMonster();
    }
}
