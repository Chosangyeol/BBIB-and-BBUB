using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 3_2 스테이지를 돌진 몬스터 소개용 구성으로 재배치합니다.
/// </summary>
public static class Stage32SceneBuilder
{
    const string ScenePath = "Assets/Scenes/level_3 2.unity";
    const string StageDataPath = "Assets/Scenes/ed_level_3 2.asset";
    const string AutoRunMarkerPath = "Assets/Editor/Stage32SceneBuilder.autorun";

    [InitializeOnLoadMethod]
    static void BuildStage32IfRequested()
    {
        if (!System.IO.File.Exists(AutoRunMarkerPath))
            return;

        EditorApplication.delayCall += () =>
        {
            if (!System.IO.File.Exists(AutoRunMarkerPath))
                return;

            AssetDatabase.DeleteAsset(AutoRunMarkerPath);
            BuildStage32();
        };
    }

    [MenuItem("Tools/Stage/Build Stage 3_2")]
    public static void BuildStage32()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        StageData stageData = LoadOrCreateStageData();
        stageData.playerA_StartPos = new Vector2(-42f, 14f);
        stageData.playerB_StartPos = new Vector2(-42f, -14f);
        stageData.pathActions.Clear();
        stageData.setupMoveSpeed = 20f;
        EditorUtility.SetDirty(stageData);

        ClearOldGameplayObjects();
        Transform pegRoot = FindOrCreateRoot("PegManager");
        Transform trashRoot = FindOrCreateRoot("TrashManager");
        Transform obstacleRoot = FindOrCreateRoot("Stage3_2_Obstacles");
        Transform markerRoot = FindOrCreateRoot("Stage3_2_MovePoints");

        ClearChildren(pegRoot);
        ClearChildren(trashRoot);
        ClearChildren(obstacleRoot);
        ClearChildren(markerRoot);

        BuildArenaBounds();
        BuildAsteroidPegs(pegRoot);
        BuildColorRoutes(obstacleRoot);
        BuildDashMonster(obstacleRoot, markerRoot);
        BuildMovingAsteroid(pegRoot, markerRoot);
        BuildTrash(trashRoot);
        PlaceObjective();
        ConfigureSceneReferences(stageData);
        StageGridSnapper.SnapActiveSceneToQuarterGrid();

        StageHierarchyOrganizer.OrganizeActiveStageScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        StageGridSnapper.SnapAllStageScenesToQuarterGrid();

