using System;
using System.Collections.Generic;
using UnityEngine;

public class PegManager : MonoBehaviour
{
    [Tooltip("씬에 직접 만든 기둥 Transform을 등록합니다. 첫 번째 기둥이 초기 감김 기준입니다.")]
    [SerializeField] List<Transform> pegs = new List<Transform>();
    [SerializeField, Min(0.01f)] float pegRadius = 1.25f;

    public event Action PegsChanged;
    public IReadOnlyList<Transform> Pegs => pegs;
    public float PegRadius => pegRadius;

    public bool RegisterPeg(Transform peg)
    {
        if (peg == null || pegs.Contains(peg))
            return false;
        pegs.Add(peg);
        PegsChanged?.Invoke();
        return true;
    }

    public bool UnregisterPeg(Transform peg)
    {
        if (!pegs.Remove(peg))
            return false;
        PegsChanged?.Invoke();
        return true;
    }

    public void NotifyPegsChanged()
    {
        pegs.RemoveAll(peg => peg == null);
        PegsChanged?.Invoke();
    }

    public void SetPegRadius(float radius)
    {
        pegRadius = Mathf.Max(0.01f, radius);
        PegsChanged?.Invoke();
    }

    void OnValidate()
    {
        pegRadius = Mathf.Max(0.01f, pegRadius);
    }
}
