using UnityEngine;

/// Chase camera with arcade "juice": lagging yaw so you see the kart turn,
/// speed pull-back, FOV kick on boosts, Dutch tilt while drifting, impact
/// shake and speed streaks. Works per player in split-screen.
public class KartCamera : MonoBehaviour
{
    [Header("Objetivo")]
    public Transform target;          // the Kart transform (not the sphere)

    [Header("Posición")]
    public Vector3 offset = new Vector3(0f, 3.5f, -7f);
    public float followSmoothTime = 0.12f;

    [Header("Rotación")]
    public float rotationSmoothSpeed = 7.5f;
    public float lookHeightOffset    = 1.5f;

    [Header("Game Feel (FOV & Drift Tilt)")]
    public float baseFov  = 60f;
    public float maxFov   = 68f;
    public float boostFov = 78f;

    [Header("Game Feel (Follow)")]
    [Tooltip("How quickly the camera swings behind the kart (higher = stiffer)")]
    public float yawFollowSpeed   = 5.5f;
    public float driftYawFollow   = 3.2f;
    public float speedPullBack    = 1.1f;   // extra distance at top speed
    public float boostPullBack    = 1.2f;   // extra distance while boosting
    public float lookAhead        = 2.5f;
    public bool  speedLines       = true;

    VehicleController vehicle;
    Camera cam;
    float camYaw;
    float currentDutchTilt;
    float currentLateralPeek;
    float pullBack;
    float fovKick;
    float height;
    float shakeTimer, shakeDuration, shakeIntensity;
    float landDip;
    bool  initialized;

    void Awake()
    {
        cam = GetComponent<Camera>();
        if (cam != null && baseFov <= 0f) baseFov = cam.fieldOfView;
    }

    void OnDisable() => Unsubscribe();

    /// Relay: the local driver this camera belongs to (it may be showing the team-mate).
    [System.NonSerialized] public VehicleController Owner;
    bool lookingBack;
    public bool LookingBack => lookingBack;

    public void SetTarget(Transform newTarget)
    {
        Unsubscribe();
        target = newTarget;
        vehicle = null;
        initialized = false;
    }

    void Subscribe()
    {
        if (vehicle == null) return;
        vehicle.OnBoost         += HandleBoost;
        vehicle.OnBump          += HandleBump;
        vehicle.OnLand          += HandleLand;
        vehicle.OnSpinOut       += HandleSpin;
        vehicle.OnRespawn       += Snap;
    }

    void Unsubscribe()
    {
        if (vehicle == null) return;
        vehicle.OnBoost         -= HandleBoost;
        vehicle.OnBump          -= HandleBump;
        vehicle.OnLand          -= HandleLand;
        vehicle.OnSpinOut       -= HandleSpin;
        vehicle.OnRespawn       -= Snap;
    }

    void HandleBoost(float strength) { fovKick = Mathf.Max(fovKick, 6f + strength * 6f); Shake(0.12f + strength * 0.1f, 0.25f); }
    void HandleBump(float intensity) { if (intensity > 0.15f) Shake(0.15f + intensity * 0.45f, 0.3f); }
    void HandleLand(float impact)    { landDip = Mathf.Max(landDip, 0.25f + impact * 0.4f); Shake(impact * 0.25f, 0.2f); }
    void HandleSpin()                { Shake(0.35f, 0.4f); }

    /// Camera shake (intensity ~0.1 light, ~0.6 heavy)
    public void Shake(float intensity, float duration)
    {
        if (intensity <= 0f) return;
        shakeIntensity = Mathf.Max(shakeIntensity * (shakeTimer > 0f ? 1f : 0f), intensity);
        shakeDuration  = Mathf.Max(duration, 0.05f);
        shakeTimer     = shakeDuration;
    }

    /// Jump straight behind the kart (after respawn / race reset)
    public void Snap()
    {
        if (target == null) return;
        camYaw = target.eulerAngles.y;
        height = target.position.y;
        Vector3 desired = target.position + Quaternion.Euler(0f, camYaw, 0f) * offset;
        transform.position = desired;
        transform.rotation = Quaternion.LookRotation(target.position + Vector3.up * lookHeightOffset - desired);
    }