        Debug.Log("Stage32SceneBuilder: level_3 2 스테이지 제작 완료");
    }

    static StageData LoadOrCreateStageData()
    {
        StageData stageData = AssetDatabase.LoadAssetAtPath<StageData>(StageDataPath);
        if (stageData != null)
            return stageData;

        stageData = ScriptableObject.CreateInstance<StageData>();
        AssetDatabase.CreateAsset(stageData, StageDataPath);
        return stageData;
    }

    static void ClearOldGameplayObjects()
    {
        List<GameObject> destroyTargets = new List<GameObject>();
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            CollectOldGameplayObjects(root.transform, destroyTargets);

        foreach (GameObject target in destroyTargets)
            Object.DestroyImmediate(target);
    }

    static void CollectOldGameplayObjects(Transform current, List<GameObject> destroyTargets)
    {
        if (current == null)
            return;

        GameObject target = current.gameObject;
        string name = target.name;

        bool isManager =
            name == "TrashManager" ||
            name == "PegManager" ||
            name == "PlayerManager" ||
            name == "LevelManager" ||
            name == "Editor" ||
            target.GetComponent<PlayerManager>() != null ||
            target.GetComponent<RopeSystem>() != null ||
            target.GetComponent<PegManager>() != null ||
            target.GetComponent<TrashManager>() != null ||
            target.GetComponent<LevelManager>() != null ||
            target.GetComponent<StageInitializer>() != null ||
            target.GetComponent<CanvasIngame>() != null ||
            target.GetComponent<TryWinArea>() != null;

        bool remove =
            !isManager &&
            (target.GetComponent<ObstacleInfo>() != null ||
             target.GetComponent<PlayerPassageZone>() != null ||
             target.GetComponent<WallChargeMonster>() != null ||
             target.GetComponent<ScoreTrashBase>() != null ||
             name.Contains("Asteroid") ||
             name.Contains("ColorZone") ||
             name.Contains("Monster") ||
             name.Contains("Magnetic") ||
             name.Contains("Laser") ||
             name.Contains("Trash") ||
             name.Contains("mopoint") ||
             name.Contains("TargetPos") ||
             name.Contains("MovePosContainer"));

        if (remove)
        {
            destroyTargets.Add(target);
            return;
        }

        for (int i = current.childCount - 1; i >= 0; i--)
            CollectOldGameplayObjects(current.GetChild(i), destroyTargets);
    }

    static Transform FindOrCreateRoot(string objectName)
    {
        GameObject existing = GameObject.Find(objectName);
        if (existing != null)
        {
            EnsureRequiredRootComponents(existing);
            return existing.transform;
        }

        GameObject created = new GameObject(objectName);
        SceneManager.MoveGameObjectToScene(created, SceneManager.GetActiveScene());
        EnsureRequiredRootComponents(created);
        return created.transform;
    }

    static void EnsureRequiredRootComponents(GameObject target)
    {
        if (target == null)
            return;

        if (target.name == "TrashManager")
        {
            if (target.GetComponent<TrashManager>() == null)
                target.AddComponent<TrashManager>();
            if (target.GetComponent<AudioSource>() == null)
                target.AddComponent<AudioSource>();
        }
    }

    static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(parent.GetChild(i).gameObject);
    }

    static void BuildArenaBounds()
    {
        GameObject walls = GameObject.Find("Walls");
        if (walls == null)
            walls = new GameObject("Walls");

        walls.transform.position = Vector3.zero;
        walls.transform.localScale = Vector3.one;

        EnsureWall(walls.transform, "WallLeft", new Vector2(-50f, 0f), new Vector2(1f, 50f));
        EnsureWall(walls.transform, "WallRight", new Vector2(50f, 0f), new Vector2(1f, 50f));
        EnsureWall(walls.transform, "WallUp", new Vector2(0f, 25f), new Vector2(101f, 1f));
        EnsureWall(walls.transform, "WallDown", new Vector2(0f, -25f), new Vector2(101f, 1f));
    }

    static void EnsureWall(Transform parent, string objectName, Vector2 position, Vector2 size)
    {
        Transform wall = parent.Find(objectName);
        if (wall == null)
        {
            GameObject wallObject = new GameObject(objectName);
            wall = wallObject.transform;
            wall.SetParent(parent, false);
            wallObject.AddComponent<BoxCollider2D>();
        }

        wall.position = position;
        wall.localScale = Vector3.one;
        BoxCollider2D collider = wall.GetComponent<BoxCollider2D>();
        if (collider == null)
            collider = wall.gameObject.AddComponent<BoxCollider2D>();
        collider.size = size;
    }

    static void BuildAsteroidPegs(Transform pegRoot)
    {
        string normalPath = "Assets/Prefabs/Obstacles/NormalAsteroid.prefab";
        string rotatePath = "Assets/Prefabs/Obstacles/RotateAsteroid.prefab";
        string wallPath = "Assets/Prefabs/Obstacles/Wall_Asteroid.prefab";

        InstantiatePrefab(normalPath, "NormalAsteroid_UpperGate", pegRoot, new Vector2(-28f, 11f), 0.75f);
        InstantiatePrefab(normalPath, "NormalAsteroid_LowerGate", pegRoot, new Vector2(-28f, -11f), 0.75f);
        InstantiatePrefab(rotatePath, "RotateAsteroid_CenterTop", pegRoot, new Vector2(-10f, 13.5f), 0.75f);
        InstantiatePrefab(rotatePath, "RotateAsteroid_CenterBottom", pegRoot, new Vector2(-10f, -13.5f), 0.75f);
        InstantiatePrefab(normalPath, "NormalAsteroid_DashPocketTop", pegRoot, new Vector2(9f, 9f), 0.75f);
        InstantiatePrefab(normalPath, "NormalAsteroid_DashPocketBottom", pegRoot, new Vector2(9f, -9f), 0.75f);
        InstantiatePrefab(wallPath, "WallAsteroid_DashLaneTop", pegRoot, new Vector2(0f, 4.5f), 0.75f);
        InstantiatePrefab(wallPath, "WallAsteroid_DashLaneBottom", pegRoot, new Vector2(0f, -4.5f), 0.75f);
        InstantiatePrefab(normalPath, "NormalAsteroid_ExitGuide", pegRoot, new Vector2(31f, 7f), 0.75f);
    }

    static void BuildColorRoutes(Transform obstacleRoot)
    {
        GameObject redZone = InstantiatePrefab(
            "Assets/Prefabs/Obstacles/ColorZone_Player1(Red).prefab",
            "ColorZone_Player1_RedRoute",
            obstacleRoot,
            new Vector2(-38f, 14f),
            1f);
        redZone.transform.localScale = new Vector3(8f, 4.5f, 1f);

        GameObject greenZone = InstantiatePrefab(
            "Assets/Prefabs/Obstacles/ColorZone_Player2(Green).prefab",
            "ColorZone_Player2_GreenRoute",
            obstacleRoot,
            new Vector2(-38f, -14f),
            1f);
        greenZone.transform.localScale = new Vector3(8f, 4.5f, 1f);
    }

    static void BuildDashMonster(Transform obstacleRoot, Transform markerRoot)
    {
        Transform endPoint = CreateMarker(markerRoot, "DashMonster_EndPoint", new Vector2(34f, 0f));
        GameObject monster = InstantiatePrefab(
            "Assets/Prefabs/Obstacles/MonsterDash.prefab",
            "MonsterDash_CenterLane",
            obstacleRoot,
            new Vector2(-34f, 0f),
            1f);

        SerializedObject serializedMonster = new SerializedObject(monster.GetComponent<WallChargeMonster>());
        serializedMonster.FindProperty("mapEndPoint").objectReferenceValue = endPoint;
        serializedMonster.FindProperty("detectionRadius").floatValue = 7f;
        serializedMonster.FindProperty("detectOnlyInFront").boolValue = true;
        serializedMonster.FindProperty("detectionAngle").floatValue = 90f;
        serializedMonster.FindProperty("chargeDirection").enumValueIndex = (int)EWallChargeDirection.Right;
        serializedMonster.FindProperty("chargeDistance").floatValue = 68f;
        serializedMonster.FindProperty("windupDuration").floatValue = 1.25f;
        serializedMonster.FindProperty("chargeSpeed").floatValue = 18f;
        serializedMonster.FindProperty("respawnDelay").floatValue = 2.2f;
        serializedMonster.ApplyModifiedPropertiesWithoutUndo();
    }

    static void BuildMovingAsteroid(Transform pegRoot, Transform markerRoot)
    {
        Transform pointA = CreateMarker(markerRoot, "MoveAsteroid_PointA", new Vector2(32f, -8f));
        Transform pointB = CreateMarker(markerRoot, "MoveAsteroid_PointB", new Vector2(32f, 8f));
        GameObject mover = InstantiatePrefab(
            "Assets/Prefabs/Obstacles/MoveAsteroied.prefab",
            "MoveAsteroid_ExitTiming",
            pegRoot,
            pointA.position,
            0.75f);

        SerializedObject serializedMover = new SerializedObject(mover.GetComponent<ObstacleMove>());
        SerializedProperty points = serializedMover.FindProperty("movePoints");
        points.arraySize = 2;
        points.GetArrayElementAtIndex(0).objectReferenceValue = pointA;
        points.GetArrayElementAtIndex(1).objectReferenceValue = pointB;
        serializedMover.FindProperty("linearMoveSpeed").floatValue = 3f;
        serializedMover.ApplyModifiedPropertiesWithoutUndo();
    }

    static void BuildTrash(Transform trashRoot)
    {
        InstantiatePrefab("Assets/Prefabs/ScoreTrash/Trash_r.prefab", "Trash_Red_01", trashRoot, new Vector2(-42f, 16f), 1f);
        InstantiatePrefab("Assets/Prefabs/ScoreTrash/Trash_r.prefab", "Trash_Red_02", trashRoot, new Vector2(-34f, 12f), 1f);
        InstantiatePrefab("Assets/Prefabs/ScoreTrash/Trash_g.prefab", "Trash_Green_01", trashRoot, new Vector2(-42f, -16f), 1f);
        InstantiatePrefab("Assets/Prefabs/ScoreTrash/Trash_g.prefab", "Trash_Green_02", trashRoot, new Vector2(-34f, -12f), 1f);
        InstantiatePrefab("Assets/Prefabs/ScoreTrash/TrashAllinOne.prefab", "Trash_Common_DashPocketTop", trashRoot, new Vector2(9f, 14f), 1f);
        InstantiatePrefab("Assets/Prefabs/ScoreTrash/TrashAllinOne.prefab", "Trash_Common_DashPocketBottom", trashRoot, new Vector2(9f, -14f), 1f);
        InstantiatePrefab("Assets/Prefabs/ScoreTrash/TrashAllinOne.prefab", "Trash_Common_Exit", trashRoot, new Vector2(39f, 0f), 1f);
    }

    static void PlaceObjective()
    {
        TryWinArea winArea = Object.FindFirstObjectByType<TryWinArea>();
        if (winArea == null)
            return;

        winArea.transform.position = new Vector2(44f, 0f);
        winArea.transform.localScale = new Vector3(1.5f, 1.5f, 1f);
    }

    static void ConfigureSceneReferences(StageData stageData)
    {
        StageInitializer initializer = Object.FindFirstObjectByType<StageInitializer>();
        if (initializer != null)
        {
            SerializedObject serializedInitializer = new SerializedObject(initializer);
            serializedInitializer.FindProperty("stageData").objectReferenceValue = stageData;
            serializedInitializer.FindProperty("playRopeSetupPath").boolValue = false;
            serializedInitializer.ApplyModifiedPropertiesWithoutUndo();
        }

        CanvasIngame canvas = Object.FindFirstObjectByType<CanvasIngame>();
        if (canvas != null)
        {
            SerializedObject serializedCanvas = new SerializedObject(canvas);
            serializedCanvas.FindProperty("stageIndex").intValue = 5;
            serializedCanvas.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static Transform CreateMarker(Transform parent, string objectName, Vector2 position)
    {
        GameObject marker = new GameObject(objectName);
        marker.transform.SetParent(parent, false);
        marker.transform.position = position;
        return marker.transform;
    }

    static GameObject InstantiatePrefab(string prefabPath, string objectName, Transform parent, Vector2 position, float scale)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
            throw new System.IO.FileNotFoundException($"프리팹을 찾을 수 없습니다. {prefabPath}");

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
        instance.name = objectName;
        instance.transform.SetParent(parent, true);
        instance.transform.position = position;
        instance.transform.localScale = Vector3.one * scale;
        return instance;
    }
}
