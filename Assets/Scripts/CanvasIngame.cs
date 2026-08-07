using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class CanvasIngame : MonoBehaviour
{
    [Header("References")]
    [SerializeField] Slider sliderTensionBar;
    [SerializeField] TMP_Text textTimer;
    [SerializeField] TMP_Text textScore;
    [SerializeField] TMP_Text textDeathMessage;
    [SerializeField] RopeSystem rope;

    [Header("Level Settings")]
    [SerializeField] float timer = 100;
    [SerializeField] int trashLeft = 0;
    float startTension = 0f;
    float tensionBarMax = 1f;
    float tensionBarStep = 0.01f;

    bool isDead = false;

    void Awake()
    {
        sliderTensionBar.value = startTension;
        textTimer.text = $"Timer: {(int)timer}";
        textScore.text = $"Trash Left: {trashLeft}";
        textDeathMessage.gameObject.SetActive(false);
    }

    void Update()
    {
        timer -= Time.deltaTime;
        textTimer.text = $"Timer: {(int)timer}";

        if (timer <= 0f)
            Death("You ran out of time!!");
    }

    void FixedUpdate()
    {
        if (rope != null)
        {
            if (sliderTensionBar.value >= 1f)
                Death("Your rope snapped in half!!");
            else if (rope.Tension > 0f)
                sliderTensionBar.value += tensionBarStep;
            else if (sliderTensionBar.value > 0f)
                sliderTensionBar.value -= tensionBarStep;
        }
    }
    
    public void CollectTrash()
    {
        trashLeft--;
        textScore.text = $"Trash Left: {trashLeft}";
    }

    async void Death(string message = "You Died!")
    {
        if (isDead)
            return;
        
        isDead = true;
        textDeathMessage.gameObject.SetActive(true);
        textDeathMessage.text = message;
        await Awaitable.WaitForSecondsAsync(2f);
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
