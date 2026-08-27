using System.Collections.Generic;
using UnityEngine;

public class TrashManager : MonoBehaviour
{
    private static TrashManager instance;
    public static TrashManager Instance => instance;

    [SerializeField] Transform TrashParent;
    [SerializeField] List<ScoreTrashBase> TrashContainer = new();
    [SerializeField] List<ScoreTrashBase> CollectedTrash = new();
    AudioSource collectSFX;

    private void Awake()
    {
        instance = this;
        TrashParent = this.gameObject.transform;
        PushTrashToContainer();
        collectSFX = GetComponent<AudioSource>();
    }

    private void Start()
    {
        
    }

    /// <summary>
    /// 스테이지 시작 시 TrashParent의 자식에 있는 오브젝트 중 ScoreTrashBase가 있는 클래스를 쓰래기로 등록함
    /// </summary>
    public void PushTrashToContainer()
    {
        if (TrashParent == null)
        {
            Debug.LogWarning("TrashParent가 없습니다.");
            return;
        }

        TrashContainer.Clear();
        ScoreTrashBase[] trashList = TrashParent.GetComponentsInChildren<ScoreTrashBase>(true);
        foreach (ScoreTrashBase scoreTrash in trashList)
        {
            TrashContainer.Add(scoreTrash);
        }

        if (TrashContainer.Count <= 0)
        {
            Debug.LogWarning($"{TrashParent.name}가 있지만, 쓰레기가 존재하지 않습니다.");
            Debug.LogWarning($"{TrashParent.name}의 자식에 쓰레기를 넣어야합니다.");
            return;
        }
    }

    public void CollectTrash(ScoreTrashBase trash)
    {
        if (trash == null || CollectedTrash.Contains(trash))
            return;

        CollectedTrash.Add(trash);
        if (collectSFX != null)
            collectSFX.Play();

        if (CanvasIngame.Instance != null)
            CanvasIngame.Instance.CollectTrash(RemainTrashCount());
    }

    /// <summary>
    /// 현재 맵에 남은 쓰레기의 숫자를 반환
    /// </summary>
    /// <returns></returns>
    public int RemainTrashCount()
    {
        int returnValue = 0;

        if (TrashContainer.Count <= 0)
        {
            Debug.LogWarning("등록된 쓰래기가 없습니다.");
            return -1;
        }

        returnValue = TrashContainer.Count - CollectedTrash.Count;

        return returnValue;
    }
}
