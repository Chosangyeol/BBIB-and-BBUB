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
        clockwiseDefault = EditorGUILayout.Toggle(new GUIContent("Clockwise (default)", "No=CCW, Yes=CW"), clockwiseDefault);
        wrapCountDefault = Mathf.Max(0.01f, EditorGUILayout.FloatField("Wrap Count (default)", wrapCountDefault));
        orbitPreviewRadius = EditorGUILayout.FloatField("Scene Orbit Preview Radius", orbitPreviewRadius);
        wrapOrbitPadding = EditorGUILayout.FloatField("Wrap Orbit Padding", wrapOrbitPadding);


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
            if (GUILayout.Button("Add WrapAroundPeg (selection)"))
                AddWrapActionsFromSelection(RopePathActionType.WrapAroundPeg);
            if (GUILayout.Button("Add LoopPeg (selection)"))
                AddWrapActionsFromSelection(RopePathActionType.LoopPeg);
        }

        if (GUILayout.Button("Add MoveToPoint at Scene Camera Focus"))
        {
            Vector3 pivot = SceneView.lastActiveSceneView != null
                ? SceneView.lastActiveSceneView.pivot
                : Vector3.zero;
            stageData.pathActions.Add(RopePathAction.MoveTo(new Vector2(pivot.x, pivot.y)));
            MarkDirty();
        }
    }

    void DrawPresetPanel()
    {
        EditorGUILayout.LabelField("Presets", EditorStyles.boldLabel);
        Peg[] selectedPegs = GetSelectedPegs();

        using (new EditorGUI.DisabledScope(selectedPegs.Length == 0))
        {
            if (GUILayout.Button("Preset: Peg 1바퀴 감기"))
            {
                foreach (Peg peg in selectedPegs)
                    stageData.pathActions.Add(RopePathAction.WrapPeg(peg, clockwiseDefault, 1f));
                MarkDirty();
            }

            if (GUILayout.Button("Preset: Peg 반바퀴 감기"))
            {
                foreach (Peg peg in selectedPegs)
                    stageData.pathActions.Add(RopePathAction.WrapPeg(peg, clockwiseDefault, 0.5f));
                MarkDirty();
            }

            if (GUILayout.Button("Preset: Peg 1/4바퀴 감기"))
            {
                foreach (Peg peg in selectedPegs)
                    stageData.pathActions.Add(RopePathAction.WrapPeg(peg, clockwiseDefault, 0.25f));
                MarkDirty();
            }

            if (GUILayout.Button("Preset: Peg 2바퀴 감기"))
            {
                foreach (Peg peg in selectedPegs)
                    stageData.pathActions.Add(RopePathAction.WrapPeg(peg, clockwiseDefault, 2f));
                MarkDirty();
            }

            if (GUILayout.Button("Preset: S자 통과 (선택 Peg 순서)"))
            {
                AddSPathPreset(selectedPegs);
                MarkDirty();
            }

            if (GUILayout.Button("Preset: 8자 감기 (첫 Peg)"))
            {
                Peg peg = selectedPegs[0];
                stageData.pathActions.Add(RopePathAction.LoopPeg(peg, clockwiseDefault, 1f));
                MarkDirty();
            }

            if (GUILayout.Button("Preset: 2초 정지 (마무리용)"))
            {
                stageData.pathActions.Add(RopePathAction.Wait(2f));
                MarkDirty();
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
            if (GUILayout.Button("Clear All"))
            {
                stageData.pathActions.Clear();
                MarkDirty();
            }
            if (GUILayout.Button("Capture Spawns From Scene Players"))
                CaptureSpawnsFromScene();
        }

        listScroll = EditorGUILayout.BeginScrollView(listScroll);
        for (int i = 0; i < stageData.pathActions.Count; i++)
        {
            RopePathAction action = stageData.pathActions[i];
            if (action == null)
                continue;

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"#{i}", GUILayout.Width(28));
            action.actionType = (RopePathActionType)EditorGUILayout.EnumPopup(action.actionType);
            if (GUILayout.Button("▲", GUILayout.Width(24)) && i > 0)
            {
                (stageData.pathActions[i - 1], stageData.pathActions[i]) =
                    (stageData.pathActions[i], stageData.pathActions[i - 1]);
                MarkDirty();
            }
            if (GUILayout.Button("▼", GUILayout.Width(24)) && i < stageData.pathActions.Count - 1)
            {
                (stageData.pathActions[i + 1], stageData.pathActions[i]) =
                    (stageData.pathActions[i], stageData.pathActions[i + 1]);
                MarkDirty();
            }
            if (GUILayout.Button("X", GUILayout.Width(24)))
            {
                stageData.pathActions.RemoveAt(i);
                MarkDirty();
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                break;
            }
            EditorGUILayout.EndHorizontal();

            if (action.actionType == RopePathActionType.MoveToPoint)
            {
                action.targetPosition = EditorGUILayout.Vector2Field("Target", action.targetPosition);
            }
            else if (action.actionType == RopePathActionType.Wait)
            {
                // [추가] Wait 타입일 때 대기 시간 입력 필드 노출
                action.waitDuration = Mathf.Max(0.01f, EditorGUILayout.FloatField("Wait Duration (Sec)", action.waitDuration));
            }
            else
            {
                action.targetPegName = EditorGUILayout.TextField("Peg Name", action.targetPegName);
                action.pegFallbackPosition = EditorGUILayout.Vector2Field("Peg Fallback Pos", action.pegFallbackPosition);
                action.isClockwise = EditorGUILayout.Toggle("Clockwise", action.isClockwise);
                action.wrapCount = Mathf.Max(0.01f, EditorGUILayout.FloatField("Wrap Count", action.wrapCount));
            }

            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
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
