using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RocketTrainingSetup
{
    public static void Run()
    {
        SetupPrefab();
        SetupLevel1();
        AssetDatabase.SaveAssets();
        Debug.Log("ROCKET_TRAINING_SETUP_OK");
        EditorApplication.Exit(0);
    }

    static void SetupPrefab()
    {
        const string path = "Assets/Prefab/PlayerRocket.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);

        RocketAgent agent = root.GetComponent<RocketAgent>();
        if (agent == null)
        {
            agent = root.AddComponent<RocketAgent>();
        }

        agent.MaxStep = 1500;

        BehaviorParameters behavior = root.GetComponent<BehaviorParameters>();
        if (behavior == null)
        {
            behavior = root.AddComponent<BehaviorParameters>();
        }

        behavior.BehaviorName = "RocketPilot";
        behavior.BehaviorType = BehaviorType.Default;
        behavior.BrainParameters.VectorObservationSize = RocketAgent.VectorObsSize;
        behavior.BrainParameters.NumStackedVectorObservations = 1;
        behavior.BrainParameters.ActionSpec = ActionSpec.MakeDiscrete(2, 3);

        DecisionRequester requester = root.GetComponent<DecisionRequester>();
        if (requester == null)
        {
            requester = root.AddComponent<DecisionRequester>();
        }

        requester.DecisionPeriod = 5;
        requester.TakeActionsBetweenDecisions = true;

        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    static void SetupLevel1()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Level1.unity");
        GameObject rocket = GameObject.Find("PlayerRocket");
        if (rocket == null)
        {
            Debug.LogError("ROCKET_TRAINING_SETUP_FAIL no PlayerRocket");
            EditorApplication.Exit(1);
            return;
        }

        LevelResetter resetter = Object.FindFirstObjectByType<LevelResetter>();
        GameObject host = resetter != null ? resetter.gameObject : new GameObject("LevelResetter");
        if (resetter == null)
        {
            resetter = host.AddComponent<LevelResetter>();
        }

        SerializedObject serialized = new SerializedObject(resetter);
        serialized.FindProperty("ignoreRoot").objectReferenceValue = rocket.transform;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
