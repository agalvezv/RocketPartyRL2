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
    const string LogPath = "Logs/step6-eval.txt";
    const string ModelPath = "Assets/RL/Models/RocketPilot.onnx";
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
        if (SessionState.GetInt(PhaseKey, 0) != 0)
        {
            Note("constructor phase " + SessionState.GetInt(PhaseKey, 0));
            Hook();
        }
    }

    public static void Run()
    {
        Directory.CreateDirectory("Logs");
        File.WriteAllText(LogPath, "");
        SessionState.SetInt(PhaseKey, 1);
        phaseStart = -1;
        Note("run");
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

        Note("opening Level 1");
        EditorSceneManager.OpenScene("Assets/Scenes/Level1.unity");
        PlayerSettings.runInBackground = true;
        Application.runInBackground = true;
        Note("enter play");
        EditorApplication.EnterPlaymode();
    }

    static bool Assign(ModelAsset model)
    {
        const string path = "Assets/Prefab/PlayerRocket.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        BehaviorParameters behavior = root.GetComponent<BehaviorParameters>();
        if (behavior == null)
        {
            PrefabUtility.UnloadPrefabContents(root);
            return false;
        }

        behavior.Model = model;
        behavior.BehaviorType = BehaviorType.InferenceOnly;
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Note("model assigned");
        return true;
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
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(0);
    }

    static void Fail(string message)
    {
        SessionState.SetInt(PhaseKey, 0);
        Note("STEP6_EVAL_FAIL " + message);
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(1);
    }

    static void Note(string message)
    {
        Directory.CreateDirectory("Logs");
        File.AppendAllText(LogPath, message + "\n");
    }
}
