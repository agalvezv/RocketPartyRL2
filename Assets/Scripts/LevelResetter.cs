using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Add to an empty object in each level scene. It snapshots the level when the scene loads
// and restores it between episodes, so training never has to reload the scene.
public class LevelResetter : MonoBehaviour
{
    [Tooltip("The PlayerRocket root. Everything under it is left alone.")]
    [SerializeField] Transform ignoreRoot;

    struct Snapshot
    {
        public Transform target;
        public bool active;
        public Vector3 position;
        public Quaternion rotation;
    }

    readonly List<Snapshot> snapshots = new List<Snapshot>();
    readonly HashSet<Transform> tracked = new HashSet<Transform>();
    Shifter[] shifters;
    Dropper[] droppers;

    void Awake()
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            // Objects that can move, collide, deactivate themselves, or that we reset explicitly.
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Track(c.transform);
            foreach (Spinner s in root.GetComponentsInChildren<Spinner>(true)) Track(s.transform);
            foreach (Shifter s in root.GetComponentsInChildren<Shifter>(true)) Track(s.transform);
            foreach (Dropper d in root.GetComponentsInChildren<Dropper>(true)) Track(d.transform);
            foreach (FuelBooster f in root.GetComponentsInChildren<FuelBooster>(true)) Track(f.transform);
            foreach (SpeedBoost s in root.GetComponentsInChildren<SpeedBoost>(true)) Track(s.transform);
        }

        shifters = FindObjectsByType<Shifter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        droppers = FindObjectsByType<Dropper>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    void Track(Transform t)
    {
        if (ignoreRoot != null && t.IsChildOf(ignoreRoot))
        {
            return;
        }

        if (!tracked.Add(t))
        {
            return;
        }

        snapshots.Add(new Snapshot
        {
            target = t,
            active = t.gameObject.activeSelf,
            position = t.position,
            rotation = t.rotation
        });
    }

    public void ResetLevel()
    {
        foreach (Snapshot s in snapshots)
        {
            if (s.target == null)
            {
                continue;
            }

            s.target.SetPositionAndRotation(s.position, s.rotation);
            if (s.target.gameObject.activeSelf != s.active)
            {
                s.target.gameObject.SetActive(s.active); // pickups come back, helper objects stay off
            }
        }

        if (shifters != null)
        {
            foreach (Shifter s in shifters) if (s != null) s.ResetState();
        }

        if (droppers != null)
        {
            foreach (Dropper d in droppers) if (d != null) d.ResetState();
        }

        Physics.SyncTransforms();
    }
}
