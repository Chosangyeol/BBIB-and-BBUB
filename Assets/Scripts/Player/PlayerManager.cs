using UnityEngine;

public class PlayerManager : MonoBehaviour
{
    private static PlayerManager instance;
    public static PlayerManager Instance => instance;

    [SerializeField] PlayerController player1;
    [SerializeField] PlayerController player2;

    public PlayerController Player1 => player1;
    public PlayerController Player2 => player2;
    AudioSource explosionSFX;

    void Awake()
    {
        instance = this;
        explosionSFX = GetComponent<AudioSource>();
    }

    public void BindRope(RopeSystem rope)
    {
        if (player1 == null || player2 == null)
        {
            Debug.LogError("PlayerManager scene references are incomplete.", this);
            return;
        }
        player1.SetRope(rope);
        player2.SetRope(rope);
        rope.SetPlayers(player1.Body, player2.Body);
    }

    public void KillPlayers()
    {
        explosionSFX.Play();
        player1.GetComponentInChildren<ParticleSystem>().Play();
        player2.GetComponentInChildren<ParticleSystem>().Play();
        player1.GetComponentInChildren<Animator>().SetTrigger("doDIe");
        player2.GetComponentInChildren<Animator>().SetTrigger("doDIe");
        player1.SetInputEnabled(false);
        player2.SetInputEnabled(false);
    }
}