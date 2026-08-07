using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>스테이지 세팅 중 밧줄 배치 액션 종류.</summary>
public enum RopePathActionType
{
    /// <summary>지정 좌표로 이동.</summary>
    MoveToPoint = 0,
    /// <summary>대상 Peg 주변을 따라 감음.</summary>
    WrapAroundPeg = 1,
    /// <summary>Peg를 루프(연속 공전)로 감음.</summary>
    LoopPeg = 2,
    /// <summary>대기.</summary>
    Wait = 3

}

/// <summary>
/// 한 스텝의 밧줄 배치 액션.
/// ScriptableObject에 저장되므로 Peg는 이름(ID)으로 참조한다.
/// </summary>
[Serializable]
public class RopePathAction
{
    public RopePathActionType actionType = RopePathActionType.MoveToPoint;

    [Tooltip("MoveToPoint 목적지 (월드 XY)")]
    public Vector2 targetPosition;

    [Tooltip("씬에 있는 Peg 오브젝트 이름. StageInitializer가 이름으로 찾는다.")]
    public string targetPegName;

    [Tooltip("에디터 미리보기/폴백용 Peg 위치")]
    public Vector2 pegFallbackPosition;

    [Tooltip("true = 시계방향, false = 반시계방향")]
    public bool isClockwise = true;

    [Tooltip("감을 바퀴 수 (1=한 바퀴, 0.5=반 바퀴, 0.25=1/4 바퀴)")]
    [Min(0.01f)]
    public float wrapCount = 1f;

    [Tooltip("Wait 액션 시 제자리에 멈춰 대기할 시간 (초)")]
    public float waitDuration = 1f;

    [Tooltip("Peg 공전 시 중심에서 떨어질 거리 여유")]
    public float wrapOrbitPadding = 0.45f;

    // [추가] Wait 액션 생성용 팩토리 메서드
    public static RopePathAction Wait(float duration = 1f)
    {
        return new RopePathAction
        {
            actionType = RopePathActionType.Wait,
            waitDuration = Mathf.Max(0.01f, duration)
        };
    }

    public static RopePathAction MoveTo(Vector2 position)
    {
        return new RopePathAction
        {
            actionType = RopePathActionType.MoveToPoint,
            targetPosition = position,
            wrapCount = 1f
        };
    }

    public static RopePathAction WrapPeg(Peg peg, bool clockwise, float wraps)
    {
        return new RopePathAction
        {
            actionType = RopePathActionType.WrapAroundPeg,
            targetPegName = peg != null ? peg.name : string.Empty,
            pegFallbackPosition = peg != null ? peg.Center : Vector2.zero,
            targetPosition = peg != null ? peg.Center : Vector2.zero,
            isClockwise = clockwise,
            wrapCount = Mathf.Max(0.01f, wraps)
        };
    }

    public static RopePathAction LoopPeg(Peg peg, bool clockwise, float wraps)
    {
        var action = WrapPeg(peg, clockwise, wraps);
        action.actionType = RopePathActionType.LoopPeg;
        return action;
    }
}

/// <summary>스테이지 시작 위치와 밧줄 세팅 경로 데이터.</summary>
[CreateAssetMenu(fileName = "StageData", menuName = "Rope/Stage Data", order = 0)]
public class StageData : ScriptableObject
{
    [Header("Player Spawn")]
    public Vector2 playerA_StartPos = new Vector2(-1.5f, 0f);
    public Vector2 playerB_StartPos = new Vector2(-0.5f, 0f);

    [Header("Rope Setup Path (Player B walks)")]
    public List<RopePathAction> pathActions = new List<RopePathAction>();

    [Header("Setup Tuning")]
    [Tooltip("세팅 중 Player B 이동 속도")]
    public float setupMoveSpeed = 6f;

    
}