    void LateUpdate()
    {
        if (target == null) return;
        float dt = Time.deltaTime;

        if (vehicle == null)
        {
            vehicle = target.GetComponent<VehicleController>();
            if (vehicle == null) vehicle = target.GetComponentInParent<VehicleController>();
            Subscribe();
        }
        if (!initialized) { Snap(); initialized = true; if (speedLines) BuildStreaks(); }

        bool drifting  = vehicle != null && vehicle.drifting;
        float driftDir = drifting ? vehicle.CurrentDriftDirection : 0f;
        float steer    = vehicle != null ? vehicle.steerInput : 0f;
        float speed01  = vehicle != null ? Mathf.Clamp01(vehicle.currentSpeedKmh / Mathf.Max(1f, vehicle.topSpeedKmh)) : 0f;
        bool boosting  = vehicle != null && vehicle.isBoosting;

        // Yaw lags behind the kart so turns and drifts read clearly
        float follow = drifting ? driftYawFollow : yawFollowSpeed;
        camYaw = Mathf.LerpAngle(camYaw, target.eulerAngles.y, 1f - Mathf.Exp(-follow * dt));

        currentLateralPeek = Mathf.Lerp(currentLateralPeek, driftDir * 0.6f, dt * 4f);
        currentDutchTilt   = Mathf.Lerp(currentDutchTilt, -driftDir * 1.6f - steer * speed01 * 0.4f, dt * 4f);

        float targetPull = speed01 * speedPullBack + (boosting ? boostPullBack : 0f);
        pullBack = Mathf.Lerp(pullBack, targetPull, dt * (boosting ? 6f : 2.5f));

        // Height follows smoothly (bumps and hops don't jerk the view)
        height = Mathf.Lerp(height, target.position.y, 1f - Mathf.Exp(-8f * dt));
        landDip = Mathf.MoveTowards(landDip, 0f, dt * 2.5f);

        Quaternion yawRot = Quaternion.Euler(0f, camYaw, 0f);
        Vector3 off = offset + new Vector3(currentLateralPeek, -landDip * 0.5f, -pullBack);

        // Race intro: during the countdown sweep from a high, wide angle down behind the kart
        var rm = RaceManager.Instance;
        if (rm != null && rm.state == RaceState.Countdown)
        {
            float toGo = Mathf.Max(0f, rm.GoTime - Time.time);
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(toGo / 3.5f));      // 1 at start → 0 at GO
            float swing = Mathf.Lerp(0f, 140f, t);
            off = Quaternion.Euler(0f, swing, 0f) * (off + new Vector3(0f, t * 7f, -t * 9f));
        }
        Vector3 basePos = new Vector3(target.position.x, height, target.position.z);
        Vector3 desiredPosition = basePos + yawRot * off;

        // Rear view (hold L3 / C / ,): instant cut to a camera over the kart looking back
        bool lookBack = vehicle != null && vehicle.lookBackHeld && rm != null && rm.state == RaceState.Racing;
        if (lookBack)
        {
            Quaternion kartYaw = Quaternion.Euler(0f, target.eulerAngles.y, 0f);
            transform.position = basePos + kartYaw * new Vector3(0f, 2.5f, 1.2f);
            transform.rotation = Quaternion.LookRotation(kartYaw * new Vector3(0f, -0.16f, -1f));
            if (cam != null) cam.fieldOfView = baseFov + 4f;
            lookingBack = true;
            UpdateStreaks(false, 0f);
            return;
        }
        if (lookingBack)
        {
            // Cut straight back to the chase view (no swing through the kart)
            lookingBack = false;
            camYaw = target.eulerAngles.y;
            transform.position = basePos + Quaternion.Euler(0f, camYaw, 0f) * off;
            transform.rotation = Quaternion.LookRotation(target.position + Vector3.up * lookHeightOffset - transform.position);
        }

        // Light positional smoothing only (rigid follow avoids lag at high speed)
        float posLerp = 1f - Mathf.Exp(-dt / Mathf.Max(0.02f, followSmoothTime * 0.35f));
        Vector3 pos = Vector3.Lerp(transform.position, desiredPosition, posLerp);

        // Shake
        Vector3 shakeOffset = Vector3.zero;
        if (shakeTimer > 0f)
        {
            shakeTimer -= dt;
            float s = shakeIntensity * (shakeTimer / shakeDuration);
            float t = Time.time * 28f;
            shakeOffset = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * s;
        }
        transform.position = pos + transform.rotation * shakeOffset;

