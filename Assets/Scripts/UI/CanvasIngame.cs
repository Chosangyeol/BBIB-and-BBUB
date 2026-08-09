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
    public bool metWinCondition = false;

    void Awake()
    {
        instance = this;

        sliderTensionBar.value = startTension;
        textTimer.text = $"{(int)timer}";
        textDeathMessage.gameObject.SetActive(false);
        panelWinConditionMet.gameObject.SetActive(false);
        if (panelLoading) panelLoading.SetActive(true);
        panelPause.SetActive(false);
        loading = true;
    }

    void Start()
    {
        if (textScore != null)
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
                panelWinConditionMet.gameObject.SetActive(true);
            }
            if (metWinCondition && turns >= 0.5f)
            {
                metWinCondition = false;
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
            if (sliderTensionBar.value >= 1f)
                Death("서로 양보 좀 하시지 그랬어요...");
            else if (rope.Tension > 0.1f)
                sliderTensionBar.value += tensionBarStep;
            else if (sliderTensionBar.value > 0f)
                sliderTensionBar.value -= tensionBarStep;
            
            
            sliderTensionWarningText.SetActive(rope.Tension > 0.1f);
        }

        if (panelLoading && loading)
        {
            imageRocketLoading.Rotate(0, 0, 90 * Time.fixedDeltaTime);
        }
    }

    public void TogglePause()
    {
        clickSFX.Play();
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
        textScore.text = $"x {trashLeft}";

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
        panelWinConditionMet.gameObject.SetActive(false);
        int clearedStageId = stageIndex;
        UserDataManager.Instance?.ClearStage(clearedStageId);
        await Awaitable.WaitForSecondsAsync(2f);

        if (clearedStageId == finalStageId &&
            !string.IsNullOrWhiteSpace(endingCutsceneSceneName) &&
            Application.CanStreamedLevelBeLoaded(endingCutsceneSceneName))
        {
            SceneLoader.PrepareCutsceneDestination(endingDestinationSceneName);
            SceneManager.LoadScene(endingCutsceneSceneName);
            return;
        }

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex + 1);
    }

    public async void Death(string message = "You Died!")
    {
        if (isDead || !gameStart)
            return;
        if (rope != null)
            rope.BreakRope();

        isDead = true;
        textDeathMessage.gameObject.SetActive(true);
        textDeathMessage.text = message;
        PlayerManager.Instance.KillPlayers();
        await Awaitable.WaitForSecondsAsync(2f);
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
