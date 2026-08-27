using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 스테이지 씬의 루트 하이라키를 공통 그룹 구조로 정리합니다.
/// </summary>
public static class StageHierarchyOrganizer
{
    static readonly string[] GroupNames =
    {
        "00_Core",
        "01_Players",
        "02_Rope",
        "03_Map",
        "04_Obstacles",
        "05_Collectibles",
        "06_Objective",
        "07_UI",
        "99_Unsorted"
    };

    static readonly string[] ObstacleSubgroupNames =
    {
        "00_Asteroids",
        "01_Movers",
        "02_Fields",
        "03_Gates",
        "04_Monsters",
        "05_ColorZones",
        "99_Other"
    };

    static readonly string[] CollectibleSubgroupNames =
    {
        "00_Trash",
        "01_Bundles",
        "99_Other"
    };

    static readonly string[] MapSubgroupNames =
    {
        "00_Bounds",
        "01_Background",
        "02_MovePoints",
        "99_Other"
    };

    [MenuItem("Tools/Stage/Organize All Stage Hierarchies")]
    public static void OrganizeAllStageScenes()
    {
        int changedCount = 0;

        foreach (string scenePath in GetStageScenePaths())
        {
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"StageHierarchyOrganizer: 씬 파일을 찾을 수 없습니다. {scenePath}");
                continue;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            OrganizeScene(scene);
            ValidateSceneEssentials(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            changedCount++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"StageHierarchyOrganizer: {changedCount}개 스테이지 씬 정리를 완료했습니다.");
    }

