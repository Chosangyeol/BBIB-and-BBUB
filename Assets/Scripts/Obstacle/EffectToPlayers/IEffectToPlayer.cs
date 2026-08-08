using UnityEngine;

public interface IEffectToPlayer
{
    void OnEnter(PlayerController player);
    void OnExit(PlayerController player);
}
