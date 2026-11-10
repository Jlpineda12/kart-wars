using System;
using System.Collections.Generic;
using UnityEngine;

/// F1-style live timing: real time gaps between karts (from timing loops every
/// few metres), DRS, fastest lap and post-race awards.
///   DRS — less than 1.0 s behind the kart ahead at the detection point (just
///   before the finish line) opens DRS on the start straight: +8% top speed.
///   Fastest lap — announced live; worth +1 Grand Prix point.
public class RaceTiming : MonoBehaviour
{
    public static RaceTiming Instance { get; private set; }

    public const int LoopsPerLap = 40;
    public const float DrsGap = 1.0f, DrsBoost = 1.08f;
    /// DRS is off by default (kept simple: the slipstream already rewards following).
    public static bool DrsEnabled = false;

    public class Stats
    {
        public readonly List<float> loops = new List<float>();   // time at each timing loop
        public int lastLap, overtakes, crashes, hitsTaken, bestPos = 99;
        public bool drsArmed, drsChecked, drsOpen;
        public int lastPosition;
    }

    readonly Dictionary<VehicleController, Stats> stats = new Dictionary<VehicleController, Stats>();
    readonly Dictionary<VehicleController, Action> crashHandlers = new Dictionary<VehicleController, Action>();
    readonly Dictionary<VehicleController, Action> spinHandlers = new Dictionary<VehicleController, Action>();

    public VehicleController FastestKart { get; private set; }
    public float FastestLap { get; private set; }
    public event Action<VehicleController, float> OnFastestLap;
    public event Action<VehicleController> OnDrsOpen;

    public static RaceTiming Ensure(RaceManager rm)
    {
        if (Instance == null) Instance = rm.gameObject.AddComponent<RaceTiming>();
        return Instance;
    }

    void Awake() => Instance = this;

    public Stats Of(VehicleController k)
    {
        if (k == null) return null;
        if (!stats.TryGetValue(k, out var s))
        {
            s = new Stats();
            stats[k] = s;
            Action crash = () => s.crashes++;
            Action spin = () => s.hitsTaken++;
            k.OnCrash += crash; k.OnSpinOut += spin;
            crashHandlers[k] = crash; spinHandlers[k] = spin;
        }
        return s;
    }

    /// Relay driver change: the incoming kart inherits the team's timing history.
    public void HandOver(VehicleController from, VehicleController to)
    {
        if (from == null || to == null) return;
        var a = Of(from); var b = Of(to);
        b.loops.Clear(); b.loops.AddRange(a.loops);
        b.lastLap = a.lastLap; b.lastPosition = a.lastPosition;
    }

    public void ResetRace()
    {
        foreach (var kv in stats)
        {
            if (kv.Key == null) continue;
            if (crashHandlers.TryGetValue(kv.Key, out var c)) kv.Key.OnCrash -= c;
            if (spinHandlers.TryGetValue(kv.Key, out var sp)) kv.Key.OnSpinOut -= sp;
        }
        stats.Clear(); crashHandlers.Clear(); spinHandlers.Clear();
        FastestKart = null;
        FastestLap = 0f;
    }

