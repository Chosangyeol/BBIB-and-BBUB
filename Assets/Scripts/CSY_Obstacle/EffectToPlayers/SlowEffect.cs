using UnityEngine;

public class SlowEffect : MonoBehaviour, IEffectToPlayer
{
    [SerializeField] float Effectamount;
    [SerializeField] float EffectDuration;


    public void OnEnter(PlayerController player)
    {
        if (player == null)
            return;

        Effector effector = player.GetComponent<Effector>();

        effector.SetSpeedEffect(this, Effectamount,EffectDuration);
    }
    
    public void OnExit(PlayerController player)
    {
        //player.Effector.SetSpeedEffect(this, Effectamount);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        PlayerController player = collision.GetComponentInParent<PlayerController>();

        if (player != null)
        {
            OnEnter(player);
        }
    }

    //private void OnTriggerExit2D(Collider2D collision)
    //{
    //    PlayerController player = collision.GetComponent<PlayerController>();

    //    if (player != null)
    //    {
    //        OnExit(player);
    //    }
    //}
}
