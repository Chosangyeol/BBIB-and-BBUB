using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class CanvasIngame : MonoBehaviour
{
    private static CanvasIngame instance;
    public static CanvasIngame Instance => instance;

    [Header("References")]
    [SerializeField] Slider sliderTensionBar;
    [SerializeField] GameObject sliderTensionWarningText;
    [SerializeField] TMP_Text textTimer;
    [SerializeField] TMP_Text textScore;
    [SerializeField] TMP_Text textWrapCount;
    [SerializeField] TMP_Text textDeathMessage;
    [SerializeField] Transform panelWinConditionMet;
    [SerializeField] GameObject panelPause;
    [SerializeField] GameObject panelLoading;
    [SerializeField] Transform imageRocketLoading;
    [SerializeField] AudioSource clickSFX;
    [SerializeField] AudioClip timeWarningClip;
    [SerializeField] AudioClip allTrashCollectedClip;
    [SerializeField] RopeSystem rope;

    [Header("Level Settings")]
    [SerializeField, Min(1)] int stageIndex = 1;
    [SerializeField] float timer = 100;
    [SerializeField] int trashLeft = 0;
    [SerializeField, Min(1)] int finalStageId = 5;
    [SerializeField] string endingCutsceneSceneName = "EndingCutscene";
    [SerializeField] string endingDestinationSceneName = "Main";
    float startTension = 0f;
    float tensionBarStep = 0.02f;

    bool gameStart = false;
    bool isDead = false;
    bool loading = true;
    bool timeWarningPlayed;
    bool allTrashCollectedSoundPlayed;
    bool missingScoreWarningShown;
    public bool metWinCondition = false;

    void Awake()
    {
        instance = this;
        ResolveMissingReferences();

        if (sliderTensionBar != null)
            sliderTensionBar.value = startTension;
        if (textTimer != null)
            textTimer.text = $"{(int)timer}";
        if (textDeathMessage != null)
            textDeathMessage.gameObject.SetActive(false);
        if (panelWinConditionMet != null)
            panelWinConditionMet.gameObject.SetActive(false);
        if (panelLoading) panelLoading.SetActive(true);
        if (panelPause != null)
            panelPause.SetActive(false);
        loading = true;
    }

    void Start()
    {
        ResolveMissingReferences();
        if (textScore != null && TrashManager.Instance != null)
        {
            trashLeft = TrashManager.Instance.RemainTrashCount();
            textScore.text = $"x {trashLeft}";
        }
    }

    void Update()
    {
        if (!gameStart || isDead)
            return;
        
        timer -= Time.deltaTime;
        int remainingSeconds = Mathf.Max(0, (int)timer);
        if (textTimer != null)
            textTimer.text = $"{remainingSeconds}";
        if (!timeWarningPlayed && remainingSeconds <= 4)
        {
            if (clickSFX == null)
                clickSFX = GetComponent<AudioSource>();
            if (clickSFX != null && timeWarningClip != null)
                clickSFX.PlayOneShot(timeWarningClip);
            timeWarningPlayed = true;
        }
        if (timer <= 0f)
            Death("아이고 빨리 좀 하시지..");

        if (rope != null && !rope.IsCleared)
        {
            float turns = Mathf.Abs(rope.WrapAngle) / (Mathf.PI * 2f);
            // textWrapCount.text = $"Wrap Count: {turns:0.00}";
            if (!metWinCondition && turns < 0.5f && trashLeft <= 0)
            {
                metWinCondition = true;
                if (panelWinConditionMet != null)
                    panelWinConditionMet.gameObject.SetActive(true);
            }
            if (metWinCondition && turns >= 0.5f)
            {
                metWinCondition = false;
                if (panelWinConditionMet != null)
                    panelWinConditionMet.gameObject.SetActive(false);
            }
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.rKey.wasPressedThisFrame)
                Death("끈기가 부족하시네요.");
            if (keyboard.escapeKey.wasPressedThisFrame)
                TogglePause();
        }
    }

    void FixedUpdate()
    {
        if (rope != null && gameStart)
        {
            if (sliderTensionBar != null)
            {
                if (sliderTensionBar.value >= 1f)
                    Death("서로 양보 좀 하시지 그랬어요...");
                else if (rope.Tension > 0.1f)
                    sliderTensionBar.value += tensionBarStep;
                else if (sliderTensionBar.value > 0f)
                    sliderTensionBar.value -= tensionBarStep;
            }

            if (sliderTensionWarningText != null)
                sliderTensionWarningText.SetActive(rope.Tension > 0.1f);
        }

        if (panelLoading && loading && imageRocketLoading != null)
        {
            imageRocketLoading.Rotate(0, 0, 90 * Time.fixedDeltaTime);
        }
    }

    public void TogglePause()
    {
        if (clickSFX == null)
            clickSFX = GetComponent<AudioSource>();
        if (clickSFX != null)
            clickSFX.Play();
        if (panelPause == null)
            return;

        panelPause.SetActive(!panelPause.activeSelf);
        if (panelPause.activeSelf)
        {
            Time.timeScale = 0f;
        }
        else
        {
            Time.timeScale = 1f;
        }
    }

    public void OnButtonRestart()
    {
        TogglePause();
        Death("끈기가 부족하시네요.");
    }

    public void OnButtonExit()
    {
        if (clickSFX == null)
            clickSFX = GetComponent<AudioSource>();
        if (clickSFX != null)
            clickSFX.Play();
        Time.timeScale = 1f;
        SceneManager.LoadScene("Main");
    }

    public void GameReady()
    {
        gameStart = true;
        panelLoading?.SetActive(false);
        loading = false;
    }

    public void CollectTrash(int trashLeft)
    {
        this.trashLeft = trashLeft;
        ResolveMissingReferences();
        if (textScore != null)
        {
            textScore.text = $"x {trashLeft}";
        }
        else if (!missingScoreWarningShown)
        {
            Debug.LogWarning("CanvasIngame에서 TextScore를 찾지 못해 쓰레기 수 UI를 갱신하지 못했습니다.");
            missingScoreWarningShown = true;
        }

        if (allTrashCollectedSoundPlayed || trashLeft != 0)
            return;

        if (clickSFX == null)
            clickSFX = GetComponent<AudioSource>();
        if (clickSFX != null && allTrashCollectedClip != null)
            clickSFX.PlayOneShot(allTrashCollectedClip);

        allTrashCollectedSoundPlayed = true;
    }
    
    async public void Win()
    {
        gameStart = false;
        if (panelWinConditionMet != null)
            panelWinConditionMet.gameObject.SetActive(false);
        int clearedStageId = ResolveStageIndex();
        UserDataManager.Instance?.ClearStage(clearedStageId);
        await Awaitable.WaitForSecondsAsync(2f);

        if (TryLoadNextLevelScene())
            return;

        if (TryLoadEndingCutscene())
            return;

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex + 1);
    }

    public async void Death(string message = "You Died!")
    {
        if (isDead || !gameStart)
            return;
        if (rope != null)
            rope.BreakRope();

        isDead = true;
        if (textDeathMessage != null)
        {
            textDeathMessage.gameObject.SetActive(true);
            textDeathMessage.text = message;
        }
        if (PlayerManager.Instance != null)
            PlayerManager.Instance.KillPlayers();
        await Awaitable.WaitForSecondsAsync(2f);
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    void ResolveMissingReferences()
    {
        if (textScore == null)
            textScore = FindTextByName("TextScore");
        if (textTimer == null)
            textTimer = FindTextByName("TextTimer");
        if (textDeathMessage == null)
            textDeathMessage = FindTextByName("TextDeathMessage");
        if (textWrapCount == null)
            textWrapCount = FindTextByName("TextWrapCount");
        if (panelWinConditionMet == null)
            panelWinConditionMet = FindTransformByName("PanelWinConditionMet");
        if (panelPause == null)
            panelPause = FindGameObjectByName("PanelPause");
        if (panelLoading == null)
            panelLoading = FindGameObjectByName("PanelLoading");
        if (imageRocketLoading == null)
            imageRocketLoading = FindTransformByName("ImageRocketLoading");
        if (sliderTensionBar == null)
            sliderTensionBar = GetComponentInChildren<Slider>(true);
        if (clickSFX == null)
            clickSFX = GetComponent<AudioSource>();
    }

    TMP_Text FindTextByName(string objectName)
    {
        TMP_Text[] texts = GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text text in texts)
        {
            if (text.gameObject.name == objectName)
                return text;
        }

        return null;
    }

    Transform FindTransformByName(string objectName)
    {
        Transform[] transforms = GetComponentsInChildren<Transform>(true);
        foreach (Transform child in transforms)
        {
            if (child.gameObject.name == objectName)
                return child;
        }

        return null;
    }

    GameObject FindGameObjectByName(string objectName)
    {
        Transform target = FindTransformByName(objectName);
        return target != null ? target.gameObject : null;
    }

    int ResolveStageIndex()
    {
        if (stageIndex > 1)
            return stageIndex;

        string sceneName = SceneManager.GetActiveScene().name;
        const string prefix = "level_";
        if (!sceneName.StartsWith(prefix))
            return stageIndex;

        string numberText = string.Empty;
        for (int i = prefix.Length; i < sceneName.Length; i++)
        {
            char current = sceneName[i];
            if (char.IsDigit(current))
                numberText += current;
            else if (numberText.Length > 0)
                break;
        }

        if (int.TryParse(numberText, out int parsedStageIndex))
            return Mathf.Max(1, parsedStageIndex);

        return stageIndex;
    }

    bool TryLoadNextLevelScene()
    {
        int nextBuildIndex = SceneManager.GetActiveScene().buildIndex + 1;
        if (nextBuildIndex < 0 || nextBuildIndex >= SceneManager.sceneCountInBuildSettings)
            return false;

        string nextScenePath = SceneUtility.GetScenePathByBuildIndex(nextBuildIndex);
        string nextSceneName = System.IO.Path.GetFileNameWithoutExtension(nextScenePath);
        if (!nextSceneName.StartsWith("level_"))
            return false;

        SceneManager.LoadScene(nextBuildIndex);
        return true;
    }

    bool TryLoadEndingCutscene()
    {
        if (string.IsNullOrWhiteSpace(endingCutsceneSceneName) ||
            !Application.CanStreamedLevelBeLoaded(endingCutsceneSceneName))
            return false;

        SceneLoader.PrepareCutsceneDestination(endingDestinationSceneName);
        SceneManager.LoadScene(endingCutsceneSceneName);
        return true;
    }
}
