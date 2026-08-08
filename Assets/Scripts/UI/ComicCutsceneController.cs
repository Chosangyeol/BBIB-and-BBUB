using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum EComicPanelRevealType
{
    Fill,
    Slide
}

public enum EComicFillDirection
{
    TopToBottom,
    BottomToTop
}

[System.Serializable]
public class ComicCutscenePanel
{
    public Image panelImage;
    public EComicPanelRevealType revealType = EComicPanelRevealType.Fill;
    public EComicFillDirection fillDirection = EComicFillDirection.TopToBottom;

    [Tooltip("Slide일 때 원래 위치에서 얼마나 떨어진 곳에서 등장할지 지정합니다.")]
    public Vector2 slideOffset = new(1920f, 0f);

    [System.NonSerialized] public Vector2 targetPosition;
}

public class ComicCutsceneController : MonoBehaviour
{
    [Header("Comic Panels")]
    [Tooltip("화면에 나타날 순서대로 만화 컷 Image를 지정합니다.")]
    [SerializeField] ComicCutscenePanel[] panels;

    [Header("Reveal Animation")]
    [SerializeField, Min(0f)] float revealDuration = 0.4f;
    [SerializeField] AnimationCurve revealCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [SerializeField] bool showFirstPanelOnStart = true;

    [Header("Navigation")]
    [Tooltip("이전 씬에서 목적지를 전달하지 않았을 때 사용할 씬입니다.")]
    [SerializeField] string fallbackNextSceneName;
    [SerializeField, Min(0f)] float inputDelay = 0.15f;
    [SerializeField] GameObject nextGuideObject;

    int nextPanelIndex;
    float inputEnabledTime;
    bool isRevealing;
    bool isLoading;

    void Awake()
    {
        Time.timeScale = 1f;
        inputEnabledTime = Time.unscaledTime + inputDelay;
        InitializePanels();
    }

    IEnumerator Start()
    {
        if (showFirstPanelOnStart && panels != null && panels.Length > 0)
            yield return RevealNextPanelRoutine();
    }

    void Update()
    {
        if (isLoading || isRevealing || Time.unscaledTime < inputEnabledTime)
            return;

        bool pressedSpace = Keyboard.current != null &&
                            Keyboard.current.spaceKey.wasPressedThisFrame;
        bool clicked = Mouse.current != null &&
                       Mouse.current.leftButton.wasPressedThisFrame;

        if (pressedSpace || clicked)
            ShowNextPanel();
    }

    public void ShowNextPanel()
    {
        if (isLoading || isRevealing || Time.unscaledTime < inputEnabledTime)
            return;

        if (panels != null && nextPanelIndex < panels.Length)
        {
            StartCoroutine(RevealNextPanelRoutine());
            return;
        }

        LoadNextScene();
    }

    void InitializePanels()
    {
        nextPanelIndex = 0;

        if (panels == null)
            return;

        foreach (ComicCutscenePanel panel in panels)
        {
            if (panel == null || panel.panelImage == null)
                continue;

            RectTransform rect = panel.panelImage.rectTransform;
            panel.targetPosition = rect.anchoredPosition;

            if (panel.revealType == EComicPanelRevealType.Fill)
            {
                panel.panelImage.type = Image.Type.Filled;
                panel.panelImage.fillMethod = Image.FillMethod.Vertical;
                panel.panelImage.fillOrigin = panel.fillDirection == EComicFillDirection.TopToBottom
                    ? (int)Image.OriginVertical.Top
                    : (int)Image.OriginVertical.Bottom;
                panel.panelImage.fillAmount = 0f;
            }
            else
            {
                rect.anchoredPosition = panel.targetPosition + panel.slideOffset;
            }

            panel.panelImage.gameObject.SetActive(false);
        }

        SetGuideVisible(true);
    }

    IEnumerator RevealNextPanelRoutine()
    {
        if (panels == null || nextPanelIndex >= panels.Length)
            yield break;

        ComicCutscenePanel panel = panels[nextPanelIndex++];
        if (panel == null || panel.panelImage == null)
            yield break;

        isRevealing = true;
        SetGuideVisible(false);
        panel.panelImage.gameObject.SetActive(true);

        RectTransform rect = panel.panelImage.rectTransform;
        float elapsed = 0f;

        if (revealDuration <= 0f)
        {
            ApplyReveal(panel, rect, 1f);
        }
        else
        {
            while (elapsed < revealDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float normalizedTime = Mathf.Clamp01(elapsed / revealDuration);
                float progress = revealCurve != null
                    ? revealCurve.Evaluate(normalizedTime)
                    : normalizedTime;

                ApplyReveal(panel, rect, progress);
                yield return null;
            }

            ApplyReveal(panel, rect, 1f);
        }

        isRevealing = false;
        inputEnabledTime = Time.unscaledTime + inputDelay;
        SetGuideVisible(true);
    }

    static void ApplyReveal(ComicCutscenePanel panel, RectTransform rect, float progress)
    {
        if (panel.revealType == EComicPanelRevealType.Fill)
        {
            panel.panelImage.fillAmount = progress;
        }
        else
        {
            rect.anchoredPosition = Vector2.LerpUnclamped(
                panel.targetPosition + panel.slideOffset,
                panel.targetPosition,
                progress);
        }
    }

    void SetGuideVisible(bool visible)
    {
        if (nextGuideObject != null)
            nextGuideObject.SetActive(visible && !isLoading);
    }

    void LoadNextScene()
    {
        string preparedNextSceneName = SceneLoader.ConsumeCutsceneDestination();
        string nextSceneName = !string.IsNullOrWhiteSpace(preparedNextSceneName)
            ? preparedNextSceneName
            : fallbackNextSceneName;

        if (string.IsNullOrWhiteSpace(nextSceneName) ||
            !Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogWarning($"ComicCutsceneController: 이동할 씬을 찾을 수 없습니다. ({nextSceneName})", this);
            return;
        }

        isLoading = true;
        SetGuideVisible(false);
        SceneManager.LoadScene(nextSceneName);
    }
}
