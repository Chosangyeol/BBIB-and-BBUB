using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneLoader : MonoBehaviour
{
    static string preparedCutsceneDestination;

    [Header("Common Scenes")]
    [SerializeField] string titleSceneName = "Title";
    [SerializeField] string lobbySceneName = "Lobby";

    [Header("Target Scene")]
    [Tooltip("버튼이나 게이트가 LoadTargetScene을 호출할 때 이동할 씬입니다.")]
    [SerializeField] string targetSceneName;

    bool isLoading;

    public bool IsLoading => isLoading;
    public string TargetSceneName => targetSceneName;

    public static void PrepareCutsceneDestination(string sceneName)
    {
        preparedCutsceneDestination = sceneName;
    }

    public static string ConsumeCutsceneDestination()
    {
        string sceneName = preparedCutsceneDestination;
        preparedCutsceneDestination = null;
        return sceneName;
    }

    public void LoadTitle()
    {
        LoadScene(titleSceneName);
    }

    public void LoadLobby()
    {
        LoadScene(lobbySceneName);
    }

    public void LoadTargetScene()
    {
        LoadScene(targetSceneName);
    }

    public void ReloadCurrentScene()
    {
        LoadScene(SceneManager.GetActiveScene().name);
    }

    public void LoadNextScene()
    {
        if (isLoading)
            return;

        int nextBuildIndex = SceneManager.GetActiveScene().buildIndex + 1;
        if (nextBuildIndex < 0 || nextBuildIndex >= SceneManager.sceneCountInBuildSettings)
        {
            Debug.LogWarning("SceneLoader: 다음 씬이 Build Settings에 등록되어 있지 않습니다.", this);
            return;
        }

        StartCoroutine(LoadSceneRoutine(nextBuildIndex));
    }

    public void LoadScene(string sceneName)
    {
        if (isLoading)
            return;

        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogWarning("SceneLoader: 이동할 씬 이름이 비어 있습니다.", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning(
                $"SceneLoader: '{sceneName}' 씬이 Build Settings에 등록되어 있지 않습니다.",
                this
            );
            return;
        }

        StartCoroutine(LoadSceneRoutine(sceneName));
    }

    IEnumerator LoadSceneRoutine(string sceneName)
    {
        isLoading = true;
        Time.timeScale = 1f;

        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        if (operation == null)
        {
            isLoading = false;
            yield break;
        }

        while (!operation.isDone)
            yield return null;
    }

    IEnumerator LoadSceneRoutine(int buildIndex)
    {
        isLoading = true;
        Time.timeScale = 1f;

        AsyncOperation operation = SceneManager.LoadSceneAsync(buildIndex);
        if (operation == null)
        {
            isLoading = false;
            yield break;
        }

        while (!operation.isDone)
            yield return null;
    }
}
