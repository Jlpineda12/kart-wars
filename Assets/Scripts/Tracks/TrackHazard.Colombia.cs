using System.Collections.Generic;
using UnityEngine;

/// The Colombian circuits' own "enemies" (Nov 2026, second pass). Built by ProceduralTrack.Colombia2.cs
/// with the Blender models of Blender/kw_hazards.py. Everything follows the race clock (same on every
/// machine) and hurts only LOCAL karts (each machine judges its own kart, like weapon hits).
///   Crossing — cars / train cross the road (barriers drop + red lights 3 s before): touch = crash
///   Crusher  — blocks hover, shake, slam down (shadow on the road grows): under it = flattened
///   Roller   — boulders / logs / barrels / tumbleweeds roll across: touch = crash
///   Bombard  — bombs fall on red rings (1.7 s warning): inside the ring = blown up
///   Geyser   — vents bubble, then erupt: on top = launched high and spun
public partial class TrackHazard
{
    [Header("Colombian hazards (TrackHazard.Colombia.cs)")]
    public float span;                                   // metres of road around `along` the hazard covers
    public Vector3 centre, across, roadUp;               // road centre at `along`, road right, road up
    public float halfSpan = 70f;                         // crossing / roller travel each side of the centre
    public float speed = 16f;                            // crossing / roller m/s
    public float partRadius = 2f;                        // crusher half width, roller radius, blast radius, vent radius
    public float liftHeight = 7f;                        // crusher rest height
    public Vector3 sourceDir = Vector3.up;               // bombard: where the bombs come from
    public int hazardSeed;
    public readonly List<Transform> parts = new List<Transform>();        // cars / heads / rollers / bombs / vent columns
    public readonly List<Vector2> slots = new List<Vector2>();            // per part: (along offset m, lateral m)
    public readonly List<float> partLen = new List<float>();              // crossing: car lengths
    public readonly List<Transform> warn = new List<Transform>();         // shadows / rings / barriers / lights
    public readonly List<ParticleSystem> fx = new List<ParticleSystem>();
    public List<Vector3> roadPts, roadRgt;               // road centre / right every 2 m from -span to +span

    float trainLength;
    readonly Dictionary<VehicleController, float> lastHit = new Dictionary<VehicleController, float>();
    int[] lastCycle;

    /// Road point at an along offset (metres) and lateral position.
    public Vector3 RoadAt(float alongOff, float lateral)
    {
        if (roadPts == null || roadPts.Count == 0) return centre + across * lateral;
        float f = Mathf.Clamp((alongOff + span) / 2f, 0f, roadPts.Count - 1.001f);
        int i = (int)f; float t = f - i;
        Vector3 p = Vector3.Lerp(roadPts[i], roadPts[i + 1], t);
        Vector3 r = Vector3.Lerp(roadRgt[i], roadRgt[i + 1], t);
        return p + r * lateral;
    }

    public void InitColombia()
    {
        trainLength = 0f;
        foreach (float l in partLen) trainLength += l + 1.2f;
        lastCycle = new int[Mathf.Max(1, parts.Count)];
        for (int i = 0; i < lastCycle.Length; i++) lastCycle[i] = int.MinValue;
        TickColombia();
    }

    // ── timing helpers ──────────────────────────────────────────
    float CrossX(float t)                         // crossing: lateral position of the train's nose
    {
        float tc = Mathf.Repeat(t + phase, period);
        return -halfSpan - trainLength + tc * speed;
    }
    bool CrossOccupied(float t, float margin)     // road (± roadHalfWidth + margin) covered at time t
    {
        float nose = CrossX(t), tail = nose - trainLength;
        return nose > -roadHalfWidth - margin && tail < roadHalfWidth + margin;
    }
    float CrusherH(float t, int k, out float u)
    {
        u = Mathf.Repeat(t + phase + k * period * 0.5f, period);
        if (u < 1.9f) return liftHeight + Mathf.Sin(u * 2f) * 0.25f;              // hovering
        if (u < 2.5f) return liftHeight;                                           // shaking (warning)
        if (u < 2.68f) { float a = (u - 2.5f) / 0.18f; return liftHeight * (1f - a * a); }   // SLAM
        if (u < 3.7f) return 0f;                                                   // on the road
        return liftHeight * Mathf.SmoothStep(0f, 1f, (u - 3.7f) / (period - 3.7f)); // back up
    }
    float RollerX(float t, int k, out bool reverse)
    {
        reverse = k % 2 == 1;
        float tc = Mathf.Repeat(t + phase + k * period * 0.5f, period);
        float x = -halfSpan + tc * speed;
        return reverse ? -x : x;
    }

