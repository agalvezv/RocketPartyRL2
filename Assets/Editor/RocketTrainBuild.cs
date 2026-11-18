using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class RocketTrainBuild
{
    public static void Build()
    {
        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Level1.unity" },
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

        Debug.Log("ROCKET_TRAIN_BUILD_OK");
        EditorApplication.Exit(0);
    }
}
