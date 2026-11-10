using System.Collections.Generic;
using UnityEngine;

public enum HazardKind { Pillars, Gate, Sweeper, Crossing, Crusher, Roller, Bombard, Geyser }

/// A track obstacle (layer 7, so the AI wall sensors see it). Karts that hit
/// one crash: they spin, lose most of their speed and some tyre life.
///   Pillars  — static slalom columns
///   Gate     — a striped block sliding across the road
///   Sweeper  — a centre post with an arm rotating over the road
/// Colombian circuits, second pass (Nov 2026) — every map has its own "enemies" (TrackHazard.Colombia.cs):
///   Crossing — a vehicle / train crosses the road at a level crossing (barriers + lights warn)
///   Crusher  — heavy blocks slam down from above (shadow + shake warn): flattened
///   Roller   — boulders / logs / barrels roll across the road
///   Bombard  — cannonballs / lava bombs / coconuts fall on red warning rings
///   Geyser   — water jets erupt from vents in the road (bubbles warn): launched into the air
/// Motion is driven by the race clock, so every machine sees the same timing.
public partial class TrackHazard : MonoBehaviour
{
    public HazardKind kind;
    public float amplitude = 5f;     // gate: lateral travel (m)
    public float period = 3.6f;      // gate: seconds per cycle
    public float spinSpeed = 55f;    // sweeper: degrees per second
    public float phase;              // seconds

    [Header("Lane data (lap distance / lateral metres, used by the AI)")]
    public float along;                                  // lap distance of the obstacle
    public float roadHalfWidth = 8f;
    public float gateHalfWidth = 3f;
    public int sweeperSide = 1;                          // which half of the road the arm sweeps
    public List<Vector2> columns = new List<Vector2>();  // pillars: (lap distance, lateral)

    static readonly List<TrackHazard> active = new List<TrackHazard>();
    void OnEnable()  { if (!active.Contains(this)) active.Add(this); }
    void OnDisable() { active.Remove(this); }

    Rigidbody mover;
    Vector3 basePos, axis;
    Quaternion baseRot;

    public static TrackHazard For(Collider c) => c != null ? c.GetComponentInParent<TrackHazard>() : null;

    public void SetMover(Transform moving, Vector3 lateralAxis)
    {
        mover = moving.gameObject.AddComponent<Rigidbody>();
        mover.isKinematic = true;
        mover.interpolation = RigidbodyInterpolation.Interpolate;
        basePos = moving.position;
        baseRot = moving.rotation;
        axis = lateralAxis;
    }

    public static float Clock()
    {
        var rm = RaceManager.Instance;
        return rm != null && rm.GoTime > 0f ? Time.time - rm.GoTime : Time.time;
    }

    float GateLateral(float timeAhead) => amplitude * Mathf.Sin((Clock() + timeAhead + phase) * Mathf.PI * 2f / period);

    /// AI helper: a lateral offset (metres right of the racing line) that avoids
    /// the obstacles in the next ~40 m, as close as possible to `preferred`.
    /// Returns NaN when no obstacle is close.
    public static float AvoidLateral(float myDistance, float lapLength, float speed, float preferred)
    {
        float best = float.NaN;
        foreach (var h in active)
        {
            if (h == null) continue;
            float ahead = Mathf.Repeat(h.along - myDistance + 5f, lapLength) - 5f;
            if (ahead < -4f - h.span || ahead > 38f + speed * 0.9f + h.span) continue;    // look further at speed (≈ 1.9 s)
            float lim = h.roadHalfWidth - 1.6f;
            float target = h.SafeLateral(Mathf.Clamp(float.IsNaN(best) ? preferred : best, -lim, lim), myDistance, lapLength, Mathf.Max(5f, speed), lim);
            if (!float.IsNaN(target)) best = target;
        }
        return best;
    }

    float SafeLateral(float preferred, float myDistance, float lapLength, float speed, float lim)
    {
        var bands = new List<Vector2>();
        switch (kind)
        {
            case HazardKind.Pillars:
                foreach (var c in columns)
                {
                    float a = Mathf.Repeat(c.x - myDistance + 5f, lapLength) - 5f;
                    if (a > -2f && a < 16f) bands.Add(new Vector2(c.y - 2.7f, c.y + 2.7f));
                }
                break;
            case HazardKind.Gate:
            {
                float a = Mathf.Repeat(along - myDistance + 5f, lapLength) - 5f;
                float g = GateLateral(Mathf.Max(0f, a) / speed);
                bands.Add(new Vector2(g - gateHalfWidth - 1.8f, g + gateHalfWidth + 1.8f));
                break;
            }
            case HazardKind.Sweeper:
                bands.Add(sweeperSide > 0 ? new Vector2(-0.8f, 99f) : new Vector2(-99f, 0.8f));
                break;
        }
        AddTimedBands(bands, myDistance, lapLength, speed);
        if (bands.Count == 0) return float.NaN;

        // Closest free lateral to the preferred one
        float bestLat = float.NaN, bestCost = float.MaxValue;
        for (float x = -lim; x <= lim + 0.01f; x += 0.5f)
        {
            bool free = true;
            foreach (var b in bands) if (x > b.x && x < b.y) { free = false; break; }
            if (!free) continue;
            float cost = Mathf.Abs(x - preferred);
            if (cost < bestCost) { bestCost = cost; bestLat = x; }
        }
        return bestLat;
    }

    void FixedUpdate()
    {
        if (kind >= HazardKind.Crossing) { TickColombia(); return; }
        if (mover == null) return;
        float t = Clock() + phase;
        switch (kind)
        {
            case HazardKind.Gate:
                mover.MovePosition(basePos + axis * Mathf.Sin(t * Mathf.PI * 2f / period) * amplitude);
                break;
            case HazardKind.Sweeper:
                mover.MoveRotation(baseRot * Quaternion.Euler(0f, t * spinSpeed, 0f));
                break;
        }
    }
}
