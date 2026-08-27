using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// StageData 경로를 따라 Player B를 이동시키며 밧줄을 감고,
/// 로딩 UI / 입력 잠금을 제어한다.
/// </summary>
[DefaultExecutionOrder(50)]
public class StageInitializer : MonoBehaviour
{
    [Header("Data")]
    [SerializeField] StageData stageData;

    [Header("Scene References")]
    [SerializeField] PlayerManager playerManager;
    [SerializeField] RopeSystem rope;
    [SerializeField] PegManager pegManager;
    [SerializeField] LoadingUI loadingUI;
    [SerializeField] CanvasIngame canvasIngame;

    [Header("Options")]
    [Tooltip("true면 pathActions를 Player B(Player2)가 수행 (권장). false면 Player A.")]
    [SerializeField] bool ropeCarrierIsPlayerB = true;
    [SerializeField] bool autoStartOnPlay = true;
    [Tooltip("이전 방식의 로프 감기 시작 연출을 실행할지 여부")]
    [SerializeField] bool playRopeSetupPath = false;
    [SerializeField] bool clearPegWrapOnStartFlags = true;

    public bool IsSetupComplete { get; private set; }
    public bool IsSettingUp { get; private set; }

    void Awake()
    {
        if (playerManager != null)
        {
            if (playerManager.Player1 != null)
                playerManager.Player1.SetInputEnabled(false);
            if (playerManager.Player2 != null)
                playerManager.Player2.SetInputEnabled(false);
        }
    }

    void Start()
    {
        if (autoStartOnPlay)
            StartCoroutine(RunStageSetup());
    }

    public void StartStageSetup()
    {
        if (IsSettingUp)
            return;
        StartCoroutine(RunStageSetup());
    }

    IEnumerator RunStageSetup()
    {
        IsSettingUp = true;
        IsSetupComplete = false;

        if (!ValidateRefs())
        {
            IsSettingUp = false;
            yield break;
        }

        PlayerController playerA = playerManager.Player1;
        PlayerController playerB = playerManager.Player2;
        PlayerController carrier = ropeCarrierIsPlayerB ? playerB : playerA;
        PlayerController anchor = ropeCarrierIsPlayerB ? playerA : playerB;

        playerA.SetInputEnabled(false);
        playerB.SetInputEnabled(false);
        if (loadingUI != null && playRopeSetupPath)
            loadingUI.Show("Setting rope...");

        if (clearPegWrapOnStartFlags)
            ClearPegInitialWrapFlags();

        Vector2 aPos = stageData.playerA_StartPos;
        Vector2 bPos = stageData.playerB_StartPos;
        playerA.TeleportTo(aPos);
        playerB.TeleportTo(bPos);

        // Transform에서 Rigidbody2D(Body) 바인딩으로 수정
        rope.SetPlayers(playerA.Body, playerB.Body);
        if (pegManager != null)
            rope.SetPegs(pegManager.Pegs);

        rope.BeginStageSetup();
        rope.ForceRebuildRope();

        yield return null;

        if (playRopeSetupPath)
        {
            float speed = Mathf.Max(0.5f, stageData.setupMoveSpeed);
            IReadOnlyList<RopePathAction> actions = stageData.pathActions;
            if (actions != null)
            {
                for (int i = 0; i < actions.Count; i++)
                {
                    RopePathAction action = actions[i];
                    if (action == null)
                        continue;

                    if (loadingUI != null)
                        loadingUI.Show($"Setting rope... ({i + 1}/{actions.Count})");

                    yield return ExecuteAction(action, carrier, anchor, speed);
                }
            }
        }

        rope.EndStageSetup();

        if (loadingUI != null)
            loadingUI.Hide();

        
        CanvasIngame.Instance.GameReady();

        playerA.SetInputEnabled(true);
        playerB.SetInputEnabled(true);

        IsSetupComplete = true;
        IsSettingUp = false;
    }

    IEnumerator ExecuteAction(RopePathAction action, PlayerController carrier, PlayerController anchor, float speed)
    {
        switch (action.actionType)
        {
            case RopePathActionType.MoveToPoint:
                yield return MoveCarrierTo(carrier, action.targetPosition, speed);
                break;

            case RopePathActionType.WrapAroundPeg:
                yield return OrbitPeg(carrier, action, speed, figureEight: false);
                break;

            case RopePathActionType.LoopPeg:
                yield return OrbitPeg(carrier, action, speed, figureEight: true);
                break;
            case RopePathActionType.Wait:
                // [핵심] 지정된 시간만큼 플레이어 이동을 멈추고 물리 연산만 돌아가게 함
                yield return new WaitForSeconds(action.waitDuration);
                break;
        }
    }

