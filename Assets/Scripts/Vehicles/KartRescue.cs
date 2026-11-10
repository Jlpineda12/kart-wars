using System.Collections;
using UnityEngine;
using DG.Tweening;

/// Mario Kart "Lakitu" style rescue. When a kart leaves the circuit (past the
/// walls), falls below the road or is stuck, a drone flies in, lifts it and
/// drops it back on the racing line a few metres behind. Costs ~2 s.
[DisallowMultipleComponent]
public class KartRescue : MonoBehaviour
{
    // ── Bounds of the active circuit (set by TrackSelector) ──
    public static float DriveHalfWidth = 30f;          // centre line → outside of the walls
    static bool hasShortcut;
    static Vector3 shortcutA, shortcutB;
    const float ShortcutHalf = 7.5f;

    /// Lap distances of jump gaps on the active circuit: the drone never drops a kart over one.
    public static System.Collections.Generic.List<Vector2> Holes;

    public static void SetBounds(float halfWidth, bool shortcut, Vector3 a, Vector3 b)
    {
        DriveHalfWidth = halfWidth;
        hasShortcut = shortcut;
        shortcutA = a; shortcutB = b;
    }

    static bool NearShortcut(Vector3 p)
    {
        if (!hasShortcut) return false;
        Vector3 ab = shortcutB - shortcutA; ab.y = 0f;
        Vector3 ap = p - shortcutA; ap.y = 0f;
        float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
        Vector3 c = shortcutA + ab * t; c.y = p.y;
        return Vector3.Distance(new Vector3(p.x, p.y, p.z), c) < ShortcutHalf;
    }

    public bool IsRescuing { get; private set; }
    /// Dev: why / where recent rescues happened (soak test report).
    public static readonly System.Collections.Generic.List<string> Log = new System.Collections.Generic.List<string>();
    /// Every rescue that starts on this machine (SafetyCar counts them as incidents).
    public static event System.Action<VehicleController> OnRescue;
    string reason = "manual";
    bool toPits;                 // tyres destroyed: the drone carries the kart into its pit box
    float airTimer;
    public float offTrackDelay = 0.7f, stuckDelay = 3.5f;

    VehicleController kart;
    int hint = -1;
    float offTimer, stuckTimer;
    Transform drone;
    Transform[] rotors;
    LineRenderer cable;

    public static KartRescue For(VehicleController v)
    {
        var r = v.GetComponent<KartRescue>();
        return r != null ? r : v.gameObject.AddComponent<KartRescue>();
    }

    void Awake() => kart = GetComponent<VehicleController>();

    void Update()
    {
        if (kart == null || kart.sphere == null || kart.remoteControlled || IsRescuing) return;
        var rm = RaceManager.Instance;
        var path = AIWaypointPath.Get();
        bool driving = rm != null && (rm.state == RaceState.Racing || rm.state == RaceState.Qualifying);
        if (rm == null || path == null || !driving || kart.inputLocked) { offTimer = stuckTimer = 0f; return; }
        var pit = kart.GetComponent<PitStop>();
        if (pit != null && pit.InPitLane) { offTimer = stuckTimer = 0f; return; }

        // Tyres completely gone: no drone to the pits any more (Oct 2026). The kart crawls on at
        // VehicleController.DeadTyreKmh, the others pass it, and the driver decides when to box.

        Vector3 p = kart.sphere.position;
        path.Project(p, ref hint, out Vector3 closest, out _);
        float lateral = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(closest.x, 0f, closest.z));
        bool outside = lateral > DriveHalfWidth + (kart.turboJump ? 12f : 1.5f) && !NearShortcut(p);
        // wheels on the road = never "fallen" (the AI path chord sits above the bottom of the underwater dive)
        bool onRoad = kart.isGrounded && kart.groundCollider != null && (kart.groundCollider.name.StartsWith("Road_") || kart.groundCollider.name.StartsWith("Kerbs"));
        bool fallen  = p.y < closest.y - 4f && !NearShortcut(p) && !onRoad;
        // Standing on something that is not the circuit (ground plane, embankment, wall top, water):
        // catches the spots where the nearest road is another part of the lap, close by
        bool offSurface = false;
        if (TrackSelector.Active != null && kart.isGrounded && kart.groundCollider != null)
        {
            string n = kart.groundCollider.name;
            offSurface = n.StartsWith("GRASS_ground") || n.StartsWith("Embankment") || n.StartsWith("Wall_") || n.StartsWith("Water");
            // The shortcut crosses open ground on purpose: slow (off-road) there, but no drone
            if (offSurface && n.StartsWith("GRASS_ground") && (NearShortcut(p) || lateral < DriveHalfWidth + 6f)) offSurface = false;
        }
        airTimer = kart.isGrounded || kart.turboJump ? 0f : airTimer + Time.deltaTime;
        bool lost = airTimer > 3.5f;                                    // falling for ages (off the world)
        offTimer = outside || fallen || offSurface || lost ? offTimer + Time.deltaTime : 0f;