    // ── per physics step ────────────────────────────────────────
    void TickColombia()
    {
        float t = Clock();
        switch (kind)
        {
            case HazardKind.Crossing: TickCrossing(t); break;
            case HazardKind.Crusher: TickCrusher(t); break;
            case HazardKind.Roller: TickRoller(t); break;
            case HazardKind.Bombard: TickBombard(t); break;
            case HazardKind.Geyser: TickGeyser(t); break;
        }
    }

    void Move(Transform p, Vector3 at, Quaternion rot)
    {
        var rb = p.GetComponent<Rigidbody>();
        if (rb != null && Application.isPlaying) { rb.MovePosition(at); rb.MoveRotation(rot); }
        else p.SetPositionAndRotation(at, rot);
    }

    void TickCrossing(float t)
    {
        float nose = CrossX(t);
        float x = nose;
        Quaternion rot = Quaternion.LookRotation(across, Vector3.up);
        for (int k = 0; k < parts.Count; k++)
        {
            float half = partLen[k] * 0.5f;
            Vector3 at = centre + across * (x - half);
            at.y = centre.y;
            bool visible = x - partLen[k] < halfSpan + 10f && x > -halfSpan - 10f;
            if (parts[k].gameObject.activeSelf != visible) parts[k].gameObject.SetActive(visible);
            Move(parts[k], at, rot);
            if (visible) Shove(parts[k].position, across, half + 0.6f, 1.9f, true);
            x -= partLen[k] + 1.2f;
        }
        // barriers down + lights blinking from 3 s before the train reaches the road until it is gone
        bool soon = CrossOccupied(t, 4f) || CrossOccupied(t + 3f, 4f);
        foreach (var w in warn)
        {
            if (w.name.StartsWith("Boom"))
                w.localRotation = Quaternion.Slerp(w.localRotation, Quaternion.Euler(0f, 0f, soon ? 0f : 80f * (w.name.EndsWith("L") ? 1f : -1f)), Time.fixedDeltaTime * 4f);
            else if (w.name.StartsWith("Lamp"))
                w.gameObject.SetActive(soon && Mathf.Repeat(t * 2f + (w.name.EndsWith("A") ? 0f : 0.5f), 1f) < 0.5f);
        }
    }

    void TickCrusher(float t)
    {
        for (int k = 0; k < parts.Count; k++)
        {
            float h = CrusherH(t, k, out float u);
            Vector3 baseP = RoadAt(slots[k].x, slots[k].y);
            float shake = u > 1.9f && u < 2.5f ? Mathf.Sin(t * 70f) * 0.12f : 0f;
            Move(parts[k], baseP + roadUp * h + across * shake, Quaternion.LookRotation(Vector3.ProjectOnPlane(-across, Vector3.up), Vector3.up));
            if (k < warn.Count)
            {
                // the shadow darkens and tightens as the block falls
                float a = Mathf.Clamp01(1f - h / liftHeight) * 0.55f + (u > 1.9f && u < 2.7f ? 0.3f : 0.12f);
                warn[k].position = baseP + roadUp * 0.06f;
                var r = warn[k].GetComponent<Renderer>();
                if (r != null) r.material.color = new Color(0f, 0f, 0f, a);
            }
            // SLAM: flatten every local kart under it, once per cycle
            int cycle = Mathf.FloorToInt((t + phase + k * period * 0.5f) / period);
            if (u >= 2.6f && u < 3.7f && lastCycle[k] != cycle)
            {
                lastCycle[k] = cycle;
                if (k < fx.Count) VFXLib.Burst(fx[k], baseP + roadUp * 0.3f, 26, new Color(0.85f, 0.8f, 0.7f, 0.8f), 0.8f, 1.8f, 5f, Vector3.up * 2f);
                foreach (var v in VehicleController.All)
                {
                    if (v == null || v.remoteControlled) continue;
                    Vector3 d = v.transform.position - baseP;
                    if (Mathf.Abs(Vector3.Dot(d, across)) < partRadius + 0.6f && Mathf.Abs(Vector3.Dot(d, Vector3.Cross(across, roadUp))) < partRadius + 0.6f && Mathf.Abs(Vector3.Dot(d, roadUp)) < 3f)
                        if (!v.IsInvulnerable) v.Squash();
                }
            }
            var col = parts[k].GetComponent<Collider>();
            if (col != null) col.enabled = h < 3.2f;
        }
    }

