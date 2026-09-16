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

    [Header("Visual")]
    [SerializeField] SpriteRenderer alphaPulseRenderer;
    [SerializeField, Range(0f, 255f)] float minimumAlpha = 50f;
    [SerializeField, Range(0f, 255f)] float maximumAlpha = 150f;
    [SerializeField, Min(0.01f)] float alphaFadeDuration = 1.5f;

    readonly object timedEffectKey = new();
    readonly object areaEffectKey = new();
    readonly Dictionary<PlayerController, int> playerColliderCounts = new();
    float alphaPulseElapsed;

    void OnEnable()
    {
        alphaPulseElapsed = 0f;
        ApplyPulseAlpha(minimumAlpha);
    }

    void Update()
    {
        if (alphaPulseRenderer == null)
            return;

        alphaPulseElapsed += Time.deltaTime;
        float phase = Mathf.PingPong(alphaPulseElapsed / alphaFadeDuration, 1f);
        float smoothPhase = Mathf.SmoothStep(0f, 1f, phase);
        ApplyPulseAlpha(Mathf.Lerp(minimumAlpha, maximumAlpha, smoothPhase));
    }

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

    void ApplyPulseAlpha(float alpha255)
    {
        if (alphaPulseRenderer == null)
            return;

        Color color = alphaPulseRenderer.color;
        color.a = Mathf.Clamp(alpha255, 0f, 255f) / 255f;
        alphaPulseRenderer.color = color;
    }

    void OnValidate()
    {
        minimumAlpha = Mathf.Clamp(minimumAlpha, 0f, 255f);
        maximumAlpha = Mathf.Clamp(maximumAlpha, minimumAlpha, 255f);
        alphaFadeDuration = Mathf.Max(0.01f, alphaFadeDuration);
    }
}
