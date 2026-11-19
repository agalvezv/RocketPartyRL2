using System.Collections.Generic;
using System.Linq;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;
using UnityEngine.InputSystem;

// Put this on the PlayerRocket prefab next to Behavior Parameters and Decision Requester.
// Behavior Parameters: name RocketPilot, vector obs size 125, discrete branches [2, 3].
// Decision Requester: period 5, Take Actions Between Decisions ON.
// Agent "Max Step" is counted in physics ticks (50 per second), not decisions.
[RequireComponent(typeof(Rigidbody), typeof(BoxCollider), typeof(Movement))]
[RequireComponent(typeof(CollisionHandler), typeof(ShipHud))]
public class RocketAgent : Agent
{
    const int RayCount = 16;
    const int HazardSlots = 4;
    const int ObsPerHazard = 8;
    const int ObsPerRay = 5;
    // self 8 + goal 2 + pickup 3 + hazards 32 + rays 80 = 125
    public const int VectorObsSize = 13 + HazardSlots * ObsPerHazard + RayCount * ObsPerRay;

    [Header("Scene references")]
    [SerializeField] LevelResetter level;
    [Tooltip("Optional mid-air spawn markers used by the spawn_fraction curriculum.")]
    [SerializeField] Transform[] checkpointSpawns;

    [Header("Rewards")]
    [SerializeField] float landReward = 1f;
    [SerializeField] float crashPenalty = -1f;
    [SerializeField] float fuelEmptyPenalty = -1f;
    [SerializeField] float leftoverFuelBonus = 0.2f;
    [SerializeField] float progressScale = 1f;
    [SerializeField] float timePenaltyPerDecision = 0.0005f;
    [Tooltip("Keep equal to gamma in the trainer YAML.")]
    [SerializeField] float gamma = 0.99f;

    [Header("Spawning")]
    [SerializeField] float startJitterX = 0.8f;       // pad half width 1.825 minus rocket half width 1
    [Range(0f, 1f)] [SerializeField] float startPadShare = 0.5f; // used when spawn_fraction reaches 1

    [Header("Sensing")]
    [SerializeField] float rayLength = 30f;
    [SerializeField] float hazardRange = 25f;

    struct Hazard
    {
        public Collider col;
        public Rigidbody body;
        public Shifter shifter;
        public Dropper dropper;
    }

    Rigidbody rb;
    BoxCollider box;
    Movement movement;
    CollisionHandler handler;
    ShipHud hud;

    Transform finish;
    FuelBooster[] pickups;
    readonly List<Hazard> hazards = new List<Hazard>();
    readonly List<(float dist, int index)> nearby = new List<(float, int)>();
    List<Transform> checkpoints = new List<Transform>();

    Vector3 spawnPos;
    Quaternion spawnRot;
    float initialGoalDistance = 1f;
    float lastPhi;
    int prevThrust;
    int prevRotate;
    bool hadEpisode;
    bool episodeFinished;
    float episodeBeganAt;

    public struct EpisodeReport
    {
        public string Outcome;
        public float FuelLeft;
        public float Seconds;
        public string CrashCause;
        public float CrashX;
        public float CrashSpeed;
    }

    // Eval-only. The editor sets this before play mode. Training builds leave it false,
    // so checkpoint spawns stay in use.
    public static bool EvalStartPadOnly;

    // Editor demo only. When set, a landing plays the game's success sequence and loads
    // the next scene instead of resetting the episode in place.
    public static bool DemoMode;

    public event System.Action<EpisodeReport> EpisodeReported;

    public override void Initialize()
    {
        rb = GetComponent<Rigidbody>();
        box = GetComponent<BoxCollider>();
        movement = GetComponent<Movement>();
        handler = GetComponent<CollisionHandler>();
        hud = GetComponent<ShipHud>();

        CollisionHandler.TrainingMode = !DemoMode;
        movement.agentControlled = true;
        Application.runInBackground = true;
        handler.Ended += OnEnded;

        spawnPos = transform.position;
        spawnRot = transform.rotation;

        GameObject finishObject = GameObject.FindGameObjectWithTag("Finish");
        finish = finishObject != null ? finishObject.transform : null;
        if (finish == null)
        {
            Debug.LogError("RocketAgent: no object tagged Finish in the scene.", this);
        }

        initialGoalDistance = finish != null
            ? Mathf.Max(1f, Vector2.Distance(box.bounds.center, finish.position))
            : 1f;

        pickups = FindObjectsByType<FuelBooster>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        CacheHazards();

        checkpoints = (checkpointSpawns ?? new Transform[0])
            .Where(t => t != null && finish != null)
            .OrderBy(t => Vector2.Distance(t.position, finish.position))
            .ToList();

        if (level == null)
        {
            level = FindFirstObjectByType<LevelResetter>();
        }
    }

