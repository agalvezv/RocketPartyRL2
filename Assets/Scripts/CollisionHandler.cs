using Unity.VisualScripting;
using UnityEngine.SceneManagement;
using UnityEngine;
using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public class CollisionHandler : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created


    [SerializeField] float crashseq_delay;

    [SerializeField] float finishseq_delay;

    [Tooltip("Seconds to wait before exploding when fuel runs out on a safe pad.")]
    [SerializeField] float emptyFuelSafeDelay = 30f;

    [SerializeField] AudioClip explode_enginesfx;

    [SerializeField] AudioClip land_successsfx;

    [SerializeField] ParticleSystem successParticles;
    [SerializeField] ParticleSystem crashParticles;


    //[SerializeField] AudioSource fly_sound;
    AudioSource audioSource;

    bool playerControllable = true;

    bool isCollidable =true;

    bool fuelDepleted;

    readonly HashSet<Collider> safeContacts = new HashSet<Collider>();

    public enum Outcome { Crash, Landed }
    public static bool TrainingMode;
    public event System.Action<Outcome> Ended;
    public string LastCause { get; private set; } = "";
    float contactsIgnoredUntil;

    public void ResetForEpisode()
    {
        CancelInvoke();
        playerControllable = true;
        isCollidable = true;
        fuelDepleted = false;
        safeContacts.Clear();
        contactsIgnoredUntil = Time.fixedTime + 3f * Time.fixedDeltaTime;

        Movement m = GetComponent<Movement>();
        if (m != null) m.enabled = true;
        BoxCollider b = GetComponent<BoxCollider>();
        if (b != null) b.enabled = true;
    }

    void Start()
    {
        audioSource = GetComponent<AudioSource>();



        Debug.Log($"CollisionHandler running on: {gameObject.name}", this);

        Debug.Log($"Explosion assigned: {explode_enginesfx != null}", this);
        Debug.Log($"Landing assigned: {land_successsfx != null}", this);
    }

    // Update is called once per frame
    void Update()
    {
        RespondToDebugKeys();
    }

    private void OnCollisionEnter(Collision other)
    {
        if (Time.fixedTime < contactsIgnoredUntil) return;
        LastCause = other.gameObject.name;

        if (IsSafeZone(other.transform))
        {
            safeContacts.Add(other.collider);
        }

        if (!(playerControllable) || !(isCollidable))
        {

            return;

        }

        if (fuelDepleted)
        {
            if (IsSafeZone(other.transform))
            {
                ScheduleEmptyFuelCrash();
            }
            else
            {
                FinishCrash();
            }

            return;
        }

        if (other.gameObject.GetComponentInParent<SpeedBoost>() != null || other.gameObject.GetComponentInParent<FuelBooster>() != null)
        {
            return;
        }

        switch (other.gameObject.tag)
        {
            case "Friendly":
                break;

            case "Finish":

                FinishSequence();

                break;

            default:



                CrashSequence();

                break;


        }




    }

    private void OnCollisionExit(Collision other)
    {
        safeContacts.Remove(other.collider);
    }

    public void StartCrashSequence()
    {
        if (Time.fixedTime < contactsIgnoredUntil) return;
        LastCause = "KillVolumeOrProjectile";

        if (!playerControllable || !isCollidable)
        {
            return;
        }

        CrashSequence();
    }

    public void SetFuelDepleted()
    {
        fuelDepleted = true;

        if (IsOnSafeSurface())
        {
            ScheduleEmptyFuelCrash();
        }
    }

    public void ClearFuelDepleted()
    {
        fuelDepleted = false;
        CancelInvoke(nameof(CrashFromEmptyFuel));
    }

    void ScheduleEmptyFuelCrash()
    {
        if (!fuelDepleted || !playerControllable || !isCollidable || IsInvoking(nameof(CrashFromEmptyFuel)))
        {
            return;
        }

        Invoke(nameof(CrashFromEmptyFuel), emptyFuelSafeDelay);
    }

    void CrashFromEmptyFuel()
    {
        if (!fuelDepleted || !playerControllable || !isCollidable)
        {
            return;
        }

        FinishCrash();
    }

    void CrashSequence()
    {
        FinishCrash();
    }

    void FinishCrash()
    {
        if (TrainingMode)
        {
            CancelInvoke(nameof(CrashFromEmptyFuel));
            playerControllable = false;
            Ended?.Invoke(Outcome.Crash);
            return;
        }

        CancelInvoke(nameof(CrashFromEmptyFuel));
        audioSource.Stop();
        playerControllable = false;

        GetComponent<Movement>().enabled = false;
        ShipHud healthHud = GetComponent<ShipHud>();
        if (healthHud != null)
        {
            healthHud.ShowCrashed();
        }

        crashParticles.Play();
        Invoke("ReloadLevel", crashseq_delay);
        audioSource.PlayOneShot(explode_enginesfx);
    }

    bool IsOnSafeSurface()
    {
        safeContacts.RemoveWhere(contact => contact == null);
        return safeContacts.Count > 0;
    }

    bool IsSafeZone(Transform other)
    {
        Transform current = other;
        while (current != null && current != transform)
        {
            if (current.CompareTag("Friendly") || current.CompareTag("Finish"))
            {
                return true;
            }

            current = current.parent;
        }

        return false;
    }

    void ReloadLevel()
    {
        int scene = SceneManager.GetActiveScene().buildIndex;
        SceneManager.LoadScene(scene);
        GetComponent<Movement>().enabled = true;
    }

    void NextLevel()
    {
        int currentScene = SceneManager.GetActiveScene().buildIndex;
        int nextScene = currentScene + 1;

        if (nextScene == SceneManager.sceneCountInBuildSettings)
        {
            nextScene = 0;
        }
        SceneManager.LoadScene(nextScene);
    }

    void PrevLevel()
    {
        int currentScene = SceneManager.GetActiveScene().buildIndex;

        int nextScene = 0;

        if(currentScene == 0)
        {
            nextScene = SceneManager.sceneCountInBuildSettings - 1;
        }
        else
        {
            nextScene = currentScene - 1;
        }

        SceneManager.LoadScene(nextScene);
    }




    void FinishSequence()
    {
        if (TrainingMode)
        {
            playerControllable = false;
            Ended?.Invoke(Outcome.Landed);
            return;
        }

        // Prevent additional collision sequences.
        playerControllable = false;

        // Disable player movement.
        GetComponent<Movement>().enabled = false;

        // Stop the existing engine sound.
        audioSource.Stop();

        // Configure the AudioSource for landing.
        audioSource.loop = false;
        audioSource.pitch = 1f;
        audioSource.volume = 1f;
        audioSource.spatialBlend = 0f;

        // Assign and play the landing audio.
        audioSource.clip = land_successsfx;
        audioSource.Play();
        successParticles.Play();

        // Wait until the sound finishes, plus an additional delay.
        float totalDelay = land_successsfx.length + finishseq_delay;

        Debug.Log("Landing sequence started.");
        Debug.Log("Landing audio duration: " + land_successsfx.length);
        Debug.Log("Next level in: " + totalDelay + " seconds.");

        Invoke(nameof(NextLevel), totalDelay);
    }


    private void RespondToDebugKeys()
    {
        if (TrainingMode || Keyboard.current == null) return;

        if(Keyboard.current.cKey.wasPressedThisFrame)
        {
            NextLevel();
        }
        else if(Keyboard.current.xKey.wasPressedThisFrame)
        {
            PrevLevel();
        }
        else if(Keyboard.current.vKey.wasPressedThisFrame)
        {
            //if(isCollidable == true)
            //{
            //    isCollidable = false;
            //    GetComponent<BoxCollider>().enabled = false;
            //}
            //else if (isCollidable == false)
            //{
            //    isCollidable = true;
            //    GetComponent<BoxCollider>().enabled = true;
            //}

            isCollidable = !isCollidable;
        }
        else if(Keyboard.current.bKey.wasPressedThisFrame)
        {
            if(GetComponent<BoxCollider>().enabled)
            {
                GetComponent<BoxCollider>().enabled = false;
            }
            else if(!(GetComponent<BoxCollider>().enabled))
            {
                GetComponent<BoxCollider>().enabled = true;
            }
        }

    }
}