    void Update()
    {
        var rm = RaceManager.Instance;
        var path = AIWaypointPath.Get();
        if (rm == null || path == null || rm.state != RaceState.Racing) return;
        float L = path.TotalLength, loop = L / LoopsPerLap;
        float zoneEnd = PitLane.Current != null ? PitLane.Current.exit : L * 0.12f;
        var standings = rm.Standings;

        for (int p = 0; p < standings.Count; p++)
        {
            var k = standings[p];
            var lt = rm.GetLap(k);
            if (k == null || lt == null) continue;
            var s = Of(k);

            // Timing loops (crossing times, interpolated if several were passed in one frame)
            float score = lt.GetRaceProgressScore();
            int idx = Mathf.FloorToInt(score / loop);
            while (s.loops.Count <= idx && s.loops.Count < 100 * LoopsPerLap + 1) s.loops.Add(rm.RaceClock);

            // Overtakes (racing only, not in the first seconds of the start chaos)
            int pos = p + 1;
            if (s.lastPosition > 0 && pos < s.lastPosition && rm.RaceClock > 4f && !lt.finished) s.overtakes += s.lastPosition - pos;
            s.lastPosition = pos;

            // Fastest lap
            if (lt.currentLap > s.lastLap)
            {
                s.lastLap = lt.currentLap;
                if (lt.lastLapTime > 1f && (FastestLap <= 0f || lt.lastLapTime < FastestLap))
                {
                    FastestLap = lt.lastLapTime;
                    FastestKart = k;
                    OnFastestLap?.Invoke(k, FastestLap);
                }
            }

            // DRS: detection 60 m before the line, open until the end of the start straight
            float into = Mathf.Repeat(lt.DistanceAlongPath - rm.FinishLineDistance, L);
            if (into > L - 60f && into < L - 40f && !s.drsChecked)
            {
                s.drsChecked = true;
                float gap = p > 0 ? GapTo(k, standings[p - 1]) : float.NaN;
                s.drsArmed = !lt.finished && lt.currentLap >= 0 && p > 0 && !float.IsNaN(gap) && gap <= DrsGap && rm.RaceClock > 15f;
            }
            if (into > 20f && into < L - 80f) s.drsChecked = false;
            if (!DrsEnabled) s.drsArmed = false;
            bool open = s.drsArmed && into < zoneEnd && !lt.finished && !k.pitOverride;
            if (open && !s.drsOpen) OnDrsOpen?.Invoke(k);
            s.drsOpen = open;
            if (!open && into >= zoneEnd && into < L - 80f) s.drsArmed = false;
            k.drsBoost = open ? DrsBoost : 1f;
        }
    }

    /// Online guests: the host's fastest lap is the official one.
    public void SetFastest(VehicleController k, float time)
    {
        if (k == null || time <= 0f) return;
        bool changed = FastestKart != k;
        FastestKart = k; FastestLap = time;
        if (changed) OnFastestLap?.Invoke(k, time);
    }

    /// Seconds a is behind b (negative = ahead). NaN if unknown.
    public float GapTo(VehicleController a, VehicleController b)
    {
        if (a == null || b == null || !stats.TryGetValue(a, out var sa) || !stats.TryGetValue(b, out var sb)) return float.NaN;
        int i = Mathf.Min(sa.loops.Count, sb.loops.Count) - 1;
        if (i < 1) return float.NaN;
        return sa.loops[i] - sb.loops[i];
    }

    /// Whole laps a is behind b (0 if on the same lap).
    public int LapsDown(VehicleController a, VehicleController b)
    {
        if (!stats.TryGetValue(a, out var sa) || !stats.TryGetValue(b, out var sb)) return 0;
        return Mathf.Max(0, (sb.loops.Count - sa.loops.Count) / LoopsPerLap);
    }

    public bool DrsOpen(VehicleController k) => k != null && stats.TryGetValue(k, out var s) && s.drsOpen;
    public bool DrsArmed(VehicleController k) => k != null && stats.TryGetValue(k, out var s) && s.drsArmed;

    public static string FormatGap(float gap) => float.IsNaN(gap) ? "" : (gap > -0.05f ? "+" : "-") + Mathf.Abs(gap).ToString("0.0");

    // ── Awards (shown on the results screen) ───────────────────
    public List<string> Awards(IReadOnlyList<VehicleController> standings)
    {
        var list = new List<string>();
        string Name(VehicleController k) => KartIdentity.For(k).displayName;
        if (FastestKart != null) list.Add($"<color=#C070FF>FASTEST LAP</color>  {Name(FastestKart)}  {UIFactory.FormatTime(FastestLap)}");

        VehicleController Most(Func<Stats, int> f, int min)
        {
            VehicleController best = null; int bestV = min - 1;
            foreach (var k in standings) { if (k == null || !stats.TryGetValue(k, out var s)) continue; int v = f(s); if (v > bestV) { bestV = v; best = k; } }
            return best;
        }
        var ov = Most(s => s.overtakes, 3);
        if (ov != null) list.Add($"<color=#60FF80>OVERTAKE KING</color>  {Name(ov)}  ({Of(ov).overtakes} passes)");
        var cr = Most(s => s.crashes, 2);
        if (cr != null) list.Add($"<color=#FF7050>CRASH TEST DUMMY</color>  {Name(cr)}  ({Of(cr).crashes} crashes)");
        var ht = Most(s => s.hitsTaken - s.crashes, 3);
        if (ht != null) list.Add($"<color=#FFD030>MOST WANTED</color>  {Name(ht)}  ({Of(ht).hitsTaken - Of(ht).crashes} hits taken)");
        return list;
    }
}
