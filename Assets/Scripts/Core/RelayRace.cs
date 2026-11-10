using System.Collections.Generic;
using UnityEngine;

/// Relay format (Teams.IsRelay): two drivers per team share one race. Only one is
/// on track; the other is "on the pit wall" (kart parked out of sight, camera and
/// HUD follow the team-mate). A pit stop is a driver change: the outgoing driver
/// picks the tyres, the incoming one leaves the box with the team's laps.
/// Max stint = 60% of the race, so every team changes at least once.
/// Online: the outgoing kart's owner decides the swap and broadcasts it
/// (KartNetSession.SendRelaySwap); the incoming kart's owner launches it.
[DefaultExecutionOrder(-45)]
public class RelayRace : MonoBehaviour
{
    public static RelayRace Instance { get; private set; }
    public static bool Active => Instance != null && Instance.running;

    /// Sent to the network layer: (outgoing, incoming, compound, lap, next checkpoint, lap time, best lap).
    public static System.Action<VehicleController, VehicleController, TyreCompound, int, int, float, float> SendSwap;

    public const float SwapExtraSeconds = 2.5f;     // a driver change takes longer than a tyre stop

    public static int MaxStintFor(int laps) => Mathf.Max(1, Mathf.CeilToInt(laps * 0.6f));
    public int MaxStint => MaxStintFor(RaceManager.Instance != null ? RaceManager.Instance.totalLaps : 3);

    class Parked
    {
        public readonly List<Renderer> renderers = new List<Renderer>();
        public readonly List<Collider> colliders = new List<Collider>();
        public readonly List<AudioSource> audio = new List<AudioSource>();
        public bool aiWasEnabled, kinematic;
    }

    bool running;
    readonly Dictionary<VehicleController, VehicleController> mate = new Dictionary<VehicleController, VehicleController>();
    readonly Dictionary<VehicleController, Parked> benched = new Dictionary<VehicleController, Parked>();
    readonly Dictionary<int, int> stintStart = new Dictionary<int, int>();      // team → lap the current driver took over
    readonly HashSet<int> warned = new HashSet<int>();
    static readonly HashSet<Transform> hiddenTransforms = new HashSet<Transform>();

