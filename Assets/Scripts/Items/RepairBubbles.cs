using System;
using System.Collections.Generic;
using UnityEngine;

/// Tyre repair medkits (Oct 2026, v2): a small, rare help. The whole race only has a few of them,
/// scaled to the race length (3 laps = 1, 5 laps = 2, 7 laps = 3 ... `CountFor`). Each one shows up
/// once, when the leader starts its lap (spread over the race), at a spot picked from the circuit
/// seed, and stays until somebody drives through it — human or CPU. The first kart takes it and it
/// is gone for everybody (online: `SendTaken` → KartNetSession EvBubble).
public class RepairBubbles : MonoBehaviour
{
    public const float Repair = 0.3f;          // tyre life given back (30% of a set)
    public const float Radius = 2.4f;

    static RepairBubbles instance;

    class Bubble
    {
        public Transform root, ball;
        public int lap;                        // leader's lap (1-based, as on the HUD) it shows up on
        public Vector3 pos;
        public bool taken;
    }

    readonly List<Bubble> bubbles = new List<Bubble>();
    int trackSeed;

    /// Online: (medkit index, kart that took it) – the session broadcasts it.
    public static event Action<int, VehicleController> SendTaken;

    /// Medkits in a race of `laps` laps: 1 for up to 4 laps, then one more every 2 laps.
    public static int CountFor(int laps) => Mathf.Max(1, (laps - 1) / 2);

    /// Called at every race start (RaceManager.BeginRace / ResumeRace).
    public static void Reset()
    {
        if (instance == null) instance = new GameObject("RepairBubbles").AddComponent<RepairBubbles>();
        instance.Build();
    }

    void Build()
    {
        foreach (var b in bubbles) if (b.root != null) Destroy(b.root.gameObject);
        bubbles.Clear();
        var path = AIWaypointPath.Get();
        var rm = RaceManager.Instance;
        if (path == null || rm == null || PitLane.Current == null) return;          // only where tyres matter
        trackSeed = TrackSelector.Current * 7919 + Mathf.RoundToInt(path.TotalLength);
        int laps = Mathf.Max(1, rm.totalLaps), count = CountFor(laps);
        for (int i = 0; i < count; i++)
        {
            var b = Make(i);
            // Spread over the race (never on the first lap)
            b.lap = Mathf.Clamp(1 + Mathf.FloorToInt((i + 1) * laps / (float)(count + 1)), 2, Mathf.Max(2, laps));   // 3 laps: lap 2; 5 laps: laps 2 and 4
            b.pos = Spot(i, path);
            b.root.position = b.pos;
            b.root.gameObject.SetActive(false);
            bubbles.Add(b);
        }
    }

    Bubble Make(int i)
    {
        var b = new Bubble();
        b.root = new GameObject("RepairBubble " + i).transform;
        b.root.SetParent(transform, false);

        var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(ball.GetComponent<Collider>());
        ball.transform.SetParent(b.root, false);
        ball.transform.localScale = Vector3.one * 1.9f;
        var shell = new Material(VFXLib.Additive("circle_05")) { mainTexture = VFXLib.Soft() };
        shell.SetColor("_BaseColor", new Color(0.25f, 0.85f, 1f, 0.55f));
        var r = ball.GetComponent<Renderer>();
        r.sharedMaterial = shell;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        b.ball = ball.transform;

        // Green medical cross inside
        var crossMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        crossMat.SetColor("_BaseColor", new Color(0.25f, 1f, 0.45f));
        foreach (var s in new[] { new Vector3(0.75f, 0.24f, 0.24f), new Vector3(0.24f, 0.75f, 0.24f) })
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(b.ball, false);
            bar.transform.localScale = s / 1.9f;
            var br = bar.GetComponent<Renderer>();
            br.sharedMaterial = crossMat;
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        var glow = VFXLib.System("Glow", b.root, Vector3.zero, VFXLib.Additive("circle_05"), false, 10);
        var m = glow.main; m.startLifetime = 0.5f; m.startSpeed = 0f; m.startSize = 3.4f; m.startColor = new Color(0.2f, 0.9f, 1f, 0.35f);
        var em = glow.emission; em.rateOverTime = 6f;
        return b;
    }