    void TickRoller(float t)
    {
        for (int k = 0; k < parts.Count; k++)
        {
            float x = RollerX(t, k, out bool rev);
            Vector3 p = RoadAt(slots[k].x, x);
            // over the walls / verges it bounces off the terrain in an arc (it comes from the hillside)
            float edge = roadHalfWidth + 4f;
            float hop = Mathf.Abs(x) > edge ? Mathf.Sin(Mathf.Clamp01((Mathf.Abs(x) - edge) / 8f) * Mathf.PI) * 2.6f : 0f;
            p += Vector3.up * (partRadius + hop);
            float roll = x / Mathf.Max(0.5f, partRadius) * Mathf.Rad2Deg;
            Vector3 axis = Vector3.Cross(Vector3.up, across);
            Move(parts[k], p, Quaternion.AngleAxis(-roll, axis) * Quaternion.LookRotation(axis, Vector3.up));
            if (Mathf.Abs(x) < roadHalfWidth + 6f) Shove(p, across, partRadius + 0.5f, partRadius + 0.5f, false);
        }
    }

    void TickBombard(float t)
    {
        const float fall = 1.7f;
        int n = parts.Count;
        float every = period / Mathf.Max(1, n);
        for (int b = 0; b < n; b++)
        {
            // bomb b serves cycles b, b+n, b+2n…; each cycle lasts `fall` seconds from its warning ring
            float tb = t + phase - b * every;
            int cycle = Mathf.FloorToInt(tb / period);
            float u = tb - cycle * period;
            var rnd = new System.Random(hazardSeed * 7919 + cycle * 131 + b * 17);
            float off = (float)(rnd.NextDouble() * 2.0 - 1.0) * (span - 6f);
            float lat = (float)(rnd.NextDouble() * 2.0 - 1.0) * (roadHalfWidth - 2.5f);
            Vector3 target = RoadAt(off, lat);
            bool live = u < fall;
            if (parts[b].gameObject.activeSelf != live) parts[b].gameObject.SetActive(live);
            if (b < warn.Count && warn[b].gameObject.activeSelf != live) warn[b].gameObject.SetActive(live);
            if (!live) continue;
            float a = u / fall;
            Vector3 from = target + sourceDir * 70f + Vector3.up * 30f;
            Vector3 p = Vector3.Lerp(from, target, a) + Vector3.up * Mathf.Sin(a * Mathf.PI) * 18f;
            parts[b].position = p;
            parts[b].Rotate(140f * Time.fixedDeltaTime, 90f * Time.fixedDeltaTime, 0f, Space.Self);
            if (b < warn.Count)
            {
                warn[b].position = target + roadUp * 0.08f;
                float s = partRadius * 2f * (1.15f - 0.25f * Mathf.Sin(t * 14f) * a);
                warn[b].localScale = new Vector3(s, s, 1f);
            }
            if (u > fall - 0.06f && lastCycle[b] != cycle)
            {
                lastCycle[b] = cycle;
                if (b < fx.Count) VFXLib.Burst(fx[b], target + Vector3.up * 0.5f, 40, new Color(1f, 0.55f, 0.15f, 0.9f), 0.8f, 2.2f, 8f, Vector3.up * 3f);
                foreach (var v in VehicleController.All)
                {
                    if (v == null || v.remoteControlled) continue;
                    Vector3 d = v.transform.position - target; d.y *= 0.5f;
                    if (d.magnitude < partRadius + 0.7f) v.Blast(target, 8f);
                }
            }
        }
    }

    void TickGeyser(float t)
    {
        for (int k = 0; k < parts.Count; k++)
        {
            float u = Mathf.Repeat(t + phase + k * 1.7f, period);
            bool bubbling = u < 1.3f, erupting = u >= 1.3f && u < 2.8f;
            Vector3 vent = RoadAt(slots[k].x, slots[k].y);
            // the water column grows fast, holds, then collapses
            float hgt = erupting ? Mathf.Min(1f, (u - 1.3f) / 0.2f) * (1f - Mathf.Clamp01((u - 2.5f) / 0.3f)) * 14f : 0f;
            parts[k].position = vent;
            parts[k].localScale = new Vector3(partRadius * 1.3f, Mathf.Max(0.01f, hgt) * 0.5f, partRadius * 1.3f);
            parts[k].gameObject.SetActive(hgt > 0.05f);
            if (k < fx.Count)
            {
                var em = fx[k].emission;
                em.rateOverTime = bubbling ? 30f : erupting ? 90f : 0f;
                var main = fx[k].main;
                main.startSpeed = erupting ? 14f : 2f;
            }
            if (!erupting) continue;
            foreach (var v in VehicleController.All)
            {
                if (v == null || v.remoteControlled || v.IsInvulnerable) continue;
                Vector3 d = v.transform.position - vent; d.y = 0f;
                if (d.magnitude > partRadius + 0.6f) continue;
                if (lastHit.TryGetValue(v, out float when) && Time.time - when < 1.6f) continue;
                lastHit[v] = Time.time;
                var rb = v.sphere;
                Vector3 vel = rb != null ? rb.linearVelocity : Vector3.zero;
                v.Launch(new Vector3(vel.x * 0.55f, 15f, vel.z * 0.55f));
                v.SpinOut(0.7f);
            }
        }
    }