    void OnDestroy()
    {
        CollisionHandler.TrainingMode = false;
    }

    void CacheHazards()
    {
        hazards.Clear();
        var seen = new HashSet<GameObject>();

        void Add(GameObject go)
        {
            if (!seen.Add(go))
            {
                return;
            }

            // Prefer the live convex MeshCollider. The BoxCollider on droppers/shifters is a disabled stand-in.
            Collider chosen = null;
            foreach (Collider c in go.GetComponents<Collider>())
            {
                if (c is MeshCollider)
                {
                    chosen = c;
                    break;
                }
                if (chosen == null)
                {
                    chosen = c;
                }
            }

            if (chosen == null)
            {
                return;
            }

            hazards.Add(new Hazard
            {
                col = chosen,
                body = go.GetComponent<Rigidbody>(),
                shifter = go.GetComponent<Shifter>(),
                dropper = go.GetComponent<Dropper>()
            });
        }

        foreach (var s in FindObjectsByType<Spinner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Add(s.gameObject);
        foreach (var s in FindObjectsByType<Shifter>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Add(s.gameObject);
        foreach (var d in FindObjectsByType<Dropper>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Add(d.gameObject);
    }

    // ---------------------------------------------------------------- episode lifecycle

    public override void OnEpisodeBegin()
    {
        if (hadEpisode && !episodeFinished)
        {
            Record("Timeout");
        }

        hadEpisode = true;
        episodeFinished = false;

        if (level != null)
        {
            level.ResetLevel();
        }

        movement.ResetState();
        hud.ResetForEpisode();
        handler.ResetForEpisode();

        Pose pose = ChooseSpawn();
        rb.constraints = RigidbodyConstraints.FreezePositionZ
                         | RigidbodyConstraints.FreezeRotationX
                         | RigidbodyConstraints.FreezeRotationY;
        transform.SetPositionAndRotation(pose.position, pose.rotation);
        Physics.SyncTransforms();
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        prevThrust = 0;
        prevRotate = 0;
        lastPhi = Potential();
        episodeBeganAt = Time.fixedTime;
    }

    Pose ChooseSpawn()
    {
        float f = Academy.Instance.EnvironmentParameters.GetWithDefault("spawn_fraction", 1f);
        int available = Mathf.CeilToInt(Mathf.Clamp01(f) * checkpoints.Count);

        bool useStartPad = EvalStartPadOnly
                           || checkpoints.Count == 0
                           || available == 0
                           || (f >= 0.999f && Random.value < startPadShare);

        if (useStartPad)
        {
            Vector3 p = spawnPos;
            p.x += Random.Range(-startJitterX, startJitterX);
            return new Pose(p, spawnRot);
        }

        Transform marker = checkpoints[Random.Range(0, available)];
        Vector3 q = marker.position;
        q.z = spawnPos.z;
        return new Pose(q, Quaternion.identity);
    }

    void OnEnded(CollisionHandler.Outcome outcome)
    {
        if (episodeFinished)
        {
            return;
        }

        episodeFinished = true;

        if (outcome == CollisionHandler.Outcome.Landed)
        {
            AddReward(landReward + leftoverFuelBonus * hud.FuelFraction);
            Record("Landed");
            Academy.Instance.StatsRecorder.Add("Rocket/FuelLeftOnLanding", hud.FuelFraction);
        }
        else
        {
            AddReward(crashPenalty);
            Record("Crashed");
            string cause = string.IsNullOrEmpty(handler.LastCause) ? "unknown" : handler.LastCause;
            Academy.Instance.StatsRecorder.Add("Rocket/CrashCause/" + cause, 1f, StatAggregationMethod.Sum);
        }

        EndEpisode(); // calls OnEpisodeBegin immediately, which resets the world
    }

    void Record(string outcome)
    {
        var stats = Academy.Instance.StatsRecorder;
        foreach (string name in new[] { "Landed", "Crashed", "FuelEmpty", "Timeout" })
        {
            stats.Add("Rocket/" + name, name == outcome ? 1f : 0f);
        }

        float crashX = 0f;
        float crashSpeed = 0f;
        if (outcome == "Crashed")
        {
            crashX = transform.position.x;
            crashSpeed = rb.linearVelocity.magnitude;
        }

        EpisodeReported?.Invoke(new EpisodeReport
        {
            Outcome = outcome,
            FuelLeft = hud.FuelFraction,
            Seconds = Time.fixedTime - episodeBeganAt,
            CrashCause = outcome == "Crashed" ? handler.LastCause : "",
            CrashX = crashX,
            CrashSpeed = crashSpeed
        });
    }

    // ---------------------------------------------------------------- actions

    public override void OnActionReceived(ActionBuffers actions)
    {
        int thrustAction = actions.DiscreteActions[0];      // 0 off, 1 on
        int rotateAction = actions.DiscreteActions[1];      // 0 none, 1 left, 2 right

        movement.AgentThrust = thrustAction == 1;
        movement.AgentRotate = rotateAction == 1 ? -1 : (rotateAction == 2 ? 1 : 0); // -1 = left arrow

        prevThrust = thrustAction;
        prevRotate = movement.AgentRotate;

        // Empty tank: a Finish touch would only start the 30 s death timer, so the run is lost.
        if (!episodeFinished && hud.CurrentFuel <= 0f)
        {
            episodeFinished = true;
            AddReward(fuelEmptyPenalty);
            Record("FuelEmpty");
            EndEpisode();
        }
    }

    public override void Heuristic(in ActionBuffers actionsOut)
    {
        var a = actionsOut.DiscreteActions;
        Keyboard kb = Keyboard.current;
        if (kb == null)
        {
            return;
        }

        a[0] = (kb.spaceKey.isPressed || kb.upArrowKey.isPressed) ? 1 : 0;
        a[1] = kb.leftArrowKey.isPressed ? 1 : (kb.rightArrowKey.isPressed ? 2 : 0);
    }

    // ---------------------------------------------------------------- reward shaping

    float Potential()
    {
        if (finish == null)
        {
            return 0f;
        }

        return -Vector2.Distance(box.bounds.center, finish.position) / initialGoalDistance;
    }

    // CollectObservations runs once per decision, so shaping is applied at the decision rate.
    void ApplyShaping()
    {
        float phi = Potential();
        AddReward(progressScale * (gamma * phi - lastPhi));
        AddReward(-timePenaltyPerDecision);
        lastPhi = phi;
    }

    // ---------------------------------------------------------------- observations

    public override void CollectObservations(VectorSensor sensor)
    {
        ApplyShaping();

        Bounds rocketBounds = box.bounds;
        Vector2 center = rocketBounds.center;
        Vector2 vel = rb.linearVelocity;

        // Self (8)
        sensor.AddObservation(Mathf.Clamp(vel.x / 25f, -2f, 2f));
        sensor.AddObservation(Mathf.Clamp(vel.y / 25f, -2f, 2f));
        sensor.AddObservation(transform.up.x);   // = -sin(theta)
        sensor.AddObservation(transform.up.y);   // =  cos(theta)
        sensor.AddObservation(hud.FuelFraction);
        sensor.AddObservation(movement.BoostFraction);
        sensor.AddObservation((float)prevThrust);
        sensor.AddObservation((float)prevRotate);

        // Goal (2)
        Vector2 toGoal = finish != null ? (Vector2)finish.position - center : Vector2.zero;
        sensor.AddObservation(Mathf.Clamp(toGoal.x / 50f, -2f, 2f));
        sensor.AddObservation(Mathf.Clamp(toGoal.y / 50f, -2f, 2f));

        // Nearest fuel pickup (3)
        AddNearestPickup(sensor, center);

        // Hazards (32)
        AddHazards(sensor, rocketBounds, center);

        // Rays (80)
        AddRays(sensor, center);
    }

    void AddNearestPickup(VectorSensor sensor, Vector2 center)
    {
        FuelBooster best = null;
        float bestDist = float.MaxValue;

        if (hud.FuelFraction < 0.999f)
        {
            foreach (FuelBooster p in pickups)
            {
                if (p == null || !p.gameObject.activeInHierarchy)
                {
                    continue;
                }

                float d = Vector2.Distance(p.transform.position, center);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                }
            }
        }

        if (best == null)
        {
            sensor.AddObservation(0f);
            sensor.AddObservation(0f);
            sensor.AddObservation(0f);
            return;
        }

        Vector2 rel = (Vector2)best.transform.position - center;
        sensor.AddObservation(1f);
        sensor.AddObservation(Mathf.Clamp(rel.x / 20f, -2f, 2f));
        sensor.AddObservation(Mathf.Clamp(rel.y / 20f, -2f, 2f));
    }

    void AddHazards(VectorSensor sensor, Bounds rocketBounds, Vector2 center)
    {
        // Only hazards whose collider overlaps the rocket's Z slab can ever touch it.
        float zMin = rocketBounds.min.z - 0.5f;
        float zMax = rocketBounds.max.z + 0.5f;

        nearby.Clear();
        for (int i = 0; i < hazards.Count; i++)
        {
            Hazard h = hazards[i];
            if (h.col == null || !h.col.gameObject.activeInHierarchy || !h.col.enabled)
            {
                continue;
            }

            Bounds b = h.col.bounds;
            if (b.max.z < zMin || b.min.z > zMax)
            {
                continue;
            }

            float d = Vector2.Distance(b.center, center);
            if (d <= hazardRange)
            {
                nearby.Add((d, i));
            }
        }

        nearby.Sort((a, b) => a.dist.CompareTo(b.dist));

        for (int slot = 0; slot < HazardSlots; slot++)
        {
            if (slot >= nearby.Count)
            {
                for (int k = 0; k < ObsPerHazard; k++)
                {
                    sensor.AddObservation(0f);
                }
                continue;
            }

            Hazard h = hazards[nearby[slot].index];
            Bounds b = h.col.bounds;
            Vector2 rel = (Vector2)b.center - center;
            Vector2 v = HazardVelocity(h);

            sensor.AddObservation(1f);
            sensor.AddObservation(Mathf.Clamp(rel.x / hazardRange, -1f, 1f));
            sensor.AddObservation(Mathf.Clamp(rel.y / hazardRange, -1f, 1f));
            sensor.AddObservation(Mathf.Clamp(v.x / 10f, -2f, 2f));
            sensor.AddObservation(Mathf.Clamp(v.y / 10f, -2f, 2f));
            sensor.AddObservation(Mathf.Clamp(b.extents.x / 5f, 0f, 2f));
            sensor.AddObservation(Mathf.Clamp(b.extents.y / 5f, 0f, 2f));
            sensor.AddObservation(h.dropper != null
                ? Mathf.Clamp01(h.dropper.SecondsUntilDrop / Mathf.Max(0.01f, h.dropper.CycleSeconds))
                : 0f);
        }
    }

    static Vector2 HazardVelocity(Hazard h)
    {
        if (h.shifter != null)
        {
            return (Vector2)(h.shifter.TravelAxis * (h.shifter.TravelSpeed * h.shifter.TravelSign));
        }

        if (h.dropper != null && h.body != null && !h.body.isKinematic)
        {
            return h.body.linearVelocity;
        }

        return Vector2.zero; // spinners rotate in place
    }

    void AddRays(VectorSensor sensor, Vector2 center)
    {
        Vector3 origin = new Vector3(center.x, center.y, transform.position.z);
        float step = 360f / RayCount;

        for (int i = 0; i < RayCount; i++)
        {
            // Rays are in the rocket frame: ray 0 points along the nose.
            Vector3 dir = Quaternion.AngleAxis(i * step, Vector3.forward) * transform.up;

            float dist = 1f;
            float hazard = 0f, friendly = 0f, finishChannel = 0f, pickup = 0f;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, rayLength, ~0, QueryTriggerInteraction.Collide))
            {
                dist = hit.distance / rayLength;
                Collider c = hit.collider;

                if (c.GetComponentInParent<DangerBoundary>() != null) hazard = 1f;
                else if (c.GetComponentInParent<FuelBooster>() != null || c.GetComponentInParent<SpeedBoost>() != null) pickup = 1f;
                else if (c.CompareTag("Finish")) finishChannel = 1f;
                else if (c.CompareTag("Friendly")) friendly = 1f;
                else hazard = 1f; // Untagged, Obstacles, Enemy, Hit... all fatal
            }

            sensor.AddObservation(dist);
            sensor.AddObservation(hazard);
            sensor.AddObservation(friendly);
            sensor.AddObservation(finishChannel);
            sensor.AddObservation(pickup);
        }
    }
}
