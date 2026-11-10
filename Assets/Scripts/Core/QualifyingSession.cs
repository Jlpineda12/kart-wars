using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// F1-style qualifying before every race: ONE flying lap.
///  • Only humans drive (CPU lap times are simulated instantly from their pace),
///    so nobody waits for the AI. Karts are ghosts (no kart-vs-kart contact, no items).
///  • Each human starts 70 m before the line (out lap = run-up), the clock starts
///    at the line and stops at the next crossing. Live timer + board on the HUD.
///  • Online: every machine times its own drivers and shares progress (KartNetSession
///    EvQuali); the host decides the final grid and broadcasts it (EvQualiResult).
///  • The fastest time starts on pole. Cap: 120 s, then DNF (back of the grid).
public class QualifyingSession : MonoBehaviour
{
    public static bool Enabled = true;
    public static QualifyingSession Instance { get; private set; }
    public static event Action<int, byte, float> SendProgress;      // (slot, status, time) → network
    public static event Action<int[], float[]> SendResult;          // host: final grid → network

    public const float RunUp = 70f, CapSeconds = 150f, IntroSeconds = 6f, ResultsSeconds = 5f;
    public enum Status : byte { OutLap, Flying, Done, Dnf, Simulated }

    public class Entry
    {
        public VehicleController kart;
        public string name;
        public Color color;
        public bool human, local;
        public int slot;
        public Status status;
        public float time;            // lap time (Done / Simulated), or elapsed while Flying
        public float startClock;      // local: when the flying lap started
        public float prevInto; public bool passedHalf;
        public float wrongWay;        // seconds driven the wrong way (qualifying only goes forwards)
    }

    public readonly List<Entry> entries = new List<Entry>();
    public bool Active { get; private set; }
    public bool ShowingResults { get; private set; }
    public float Elapsed => Time.time - beginTime;

    Action<List<VehicleController>> onDone;
    readonly List<GameObject> hiddenCpus = new List<GameObject>();
    float beginTime, introEnd, sendTimer;
    bool online, isHost, resultReceived;
    int[] finalOrder; float[] finalTimes;

    public static QualifyingSession Ensure(RaceManager rm)
    {
        if (Instance == null) Instance = rm.gameObject.AddComponent<QualifyingSession>();
        return Instance;
    }

    void Awake() => Instance = this;

    /// Starts qualifying for these karts; onDone receives the grid order (pole first).
    public void Begin(IReadOnlyList<VehicleController> karts, Action<List<VehicleController>> done)
    {
        StopAllCoroutines();
        onDone = done;
        entries.Clear();
        hiddenCpus.Clear();
        resultReceived = false;
        var net = KartNetSession.Instance;
        online = net != null && net.IsActive;
        isHost = !online || net.IsHost;
        var rm = RaceManager.Instance;
        var path = AIWaypointPath.Get();
        float L = path != null ? path.TotalLength : 1000f;

        int localIndex = 0;
        for (int i = 0; i < karts.Count; i++)
        {
            var k = karts[i];
            if (k == null) continue;
            var id = KartIdentity.For(k);
            var e = new Entry { kart = k, name = id.displayName, color = id.isHuman ? id.color : new Color(0.85f, 0.85f, 0.9f),
                                human = id.isHuman, local = id.isLocal, slot = id.netSlot >= 0 ? id.netSlot : i };
            if (!e.human)
            {
                e.status = Status.Simulated;
                e.time = SimulatedLap(k, L, e.slot);
                var root = k.transform.parent != null ? k.transform.parent.gameObject : k.gameObject;
                if (root.activeSelf) { root.SetActive(false); hiddenCpus.Add(root); }
            }
            else
            {
                e.status = Status.OutLap;
                if (e.local)
                {
                    // Run-up spot before the line, side by side for local split-screen players
                    float d = rm.FinishLineDistance - RunUp - localIndex * 6f;
                    Vector3 p = path.GetPointAtDistance(d), t = path.GetTangentAtDistance(d);
                    Vector3 right = Vector3.Cross(Vector3.up, new Vector3(t.x, 0f, t.z).normalized);
                    p += right * ((localIndex % 2 == 0 ? -1f : 1f) * 3f);
                    k.PlaceAt(p + Vector3.up * 1.2f, Quaternion.LookRotation(new Vector3(t.x, 0f, t.z)));
                    k.inputLocked = true;
                    k.FitTyres(k.startTyre);
                    var holder = k.GetComponent<KartItemHolder>();
                    if (holder != null) holder.ClearItem();
                    e.prevInto = L - RunUp;
                    localIndex++;
                }
            }
            entries.Add(e);
        }

        Physics.IgnoreLayerCollision(6, 6, true);           // no contact between karts
        HideOthers(true);                                    // each driver is alone on track (time trial)
        foreach (var cam in FindObjectsByType<KartCamera>()) cam.Snap();
        rm.EnterQualifying();
        beginTime = Time.time;
        introEnd = Time.time + IntroSeconds;
        Active = true;
        ShowingResults = false;
        QualiUI.Ensure().ShowIntro(this);
    }

