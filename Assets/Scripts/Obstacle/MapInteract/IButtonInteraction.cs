using UnityEngine;

public interface IButtonInteraction
{
    void OnPush(ButtonInteract button) { }
    void OnHold(ButtonInteract button) { }
    void OnPop(ButtonInteract button) { }
}