    [MenuItem("Tools/Stage/Validate Stage Essentials")]
    public static void ValidateAllStageEssentials()
    {
        foreach (string scenePath in GetStageScenePaths())
        {
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"StageHierarchyOrganizer: 씬 파일을 찾을 수 없습니다. {scenePath}");
                continue;
            }

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            ValidateSceneEssentials(scene);
        }
    }

    public static void OrganizeAllStageScenesFromBatch()
    {
        OrganizeAllStageScenes();
        EditorApplication.Exit(0);
    }

    public static void OrganizeActiveStageScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        OrganizeScene(scene);
        ValidateSceneEssentials(scene);
    }

    static void OrganizeScene(Scene scene)
    {
        Dictionary<string, Transform> groups = EnsureGroups(scene);
        List<GameObject> roots = new List<GameObject>(scene.GetRootGameObjects());

        foreach (GameObject root in roots)
        {
            if (root == null || IsOrganizerGroup(root.name))
                continue;

            string groupName = ResolveGroupName(root);
            root.transform.SetParent(groups[groupName], true);
        }

        ApplyGroupOrder(groups);
        RestoreWallsContainer(groups["03_Map"]);
        OrganizeKnownSubgroups(groups);
        SortChildren(groups);
    }

    static string[] GetStageScenePaths()
    {
        string[] scenePaths = Directory.GetFiles("Assets/Scenes", "level_*.unity", SearchOption.TopDirectoryOnly);
        System.Array.Sort(scenePaths, CompareScenePath);
        return scenePaths;
    }

    static int CompareScenePath(string left, string right)
    {
        return string.CompareOrdinal(
            Path.GetFileNameWithoutExtension(left),
            Path.GetFileNameWithoutExtension(right)
        );
    }

    static Dictionary<string, Transform> EnsureGroups(Scene scene)
    {
        Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        List<GameObject> roots = new List<GameObject>(scene.GetRootGameObjects());

        foreach (string groupName in GroupNames)
        {
            Transform group = null;
            foreach (GameObject root in roots)
            {
                if (root != null && root.name == groupName)
                {
                    group = root.transform;
                    break;
                }
            }

            if (group == null)
            {
                GameObject groupObject = new GameObject(groupName);
                SceneManager.MoveGameObjectToScene(groupObject, scene);
                group = groupObject.transform;
            }

            groups[groupName] = group;
        }

        return groups;
    }

    static string ResolveGroupName(GameObject root)
    {
        string name = root.name;

        if (HasComponent<LevelManager>(root) ||
            HasComponent<StageInitializer>(root) ||
            HasComponent<LoadingUI>(root) ||
            name == "Main Camera" ||
            name == "Global Light 2D" ||
            name == "EventSystem" ||
            name == "Editor" ||
            name == "LoadingUI")
            return "00_Core";

        if (HasComponent<PlayerController>(root) ||
            HasComponent<PlayerManager>(root) ||
            name.Contains("Player"))
            return "01_Players";

        if (HasComponent<RopeSystem>(root) ||
            HasComponent<PegManager>(root) ||
            name.Contains("Rope") ||
            name.Contains("PegManager"))
            return "02_Rope";

        if (HasComponent<TryWinArea>(root) ||
            name.Contains("TryWin") ||
            name.Contains("Rocket") ||
            name.Contains("Exit"))
            return "06_Objective";

        if (HasComponent<TrashManager>(root) ||
            HasComponentInChildren<ScoreTrashBase>(root) ||
            name.Contains("Trash"))
            return "05_Collectibles";

        if (IsUiObject(root))
            return "07_UI";

        if (IsMapObject(root))
            return "03_Map";

        if (IsObstacleObject(root))
            return "04_Obstacles";

        return "99_Unsorted";
    }

    static bool IsUiObject(GameObject root)
    {
        string name = root.name;
        return HasComponent<Canvas>(root) ||
               HasComponent<CanvasIngame>(root) ||
               name.Contains("Canvas") ||
               name.Contains("Panel") ||
               name.Contains("Text (TMP)");
    }

    static bool IsMapObject(GameObject root)
    {
        string name = root.name;
        return name == "Walls" ||
               name.StartsWith("Wall") ||
               name.Contains("map_bk") ||
               name.Contains("Background") ||
               name.Contains("CanvasBG") ||
               name.Contains("MovePosContainer") ||
               name.Contains("TargetPos") ||
               name.Contains("mopoint") ||
               name.Contains("Triangle");
    }

    static bool IsObstacleObject(GameObject root)
    {
        string name = root.name;
        return HasComponent<Peg>(root) ||
               HasComponent<ObstacleMove>(root) ||
               HasComponent<ObstacleRotate>(root) ||
               HasComponent<ObstacleInfo>(root) ||
               HasComponentInChildren<Peg>(root) ||
               name.Contains("Asteroid") ||
               name.Contains("Magnetic") ||
               name.Contains("Laser") ||
               name.Contains("Monster") ||
               name.Contains("Gate") ||
               name.Contains("Button") ||
               name.Contains("ColorZone");
    }

    static bool HasComponent<T>(GameObject target) where T : Component
    {
        return target.GetComponent<T>() != null;
    }

    static bool HasComponentInChildren<T>(GameObject target) where T : Component
    {
        return target.GetComponentInChildren<T>(true) != null;
    }

    static bool IsOrganizerGroup(string objectName)
    {
        foreach (string groupName in GroupNames)
        {
            if (objectName == groupName)
                return true;
        }

        return false;
    }

    static void ApplyGroupOrder(Dictionary<string, Transform> groups)
    {
        for (int i = 0; i < GroupNames.Length; i++)
            groups[GroupNames[i]].SetSiblingIndex(i);
    }

    static void SortChildren(Dictionary<string, Transform> groups)
    {
        foreach (string groupName in GroupNames)
        {
            Transform group = groups[groupName];
            List<Transform> children = new List<Transform>();
            for (int i = 0; i < group.childCount; i++)
                children.Add(group.GetChild(i));

            children.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            for (int i = 0; i < children.Count; i++)
                children[i].SetSiblingIndex(i);
        }
    }

    static void OrganizeKnownSubgroups(Dictionary<string, Transform> groups)
    {
        OrganizeSubgroups(groups["04_Obstacles"], ObstacleSubgroupNames, ResolveObstacleSubgroupName);
        OrganizeSubgroups(groups["05_Collectibles"], CollectibleSubgroupNames, ResolveCollectibleSubgroupName);
    }

    static void RestoreWallsContainer(Transform mapGroup)
    {
        if (mapGroup == null)
            return;

        Transform walls = FindChildRecursive(mapGroup, "Walls");
        if (walls == null)
        {
            GameObject wallsObject = new GameObject("Walls");
            walls = wallsObject.transform;
            walls.SetParent(mapGroup, false);
        }

        List<Transform> wallChildren = new List<Transform>();
        CollectChildrenByPrefix(mapGroup, "Wall", wallChildren);

        foreach (Transform wallChild in wallChildren)
        {
            if (wallChild == walls || wallChild.parent == walls)
                continue;

            wallChild.SetParent(walls, true);
        }

        walls.SetParent(mapGroup, true);
    }

    static Transform FindChildRecursive(Transform parent, string childName)
    {
        if (parent == null)
            return null;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == childName)
                return child;

            Transform found = FindChildRecursive(child, childName);
            if (found != null)
                return found;
        }

        return null;
    }

    static void CollectChildrenByPrefix(Transform parent, string prefix, List<Transform> results)
    {
        if (parent == null)
            return;

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name.StartsWith(prefix))
                results.Add(child);

            CollectChildrenByPrefix(child, prefix, results);
        }
    }

    static void OrganizeSubgroups(
        Transform parent,
        string[] subgroupNames,
        System.Func<GameObject, string> resolveSubgroupName)
    {
        Dictionary<string, Transform> subgroups = EnsureSubgroups(parent, subgroupNames);
        List<Transform> children = new List<Transform>();

        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child != null && !ContainsName(subgroupNames, child.name))
                children.Add(child);
        }

        foreach (Transform child in children)
        {
            string subgroupName = resolveSubgroupName(child.gameObject);
            child.SetParent(subgroups[subgroupName], true);
        }

        for (int i = 0; i < subgroupNames.Length; i++)
            subgroups[subgroupNames[i]].SetSiblingIndex(i);
    }

    static Dictionary<string, Transform> EnsureSubgroups(Transform parent, string[] subgroupNames)
    {
        Dictionary<string, Transform> subgroups = new Dictionary<string, Transform>();

        foreach (string subgroupName in subgroupNames)
        {
            Transform subgroup = parent.Find(subgroupName);
            if (subgroup == null)
            {
                GameObject subgroupObject = new GameObject(subgroupName);
                subgroup = subgroupObject.transform;
                subgroup.SetParent(parent, false);
            }

            subgroups[subgroupName] = subgroup;
        }

        return subgroups;
    }

    static string ResolveObstacleSubgroupName(GameObject target)
    {
        string name = target.name;

        if (name.Contains("ColorZone"))
            return "05_ColorZones";
        if (name.Contains("Monster"))
            return "04_Monsters";
        if (name.Contains("Gate") || name.Contains("Button"))
            return "03_Gates";
        if (name.Contains("Magnetic") || name.Contains("Laser"))
            return "02_Fields";
        if (HasComponent<ObstacleMove>(target) || name.Contains("Move"))
            return "01_Movers";
        if (name.Contains("Asteroid") || HasComponent<Peg>(target) || HasComponentInChildren<Peg>(target))
            return "00_Asteroids";

        return "99_Other";
    }

    static string ResolveCollectibleSubgroupName(GameObject target)
    {
        string name = target.name;

        if (name.Contains("Bundle"))
            return "01_Bundles";
        if (HasComponentInChildren<ScoreTrashBase>(target) || name.Contains("Trash"))
            return "00_Trash";

        return "99_Other";
    }

    static string ResolveMapSubgroupName(GameObject target)
    {
        string name = target.name;

        if (name == "Walls" || name.StartsWith("Wall"))
            return "00_Bounds";
        if (name.Contains("map_bk") || name.Contains("Background") || name.Contains("CanvasBG"))
            return "01_Background";
        if (name.Contains("MovePosContainer") ||
            name.Contains("TargetPos") ||
            name.Contains("mopoint") ||
            name.Contains("Triangle"))
            return "02_MovePoints";

        return "99_Other";
    }

    static bool ContainsName(string[] names, string targetName)
    {
        foreach (string name in names)
        {
            if (name == targetName)
                return true;
        }

        return false;
    }

    static void ValidateSceneEssentials(Scene scene)
    {
        List<string> missing = new List<string>();
        GameObject[] roots = scene.GetRootGameObjects();

        CheckEssential<PlayerManager>(roots, "PlayerManager", missing);
        CheckNamedObjectWithComponent<PlayerController>(roots, "Player1", "Player1", missing);
        CheckNamedObjectWithComponent<PlayerController>(roots, "Player2", "Player2", missing);
        CheckEssential<RopeSystem>(roots, "RopeSystem", missing);
        CheckEssential<PegManager>(roots, "PegManager", missing);
        CheckEssential<LevelManager>(roots, "LevelManager", missing);
        CheckEssential<StageInitializer>(roots, "StageInitializer", missing);
        CheckEssential<TrashManager>(roots, "TrashManager", missing);
        CheckEssential<TryWinArea>(roots, "TryWinArea", missing);
        CheckEssential<CanvasIngame>(roots, "CanvasIngame", missing);

        if (missing.Count > 0)
        {
            Debug.LogWarning(
                $"StageHierarchyOrganizer: {scene.name} 필수 오브젝트 확인 필요: {string.Join(", ", missing)}"
            );
        }
        else
        {
            Debug.Log($"StageHierarchyOrganizer: {scene.name} 필수 오브젝트 확인 완료");
        }
    }

    static void CheckEssential<T>(GameObject[] roots, string label, List<string> missing) where T : Component
    {
        foreach (GameObject root in roots)
        {
            if (root != null && root.GetComponentInChildren<T>(true) != null)
                return;
        }

        missing.Add(label);
    }

    static void CheckNamedObjectWithComponent<T>(
        GameObject[] roots,
        string objectName,
        string label,
        List<string> missing) where T : Component
    {
        foreach (GameObject root in roots)
        {
            if (root == null)
                continue;

            T[] components = root.GetComponentsInChildren<T>(true);
            foreach (T component in components)
            {
                if (component != null && component.gameObject.name == objectName)
                    return;
            }
        }

        missing.Add(label);
    }
}
