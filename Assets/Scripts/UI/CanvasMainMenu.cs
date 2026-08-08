using UnityEngine;
using UnityEngine.SceneManagement;

public class CanvasMainMenu : MonoBehaviour
{
    AudioSource clickSFX;

    void Start()
    {
        clickSFX = GetComponent<AudioSource>();
    }

    public void OnClickStartButton()
    {
        clickSFX?.Play();
        SceneManager.LoadScene("Lobby");
    }

    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif

    }
}