    /// CPU lap: pace from top speed, difficulty and a little luck (deterministic per slot/track/race).
    static float SimulatedLap(VehicleController k, float lapLength, int slot)
    {
        float skill = KartAIInput.GlobalDifficulty == AIDifficulty.Easy ? 0.84f : KartAIInput.GlobalDifficulty == AIDifficulty.Hard ? 1.02f : KartAIInput.GlobalDifficulty == AIDifficulty.Expert ? 1.05f : 0.95f;
        var rng = new System.Random(TrackSelector.Current * 997 + slot * 31 + GrandPrix.Race * 7 + 13);
        float luck = 0.985f + (float)rng.NextDouble() * 0.05f;
        return lapLength / (k.topSpeedKmh / 3.6f * 0.88f * skill) * luck;
    }

    void Update()
    {
        if (!Active) return;
        var rm = RaceManager.Instance;
        var path = AIWaypointPath.Get();
        if (rm == null || path == null) return;
        float L = path.TotalLength;

        bool intro = Time.time < introEnd;
        foreach (var e in entries)
        {
            if (!e.human || !e.local || e.kart == null) continue;
            if (e.status == Status.OutLap || e.status == Status.Flying) e.kart.inputLocked = intro;
            if (intro) continue;

            var lt = rm.GetLap(e.kart);
            if (lt == null) continue;
            float into = Mathf.Repeat(lt.DistanceAlongPath - rm.FinishLineDistance, L);
            bool crossed = e.prevInto > L * 0.75f && into < L * 0.25f;

            // No driving backwards: the drone turns you around (the clock keeps running)
            if ((e.status == Status.OutLap || e.status == Status.Flying) && !e.kart.inputLocked)
            {
                bool backwards = lt.isGoingWrongWay || (e.kart.ForwardSpeed < -3f && e.kart.brakeHeld);
                e.wrongWay = backwards ? e.wrongWay + Time.deltaTime : 0f;
                if (e.wrongWay > (lt.isGoingWrongWay ? 0.4f : 2.5f))
                {
                    e.wrongWay = 0f;
                    e.kart.ResetToTrack();
                    foreach (var hud in FindObjectsByType<RaceHUD>())
                        if (hud.vehicle == e.kart) hud.ShowBanner("QUALIFYING: FORWARDS ONLY", new Color(1f, 0.4f, 0.3f), 1.5f);
                    into = Mathf.Repeat(lt.DistanceAlongPath - rm.FinishLineDistance, L);
                    crossed = false;
                }
            }

            if (e.status == Status.OutLap && crossed)
            {
                e.status = Status.Flying;
                e.startClock = Time.time;
                e.passedHalf = false;
                Report(e);
                Sfx.Play("Lap", 0.6f);
            }
            else if (e.status == Status.Flying)
            {
                e.time = Time.time - e.startClock;
                if (into > L * 0.4f && into < L * 0.6f) e.passedHalf = true;
                if (crossed && e.passedHalf)
                {
                    e.status = Status.Done;
                    Report(e);
                    e.kart.inputLocked = true;
                    Sfx.Play("ItemGet", 0.7f);
                    var id = KartIdentity.For(e.kart);
                    if (TeamRadio.Instance != null && id != null && id.IsLocalHuman)
                        TeamRadio.Instance.Engineer($"{UIFactory.FormatTime(e.time)}. PROVISIONAL P{Position(e)}", new Color(0.75f, 0.45f, 1f), true);
                }
                else if (e.time > CapSeconds) { e.status = Status.Dnf; Report(e); e.kart.inputLocked = true; }
            }
            e.prevInto = into;
        }

        // Live progress to the other machines
        sendTimer -= Time.deltaTime;
        if (online && sendTimer <= 0f)
        {
            sendTimer = 0.4f;
            foreach (var e in entries) if (e.human && e.local && e.status == Status.Flying) SendProgress?.Invoke(e.slot, (byte)e.status, e.time);
        }

        // Everyone done? (the host / offline decides; clients wait for the host's grid)
        if (!ShowingResults)
        {
            bool timeout = Elapsed > IntroSeconds + CapSeconds + 25f;
            // Host: a remote driver who never starts his flying lap (lost connection, stuck) doesn't block everybody
            if (isHost && online && Elapsed > IntroSeconds + 45f)
                foreach (var e in entries) if (e.human && !e.local && e.status == Status.OutLap) e.status = Status.Dnf;
            bool allDone = true;
            foreach (var e in entries) if (e.human && (e.status == Status.OutLap || e.status == Status.Flying)) allDone = false;
            if (isHost && (allDone || timeout)) Finish(BuildOrder(), null);
            else if (!isHost && resultReceived) Finish(finalOrder, finalTimes);
            else if (!isHost && timeout && Elapsed > IntroSeconds + CapSeconds + 40f) Finish(BuildOrder(), null);   // host lost: fall back
        }
    }

