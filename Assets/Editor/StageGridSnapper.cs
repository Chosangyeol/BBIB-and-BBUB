using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 스테이지 오브젝트의 좌표와 크기를 0.25 단위 그리드에 맞춥니다.
/// </summary>
public static class StageGridSnapper
{
    const float GridSize = 0.25f;
    const string AutoRunMarkerPath = "Assets/Editor/StageGridSnapper.autorun";

    [InitializeOnLoadMethod]
    static void SnapAllStageScenesIfRequested()
    {
        if (!File.Exists(AutoRunMarkerPath))
            return;

        EditorApplication.delayCall += () =>
        {
            if (!File.Exists(AutoRunMarkerPath))
                return;

            AssetDatabase.DeleteAsset(AutoRunMarkerPath);
            SnapAllStageScenesToQuarterGrid();
        };
    }

    [MenuItem("Tools/Stage/Snap All Stage Scenes To 0.25 Grid")]
    public static void SnapAllStageScenesToQuarterGrid()
    {
        foreach (string scenePath in Directory.GetFiles("Assets/Scenes", "level_*.unity", SearchOption.TopDirectoryOnly))
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            SnapActiveSceneToQuarterGrid();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("StageGridSnapper: 모든 스테이지 씬을 0.25 그리드에 맞췄습니다.");
    }

    public static void SnapActiveSceneToQuarterGrid()
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
            SnapTransformRecursive(root.transform);
    }

    static void SnapTransformRecursive(Transform target)
    {
        if (target == null)
            return;

        if (!ShouldSkipTransform(target))
            SnapTransform(target);

        BoxCollider2D box = target.GetComponent<BoxCollider2D>();
        if (box != null)
        {
            box.offset = SnapVector2(box.offset);
            box.size = SnapVector2(box.size);
        }

        CircleCollider2D circle = target.GetComponent<CircleCollider2D>();
        if (circle != null)
        {
            circle.offset = SnapVector2(circle.offset);
            circle.radius = SnapPositive(circle.radius);
        }

        for (int i = 0; i < target.childCount; i++)
            SnapTransformRecursive(target.GetChild(i));
    }

    static bool ShouldSkipTransform(Transform target)
    {
        if (target is RectTransform)
            return true;

        string name = target.name;
        return name.Contains("Canvas") ||
               name.Contains("EventSystem") ||
               name.Contains("Text (TMP)") ||
               target.GetComponent<Canvas>() != null;
    }

    static void SnapTransform(Transform target)
    {
        Vector3 position = target.localPosition;
        target.localPosition = new Vector3(
            Snap(position.x),
            Snap(position.y),
            Snap(position.z)
        );

        Vector3 scale = target.localScale;
        target.localScale = new Vector3(
            SnapScale(scale.x),
            SnapScale(scale.y),
            SnapScale(scale.z)
        );
    }

    static Vector2 SnapVector2(Vector2 value)
    {
        return new Vector2(Snap(value.x), Snap(value.y));
    }

    static float SnapPositive(float value)
    {
        return Mathf.Max(GridSize, Snap(value));
    }

    static float SnapScale(float value)
    {
        if (Mathf.Approximately(value, 0f))
            return 0f;

        float snapped = Snap(value);
        if (Mathf.Approximately(snapped, 0f))
            return value > 0f ? GridSize : -GridSize;

        return snapped;
    }

    static float Snap(float value)
    {
        return Mathf.Round(value / GridSize) * GridSize;
    }
}
