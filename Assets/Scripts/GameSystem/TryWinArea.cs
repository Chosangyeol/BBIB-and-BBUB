using UnityEngine;
using UnityEngine.InputSystem;

public class TryWinArea : MonoBehaviour
{
    [SerializeField] BoxCollider2D triggerArea;
    [SerializeField] Transform rocket;
    [SerializeField] PlayerController player1;
    [SerializeField] PlayerController player2;
    [SerializeField] CanvasIngame canvasIngame;
    AudioSource rocketSFX;

    bool rocketLaunched = false;

    void Awake()
    {
        rocketSFX = GetComponent<AudioSource>();
    }

    // Update is called once per frame
    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                if (AreBothPlayersInside() && CanvasIngame.Instance.metWinCondition)
                {
                    canvasIngame.Win();
                    rocketLaunched = true;
                    rocketSFX.Play();
                    HidePlayersAfterDelay();
                }
            }
        }

        if (rocketLaunched)
            rocket.position += Vector3.up * Time.deltaTime * 15f;
    }

    bool AreBothPlayersInside()
    {
        return triggerArea.bounds.Contains(player1.transform.position) &&
            triggerArea.bounds.Contains(player2.transform.position);
    }
    
    async void HidePlayersAfterDelay()
    {
        await Awaitable.WaitForSecondsAsync(0.5f);
        player1.gameObject.SetActive(false);
        player2.gameObject.SetActive(false);
    }
}