    /// Same place on every machine: a function of the circuit and the medkit index only.
    Vector3 Spot(int bubble, AIWaypointPath path)
    {
        var rng = new System.Random(trackSeed * 31 + bubble * 1013);
        float L = path.TotalLength;
        var rm = RaceManager.Instance;
        float start = rm != null ? rm.FinishLineDistance : 0f;
        float half = Mathf.Max(2f, TrackSelector.RoadHalfWidth - 3f);
        for (int tries = 0; tries < 12; tries++)
        {
            float d = start + Mathf.Lerp(0.25f, 0.85f, (float)rng.NextDouble()) * L;     // away from the start / pit straight
            if (InHole(d % L)) continue;
            Vector3 p = path.GetPointAtDistance(d);
            Vector3 t = path.GetTangentAtDistance(d);
            Vector3 right = Vector3.Cross(Vector3.up, new Vector3(t.x, 0f, t.z).normalized);
            p += right * Mathf.Lerp(-half, half, (float)rng.NextDouble());
            if (Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 30f, ~(1 << 6), QueryTriggerInteraction.Ignore)) p = hit.point;
            return p + Vector3.up * 1.3f;
        }
        return path.GetPointAtDistance(start + L * 0.5f) + Vector3.up * 1.3f;
    }

    static bool InHole(float d)
    {
        if (KartRescue.Holes == null) return false;
        foreach (var h in KartRescue.Holes) if (d > h.x - 30f && d < h.y + 30f) return true;
        return false;
    }

    /// The medkit on the track right now, if any (CPUs with worn tyres steer towards it).
    public static bool LiveSpot(out Vector3 pos)
    {
        pos = Vector3.zero;
        if (instance == null) return false;
        foreach (var b in instance.bubbles)
            if (!b.taken && b.root != null && b.root.gameObject.activeSelf) { pos = b.pos; return true; }
        return false;
    }

    static int LeaderLap(RaceManager rm)
    {
        var list = rm.Standings;
        if (list == null || list.Count == 0) return 0;
        var lt = rm.GetLap(list[0]);
        return lt != null ? lt.currentLap : 0;
    }

    void Update()
    {
        var rm = RaceManager.Instance;
        bool racing = rm != null && rm.state == RaceState.Racing;
        int leaderLap = racing ? LeaderLap(rm) + 1 : 0;     // LapTracker.currentLap is 0-based
        for (int i = 0; i < bubbles.Count; i++)
        {
            var b = bubbles[i];
            if (b.root == null) continue;
            bool show = racing && !b.taken && leaderLap >= b.lap;
            if (b.root.gameObject.activeSelf != show)
            {
                b.root.gameObject.SetActive(show);
                if (show) b.root.localScale = Vector3.zero;
            }
            if (!show) continue;
            float bob = Mathf.Sin(Time.time * 2.2f + i) * 0.25f;
            b.root.position = b.pos + Vector3.up * bob;
            b.root.localScale = Vector3.Lerp(b.root.localScale, Vector3.one, 1f - Mathf.Exp(-6f * Time.deltaTime));
            b.ball.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);

            // First come, first served: each machine checks the karts it simulates (its humans, the host's CPUs)
            foreach (var k in VehicleController.All)
            {
                if (k == null || k.sphere == null) continue;
                var id = KartIdentity.For(k);
                if (!id.isLocal || id.disconnected || RelayRace.IsBenched(k)) continue;
                if ((k.sphere.position - b.root.position).sqrMagnitude > Radius * Radius) continue;
                Take(k, i);
                SendTaken?.Invoke(i, k);
                break;
            }
        }
    }

    void Take(VehicleController k, int index)
    {
        var b = bubbles[index];
        if (b.taken) return;
        b.taken = true;
        Debug.Log($"[Medkit] {index + 1}/{bubbles.Count} taken by {KartIdentity.For(k).displayName} (shown from lap {b.lap})");
        KartVFX.WorldBurst(b.root.position, 24, true, 4f);
        b.root.gameObject.SetActive(false);
        var id = KartIdentity.For(k);
        if (id.isLocal)
        {
            float before = k.tireWear;
            k.tireWear = Mathf.Max(0f, k.tireWear - Repair);
            if (id.IsLocalHuman)
            {
                Sfx.Play("ItemGet", 0.7f);
                int gained = Mathf.RoundToInt((before - k.tireWear) * 100f);
                foreach (var hud in FindObjectsByType<RaceHUD>())
                    if (hud.vehicle == k) hud.ShowBanner(gained > 0 ? $"TYRE REPAIR  +{gained}%" : "TYRES ALREADY FRESH", new Color(0.3f, 1f, 0.6f), 1.3f);
            }
        }
        // The other local players see who got it
        foreach (var hud in FindObjectsByType<RaceHUD>())
            if (hud.vehicle != null && hud.vehicle != k)
                hud.ShowBanner($"{id.displayName.ToUpper()} GOT THE MEDKIT", new Color(0.3f, 1f, 0.6f, 0.85f), 1.1f);
    }

    /// Online: another machine's kart took medkit `index`.
    public static void RemoteTaken(int index, VehicleController k)
    {
        if (instance == null || index < 0 || index >= instance.bubbles.Count || k == null) return;
        instance.Take(k, index);
    }
}
