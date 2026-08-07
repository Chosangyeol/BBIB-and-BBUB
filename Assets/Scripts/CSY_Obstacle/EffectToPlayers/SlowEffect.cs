using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[Flags]
public enum ESlowEffectMode
{
    None = 0,
    TimedOnEnter = 1 << 0,
    WhileInside = 1 << 1
}

[RequireComponent(typeof(Collider2D))]
public class SlowEffect : MonoBehaviour, IEffectToPlayer
{
    [SerializeField] ESlowEffectMode effectMode = ESlowEffectMode.WhileInside;
    [FormerlySerializedAs("Effectamount")]
    [SerializeField, Range(0f, 1f)] float effectAmount = 0.5f;
    [FormerlySerializedAs("EffectDuration")]
    [SerializeField, Min(0f)] float effectDuration = 2f;
    [Tooltip("범위 지속 모드와 함께 사용하면 오브젝트를 유지하기 위해 무시됩니다.")]
    [SerializeField] bool destroyOnEnter;

    readonly object timedEffectKey = new();
    readonly object areaEffectKey = new();
    readonly Dictionary<PlayerController, int> playerColliderCounts = new();

    public void OnEnter(PlayerController player)
    {
        Effector effector = GetEffector(player);
        if (effector == null)
            return;

        bool whileInside = effectMode.HasFlag(ESlowEffectMode.WhileInside);
        if (effectMode.HasFlag(ESlowEffectMode.TimedOnEnter) && !whileInside)
            effector.SetSpeedEffect(timedEffectKey, effectAmount, effectDuration);

        if (whileInside)
            effector.SetSpeedEffect(areaEffectKey, effectAmount);
    }

    public void OnExit(PlayerController player)
    {
        Effector effector = GetEffector(player);
        if (effector == null)
            return;

        if (effectMode.HasFlag(ESlowEffectMode.WhileInside))
            effector.RemoveSpeedEffect(areaEffectKey);

        if (effectMode.HasFlag(ESlowEffectMode.TimedOnEnter) &&
            effectMode.HasFlag(ESlowEffectMode.WhileInside))
        {
            effector.SetSpeedEffect(timedEffectKey, effectAmount, effectDuration);
        }
    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        PlayerController player = collision.GetComponentInParent<PlayerController>();
        if (player == null)
            return;

        playerColliderCounts.TryGetValue(player, out int count);
        playerColliderCounts[player] = count + 1;
        if (count == 0)
            OnEnter(player);

        if (destroyOnEnter && !effectMode.HasFlag(ESlowEffectMode.WhileInside))
            Destroy(gameObject);
    }

    void OnTriggerExit2D(Collider2D collision)
    {
        PlayerController player = collision.GetComponentInParent<PlayerController>();
        if (player == null || !playerColliderCounts.TryGetValue(player, out int count))
            return;

        count--;
        if (count <= 0)
        {
            playerColliderCounts.Remove(player);
            OnExit(player);
        }
        else
        {
            playerColliderCounts[player] = count;
        }
    }

    void OnDisable()
    {
        foreach (PlayerController player in playerColliderCounts.Keys)
        {
            Effector effector = GetEffector(player);
            if (effector != null)
                effector.RemoveSpeedEffect(areaEffectKey);
        }
        playerColliderCounts.Clear();
    }

    static Effector GetEffector(PlayerController player)
    {
        return player != null ? player.GetComponent<Effector>() : null;
    }
}