    /// A moving body pushes / crashes local karts touching it (a stopped kart never "hits" a kinematic body).
    void Shove(Vector3 at, Vector3 axis, float halfAlong, float halfAcross, bool box)
    {
        foreach (var v in VehicleController.All)
        {
            if (v == null || v.remoteControlled || v.IsInvulnerable) continue;
            Vector3 d = v.transform.position - at;
            if (Mathf.Abs(d.y) > 3.5f) continue;
            d.y = 0f;
            bool inside = box ? Mathf.Abs(Vector3.Dot(d, axis)) < halfAlong && Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, axis))) < halfAcross
                              : d.magnitude < halfAlong;
            if (!inside) continue;
            if (lastHit.TryGetValue(v, out float when) && Time.time - when < 1.4f) continue;
            lastHit[v] = Time.time;
            v.Blast(at, 5f);
        }
    }

    // ── AI ──────────────────────────────────────────────────────
    /// Lateral bands blocked when this kart gets here (time-predicted).
    void AddTimedBands(List<Vector2> bands, float myDistance, float lapLength, float speed)
    {
        if (kind < HazardKind.Crossing) return;
        float t = Clock();
        for (int k = 0; k < parts.Count && k < slots.Count; k++)
        {
            float a = Mathf.Repeat(along + slots[k].x - myDistance + 5f, lapLength) - 5f;
            if (a < -3f || a > 60f) continue;
            float ta = Mathf.Max(0f, a) / Mathf.Max(5f, speed);
            switch (kind)
            {
                case HazardKind.Crusher:
                {
                    bool danger = false;
                    for (float dt = -0.2f; dt <= 0.4f; dt += 0.2f) { CrusherH(t + ta + dt, k, out float u); if (u > 2.2f && u < 3.75f) danger = true; }
                    if (danger) bands.Add(new Vector2(slots[k].y - partRadius - 1.8f, slots[k].y + partRadius + 1.8f));
                    break;
                }
                case HazardKind.Roller:
                {
                    float x = RollerX(t + ta, k, out _);
                    if (Mathf.Abs(x) < roadHalfWidth + 6f) bands.Add(new Vector2(x - partRadius - 2.2f, x + partRadius + 2.2f));
                    break;
                }
                case HazardKind.Geyser:
                {
                    float u = Mathf.Repeat(t + ta + phase + k * 1.7f, period);
                    if (u > 0.6f && u < 3.1f) bands.Add(new Vector2(slots[k].y - partRadius - 1.6f, slots[k].y + partRadius + 1.6f));
                    break;
                }
            }
        }
        if (kind == HazardKind.Bombard)
        {
            // rings already on the road ahead
            for (int b = 0; b < warn.Count; b++)
            {
                if (!warn[b].gameObject.activeSelf) continue;
                Vector3 local = warn[b].position - centre;
                float a = Vector3.Dot(local, Vector3.Cross(across, Vector3.up));      // along the road (right × up = forward)
                float ahead = Mathf.Repeat(along + a - myDistance + 5f, lapLength) - 5f;
                if (ahead < -2f || ahead > 45f) continue;
                float lat = Vector3.Dot(local, across);
                bands.Add(new Vector2(lat - partRadius - 1.6f, lat + partRadius + 1.6f));
            }
        }
    }

    /// Level crossings: the speed (m/s) that reaches the crossing after the train has passed.
    public static float AiSpeedCap(float myDistance, float lapLength, float speed)
    {
        float cap = float.MaxValue;
        foreach (var h in active)
        {
            if (h == null || h.kind != HazardKind.Crossing) continue;
            float ahead = Mathf.Repeat(h.along - myDistance + 5f, lapLength) - 5f - roadClear;
            if (ahead < 0f || ahead > 110f) continue;
            float t = Clock();
            float ta = ahead / Mathf.Max(4f, speed);
            if (!h.CrossOccupied(t + ta, 3f) && !h.CrossOccupied(t + ta + 0.8f, 3f)) continue;
            // time until the road is clear again
            float clear = 0f;
            while (clear < 12f && h.CrossOccupied(t + clear, 3f)) clear += 0.1f;
            if (clear < 0.05f) { clear = 0f; while (clear < 12f && !h.CrossOccupied(t + clear, 3f)) clear += 0.1f; while (clear < 12f && h.CrossOccupied(t + clear, 3f)) clear += 0.1f; }
            cap = Mathf.Min(cap, Mathf.Max(ahead < 8f ? 0f : 3f, ahead / (clear + 0.5f)));
        }
        return cap;
    }
    const float roadClear = 4f;      // stop this far before the rails
}
