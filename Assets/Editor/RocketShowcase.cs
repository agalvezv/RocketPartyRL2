using System.IO;
using Unity.InferenceEngine;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Plays the assigned policy from Level 1 through Level 8 with no trainer.
// A landing uses the game's own success sequence, which loads the next scene.
[InitializeOnLoad]
public static class RocketShowcase
{
    const string ActiveKey = "RocketShowcase.Active";
    const string ModelPath = "Assets/RL/Models/RocketPilot.onnx";
    const string PrefabPath = "Assets/Prefab/PlayerRocket.prefab";
    const string FirstScene = "Assets/Scenes/Level1.unity";

    static string lastScene;

    static RocketShowcase()
    {
        if (SessionState.GetInt(ActiveKey, 0) == 0)
        {
            return;
        }

        ApplyFlags();
        EditorApplication.playModeStateChanged += OnPlayMode;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        SessionState.SetInt(ActiveKey, 1);
        ApplyFlags();
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/showcase.txt", "showcase start\n");
        if (!AssignInference())
        {
            File.AppendAllText("Logs/showcase.txt", "assign failed\n");
            return;
        }

        EditorSceneManager.OpenScene(FirstScene);
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.playModeStateChanged += OnPlayMode;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        OpenGameView();
        PlayerSettings.runInBackground = true;
        Application.runInBackground = true;
        File.AppendAllText("Logs/showcase.txt", "enter play\n");
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        if (SessionState.GetInt(ActiveKey, 0) == 0)
        {
            return;
        }

        ApplyFlags();
        if (!EditorApplication.isPlaying)
        {
            return;
        }

        Time.timeScale = 1f;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (!string.IsNullOrEmpty(scene.name) && scene.name != lastScene)
        {
            lastScene = scene.name;
            File.AppendAllText("Logs/showcase.txt", "playing " + scene.name + "\n");
        }
    }

    static void OnPlayMode(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            RocketAgent.DemoMode = false;
            RocketAgent.EvalStartPadOnly = false;
            SessionState.SetInt(ActiveKey, 0);
            RestoreTrainerBehavior();
            File.AppendAllText("Logs/showcase.txt", "showcase stopped\n");
        }
    }

    static void ApplyFlags()
    {
        RocketAgent.DemoMode = true;
        RocketAgent.EvalStartPadOnly = true;
    }

    static void OpenGameView()
    {
        System.Type gameView = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        if (gameView != null)
        {
            EditorWindow.GetWindow(gameView, false, "Game", true);
        }
    }

    static bool AssignInference()
    {
        ModelAsset model = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelPath);
        if (model == null)
        {
            return false;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        BehaviorParameters behavior = root.GetComponent<BehaviorParameters>();
        if (behavior == null)
        {
            PrefabUtility.UnloadPrefabContents(root);
            return false;
        }

        behavior.Model = model;
        behavior.BehaviorType = BehaviorType.InferenceOnly;
        behavior.DeterministicInference = true;
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        return true;
    }

    static void RestoreTrainerBehavior()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        BehaviorParameters behavior = root.GetComponent<BehaviorParameters>();
        if (behavior != null)
        {
            behavior.BehaviorType = BehaviorType.Default;
            behavior.DeterministicInference = false;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }

        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
    }
}
