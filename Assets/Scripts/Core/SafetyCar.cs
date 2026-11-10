using System;
using System.Collections.Generic;
using UnityEngine;

/// VIRTUAL SAFETY CAR (F1 style). After a pile-up (several crashes / drone rescues within a few
/// seconds) or once in a while in the middle of a long race, the race goes yellow: every kart is
/// limited to LimitKmh for ~20 s. The pit lane limiter is HIGHER than the VSC limit, so a stop
/// under VSC costs far less time than a normal one: box now (cheap stop) or stay out (track position)?
///
/// Host / offline decide; online the start and end travel as EvVsc (KartNetSession).
public class SafetyCar : MonoBehaviour
{
    public static SafetyCar Instance { get; private set; }
    public static bool Enabled = true;

    public const float LimitKmh = 58f;
    public const int MinLaps = 5;              // short sprints never go yellow
    public const int MaxPerRace = 2;
    const float IncidentWindow = 9f;
    const int IncidentsToDeploy = 3;

    public static bool Active => Instance != null && Instance.active;
    public static float TimeLeft => Instance != null && Instance.active ? Instance.timeLeft : 0f;
    /// Seconds since the last VSC ended (large when none this race).
    public static float SinceEnd => Instance != null ? Time.time - Instance.endedAt : 999f;
    public static int Deployments => Instance != null ? Instance.count : 0;

    /// Host → network: (on, seconds).
    public static event Action<bool, float> Send;
    public static event Action<bool> OnChanged;

    bool active;
    float timeLeft, endedAt = -999f, plannedAt = -1f, nextAllowed;
    int count;
    bool endingWarned;
    readonly Queue<float> incidents = new Queue<float>();
    RaceManager hooked;
    readonly HashSet<VehicleController> watched = new HashSet<VehicleController>();

    public static SafetyCar Ensure()
    {
        if (Instance != null) return Instance;
        return new GameObject("SafetyCar").AddComponent<SafetyCar>();
    }

    void Awake() { Instance = this; KartRescue.OnRescue += Incident; }
    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        KartRescue.OnRescue -= Incident;
        if (hooked != null) hooked.OnRaceStarted -= ResetRace;
        foreach (var k in watched) if (k != null) k.OnCrash -= CrashIncident;
    }

    /// Called when a race is built (every machine).
    public void ResetSession()
    {
        var rm = RaceManager.Instance;
        if (rm != null && hooked != rm)
        {
            if (hooked != null) hooked.OnRaceStarted -= ResetRace;
            rm.OnRaceStarted += ResetRace;
            hooked = rm;
        }
        ResetRace();
    }

    void ResetRace()
    {
        SetActive(false, 0f, false);
        endedAt = -999f; count = 0; incidents.Clear(); endingWarned = false;
        var rm = RaceManager.Instance;
        // Long races: one planned VSC somewhere between 30% and 75% of the race, 45% of the time
        plannedAt = -1f;
        if (rm != null && rm.totalLaps >= MinLaps && UnityEngine.Random.value < 0.45f)
            plannedAt = UnityEngine.Random.Range(0.3f, 0.75f);
        nextAllowed = 0f;
        foreach (var k in watched) if (k != null) k.OnCrash -= CrashIncident;
        watched.Clear();
        if (rm != null && rm.karts != null)
            foreach (var k in rm.karts) if (k != null && watched.Add(k)) k.OnCrash += CrashIncident;
    }

    void CrashIncident() => Incident(null);
    void Incident(VehicleController k) { if (RaceManager.Instance != null && RaceManager.Instance.state == RaceState.Racing) incidents.Enqueue(Time.time); }

    static bool Authority
    {
        get { var s = KartNetSession.Instance; return s == null || !s.IsActive || s.IsHost; }
    }

    void Update()
    {
        var rm = RaceManager.Instance;
        if (rm == null) return;
        if (rm.state != RaceState.Racing) { if (active) SetActive(false, 0f, false); return; }

        if (active)
        {
            timeLeft -= Time.deltaTime;
            if (!endingWarned && timeLeft < 4f)
            {
                endingWarned = true;
                Banner("VSC ENDING  -  GET READY", new Color(1f, 0.85f, 0.2f), 2.6f);
            }
            if (timeLeft <= 0f && Authority) End();
            return;
        }

        while (incidents.Count > 0 && Time.time - incidents.Peek() > IncidentWindow) incidents.Dequeue();
        if (!Enabled || !Authority || PitLane.Current == null || rm.totalLaps < MinLaps || count >= MaxPerRace) return;
        if (Time.time < nextAllowed) return;
        float progress = LeaderProgress(rm);
        if (progress < 0.12f || progress > 0.88f) return;               // never at the start or the finish
        bool pileUp = incidents.Count >= IncidentsToDeploy;
        bool planned = plannedAt > 0f && progress >= plannedAt;
        if (!pileUp && !planned) return;
        if (planned) plannedAt = -1f;
        incidents.Clear();
        Deploy(UnityEngine.Random.Range(17f, 24f), pileUp ? "INCIDENT ON TRACK" : "DEBRIS ON TRACK");
    }

    static float LeaderProgress(RaceManager rm)
    {
        if (rm.Standings.Count == 0) return 0f;
        var lt = rm.GetLap(rm.Standings[0]);
        if (lt == null) return 0f;
        var path = AIWaypointPath.Get();
        float into = path != null ? Mathf.Repeat(lt.DistanceAlongPath - rm.FinishLineDistance, path.TotalLength) / Mathf.Max(1f, path.TotalLength) : 0f;
        return (lt.currentLap + into) / Mathf.Max(1, rm.totalLaps);
    }

    void Deploy(float seconds, string why)
    {
        SetActive(true, seconds, true, why);
        Send?.Invoke(true, seconds);
    }

    void End()
    {
        SetActive(false, 0f, true);
        Send?.Invoke(false, 0f);
    }

    /// Received from the host.
    public void Remote(bool on, float seconds) => SetActive(on, seconds, true);

    void SetActive(bool on, float seconds, bool announce, string why = "")
    {
        if (on)
        {
            bool was = active;
            active = true; timeLeft = seconds; endingWarned = false;
            if (was) return;
            count++;
            if (!announce) return;
            Banner("VIRTUAL SAFETY CAR" + (why != "" ? $"\n<size=55%>{why}  -  MAX {LimitKmh:0} KM/H</size>" : ""), new Color(1f, 0.82f, 0.1f), 3.2f);
            Sfx.Play("Hit", 0.35f);
            if (TeamRadio.Instance != null)
                TeamRadio.Instance.Engineer($"VSC! PIT LANE IS FASTER THAN THE TRACK NOW: CHEAP STOP. BOX, OR KEEP TRACK POSITION?", new Color(1f, 0.82f, 0.1f), true);
            OnChanged?.Invoke(true);
            return;
        }
        if (!active) return;
        active = false; timeLeft = 0f;
        endedAt = Time.time;
        nextAllowed = Time.time + 60f;
        if (announce)
        {
            Banner("GREEN FLAG  -  RACE ON!", new Color(0.3f, 1f, 0.45f), 2.2f);
            Sfx.Play("BoostPad", 0.5f);
        }
        OnChanged?.Invoke(false);
    }

    static void Banner(string text, Color c, float t)
    {
        foreach (var hud in FindObjectsByType<RaceHUD>()) hud.ShowBanner(text, c, t);
    }
}
