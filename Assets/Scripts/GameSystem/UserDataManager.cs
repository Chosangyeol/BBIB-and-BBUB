using UnityEngine;

public class UserDataManager : MonoBehaviour
{
    const string HighestClearedStageKey = "HighestClearedStage";

    public static UserDataManager Instance { get; private set; }

    public UserData Data { get; private set; }
    public int HighestClearedStage => Data != null
        ? Data.highestClearedStage
        : 0;

    void Awake()
    {
        if (Instance != null && Instance != this)
            Destroy(Instance.gameObject);

        Instance = this;
        DontDestroyOnLoad(gameObject);
        Load();
    }

    public void ClearStage(int stageId)
    {
        if (stageId <= 0)
        {
            Debug.LogWarning($"UserDataManager: 올바르지 않은 Stage ID입니다. ({stageId})", this);
            return;
        }

        // 이미 더 높은 스테이지를 클리어했다면 진행도를 낮추지 않는다.
        int newHighestStage = Mathf.Max(Data.highestClearedStage, stageId);
        if (newHighestStage == Data.highestClearedStage)
            return;

        Data.highestClearedStage = newHighestStage;
        Save();
    }

    public bool IsStageCleared(int stageId)
    {
        return stageId > 0 && stageId <= HighestClearedStage;
    }

    public bool IsStageUnlocked(int stageId)
    {
        return stageId > 0 && stageId <= HighestClearedStage + 1;
    }

    public void Save()
    {
        if (Data == null)
            return;

        PlayerPrefs.SetInt(
            HighestClearedStageKey,
            Mathf.Max(0, Data.highestClearedStage)
        );
        PlayerPrefs.Save();
    }

    public void Load()
    {
        Data = new UserData
        {
            highestClearedStage = Mathf.Max(
                0,
                PlayerPrefs.GetInt(HighestClearedStageKey, 0)
            )
        };
    }

    [ContextMenu("Reset User Data")]
    public void ResetUserData()
    {
        Data = new UserData();
        PlayerPrefs.DeleteKey(HighestClearedStageKey);
        PlayerPrefs.Save();
        Debug.Log("UserDataManager: 유저 진행 데이터를 초기화했습니다.", this);
    }
}