    void Report(Entry e)
    {
        if (online) SendProgress?.Invoke(e.slot, (byte)e.status, e.time);
    }

    /// Network: progress of a driver on another machine.
    public void Remote(int slot, Status status, float time)
    {
        foreach (var e in entries)
            if (e.slot == slot && !e.local)
            {
                if (e.status == Status.Done || e.status == Status.Dnf) return;
                e.status = status; e.time = time;
                return;
            }
    }

    /// Network: the host's final grid (slots in grid order + their times).
    public void RemoteResult(int[] order, float[] times)
    {
        finalOrder = order; finalTimes = times; resultReceived = true;
    }

    public int Position(Entry me)
    {
        int p = 1;
        foreach (var e in entries) if (e != me && Ranked(e) < Ranked(me)) p++;
        return p;
    }

    /// Sort key: finished/simulated times first, DNF last.
    public static float Ranked(Entry e) => e.status == Status.Done || e.status == Status.Simulated ? e.time : e.status == Status.Dnf ? 9999f : 5000f + e.time;

    int[] BuildOrder()
    {
        var sorted = new List<Entry>(entries);
        sorted.Sort((a, b) => { int c = Ranked(a).CompareTo(Ranked(b)); return c != 0 ? c : a.slot.CompareTo(b.slot); });
        var order = new int[sorted.Count];
        for (int i = 0; i < sorted.Count; i++) order[i] = sorted[i].slot;
        return order;
    }

