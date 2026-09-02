using UnityEngine;

/// <summary>
/// 에디터에서 캡처해 둔 밧줄 레이아웃을 복원하고, 입력 잠금을 제어한다.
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

    [Header("Options")]
    [SerializeField] bool autoStartOnPlay = true;
    [Tooltip("이전 방식의 로프 감기 시작 연출을 실행할지 여부")]
    [SerializeField] bool playRopeSetupPath = false;
    [SerializeField] bool clearPegWrapOnStartFlags = true;

    [Header("Capture")]
    [Tooltip("에디터에서 밧줄을 배치한 뒤 이 키를 누르면 현재 플레이어/밧줄 상태를 stageData에 저장한다.")]
    [SerializeField] UnityEngine.InputSystem.Key captureKey = UnityEngine.InputSystem.Key.C;
    [Tooltip("false면 캡처 단축키 비활성 (플레이 중 실수로 덮어쓰는 것 방지).")]
    [SerializeField] bool enableCaptureShortcut = true;

    [Header("Editor Preview")]
    [Tooltip("Scene 뷰에 StageData의 시작 위치와 저장된 밧줄 경로를 표시합니다.")]
    [SerializeField] bool showStageDataPreview = true;
    [SerializeField, Min(0.05f)] float previewMarkerRadius = 0.5f;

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
            Setup();
    }

    public void StartStageSetup()
    {
        if (IsSettingUp)
            return;
        Setup();
    }

    void Setup()
    {
        IsSettingUp = true;
        IsSetupComplete = false;

        if (!ValidateRefs() || playerManager == null)
        {
            IsSettingUp = false;
            return;
        }

        PlayerController playerA = playerManager.Player1;
        PlayerController playerB = playerManager.Player2;

        playerA.SetInputEnabled(false);
        playerB.SetInputEnabled(false);

        if (clearPegWrapOnStartFlags)
            ClearPegInitialWrapFlags();

        // Transform에서 Rigidbody2D(Body) 바인딩으로 수정
        rope.SetPlayers(playerA.Body, playerB.Body);
        if (pegManager != null)
            rope.SetPegs(pegManager.Pegs);

        rope.BeginStageSetup();
        rope.ForceRebuildRope();

        bool hasCapture = stageData != null
            && stageData.capturedRopePath != null
            && stageData.capturedRopePath.Length >= 2;

        if (hasCapture)
        {
            playerA.TeleportTo(stageData.playerA_StartPos);
            playerB.TeleportTo(stageData.playerB_StartPos);
            rope.RestoreRopePath(stageData.capturedRopePath);
        }
        else
        {
            // 캡처된 레이아웃이 없으면 기본 스폰 위치에 직선 밧줄로 배치한다.
            Debug.LogWarning("StageInitializer: 캡처된 밧줄 레이아웃이 없습니다. 스폰 위치에 직선으로 배치합니다.", this);
            playerA.TeleportTo(stageData != null ? stageData.playerA_StartPos : playerA.Body.position);
            playerB.TeleportTo(stageData != null ? stageData.playerB_StartPos : playerB.Body.position);
            rope.ForceRebuildRope();
        }

        rope.EndStageSetup();

        if (CanvasIngame.Instance != null)
            CanvasIngame.Instance.GameReady();

        playerA.SetInputEnabled(true);
        playerB.SetInputEnabled(true);

        IsSetupComplete = true;
        IsSettingUp = false;
    }

    void Update()
    {
#if UNITY_EDITOR
        if (enableCaptureShortcut)
        {
            UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard[captureKey].wasPressedThisFrame)
                CaptureRopeLayout();
        }
#endif
    }

    /// <summary>
    /// 현재 플레이어 위치와 밧줄 폴리라인을 stageData에 저장한다.
    /// 인게임에서 플레이어를 움직여 밧줄을 원하는 모양으로 배치한 뒤 호출한다.
    /// </summary>
    public void CaptureRopeLayout()
    {
        if (stageData == null || rope == null || playerManager == null)
            return;
        if (playerManager.Player1 == null || playerManager.Player2 == null)
            return;

        Vector2[] path = rope.CaptureRopePath();

        // 아직 밧줄 폴리라인이 유효하지 않으면(0개/1개뿐) 캡처하지 않는다.
        // 캡처를 덮어쓰기 전이라면 기존 저장값을 보존한다.
        if (path == null || path.Length < 2)
        {
            Debug.LogWarning("StageInitializer: 밧줄 폴리라인이 아직 없습니다. 캡처를 건너뜁니다.", this);
            return;
        }

        stageData.playerA_StartPos = playerManager.Player1.Body.position;
        stageData.playerB_StartPos = playerManager.Player2.Body.position;
        stageData.capturedRopePath = path;
        Debug.Log($"StageInitializer: 밧줄 레이아웃 캡처 완료. (포인트 {path.Length}개)", this);

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(stageData);
        UnityEditor.AssetDatabase.SaveAssets();
#endif
    }

    /// <summary>캡처된 레이아웃을 지워 기본 스폰/직선 배치로 되돌린다.</summary>
    public void ClearCapture()
    {
        if (stageData == null)
            return;

        stageData.capturedRopePath = new Vector2[0];
        Debug.Log("StageInitializer: 캡처된 레이아웃을 지웠습니다.", this);

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(stageData);
        UnityEditor.AssetDatabase.SaveAssets();
#endif
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        if (!showStageDataPreview || stageData == null)
            return;

        Vector3 playerAPosition = new Vector3(
            stageData.playerA_StartPos.x,
            stageData.playerA_StartPos.y,
            0f);
        Vector3 playerBPosition = new Vector3(
            stageData.playerB_StartPos.x,
            stageData.playerB_StartPos.y,
            0f);

        DrawStartPosition(
            playerAPosition,
            new Color(0.2f, 0.85f, 1f, 0.95f),
            $"Player A  ({playerAPosition.x:0.##}, {playerAPosition.y:0.##})");
        DrawStartPosition(
            playerBPosition,
            new Color(1f, 0.45f, 0.25f, 0.95f),
            $"Player B  ({playerBPosition.x:0.##}, {playerBPosition.y:0.##})");

        Vector2[] ropePath = stageData.capturedRopePath;
        if (ropePath == null || ropePath.Length < 2)
            return;

        UnityEditor.Handles.color = new Color(1f, 0.85f, 0.15f, 0.9f);
        for (int i = 1; i < ropePath.Length; i++)
        {
            Vector3 from = new Vector3(ropePath[i - 1].x, ropePath[i - 1].y, 0f);
            Vector3 to = new Vector3(ropePath[i].x, ropePath[i].y, 0f);
            UnityEditor.Handles.DrawAAPolyLine(3f, from, to);
        }
    }

    void DrawStartPosition(Vector3 position, Color color, string label)
    {
        UnityEditor.Handles.color = color;
        UnityEditor.Handles.DrawSolidDisc(position, Vector3.forward, previewMarkerRadius);
        UnityEditor.Handles.DrawWireDisc(position, Vector3.forward, previewMarkerRadius * 1.35f);
        UnityEditor.Handles.Label(
            position + Vector3.up * (previewMarkerRadius + 0.25f),
            label);
    }
#endif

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
