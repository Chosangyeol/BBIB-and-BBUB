using UnityEngine;

public class PlayerManager : MonoBehaviour
{
    [SerializeField] PlayerController player1;
    [SerializeField] PlayerController player2;

    public PlayerController Player1 => player1;
    public PlayerController Player2 => player2;

    public void BindRope(RopeSystem rope)
    {
        if (player1 == null || player2 == null)
        {
            Debug.LogError("PlayerManager scene references are incomplete.", this);
            return;
        }
        player1.SetRope(rope);
        player2.SetRope(rope);
        rope.SetPlayers(player1.transform, player2.transform);
    }
}