    void Finish(int[] order, float[] times)
    {
        ShowingResults = true;
        // Unfinished humans become DNF; apply the host's times when given
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (e.status == Status.OutLap || e.status == Status.Flying) e.status = Status.Dnf;
            if (times != null)
                for (int j = 0; j < order.Length && j < times.Length; j++)
                    if (order[j] == e.slot && times[j] > 0f) { e.time = times[j]; if (e.status == Status.Dnf && times[j] < 9000f) e.status = Status.Done; }
        }
        if (isHost && online)
        {
            var t = new float[order.Length];
            for (int j = 0; j < order.Length; j++)
                foreach (var e in entries) if (e.slot == order[j]) t[j] = e.status == Status.Dnf ? 9999f : e.time;
            SendResult?.Invoke(order, t);
        }
        foreach (var e in entries) if (e.kart != null && e.human && e.local) e.kart.inputLocked = true;
        var grid = new List<VehicleController>();
        foreach (int slot in order) foreach (var e in entries) if (e.slot == slot && e.kart != null) grid.Add(e.kart);
        QualiUI.Ensure().ShowResults(this, order);
        StartCoroutine(EndAfter(grid));
    }

    System.Collections.IEnumerator EndAfter(List<VehicleController> grid)
    {
        // The grid stays up 5 s with a visible countdown; offline any local driver can skip it (A / Enter)
        float left = ResultsSeconds;
        bool canSkip = !online;
        yield return null;
        while (left > 0f)
        {
            left -= Time.deltaTime;
            QualiUI.Ensure().SetCountdown(left, ResultsSeconds, canSkip);
            if (canSkip && ContinuePressed()) { Sfx.Play("ItemGet", 0.6f); break; }
            yield return null;
        }
        yield return null;          // the press that skipped the grid must not also lock in the start tyres
        // START TYRES: every human picks the set he starts the race on (team-mates see each
        // other's pick to split the strategy). Same length on every machine online.
        if (PitLane.Current != null && entries.Exists(e => e.human && e.local && e.kart != null))
        {
            QualiUI.Ensure().Hide();
            StartChoice.Clear(); StartConfirmed.Clear();
            foreach (var e in entries)
                if (e.kart != null && e.human && e.local) { StartChoice[e.kart] = (int)e.kart.startTyre; SendTyrePick?.Invoke(e.slot, (byte)e.kart.startTyre); }
            ChoosingStartTyres = true;
            StartChoiceLeft = StartChoiceSeconds;
            while (StartChoiceLeft > 0f)
            {
                StartChoiceLeft -= Time.deltaTime;
                bool all = true;
                foreach (var e in entries)
                {
                    if (e.kart == null || !e.human || !e.local || StartConfirmed.Contains(e.kart)) continue;
                    all = false;
                    var input = e.kart.GetComponent<KartInputHandler>();
                    if (input == null) continue;
                    int c = StartChoice[e.kart];
                    if (input.MenuLeft && c > 0) { c--; Sfx.Play("RouletteTick", 0.8f); }
                    if (input.MenuRight && c < 2) { c++; Sfx.Play("RouletteTick", 0.8f); }
                    if (c != StartChoice[e.kart]) { StartChoice[e.kart] = c; SendTyrePick?.Invoke(e.slot, (byte)c); }
                    if (input.MenuConfirm) { StartConfirmed.Add(e.kart); Sfx.Play("ItemGet", 0.6f); }
                }
                if (all && !online) break;                       // offline: go as soon as everyone picked
                yield return null;
            }
            foreach (var kv in StartChoice) if (kv.Key != null) { kv.Key.startTyre = (TyreCompound)kv.Value; kv.Key.FitTyres(kv.Key.startTyre); }
            ChoosingStartTyres = false;
        }
        End();
        onDone?.Invoke(grid);
    }

    bool ContinuePressed()
    {
        foreach (var e in entries)
            if (e.kart != null && e.human && e.local)
            {
                var input = e.kart.GetComponent<KartInputHandler>();
                if (input != null && input.MenuConfirm) return true;
            }
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) return true;
        foreach (var pad in UnityEngine.InputSystem.Gamepad.all) if (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) return true;
        return false;
    }

    // ── Start tyre choice (after qualifying) ──
    public const float StartChoiceSeconds = 9f;
    public bool ChoosingStartTyres { get; private set; }
    public float StartChoiceLeft { get; private set; }
    public readonly Dictionary<VehicleController, int> StartChoice = new Dictionary<VehicleController, int>();
    public readonly HashSet<VehicleController> StartConfirmed = new HashSet<VehicleController>();
    /// Network: (slot, compound) — a human's start tyre pick, so remote team-mates see it.
    public static event Action<int, byte> SendTyrePick;

    /// A remote player's pick (shown to his team-mate; his own machine fits the tyres).
    public void RemoteTyrePick(VehicleController k, TyreCompound c)
    {
        if (k != null) k.startTyre = c;
    }

    /// The start tyre this kart is on / will be on (local pick while choosing).
    public TyreCompound StartTyreOf(VehicleController k) => k != null && StartChoice.TryGetValue(k, out int c) ? (TyreCompound)c : k != null ? k.startTyre : TyreCompound.Medium;

    /// Back to normal racing (also used when the race is abandoned).
    public void End()
    {
        Active = false;
        ShowingResults = false;
        StopAllCoroutines();
        foreach (var root in hiddenCpus) if (root != null) root.SetActive(true);
        hiddenCpus.Clear();
        Physics.IgnoreLayerCollision(6, 6, false);
        HideOthers(false);
        if (QualiUI.Instance != null) QualiUI.Instance.Hide();
    }

    // ── Time trial view: every camera only renders the kart it follows ──
    readonly Dictionary<VehicleController, Renderer[]> kartRenderers = new Dictionary<VehicleController, Renderer[]>();
    bool hiding;

    void HideOthers(bool on)
    {
        if (on == hiding) return;
        hiding = on;
        if (on)
        {
            kartRenderers.Clear();
            foreach (var e in entries)
            {
                if (e.kart == null || !e.human) continue;
                var root = e.kart.transform.parent != null ? e.kart.transform.parent : e.kart.transform;
                kartRenderers[e.kart] = root.GetComponentsInChildren<Renderer>(true);
            }
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnCameraRender;
        }
        else
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnCameraRender;
            foreach (var kv in kartRenderers) foreach (var r in kv.Value) if (r != null) r.forceRenderingOff = false;
            kartRenderers.Clear();
        }
    }

    void OnCameraRender(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
    {
        var kc = cam != null ? cam.GetComponent<KartCamera>() : null;
        Transform target = kc != null ? kc.target : null;
        foreach (var kv in kartRenderers)
        {
            bool mine = kv.Key != null && target != null && kv.Key.transform == target;
            foreach (var r in kv.Value) if (r != null) r.forceRenderingOff = !mine;
        }
    }

    void OnDestroy() => HideOthers(false);

    public Entry LocalEntry(VehicleController k)
    {
        foreach (var e in entries) if (e.kart == k) return e;
        return null;
    }
}

