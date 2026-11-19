using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RocketTrainBuild
{
    public static void Build()
    {
        BuildScene("Assets/Scenes/Level1.unity");
    }

    public static void BuildLevel2()
    {
        AllowTrainer();
        EnsureResetter("Assets/Scenes/Level2.unity");
        BuildScene("Assets/Scenes/Level2.unity");
    }

    public static void BuildLevel3()
    {
        AllowTrainer();
        EnsureResetter("Assets/Scenes/Level3.unity");
        BuildScene("Assets/Scenes/Level3.unity");
    }

    static readonly Vector3[] Level4Marks =
    {
        new Vector3(55f, 6f, 0f),
        new Vector3(45f, 8f, 0f),
        new Vector3(30f, 8f, 0f),
        new Vector3(12f, 6f, 0f)
    };

    public static void BuildLevel4()
    {
        AllowTrainer();
        PrepareScene("Assets/Scenes/Level4.unity", true);
        BuildScene("Assets/Scenes/Level4.unity");
    }

    public static void BuildLevel5()
    {
        AllowTrainer();
        EnsureResetter("Assets/Scenes/Level5.unity");
        BuildScene("Assets/Scenes/Level5.unity");
    }

    public static void BuildLevel6()
    {
        AllowTrainer();
        EnsureResetter("Assets/Scenes/Level6.unity");
        BuildScene("Assets/Scenes/Level6.unity");
    }

    public static void BuildLevel7()
    {
        AllowTrainer();
        EnsureResetter("Assets/Scenes/Level7.unity");
        BuildScene("Assets/Scenes/Level7.unity");
    }

    public static void BuildLevel8()
    {
        AllowTrainer();
        EnsureResetter("Assets/Scenes/Level8.unity");
        BuildScene("Assets/Scenes/Level8.unity");
    }

    static void AllowTrainer()
    {
        const string path = "Assets/Prefab/PlayerRocket.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        BehaviorParameters behavior = root.GetComponent<BehaviorParameters>();
        behavior.BehaviorType = BehaviorType.Default;
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static void EnsureResetter(string scenePath)
    {
        PrepareScene(scenePath, false);
    }

    static void PrepareScene(string scenePath, bool checkpoints)
    {
        var scene = EditorSceneManager.OpenScene(scenePath);
        GameObject rocket = GameObject.Find("PlayerRocket");
        if (rocket == null)
        {
            Debug.LogError("ROCKET_TRAIN_BUILD_FAIL no PlayerRocket in " + scenePath);
            EditorApplication.Exit(1);
            return;
        }

        LevelResetter resetter = Object.FindFirstObjectByType<LevelResetter>();
        if (resetter == null)
        {
            resetter = new GameObject("LevelResetter").AddComponent<LevelResetter>();
        }

        SerializedObject serialized = new SerializedObject(resetter);
        serialized.FindProperty("ignoreRoot").objectReferenceValue = rocket.transform;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        if (checkpoints)
        {
            PlaceCheckpoints(rocket);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void PlaceCheckpoints(GameObject rocket)
    {
        GameObject parent = GameObject.Find("Checkpoints");
        if (parent == null)
        {
            parent = new GameObject("Checkpoints");
        }

        var marks = new Transform[Level4Marks.Length];
        for (int i = 0; i < Level4Marks.Length; i++)
        {
            string name = "Checkpoint " + (i + 1);
            Transform child = parent.transform.Find(name);
            if (child == null)
            {
                var marker = new GameObject(name);
                marker.transform.SetParent(parent.transform, false);
                child = marker.transform;
            }

            child.position = Level4Marks[i];
            marks[i] = child;
        }

        SerializedObject agent = new SerializedObject(rocket.GetComponent<RocketAgent>());
        SerializedProperty spawns = agent.FindProperty("checkpointSpawns");
        spawns.arraySize = marks.Length;
        for (int i = 0; i < marks.Length; i++)
        {
            spawns.GetArrayElementAtIndex(i).objectReferenceValue = marks[i];
        }

        agent.ApplyModifiedPropertiesWithoutUndo();
    }

    static void BuildScene(string scenePath)
    {
        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = "Builds/RocketTrain/RocketParty.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("ROCKET_TRAIN_BUILD_FAIL " + report.summary.result);
            EditorApplication.Exit(1);
            return;
        }

        Debug.Log("ROCKET_TRAIN_BUILD_OK " + scenePath);
        EditorApplication.Exit(0);
    }
}
