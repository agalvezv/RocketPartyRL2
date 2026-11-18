using UnityEngine;
using UnityEngine.InputSystem;

public class Movement : MonoBehaviour
{
    [SerializeField] InputAction thrust;
    [SerializeField] float thrust_strength = 1000f;

    [SerializeField] InputAction rotation;

    [SerializeField] float rotate_strength = 1f;

    [SerializeField] AudioClip ship_engine;

    [SerializeField] ParticleSystem main_thrustervfx;

    [SerializeField] ParticleSystem left_thrustervfx;

    [SerializeField] ParticleSystem right_thrustervfx;

    [Header("Training")]
    public bool agentControlled;
    public bool AgentThrust { get; set; }
    public int AgentRotate { get; set; }

    float boostDuration = 1f;
    public float BoostFraction => boostTimeRemaining <= 0f ? 0f : boostTimeRemaining / Mathf.Max(0.01f, boostDuration);

    bool ThrustHeld() => agentControlled ? AgentThrust : thrust.IsPressed();
    float RotationInput() => agentControlled ? AgentRotate : rotation.ReadValue<float>();

    public void ResetState()
    {
        movementMultiplier = 1f;
        boostTimeRemaining = 0f;
        SpeedBoostsTaken = 0;
        RestoreJetColor();
        AgentThrust = false;
        AgentRotate = 0;
    }

    //[SerializeField] AudioSource fly_sound;
    AudioSource audioSource;



    Rigidbody player_rb;