/// Full-screen qualifying overlays (Oct 30 v2: players did not get qualifying from a wall of text).
///  • INTRO: three picture cards  1 WARM-UP LAP  >  2 TIMED LAP  >  3 POLE POSITION, three rule chips.
///  • RESULTS: the starting grid drawn like a real F1 grid (staggered pairs), "YOU START Pn" in big,
///    and a clear way out: [A] START RACE with a 5 s countdown (it also goes on its own).
/// The tyre guide moved to the START TYRES window (RaceHUD), where the choice is actually made.
public class QualiUI : MonoBehaviour
{
    public static QualiUI Instance { get; private set; }
    Canvas canvas;
    RectTransform intro, results, gridArea, continueRoot;
    TextMeshProUGUI youStart, countText, continueLabel;
    Image countRing, introBar;
    float introStart;

    static readonly Color Violet = new Color(0.75f, 0.45f, 1f);

    public static QualiUI Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("QualiUI");
        Instance = go.AddComponent<QualiUI>();
        Instance.Build();
        return Instance;
    }

    void Build()
    {
        canvas = UIFactory.CreateCanvas("Quali Canvas", 48);
        canvas.transform.SetParent(transform, false);
        var scrim = UIFactory.Panel("Scrim", canvas.transform, new Color(0.02f, 0.03f, 0.07f, 0.82f), false);
        scrim.rectTransform.Stretch(0f);
        BuildIntro();
        BuildResults();
        canvas.gameObject.SetActive(false);
    }

    // ── INTRO ──────────────────────────────────────────────────
    void BuildIntro()
    {
        intro = UIFactory.Rect("Intro", canvas.transform);
        intro.Stretch(0f);
        var title = UIFactory.Text("Title", intro, "QUALIFYING", 92, Color.white);
        if (KWTheme.Display != null) title.font = KWTheme.Display;      // font first: the outline instances the font material
        title.Outlined(0.12f);
        title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1400f, 110f));
        var sub = KWTheme.Caps("Sub", intro, "ONE LAP DECIDES WHERE YOU START THE RACE", 30, Violet, TextAlignmentOptions.Center);
        sub.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -182f), new Vector2(1400f, 44f));

        (string big, string head, string line)[] steps =
        {
            ("GO", "WARM-UP LAP", "Get up to speed.\nNo clock yet."),
            ("0:00", "TIMED LAP", "The clock starts\nat the line."),
            ("P1", "POLE POSITION", "Fastest time\nstarts first."),
        };
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 470f;
            var card = KWTheme.Card("Step" + i, intro, new Color(0.08f, 0.09f, 0.16f, 0.95f), i == 2 ? KWTheme.Gold : (Color?)null);
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 10f), new Vector2(400f, 360f));
            var num = UIFactory.Panel("Num", card.transform, i == 2 ? KWTheme.Gold : Violet, false);
            num.sprite = KWTheme.Circle;
            num.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(34f, -34f), new Vector2(54f, 54f));
            var nt = UIFactory.Text("N", num.transform, (i + 1).ToString(), 32, new Color(0.06f, 0.06f, 0.1f));
            if (KWTheme.Display != null) nt.font = KWTheme.Display;
            nt.rectTransform.Stretch(0f);
            // the "picture": a big ring with a word / time inside
            var ring = UIFactory.Panel("Ring", card.transform, i == 2 ? KWTheme.Gold : Violet, false);
            ring.sprite = KWTheme.Ring;
            ring.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(150f, 150f));
            var big = UIFactory.Text("Big", ring.transform, steps[i].big, i == 1 ? 46 : 60, Color.white);
            if (KWTheme.Display != null) big.font = KWTheme.Display;
            big.rectTransform.Stretch(0f);
            if (i == 1) { var flag = UIFactory.Panel("Line", ring.transform, Color.white, false); flag.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 26f), new Vector2(84f, 6f)); }
            var head = UIFactory.Text("Head", card.transform, steps[i].head, 38, i == 2 ? KWTheme.Gold : Color.white);
            if (KWTheme.Display != null) head.font = KWTheme.Display;
            head.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -206f), new Vector2(380f, 50f));
            var line = KWTheme.BodyText("Line", card.transform, steps[i].line, 26, KWTheme.TextDim, TextAlignmentOptions.Top);
            line.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -262f), new Vector2(360f, 80f));
            if (i < 2)
            {
                var arrow = UIFactory.Panel("Arrow", intro, KWTheme.TextDim, false);
                arrow.sprite = MenuUI.Triangle;
                arrow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x + 235f, 10f), new Vector2(34f, 34f));
                arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            }
        }
        string[] chips = { "ALONE ON TRACK", "NO ITEMS", "2:30 MAX" };
        for (int i = 0; i < chips.Length; i++)
        {
            var chip = UIFactory.Panel("Chip" + i, intro, new Color(1f, 1f, 1f, 0.1f));
            chip.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2((i - 1) * 300f, 150f), new Vector2(270f, 50f));
            var t = KWTheme.Caps("T", chip.transform, chips[i], 22, Color.white, TextAlignmentOptions.Center);
            t.rectTransform.Stretch(0f);
        }
        var barBg = UIFactory.Panel("Bar", intro, new Color(1f, 1f, 1f, 0.1f), false);
        barBg.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(880f, 6f));
        introBar = UIFactory.Panel("Fill", barBg.transform, Violet, false);
        introBar.type = Image.Type.Filled; introBar.fillMethod = Image.FillMethod.Horizontal;
        introBar.rectTransform.Stretch(0f);
    }

    // ── RESULTS ────────────────────────────────────────────────
    void BuildResults()
    {
        results = UIFactory.Rect("Results", canvas.transform);
        results.Stretch(0f);
        var title = UIFactory.Text("Title", results, "STARTING GRID", 76, Color.white);
        if (KWTheme.Display != null) title.font = KWTheme.Display;      // font first: the outline instances the font material
        title.Outlined(0.12f);
        title.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1400f, 90f));
        youStart = UIFactory.Text("You", results, "", 44, KWTheme.Gold);
        if (KWTheme.Display != null) youStart.font = KWTheme.Display;
        youStart.Outlined(0.12f);
        youStart.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(1400f, 60f));
        gridArea = UIFactory.Rect("Grid", results);
        gridArea.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(1300f, 640f));

        // continue: [A] START RACE  (5)
        continueRoot = UIFactory.Rect("Continue", results);
        continueRoot.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(760f, 90f));
        var plate = KWTheme.Card("Plate", continueRoot, new Color(0.08f, 0.09f, 0.16f, 0.95f), KWTheme.Gold);
        plate.rectTransform.Stretch(0f);
        var prompt = KWTheme.Prompt(plate.transform, KWTheme.Act.Accept, "START RACE", 54f);
        prompt.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(380f, 60f));
        continueLabel = KWTheme.Caps("Auto", plate.transform, "", 22, KWTheme.TextDim, TextAlignmentOptions.MidlineRight);
        continueLabel.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-118f, 0f), new Vector2(260f, 40f));
        var ringBg = UIFactory.Panel("RingBg", plate.transform, new Color(1f, 1f, 1f, 0.12f), false);
        ringBg.sprite = KWTheme.Ring;
        ringBg.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(72f, 72f));
        countRing = UIFactory.Panel("Ring", ringBg.transform, KWTheme.Gold, false);
        countRing.sprite = KWTheme.Ring; countRing.type = Image.Type.Filled;
        countRing.fillMethod = Image.FillMethod.Radial360; countRing.fillOrigin = (int)Image.Origin360.Top; countRing.fillClockwise = false;
        countRing.rectTransform.Stretch(0f);
        countText = UIFactory.Text("N", ringBg.transform, "5", 40, Color.white);
        if (KWTheme.Display != null) countText.font = KWTheme.Display;
        countText.rectTransform.Stretch(0f);
    }

    public void ShowIntro(QualifyingSession q)
    {
        canvas.gameObject.SetActive(true);
        intro.gameObject.SetActive(true);
        results.gameObject.SetActive(false);
        introStart = Time.time;
        int k = 0;
        foreach (Transform c in intro)
            if (c.name.StartsWith("Step"))
            {
                c.localScale = Vector3.one * 0.6f;
                c.DOKill(); c.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetDelay(0.12f + 0.22f * k++);
            }
        CancelInvoke(nameof(Hide));
        Invoke(nameof(Hide), QualifyingSession.IntroSeconds);
    }

    public void ShowResults(QualifyingSession q, int[] order)
    {
        CancelInvoke(nameof(Hide));
        canvas.gameObject.SetActive(true);
        intro.gameObject.SetActive(false);
        results.gameObject.SetActive(true);
        foreach (Transform c in gridArea) Destroy(c.gameObject);

        float pole = -1f;
        int mine = -1, n = 0;
        var rows = new List<RectTransform>();
        for (int i = 0; i < order.Length; i++)
        {
            QualifyingSession.Entry e = null;
            foreach (var x in q.entries) if (x.slot == order[i]) e = x;
            if (e == null) continue;
            bool dnf = e.status == QualifyingSession.Status.Dnf;
            if (n == 0 && !dnf) pole = e.time;
            bool me = e.local && e.human;
            if (me && mine < 0) mine = n + 1;
            rows.Add(GridRow(n, e, dnf, pole, me));
            n++;
        }
        youStart.text = mine > 0 ? (mine == 1 ? "POLE POSITION!  YOU START FIRST" : $"YOU START  P{mine}") : "";
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            Vector2 to = r.anchoredPosition;
            r.anchoredPosition = to + new Vector2(i % 2 == 0 ? -900f : 900f, 0f);
            r.DOAnchorPos(to, 0.4f).SetEase(Ease.OutCubic).SetDelay(0.05f * i);
        }
        youStart.transform.localScale = Vector3.one * 1.6f;
        youStart.transform.DOKill(); youStart.transform.DOScale(1f, 0.4f).SetEase(Ease.OutBack).SetDelay(0.35f);
        SetCountdown(QualifyingSession.ResultsSeconds, QualifyingSession.ResultsSeconds, true);
    }

    /// One grid slot: staggered like a real grid (odd positions left, even ones right and a bit lower).
    RectTransform GridRow(int i, QualifyingSession.Entry e, bool dnf, float pole, bool me)
    {
        float x = i % 2 == 0 ? -320f : 320f;
        float y = -(i / 2) * 124f - (i % 2 == 0 ? 0f : 52f);
        var card = KWTheme.Card("P" + (i + 1), gridArea, me ? new Color(0.2f, 0.16f, 0.04f, 0.97f) : new Color(0.08f, 0.09f, 0.16f, 0.95f), me ? KWTheme.Gold : (Color?)null);
        var rt = card.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(600f, 66f));
        var stripe = UIFactory.Panel("Team", card.transform, e.color, false);
        stripe.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 66f));
        var pos = UIFactory.Text("Pos", card.transform, (i + 1).ToString(), 44, UIFactory.PositionColor(i + 1));
        if (KWTheme.Display != null) pos.font = KWTheme.Display;
        pos.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(70f, 60f));
        var name = KWTheme.Caps("Name", card.transform, e.name + (e.human ? "" : "  <size=65%><color=#8A90A8>CPU</color></size>"), 28,
                                me ? KWTheme.Gold : Color.white, TextAlignmentOptions.MidlineLeft);
        name.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(280f, 60f));
        name.enableAutoSizing = true; name.fontSizeMin = 16; name.fontSizeMax = 28;
        string t = dnf ? "<color=#FF7060>NO TIME</color>" : i == 0 ? $"<color=#C070FF>POLE</color>  <mspace=0.58em>{UIFactory.FormatTime(e.time)}</mspace>"
                                                     : pole > 0f ? $"+{e.time - pole:0.000}" : UIFactory.FormatTime(e.time);
        var time = UIFactory.Text("Time", card.transform, t, 26, Color.white, TextAlignmentOptions.MidlineRight);
        time.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(220f, 60f));
        return rt;
    }

    /// Results countdown: [A] START RACE + the ring that empties. waitInput = offline (the player may skip).
    public void SetCountdown(float left, float total, bool waitInput)
    {
        if (countRing == null) return;
        countRing.fillAmount = Mathf.Clamp01(left / Mathf.Max(0.01f, total));
        countText.text = Mathf.CeilToInt(Mathf.Max(0f, left)).ToString();
        continueLabel.text = waitInput ? "OR WAIT" : "RACE STARTS IN";
        var prompt = continueRoot.GetComponentInChildren<PromptGlyph>(true);
        if (prompt != null) prompt.gameObject.SetActive(waitInput);
    }

    void Update()
    {
        if (intro != null && intro.gameObject.activeInHierarchy && introBar != null)
            introBar.fillAmount = 1f - Mathf.Clamp01((Time.time - introStart) / QualifyingSession.IntroSeconds);
    }

    public void Hide()
    {
        CancelInvoke(nameof(Hide));
        if (canvas != null) canvas.gameObject.SetActive(false);
    }
}
