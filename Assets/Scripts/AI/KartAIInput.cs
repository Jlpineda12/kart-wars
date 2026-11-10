using UnityEngine;

public enum AIDifficulty { Easy, Normal, Hard, Expert }

/// CPU driver.
/// - Follows the racing line with a speed-based look-ahead (pure pursuit)
/// - Plans corner speed from the track curvature ahead (brakes only when needed)
/// - Hops into real drifts on long corners and releases mini-turbos
/// - Takes the inside line, overtakes slower karts, avoids walls
/// - Recovers when stuck, respawns when lost
/// - Rubber-banding keeps races close to the human players
[RequireComponent(typeof(VehicleController))]
public class KartAIInput : MonoBehaviour
{
    public static AIDifficulty GlobalDifficulty = AIDifficulty.Normal;

    [Header("Referencias")]
    public LapTracker lapTracker;

    [Header("Dificultad")]
    public AIDifficulty difficulty = AIDifficulty.Normal;
    public bool useGlobalDifficulty = true;
    public bool rubberBanding = true;

    [Header("Conducción")]
    [Range(0.5f, 1.15f)]
    public float skillSpeed = 1f;              // personal speed factor on top of difficulty
    public float steerSensitivity = 2.5f;
    public float waypointReachDistance = 5.5f; // legacy (kept for scene compatibility)

    [Header("Freno en curvas")]
    public float brakeAngle = 50f;             // legacy
    public float fullStopAngle = 95f;          // legacy

    [Header("Drift")]
    public float driftAngleMin = 32f;          // legacy
    public float driftSpeedMin = 35f;          // km/h needed to start a drift

    [Header("Sensores anti-muro")]
    public float sensorLength = 7.5f;
    public float sensorAngle  = 28f;
    public float avoidStrength = 1.4f;
    public LayerMask obstacleLayer;

    [Header("Anti-atasco")]
    public float stuckSpeed = 3.5f;
    public float stuckTime  = 1.6f;
    public float reverseTime = 1.1f;

    /// True when the next ~60 m are almost straight (item usage hint)
    public bool IsOnStraight { get; private set; }

    VehicleController vehicle;
    KartIdentity identity;
    int   pathHint = -1;
    int medkitHint = -1;
    float lateral, lateralBias, overtakeShift;
    float steerSmoothed;
    float stuckTimer, reverseTimer, lostTimer;
    int   stuckCount; float stuckCountReset;
    float driftCooldown, driftTime, driftEntrySteer, enterTimer;
    bool  entering;
    float airTimer; bool trickTried;
    float plannedStartEarly = -1f;
    float noiseSeed;

    // Difficulty profile
    float speedSkill, cornerSkill, driftTurnThreshold, rubberMax;
    int   targetDriftLevel;
    float startSkill;
    float lineWidth;        // how much of the road the racing line uses (outside-apex-outside)
    float brakeDecel;       // how late they brake (m/s² assumed when planning corners)
    float aheadEase;        // how much they ease off when already ahead of every human
    bool  defends;          // blocks the inside when a rival is right behind on a straight

    void Awake()
    {
        vehicle  = GetComponent<VehicleController>();
        identity = KartIdentity.For(vehicle);
        lateralBias = Random.Range(-2.5f, 2.5f);
        lateral = lateralBias;
        noiseSeed = Random.value * 100f;
        if (obstacleLayer.value == 0) obstacleLayer = 1 << 7;  // "Obstacles"
    }

    void OnEnable()
    {
        if (lapTracker == null && vehicle.sphere != null) lapTracker = vehicle.sphere.GetComponent<LapTracker>();
        ApplyDifficulty();
        pathHint = -1;
    }

    void OnDisable()
    {
        if (vehicle != null) { vehicle.speedMultiplier = 1f; vehicle.handlingMultiplier = 1f; }
    }

    // ── Pace (Nov 2026): Hard / Expert CPUs drove to a lap time on every circuit (fastest two at the
    // target, the rest staggered PaceSpread slower). Second pass: the user found them far too fast —
    // back to the Mario Kart model (ApplyDifficulty + RubberBand: never above a clean human, close
    // behind you, easing off when they lead). Targets 0 = off; the learner stays for tests.
    public static float HardLapTarget = 0f, ExpertLapTarget = 0f;
    const float PaceSpread = 0.14f;
    static readonly float[] learnedPace = { 1f, 1f, 1f, 1f };
    float paceMul = 1f, paceLastD = -1f, paceAccD, paceAccT, paceClock;
    int mateHint = -1;

