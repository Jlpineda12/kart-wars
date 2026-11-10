using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// Arcade kart controller (Mario Kart style) driven by a physics sphere.
///
/// Movement is "velocity shaping": every physics step the sphere velocity is
/// split into forward / sideways / vertical parts and each part is steered
/// toward what an arcade kart should do. That keeps handling tight and
/// predictable regardless of the Rigidbody mass (300 in the scene).
///
/// Input comes from KartInputHandler (humans), KartAIInput (bots) or the
/// network (remote karts, see RemoteKartDriver).
public class VehicleController : MonoBehaviour
{
    public Transform kartModel;
    public Transform kartNormal;
    public Rigidbody sphere;

    public List<ParticleSystem> primaryParticles   = new List<ParticleSystem>();
    public List<ParticleSystem> secondaryParticles = new List<ParticleSystem>();

    [HideInInspector] public bool  inputLocked = true;  // locked until GO!
    [HideInInspector] public float currentSpeed;        // signed forward speed (m/s)
    float rotate, currentRotate;
    int   driftDirection;
    float driftPower;
    [HideInInspector] public int driftMode = 0;
    bool  first, second, third;
    Color c;

    [Header("Bools")]
    public bool drifting;

    [Header("Parameters")]
    [Tooltip("Legacy value kept for scene compatibility. Speed is now set by Top Speed Kmh.")]
    public float acceleration = 30f;
    [Tooltip("Turn rate in degrees per second at full lock")]
    public float steering     = 80f;
    [Tooltip("Extra arcade gravity (m/s²) on top of Physics.gravity")]
    public float gravity      = 10f;
    public LayerMask layerMask;

    [Header("Model Parts")]
    public Transform frontWheels;
    public Transform backWheels;

    [Header("Particles")]
    public Transform wheelParticles;
    public Transform flashParticles;
    public Color[]   turboColors;

    [Header("Posición")]
    public float heightOffset = 0.4f;

    [Header("Boost Levels (legacy, unused)")]
    public float boostLevel1 = 10f;
    public float boostLevel2 = 20f;
    public float boostLevel3 = 35f;

    [Header("Drift Feel")]
    [Tooltip("Legacy (scene compatibility). The hop now uses Hop Velocity.")]
    public float hopForce        = 4.2f;
    [Tooltip("Legacy (unused).")]
    public float outwardSlide    = 6f;
    public float driftChargeRate = 60f;   // charge points per second

    [Header("Arcade Handling")]
    public float topSpeedKmh       = 105f;
    [Tooltip("Seconds to reach ~90% of top speed from standstill")]
    public float accelTime         = 2.6f;
    public float reverseSpeedKmh   = 28f;
    public float brakeDecel        = 34f;
    public float coastDecel        = 7f;
    [Tooltip("How fast sideways sliding is removed when gripping (1/s)")]
    public float lateralGrip       = 10f;
    [Tooltip("Legacy (unused). See Drift Grip.")]
    public float driftLateralGrip  = 4.2f;
    [Range(0f, 1f)] public float airSteerFactor = 0.35f;
    [Range(0.2f, 1f)] public float offroadSpeedFactor = 0.6f;
    public string[] offroadKeywords = { "GRASS", "GRAVEL", "SAND", "DIRT", "MUD" };

    [Header("Mario Kart Turning (degrees per second)")]
    public float steerRateLowSpeed = 115f;   // normal steering when slow (nimble)
    public float steerRateTopSpeed = 52f;    // normal steering at top speed (wide)
    public float driftRateNeutral  = 62f;    // drifting, stick centred
    public float driftRateInward   = 92f;    // drifting, stick into the turn (tight)
    public float driftRateOutward  = 34f;    // drifting, stick away (wide, never straight)
    public float driftGrip         = 9f;     // legacy (scene compatibility): the drift now really slides, see below

    [Header("Sliding drift (body turns faster than the kart travels)")]
    [Tooltip("Share of the yaw that also turns the velocity while drifting. 1 = on rails (old), lower = the tail swings out and the kart slides")]
    [Range(0f, 1f)] public float driftVelocityCarry = 0.32f;
    [Tooltip("Sideways grip while drifting (1/s). Low = long loose slides")]
    public float driftSlideGrip = 1.8f;
    [Tooltip("Slip angle where the tyres bite back hard (never a full spin)")]
    public float driftMaxSlip = 50f;
    [Tooltip("Normal driving: share of the yaw that turns the velocity (a little slip at speed)")]
    [Range(0.5f, 1f)] public float gripVelocityCarry = 0.88f;
    [NonSerialized] public float slipAngle;                 // signed degrees between heading and travel (HUD / VFX / audio)
    public float driftVisualAngle  = 30f;    // how far the body swings into the drift
    public float hopVelocity       = 3.2f;   // small Mario Kart hop
    public float hopDuration       = 0.26f;  // time to choose the drift side in the air
    public float driftCommitDelay  = 0.07f;  // drift engages this long into the hop (not on landing)
    [Range(0f, 1f)] public float driftExitCarry = 0.5f;  // share of the body angle turned into heading on release
    public float driftStickSmoothing = 5f;   // how fast the arc follows the stick (keyboard friendly)

    [Header("Tyres (F1 compounds)")]
    public TyreCompound tyreCompound = TyreCompound.Medium;
    [NonSerialized] public bool pitOverride, pitHold;     // set by PitStop while in the pit lane
    [NonSerialized] public float pitSteer, pitSpeedLimitKmh;
    /// In the box: the crew rolls the kart onto its marks (centre of the painted box, straight).
    [NonSerialized] public bool pitPark;
    [NonSerialized] public Vector3 pitParkPos;
    [NonSerialized] public float pitParkYaw;
    [NonSerialized] public TyreCompound startTyre = TyreCompound.Medium;   // fitted at every race start
    [NonSerialized] public bool remoteInPit;                                 // online ghost is in the pit lane
    [NonSerialized] public bool rescuing;                                    // carried by the rescue drone
    public void NotifyRescue() { CancelDrift(); OnRespawn?.Invoke(); }
    [HideInInspector] public bool pitPressed;              // request / cycle a pit stop (consumed by PitStop)
    [HideInInspector] public bool radioTalkHeld;           // push-to-talk (team radio)
    [HideInInspector] public int quickChat;                // 1..4 = quick radio message (consumed by TeamRadio)
    [HideInInspector] public float drsBoost = 1f;          // DRS top speed bonus (set by RaceManager)
    /// Tyres only wear on circuits that have a pit lane.
    public static bool TyreWearEnabled = true;
    /// Tyre temperature (see Tyres.HeatTarget) and puncture state. Owner-side only.
    [NonSerialized] public float tyreHeat = Tyres.GridHeat;
    [NonSerialized] public bool punctured;
    [NonSerialized] public int punctures;
    bool crashSpin;
    public event Action OnPuncture;

    [Header("Neumáticos (legacy)")]
    public TireData currentTire;
    [Range(0f, 1f)] public float tireWear = 0f;
    public float tireTemperature = 20f;
    [Range(0f, 1f)] public float tireInfluence = 0.3f;

    // ── Public state for HUD, camera, audio, AI, network ───────
    [HideInInspector] public float currentSpeedKmh;
    [HideInInspector] public bool  isDrifting;
    [HideInInspector] public bool  isGrounded = true;
    [HideInInspector] public bool  isBoosting;
    [HideInInspector] public bool  isSpunOut;
    [HideInInspector] public bool  isOffroad;
    [NonSerialized] public bool inWater;          // shallow ford (Road_VADO*): slower, less grip, tyres cool down, spray
    float lastLavaBurn = -10f;
    // Second pass on the Colombian circuits (Nov 2026):
    //  • GIANT JUMPS: a JumpRamp_*GIGANTE* take-off with enough speed (the turbo pads on the climb, a
    //    drift turbo, a mushroom) is a TURBO JUMP: a big kick and long hang time over the abyss.
    //    Without the speed the kart drops into the gap and the drone fetches it.
    //  • UNDER WATER: below the lake surface (WaterSurfaceY, set by the circuit) the kart is floaty
    //    (buoyancy), a little slower, with bubbles and the underwater camera look
    //  • LAVA pools: a burn pops the kart up in flames (crash + spin + tyre damage)
    [NonSerialized] public bool turboJump, underwater;
    public static float WaterSurfaceY = float.NaN;
    public event Action OnTurboJump;              // cleared the giant ramp at turbo speed
    public event Action<bool> OnUnderwater;       // dived / surfaced
    [HideInInspector] public float speedMultiplier = 1f;   // difficulty / rubber banding
    [HideInInspector] public float handlingMultiplier = 1f; // CPU pace (Hard / Expert lap targets): turn rate + grip
    [NonSerialized] public bool lookBackHeld;              // rear view camera (L3 / C / ,)
    [NonSerialized] public float invulnerableUntil;        // bullet item
    [NonSerialized] public float itemSpeedFactor = 1f;     // lightning: shrunk karts are slower
    [NonSerialized] public float momentumBoost = 1f;
    [NonSerialized] public Collider groundCollider;        // what the kart stands on (rescue: off the circuit?)        // FLOW meter (KartMomentum): +1% per level
    [HideInInspector] public int   weight = 3;             // 1 light .. 5 heavy (character stat)
    [HideInInspector] public bool  remoteControlled;       // online kart driven by snapshots
    [HideInInspector] public float slipstreamCharge01;
    /// Aero part bonus (GT wing): drift charge multiplier.
    [NonSerialized] public float driftChargeBonus = 1f;
    /// 2nd / 3rd within 1.8 s of the leader: wider, faster slipstream (anti-runaway leader).
    public bool IsChaser { get; private set; }
    /// Turbo chain: purple mini-turbo → boost pad / trick keeps the purple tier (Sacred Fire style).
    public int TurboChain { get; private set; }
    public float TurboReserve => turboReserve;
    public event Action<int> OnTurboChain;            // chain count (2, 3, ...)
    public bool IsSpinningOut => isSpunOut;
    KartStar starCache; bool starLooked;
    public bool IsInvulnerable
    {
        get
        {
            if (!starLooked || starCache == null) { starCache = GetComponent<KartStar>(); starLooked = true; }
            return (starCache != null && starCache.IsActive) || Time.time < invulnerableUntil;
        }
    }
    public int  CurrentDriftDirection => driftDirection;
    public float TopSpeed => topSpeedKmh / 3.6f;
    public float ForwardSpeed => currentSpeed;
    public float BoostMultiplier => boostMultiplier;
    /// What caused the current boost: 0 slipstream, 1 blue, 2 orange, 3 purple mini-turbo, 4 item / pad / trick / start
    public int BoostTier { get; private set; } = 4;
    public float BoostTimeLeft => boostTimer;

