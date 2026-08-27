using UnityEngine;

/// <summary>스테이지 시작 위치와 밧줄 레이아웃(캡처) 데이터.</summary>
[CreateAssetMenu(fileName = "StageData", menuName = "Rope/Stage Data", order = 0)]
public class StageData : ScriptableObject
{
    [Header("Player Spawn")]
    [Tooltip("스테이지 시작 시 Player A 위치. 캡처 시 현재 위치로 갱신된다.")]
    public Vector2 playerA_StartPos = new Vector2(-1.5f, 0f);
    [Tooltip("스테이지 시작 시 Player B 위치. 캡처 시 현재 위치로 갱신된다.")]
    public Vector2 playerB_StartPos = new Vector2(-0.5f, 0f);

    [Header("Captured Rope")]
    [Tooltip("에디터에서 밧줄을 배치한 뒤 캡처 키로 저장한 밧줄 파티클 위치 (polyline).")]
    public Vector2[] capturedRopePath = new Vector2[0];
}
