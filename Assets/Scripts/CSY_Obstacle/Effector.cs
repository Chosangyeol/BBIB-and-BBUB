using System.Collections.Generic;
using UnityEngine;



public class Effector : MonoBehaviour
{
    class EffectData
    {
        public float Multiplier;
        public float ExpireTime;
        public bool HasDuration;
    }

    readonly Dictionary<object, EffectData> ActiveStatEffects = new();

    readonly List<object> EndEffects = new();

    void Update()
    {
        EndEffects.Clear();

        foreach (var pair in ActiveStatEffects)
        {
            if (pair.Key == null)
            {
                EndEffects.Add(pair.Key);
                continue;
            }

            EffectData effect = pair.Value;

            if (effect.HasDuration && Time.time >= effect.ExpireTime)
            {
                EndEffects.Add(pair.Key);
            }
        }

        foreach (object source in EndEffects)
        {
            ActiveStatEffects.Remove(source);
        }
    }
    public void SetSpeedEffect(Component source, float amount, float duration = 0)
    {
        if (source == null)
            return;

        ActiveStatEffects[source] = new EffectData
        {
            Multiplier = amount,
            HasDuration = duration > 0f,
            ExpireTime = duration > 0f
                ? Time.time + duration
                : 0f
        };
    }

    public void RemoveSpeedEffect(Component source)
    {
        if (source == null)
            return;

        ActiveStatEffects.Remove(source);
    }

    public float CalculateMoveSpeed(float baseMoveSpeed)
    {
        float multiplier = 1f;

        foreach (EffectData effect in ActiveStatEffects.Values)
            multiplier *= effect.Multiplier;

        return baseMoveSpeed * multiplier;
    }

    public void  ClearAllEffects()
    {
        ActiveStatEffects.Clear();
    }

}