        // Look at a point slightly ahead of the kart
        Vector3 lookPoint = target.position + Vector3.up * lookHeightOffset + target.forward * lookAhead * (0.3f + speed01);
        Vector3 lookDir   = lookPoint - transform.position;
        if (lookDir.sqrMagnitude > 0.001f)
        {
            Quaternion desiredRotation = Quaternion.LookRotation(lookDir) * Quaternion.Euler(0f, 0f, currentDutchTilt);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, 1f - Mathf.Exp(-rotationSmoothSpeed * 2f * dt));
        }

        // FOV: speed + boost + kick
        if (cam != null)
        {
            fovKick = Mathf.MoveTowards(fovKick, 0f, dt * 14f);
            float targetFov = boosting ? boostFov : Mathf.Lerp(baseFov, maxFov, speed01);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov + fovKick, dt * 7f);
        }

        UpdateStreaks(boosting, speed01);
    }

    // ── Wind lines (screen-space, no assets needed) ──
    // Thin white dashes on the left / right of the view rushing outwards from the centre, like the
    // air cut by the kart. Drawn on a camera-space canvas so they follow this camera's viewport
    // (split-screen too) and sit under the HUD.
    class WindLine { public RectTransform rt; public UnityEngine.UI.Image img; public float r, speed, len, life, maxLife, alpha; public Vector2 dir; }
    readonly System.Collections.Generic.List<WindLine> windLines = new System.Collections.Generic.List<WindLine>();
    RectTransform windRoot;
    float streakBudget;

    void BuildStreaks()
    {
        if (windRoot != null || cam == null) return;
        var go = new GameObject("WindLines");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = cam.nearClipPlane + 0.05f;
        windRoot = go.GetComponent<RectTransform>();
        for (int i = 0; i < 40; i++)
        {
            var l = new GameObject("Line", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            l.transform.SetParent(windRoot, false);
            var w = new WindLine { rt = l.GetComponent<RectTransform>(), img = l.GetComponent<UnityEngine.UI.Image>() };
            w.img.raycastTarget = false;
            w.rt.pivot = new Vector2(0f, 0.5f);
            l.SetActive(false);
            windLines.Add(w);
        }
    }

    void UpdateStreaks(bool boosting, float speed01)
    {
        if (windRoot == null) return;
        float dt = Time.deltaTime;
        Vector2 size = windRoot.rect.size;
        float half = Mathf.Max(1f, size.x * 0.5f);
        // Build up from half of top speed, pour in while boosting
        float fast = Mathf.Clamp01((speed01 - 0.5f) / 0.5f);
        if (speed01 < 0.5f && !boosting) { streakBudget = 0f; fast = -1f; }
        float rate = boosting ? 80f : 12f + fast * 34f;
        streakBudget = fast >= 0f ? streakBudget + rate * dt : 0f;
        while (streakBudget >= 1f)
        {
            streakBudget -= 1f;
            WindLine free = null;
            foreach (var w in windLines) if (!w.rt.gameObject.activeSelf) { free = w; break; }
            if (free == null) break;
            float side = Random.value < 0.5f ? 0f : 180f;
            float ang = (side + Random.Range(-32f, 32f)) * Mathf.Deg2Rad;
            free.dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * (size.y / Mathf.Max(1f, size.x)) * 1.6f).normalized;
            free.r = half * Random.Range(0.45f, 0.7f);
            free.speed = half * (boosting ? 3.2f : Mathf.Lerp(2f, 2.8f, fast));
            free.len = half * Random.Range(0.16f, 0.3f);
            free.maxLife = free.life = Random.Range(0.25f, 0.4f);
            free.alpha = boosting ? 0.9f : Mathf.Lerp(0.5f, 0.8f, fast);
            free.rt.sizeDelta = new Vector2(free.len, Random.Range(4f, 7f) * size.y / 1080f);
            free.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(free.dir.y, free.dir.x) * Mathf.Rad2Deg);
            free.rt.gameObject.SetActive(true);
        }
        foreach (var w in windLines)
        {
            if (!w.rt.gameObject.activeSelf) continue;
            w.life -= dt;
            w.r += w.speed * dt;
            if (w.life <= 0f || w.r > half * 1.3f) { w.rt.gameObject.SetActive(false); continue; }
            float t = 1f - w.life / w.maxLife;
            w.rt.anchoredPosition = w.dir * w.r;
            w.img.color = new Color(1f, 1f, 1f, w.alpha * Mathf.Sin(t * Mathf.PI));
        }
    }

    void OnDestroy()
    {
        if (windRoot != null) Destroy(windRoot.gameObject);
    }
}
