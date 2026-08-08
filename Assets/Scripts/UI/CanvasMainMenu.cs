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
}