        // Stuck: throttle held but not moving (humans; the AI has its own recovery that calls us)
        bool stuck = kart.throttleHeld && kart.currentSpeedKmh < 3f && !kart.isSpunOut && kart.isGrounded;
        stuckTimer = stuck ? stuckTimer + Time.deltaTime : 0f;

        if (offTimer > (fallen ? 0.35f : offTrackDelay) || stuckTimer > stuckDelay)
        {
            var lt = rm.GetLap(kart);
            reason = (fallen ? "fallen" : lost ? "airborne" : offSurface ? "off surface " + kart.groundCollider.name : outside ? $"outside {lateral:F0}m" : "stuck") + $" @{(lt != null ? lt.DistanceAlongPath / path.TotalLength : 0f):F2}";
            Rescue();
        }
    }

    /// Starts the rescue (no-op if one is already running).
    public bool Rescue()
    {
        if (IsRescuing || kart == null || kart.sphere == null || !isActiveAndEnabled) return false;
        StartCoroutine(RescueRoutine());
        return true;
    }

    IEnumerator RescueRoutine()
    {
        IsRescuing = true;
        offTimer = stuckTimer = 0f;
        if (Log.Count < 200) Log.Add($"{KartIdentity.For(kart).displayName}: {reason}");
        OnRescue?.Invoke(kart);
        reason = "manual";
        var rb = kart.sphere;
        kart.rescuing = true;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
        kart.NotifyRescue();

        BuildDrone();
        Vector3 start = rb.position;
        drone.gameObject.SetActive(true);
        drone.position = start + Vector3.up * 14f + kart.transform.forward * -6f;

        // 1. Drone flies in
        yield return Move(drone, start + Vector3.up * 3.2f, 0.45f);
        // 2. Lift
        Vector3 high = start + Vector3.up * 7f;
        yield return Lift(rb, start, high, 0.55f);

        // 3. Fly to the racing line, a little behind where the kart left it
        Vector3 target; Quaternion rot;
        TargetOnTrack(start, out target, out rot);
        Vector3 aboveTarget = target + Vector3.up * 6f;
        yield return Lift(rb, high, aboveTarget, 0.6f, rot);
        // 4. Lower and release
        yield return Lift(rb, aboveTarget, target, 0.45f, rot);

        rb.isKinematic = false;
        kart.PlaceAt(target, rot);
        kart.rescuing = false;
        IsRescuing = false;
        airTimer = 0f;
        if (toPits) { toPits = false; PitStop.For(kart).ArriveByDrone(); }
        Sfx.Play("ItemGet", 0.4f);

        // Drone flies away
        Vector3 away = drone.position + Vector3.up * 16f - kart.transform.forward * 10f;
        drone.DOKill();
        drone.DOMove(away, 0.8f).SetEase(Ease.InQuad).OnComplete(() => drone.gameObject.SetActive(false));
        cable.enabled = false;
    }

    IEnumerator Move(Transform t, Vector3 to, float time)
    {
        Vector3 from = t.position;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            t.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, e / time));
            SpinRotors();
            yield return null;
        }
        t.position = to;
    }

    IEnumerator Lift(Rigidbody rb, Vector3 from, Vector3 to, float time, Quaternion? rot = null)
    {
        cable.enabled = true;
        Quaternion startRot = kart.transform.rotation;
        for (float e = 0f; e < time; e += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, e / time);
            Vector3 p = Vector3.Lerp(from, to, k);
            rb.position = p;
            rb.transform.position = p;
            if (rot.HasValue) kart.transform.rotation = Quaternion.Slerp(startRot, rot.Value, k);
            drone.position = p + Vector3.up * 3.2f;
            cable.SetPosition(0, drone.position);
            cable.SetPosition(1, kart.transform.position + Vector3.up * 1.4f);
            SpinRotors();
            yield return null;
        }
        rb.position = to;
    }

    void TargetOnTrack(Vector3 from, out Vector3 pos, out Quaternion rot)
    {
        var path = AIWaypointPath.Get();
        pos = from; rot = kart.transform.rotation;
        if (path == null) return;
        var lane = PitLane.Current;
        if (toPits && lane != null)
        {
            Vector3 b = lane.Point(lane.BoxDOf(kart), lane.laneOffset);
            if (Physics.Raycast(b + Vector3.up * 8f, Vector3.down, out RaycastHit bh, 30f, ~(1 << 6), QueryTriggerInteraction.Ignore)) b = bh.point;
            Vector3 bt = path.GetTangentAtDistance(lane.BoxDOf(kart));
            pos = b + Vector3.up * 1.0f;
            rot = Quaternion.LookRotation(new Vector3(bt.x, 0f, bt.z));
            return;
        }
        // Use the kart's own lap progress (continuous), not the nearest point:
        // across a hairpin the nearest road can be the other side of the corner.
        var lt = RaceManager.Instance != null ? RaceManager.Instance.GetLap(kart) : null;
        int h = hint;
        float d = (lt != null ? lt.DistanceAlongPath : path.Project(from, ref h, out _, out _)) - 6f;
        // Fell into a jump gap (river / canyon): land on the far side, a few metres after the lip
        if (Holes != null)
            foreach (var hole in Holes)
            {
                float into = Mathf.Repeat(d - hole.x + 30f, path.TotalLength) - 30f;
                if (into > -30f && into < hole.y - hole.x + 2f) { d = hole.y + 8f; break; }
            }
        Vector3 p = path.GetPointAtDistance(d);
        Vector3 t = path.GetTangentAtDistance(d);
        if (Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out RaycastHit g, 30f, ~(1 << 6), QueryTriggerInteraction.Ignore)
            && TrackHazard.For(g.collider) == null)
            p = g.point;
        pos = p + Vector3.up * 1.0f;
        rot = Quaternion.LookRotation(new Vector3(t.x, 0f, t.z));
    }

    void SpinRotors()
    {
        if (rotors == null) return;
        foreach (var r in rotors) r.Rotate(0f, 1800f * Time.deltaTime, 0f, Space.Self);
    }

    // ── Drone visual (built from primitives) ──
    static Material droneMat;

    void BuildDrone()
    {
        if (drone != null) return;
        if (droneMat == null) droneMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        var id = KartIdentity.For(kart);
        Color accent = id != null && id.isHuman ? id.color : new Color(1f, 0.8f, 0.15f);

        drone = new GameObject("RescueDrone").transform;
        var body = Part(PrimitiveType.Cube, drone, Vector3.zero, new Vector3(1.4f, 0.35f, 1.4f), new Color(0.15f, 0.15f, 0.18f));
        Part(PrimitiveType.Cube, body.transform.parent, new Vector3(0f, 0.2f, 0f), new Vector3(0.9f, 0.12f, 0.9f), accent);
        Part(PrimitiveType.Sphere, drone, new Vector3(0f, -0.25f, 0.55f), new Vector3(0.35f, 0.35f, 0.35f), new Color(1f, 0.3f, 0.2f));
        rotors = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward;
            Part(PrimitiveType.Cube, drone, dir * 0.8f, new Vector3(0.15f, 0.1f, 1.2f), new Color(0.2f, 0.2f, 0.24f)).transform.rotation = Quaternion.LookRotation(dir);
            var rotor = Part(PrimitiveType.Cube, drone, dir * 1.35f + Vector3.up * 0.15f, new Vector3(1.3f, 0.03f, 0.18f), new Color(0.9f, 0.9f, 0.95f));
            rotors[i] = rotor.transform;
        }
        var light = drone.gameObject.AddComponent<Light>();
        light.type = LightType.Point; light.range = 8f; light.intensity = 2f; light.color = accent;

        cable = drone.gameObject.AddComponent<LineRenderer>();
        cable.positionCount = 2;
        cable.startWidth = cable.endWidth = 0.06f;
        cable.material = droneMat;
        cable.startColor = cable.endColor = Color.black;
        cable.enabled = false;
        drone.gameObject.SetActive(false);
    }

    GameObject Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Color c)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = droneMat;
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", c);
        r.SetPropertyBlock(block);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return go;
    }

    /// Race restart / back to menu: stop any rescue in progress.
    public void Cancel()
    {
        StopAllCoroutines();
        if (IsRescuing && kart != null && kart.sphere != null) { kart.sphere.isKinematic = false; kart.rescuing = false; }
        IsRescuing = false;
        toPits = false;
        offTimer = stuckTimer = airTimer = 0f;
        if (drone != null) { drone.DOKill(); drone.gameObject.SetActive(false); }
        if (cable != null) cable.enabled = false;
    }

    void OnDisable()
    {
        if (IsRescuing && kart != null && kart.sphere != null) { kart.sphere.isKinematic = false; kart.rescuing = false; }
        IsRescuing = false;
        if (drone != null) drone.gameObject.SetActive(false);
    }

    void OnDestroy() { if (drone != null) Destroy(drone.gameObject); }
}