    IEnumerator MoveCarrierTo(PlayerController carrier, Vector2 target, float speed)
    {
        while (true)
        {
            Vector2 pos = carrier.Body.position;
            Vector2 delta = target - pos;
            float dist = delta.magnitude;
            if (dist <= 0.02f)
            {
                carrier.TeleportTo(target);
                yield break;
            }

            float step = speed * Time.deltaTime;
            Vector2 next = dist <= step ? target : pos + delta / dist * step;
            carrier.TeleportTo(next);
            yield return null;
        }
    }

    IEnumerator OrbitPeg(PlayerController carrier, RopePathAction action, float speed, bool figureEight)
    {
        Peg peg = ResolvePeg(action);
        Vector2 center = peg != null ? peg.Center : action.pegFallbackPosition;
        if (center.sqrMagnitude < 1e-8f && peg == null)
        {
            Debug.LogWarning($"StageInitializer: Peg '{action.targetPegName}' not found.", this);
            yield break;
        }

        float pegRadius = 0.5f;
        if (peg != null && peg.Collider != null)
            pegRadius = Mathf.Max(peg.Collider.bounds.extents.x, peg.Collider.bounds.extents.y);

        float orbitRadius = pegRadius + Mathf.Max(0.1f, action.wrapOrbitPadding);
        float wraps = Mathf.Max(0.01f, action.wrapCount);
        float sign = action.isClockwise ? -1f : 1f;

        Vector2 start = carrier.Body.position;
        Vector2 fromCenter = start - center;
        if (fromCenter.sqrMagnitude < 1e-6f)
            fromCenter = Vector2.right;
        float startAngle = Mathf.Atan2(fromCenter.y, fromCenter.x);

        Vector2 approach = center + fromCenter.normalized * orbitRadius;
        yield return MoveCarrierTo(carrier, approach, speed);
        startAngle = Mathf.Atan2((approach - center).y, (approach - center).x);

        if (figureEight)
        {
            yield return OrbitAngle(carrier, center, orbitRadius, startAngle, sign, wraps, speed);
            float midAngle = startAngle + sign * wraps * Mathf.PI * 2f;
            yield return OrbitAngle(carrier, center, orbitRadius, midAngle, -sign, wraps, speed);
        }
        else
        {
            yield return OrbitAngle(carrier, center, orbitRadius, startAngle, sign, wraps, speed);
        }
    }

    IEnumerator OrbitAngle(
        PlayerController carrier,
        Vector2 center,
        float radius,
        float startAngle,
        float sign,
        float wraps,
        float speed)
    {
        float totalAngle = wraps * Mathf.PI * 2f;
        float traveled = 0f;
        float angularSpeed = speed / Mathf.Max(0.1f, radius);

        while (traveled < totalAngle)
        {
            float step = angularSpeed * Time.deltaTime;
            if (traveled + step > totalAngle)
                step = totalAngle - traveled;
            traveled += step;

            float ang = startAngle + sign * traveled;
            Vector2 pos = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius;
            carrier.TeleportTo(pos);
            yield return null;
        }
    }

    Peg ResolvePeg(RopePathAction action)
    {
        if (action == null || string.IsNullOrEmpty(action.targetPegName))
            return null;

        if (pegManager != null)
        {
            foreach (Transform t in pegManager.Pegs)
            {
                if (t != null && t.name == action.targetPegName)
                    return t.GetComponent<Peg>();
            }
        }

        GameObject go = GameObject.Find(action.targetPegName);
        return go != null ? go.GetComponent<Peg>() : null;
    }

    void ClearPegInitialWrapFlags()
    {
        if (pegManager == null)
            return;

        foreach (Transform t in pegManager.Pegs)
        {
            if (t == null)
                continue;
            Peg peg = t.GetComponent<Peg>();
            if (peg != null)
                peg.SetWrapTurnsOnStart(0);
        }
    }

    bool ValidateRefs()
    {
        if (stageData == null)
        {
            Debug.LogError("StageInitializer: StageData is missing.", this);
            return false;
        }
        if (playerManager == null || playerManager.Player1 == null || playerManager.Player2 == null)
        {
            Debug.LogError("StageInitializer: PlayerManager references are incomplete.", this);
            return false;
        }
        if (rope == null)
        {
            Debug.LogError("StageInitializer: RopeSystem is missing.", this);
            return false;
        }
        return true;
    }
}
