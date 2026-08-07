using UnityEngine;
using UnityEngine.InputSystem;

public class TryWinArea : MonoBehaviour
{
    [SerializeField] BoxCollider2D triggerArea;
    [SerializeField] Transform rocket;
    [SerializeField] PlayerController player1;
    [SerializeField] PlayerController player2;
    [SerializeField] CanvasIngame canvasIngame;

    bool rocketLaunched = false;

    // Update is called once per frame
    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                if (AreBothPlayersInside())
                {
                    canvasIngame.TryWin();
                    rocketLaunched = true;
                    HidePlayersAfterDelay();
                }
                else
                {
                    Debug.Log("Not both players are inside the win area.");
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