    float PaceTarget()
    {
        if (identity != null && identity.isHuman) return 0f;
        float alpha = difficulty == AIDifficulty.Expert ? ExpertLapTarget : difficulty == AIDifficulty.Hard ? HardLapTarget : 0f;
        if (alpha <= 0f) return 0f;
        int rank = 0, cpus = 0;
        foreach (var id in KartIdentity.All)
        {
            if (id == null || id.isHuman) continue;
            if (id == identity) rank = cpus;
            cpus++;
        }
        float r01 = cpus > 2 ? Mathf.Clamp01((rank - 1f) / (cpus - 2f)) : 0f;
        return alpha * (1f + PaceSpread * r01);
    }

    /// Learns the multiplier that turns this circuit into the target lap time (smoothed over ~6 s).
    void UpdatePace(float myD, float lapLength, float rubber)
    {
        float target = PaceTarget();
        if (target <= 0f || lapLength < 100f) { paceMul = 1f; return; }
        float dt = Time.deltaTime;
        if (paceLastD >= 0f && !vehicle.pitOverride && !vehicle.rescuing && !vehicle.inputLocked)
        {
            float dd = Mathf.Repeat(myD - paceLastD + lapLength * 0.5f, lapLength) - lapLength * 0.5f;
            if (Mathf.Abs(dd) < 40f) { paceAccD += dd; paceAccT += dt; }
        }
        paceLastD = myD;
        paceClock += dt;
        if (paceClock < 2f || paceAccT < 1.5f) return;
        paceClock = 0f;
        float actual = paceAccD / paceAccT, wanted = lapLength / target * rubber;
        if (actual > 4f)
        {
            paceMul *= Mathf.Clamp(Mathf.Pow(wanted / actual, 0.6f), 0.96f, 1.05f);
            paceMul = Mathf.Clamp(paceMul, 0.75f, 1.75f);
            int di = (int)difficulty;
            learnedPace[di] = Mathf.Lerp(learnedPace[di], paceMul, 0.15f);
        }
        paceAccD *= 0.5f; paceAccT *= 0.5f;
    }

    public void ApplyDifficulty()
    {
        if (useGlobalDifficulty && !(identity != null && identity.isHuman)) difficulty = GlobalDifficulty;
        switch (difficulty)
        {
            // Oct 2026: every level one notch faster (players found the CPUs far too easy).
            // Nov 2026 second pass (Mario Kart style): top speed at or under a clean human's, the threat comes
            // from clean lines, drifts, items and the catch-up; a CPU that leads eases off so it can be caught.
            case AIDifficulty.Easy:
                speedSkill = 0.88f; cornerSkill = 0.86f; driftTurnThreshold = 20f; targetDriftLevel = 1; rubberMax = 0.08f; startSkill = 0.25f;
                lineWidth = 0.5f; brakeDecel = 16f; aheadEase = 0.1f; defends = false; break;
            case AIDifficulty.Hard:
                speedSkill = 0.975f; cornerSkill = 1.0f; driftTurnThreshold = 9f; targetDriftLevel = 3; rubberMax = 0.16f; startSkill = 0.85f;
                lineWidth = 0.95f; brakeDecel = 21f; aheadEase = 0.07f; defends = true; break;
            case AIDifficulty.Expert:
                speedSkill = 0.995f; cornerSkill = 1.02f; driftTurnThreshold = 8f; targetDriftLevel = 3; rubberMax = 0.19f; startSkill = 0.95f;
                lineWidth = 1f; brakeDecel = 22f; aheadEase = 0.05f; defends = true; break;
            default:
                speedSkill = 0.94f; cornerSkill = 0.96f; driftTurnThreshold = 12f; targetDriftLevel = 2; rubberMax = 0.13f; startSkill = 0.6f;
                lineWidth = 0.8f; brakeDecel = 20f; aheadEase = 0.1f; defends = true; break;
        }
        // Small personal variation so the pack spreads out
        speedSkill *= skillSpeed * Random.Range(0.985f, 1.015f);
        paceMul = learnedPace[(int)difficulty]; paceLastD = -1f; paceAccD = paceAccT = 0f;
    }

