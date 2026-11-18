using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class RocketSanityPlay
{
    const string PendingKey = "RocketSanityPlay.Pending";
    const string LogPath = "Logs/sanity-play.txt";
    static bool hooked;
    static double nextNote;
    static double busySince = -1;

    static RocketSanityPlay()
    {
        if (SessionState.GetBool(PendingKey, false))
        {
            Note("constructor pending");
            Hook();
        }
    }

    public static void Run()
    {
        SessionState.SetBool(PendingKey, true);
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
        if (!SessionState.GetBool(PendingKey, false))
        {
            return;
        }

        if (EditorApplication.isPlaying)
        {
            return;
        }

        bool busy = EditorApplication.isCompiling || EditorApplication.isUpdating;
        double now = EditorApplication.timeSinceStartup;
        if (now >= nextNote)
        {
            nextNote = now + 2.0;
            Note("tick compiling=" + EditorApplication.isCompiling
                 + " updating=" + EditorApplication.isUpdating
                 + " willPlay=" + EditorApplication.isPlayingOrWillChangePlaymode);
        }

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        if (busy)
        {
            if (busySince < 0)
            {
                busySince = now;
            }

            if (now - busySince < 20.0)
            {
                return;
            }
        }

        busySince = -1;
        Note("opening Level 1");
        EditorSceneManager.OpenScene("Assets/Scenes/Level1.unity");
        if ((EditorApplication.isCompiling || EditorApplication.isUpdating) && (busySince < 0 || now - busySince < 20.0))
        {
            return;
        }

        SessionState.SetBool(PendingKey, false);
        PlayerSettings.runInBackground = true;
        Application.runInBackground = true;
        Note("enter play");
        EditorApplication.EnterPlaymode();
    }

    static void Note(string message)
    {
        Directory.CreateDirectory("Logs");
        File.AppendAllText(LogPath, message + "\n");
    }
}
