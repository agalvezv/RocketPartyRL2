using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class RocketStep1Check
{
    const string PendingKey = "RocketStep1Check.Pending";

    static CollisionHandler.Outcome? lastOutcome;
    static int phase;
    static double mark;
    static bool hooked;

    static RocketStep1Check()
    {
        if (SessionState.GetBool(PendingKey, false))
        {
            Hook();
            EditorApplication.delayCall += WaitUntilIdle;
        }
    }

    public static void Run()
    {
        SessionState.SetBool(PendingKey, true);
        Hook();
        EditorApplication.delayCall += WaitUntilIdle;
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

    static void WaitUntilIdle()
    {
        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += WaitUntilIdle;
            return;
        }

        EditorSceneManager.OpenScene("Assets/Scenes/Level1.unity");
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += WaitUntilIdle;
            return;
        }

        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying)
        {
            return;
        }

        var rocket = GameObject.Find("PlayerRocket");
        if (rocket == null)
        {
            if (phase > 0 && EditorApplication.timeSinceStartup - mark > 8.0)
            {
                Fail("rocket missing");
            }

            return;
        }

        if (phase == 0)
        {
            var handler = rocket.GetComponent<CollisionHandler>();
            handler.Ended += outcome => { lastOutcome = outcome; };
            mark = EditorApplication.timeSinceStartup;
            phase = 1;
            Debug.Log("STEP1_CHECK crash requested after the spawn ignore window");
            return;
        }

        double now = EditorApplication.timeSinceStartup;

        if (phase == 1 && now - mark > 0.5)
        {
            rocket.GetComponent<CollisionHandler>().StartCrashSequence();
            mark = now;
            phase = 2;
            return;
        }

        if (phase == 2 && now - mark > 0.8)
        {
            if (lastOutcome != CollisionHandler.Outcome.Crash)
            {
                Fail("crash did not end the episode, last outcome " + lastOutcome);
                return;
            }

            float returned = Vector3.Distance(rocket.transform.position, new Vector3(-10f, 1.68f, 0f));
            if (returned > 1.5f)
            {
                Fail("crash reset left the rocket at " + rocket.transform.position);
                return;
            }

            if (rocket.scene.name != "Level1")
            {
                Fail("crash reloaded the scene");
                return;
            }

            FieldInfo fuel = typeof(ShipHud).GetField("fuel", BindingFlags.Instance | BindingFlags.NonPublic);
            if (fuel == null)
            {
                Fail("ShipHud.fuel field missing");
                return;
            }

            fuel.SetValue(rocket.GetComponent<ShipHud>(), 0f);
            mark = now;
            phase = 3;
            Debug.Log("STEP1_CHECK fuel emptied at " + rocket.transform.position);
            return;
        }

        if (phase == 3)
        {
            if (rocket.GetComponent<ShipHud>().CurrentFuel <= 0f)
            {
                if (now - mark > 2.0)
                {
                    Fail("empty fuel did not reset the episode");
                }

                return;
            }

            mark = now + 0.4;
            phase = 4;
            Debug.Log("STEP1_CHECK fuel reset, dropping onto the finish pad");
            return;
        }

        if (phase == 4 && now >= mark)
        {
            var finish = GameObject.FindGameObjectWithTag("Finish");
            if (finish == null)
            {
                Fail("no Finish object");
                return;
            }

            var body = rocket.GetComponent<Rigidbody>();
            Vector3 drop = finish.transform.position + Vector3.up * 2f;
            drop.z = rocket.transform.position.z;
            rocket.transform.SetPositionAndRotation(drop, Quaternion.identity);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
            lastOutcome = null;
            mark = now;
            phase = 5;
            return;
        }

        if (phase == 5 && now - mark > 2.0)
        {
            if (lastOutcome != CollisionHandler.Outcome.Landed)
            {
                Fail("finish contact did not land, last outcome " + lastOutcome + " at " + rocket.transform.position);
                return;
            }

            if (rocket.scene.name != "Level1")
            {
                Fail("landing reloaded the scene");
                return;
            }

            Debug.Log("STEP1_CHECK_OK");
            SessionState.SetBool(PendingKey, false);
            EditorApplication.Exit(0);
        }
    }

    static void Fail(string reason)
    {
        Debug.LogError("STEP1_CHECK_FAIL " + reason);
        SessionState.SetBool(PendingKey, false);
        EditorApplication.Exit(1);
    }
}