    void Update()
    {
        var path = AIWaypointPath.Get();
        if (path == null || path.Count < 2) { StopInputs(); return; }

        if (vehicle.inputLocked)
        {
            HandleCountdown();
            return;
        }
        plannedStartEarly = -1f;

        bool finished = lapTracker != null && lapTracker.finished;

        Vector3 pos = transform.position;
        float myD = path.Project(pos, ref pathHint, out Vector3 closest, out _);
        Vector3 forward = GetHeading();
        float speed = Mathf.Max(0f, vehicle.ForwardSpeed);
        float dt = Time.deltaTime;

        IsOnStraight = Mathf.Abs(path.TurnAngle(myD, myD + 60f)) < 8f;

        // ── Recovery ────────────────────────────────────────────
        if (UpdateRecovery(path, myD, closest, forward)) return;

        // ── Racing line (lateral offset) ────────────────────────
        float turnSoon = path.TurnAngle(myD + 5f, myD + 40f);   // + right, - left
        // Racing line: wide on the way in, clip the apex, let it run wide on exit
        float turnNear = path.TurnAngle(myD, myD + 18f);
        float turnFar = path.TurnAngle(myD + 35f, myD + 80f);
        float apex = Mathf.Clamp(turnSoon / 25f, -1f, 1f) * (2.5f + 3f * lineWidth);
        if (Mathf.Abs(turnNear) < 6f && Mathf.Abs(turnFar) > 20f) apex = -Mathf.Sign(turnFar) * 3.5f * lineWidth;   // set up from the outside
        float roadHalf = TrackSelector.RoadHalfWidth > 1f ? TrackSelector.RoadHalfWidth : 9f;
        float noise = difficulty == AIDifficulty.Easy ? (Mathf.PerlinNoise(noiseSeed, Time.time * 0.3f) - 0.5f) * 3f : 0f;
        UpdateOvertake(forward, speed);
        float edge = Mathf.Clamp(roadHalf - 4f, 4.5f, 6.5f);
        float desiredLateral = Mathf.Clamp(lateralBias * (0.6f - 0.4f * lineWidth) + apex + overtakeShift + noise, -edge, edge);
        // Obstacles ahead: pick a free lane (pillars, gate timing, sweeper side)
        float avoid = TrackHazard.AvoidLateral(myD, path.TotalLength, speed, desiredLateral);
        bool dodging = !float.IsNaN(avoid);
        if (dodging) desiredLateral = avoid;
        // Constructors: the team-mate is stranded on dead tyres just ahead: drive alongside to revive him
        else if (Constructors.MateNeedsRevive(vehicle, out Vector3 mateAt) && Mathf.Repeat(path.Project(mateAt, ref mateHint, out Vector3 mc, out _) - myD, path.TotalLength) is float mAhead && mAhead > 1f && mAhead < 90f)
        {
            Vector3 mt = path.GetTangentAtDistance(myD + mAhead);
            desiredLateral = Mathf.Clamp(Vector3.Dot(mateAt - mc, Vector3.Cross(Vector3.up, new Vector3(mt.x, 0f, mt.z).normalized)) + 3f, -edge - 1f, edge + 1f);
        }
        // Worn tyres and a medkit just ahead: go and grab it
        else if (vehicle.tireWear > 0.3f && RepairBubbles.LiveSpot(out Vector3 kit))
        {
            float kd = path.Project(kit, ref medkitHint, out Vector3 kc, out _);
            float ahead = Mathf.Repeat(kd - myD, path.TotalLength);
            if (ahead > 2f && ahead < 70f)
            {
                Vector3 kt = path.GetTangentAtDistance(kd);
                desiredLateral = Mathf.Clamp(Vector3.Dot(kit - kc, Vector3.Cross(Vector3.up, new Vector3(kt.x, 0f, kt.z).normalized)), -edge - 1f, edge + 1f);
            }
        }
        lateral = Mathf.MoveTowards(lateral, desiredLateral, dt * (dodging ? 9f : 2.5f));

        // ── Steering (pure pursuit) ─────────────────────────────
        float look = Mathf.Clamp(7f + speed * 0.5f, 8f, 22f);
        float targetD = myD + look;
        Vector3 tPoint = path.GetPointAtDistance(targetD);
        Vector3 tTangent = path.GetTangentAtDistance(targetD);
        Vector3 tRight = Vector3.Cross(Vector3.up, tTangent).normalized;
        Vector3 toTarget = tPoint + tRight * lateral - pos; toTarget.y = 0f;

        float angle = Vector3.SignedAngle(forward, toTarget.normalized, Vector3.up);
        float steer = Mathf.Clamp(angle / Mathf.Lerp(28f, 16f, steerSensitivity / 4f), -1f, 1f);
        steer = Mathf.Clamp(steer + ObstacleAvoidance(forward), -1f, 1f);

        // ── Speed planning from curvature ahead ─────────────────
        float omega = vehicle.MaxYawRate(speed, vehicle.drifting) * Mathf.Deg2Rad * cornerSkill * (vehicle.drifting ? 0.85f : 0.95f);
        float top = vehicle.TopSpeed * vehicle.speedMultiplier;
        float targetSpeed = top * 1.05f;
        float scan = Mathf.Clamp(speed * speed / 40f + 15f, 20f, 70f);
        for (float s = 4f; s <= scan; s += 3f)
        {
            float k = path.CurvatureAt(myD + s);
            if (k < 0.0005f) continue;
            float vAllowed = omega / k;
            float reach = Mathf.Sqrt(vAllowed * vAllowed + 2f * brakeDecel * s);
            targetSpeed = Mathf.Min(targetSpeed, reach);
        }

        // Weaving through obstacles: ease off a little when a big lane change is needed
        if (dodging && Mathf.Abs(desiredLateral - lateral) > 2.5f) targetSpeed = Mathf.Min(targetSpeed, top * 0.82f);
        targetSpeed = Mathf.Min(targetSpeed, TrackHazard.AiSpeedCap(myD, path.TotalLength, speed));     // level crossings: wait for the train
        bool throttle = speed < targetSpeed - 0.3f || vehicle.isBoosting;
        bool brake = !vehicle.drifting && speed > targetSpeed + 4f;
        if (Mathf.Abs(angle) > 100f && speed > 6f) { throttle = false; brake = true; }  // facing the wrong way

        // ── Drift ───────────────────────────────────────────────
        bool driftPress = false;
        bool driftHold  = vehicle.drifting;
        if (driftCooldown > 0f) driftCooldown -= dt;

        if (!vehicle.drifting)
        {
            float corner = path.TurnAngle(myD, myD + 70f);
            bool longCorner = Mathf.Abs(corner) > 30f && Mathf.Sign(corner) == Mathf.Sign(turnSoon);
            if (entering)
            {
                // Hop in progress: keep holding until the drift engages
                enterTimer += dt;
                driftHold = true;
                if (enterTimer > 0.45f) { entering = false; driftHold = false; driftCooldown = 1f; }
            }
            else if (!finished && driftCooldown <= 0f && vehicle.isGrounded && longCorner
                && Mathf.Abs(turnSoon) > driftTurnThreshold && vehicle.currentSpeedKmh > driftSpeedMin && !dodging)
            {
                driftPress = true;
                driftHold  = true;
                entering   = true;
                enterTimer = 0f;
                driftTime  = 0f;
                driftEntrySteer = Mathf.Sign(turnSoon);
            }
        }
        else
        {
            entering = false;
            driftTime += dt;
            float remaining = path.TurnAngle(myD, myD + 22f);
            bool sameDir = Mathf.Sign(remaining) == vehicle.CurrentDriftDirection;
            bool exiting = Mathf.Abs(remaining) < 5f || !sameDir;
            bool wrongSide = Mathf.Sign(angle) != vehicle.CurrentDriftDirection && Mathf.Abs(angle) > 18f;
            bool charged = vehicle.driftMode >= targetDriftLevel && Mathf.Abs(remaining) < 12f;
            float lineError = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), new Vector3(closest.x, 0f, closest.z));
            bool wide = lineError > 8f;

