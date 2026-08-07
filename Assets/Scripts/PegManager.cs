using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 씬에 배치한 Peg Transform 목록.
/// 각 Peg에 Collider2D(+ Peg 컴포넌트)를 두면 Physics2D로 감긴다.
/// </summary>
public class PegManager : MonoBehaviour
{
    [Tooltip("씬에 직접 만든 기둥 Transform을 등록합니다. Peg의 Wrap Turns On Start로 시작 감김 횟수를 정합니다.")]
    [SerializeField] List<Transform> pegs = new List<Transform>();
    [Tooltip("Polygon/Circle 콜라이더가 없을 때 RopeSystem이 쓰는 폴백 반지름")]
    [SerializeField, Min(0.01f)] float pegRadius = 1.25f;

    public event Action PegsChanged;
    public IReadOnlyList<Transform> Pegs => pegs;
    public float PegRadius => pegRadius;

    void Awake()
    {
        // OnValidate에서는 AddComponent 불가 → 런타임에만 보장
        EnsureAllPegComponents();
    }

    public bool RegisterPeg(Transform peg)
    {
        if (peg == null || pegs.Contains(peg))
            return false;
        EnsurePegComponent(peg);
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
        EnsureAllPegComponents();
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
        // AddComponent는 OnValidate에서 호출하면 안 됨.
        // 에디터에서는 다음 에디터 틱으로 미룬다.
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            UnityEditor.EditorApplication.delayCall -= EnsureAllPegComponentsEditor;
            UnityEditor.EditorApplication.delayCall += EnsureAllPegComponentsEditor;
        }
#endif
    }

#if UNITY_EDITOR
    void EnsureAllPegComponentsEditor()
    {
        if (this == null)
            return;
        EnsureAllPegComponents();
    }
#endif

    void EnsureAllPegComponents()
    {
        for (int i = 0; i < pegs.Count; i++)
        {
            if (pegs[i] != null)
                EnsurePegComponent(pegs[i]);
        }
    }

    static void EnsurePegComponent(Transform peg)
    {
        if (peg == null)
            return;
        if (peg.GetComponent<Peg>() == null)
            peg.gameObject.AddComponent<Peg>();
    }
}