    public static RelayRace Ensure(Component host)
    {
        if (Instance != null) return Instance;
        return host.gameObject.AddComponent<RelayRace>();
    }

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; hiddenTransforms.Clear(); }

    // ── Queries ────────────────────────────────────────────────
    public static bool IsBenched(VehicleController k) => Active && k != null && Instance.benched.ContainsKey(k);
    public static bool Hidden(Transform kartTransform) => kartTransform != null && hiddenTransforms.Contains(kartTransform);

    public static VehicleController MateOf(VehicleController k)
    {
        if (Instance == null || k == null) return null;
        return Instance.mate.TryGetValue(k, out var m) ? m : null;
    }

    /// The team's kart that is on track (itself when not benched).
    public static VehicleController OnTrack(VehicleController k)
    {
        if (!IsBenched(k)) return k;
        var m = MateOf(k);
        return m != null ? m : k;
    }

    public int StintLaps(VehicleController k)
    {
        var rm = RaceManager.Instance;
        var lt = rm != null ? rm.GetLap(k) : null;
        int team = KartIdentity.For(k).team;
        return lt == null ? 0 : lt.currentLap - (stintStart.TryGetValue(team, out int s) ? s : 0);
    }

    public int StintLeft(VehicleController k) { var d = OnTrack(k); return Mathf.Max(0, StintLimit(d) - StintLaps(d)); }

    /// Laps the driver on track may do before the driver change.
    public int StintLimit(VehicleController k)
    {
        var rm = RaceManager.Instance;
        int laps = rm != null ? rm.totalLaps : 3;
        var m = MateOf(k);
        bool human = KartIdentity.For(k).isHuman, mateHuman = m != null && KartIdentity.For(m).isHuman;
        if (!human && mateHuman) return Mathf.Max(1, Mathf.RoundToInt(laps * 0.3f));   // CPU team-mate: a short stint, then the car goes back
        if (!human && !mateHuman) return Mathf.Max(1, Mathf.CeilToInt(laps * 0.5f));   // CPU-only teams change halfway
        return MaxStint;
    }

    // ── Race setup ─────────────────────────────────────────────
    /// Called before every race (qualifying included): pairs team-mates, puts the
    /// starter of each team on track and parks the other one.
    public void SetupRace(IList<VehicleController> karts)
    {
        UnbenchAll();
        mate.Clear(); stintStart.Clear(); warned.Clear();
        running = Teams.IsRelay;
        if (!running) return;

        var byTeam = new SortedDictionary<int, List<VehicleController>>();
        foreach (var k in karts)
        {
            if (k == null) continue;
            int t = KartIdentity.For(k).team;
            if (t < 0) continue;
            if (!byTeam.TryGetValue(t, out var l)) byTeam[t] = l = new List<VehicleController>();
            l.Add(k);
        }
        foreach (var kv in byTeam)
        {
            var l = kv.Value;
            // Roster order (net slot / identity order) so every machine picks the same starter
            l.Sort((a, b) => Order(a).CompareTo(Order(b)));
            if (l.Count < 2) continue;
            VehicleController starter = l[0];
            foreach (var k in l) if (KartIdentity.For(k).isHuman) { starter = k; break; }
            var other = starter == l[0] ? l[1] : l[0];
            mate[starter] = other; mate[other] = starter;
            stintStart[kv.Key] = 0;
            Bench(other);
        }
    }

    static int Order(VehicleController k)
    {
        var id = KartIdentity.For(k);
        return id.netSlot >= 0 ? id.netSlot : KartIdentity.All.IndexOf(id) + (id.isHuman ? 1000 : 0);
    }

    public void StopRelay()
    {
        UnbenchAll();
        running = false;
        mate.Clear();
    }

    void UnbenchAll()
    {
        foreach (var k in new List<VehicleController>(benched.Keys)) Unbench(k);
        benched.Clear();
        hiddenTransforms.Clear();
    }

    // ── Bench / unbench ────────────────────────────────────────
    void Bench(VehicleController k)
    {
        if (k == null || benched.ContainsKey(k)) return;
        var p = new Parked();
        var root = k.transform.parent != null ? k.transform.parent : k.transform;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (r.enabled) { p.renderers.Add(r); r.enabled = false; }
        foreach (var c in root.GetComponentsInChildren<Collider>(true)) if (c.enabled) { p.colliders.Add(c); c.enabled = false; }
        foreach (var a in root.GetComponentsInChildren<AudioSource>(true)) if (a.enabled) { p.audio.Add(a); a.enabled = false; }
        var ai = k.GetComponent<KartAIInput>();
        p.aiWasEnabled = ai != null && ai.enabled;
        if (ai != null) ai.enabled = false;
        KartRescue.For(k).Cancel();
        var holder = k.GetComponent<KartItemHolder>();
        if (holder != null) holder.ClearItem();
        k.inputLocked = true;
        k.throttleHeld = k.brakeHeld = k.driftHeld = false;
        k.steerInput = 0f;
        if (k.sphere != null)
        {
            p.kinematic = k.sphere.isKinematic;
            if (KartIdentity.For(k).isLocal)
            {
                k.sphere.isKinematic = true;
                k.PlaceAt(ParkingSpot(k), k.transform.rotation);
            }
        }
        benched[k] = p;
        hiddenTransforms.Add(k.transform);
        FollowMate(k, true);
    }

    void Unbench(VehicleController k)
    {
        if (k == null || !benched.TryGetValue(k, out var p)) return;
        benched.Remove(k);
        hiddenTransforms.Remove(k.transform);
        foreach (var r in p.renderers) if (r != null) r.enabled = true;
        foreach (var c in p.colliders) if (c != null) c.enabled = true;
        foreach (var a in p.audio) if (a != null) a.enabled = true;
        var ai = k.GetComponent<KartAIInput>();
        if (ai != null && p.aiWasEnabled) ai.enabled = true;
        if (k.sphere != null && KartIdentity.For(k).isLocal && k.GetComponent<RemoteKartDriver>() == null) k.sphere.isKinematic = false;
        FollowMate(k, false);
    }

    /// Out of sight under the pit garages (colliders are off, physics frozen).
    static Vector3 ParkingSpot(VehicleController k)
    {
        var lane = PitLane.Current;
        Vector3 p = lane != null ? lane.Point(lane.BoxD, lane.laneOffset + 14f) : k.transform.position;
        return p + Vector3.down * 40f + Vector3.right * (KartIdentity.For(k).team * 3f);
    }

    /// Local human on the pit wall: their camera and HUD follow the team-mate.
    void FollowMate(VehicleController k, bool bench)
    {
        var id = KartIdentity.For(k);
        if (!id.IsLocalHuman) return;
        var m = MateOf(k);
        var show = bench && m != null ? m : k;
        foreach (var cam in FindObjectsByType<KartCamera>())
            if (cam.target == k.transform || (m != null && cam.target == m.transform && cam.Owner == k)) { cam.Owner = k; cam.SetTarget(show.transform); cam.Snap(); }
        foreach (var hud in FindObjectsByType<RaceHUD>())
            if (hud.vehicle == k || hud.HomeKart == k) hud.ShowKart(k, show);
    }

    // ── Driver change ──────────────────────────────────────────
    /// Called by PitStop when the outgoing kart's stop is done. False = no relay swap
    /// (normal tyre stop).
    public bool TrySwap(VehicleController outgoing, TyreCompound compound)
    {
        if (!running || outgoing == null) return false;
        var incoming = MateOf(outgoing);
        if (incoming == null || !benched.ContainsKey(incoming)) return false;
        var lt = RaceManager.Instance != null ? RaceManager.Instance.GetLap(outgoing) : null;
        int lap = lt != null ? lt.currentLap : 0, next = lt != null ? lt.nextCheckpoint : 0;
        float lapTime = lt != null ? lt.currentLapTime : 0f, best = lt != null ? lt.bestLapTime : 0f;
        ApplySwap(outgoing, incoming, compound, lap, next, lapTime, best);
        SendSwap?.Invoke(outgoing, incoming, compound, lap, next, lapTime, best);
        return true;
    }

    /// Runs on every machine (locally, or from the network event).
    public void ApplySwap(VehicleController outgoing, VehicleController incoming, TyreCompound compound, int lap, int next, float lapTime, float best)
    {
        if (!running || outgoing == null || incoming == null) return;
        int team = KartIdentity.For(outgoing).team;
        stintStart[team] = lap;
        warned.Remove(team);

        Unbench(incoming);
        var lt = RaceManager.Instance != null ? RaceManager.Instance.GetLap(incoming) : null;
        if (lt != null) lt.TakeOver(lap, next, lapTime, best);
        if (RaceTiming.Instance != null) RaceTiming.Instance.HandOver(outgoing, incoming);
        if (KartIdentity.For(incoming).isLocal)
        {
            incoming.FitTyres(compound, false);
            incoming.inputLocked = false;
            PitStop.For(incoming).LaunchFromBox();
        }
        Bench(outgoing);

        var inId = KartIdentity.For(incoming);
        if (TeamHasLocalHuman(team)) TeamRadio.Ensure().Engineer($"DRIVER CHANGE: {inId.displayName.ToUpper()} IS ON TRACK", Teams.ColorOf(team), true);
        Sfx.Play("ItemGet", 0.7f);
    }

    bool TeamHasLocalHuman(int team)
    {
        foreach (var k in mate.Keys) if (k != null && KartIdentity.For(k).team == team && KartIdentity.For(k).IsLocalHuman) return true;
        return false;
    }

    /// Pit-wall driver presses PIT: call the team-mate in (local team-mates only).
    public void CallIn(VehicleController benchedKart)
    {
        var m = MateOf(benchedKart);
        if (m == null || !KartIdentity.For(m).isLocal) return;
        var pit = PitStop.For(m);
        if (pit.phase == PitStop.Phase.None) pit.Request(pit.SuggestedCompound());
        TeamRadio.Ensure().Engineer("BOX BOX: DRIVER CHANGE THIS LAP", Teams.ColorOf(KartIdentity.For(m).team), true);
    }

    // ── Stint rules ────────────────────────────────────────────
    void Update()
    {
        var rm = RaceManager.Instance;
        if (!running || rm == null || rm.state != RaceState.Racing) return;
        foreach (var kv in mate)
        {
            var k = kv.Key;
            if (k == null || benched.ContainsKey(k) || !KartIdentity.For(k).isLocal) continue;
            var lt = rm.GetLap(k);
            if (lt == null || lt.finished) continue;
            int team = KartIdentity.For(k).team;
            int stint = StintLaps(k);
            int lapsLeft = rm.totalLaps - lt.currentLap;
            var pit = PitStop.For(k);
            var id = KartIdentity.For(k);

            int limit = StintLimit(k);

            bool mustChange = stint >= limit && lapsLeft > 0;
            if (mustChange && pit.phase == PitStop.Phase.None && !pit.InPitLane)
            {
                pit.Request(pit.SuggestedCompound());
                if (id.isHuman) TeamRadio.Ensure().Engineer("STINT OVER: BOX FOR THE DRIVER CHANGE", Teams.ColorOf(team), true);
            }
            else if (id.isHuman && stint == limit - 1 && !warned.Contains(team) && lapsLeft > 1)
            {
                warned.Add(team);
                TeamRadio.Ensure().Engineer($"LAST LAP OF YOUR STINT: {KartIdentity.For(kv.Value).displayName.ToUpper()} TAKES OVER NEXT", Teams.ColorOf(team), true);
            }
        }
    }
}
