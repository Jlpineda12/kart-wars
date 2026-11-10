using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using DG.Tweening;

public enum RaceState { Waiting, Countdown, Racing, Finished, Qualifying }

/// Race flow: grid, countdown (with rocket-start window), live standings,
/// finish order, autopilot after the line and restart.
public class RaceManager : MonoBehaviour
{
    public static RaceManager Instance;

    [Header("Configuración")]
    public int totalLaps = 3;
    public float countdownDelay = 1f;

    [Header("Karts en carrera")]
    public VehicleController[] karts;

    [Header("UI")]
    public TMP_Text countdownText;

    [Header("Audio (opcional)")]
    public AudioClip beepClip;
    public AudioClip goClip;

    [HideInInspector] public RaceState state = RaceState.Waiting;
    [HideInInspector] public bool autoStart = true;

    public event Action<int>  OnCountdown;           // 3, 2, 1, 0 (= GO)
    public event Action       OnRaceStarted;
    public event Action<VehicleController> OnKartFinished;
    public event Action       OnRaceFinished;        // every human crossed the line

    public float RaceClock => state == RaceState.Racing || state == RaceState.Finished ? Time.time - raceStartTime : 0f;
    public float FinishLineDistance { get; private set; }
    public int   KartCount => karts != null ? karts.Length : 0;
    public float GoTime { get; private set; }
    public IReadOnlyList<VehicleController> Standings => standings;
    public IReadOnlyList<VehicleController> FinishOrder => finishOrder;

    readonly List<VehicleController> standings   = new List<VehicleController>();
    readonly List<VehicleController> finishOrder = new List<VehicleController>();
    /// Online: the host's final classification (every machine shows the same results).
    readonly List<VehicleController> classification = new List<VehicleController>();
    public bool HasClassification => classification.Count > 0;
    readonly Dictionary<VehicleController, LapTracker> laps = new Dictionary<VehicleController, LapTracker>();
    AudioSource audioSource;
    float raceStartTime;
    Coroutine countdownRoutine;
    bool finishAnnounced;

    void Awake()
    {
        Instance = this;
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
    }

    void Start()
    {
        RefreshKarts();
        foreach (var kart in karts) if (kart != null) kart.inputLocked = true;
        ComputeFinishLine();
        ItemBoxSpawner.EnsureItemBoxes();

        if (countdownText != null) countdownText.text = "";
        StartLightsUI.Create(this);

        // The mode menu (KartGameModeManager) starts the race itself
        if (autoStart && KartGameModeManager.Instance == null)
            BeginRace();
    }

    /// Called by TrackSelector after switching circuits.
    public void OnTrackChanged()
    {
        ComputeFinishLine();
        ItemBoxSpawner.Rebuild();
    }

    // ── Setup ──────────────────────────────────────────────────
    public void RefreshKarts()
    {
        var list = new List<VehicleController>();
        foreach (var v in VehicleController.All) if (v != null && v.isActiveAndEnabled) list.Add(v);
        if (list.Count == 0 && karts != null) list.AddRange(karts);
        karts = list.ToArray();

        laps.Clear();
        foreach (var k in karts)
        {
            if (k == null || k.sphere == null) continue;
            var lt = k.sphere.GetComponent<LapTracker>();
            if (lt == null) lt = k.sphere.gameObject.AddComponent<LapTracker>();
            laps[k] = lt;
        }
    }

    void ComputeFinishLine()
    {
        var path = AIWaypointPath.Get();
        var cpm  = CheckpointManager.Instance;
        if (path == null || path.Count < 2) return;
        Vector3 line = (cpm != null && cpm.checkpoints != null && cpm.checkpoints.Length > 0)
            ? cpm.checkpoints[cpm.checkpoints.Length - 1].transform.position
            : path.GetPointAtDistance(0f);
        int hint = -1;
        FinishLineDistance = path.Project(line, ref hint, out _, out _);
    }