            if (driftTime > 0.4f && (exiting || wrongSide || charged || wide))
            {
                driftHold = false;
                driftCooldown = 0.6f;
            }
        }

        // Obstacle ahead: no sliding through it, grip and pick the gap
        if (dodging && vehicle.drifting && driftTime > 0.25f) { driftHold = false; driftCooldown = 0.8f; }

        // Hold the turn direction through the hop so the drift starts the right way
        if (entering || driftPress || (vehicle.drifting && driftTime < 0.3f))
            steer = driftEntrySteer * Mathf.Max(Mathf.Abs(steer), 0.65f);

        steerSmoothed = Mathf.Lerp(steerSmoothed, steer, 1f - Mathf.Exp(-14f * dt));

        // ── Rubber banding ──────────────────────────────────────
        float rubber = rubberBanding && !finished ? RubberBand() : 1f;
        UpdatePace(myD, path.TotalLength, rubber);
        float pace = PaceTarget() > 0f ? paceMul : 1f;
        vehicle.speedMultiplier = speedSkill * pace * rubber;
        vehicle.handlingMultiplier = Mathf.Max(1f, pace);
        if (finished) { vehicle.speedMultiplier = 0.8f; vehicle.handlingMultiplier = 1f; }

        vehicle.throttleHeld = throttle;
        vehicle.brakeHeld    = brake;
        vehicle.steerInput   = steerSmoothed;
        if (driftPress) vehicle.driftPressed = true;

        // Tricks off jumps (better drivers trick more often)
        if (!vehicle.isGrounded) { airTimer += dt; if (airTimer > 0.15f && !trickTried) { trickTried = true; if (Random.value < startSkill + 0.3f) vehicle.driftPressed = true; } }
        else { airTimer = 0f; trickTried = false; }
        vehicle.driftHeld    = driftHold;
    }

    // ── Countdown: try for a rocket start ───────────────────────
    void HandleCountdown()
    {
        StopInputs();
        var rm = RaceManager.Instance;
        if (rm == null || rm.state != RaceState.Countdown) return;
        if (plannedStartEarly < 0f)
        {
            plannedStartEarly = Random.value < startSkill ? Random.Range(0.25f, 0.8f) : Random.Range(0f, 0.12f);
        }
        if (Time.time >= rm.GoTime - plannedStartEarly) vehicle.throttleHeld = true;
    }

    // ── Overtaking ──────────────────────────────────────────────
    void UpdateOvertake(Vector3 forward, float mySpeed)
    {
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float wanted = 0f;
        foreach (var other in VehicleController.All)
        {
            if (other == null || other == vehicle) continue;
            Vector3 rel = other.transform.position - transform.position;
            float ahead = Vector3.Dot(rel, forward);
            float side  = Vector3.Dot(rel, right);
            if (ahead > 0f && ahead < 11f && Mathf.Abs(side) < 2.4f && other.ForwardSpeed < mySpeed + 1.5f)
            {
                wanted = side >= 0f ? -3.2f : 3.2f;   // go around on the other side
                break;
            }
            // Defend: a rival right behind and closing on a straight → cover his line (one move, no weaving)
            if (defends && IsOnStraight && ahead < -2f && ahead > -12f && other.ForwardSpeed > mySpeed - 0.5f && Mathf.Abs(side) < 5f)
                wanted = Mathf.Clamp(side, -3.5f, 3.5f);
        }
        overtakeShift = Mathf.MoveTowards(overtakeShift, wanted, Time.deltaTime * (wanted != 0f ? 4f : 1.5f));
    }

    float RubberBand()
    {
        var rm = RaceManager.Instance;
        if (rm == null || lapTracker == null) return 1f;

        float bestHuman = float.MinValue;
        foreach (var id in KartIdentity.All)
        {
            if (!id.isHuman || id.disconnected || id.Lap == null) continue;
            bestHuman = Mathf.Max(bestHuman, id.Lap.GetRaceProgressScore());
        }
        if (bestHuman == float.MinValue) return 1f;

        float diff = bestHuman - lapTracker.GetRaceProgressScore();   // > 0: I'm behind the humans
        if (diff > 0f) return 1f + Mathf.Clamp01((diff - 15f) / 160f) * rubberMax;
        return 1f - Mathf.Clamp01((-diff - 25f) / 200f) * aheadEase;      // leading: ease off (Mario Kart: you can always catch them)
    }

    // ── Stuck / lost recovery ───────────────────────────────────
    bool UpdateRecovery(AIWaypointPath path, float myD, Vector3 closest, Vector3 forward)
    {
        float dt = Time.deltaTime;
        if (vehicle.pitOverride) { stuckTimer = 0f; lostTimer = 0f; reverseTimer = 0f; return false; }   // the pit crew drives
        if (stuckCountReset > 0f) stuckCountReset -= dt; else stuckCount = 0;

        // Too far from the racing line for too long → respawn
        float lineDist = Vector3.Distance(transform.position, closest);
        lostTimer = lineDist > 22f ? lostTimer + dt : 0f;
        if (lostTimer > 2.5f) { lostTimer = 0f; vehicle.ResetToTrack(); return true; }

        if (reverseTimer > 0f)
        {
            reverseTimer -= dt;
            Vector3 tangent = path.GetTangentAtDistance(myD + 6f);
            float a = Vector3.SignedAngle(forward, tangent, Vector3.up);
            vehicle.throttleHeld = false;
            vehicle.brakeHeld    = true;
            vehicle.steerInput   = -Mathf.Sign(a);   // reversing: steer the opposite way to straighten
            vehicle.driftHeld    = false;
            return true;
        }

        if (vehicle.throttleHeld && !vehicle.IsSpinningOut && vehicle.currentSpeedKmh < stuckSpeed)
        {
            stuckTimer += dt;
            if (stuckTimer > stuckTime)
            {
                stuckTimer = 0f;
                stuckCount++;
                stuckCountReset = 10f;
                if (stuckCount >= 3) { stuckCount = 0; vehicle.ResetToTrack(); return true; }
                reverseTimer = reverseTime;
            }
        }
        else stuckTimer = 0f;
        return false;
    }

    Vector3 GetHeading()
    {
        Vector3 f = transform.forward; f.y = 0f;
        return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
    }

    float ObstacleAvoidance(Vector3 forward)
    {
        float correction = 0f;
        Vector3 origin = transform.position + Vector3.up * 0.5f;
        Vector3 left  = Quaternion.Euler(0f, -sensorAngle, 0f) * forward;
        Vector3 right = Quaternion.Euler(0f,  sensorAngle, 0f) * forward;

        if (Physics.Raycast(origin, left, out RaycastHit hitL, sensorLength, obstacleLayer, QueryTriggerInteraction.Ignore))
            correction += avoidStrength * (1f - hitL.distance / sensorLength);
        if (Physics.Raycast(origin, right, out RaycastHit hitR, sensorLength, obstacleLayer, QueryTriggerInteraction.Ignore))
            correction -= avoidStrength * (1f - hitR.distance / sensorLength);
        if (Physics.Raycast(origin, forward, out RaycastHit hitC, sensorLength * 0.8f, obstacleLayer, QueryTriggerInteraction.Ignore))
            correction += (correction >= 0f ? 1f : -1f) * avoidStrength * 0.5f;

        return correction;
    }

    void StopInputs()
    {
        vehicle.throttleHeld = false;
        vehicle.brakeHeld    = false;
        vehicle.steerInput   = 0f;
        vehicle.driftHeld    = false;
        vehicle.driftPressed = false;
    }

    void OnDrawGizmosSelected()
    {
        var path = AIWaypointPath.Instance;
        if (!Application.isPlaying || path == null || vehicle == null) return;
        Vector3 origin = transform.position + Vector3.up * 0.5f;
        Vector3 fwd = transform.forward;
        Gizmos.color = Color.red;
        Gizmos.DrawRay(origin, fwd * sensorLength);
        Gizmos.DrawRay(origin, Quaternion.Euler(0f, -sensorAngle, 0f) * fwd * sensorLength);
        Gizmos.DrawRay(origin, Quaternion.Euler(0f,  sensorAngle, 0f) * fwd * sensorLength);
    }
}
