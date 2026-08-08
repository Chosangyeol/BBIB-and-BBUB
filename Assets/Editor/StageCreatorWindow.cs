using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Stage Creator
/// StageData 경로 편집, Peg 선택→액션 추가, 프리셋, Scene 경로 시각화.
/// </summary>
public class StageCreatorWindow : EditorWindow
{
    const float CompactButtonWidth = 24f;
    const float FieldLabelWidth = 46f;

    static readonly GUIContent MoveUpContent = new GUIContent("▲", "한 단계 위로 이동");
    static readonly GUIContent MoveDownContent = new GUIContent("▼", "한 단계 아래로 이동");
    static readonly GUIContent DeleteContent = new GUIContent("X", "이 단계 삭제");

    StageData stageData;
    Vector2 listScroll;
    bool clockwiseDefault = true;
    float wrapCountDefault = 1f;
    float orbitPreviewRadius = 1.2f;
    float wrapOrbitPadding = 0.45f;

    readonly List<Vector3> previewPolyline = new List<Vector3>(64);

    [MenuItem("Tools/Stage Creator")]
    public static void Open()
    {
        var window = GetWindow<StageCreatorWindow>("Stage Creator");
        window.minSize = new Vector2(420, 520);
        window.Show();
    }

    void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
    }

    void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Rope Stage Creator", EditorStyles.boldLabel);
        EditorGUILayout.Space(4);

        stageData = (StageData)EditorGUILayout.ObjectField("Stage Data", stageData, typeof(StageData), false);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("New StageData Asset"))
                CreateNewStageData();
            using (new EditorGUI.DisabledScope(stageData == null))
            {
                if (GUILayout.Button("Save"))
                    SaveStageData();
            }
        }

        if (stageData == null)
        {
            EditorGUILayout.HelpBox("StageData 에셋을 할당하거나 새로 만드세요.", MessageType.Info);
            return;
        }

        Undo.RecordObject(stageData, "Edit Stage Data");

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Spawn Positions", EditorStyles.boldLabel);
        stageData.playerA_StartPos = EditorGUILayout.Vector2Field("Player A Start", stageData.playerA_StartPos);
        stageData.playerB_StartPos = EditorGUILayout.Vector2Field("Player B Start", stageData.playerB_StartPos);
        stageData.setupMoveSpeed = EditorGUILayout.FloatField("Setup Move Speed", stageData.setupMoveSpeed);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Action Defaults", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("기본 방향", GUILayout.Width(64));
            DrawDirectionButtons(ref clockwiseDefault);
            EditorGUILayout.LabelField("회전 수", GUILayout.Width(48));
            wrapCountDefault = Mathf.Max(0.01f, EditorGUILayout.FloatField(wrapCountDefault, GUILayout.MinWidth(44)));
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            orbitPreviewRadius = EditorGUILayout.FloatField("미리보기 반경", orbitPreviewRadius);
            wrapOrbitPadding = EditorGUILayout.FloatField("회전 여유", wrapOrbitPadding);
        }


        EditorGUILayout.Space(8);
        DrawPegTools();
        EditorGUILayout.Space(8);
        DrawPresetPanel();
        EditorGUILayout.Space(8);
        DrawActionList();

        if (GUI.changed)
            EditorUtility.SetDirty(stageData);
    }

    void DrawPegTools()
    {
        EditorGUILayout.LabelField("Peg → Action", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Scene에서 Peg를 선택한 뒤 버튼을 누르면 pathActions에 감김 노드가 추가됩니다.", MessageType.None);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(new GUIContent("감기 추가", "선택한 Peg에 감기 단계 추가"), EditorStyles.miniButtonLeft))
                AddWrapActionsFromSelection(RopePathActionType.WrapAroundPeg);
            if (GUILayout.Button(new GUIContent("루프 추가", "선택한 Peg에 루프 단계 추가"), EditorStyles.miniButtonMid))
                AddWrapActionsFromSelection(RopePathActionType.LoopPeg);
            if (GUILayout.Button(new GUIContent("카메라 위치", "Scene 카메라 중심에 이동 단계 추가"), EditorStyles.miniButtonRight))
            {
                Vector3 pivot = SceneView.lastActiveSceneView != null
                    ? SceneView.lastActiveSceneView.pivot
                    : Vector3.zero;
                stageData.pathActions.Add(RopePathAction.MoveTo(new Vector2(pivot.x, pivot.y)));
                MarkDirty();
            }
        }
    }

    void DrawPresetPanel()
    {
        EditorGUILayout.LabelField("Presets", EditorStyles.boldLabel);
        Peg[] selectedPegs = GetSelectedPegs();

        using (new EditorGUI.DisabledScope(selectedPegs.Length == 0))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("1/4바퀴", EditorStyles.miniButtonLeft))
                    AddWrapPreset(selectedPegs, 0.25f);
                if (GUILayout.Button("1/2바퀴", EditorStyles.miniButtonMid))
                    AddWrapPreset(selectedPegs, 0.5f);
                if (GUILayout.Button("1바퀴", EditorStyles.miniButtonMid))
                    AddWrapPreset(selectedPegs, 1f);
                if (GUILayout.Button("2바퀴", EditorStyles.miniButtonRight))
                    AddWrapPreset(selectedPegs, 2f);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("S자", "선택한 Peg 순서대로 S자 경로 추가"), EditorStyles.miniButtonLeft))
                {
                    AddSPathPreset(selectedPegs);
                    MarkDirty();
                }
                if (GUILayout.Button(new GUIContent("8자", "첫 번째 Peg에 8자 루프 추가"), EditorStyles.miniButtonMid))
                {
                    Peg peg = selectedPegs[0];
                    stageData.pathActions.Add(RopePathAction.LoopPeg(peg, clockwiseDefault, 1f));
                    MarkDirty();
                }
                if (GUILayout.Button(new GUIContent("2초 정지", "마무리용 대기 단계 추가"), EditorStyles.miniButtonRight))
                {
                    stageData.pathActions.Add(RopePathAction.Wait(2f));
                    MarkDirty();
                }
            }
        }

        if (selectedPegs.Length == 0)
            EditorGUILayout.HelpBox("프리셋은 Scene에서 Peg를 하나 이상 선택해야 합니다.", MessageType.Warning);
    }

    void DrawActionList()
    {
        EditorGUILayout.LabelField($"Path Actions ({stageData.pathActions.Count})", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(new GUIContent("전체 삭제", "모든 경로 단계 삭제"), EditorStyles.miniButtonLeft))
            {
                stageData.pathActions.Clear();
                MarkDirty();
            }
            if (GUILayout.Button(new GUIContent("시작 위치 가져오기", "Scene의 Player1/2 위치 적용"), EditorStyles.miniButtonRight))
                CaptureSpawnsFromScene();
        }

        listScroll = EditorGUILayout.BeginScrollView(listScroll);
        for (int i = 0; i < stageData.pathActions.Count; i++)
        {
            RopePathAction action = stageData.pathActions[i];
            if (action == null)
                continue;

            using (new EditorGUILayout.VerticalScope("box"))
            {
                if (DrawActionHeader(action, i))
                    break;

                DrawActionDetails(action);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    bool DrawActionHeader(RopePathAction action, int index)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"#{index + 1}", EditorStyles.miniBoldLabel, GUILayout.Width(30));
            action.actionType = (RopePathActionType)EditorGUILayout.EnumPopup(action.actionType, GUILayout.MinWidth(110));

            using (new EditorGUI.DisabledScope(index == 0))
            {
                if (GUILayout.Button(MoveUpContent, EditorStyles.miniButtonLeft, GUILayout.Width(CompactButtonWidth)))
                {
                    (stageData.pathActions[index - 1], stageData.pathActions[index]) =
                        (stageData.pathActions[index], stageData.pathActions[index - 1]);
                    MarkDirty();
                }
            }

            using (new EditorGUI.DisabledScope(index == stageData.pathActions.Count - 1))
            {
                if (GUILayout.Button(MoveDownContent, EditorStyles.miniButtonMid, GUILayout.Width(CompactButtonWidth)))
                {
                    (stageData.pathActions[index + 1], stageData.pathActions[index]) =
                        (stageData.pathActions[index], stageData.pathActions[index + 1]);
                    MarkDirty();
                }
            }

            if (GUILayout.Button(DeleteContent, EditorStyles.miniButtonRight, GUILayout.Width(CompactButtonWidth)))
            {
                stageData.pathActions.RemoveAt(index);
                MarkDirty();
                return true;
            }
        }

        return false;
    }

    void DrawActionDetails(RopePathAction action)
    {
        if (action.actionType == RopePathActionType.MoveToPoint)
        {
            DrawVector2Row("목표", ref action.targetPosition);
            return;
        }

        if (action.actionType == RopePathActionType.Wait)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("대기", GUILayout.Width(FieldLabelWidth));
                action.waitDuration = Mathf.Max(0.01f, EditorGUILayout.FloatField(action.waitDuration));
                EditorGUILayout.LabelField("초", GUILayout.Width(18));
            }
            return;
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("Peg", GUILayout.Width(FieldLabelWidth));
            action.targetPegName = EditorGUILayout.TextField(action.targetPegName);
        }

        DrawVector2Row("위치", ref action.pegFallbackPosition);

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("방향", GUILayout.Width(FieldLabelWidth));
            DrawDirectionButtons(ref action.isClockwise);
            EditorGUILayout.LabelField("회전 수", GUILayout.Width(48));
            action.wrapCount = Mathf.Max(0.01f, EditorGUILayout.FloatField(action.wrapCount, GUILayout.MinWidth(44)));
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Space(FieldLabelWidth);
            if (GUILayout.Button("1/4", EditorStyles.miniButtonLeft))
                action.wrapCount = 0.25f;
            if (GUILayout.Button("1/2", EditorStyles.miniButtonMid))
                action.wrapCount = 0.5f;
            if (GUILayout.Button("1", EditorStyles.miniButtonMid))
                action.wrapCount = 1f;
            if (GUILayout.Button("2", EditorStyles.miniButtonRight))
                action.wrapCount = 2f;
        }
    }

    static void DrawVector2Row(string label, ref Vector2 value)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(label, GUILayout.Width(FieldLabelWidth));
            value = EditorGUILayout.Vector2Field(GUIContent.none, value);
        }
    }

    static void DrawDirectionButtons(ref bool isClockwise)
    {
        if (GUILayout.Toggle(!isClockwise, new GUIContent("반시계", "반시계 방향"), EditorStyles.miniButtonLeft, GUILayout.Width(48)))
            isClockwise = false;
        if (GUILayout.Toggle(isClockwise, new GUIContent("시계", "시계 방향"), EditorStyles.miniButtonRight, GUILayout.Width(48)))
            isClockwise = true;
    }

    void AddWrapPreset(Peg[] pegs, float wrapCount)
    {
        foreach (Peg peg in pegs)
            stageData.pathActions.Add(RopePathAction.WrapPeg(peg, clockwiseDefault, wrapCount));
        MarkDirty();
    }

    void AddWrapActionsFromSelection(RopePathActionType type)
    {
        Peg[] pegs = GetSelectedPegs();
        if (pegs.Length == 0)
        {
            EditorUtility.DisplayDialog("Stage Creator", "Peg 컴포넌트가 있는 오브젝트를 선택하세요.", "OK");
            return;
        }

        foreach (Peg peg in pegs)
        {
            RopePathAction action = type == RopePathActionType.LoopPeg
                ? RopePathAction.LoopPeg(peg, clockwiseDefault, wrapCountDefault)
                : RopePathAction.WrapPeg(peg, clockwiseDefault, wrapCountDefault);
            stageData.pathActions.Add(action);
        }
        MarkDirty();
    }

    void AddSPathPreset(Peg[] pegs)
    {
        if (pegs.Length == 0)
            return;

        // S자: 시작 → Peg0 옆 → Peg0 감기 → Peg1 옆 → Peg1 반대방향 감기 ...
        Vector2 cursor = stageData.playerB_StartPos;
        for (int i = 0; i < pegs.Length; i++)
        {
            Peg peg = pegs[i];
            Vector2 center = peg.Center;
            Vector2 side = center + Vector2.Perpendicular((center - cursor).normalized) * orbitPreviewRadius;
            if ((center - cursor).sqrMagnitude < 1e-6f)
                side = center + Vector2.right * orbitPreviewRadius;

            stageData.pathActions.Add(RopePathAction.MoveTo(side));
            bool cw = (i % 2 == 0) ? clockwiseDefault : !clockwiseDefault;
            stageData.pathActions.Add(RopePathAction.WrapPeg(peg, cw, 1f));
            cursor = side;
        }
    }

    void CaptureSpawnsFromScene()
    {
        PlayerManager pm = Object.FindAnyObjectByType<PlayerManager>();
        if (pm == null || pm.Player1 == null || pm.Player2 == null)
        {
            EditorUtility.DisplayDialog("Stage Creator", "Scene에 PlayerManager와 Player1/2가 필요합니다.", "OK");
            return;
        }

        stageData.playerA_StartPos = pm.Player1.transform.position;
        stageData.playerB_StartPos = pm.Player2.transform.position;
        MarkDirty();
    }

    void CreateNewStageData()
    {
        string path = EditorUtility.SaveFilePanelInProject(
            "Create Stage Data",
            "StageData",
            "asset",
            "Select location for StageData asset",
            "Assets/ScriptableObjects/Stages");
        if (string.IsNullOrEmpty(path))
            return;

        StageData asset = CreateInstance<StageData>();
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        stageData = asset;
        EditorGUIUtility.PingObject(asset);
    }

    void SaveStageData()
    {
        if (stageData == null)
            return;
        EditorUtility.SetDirty(stageData);
        AssetDatabase.SaveAssets();
        if (!Application.isPlaying)
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }

    void MarkDirty()
    {
        if (stageData != null)
            EditorUtility.SetDirty(stageData);
        Repaint();
        SceneView.RepaintAll();
    }

    static Peg[] GetSelectedPegs()
    {
        var list = new List<Peg>();
        foreach (GameObject go in Selection.gameObjects)
        {
            Peg peg = go.GetComponent<Peg>();
            if (peg != null)
                list.Add(peg);
        }
        return list.ToArray();
    }

    void OnSceneGUI(SceneView sceneView)
    {
        if (stageData == null)
            return;

        Handles.color = new Color(0.3f, 0.8f, 1f, 0.9f);
        Handles.DrawSolidDisc(stageData.playerA_StartPos, Vector3.forward, 0.12f);
        Handles.Label(stageData.playerA_StartPos + Vector2.up * 0.25f, "A");

        Handles.color = new Color(1f, 0.45f, 0.35f, 0.9f);
        Handles.DrawSolidDisc(stageData.playerB_StartPos, Vector3.forward, 0.12f);
        Handles.Label(stageData.playerB_StartPos + Vector2.up * 0.25f, "B");

        BuildPreviewPolyline();
        if (previewPolyline.Count >= 2)
        {
            Handles.color = new Color(1f, 0.9f, 0.2f, 0.95f);
            Handles.DrawAAPolyLine(4f, previewPolyline.ToArray());
            DrawPathArrows(previewPolyline);
        }

        Handles.color = new Color(1f, 0.6f, 0.1f, 0.35f);
        foreach (RopePathAction action in stageData.pathActions)
        {
            if (action == null)
                continue;
            if (action.actionType == RopePathActionType.MoveToPoint)
                continue;

            Vector2 center = ResolvePegCenter(action);
            Handles.DrawWireDisc(center, Vector3.forward, orbitPreviewRadius);
            Handles.Label(center + Vector2.up * (orbitPreviewRadius + 0.2f),
                $"{action.actionType} x{action.wrapCount} {(action.isClockwise ? "CW" : "CCW")}");
        }
    }

    void BuildPreviewPolyline()
    {
        previewPolyline.Clear();
        Vector3 cursor = stageData.playerB_StartPos;
        previewPolyline.Add(cursor);

        foreach (RopePathAction action in stageData.pathActions)
        {
            if (action == null)
                continue;
            if (action.actionType == RopePathActionType.Wait)
                continue;
            if (action.actionType == RopePathActionType.MoveToPoint)
            {
                cursor = action.targetPosition;
                previewPolyline.Add(cursor);
                continue;
            }

            Vector2 center = ResolvePegCenter(action);
            float sign = action.isClockwise ? -1f : 1f;
            float wraps = Mathf.Max(0.01f, action.wrapCount);
            if (action.actionType == RopePathActionType.LoopPeg)
                wraps *= 2f;

            Vector2 radial = ((Vector2)cursor - center);
            if (radial.sqrMagnitude < 1e-6f)
                radial = Vector2.right * orbitPreviewRadius;
            else
                radial = radial.normalized * orbitPreviewRadius;

            float startAng = Mathf.Atan2(radial.y, radial.x);
            int samples = Mathf.Max(8, Mathf.CeilToInt(wraps * 24f));
            for (int s = 1; s <= samples; s++)
            {
                float t = s / (float)samples;
                float ang = startAng + sign * t * wraps * Mathf.PI * 2f;
                cursor = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * orbitPreviewRadius;
                previewPolyline.Add(cursor);
            }
        }
    }

    static Vector2 ResolvePegCenter(RopePathAction action)
    {
        if (!string.IsNullOrEmpty(action.targetPegName))
        {
            GameObject go = GameObject.Find(action.targetPegName);
            if (go != null)
            {
                Peg peg = go.GetComponent<Peg>();
                if (peg != null)
                    return peg.Center;
                return go.transform.position;
            }
        }
        return action.pegFallbackPosition;
    }

    static void DrawPathArrows(List<Vector3> points)
    {
        Handles.color = new Color(1f, 0.85f, 0.2f, 0.9f);
        for (int i = 0; i < points.Count - 1; i += 4)
        {
            Vector3 a = points[i];
            Vector3 b = points[Mathf.Min(i + 1, points.Count - 1)];
            Vector3 dir = (b - a);
            if (dir.sqrMagnitude < 1e-8f)
                continue;
            dir.Normalize();
            Vector3 tip = a + dir * 0.35f;
            Vector3 right = Vector3.Cross(Vector3.forward, dir);
            Handles.DrawLine(tip, tip - dir * 0.18f + right * 0.1f);
            Handles.DrawLine(tip, tip - dir * 0.18f - right * 0.1f);
        }
    }
}
