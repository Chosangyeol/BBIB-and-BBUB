using UnityEngine;
using UnityEngine.InputSystem;

public class TryWinArea : MonoBehaviour
{
    [SerializeField] BoxCollider2D triggerArea;
    [SerializeField] PlayerController player1;
    [SerializeField] PlayerController player2;
    [SerializeField] CanvasIngame canvasIngame;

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
                }
                else
                {
                    Debug.Log("Not both players are inside the win area.");
                }
            }
        }
    }
    
    bool AreBothPlayersInside()
    {
        return triggerArea.bounds.Contains(player1.transform.position) &&
            triggerArea.bounds.Contains(player2.transform.position);
    }
}