    float movementMultiplier = 1f;
    float boostTimeRemaining;
    bool jetColorIsBoosted;
    JetColorState[] boostedJetColors;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        player_rb = GetComponent<Rigidbody>();
        audioSource = GetComponent<AudioSource>();
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        TickSpeedBoost();
        PlayerThrust();
        PlayerRotation();

    }

    public bool IsApplyingThrust()
    {
        if (!isActiveAndEnabled)
        {
            return false;
        }

        return ThrustHeld();
    }

    public int SpeedBoostsTaken { get; private set; }

    public void ApplySpeedBoost(float multiplier, float duration)
    {
        SpeedBoostsTaken++;
        movementMultiplier = multiplier;
        boostTimeRemaining = duration;
        boostDuration = duration;
        SetJetBoostColor();
    }

    void TickSpeedBoost()
    {
        if (boostTimeRemaining <= 0f)
        {
            return;
        }

        boostTimeRemaining -= Time.fixedDeltaTime;
        if (boostTimeRemaining <= 0f)
        {
            movementMultiplier = 1f;
            boostTimeRemaining = 0f;
            RestoreJetColor();
        }
    }

    void SetJetBoostColor()
    {
        if (jetColorIsBoosted)
        {
            return;
        }

        ParticleSystem[] jets = { main_thrustervfx, left_thrustervfx, right_thrustervfx };
        int count = 0;
        for (int i = 0; i < jets.Length; i++)
        {
            if (jets[i] != null)
            {
                count++;
            }
        }

        if (count == 0)
        {
            return;
        }

        boostedJetColors = new JetColorState[count];
        int index = 0;
        for (int i = 0; i < jets.Length; i++)
        {
            if (jets[i] == null)
            {
                continue;
            }

            ParticleSystem.MainModule main = jets[i].main;
            ParticleSystem.ColorOverLifetimeModule lifetime = jets[i].colorOverLifetime;
            boostedJetColors[index] = new JetColorState
            {
                particles = jets[i],
                startColor = SavedParticleColor.Capture(main.startColor),
                lifetimeColor = SavedParticleColor.Capture(lifetime.color)
            };

            main.startColor = Color.blue;
            lifetime.color = BoostVersion(lifetime.color);
            index++;
        }

        jetColorIsBoosted = true;
    }

    void RestoreJetColor()
    {
        if (!jetColorIsBoosted || boostedJetColors == null)
        {
            return;
        }

        for (int i = 0; i < boostedJetColors.Length; i++)
        {
            ParticleSystem particles = boostedJetColors[i].particles;
            if (particles == null)
            {
                continue;
            }

            bool wasPlaying = particles.isPlaying;
            ParticleSystem.MainModule main = particles.main;
            main.startColor = boostedJetColors[i].startColor.ToGradient();

            ParticleSystem.ColorOverLifetimeModule lifetime = particles.colorOverLifetime;
            lifetime.color = boostedJetColors[i].lifetimeColor.ToGradient();

            particles.Clear(true);
            if (wasPlaying)
            {
                particles.Play(true);
            }
        }

        jetColorIsBoosted = false;
        boostedJetColors = null;
    }

    static ParticleSystem.MinMaxGradient BoostVersion(ParticleSystem.MinMaxGradient source)
    {
        bool usesGradient = source.mode == ParticleSystemGradientMode.Gradient || source.mode == ParticleSystemGradientMode.TwoGradients;
        if (!usesGradient)
        {
            return new ParticleSystem.MinMaxGradient(Color.blue);
        }

        GradientColorKey[] colorKeys = source.gradient.colorKeys;
        for (int i = 0; i < colorKeys.Length; i++)
        {
            colorKeys[i].color = Color.blue;
        }

        Gradient blueGradient = new Gradient();
        blueGradient.SetKeys(colorKeys, source.gradient.alphaKeys);
        return new ParticleSystem.MinMaxGradient(blueGradient);
    }

    private void PlayerThrust()
    {
        bool thrusting = ThrustHeld();
        if (thrusting)
        {
            main_thrustervfx.Play();
            if (ship_engine != null && audioSource != null && !audioSource.isPlaying)
            {
                audioSource.PlayOneShot(ship_engine);
            }

            player_rb.AddRelativeForce(Vector3.up * thrust_strength * movementMultiplier * Time.fixedDeltaTime);
        }
        else
        {
            main_thrustervfx.Stop();
            audioSource.Stop();
        }
    }

    private void PlayerRotation()
    {
        float rotationInput = RotationInput();
        if (rotationInput < 0)
        {
            RotateSteppedSequence(rotate_strength, right_thrustervfx, left_thrustervfx);

        }
        else if (rotationInput > 0)
        {
            RotateSteppedSequence(-rotate_strength, left_thrustervfx, right_thrustervfx);
        }
        else
        {
            left_thrustervfx.Stop();
            right_thrustervfx.Stop();
        }
    }

    private void RotatePush(float rotate_power)
    {
        player_rb.freezeRotation = true;
        transform.Rotate(Vector3.forward * rotate_power * Time.fixedDeltaTime);
        player_rb.constraints = RigidbodyConstraints.FreezePositionZ
                              | RigidbodyConstraints.FreezeRotationX
                              | RigidbodyConstraints.FreezeRotationY;
    }

    private void RotateSteppedSequence(float rotate_direction, ParticleSystem activeThruster, ParticleSystem shutThruster)
    {
        RotatePush(rotate_direction);
        activeThruster.Play();
        shutThruster.Stop();
    }

    private void OnEnable()
    {
        thrust.Enable();
        rotation.Enable();
    }

    void OnDisable()
    {
        RestoreJetColor();
    }

    struct JetColorState
    {
        public ParticleSystem particles;
        public SavedParticleColor startColor;
        public SavedParticleColor lifetimeColor;
    }

    struct SavedParticleColor
    {
        public ParticleSystemGradientMode mode;
        public Color colorMin;
        public Color colorMax;
        public GradientColorKey[] minColorKeys;
        public GradientAlphaKey[] minAlphaKeys;
        public GradientColorKey[] maxColorKeys;
        public GradientAlphaKey[] maxAlphaKeys;

        public static SavedParticleColor Capture(ParticleSystem.MinMaxGradient source)
        {
            SavedParticleColor saved = new SavedParticleColor
            {
                mode = source.mode,
                colorMin = source.colorMin,
                colorMax = source.colorMax
            };

            if (source.mode == ParticleSystemGradientMode.Gradient || source.mode == ParticleSystemGradientMode.TwoGradients)
            {
                saved.maxColorKeys = source.gradient.colorKeys;
                saved.maxAlphaKeys = source.gradient.alphaKeys;
            }

            if (source.mode == ParticleSystemGradientMode.TwoGradients)
            {
                saved.minColorKeys = source.gradientMin.colorKeys;
                saved.minAlphaKeys = source.gradientMin.alphaKeys;
            }

            return saved;
        }

        public ParticleSystem.MinMaxGradient ToGradient()
        {
            switch (mode)
            {
                case ParticleSystemGradientMode.TwoColors:
                    return new ParticleSystem.MinMaxGradient(colorMin, colorMax);
                case ParticleSystemGradientMode.Gradient:
                    return new ParticleSystem.MinMaxGradient(BuildGradient(maxColorKeys, maxAlphaKeys));
                case ParticleSystemGradientMode.TwoGradients:
                    return new ParticleSystem.MinMaxGradient(
                        BuildGradient(minColorKeys, minAlphaKeys),
                        BuildGradient(maxColorKeys, maxAlphaKeys));
                default:
                    return new ParticleSystem.MinMaxGradient(colorMax);
            }
        }

        static Gradient BuildGradient(GradientColorKey[] colorKeys, GradientAlphaKey[] alphaKeys)
        {
            Gradient gradient = new Gradient();
            gradient.SetKeys(colorKeys, alphaKeys);
            return gradient;
        }
    }
}