    /// Grid slot i (0 = pole). Two columns, rows spaced along the racing line,
    /// in front of the finish line so a full lap is driven.
    public void GetGridSlot(int i, out Vector3 spherePos, out Quaternion rotation)
    {
        var path = AIWaypointPath.Get();
        if (path == null || path.Count < 2)
        {
            spherePos = Vector3.up * (1f + i * 0.01f) + Vector3.right * i * 3f;
            rotation = Quaternion.identity;
            return;
        }
        if (FinishLineDistance == 0f) ComputeFinishLine();

        int row = i / 2, col = i % 2;
        float d = FinishLineDistance + 18f - row * 4.6f - col * 1.2f;
        Vector3 centre  = path.GetPointAtDistance(d);
        Vector3 tangent = path.GetTangentAtDistance(d);
        Vector3 right   = Vector3.Cross(Vector3.up, tangent).normalized;
        Vector3 p = centre + right * (col == 0 ? -2.3f : 2.3f);

        if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, ~(1 << 6), QueryTriggerInteraction.Ignore))
            p = hit.point;
        spherePos = p + Vector3.up * 0.9f;
        rotation  = Quaternion.LookRotation(tangent, Vector3.up);
    }

    public LapTracker GetLap(VehicleController kart)
    {
        if (kart == null) return null;
        if (!laps.TryGetValue(kart, out var lt) || lt == null)
        {
            lt = kart.sphere != null ? kart.sphere.GetComponent<LapTracker>() : null;
            if (lt != null) laps[kart] = lt;
        }
        return lt;
    }

    // ── Race flow ──────────────────────────────────────────────
    /// Resets lap state and runs the countdown. Karts should already be on the grid.
    public void BeginRace()
    {
        RefreshKarts();
        if (countdownRoutine != null) StopCoroutine(countdownRoutine);
        finishOrder.Clear();
        classification.Clear();
        finishAnnounced = false;
        RaceTiming.Ensure(this).ResetRace();
        Rivalry.Ensure().ResetRace();
        foreach (var k in karts)
        {
            if (k == null) continue;
            k.inputLocked = true;
            GetLap(k)?.ResetRace();
            SetAutopilot(k, false);
            KartRescue.For(k).Cancel();
            k.FitTyres(k.startTyre);
            k.drsBoost = 1f;
            KartMomentum.For(k).ResetRace();
            k.crashesHazard = k.crashesWall = 0;
            PitStop.For(k).ResetPit();
            var holder = k.GetComponent<KartItemHolder>();
            if (holder != null) holder.ClearItem();
        }
        PitLane.DecorateBoxes();
        RepairBubbles.Reset();
        Weather.ForRace();
        countdownRoutine = StartCoroutine(CountdownRoutine());
    }

    /// Ends the race without results (back to the menu): stops the countdown,
    /// locks every kart and clears items, projectiles and bananas.
    public void StopRace()
    {
        if (QualifyingSession.Instance != null && QualifyingSession.Instance.Active) QualifyingSession.Instance.End();
        if (RelayRace.Instance != null) RelayRace.Instance.StopRelay();
        if (countdownRoutine != null) StopCoroutine(countdownRoutine);
        countdownRoutine = null;
        state = RaceState.Waiting;
        finishOrder.Clear();
        classification.Clear();
        finishAnnounced = false;
        if (countdownText != null) { countdownText.DOKill(); countdownText.text = ""; }
        var lights = FindAnyObjectByType<StartLightsUI>();
        if (lights != null) lights.Retract();
        RefreshKarts();
        foreach (var k in karts)
        {
            if (k == null) continue;
            k.inputLocked = true;
            SetAutopilot(k, false);
            PitStop.For(k).ResetPit();
            KartRescue.For(k).Cancel();
            k.drsBoost = 1f;
            var holder = k.GetComponent<KartItemHolder>();
            if (holder != null) holder.ClearItem();
        }
        RaceTiming.Ensure(this).ResetRace();
        foreach (var p in new List<Projectile>(Weapons.Active.Values)) if (p != null) Destroy(p.gameObject);
        Weapons.Active.Clear();
        foreach (var b in new List<BananaPeel>(BananaPeel.Active.Values)) if (b != null) Destroy(b.gameObject);
        BananaPeel.Active.Clear();
    }

    /// Starts the next race: qualifying first (when enabled and a human races),
    /// then the grid in qualifying order. `order` is the grid when qualifying is off.
    public void RestartRace(Comparison<VehicleController> order = null)
    {
        if (TrackIntro.Play(() => RestartRace(order))) return;      // course intro first (UI/TrackIntro.cs)
        RefreshKarts();
        Weather.ForRace();                 // qualifying already runs in the race's weather
        RelayRace.Ensure(this).SetupRace(karts);       // relay: starters on track, team-mates on the pit wall
        bool anyHuman = false;
        var onTrack = new List<VehicleController>();
        foreach (var k in karts)
        {
            if (k == null || RelayRace.IsBenched(k)) continue;
            onTrack.Add(k);
            if (KartIdentity.For(k).isHuman) anyHuman = true;
        }
        if (QualifyingSession.Enabled && anyHuman)
        {
            QualifyingSession.Ensure(this).Begin(onTrack, grid =>
                RestartRaceDirect((a, b) => Rank(grid, a).CompareTo(Rank(grid, b))));
            return;
        }
        RestartRaceDirect(order);
    }

    static int Rank(List<VehicleController> grid, VehicleController k) { int i = grid.IndexOf(k); return i < 0 ? 999 : i; }

    /// Qualifying started: no countdown, no lap counting, karts free to drive their lap.
    public void EnterQualifying()
    {
        if (countdownRoutine != null) StopCoroutine(countdownRoutine);
        countdownRoutine = null;
        finishOrder.Clear();
        classification.Clear();
        finishAnnounced = false;
        foreach (var k in karts)
        {
            if (k == null) continue;
            GetLap(k)?.ResetRace();
            SetAutopilot(k, false);     // the CPU took over after the last finish line: give the kart back
            k.throttleHeld = k.brakeHeld = k.driftHeld = false;
        }
        state = RaceState.Qualifying;
    }

    /// Starting position of every kart in the current race (1 = pole), for the results deltas.
    public readonly Dictionary<VehicleController, int> GridPosition = new Dictionary<VehicleController, int>();

    /// Puts every kart back on its grid slot and restarts (no qualifying).
    public void RestartRaceDirect(Comparison<VehicleController> order = null)
    {
        RefreshKarts();
        var ordered = new List<VehicleController>();
        foreach (var k in karts) if (k != null && !RelayRace.IsBenched(k)) ordered.Add(k);
        ordered.Sort(order ?? ((a, b) => GridOrder(a).CompareTo(GridOrder(b))));
        GridPosition.Clear();
        for (int i = 0; i < ordered.Count; i++) GridPosition[ordered[i]] = i + 1;
        for (int i = 0; i < ordered.Count; i++)
        {
            GetGridSlot(i, out var pos, out var rot);
            if (KartIdentity.For(ordered[i]).isLocal) ordered[i].PlaceAt(pos, rot);
        }
        foreach (var cam in FindObjectsByType<KartCamera>()) cam.Snap();
        BeginRace();
    }

    static int GridOrder(VehicleController v)
    {
        var id = KartIdentity.For(v);
        // CPUs at the front, humans at the back (classic Mario Kart grid)
        if (id.netSlot >= 0) return id.netSlot;
        return id.isHuman ? 100 + Mathf.Max(0, id.localPlayerIndex) : KartIdentityIndex(id);
    }
    static int KartIdentityIndex(KartIdentity id) => KartIdentity.All.IndexOf(id);

    IEnumerator CountdownRoutine()
    {
        state = RaceState.Countdown;
        GoTime = Time.time + 1f + countdownDelay * 3f;
        StyleCountdown();
        yield return new WaitForSeconds(1f);

        Color[] colors = { new Color(1f, 0.85f, 0.2f), new Color(1f, 0.55f, 0.15f), new Color(1f, 0.25f, 0.2f) };
        for (int i = 3; i > 0; i--)
        {
            ShowCountdown(i.ToString(), colors[i - 1], 1.6f);
            if (beepClip != null) audioSource.PlayOneShot(beepClip);
            OnCountdown?.Invoke(i);
            yield return new WaitForSeconds(countdownDelay);
        }

        ShowCountdown("GO!", new Color(0.35f, 1f, 0.4f), 2.2f);
        if (goClip != null) audioSource.PlayOneShot(goClip);
        else if (beepClip != null) { audioSource.pitch = 1.5f; audioSource.PlayOneShot(beepClip); audioSource.pitch = 1f; }

        state = RaceState.Racing;
        raceStartTime = Time.time;
        foreach (var kart in karts)
        {
            if (kart == null || RelayRace.IsBenched(kart)) continue;
            kart.inputLocked = false;
            kart.OnRaceGo(GoTime);
        }
        OnCountdown?.Invoke(0);
        OnRaceStarted?.Invoke();

        yield return new WaitForSeconds(1f);
        if (countdownText != null)
            countdownText.DOFade(0f, 0.3f).OnComplete(() => { countdownText.text = ""; countdownText.alpha = 1f; });
    }

    void StyleCountdown()
    {
        if (countdownText == null) return;
        countdownText.fontSize = Mathf.Max(countdownText.fontSize, 140f);
        countdownText.fontStyle = FontStyles.Bold | FontStyles.Italic;
        countdownText.alignment = TextAlignmentOptions.Center;
        countdownText.textWrappingMode = TextWrappingModes.NoWrap;
        countdownText.outlineWidth = 0.25f;
        countdownText.outlineColor = new Color32(20, 20, 40, 255);
        var rt = countdownText.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(800f, 300f);
    }

    void ShowCountdown(string text, Color color, float punch)
    {
        if (countdownText == null) return;
        countdownText.text = text;
        countdownText.color = color;
        countdownText.alpha = 1f;
        var t = countdownText.transform;
        t.DOKill();
        t.localScale = Vector3.one * punch;
        t.DOScale(1f, 0.35f).SetEase(Ease.OutBack);
    }

    void Update()
    {
        if (karts == null || karts.Length == 0) return;
        if (state != RaceState.Racing && state != RaceState.Finished && state != RaceState.Countdown) return;

        // Live standings: finishers by finish order, then by progress
        standings.Clear();
        if (classification.Count > 0)
        {
            standings.AddRange(classification);
            foreach (var k in karts) if (k != null && !standings.Contains(k) && !RelayRace.IsBenched(k)) standings.Add(k);
            return;
        }
        standings.AddRange(finishOrder);
        var rest = new List<VehicleController>();
        foreach (var k in karts) if (k != null && !finishOrder.Contains(k) && !RelayRace.IsBenched(k)) rest.Add(k);
        rest.Sort((a, b) => Score(b).CompareTo(Score(a)));
        standings.AddRange(rest);

        if (state == RaceState.Racing && !finishAnnounced && AllHumansFinished())
        {
            finishAnnounced = true;
            StartCoroutine(FinishAfterDelay());
        }
    }

    float Score(VehicleController k)
    {
        var lt = GetLap(k);
        return lt != null ? lt.GetRaceProgressScore() : 0f;
    }

    bool AllHumansFinished()
    {
        bool anyHuman = false;
        foreach (var k in karts)
        {
            if (k == null) continue;
            var id = KartIdentity.For(k);
            if (!id.isHuman || id.disconnected) continue;      // a dropped online player never blocks the finish
            anyHuman = true;
            var lt = GetLap(RelayRace.OnTrack(k));     // relay: the team's car
            if (lt == null || !lt.finished) return false;
        }
        if (anyHuman) return !Constructors.HoldFinish(this);     // constructors: wait for the team-mates
        // CPU-only demo race: end when everyone finished
        foreach (var k in karts) { if (RelayRace.IsBenched(k)) continue; var lt = GetLap(k); if (lt != null && !lt.finished) return false; }
        return true;
    }

    IEnumerator FinishAfterDelay()
    {
        yield return new WaitForSeconds(2.5f);
        state = RaceState.Finished;
        OnRaceFinished?.Invoke();
    }

    public void NotifyFinished(LapTracker lt)
    {
        var kart = lt.Vehicle;
        if (kart == null || finishOrder.Contains(kart)) return;
        // Ordered by finish time, not by arrival: online, a remote finish can arrive a few
        // packets after a local one that was actually slower (same order on every machine).
        int at = finishOrder.Count;
        while (at > 0 && GetLap(finishOrder[at - 1]) is LapTracker prev && prev.finishTime > lt.finishTime) at--;
        finishOrder.Insert(at, kart);
        for (int i = 0; i < finishOrder.Count; i++) { var f = GetLap(finishOrder[i]); if (f != null) f.finishPosition = i + 1; }

        var id = KartIdentity.For(kart);
        if (id.IsLocalHuman)
        {
            SetAutopilot(kart, true);   // CPU drives after the line, like Mario Kart
            KartVFX.WorldBurst(kart.transform.position + Vector3.up * 2f, 120, true, 9f);
        }
        OnKartFinished?.Invoke(kart);
    }

    /// Online guests: adopt the host's final order (and its fastest lap).
    public void ApplyClassification(List<VehicleController> order, VehicleController fastest, float fastestTime)
    {
        classification.Clear();
        foreach (var k in order) if (k != null && !classification.Contains(k)) classification.Add(k);
        for (int i = 0; i < classification.Count; i++)
        {
            var lt = GetLap(classification[i]);
            if (lt != null && lt.finished) lt.finishPosition = i + 1;
        }
        if (fastest != null) RaceTiming.Ensure(this).SetFastest(fastest, fastestTime);
        Update();
    }

    /// Online rejoin: straight into a race that is already running (no grid, no countdown).
    public void ResumeRace(float clock)
    {
        RefreshKarts();
        if (countdownRoutine != null) StopCoroutine(countdownRoutine);
        countdownRoutine = null;
        finishOrder.Clear();
        classification.Clear();
        finishAnnounced = false;
        RaceTiming.Ensure(this).ResetRace();
        Rivalry.Ensure().ResetRace();
        foreach (var k in karts)
        {
            if (k == null) continue;
            GetLap(k)?.ResetRace();
            KartRescue.For(k).Cancel();
            k.drsBoost = 1f;
            KartMomentum.For(k).ResetRace();
            PitStop.For(k).ResetPit();
            var holder = k.GetComponent<KartItemHolder>();
            if (holder != null) holder.ClearItem();
            k.inputLocked = RelayRace.IsBenched(k);
        }
        PitLane.DecorateBoxes();
        RepairBubbles.Reset();
        Weather.ForRace();
        raceStartTime = Time.time - clock;
        GoTime = raceStartTime;
        state = RaceState.Racing;
        if (countdownText != null) countdownText.text = "";
        var lights = FindAnyObjectByType<StartLightsUI>();
        if (lights != null) lights.Retract();
        OnRaceStarted?.Invoke();
    }

    void SetAutopilot(VehicleController kart, bool on)
    {
        var id = KartIdentity.For(kart);
        if (!id.isHuman || !id.isLocal) return;
        if (!on && KartGameModeManager.AutopilotHumans) return;   // soak-test mode keeps the CPU driving
        var input = kart.GetComponent<KartInputHandler>();
        var ai = kart.GetComponent<KartAIInput>();
        if (on && ai == null) { ai = kart.gameObject.AddComponent<KartAIInput>(); ai.difficulty = AIDifficulty.Easy; }
        if (ai != null) ai.enabled = on;
        if (input != null) input.enabled = !on;
        if (!on)
        {
            kart.throttleHeld = kart.brakeHeld = kart.driftHeld = false;
            kart.steerInput = 0f;
        }
    }

    public int GetKartPosition(VehicleController kart)
    {
        kart = RelayRace.OnTrack(kart);
        int i = standings.IndexOf(kart);
        return i >= 0 ? i + 1 : Mathf.Max(1, KartCount);
    }
}