    // ── Input from KartInputHandler / KartAIInput ──────────────
    [HideInInspector] public bool  throttleHeld;
    [HideInInspector] public bool  brakeHeld;
    [HideInInspector] public float steerInput;
    [HideInInspector] public bool  driftPressed;
    [HideInInspector] public bool  driftHeld;
    [HideInInspector] public bool  handbrakeHeld;
    [HideInInspector] public bool  useItemPressed;
    [HideInInspector] public bool  useItemHeld;          // item button held (aiming)
    [HideInInspector] public bool  resetPressed;

    // ── Game feel events ───────────────────────────────────────
    public event Action        OnHop;
    public event Action<int>   OnDriftStart;      // direction -1 / +1
    public event Action<int>   OnDriftLevel;      // 1..3 (mini, super, ultra)
    public event Action<int>   OnBoostReleased;   // drift boost level released
    public event Action<float> OnBoost;           // any boost, strength 0..1
    public event Action<float> OnLand;            // landing impact 0..1
    public event Action<float> OnBump;            // wall / kart impact 0..1
    /// Every real contact with a wall / obstacle / kart: (contact point, normal, impact speed m/s, other kart). VFX only.
    public event Action<Vector3, Vector3, float, VehicleController> OnImpact;
    public event Action        OnSpinOut;
    public event Action<int>   OnStartResult;     // +1 rocket start, -1 stalled
    public event Action        OnRespawn;
    public event Action        OnTrick;           // mid-air trick performed
    public event Action        OnCrash;           // hit an obstacle / wall head-on: big time loss

    // ── Internal state ─────────────────────────────────────────
    float boostTimer;
    float boostMultiplier = 1f;
    float spinOutTimer;
    float stallTimer;
    float slipstreamTimer;
    float turboReserve, chaserCheck;
    float hopWindow;
    bool  hopHeld;          // drift button still held since the last hop
    bool  hoppedThisAir, trickDone, trickPending, trickAnimating;
    // Trick rules: only after a real launch (ramp / crest / big drop), never after a hop,
    // boost only for a proper air time, and a short cooldown so mashing the button pays nothing
    bool  hopLaunch, rampLaunch;
    float launchVy, trickCooldown, launchGrace;
    public const float TrickMinAir = 0.32f;
    int   pendingDriftDir;
    float driftVis, driftVisVel, pitchVis, pitchVel;   // visual springs
    float driftInwardSmooth;                             // smoothed stick into the drift (-1..1)
    float exitYawRemaining;                              // body angle still being turned into heading after a drift
    float airTime;
    string lastGroundName;
    float resetCooldown;
    bool  wasGrounded = true;
    float physYaw, prevPhysYaw;
    Vector3 groundNormal = Vector3.up;
    Vector3 initialSpawnPos;
    Quaternion initialSpawnRot;
    float throttlePressTime = -999f;
    bool  prevThrottle;
    int   pathHint = -1;
    const int KartLayer = 6;

    static PhysicsMaterial kartPhysicsMaterial;
    static readonly Dictionary<Collider, bool> offroadCache = new Dictionary<Collider, bool>();
    static readonly List<VehicleController> allKarts = new List<VehicleController>();
    public static IReadOnlyList<VehicleController> All => allKarts;

    void Awake()
    {
        // Clear stale serialized state (scene YAML had drifting: 1)
        drifting       = false;
        isDrifting     = false;
        driftPower     = 0f;
        driftMode      = 0;
        first = second = third = false;

        // Normalize legacy values from the scene/prefab (steering: 15, hopForce: 4)
        if (steering < 45f)        steering = 78f;
        if (hopForce < 3f || hopForce > 7f) hopForce = 4.2f;
        if (driftChargeRate < 65f) driftChargeRate = 70f;

        physYaw = prevPhysYaw = transform.eulerAngles.y;
        KartIdentity.For(this);
        if (GetComponent<KartVFX>() == null) gameObject.AddComponent<KartVFX>();
        PitStop.For(this);
        KartRescue.For(this);

        if (sphere != null)
        {
            sphere.interpolation          = RigidbodyInterpolation.Interpolate;
            sphere.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            sphere.linearDamping          = 0.05f;  // drag is handled in code
            sphere.angularDamping         = 0.05f;
            sphere.maxDepenetrationVelocity = 6f;
            initialSpawnPos = sphere.transform.position;

            // Frictionless, slightly bouncy sphere: slides along walls instead of sticking
            if (kartPhysicsMaterial == null)
            {
                kartPhysicsMaterial = new PhysicsMaterial("KartSphere")
                {
                    dynamicFriction = 0f,
                    staticFriction  = 0f,
                    bounciness      = 0.12f,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounceCombine   = PhysicsMaterialCombine.Maximum
                };
            }
            var col = sphere.GetComponent<Collider>();
            if (col != null) col.sharedMaterial = kartPhysicsMaterial;

            var relay = sphere.GetComponent<KartCollisionRelay>();
            if (relay == null) relay = sphere.gameObject.AddComponent<KartCollisionRelay>();
            relay.vehicle = this;
        }
        else
        {
            initialSpawnPos = transform.position;
        }
        initialSpawnRot = transform.rotation;

        // Karts live on the "Kart" layer so the ground ray never hits them.
        // (The scene had karts AND the track on "Ignore Raycast", so the old
        // ground check could never find the floor.)
        SetLayerRecursively(transform, KartLayer);
        if (sphere != null) SetLayerRecursively(sphere.transform, KartLayer);
    }

    void OnEnable()  { if (!allKarts.Contains(this)) allKarts.Add(this); }
    void OnDisable() { allKarts.Remove(this); }

