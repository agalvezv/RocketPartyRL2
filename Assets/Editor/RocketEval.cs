using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.InferenceEngine;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class RocketEval
{
    const string PhaseKey = "RocketEval.Phase";
    const string SceneKey = "RocketEval.Scene";
    const string DetKey = "RocketEval.Deterministic";
    const string StartPadKey = "RocketEval.StartPadOnly";
    const string ModelPath = "Assets/RL/Models/RocketPilot.onnx";
    const string PrefabPath = "Assets/Prefab/PlayerRocket.prefab";
    const int TargetEpisodes = 100;
    const double LaunchTimeout = 180.0;
    const double PlayTimeout = 600.0;

    static bool hooked;
    static bool listening;
    static bool finished;
    static int landed;
    static int crashed;
    static int fuelEmpty;
    static int timeout;
    static float fuelSum;
    static float timeSum;
    static readonly Dictionary<string, int> causes = new Dictionary<string, int>();
    static double phaseStart = -1;
    static double nextNote;

    static RocketEval()
    {
        RocketAgent.EvalStartPadOnly = SessionState.GetInt(StartPadKey, 0) != 0;
        if (SessionState.GetInt(PhaseKey, 0) != 0)
        {
            Note("constructor phase " + SessionState.GetInt(PhaseKey, 0));
            Hook();
        }
    }

    public static void Run()
    {
        Begin("Assets/Scenes/Level1.unity", false, false);
    }

    public static void RunLevel2()
    {
        Begin("Assets/Scenes/Level2.unity", false, false);
    }

    public static void RunLevel3()
    {
        Begin("Assets/Scenes/Level3.unity", false, false);
    }

    public static void RunLevel4()
    {
        Begin("Assets/Scenes/Level4.unity", false, true);
    }

    public static void RunLevel4Deterministic()
    {
        Begin("Assets/Scenes/Level4.unity", true, true);
    }

    public static void RunLevel5()
    {
        Begin("Assets/Scenes/Level5.unity", false, true);
    }

    public static void RunLevel5Deterministic()
    {
        Begin("Assets/Scenes/Level5.unity", true, true);
    }

    public static void RunLevel6()
    {
        Begin("Assets/Scenes/Level6.unity", false, true);
    }

    public static void RunLevel6Deterministic()
    {
        Begin("Assets/Scenes/Level6.unity", true, true);
    }

    public static void RunLevel7()
    {
        Begin("Assets/Scenes/Level7.unity", false, true);
    }

    public static void RunLevel7Deterministic()
    {
        Begin("Assets/Scenes/Level7.unity", true, true);
    }

    public static void RunLevel8()
    {
        Begin("Assets/Scenes/Level8.unity", false, true);
    }

    public static void RunLevel8Deterministic()
    {
        Begin("Assets/Scenes/Level8.unity", true, true);
    }

    static string ScenePath => SessionState.GetString(SceneKey, "Assets/Scenes/Level1.unity");

    static bool Deterministic => SessionState.GetInt(DetKey, 0) != 0;

    static string LogPath
    {
        get
        {
            string name = Path.GetFileNameWithoutExtension(ScenePath);
            if (Deterministic)
            {
                return "Logs/" + name + "-eval-deterministic.txt";
            }

            return "Logs/" + name + "-eval.txt";
        }
    }

    static void Begin(string scenePath, bool deterministic, bool startPadOnly)
    {
        landed = crashed = fuelEmpty = timeout = 0;
        fuelSum = timeSum = 0f;
        causes.Clear();
        listening = false;
        finished = false;
        phaseStart = -1;
        Directory.CreateDirectory("Logs");
        SessionState.SetString(SceneKey, scenePath);
        SessionState.SetInt(DetKey, deterministic ? 1 : 0);
        SessionState.SetInt(StartPadKey, startPadOnly ? 1 : 0);
        RocketAgent.EvalStartPadOnly = startPadOnly;
        File.WriteAllText(LogPath, "");
        Note("scene=" + scenePath);
        Note("deterministic=" + (deterministic ? 1 : 0));
        Note("startPadOnly=" + (startPadOnly ? 1 : 0));
        SessionState.SetInt(PhaseKey, 1);
        Note("run " + scenePath);
        Hook();
    }

    static void Hook()
    {
        if (hooked)
        {
            return;
        }

        hooked = true;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        int phase = SessionState.GetInt(PhaseKey, 0);
        if (phase == 0)
        {
            return;
        }

        double now = EditorApplication.timeSinceStartup;
        if (phaseStart < 0)
        {
            phaseStart = now;
        }

        if (now >= nextNote)
        {
            nextNote = now + 2.0;
            Note("tick phase=" + phase
                 + " compiling=" + EditorApplication.isCompiling
                 + " updating=" + EditorApplication.isUpdating
                 + " playing=" + EditorApplication.isPlaying
                 + " episodes=" + Count);
        }

        if (phase == 1)
        {
            Launch(now);
            return;
        }

        Collect(now);
    }

    static void Launch(double now)
    {
        if (EditorApplication.isPlaying)
        {
            SessionState.SetInt(PhaseKey, 2);
            phaseStart = now;
            return;
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        if ((EditorApplication.isCompiling || EditorApplication.isUpdating) && now - phaseStart < 20.0)
        {
            return;
        }

        if (now - phaseStart > LaunchTimeout)
        {
            Fail("launch timeout");
            return;
        }

        ModelAsset model = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelPath);
        if (model == null)
        {
            return;
        }

        if (!Assign(model))
        {
            Fail("assign failed");
            return;
        }

        Note("opening " + ScenePath);
        EditorSceneManager.OpenScene(ScenePath);
        RocketAgent.EvalStartPadOnly = SessionState.GetInt(StartPadKey, 0) != 0;
        PlayerSettings.runInBackground = true;
        Application.runInBackground = true;
        Note("enter play");
        EditorApplication.EnterPlaymode();
    }

    static bool Assign(ModelAsset model)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        BehaviorParameters behavior = root.GetComponent<BehaviorParameters>();
        if (behavior == null)
        {
            PrefabUtility.UnloadPrefabContents(root);
            return false;
        }

        behavior.Model = model;
        behavior.BehaviorType = BehaviorType.InferenceOnly;
        behavior.DeterministicInference = Deterministic;
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Note("model assigned deterministic=" + (Deterministic ? 1 : 0));
        return true;
    }

    static void RestoreTrainerBehavior()
    {
        RocketAgent.EvalStartPadOnly = false;
        SessionState.SetInt(StartPadKey, 0);
        SessionState.SetInt(DetKey, 0);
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

    static void Collect(double now)
    {
        if (!EditorApplication.isPlaying)
        {
            if (now - phaseStart > 30.0)
            {
                Fail("play mode did not start");
            }

            return;
        }

        Time.timeScale = 20f;
        Application.runInBackground = true;

        if (!listening)
        {
            RocketAgent agent = Object.FindFirstObjectByType<RocketAgent>();
            if (agent == null)
            {
                return;
            }

            agent.EpisodeReported += OnReport;
            listening = true;
            Note("listening");
        }

        if (finished)
        {
            Finish();
            return;
        }

        if (now - phaseStart > PlayTimeout)
        {
            Fail("play timeout episodes=" + Count);
        }
    }

    static void OnReport(RocketAgent.EpisodeReport report)
    {
        switch (report.Outcome)
        {
            case "Landed":
                landed++;
                fuelSum += report.FuelLeft;
                timeSum += report.Seconds;
                break;
            case "Crashed":
                crashed++;
                string cause = string.IsNullOrEmpty(report.CrashCause) ? "unknown" : report.CrashCause;
                causes.TryGetValue(cause, out int n);
                causes[cause] = n + 1;
                break;
            case "FuelEmpty":
                fuelEmpty++;
                break;
            case "Timeout":
                timeout++;
                break;
        }

        Note("episode=" + Count
             + " outcome=" + report.Outcome
             + " crashCause=" + (report.CrashCause ?? "")
             + " crashX=" + report.CrashX.ToString("0.00")
             + " crashSpeed=" + report.CrashSpeed.ToString("0.00")
             + " fuel=" + report.FuelLeft.ToString("0.000")
             + " seconds=" + report.Seconds.ToString("0.000"));

        if (Count >= TargetEpisodes)
        {
            finished = true;
        }
    }

    static int Count => landed + crashed + fuelEmpty + timeout;

    static void Finish()
    {
        if (SessionState.GetInt(PhaseKey, 0) == 0)
        {
            return;
        }

        SessionState.SetInt(PhaseKey, 0);
        var text = new StringBuilder();
        text.AppendLine("episodes=" + Count);
        text.AppendLine("landed=" + landed);
        text.AppendLine("crashed=" + crashed);
        text.AppendLine("fuelEmpty=" + fuelEmpty);
        text.AppendLine("timeout=" + timeout);
        text.AppendLine("successRate=" + (Count == 0 ? 0f : (float)landed / Count).ToString("0.000"));
        text.AppendLine("meanFuelLeftOnLanding=" + (landed == 0 ? 0f : fuelSum / landed).ToString("0.000"));
        text.AppendLine("meanSecondsToFinish=" + (landed == 0 ? 0f : timeSum / landed).ToString("0.000"));
        foreach (KeyValuePair<string, int> pair in causes)
        {
            text.AppendLine("crashCause " + pair.Key + "=" + pair.Value);
        }

        text.AppendLine("STEP6_EVAL_OK");
        Note(text.ToString().TrimEnd());
        RestoreTrainerBehavior();
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(0);
    }

    static void Fail(string message)
    {
        SessionState.SetInt(PhaseKey, 0);
        Note("STEP6_EVAL_FAIL " + message);
        RestoreTrainerBehavior();
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(1);
    }

    static void Note(string message)
    {
        Directory.CreateDirectory("Logs");
        File.AppendAllText(LogPath, message + "\n");
    }
}