    static void SetLayerRecursively(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform child in t) SetLayerRecursively(child, layer);
    }

    [Header("Legacy particles")]
    [Tooltip("Old prefab particles (WheelParticles / Particles). KartVFX replaces them.")]
    public bool useLegacyParticles = false;

    void Start()
    {
        if (!useLegacyParticles && GetComponent<KartVFX>() != null)
        {
            if (wheelParticles != null) wheelParticles.gameObject.SetActive(false);
            if (flashParticles != null) flashParticles.gameObject.SetActive(false);
            return;
        }
        if (wheelParticles != null)
        {
            for (int g = 0; g < Mathf.Min(2, wheelParticles.childCount); g++)
            {
                Transform group = wheelParticles.GetChild(g);
                for (int i = 0; i < group.childCount; i++)
                {
                    var ps = group.GetChild(i).GetComponent<ParticleSystem>();
                    if (ps != null && !primaryParticles.Contains(ps)) primaryParticles.Add(ps);
                }
            }
        }

        if (flashParticles != null)
        {
            foreach (ParticleSystem p in flashParticles.GetComponentsInChildren<ParticleSystem>())
                if (!secondaryParticles.Contains(p)) secondaryParticles.Add(p);
        }
    }

    // ════════════════════════════════════════════════════════════
    //  UPDATE: input interpretation + visuals
    // ════════════════════════════════════════════════════════════
    void Update()
    {
        if (sphere == null) return;

        // Follow the physics sphere; yaw is interpolated between physics steps
        transform.position = sphere.transform.position - new Vector3(0f, heightOffset, 0f);
        if (!remoteControlled && !rescuing)
        {
            float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
            transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(prevPhysYaw, physYaw, alpha), 0f);
        }

        if (remoteControlled || rescuing)
        {
            UpdateVisuals();
            return;
        }

        currentSpeedKmh = sphere.linearVelocity.magnitude * 3.6f;

        // Remember when throttle was pressed (rocket start timing)
        if (throttleHeld && !prevThrottle) throttlePressTime = Time.time;
        prevThrottle = throttleHeld;

        if (!inputLocked)
        {
        }

        // Respawn on button or when falling off the world
        if (resetCooldown > 0f) resetCooldown -= Time.deltaTime;
        if ((resetPressed && !inputLocked) || transform.position.y < -15f)
        {
            resetPressed = false;
            if (resetCooldown <= 0f) ResetToTrack();
            return;
        }

        if (stallTimer > 0f) stallTimer -= Time.deltaTime;

        // Spin-out (hit by an item)
        if (spinOutTimer > 0f)
        {
            spinOutTimer -= Time.deltaTime;
            isSpunOut = spinOutTimer > 0f;
            rotate = 0f;
            currentRotate = Mathf.Lerp(currentRotate, 0f, Time.deltaTime * 10f);
            if (drifting) CancelDrift();
            UpdateVisuals();
            return;
        }

        if (turboReserve > 0f) { turboReserve -= Time.deltaTime; if (turboReserve <= 0f) TurboChain = 0; }
        if (boostTimer > 0f)
        {
            boostTimer -= Time.deltaTime;
            isBoosting = boostTimer > 0f;
            if (!isBoosting) boostMultiplier = 1f;
        }

        UpdateSlipstream();

        if (inputLocked)
        {
            rotate = 0f;
            currentRotate = 0f;
            UpdateVisuals();
            return;
        }

        // Pit lane: the crew drives (limiter, steer into the box, stop)
        if (pitOverride)
        {
            steerInput = pitSteer;
            throttleHeld = !pitHold;
            brakeHeld = false;
            driftHeld = false;
            driftPressed = false;
            if (drifting) CancelDrift();
        }

        // ── Steering ───────────────────────────────────────────
        rotate = 0f;
        if (Mathf.Abs(steerInput) > 0.01f && !drifting)
            Steer(steerInput > 0f ? 1 : -1, Mathf.Abs(steerInput));

        // ── Trick: drift button in mid-air after a real jump (not a hop) ──
        bool realJump = !hopLaunch && !hoppedThisAir && (rampLaunch || launchVy > 2.6f || airTime > 0.45f);
        if (driftPressed && !isGrounded && realJump && !trickDone && trickCooldown <= 0f && airTime > 0.05f)
        {
            trickDone = trickPending = true;
            driftPressed = false;
            if (kartModel != null)
            {
                kartModel.DOComplete();
                float dir = steerInput >= 0f ? -1f : 1f;
                trickAnimating = true;
                kartModel.DOLocalRotate(new Vector3(0f, 0f, 360f * dir), 0.45f, RotateMode.FastBeyond360)
                         .SetEase(Ease.OutQuad).OnComplete(() => { kartModel.localEulerAngles = Vector3.zero; trickAnimating = false; });
            }
            OnTrick?.Invoke();
        }

        // ── Hop & drift entry (Mario Kart 8) ───────────────────
        // Press drift = small hop. The direction held during the hop picks the side;
        // the drift engages on landing. Holding the button and steering later also commits.
        if (driftPressed && isGrounded && !drifting && hopWindow <= 0f)
        {
            Vector3 vel = sphere.linearVelocity;
            if (vel.y < 0f) { vel.y = 0f; sphere.linearVelocity = vel; }
            sphere.AddForce(Vector3.up * hopVelocity, ForceMode.VelocityChange);
            hopWindow = hopDuration;
            hopHeld = true;
            hoppedThisAir = true;
            pendingDriftDir = Mathf.Abs(steerInput) > 0.3f ? (steerInput > 0f ? 1 : -1) : 0;

            if (kartModel != null && kartModel.parent != null)
            {
                kartModel.parent.DOComplete();
                kartModel.parent.DOPunchPosition(Vector3.up * 0.32f, hopDuration + 0.05f, 2, 0.4f);
                kartModel.parent.DOPunchScale(new Vector3(-0.08f, 0.14f, -0.06f), hopDuration, 4, 0.7f);
            }
            OnHop?.Invoke();
        }
        driftPressed = false;
        if (!driftHeld) hopHeld = false;

        if (hopWindow > 0f)
        {
            hopWindow -= Time.deltaTime;
            if (Mathf.Abs(steerInput) > 0.3f) pendingDriftDir = steerInput > 0f ? 1 : -1;
            bool committed = hopDuration - hopWindow >= driftCommitDelay;
            if (committed && hopHeld && pendingDriftDir != 0 && currentSpeedKmh > 18f)
                StartDrift(pendingDriftDir);          // drift starts in the air, like Mario Kart 8
        }
        else if (!drifting && hopHeld && isGrounded && Mathf.Abs(steerInput) > 0.35f && currentSpeedKmh > 18f)
        {
            StartDrift(steerInput > 0f ? 1 : -1);     // late commit while still holding the button
        }

        // ── Drift charging ────────────────────────────────────
        if (drifting)
        {
            // Stick into the turn = tight arc, stick outward = wide arc (never straight)
            float inward = Mathf.Clamp(steerInput * driftDirection, -1f, 1f);
            driftInwardSmooth = Mathf.MoveTowards(driftInwardSmooth, inward, driftStickSmoothing * Time.deltaTime);
            rotate = DriftRate(driftInwardSmooth) * driftDirection;

            // Steering into the turn charges the mini-turbo a bit faster
            float powerControl = Remap(inward, -1f, 1f, 0.75f, 1.15f);
            if (isGrounded) driftPower += powerControl * driftChargeRate * driftChargeBonus * Time.deltaTime;
            ColorDrift();
        }

        // ── Drift release ─────────────────────────────────────
        if (drifting && (!driftHeld || currentSpeedKmh < 10f || brakeHeld))
        {
            if (currentSpeedKmh < 10f || brakeHeld) CancelDrift(); else Boost();
        }

        currentRotate = Mathf.Lerp(currentRotate, rotate, Time.deltaTime * (drifting ? 7f : 12f));

        UpdateVisuals();
    }

    void UpdateVisuals()
    {
        float dt = Time.deltaTime;
        float inwardVis = drifting ? Mathf.Clamp(steerInput * driftDirection, -1f, 1f) : 0f;

        // Body swing into the drift: spring with a little overshoot (the Mario Kart "snap")
        // The kart now really slides (slipAngle), so the visual swing only adds a little on top
        float targetSwing = drifting ? driftDirection * (driftVisualAngle * 0.4f + 7f * inwardVis)
                          : (hopWindow > 0f ? pendingDriftDir * 10f : exitYawRemaining);
        driftVisVel += ((targetSwing - driftVis) * 170f - driftVisVel * 15f) * dt;
        driftVis    += driftVisVel * dt;
        pitchVel    += (-pitchVis * 130f - pitchVel * 11f) * dt;
        pitchVis    += pitchVel * dt;

        if (kartModel != null && kartModel.parent != null && !isSpunOut)
        {
            kartModel.parent.localRotation = Quaternion.Euler(pitchVis, driftVis, 0f);

            if (!trickAnimating)
            {
                float targetY    = drifting ? 0f : steerInput * 10f;
                float targetRoll = drifting ? -driftDirection * (5f + 2f * inwardVis)
                                            : -steerInput * Mathf.Clamp01(currentSpeedKmh / 60f) * 4f;
                float newY = Mathf.LerpAngle(kartModel.localEulerAngles.y, targetY, dt * 10f);
                float newZ = Mathf.LerpAngle(kartModel.localEulerAngles.z, targetRoll, dt * 8f);
                kartModel.localEulerAngles = new Vector3(0f, newY, newZ);
            }
        }

        // Front wheels: steer normally, counter-steer while drifting
        if (frontWheels != null)
        {
            float wheelTarget = drifting ? -driftDirection * 14f + steerInput * 8f : steerInput * 22f;
            float steerY = Mathf.LerpAngle(frontWheels.localEulerAngles.y, wheelTarget, dt * 14f);
            frontWheels.localEulerAngles = new Vector3(0f, steerY, 0f);
        }

        float rollDir   = currentSpeed >= -0.1f ? 1f : -1f;
        float rollSpeed = rollDir * (currentSpeedKmh / 3.6f) * Time.deltaTime * 65f;
        if (stallTimer > 0f) rollSpeed = 1400f * Time.deltaTime; // wheel spin on a stalled start

        if (frontWheels != null)
            foreach (Transform wheel in frontWheels) wheel.Rotate(rollSpeed, 0f, 0f, Space.Self);
        if (backWheels != null)
            foreach (Transform wheel in backWheels) wheel.Rotate(rollSpeed, 0f, 0f, Space.Self);
    }

    // ════════════════════════════════════════════════════════════
    //  FIXED UPDATE: physics
    // ════════════════════════════════════════════════════════════
    void FixedUpdate()
    {
        if (sphere == null || remoteControlled || rescuing) return;
        float dt = Time.fixedDeltaTime;

        // 1. Ground detection (karts are on their own layer, so the ray only sees track)
        int groundMask = layerMask.value & ~(1 << KartLayer);
        if (groundMask == 0) groundMask = ~(1 << KartLayer);

        Vector3 rayOrigin = sphere.position + Vector3.up * 0.1f;
        float sphereRadius = 0.85f;
        if (sphere.TryGetComponent(out SphereCollider sc)) sphereRadius = sc.radius * sphere.transform.lossyScale.y;
        bool hit = Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hitNear,
                                   sphereRadius + 0.45f, groundMask, QueryTriggerInteraction.Ignore);
        isGrounded = hit;

        if (isGrounded)
        {
            groundNormal = hitNear.normal;
            isOffroad = IsOffroadSurface(hitNear.collider);
            groundCollider = hitNear.collider;
            string gn = groundCollider.name;
            inWater = gn.StartsWith("Road_VADO");
            // Lava burns: the full crash (spin, debris, smoke), tyre damage, then the drone takes you out
            if (gn.StartsWith("Water_Lava") && !remoteControlled && Time.time - lastLavaBurn > 3f)
            {
                lastLavaBurn = Time.time;
                Crash(Vector3.up, true);
                Vector3 lv = sphere.linearVelocity;
                sphere.linearVelocity = new Vector3(lv.x * 0.6f, 9.5f, lv.z * 0.6f);   // the hot-foot pop
                launchGrace = 0.3f;
                tireWear = Mathf.Clamp01(tireWear + 0.06f);
                KartVFX.WorldBurst(transform.position + Vector3.up * 0.6f, 26, false, 7f);
            }
        }
        else
        {
            groundNormal = Vector3.Slerp(groundNormal, Vector3.up, dt * 4f);
            inWater = false;
        }

        if (isGrounded && !wasGrounded)
        {
            float impact = Mathf.Clamp01(airTime / 0.9f);
            if (airTime > 0.12f && kartModel != null && kartModel.parent != null)
            {
                kartModel.parent.DOComplete();
                kartModel.parent.DOPunchScale(new Vector3(0.08f, -0.12f, 0.08f) * (0.6f + impact), 0.2f, 4, 0.6f);
            }
            if (airTime > 0.12f) OnLand?.Invoke(impact);
            if (trickPending)
            {
                trickPending = false;
                trickCooldown = 1.1f;
                if (airTime >= TrickMinAir)
                {
                    sphere.AddForce(Quaternion.Euler(0f, physYaw, 0f) * Vector3.forward * 5f, ForceMode.VelocityChange);
                    ApplyExternalBoost(1.3f, 0.9f);
                    ChainBoost();
                }
            }
        }
        // Take-off: remember what launched us (a hop never counts as a jump)
        if (!isGrounded && wasGrounded)
        {
            hopLaunch = hopWindow > 0f || hoppedThisAir;
            launchVy = sphere.linearVelocity.y;
            rampLaunch = lastGroundName != null && (lastGroundName.StartsWith("JumpRamp") || lastGroundName.StartsWith("Crest"));
            if (lastGroundName != null && lastGroundName.Contains("GIGANTE") && !turboJump && !remoteControlled)
            {
                Vector3 v0 = sphere.linearVelocity;
                Vector3 flat0 = new Vector3(v0.x, 0f, v0.z);
                bool clears = isBoosting || v0.magnitude >= TurboJumpMinSpeed;      // v0: the lip is steep, the speed is mostly climbing
                // bumps on the way up also leave the ground: only the real lip counts (no ramp ahead)
                if (flat0.sqrMagnitude > 1f && Physics.Raycast(sphere.position + flat0.normalized * 2.5f + Vector3.up, Vector3.down, out RaycastHit ahead, 3.5f, groundMask, QueryTriggerInteraction.Ignore)
                    && ahead.collider.name.StartsWith("JumpRamp")) clears = false;
                if (clears)
                {
                    // Turbo jump: ~2.1 s of flight ≈ 80 m, over the abyss and down onto the landing slope
                    // the landing lies along the road: a small nudge (≤ 14°) so a slightly crooked take-off still makes it
                    Vector3 dir = flat0.normalized;
                    var jumpPath = AIWaypointPath.Get();
                    if (jumpPath != null)
                    {
                        int jumpHint = -1;
                        float along = jumpPath.Project(sphere.position, ref jumpHint, out _, out _);
                        Vector3 to = jumpPath.GetPointAtDistance(along + 80f) - sphere.position; to.y = 0f;
                        float nudge = Mathf.Clamp(Vector3.SignedAngle(dir, to, Vector3.up), -14f, 14f);
                        dir = Quaternion.Euler(0f, nudge, 0f) * dir;
                        physYaw += nudge;
                    }
                    sphere.linearVelocity = dir * Mathf.Max(v0.magnitude, TurboJumpSpeed) + Vector3.up * TurboJumpLift;
                    turboJump = true;
                    OnTurboJump?.Invoke();
                }
            }
        }
        if (turboJump && isGrounded) turboJump = false;
        bool below = !float.IsNaN(WaterSurfaceY) && sphere.position.y < WaterSurfaceY - 0.4f;
        if (below != underwater) { underwater = below; OnUnderwater?.Invoke(below); }
        if (isGrounded && groundCollider != null && launchGrace <= 0f) lastGroundName = groundCollider.name;
        if (trickCooldown > 0f) trickCooldown -= dt;
        if (launchGrace > 0f) launchGrace -= dt;
        airTime = isGrounded ? 0f : airTime + dt;
        // Still inside the hop (the ground ray can touch for a frame): keep it marked as a hop
        if (isGrounded && hopWindow <= 0f) { hoppedThisAir = false; trickDone = false; hopLaunch = false; rampLaunch = false; launchVy = 0f; }
        wasGrounded = isGrounded;
        AbsorbSeams(rayOrigin, sphereRadius, groundMask);

        if (kartNormal != null)
        {
            kartNormal.up = Vector3.Lerp(kartNormal.up, isGrounded ? hitNear.normal : Vector3.up, dt * 10f);
            kartNormal.Rotate(0f, transform.eulerAngles.y, 0f);
        }

        // 2. Yaw. Turn authority fades in from standstill; inverted in reverse.
        //    The velocity is rotated together with the kart (on rails, Mario Kart style),
        //    so turning and drifting don't bleed speed.
        Vector3 vel = sphere.linearVelocity;
        float fwdNow = Vector3.Dot(vel, Quaternion.Euler(0f, physYaw, 0f) * Vector3.forward);
        float speedFactor = Mathf.Clamp01(Mathf.Abs(fwdNow) / (drifting ? 6f : 4f));
        bool hopAir = hopWindow > 0f || (hoppedThisAir && airTime < 0.6f);
        if (!isGrounded) speedFactor *= hopAir ? 1f : airSteerFactor;
        float reverseSign = fwdNow < -0.5f ? -1f : 1f;
        float yawDelta = currentRotate * speedFactor * reverseSign * dt;
        bool exiting = Mathf.Abs(exitYawRemaining) > 0.05f;
        if (exiting)
        {
            // Drift exit: the kart shoots off where its body was pointing (Mario Kart)
            float step = exitYawRemaining * (1f - Mathf.Exp(-11f * dt));
            exitYawRemaining -= step;
            yawDelta += step;
        }
        else exitYawRemaining = 0f;
        if (isGrounded || hopAir)
        {
            // Drifting: the body rotates faster than the travel direction → real slip angle
            float carry = drifting ? driftVelocityCarry : exiting ? 1f : gripVelocityCarry;
            Vector3 flat = new Vector3(vel.x, 0f, vel.z);
            flat = Quaternion.Euler(0f, yawDelta * carry, 0f) * flat;
            vel = new Vector3(flat.x, vel.y, flat.z);
        }
        prevPhysYaw = physYaw;
        physYaw += yawDelta;

        // 3. Heading on the ground plane
        Quaternion yawRot = Quaternion.Euler(0f, physYaw, 0f);
        Vector3 up      = isGrounded ? groundNormal : Vector3.up;
        Vector3 forward = Vector3.ProjectOnPlane(yawRot * Vector3.forward, up).normalized;
        Vector3 right   = Vector3.Cross(up, forward).normalized;

        float fwdSpeed  = Vector3.Dot(vel, forward);
        float sideSpeed = Vector3.Dot(vel, right);
        Vector3 vertical = vel - forward * fwdSpeed - right * sideSpeed;

        // 3. Engine / brakes along the heading
        float surface = (isOffroad && !isBoosting && !pitOverride) ? offroadSpeedFactor : 1f;
        float top     = TopSpeed * speedMultiplier * boostMultiplier * surface * drsBoost * momentumBoost * itemSpeedFactor * Tyres.SpeedFactor(tyreCompound, tireWear)
                        * Tyres.HeatSpeed(tyreCompound, tyreHeat) * (punctured ? Tyres.PunctureSpeed : 1f) * (inWater && !isBoosting ? 0.9f : 1f);
        // Tyres completely gone: a crawl on the rims (everyone passes) until the pits
        if (TyreWearEnabled && tireWear >= 0.999f && !pitOverride) { top = Mathf.Min(top, DeadTyreKmh / 3.6f); TyresGoneNotice(); }
        else tyresGoneShown = false;
        if (pitOverride && pitSpeedLimitKmh > 0f) top = Mathf.Min(top, pitSpeedLimitKmh / 3.6f);
        else if (SafetyCar.Active) top = Mathf.Min(top, SafetyCar.LimitKmh / 3.6f);
        float k       = 2.3f / Mathf.Max(0.3f, accelTime);

        bool canDrive = !inputLocked && !isSpunOut && stallTimer <= 0f && !(pitOverride && pitHold);
        if (isGrounded)
        {
            if (!canDrive)
            {
                fwdSpeed = Mathf.MoveTowards(fwdSpeed, 0f, (isSpunOut ? 22f : brakeDecel) * dt);
            }
            else if (brakeHeld && fwdSpeed > 0.5f)
            {
                fwdSpeed = Mathf.MoveTowards(fwdSpeed, 0f, brakeDecel * dt);
            }
            else if (brakeHeld)
            {
                fwdSpeed = Mathf.MoveTowards(fwdSpeed, -reverseSpeedKmh / 3.6f, 12f * dt);
            }
            else if (throttleHeld || isBoosting)
            {
                if (fwdSpeed < top)
                {
                    float accel = Mathf.Min((top - fwdSpeed) * k, 24f);
                    if (fwdSpeed < 0f) accel = Mathf.Max(accel, brakeDecel);
                    fwdSpeed = Mathf.MoveTowards(fwdSpeed, top, accel * dt);
                }
                else
                {
                    // Above top speed (after a boost): bleed it off smoothly so the boost lingers
                    fwdSpeed = Mathf.MoveTowards(fwdSpeed, top, (fwdSpeed - top) * 1.6f * dt + 0.5f * dt);
                }
            }
            else
            {
                fwdSpeed = Mathf.MoveTowards(fwdSpeed, 0f, coastDecel * dt);
            }

            // 4. Sideways grip: drifting keeps some slide, otherwise carve cleanly
            float slip = Mathf.Atan2(sideSpeed, Mathf.Max(0.5f, Mathf.Abs(fwdSpeed))) * Mathf.Rad2Deg;
            float latGrip = (drifting ? driftSlideGrip : lateralGrip) * handlingMultiplier * Tyres.GripFactor(tyreCompound, tireWear) * Weather.GripFactor
                            * Tyres.HeatGrip(tyreCompound, tyreHeat) * (punctured ? Tyres.PunctureGrip : 1f) * (inWater ? 0.82f : 1f);
            if (drifting)
            {
                // Tyres bite back as the slide gets big (no full spins), and off throttle the tail stays out longer
                latGrip *= 1f + Mathf.Pow(Mathf.Clamp01((Mathf.Abs(slip) - driftMaxSlip * 0.6f) / (driftMaxSlip * 0.4f)), 2f) * 5f;
                if (!throttleHeld) latGrip *= 0.8f;
                // Part of the sideways speed turns into forward drive: sliding keeps momentum
                float regain = Mathf.Abs(sideSpeed) * (1f - Mathf.Exp(-latGrip * dt)) * 0.55f;
                if (throttleHeld && fwdSpeed > 0f && fwdSpeed < top * 1.02f) fwdSpeed += regain;
            }
            sideSpeed *= Mathf.Exp(-latGrip * dt);
            slipAngle = Mathf.Lerp(slipAngle, slip, 1f - Mathf.Exp(-12f * dt));
        }
        else
        {
            // Airborne: keep momentum, light drag
            sideSpeed *= Mathf.Exp(-0.5f * dt);
        }
        if (underwater && !isBoosting && fwdSpeed > top * 0.93f) fwdSpeed = Mathf.MoveTowards(fwdSpeed, top * 0.93f, 6f * dt);

        currentSpeed = fwdSpeed;
        sphere.linearVelocity = forward * fwdSpeed + right * sideSpeed + vertical;
        if (pitOverride && pitHold && pitPark && isGrounded)
        {
            // Rolled onto the marks: glide to the box centre, nose straight down the lane
            Vector3 to = pitParkPos - sphere.position; to.y = 0f;
            sphere.linearVelocity = Vector3.ClampMagnitude(to * 5f, 6f) + vertical;
            physYaw = Mathf.MoveTowardsAngle(physYaw, pitParkYaw, 120f * dt);
            fwdSpeed = sideSpeed = 0f;
        }
        preStepVelocity = sphere.linearVelocity;
        if (Mathf.Abs(bumpYawKick) > 0.1f)
        {
            float step = bumpYawKick * (1f - Mathf.Exp(-10f * dt));
            physYaw += step; bumpYawKick -= step;
        }
        WearTyres(Mathf.Abs(fwdSpeed) * dt);
        HeatTyres(fwdSpeed, dt);

        // 5. Arcade gravity: stick to the road, fall fast in the air
        Vector3 extraGravity = isGrounded ? -groundNormal * gravity : Vector3.down * gravity * 1.9f;
        if (!isGrounded && turboJump)
            extraGravity = Vector3.down * (TurboJumpGravity + Physics.gravity.y);      // long hang time over the abyss
        else if (!isGrounded && underwater)
            extraGravity = Vector3.up * (-Physics.gravity.y * 0.5f);      // buoyancy: slow, floaty jumps under water
        sphere.AddForce(extraGravity, ForceMode.Acceleration);

    }

    // ════════════════════════════════════════════════════════════
    //  Drift / boost
    // ════════════════════════════════════════════════════════════
    void StartDrift(int dir)
    {
        drifting       = true;
        isDrifting     = true;
        driftDirection = dir;
        driftPower     = 0f;
        driftMode      = 0;
        first = second = third = false;
        hopWindow = 0f;
        exitYawRemaining = 0f;
        driftInwardSmooth = Mathf.Clamp(steerInput * dir, -1f, 1f) * 0.5f;
        hopHeld = false;

        // Small outward slide when the drift engages (the classic Mario Kart "swing")
        if (sphere != null && !sphere.isKinematic)
        {
            Vector3 right = Quaternion.Euler(0f, physYaw, 0f) * Vector3.right;
            sphere.AddForce(-right * dir * 1.3f, ForceMode.VelocityChange);
        }
        driftVisVel += dir * 190f;      // body snaps into the drift
        OnDriftStart?.Invoke(dir);

        foreach (ParticleSystem p in primaryParticles)
        {
            if (p == null) continue;
            var main = p.main;
            main.startColor = Color.white;
            p.Play();
        }
    }

    public void Boost()
    {
        int releasedMode = driftMode;
        CancelDrift(true);

        if (releasedMode > 0)
        {
            int lvl = Mathf.Clamp(releasedMode, 1, 3);
            float[] kicks       = { 0f, 4f, 6f, 8.5f };
            float[] durations   = { 0f, 0.65f, 1.15f, 1.75f };
            float[] multipliers = { 1f, 1.22f, 1.30f, 1.40f };

            if (sphere != null)
                sphere.AddForce(transform.forward * kicks[lvl], ForceMode.VelocityChange);

            ApplyExternalBoost(multipliers[lvl], durations[lvl], lvl);
            pitchVel -= 90f + lvl * 40f;    // nose-up wheelie on release
            if (lvl == 3) { if (turboReserve > 0f) ChainBoost(); else { turboReserve = durations[3] + 1.2f; TurboChain = 1; } }
            OnBoostReleased?.Invoke(lvl);
        }
    }

    void CancelDrift() => CancelDrift(false);

    void CancelDrift(bool released)
    {
        bool was = drifting;
        // Released on purpose at speed: part of the body angle becomes the new heading
        exitYawRemaining = was && released && isGrounded && currentSpeedKmh > 25f ? driftVis * driftExitCarry : 0f;
        driftInwardSmooth = 0f;
        drifting   = false;
        isDrifting = false;
        driftPower = 0f;
        driftMode  = 0;
        first = false; second = false; third = false;

        foreach (ParticleSystem p in primaryParticles)
        {
            if (p == null) continue;
            var main = p.main;
            main.startColor = Color.clear;
            p.Stop();
        }

        if (was) driftVisVel -= (driftVis - exitYawRemaining) * 4f;   // spring back with a little bounce
    }

    public void ApplyExternalBoost(float multiplier, float duration) => ApplyExternalBoost(multiplier, duration, 4);

    /// Saltarinas / launchers: set the sphere's velocity and count the take-off as a real jump
    /// (tricks allowed, the seam suspension leaves the lift alone).
    public void Launch(Vector3 velocity)
    {
        if (sphere == null) return;
        sphere.linearVelocity = velocity;
        launchGrace = 0.35f;
        lastGroundName = "JumpRamp_Saltarina";
    }

    /// Garage "TEST REV": exhaust flames, turbo sound and a wheelie, without moving the kart.
    public void PreviewRev()
    {
        ApplyExternalBoost(1.35f, 0.9f, 3);
        pitchVel -= 170f;
        PlayFlashParticle(new Color(1f, 0.3f, 1f));
    }

    /// Boost pad / trick / another purple while the turbo reserve is alive: the purple
    /// tier carries on and the reserve refills, so a clean line keeps you on fire.
    public void ChainBoost()
    {
        if (turboReserve <= 0f) return;
        TurboChain++;
        BoostTier = 3;
        boostMultiplier = Mathf.Max(boostMultiplier, 1.42f);
        boostTimer = Mathf.Max(boostTimer, 1.4f);
        isBoosting = true;
        turboReserve = 2.6f;
        PlayFlashParticle(new Color(1f, 0.3f, 1f));
        OnTurboChain?.Invoke(TurboChain);
    }

    public void ApplyExternalBoost(float multiplier, float duration, int tier)
    {
        BoostTier = tier;
        boostMultiplier = Mathf.Max(isBoosting ? boostMultiplier : 1f, multiplier);
        boostTimer      = Mathf.Max(boostTimer, duration);
        isBoosting      = true;

        PlayFlashParticle(Color.cyan);
        OnBoost?.Invoke(Mathf.InverseLerp(1f, 1.45f, multiplier));
    }

    public void ApplyItemBoost(float extraAccel, float duration)
    {
        pitchVel -= 160f;
        if (sphere != null)
            sphere.AddForce(transform.forward * 8f, ForceMode.VelocityChange);
        ApplyExternalBoost(1.42f, Mathf.Max(duration, 1.1f));
    }

    public void SpinOut(float duration = 1.15f)
    {
        if (isSpunOut) return;
        if (!crashSpin) TryPuncture(false);
        spinOutTimer = duration;
        isSpunOut    = true;
        CancelDrift();
        boostTimer = 0f; boostMultiplier = 1f; isBoosting = false;

        if (sphere != null)
            sphere.linearVelocity *= 0.45f;

        if (kartModel != null)
        {
            kartModel.DOComplete();
            kartModel.DOLocalRotate(new Vector3(0f, 720f, 0f), duration, RotateMode.FastBeyond360)
                     .SetEase(Ease.OutCubic)
                     .OnComplete(() => kartModel.localEulerAngles = Vector3.zero);
        }
        OnSpinOut?.Invoke();
    }

    /// Called by RaceManager at GO. Evaluates the rocket start timing.
    public void OnRaceGo(float goTime)
    {
        if (!throttleHeld) return;
        float early = goTime - throttlePressTime;
        if (early >= 0.15f && early <= 0.9f)
        {
            if (sphere != null) sphere.AddForce(transform.forward * 9f, ForceMode.VelocityChange);
            ApplyExternalBoost(1.35f, 1.3f);
            OnStartResult?.Invoke(1);
        }
        else if (early > 1.7f)
        {
            stallTimer = 0.9f;  // pressed way too early: wheel spin
            OnStartResult?.Invoke(-1);
        }
    }

    /// Hard reset used when restarting a race.
    public void PlaceAt(Vector3 spherePosition, Quaternion rotation)
    {
        if (sphere == null) return;
        CancelDrift();
        spinOutTimer = 0f; isSpunOut = false; stallTimer = 0f;
        boostTimer = 0f; boostMultiplier = 1f; isBoosting = false;
        currentSpeed = 0f; currentRotate = 0f; rotate = 0f;
        throttlePressTime = -999f;

        if (!sphere.isKinematic)
        {
            sphere.linearVelocity  = Vector3.zero;
            sphere.angularVelocity = Vector3.zero;
        }
        sphere.position = spherePosition;
        sphere.transform.position = spherePosition;
        physYaw = prevPhysYaw = rotation.eulerAngles.y;
        transform.SetPositionAndRotation(spherePosition - new Vector3(0f, heightOffset, 0f), Quaternion.Euler(0f, physYaw, 0f));
        if (kartModel != null) { kartModel.DOComplete(); kartModel.localEulerAngles = Vector3.zero; }
        pathHint = -1;
    }

    /// Respawn button / fell off the world: the rescue drone carries the kart back
    /// during a race, otherwise it is placed back instantly.
    public void ResetToTrack()
    {
        var rescue = GetComponent<KartRescue>();
        var rm = RaceManager.Instance;
        if (rescue != null && rescue.isActiveAndEnabled && rm != null && (rm.state == RaceState.Racing || rm.state == RaceState.Qualifying) && rescue.Rescue()) return;
        if (rescue != null && rescue.IsRescuing) return;
        ResetImmediate();
    }

    public void ResetImmediate()
    {
        if (sphere == null) return;
        resetCooldown = 1.5f;

        Vector3 targetPos    = initialSpawnPos + Vector3.up * 1.2f;
        Quaternion targetRot = initialSpawnRot;

        var path = AIWaypointPath.Get();
        if (path != null && path.Count > 1)
        {
            float d = path.Project(sphere.position, ref pathHint, out Vector3 closest, out _);
            Vector3 tangent = path.GetTangentAtDistance(d);
            targetPos = closest + Vector3.up * 1.2f;
            if (Physics.Raycast(closest + Vector3.up * 6f, Vector3.down, out RaycastHit g, 20f, ~(1 << KartLayer), QueryTriggerInteraction.Ignore))
                targetPos = g.point + Vector3.up * 1.0f;
            targetRot = Quaternion.LookRotation(tangent, Vector3.up);
        }

        PlaceAt(targetPos, targetRot);
        OnRespawn?.Invoke();
    }

    void UpdateSlipstream()
    {
        if (inputLocked || currentSpeedKmh < 35f)
        {
            slipstreamTimer = Mathf.Max(0f, slipstreamTimer - Time.deltaTime * 2f);
            slipstreamCharge01 = slipstreamTimer / 1.5f;
            return;
        }

        // Chasers (2nd / 3rd close to the leader) get a wider, longer and faster tow
        chaserCheck -= Time.deltaTime;
        if (chaserCheck <= 0f)
        {
            chaserCheck = 0.5f;
            var rm = RaceManager.Instance;
            bool chaser = false;
            if (rm != null && rm.state == RaceState.Racing && rm.Standings.Count > 2)
            {
                int pos = rm.GetKartPosition(this);
                if (pos == 2 || pos == 3)
                {
                    var timing = RaceTiming.Instance;
                    float gap = timing != null ? timing.GapTo(this, rm.Standings[0]) : float.NaN;
                    chaser = !float.IsNaN(gap) && gap < 1.8f;
                }
            }
            IsChaser = chaser;
        }
        float maxDist = IsChaser ? 22f : 16f, cone = IsChaser ? 20f : 14f;

        bool drafting = false;
        Vector3 fwd = transform.forward;
        foreach (var other in allKarts)
        {
            if (other == null || other == this) continue;
            Vector3 toOther = other.transform.position - transform.position;
            float dist = toOther.magnitude;
            if (dist > 3f && dist < maxDist && other.currentSpeedKmh > 30f)
            {
                if (Vector3.Angle(fwd, toOther) < cone) { drafting = true; break; }
            }
        }

        if (drafting)
        {
            slipstreamTimer += Time.deltaTime * (IsChaser ? 1.35f : 1f);
            if (slipstreamTimer >= 1.5f)
            {
                slipstreamTimer = 0f;
                if (sphere != null) sphere.AddForce(transform.forward * 5f, ForceMode.VelocityChange);
                ApplyExternalBoost(1.2f, 1.2f, 0);
            }
        }
        else
        {
            slipstreamTimer = Mathf.Max(0f, slipstreamTimer - Time.deltaTime);
        }
        slipstreamCharge01 = slipstreamTimer / 1.5f;
    }

    bool IsOffroadSurface(Collider col)
    {
        if (col == null) return false;
        if (offroadCache.TryGetValue(col, out bool off)) return off;

        string n = col.name.ToUpperInvariant();
        var rend = col.GetComponent<Renderer>();
        if (rend != null && rend.sharedMaterial != null) n += " " + rend.sharedMaterial.name.ToUpperInvariant();
        off = false;
        if (offroadKeywords != null)
            foreach (var kw in offroadKeywords)
                if (!string.IsNullOrEmpty(kw) && n.Contains(kw.ToUpperInvariant())) { off = true; break; }
        offroadCache[col] = off;
        return off;
    }

    // ════════════════════════════════════════════════════════════
    //  Collisions (forwarded from the sphere by KartCollisionRelay)
    // ════════════════════════════════════════════════════════════
    public void HandleCollision(Collision collision)
    {
        if (remoteControlled || collision.contactCount == 0) return;
        Vector3 n = collision.GetContact(0).normal;
        if (Vector3.Dot(n, Vector3.up) > 0.6f) return; // that's floor, not a wall

        float impactSpeed = Vector3.Dot(collision.relativeVelocity, -n);
        if (impactSpeed < 0f) impactSpeed = collision.relativeVelocity.magnitude * 0.5f;

        var otherKart = collision.rigidbody != null ? FindBySphere(collision.rigidbody) : null;
        if (impactSpeed > 2.5f) OnImpact?.Invoke(collision.GetContact(0).point, n, impactSpeed, otherKart);
        if (otherKart != null)
        {
            // Touching a star kart spins you out (decided on the victim's own machine)
            if (otherKart.IsInvulnerable && !IsInvulnerable && !KartIdentity.SameTeam(this, otherKart)) { Weapons.TryHit(this, 1.1f, 3f, otherKart, Rivalry.Star); return; }
            // Kart vs kart: momentum is shared along the contact (each kart works out its own half,
            // so it also works online where the other kart is a kinematic ghost). Rear-end: the kart
            // behind only loses its share of the closing speed, the one in front is shoved forward
            // and unsettled (it used to be the hitter that stopped dead).
            Vector3 push = new Vector3(n.x, 0f, n.z).normalized;
            Vector3 mine = preStepVelocity, theirs = otherKart.NetVelocity;
            float closing = Vector3.Dot(mine - theirs, -push);
            float mMe = KartMass(this), mOther = KartMass(otherKart);
            float share = mOther / (mMe + mOther);
            Vector3 v = sphere.linearVelocity;
            if (closing > 0.3f)
            {
                float along = Vector3.Dot(mine, push) + 1.3f * share * closing;
                v = mine - push * Vector3.Dot(mine, push) + push * along;
                v.y = sphere.linearVelocity.y;
            }
            v += push * Mathf.Clamp(closing * 0.08f, 0.6f, 1.5f);          // no gluing together
            sphere.linearVelocity = v;
            float hit = Mathf.Clamp01(closing * share / 9f);
            bool fromBehind = Vector3.Dot(push, transform.forward) > 0.55f;
            if (fromBehind && hit > 0.25f && !IsInvulnerable)
            {
                // Rammed from behind: the back steps out
                bumpYawKick += (UnityEngine.Random.value < 0.5f ? -1f : 1f) * Mathf.Lerp(14f, 38f, hit);
                if (drifting && hit > 0.6f) CancelDrift();
            }
            OnBump?.Invoke(Mathf.Max(hit, Mathf.Clamp01(impactSpeed / 14f)));
            return;
        }

        // Track obstacles: a real crash (unless a star makes you invincible)
        if (TrackHazard.For(collision.collider) != null)
        {
            if (IsInvulnerable) return;
            if (impactSpeed > 3.5f) { Crash(new Vector3(n.x, 0f, n.z).normalized); return; }
        }
        // Head-on into a wall at speed: crash too (scraping along a wall is only a bump)
        else if (impactSpeed > 17f && Vector3.Dot(-n, transform.forward) > 0.85f && !IsInvulnerable)
        {
            Crash(new Vector3(n.x, 0f, n.z).normalized, false);
            return;
        }

        if (impactSpeed > 3f)
        {
            float intensity = Mathf.Clamp01(impactSpeed / 18f);
            // Lose a bit of speed on hard hits, cancel drift on very hard ones
            sphere.linearVelocity *= Mathf.Lerp(0.95f, 0.65f, intensity);
            if (intensity > 0.55f && drifting) CancelDrift();
            OnBump?.Invoke(intensity);
        }
    }

    float lastCrash = -10f;

    /// Top speed with no tyre life left.
    public const float DeadTyreKmh = 20f;
    bool tyresGoneShown;
    void TyresGoneNotice()
    {
        if (tyresGoneShown) return;
        tyresGoneShown = true;
        var id = KartIdentity.For(this);
        if (id == null || !id.IsLocalHuman) return;
        foreach (var hud in FindObjectsByType<RaceHUD>()) if (hud.vehicle == this) hud.ShowBanner($"NO TYRES LEFT!\n<size=55%>{DeadTyreKmh:0} KM/H  -  BOX THIS LAP</size>", new Color(1f, 0.35f, 0.25f), 2.8f);
        if (TeamRadio.Instance != null) TeamRadio.Instance.Engineer("THE TYRES ARE GONE, YOU'RE ON THE RIMS. BOX, BOX!", new Color(1f, 0.35f, 0.25f), true);
    }

    /// Suspension for track seams: the joins between road pieces (and small steps between road,
    /// kerb and verge) used to kick the kart into the air. Unwanted lift — no hop, not on a jump
    /// ramp / crest, small vertical speed, road right underneath — is taken back out.
    void AbsorbSeams(Vector3 rayOrigin, float radius, int groundMask)
    {
        if (hopWindow > 0f || hoppedThisAir || hopLaunch || rampLaunch || launchGrace > 0f || rescuing || pitOverride && pitHold) return;
        bool ramp = lastGroundName != null && (lastGroundName.StartsWith("JumpRamp") || lastGroundName.StartsWith("Crest"));
        if (ramp) return;
        Vector3 v = sphere.linearVelocity;
        if (isGrounded)
        {
            float vn = Vector3.Dot(v, groundNormal);
            if (vn > 0.8f) sphere.linearVelocity = v - groundNormal * (vn - 0.3f);
            return;
        }
        if (airTime > 0.25f || v.y <= 0f || v.y > 3.4f) return;
        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit near, radius + 1.1f, groundMask, QueryTriggerInteraction.Ignore))
        {
            v.y = Mathf.Min(v.y * 0.15f, 0.3f);
            sphere.linearVelocity = v;
        }
    }

    /// Velocity handed to the physics step (before contacts change it): what collisions start from.
    [NonSerialized] public Vector3 preStepVelocity;
    /// Online karts are kinematic ghosts: their velocity comes from the owner's snapshots.
    [NonSerialized] public Vector3 remoteVelocity;
    public Vector3 NetVelocity => remoteControlled || sphere == null ? remoteVelocity : sphere.linearVelocity;
    /// Yaw kick (degrees) still to apply after a shunt from behind.
    float bumpYawKick;

    /// Kart mass for shoves: heavy karts push light ones, boosting / star karts win every shove.
    static float KartMass(VehicleController k)
    {
        float m = 0.7f + Mathf.Clamp(k.weight, 1, 6) * 0.15f;
        if (k.isBoosting) m *= 1.6f;
        if (k.IsInvulnerable) m *= 3f;
        return m;
    }

    /// Crash: lose almost all speed, spin, bounce off and wear the tyres a little.
    [NonSerialized] public int crashesHazard, crashesWall;   // dev stats

    public void Crash(Vector3 awayNormal) => Crash(awayNormal, true);

    // Giant jump: minimum take-off speed (110 km/h, above a clean top speed: it takes a turbo), speed and
    // lift it is given, gravity of the flight (m/s²)
    public const float TurboJumpMinSpeed = 30.5f, TurboJumpSpeed = 38f, TurboJumpLift = 12.5f, TurboJumpGravity = 14f;

    /// Crushed by a falling block (Crusher hazards): the crash plus a flattened kart for a moment.
    public void Squash(float duration = 1.3f)
    {
        bool fresh = Time.time - lastCrash >= 1.2f && !isSpunOut;
        Crash(Vector3.zero, true);
        if (!fresh || kartModel == null || kartModel.parent == null) return;
        var t = kartModel.parent;
        t.DOKill(true);
        Vector3 s0 = t.localScale;
        DOTween.Sequence().Append(t.DOScale(new Vector3(s0.x * 1.35f, s0.y * 0.22f, s0.z * 1.35f), 0.08f))
            .AppendInterval(duration).Append(t.DOScale(s0, 0.35f).SetEase(Ease.OutElastic)).SetTarget(t);
    }

    /// Bombs / geysers / crossings: knock a local kart about from an explosion at `from`.
    public void Blast(Vector3 from, float up)
    {
        if (IsInvulnerable || sphere == null) return;
        Vector3 away = transform.position - from; away.y = 0f;
        Crash(away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward, true);
        Vector3 v = sphere.linearVelocity;
        sphere.linearVelocity = new Vector3(v.x, Mathf.Max(v.y, up), v.z);
        launchGrace = 0.3f;
    }

    public void Crash(Vector3 awayNormal, bool hazard)
    {
        if (Time.time - lastCrash < 1.2f || isSpunOut) return;
        lastCrash = Time.time;
        if (hazard) crashesHazard++; else crashesWall++;
        if (sphere != null)
        {
            Vector3 v = sphere.linearVelocity;
            sphere.linearVelocity = new Vector3(v.x * 0.2f, Mathf.Min(v.y, 0f), v.z * 0.2f) + awayNormal * 4f + Vector3.up * 2.5f;
        }
        tireWear = Mathf.Clamp01(tireWear + 0.04f);
        OnBump?.Invoke(1f);
        OnCrash?.Invoke();
        TryPuncture(true);
        crashSpin = true;
        SpinOut(0.85f);
        crashSpin = false;
    }

    static VehicleController FindBySphere(Rigidbody rb)
    {
        foreach (var k in allKarts) if (k != null && k.sphere == rb) return k;
        return null;
    }

    // ════════════════════════════════════════════════════════════
    //  Remote (online) karts
    // ════════════════════════════════════════════════════════════
    public void SetRemoteState(float speedKmh, float steer, bool drift, int driftDir, int mode, bool boosting, bool spun)
    {
        currentSpeedKmh = speedKmh;
        currentSpeed    = speedKmh / 3.6f;
        steerInput      = steer;
        isBoosting      = boosting;
        isSpunOut       = spun;

        if (drift && !drifting) StartDrift(driftDir == 0 ? 1 : driftDir);
        else if (!drift && drifting) CancelDrift();
        driftDirection = drift ? driftDir : driftDirection;

        if (drift && mode != driftMode)
        {
            driftPower = mode == 3 ? 150f : mode == 2 ? 100f : mode == 1 ? 50f : 0f;
            ColorDrift();
        }
    }

    /// Autopilot items (bullet): turn the simulated heading towards `yaw`, at most maxStep degrees.
    public void SteerYawTowards(float yaw, float maxStep)
    {
        physYaw = Mathf.MoveTowardsAngle(physYaw, yaw, maxStep);
    }

    public void SetRemoteYaw(float yaw)
    {
        physYaw = prevPhysYaw = yaw;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    // ════════════════════════════════════════════════════════════
    //  Helpers
    // ════════════════════════════════════════════════════════════
    public void Steer(int direction, float amount)
    {
        rotate = SteerRate(Mathf.Abs(currentSpeed)) * direction * amount;
    }

    /// Normal steering turn rate (deg/s): nimble when slow, wide at top speed.
    public float SteerRate(float speed)
    {
        float t = Mathf.Clamp01((speed - 6f) / Mathf.Max(1f, TopSpeed - 6f));
        return Mathf.Lerp(steerRateLowSpeed, steerRateTopSpeed, t) * Tyres.SteerFactor(tyreCompound, tireWear) * handlingMultiplier;
    }

    /// Drift turn rate (deg/s). inward: +1 stick into the turn, -1 stick away.
    public float DriftRate(float inward)
    {
        float rate = inward >= 0f ? Mathf.Lerp(driftRateNeutral, driftRateInward, inward)
                                  : Mathf.Lerp(driftRateNeutral, driftRateOutward, -inward);
        return rate * Tyres.SteerFactor(tyreCompound, tireWear) * handlingMultiplier;
    }

    /// Best available turn rate (deg/s) at a speed — used by the AI to plan corners.
    public float MaxYawRate(float speed, bool drift) => drift ? driftRateInward * handlingMultiplier : SteerRate(speed);

    public void ColorDrift()
    {
        if (!first) c = Color.white;

        if (driftPower > 50f && !first)
        {
            first = true;
            c = (turboColors != null && turboColors.Length > 0) ? turboColors[0] : Color.cyan;
            driftMode = 1;
            PlayFlashParticle(c);
            OnDriftLevel?.Invoke(1);
        }

        if (driftPower >= 100f && !second)
        {
            second = true;
            c = (turboColors != null && turboColors.Length > 1) ? turboColors[1] : new Color(1f, 0.55f, 0.1f);
            driftMode = 2;
            PlayFlashParticle(c);
            OnDriftLevel?.Invoke(2);
        }

        if (driftPower >= 150f && !third)
        {
            third = true;
            c = (turboColors != null && turboColors.Length > 2) ? turboColors[2] : Color.magenta;
            driftMode = 3;
            PlayFlashParticle(c);
            OnDriftLevel?.Invoke(3);
        }

        foreach (ParticleSystem p in primaryParticles)
        {
            if (p == null) continue;
            var pmain = p.main;
            pmain.startColor = c;
        }

        foreach (ParticleSystem p in secondaryParticles)
        {
            if (p == null) continue;
            var pmain = p.main;
            pmain.startColor = c;
        }
    }

    public Color CurrentDriftColor => drifting ? c : Color.white;

    void PlayFlashParticle(Color col)
    {
        foreach (ParticleSystem p in secondaryParticles)
        {
            if (p == null) continue;
            var pmain = p.main;
            pmain.startColor = col;
            p.Play();
        }
    }

    // ── Tires ──────────────────────────────────────────────────
    public float GetCurrentGrip()
    {
        if (currentTire == null) return 1f;
        float wear = Mathf.Lerp(1f, currentTire.minGripAtFullWear, tireWear);
        float temp = GetTemperatureFactor();
        return currentTire.gripMultiplier * wear * temp;
    }

    /// Tire grip softened for arcade play (0.85 .. 1.15 around neutral)
    float GetEffectiveGrip()
    {
        float g = Mathf.Lerp(1f, GetCurrentGrip(), tireInfluence);
        return Mathf.Clamp(g, 0.85f, 1.15f);
    }

    float GetTemperatureFactor()
    {
        if (currentTire == null) return 1f;
        if (tireTemperature >= currentTire.optimalTempMin &&
            tireTemperature <= currentTire.optimalTempMax) return 1f;
        if (tireTemperature < currentTire.optimalTempMin)
            return Mathf.Lerp(0.75f, 1f, tireTemperature / Mathf.Max(1f, currentTire.optimalTempMin));
        float over = tireTemperature - currentTire.optimalTempMax;
        return Mathf.Clamp(1f - over * 0.005f, 0.5f, 1f);
    }

    void UpdateTireWear()
    {
        if (currentTire == null) return;
        if (throttleHeld)
            tireWear = Mathf.Clamp01(tireWear + currentTire.wearRate * 0.25f * Time.deltaTime);
    }

    void UpdateTireTemperature()
    {
        if (currentTire == null) return;
        bool active = throttleHeld || brakeHeld || drifting;
        float heat = drifting ? currentTire.heatingRate * 3f : currentTire.heatingRate;
        tireTemperature += (active ? heat : -currentTire.coolingRate) * Time.deltaTime;
        tireTemperature = Mathf.Clamp(tireTemperature, 10f, 200f);
    }

    /// Tyre wear per metre driven: one lap uses wearPerLap of the compound
    /// (drifting, off-road and boosting wear them faster).
    void WearTyres(float metres)
    {
        if (!TyreWearEnabled || inputLocked || !isGrounded || metres <= 0f) return;
        var rm = RaceManager.Instance;
        if (rm == null || rm.state != RaceState.Racing) return;
        var path = AIWaypointPath.Get();
        float lap = path != null ? path.TotalLength : 1000f;
        float mult = (drifting ? 1.5f : 1f) * (isOffroad ? 1.3f : 1f) * (isBoosting ? 1.15f : 1f) * Tyres.HeatWear(tyreCompound, tyreHeat);
        // Leading pushes the soft / medium tyres harder: late-race chance for the chasers
        if (tyreCompound != TyreCompound.Hard && rm.Standings.Count > 1 && rm.Standings[0] == this) mult *= 1.12f;
        tireWear = Mathf.Clamp01(tireWear + metres / Mathf.Max(100f, lap) * Tyres.Get(tyreCompound).wearPerLap * mult / Tyres.DrivingWear);
    }

    /// Tyre temperature follows speed / drifting (owner-side, only while racing).
    void HeatTyres(float fwdSpeed, float dt)
    {
        var rm = RaceManager.Instance;
        if (rm == null || rm.state != RaceState.Racing || inputLocked) return;
        float target = Tyres.HeatTarget(Mathf.Abs(fwdSpeed) / Mathf.Max(1f, TopSpeed), drifting && isGrounded, isBoosting, isOffroad && isGrounded);
        if (SafetyCar.Active && !drifting) target = Mathf.Min(target, 0.42f);       // crawling behind the VSC: tyres cool down
        if (inWater) target = 0.05f;                                                // a river crossing chills the rubber (COLD)
        tyreHeat = Tyres.StepHeat(tyreCompound, tyreHeat, target, drifting, dt);
    }

    /// Worn tyres can burst on a crash or a hit (Tyres.PunctureChance). Owner-side.
    void TryPuncture(bool crash)
    {
        if (punctured || remoteControlled || !TyreWearEnabled || PitLane.Current == null) return;
        var rm = RaceManager.Instance;
        if (rm == null || rm.state != RaceState.Racing) return;
        if (UnityEngine.Random.value >= Tyres.PunctureChance(tireWear, crash)) return;
        punctured = true;
        punctures++;
        OnPuncture?.Invoke();
    }

    /// Fresh set of tyres (pit stop or race start). From the pits they come out cold;
    /// on the grid they come off the tyre blankets.
    public void FitTyres(TyreCompound compound) => FitTyres(compound, true);

    public void FitTyres(TyreCompound compound, bool warm)
    {
        tyreCompound = compound;
        tireWear = 0f;
        tyreHeat = warm ? Tyres.GridHeat : Tyres.ColdFitHeat;
        punctured = false;
    }

    public void ChangeTire(TireData newTire)
    {
        currentTire     = newTire;
        tireWear        = 0f;
        tireTemperature = 20f;
    }

    public float GetDriftEnergyNormalized() => Mathf.Clamp01(driftPower / 150f);

    float Remap(float v, float i1, float i2, float o1, float o2) =>
        (v - i1) / (i2 - i1) * (o2 - o1) + o1;
}
