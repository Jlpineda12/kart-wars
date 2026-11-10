using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

public enum KartGameMode { None, Solo, SplitScreen, Online }

/// One entry of the starting grid. Shared by offline and online races.
[System.Serializable]
public struct RosterEntry
{
    public string name;
    public bool   isHuman;
    public ulong  owner;        // network client that drives it (bots: host = 0)
    public byte   colorIndex;
    public byte   character;    // CharacterRoster index
    public ushort kart;         // KartLook body + wheels + aero (PlayerProfile.PackKart)
    public sbyte  team;         // constructors: wished team (humans) → final team after Teams.Finalize; -1 = none
    public bool   wingman;      // constructors: false = the team's LEAD driver (drawn at random)
}

/// Front-end and race setup for every mode:
///  • Solo vs CPU
///  • Split-screen 2–4 players (each on its own gamepad or half of the keyboard)
///  • Online / LAN via Netcode for GameObjects (see KartNetSession)
/// Created automatically when the race scene loads; builds its own UI.
public partial class KartGameModeManager : MonoBehaviour
{
    public static KartGameModeManager Instance;

    // Settings survive scene reloads
    public static int Laps = 20;
    public static readonly int[] LapOptions = { 3, 5, 10, 15, 20, 25, 30 };
    public static bool TeamsMode => Teams.On;   // any team format (see Teams / TeamMode)
    public static int TotalRacers = 8;
    public const int MaxRacers = 10;
    public static AIDifficulty Difficulty = AIDifficulty.Normal;
    public static string PlayerName = "Player";
    public static string LastJoinAddress = "127.0.0.1";
    public static int TrackIndex = -1;          // -1 = Grand Prix (5 circuits drawn from the bank, with points)

    static readonly string[] CpuNames = { "Doña Martuchis", "Petrosky", "Abelardiño", "Lula", "Palestini", "Bolt", "Nitro", "Blaze", "Comet", "Viper" };

    public KartGameMode Mode { get; private set; }
    public bool InMenu { get; private set; } = true;

    struct LocalJoin { public KartControlScheme scheme; public InputDevice device; public string label; public int character, color, body, wheels, team; }

    GameObject playerTemplate, botTemplate;
    Camera mainCam;
    KartCamera mainKartCam;
    RaceHUD mainHud;
    readonly List<GameObject> spawned = new List<GameObject>();
    readonly List<Camera> extraCams = new List<Camera>();
    readonly List<LocalJoin> joins = new List<LocalJoin>();
    readonly List<VehicleController> slotKarts = new List<VehicleController>();
    readonly List<KartInputHandler> localInputs = new List<KartInputHandler>();

    // UI
    Canvas canvas;
    GameObject mainPanel, lobbyPanel, onlinePanel, pausePanel, resultsPanel, settingsPanel, controlsPanel;
    Transform mainMenuBox;
    TextMeshProUGUI lobbySlots, onlineStatus, onlinePlayers, resultsTable;
    StandingsBoard standingsBoard;
    TextMeshProUGUI lapsLabel, racersLabel, diffLabel, trackLabel, musicLabel, racerLabel, statsLabel, colorLabel, tyreLabel, teamsLabel, bodyLabel, wheelsLabel, qualiLabel, tyreInfoLabel, teamsInfoLabel, summaryLabel, settingsInfo;
    TMP_InputField profileName;
    TMP_InputField addressField, nameField;
    Button onlineStartButton;
    bool paused;
    public static bool GamePaused => Instance != null && Instance.paused;
    TextMeshProUGUI pauseNote;
    GameObject pauseRestart;
    int lobbyJoinFrame;
    float orbitAngle;

    // ── Bootstrap ──────────────────────────────────────────────
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        if (FindAnyObjectByType<RaceManager>() == null) return;
        new GameObject("KartGameModeManager").AddComponent<KartGameModeManager>();
    }

    void Awake()
    {
        Instance = this;
        QualifyingSession.Enabled = PlayerPrefs.GetInt("kw_quali", 1) == 1;
        SafetyCar.Enabled = PlayerPrefs.GetInt("kw_vsc", 1) == 1;
        Laps = PlayerPrefs.GetInt("kw_laps", Laps);
        TotalRacers = Mathf.Clamp(PlayerPrefs.GetInt("kw_racers", TotalRacers), 2, MaxRacers);
        Teams.Mode = Teams.Sanitize(PlayerPrefs.GetInt("kw_teams", 0));
        Difficulty = (AIDifficulty)Mathf.Clamp(PlayerPrefs.GetInt("kw_diff", (int)AIDifficulty.Normal), 0, 3);
        Tyres.RaceLaps = Laps;
        if (RaceManager.Instance != null) RaceManager.Instance.autoStart = false;
        UIFactory.EnsureEventSystem();
        TeamRadio.Ensure();
        FindTemplates();
        // Make sure at least one extra circuit exists (the scene may already contain a configured one)
        if (FindAnyObjectByType<ProceduralTrack>(FindObjectsInactive.Include) == null)
        {
            var t = new GameObject("Track_SunsetCanyon").AddComponent<ProceduralTrack>();
            t.gameObject.SetActive(false);
        }
    }

    void Start()
    {
        foreach (var v in VehicleController.All) v.inputLocked = true;
        if (RaceManager.Instance != null) RaceManager.Instance.OnRaceFinished += ShowResults;
        BuildUI();
        if (TrackIndex == 0) TrackIndex = -1;          // the old oval is out of the rotation
        int preview = TrackIndex < 0 ? GrandPrix.TrackForRace(0) : TrackIndex;
        if (preview != 0) TrackSelector.Preview(preview);

        // Coming back from an online session (scene reload) keeps the connection
        if (KartNetSession.Instance != null && KartNetSession.Instance.IsActive) ShowOnline(KartNetSession.Instance.IsHost);
        else ShowMain();

        HandleCommandLine();
        if (InMenu) { RefreshRacerLabels(); RefreshSettingsLabels(); PreviewOnPlayerKart(PlayerProfile.Character, PlayerProfile.ColorIndex); }
    }

    /// Test / dedicated-machine helpers:
    ///   -kwhost            host a LAN session on start
    ///   -kwjoin <ip>       join a LAN host on start
    ///   -kwname <name>     player name
    ///   -kwautopilot       local human karts are driven by the CPU (soak tests)
    ///   -kwsolo            jump straight into a solo race
    public static bool AutopilotHumans;
    void HandleCommandLine()
    {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i].ToLowerInvariant();
            string next = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "-kwname" && next != "") { PlayerName = next; PlayerProfile.OverrideName = next; }
            if (a == "-kwracer" && int.TryParse(next, out int rc)) PlayerProfile.OverrideCharacter = rc;
            if (a == "-kwcolor" && int.TryParse(next, out int cc)) PlayerProfile.OverrideColor = cc;
            if (a == "-kwbody" && int.TryParse(next, out int kb)) PlayerProfile.OverrideBody = kb;
            if (a == "-kwwheels" && int.TryParse(next, out int kw)) PlayerProfile.OverrideWheels = kw;
            if (a == "-kwaero" && int.TryParse(next, out int ka)) PlayerProfile.OverrideAero = ka;
            if (a == "-kwdiff" && int.TryParse(next, out int kd)) Difficulty = (AIDifficulty)Mathf.Clamp(kd, 0, 3);
            if (a == "-kwnoquali") QualifyingSession.Enabled = false;
            if (a == "-kwnointro") TrackIntro.Enabled = false;
            if (a == "-kwquali") QualifyingSession.Enabled = true;
            if (a == "-kwvsc" && int.TryParse(next, out int vs)) SafetyCar.Enabled = vs != 0;
            if (a == "-kwweather" && int.TryParse(next, out int wx)) Weather.Setting = wx;          // 0 random, 1 clear, 2 rain, 3 storm, 4 snow, 5 dust, 6 fog
            if (a == "-kwitem" && int.TryParse(next, out int it)) StartCoroutine(ItemTest(it));
            if (a == "-kwgive" && int.TryParse(next, out int gi)) StartCoroutine(ItemTest(gi, false));
            if (a == "-kwautopilot") AutopilotHumans = true;
            if (a == "-kwteams") Teams.Mode = TeamMode.Constructors;
            if (a == "-kwteammode" && int.TryParse(next, out int tm)) Teams.Mode = Teams.Sanitize(tm);
            if (a == "-kwteam" && int.TryParse(next, out int tp)) PlayerProfile.OverrideTeam = tp;
            if (a == "-kwfakemic") TeamRadio.FakeMic = true;
            if (a == "-kwwip") TrackSelector.IncludeWip = true;
            if (a == "-kwquick" && int.TryParse(next, out int qi)) StartCoroutine(QuickAfterGo(qi));
            if (a == "-kwtrack" && int.TryParse(next, out int tr)) { TrackIndex = tr; SoakTest.TrackOverride = tr; }
        }
        // Automated UI / soak testing (standalone builds)
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i].ToLowerInvariant();
            string next = i + 1 < args.Length ? args[i + 1] : "";
            if (a.StartsWith("-kw")) Application.runInBackground = true;
            if (a == "-kwshot" && next != "")
            {
                float delay = i + 2 < args.Length && float.TryParse(args[i + 2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float d) ? d : 3f;
                // Several -kwshot flags: take every shot, quit after the last one
                pendingShots++;
                if (delay > lastShotDelay) lastShotDelay = delay;
                StartCoroutine(ShotAndQuit(next, delay));
            }
            if (a == "-kwui")
            {
                switch (next)
                {
                    case "lobby":  ShowLobby(); StartSplitScreenPreviewJoins(); break;
                    case "online": ShowOnline(false); break;
                    case "settings": ShowSettings(); break;
                    case "controls": ShowControls(); break;
                    case "garage": ShowGarage(); break;
                    case "race": OpenRaceSetup(1); break;
                    case "splitsetup": OpenRaceSetup(2); break;
                    case "keys": ShowControls(); ShowControlsTab(false); break;
                    case "pause":  StartSolo(); Invoke(nameof(TogglePause), 5f); break;
                    case "results": StartSolo(); Invoke(nameof(ShowResults), 5f); break;
                    case "split4": StartSplitScreenAuto(4); break;
                    case "menuback": StartSolo(); Invoke(nameof(BackToMenu), 7f); break;
                    case "podium": StartSolo(); StartCoroutine(PodiumTest()); break;
                }
            }
            if (a == "-kwfps" && int.TryParse(next, out int fm)) GameVideo.TestMode = fm;
            if (a == "-kwvsync" && int.TryParse(next, out int vsn)) GameVideo.TestVSync = vsn;
            if (a == "-kwperf" && next != "")
                FramePacing.Run(next, i + 2 < args.Length && float.TryParse(args[i + 2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float ps) ? ps : 15f);
            if (a == "-kwlookback") KartInputHandler.ForceLookBack = true;
            if (a == "-kwpit") StartCoroutine(PitAfterGo());
            if (a == "-kwmenuaudit" && next != "") StartMenuAudit(next);
            if (a == "-kwwear" && float.TryParse(next, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tw)) StartCoroutine(WearAfterGo(tw));
            if (a == "-kwpitshot" && next != "") StartCoroutine(PitShots(next));
            if (a == "-kwaimtest" && int.TryParse(next, out int ai)) StartCoroutine(AimTest(ai));
            if (a == "-kwduel") Invoke(nameof(ForceDuelTest), 14f);
            if (a == "-kwwarp") { warpJump = next == "jump"; warpWhat = next; StartCoroutine(WarpAfterGo()); }
            if (a == "-kwpitwindow") PitStop.ForceWindow = true;
            if (a == "-kwcombobot") PitStop.ComboBot = true;
            if (a == "-kwmenuback" && float.TryParse(next, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float mb)) StartCoroutine(MenuBackTest(mb, false));
            if (a == "-kwdrop" && float.TryParse(next, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float dr)) StartCoroutine(MenuBackTest(dr, true));
            if (a == "-kwhazard" && int.TryParse(next, out int hz)) StartCoroutine(LookAtHazard(hz));
            if (a == "-kwpad" && int.TryParse(next, out int pd)) StartCoroutine(LookAtPad(pd));
            if (a == "-kwshortcut" && int.TryParse(next, out int sc)) StartCoroutine(LookAtShortcut(sc));
            if (a == "-kwbounce") StartCoroutine(BounceTest());
            if (a == "-kwtrackaudit" && next != "") { TrackSelector.IncludeWip = false; TrackAudit.Run(next); return; }
            if (a == "-kwlaps" && int.TryParse(next, out int nl)) { Laps = nl; Tyres.RaceLaps = nl; }
            if (a == "-kwdrift" && next != "")
            {
                KartGameModeManager.TrackIndex = 1;
                StartSolo();
                StartCoroutine(DriftTelemetryAfterGo(next));
            }
            if (a == "-kwsoak" && next != "")
            {
                int laps = i + 2 < args.Length && int.TryParse(args[i + 2], out int l) ? l : 1;
                SoakTest.Run(next, laps);
                StartCoroutine(QuitWhenFileExists(next));
                return;
            }
        }
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i].ToLowerInvariant();
            string next = i + 1 < args.Length ? args[i + 1] : "";
            if (a == "-kwsolo") { StartSolo(); return; }
            if (a == "-kwsplit" && int.TryParse(next, out int n)) { StartSplitScreenAuto(Mathf.Clamp(n, 2, 4)); return; }
            if (a == "-kwhost")
            {
                ShowOnline(true); Session().HostLan(PlayerName);
                if (System.Array.Exists(args, x => x.ToLowerInvariant() == "-kwautostart")) Invoke(nameof(HostStart), 10f);
                return;
            }
            if (a == "-kwjoin" && next != "") { LastJoinAddress = next; ShowOnline(false); Session().JoinLan(next, PlayerName); return; }
            // Internet (Unity Relay) tests: the host writes its join code to a file, the guest reads it
            if (a == "-kwrelayhost" && next != "")
            {
                ShowOnline(true); Session().HostRelay(PlayerName);
                StartCoroutine(WriteJoinCode(next, System.Array.Exists(args, x => x.ToLowerInvariant() == "-kwautostart")));
                return;
            }
            if (a == "-kwrelayjoin" && next != "") { ShowOnline(false); StartCoroutine(JoinFromFile(next)); return; }
        }
    }

    void OnDestroy()
    {
        if (RaceManager.Instance != null) RaceManager.Instance.OnRaceFinished -= ShowResults;
        if (Instance == this) Instance = null;
        Time.timeScale = 1f;
    }

    void FindTemplates()
    {
        foreach (var v in FindObjectsByType<VehicleController>())
        {
            Transform root = v.transform.parent != null ? v.transform.parent : v.transform;
            if (playerTemplate == null && v.GetComponent<KartInputHandler>() != null) playerTemplate = root.gameObject;
            else if (botTemplate == null && v.GetComponent<KartAIInput>() != null) botTemplate = root.gameObject;
        }
        if (botTemplate == null) botTemplate = playerTemplate;

        var kc = FindAnyObjectByType<KartCamera>();
        if (kc != null) { mainKartCam = kc; mainCam = kc.GetComponent<Camera>(); }
        if (mainCam == null) mainCam = Camera.main;
        mainHud = FindAnyObjectByType<RaceHUD>();
    }

    // ════════════════════════════════════════════════════════════
    //  Race construction
    // ════════════════════════════════════════════════════════════

    /// Builds karts, cameras and HUDs from a roster, then starts the countdown.
    /// myClientId decides which humans are driven on this machine.
    public void BuildRace(List<RosterEntry> roster, ulong myClientId, bool online, int laps, AIDifficulty difficulty, int track = -1, RejoinState rejoin = null)
    {
        if (track < 0) track = TrackIndex < 0 ? GrandPrix.TrackForRace(GrandPrix.Race) : TrackIndex;
        if (!TrackSelector.IsReady(track) || track == 0) TrackSelector.Apply(track);
        HideAllPanels();
        InMenu = false;
        Time.timeScale = 1f;
        if (RelayRace.Instance != null) RelayRace.Instance.StopRelay();     // parked karts back to normal before reuse
        var rm = RaceManager.Instance;
        rm.totalLaps = Mathf.Clamp(laps, 1, 99);
        Tyres.RaceLaps = rm.totalLaps;
        KartAIInput.GlobalDifficulty = difficulty;
        BananaPeel.LocalIdPrefix = (int)myClientId + 1;

        // Remove karts from a previous build, keep the scene originals as templates
        var dying = new HashSet<GameObject>(spawned);
        ClearSpawned();
        slotKarts.Clear();
        localInputs.Clear();

        var sceneKarts = new List<GameObject>();
        foreach (var v in FindObjectsByType<VehicleController>(FindObjectsInactive.Include))
        {
            var root = v.transform.parent != null ? v.transform.parent.gameObject : v.gameObject;
            if (dying.Contains(root)) continue;            // destroyed at the end of this frame
            if (!sceneKarts.Contains(root)) sceneKarts.Add(root);
        }
        var freeBots = new List<GameObject>();
        GameObject freePlayer = null;
        foreach (var go in sceneKarts)
        {
            go.SetActive(false);
            if (go == playerTemplate) freePlayer = go;
            else if (go.GetComponentInChildren<KartAIInput>(true) != null) freeBots.Add(go);
        }

        int localHumanIndex = 0;
        int cpuIndex = 0;
        var localHumans = new List<VehicleController>();

        for (int slot = 0; slot < roster.Count; slot++)
        {
            var e = roster[slot];
            bool isLocal = e.owner == myClientId || !online;
            bool localHuman = e.isHuman && isLocal;

            GameObject root;
            if (localHuman)
            {
                if (freePlayer != null) { root = freePlayer; freePlayer = null; }
                else root = Clone(playerTemplate);
            }
            else
            {
                if (freeBots.Count > 0) { root = freeBots[0]; freeBots.RemoveAt(0); }
                else root = Clone(botTemplate);
            }
            root.SetActive(true);
            root.name = (e.isHuman ? "Human " : "CPU ") + e.name;

            var kart = root.GetComponentInChildren<VehicleController>(true);
            var id = KartIdentity.For(kart);
            id.displayName = e.name;
            id.isHuman = e.isHuman;
            id.isLocal = isLocal;
            id.netSlot = online ? slot : -1;
            id.color = KartIdentity.PlayerColors[e.colorIndex % KartIdentity.PlayerColors.Length];
            id.localPlayerIndex = localHuman ? localHumanIndex : -1;
            id.team = Teams.Pairs ? e.team : -1;      // decided by Teams.Finalize (host / offline)
            id.wingman = Teams.HasRoles && e.wingman;
            // Constructors / relay: both drivers wear the team livery. Red vs Blue: CPUs only.
            if (id.team >= 0 && (Teams.Pairs || !e.isHuman)) id.color = Teams.ColorOf(id.team);

            var input = kart.GetComponent<KartInputHandler>();
            var ai = kart.GetComponent<KartAIInput>();
            var remote = kart.GetComponent<RemoteKartDriver>();

            if (!isLocal)
            {
                // Online kart owned by someone else: driven by snapshots
                if (input != null) input.enabled = false;
                if (ai != null) ai.enabled = false;
                if (remote == null) remote = kart.gameObject.AddComponent<RemoteKartDriver>();
                remote.enabled = true;
            }
            else
            {
                if (remote != null) { remote.enabled = false; Destroy(remote); }
                kart.remoteControlled = false;
                if (kart.sphere != null) kart.sphere.isKinematic = false;

                if (localHuman)
                {
                    if (input == null) input = kart.gameObject.AddComponent<KartInputHandler>();
                    input.enabled = !AutopilotHumans;
                    if (AutopilotHumans) { if (ai == null) ai = kart.gameObject.AddComponent<KartAIInput>(); ai.enabled = true; }
                    else if (ai != null) ai.enabled = false;
                    if (!online && Mode == KartGameMode.SplitScreen && localHumanIndex < joins.Count)
                        input.AssignDevice(joins[localHumanIndex].scheme, joins[localHumanIndex].device);
                    else
                        input.AssignDevice(KartControlScheme.Auto, null);
                    if (kart.GetComponent<KartRumble>() == null) kart.gameObject.AddComponent<KartRumble>();
                    localInputs.Add(input);
                    localHumans.Add(kart);
                    localHumanIndex++;
                }
                else
                {
                    if (input != null) input.enabled = false;
                    if (ai == null) ai = kart.gameObject.AddComponent<KartAIInput>();
                    ai.enabled = true;
                    ai.useGlobalDifficulty = true;
                    ai.ApplyDifficulty();
                    cpuIndex++;
                }
            }

            var holder = kart.GetComponent<KartItemHolder>();
            if (holder == null) holder = kart.gameObject.AddComponent<KartItemHolder>();
            holder.isAI = !e.isHuman;
            holder.currentItem = ItemType.None;

            if (kart.GetComponent<KartAudio>() == null) kart.gameObject.AddComponent<KartAudio>();
            KartNameTag.Attach(kart, e.name, e.isHuman ? id.color : id.team >= 0 ? Color.Lerp(id.color, Color.white, 0.35f) : new Color(0.9f, 0.9f, 0.95f));
            PlayerProfile.UnpackKart(e.kart, out int lookBody, out int lookWheels, out int lookAero);
            CharacterRoster.Apply(kart, e.character, lookBody, lookWheels, lookAero);
            KartPaint.Apply(kart, id.color);
            kart.startTyre = localHuman ? PlayerProfile.Tyre : Tyres.CpuStart(rm.totalLaps, slot);
            kart.FitTyres(kart.startTyre);

            rm.GetGridSlot(slot, out var pos, out var rot);
            kart.inputLocked = true;
            kart.PlaceAt(pos, rot);
            slotKarts.Add(kart);
        }

        SetupCameras(localHumans);
        rm.RefreshKarts();

        if (online) KartNetSession.Instance?.RegisterKarts(slotKarts);
        Constructors.Ensure().ResetSession();
        SafetyCar.Ensure().ResetSession();
        if (rejoin != null) { ResumeAfterRejoin(rejoin); return; }
        // Constructors: the lead-driver roulette first, then qualifying (if enabled) and the countdown
        if (Teams.HasRoles) LeadDraw.Show(slotKarts, () => { if (!InMenu) rm.RestartRace(); });
        else rm.RestartRace();
    }

    /// Online rejoin: the race is already running; the kart comes back at its last checkpoint.
    void ResumeAfterRejoin(RejoinState st)
    {
        var rm = RaceManager.Instance;
        rm.GridPosition.Clear();
        for (int i = 0; i < slotKarts.Count; i++) rm.GridPosition[slotKarts[i]] = i + 1;
        if (st.gpTotals.Count > 0)
        {
            GrandPrix.Race = st.gpRace;
            GrandPrix.Total.Clear();
            foreach (var kv in st.gpTotals) GrandPrix.Total[kv.Key] = kv.Value;
        }
        rm.ResumeRace(st.clock);
        var kart = st.slot >= 0 && st.slot < slotKarts.Count ? slotKarts[st.slot] : null;
        if (kart == null) return;
        var lt = rm.GetLap(kart);
        if (lt != null) lt.Restore(st.lap, st.next, st.lapTime, st.best);
        kart.FitTyres(st.compound);
        kart.tireWear = st.wear;
        // Last checkpoint passed (the finish line when the lap had just started)
        var path = AIWaypointPath.Get();
        var cpm = CheckpointManager.Instance;
        if (path != null && cpm != null && cpm.checkpoints != null && cpm.checkpoints.Length > 0)
        {
            int n = cpm.checkpoints.Length;
            var cp = cpm.checkpoints[((st.next - 1) % n + n) % n];
            int hint = -1;
            float d = path.Project(cp.transform.position, ref hint, out _, out _) + 4f;
            Vector3 p = path.GetPointAtDistance(d);
            Vector3 t = path.GetTangentAtDistance(d); t.y = 0f;
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, ~(1 << 6), QueryTriggerInteraction.Ignore)) p = hit.point;
            kart.PlaceAt(p + Vector3.up * 0.9f, Quaternion.LookRotation(t.sqrMagnitude > 0.01f ? t : Vector3.forward));
        }
        foreach (var cam in FindObjectsByType<KartCamera>()) cam.Snap();
        kart.inputLocked = false;
        foreach (var hud in FindObjectsByType<RaceHUD>()) hud.ShowBanner("BACK IN THE RACE!", new Color(0.35f, 1f, 0.5f), 2.6f);
    }

    GameObject Clone(GameObject template)
    {
        // Clone the kart in its original shape (its body/wheels look is restored right after)
        var tv = template.GetComponentInChildren<VehicleController>(true);
        bool customised = KartLook.Current(tv, out int lookBody, out int lookWheels, out int lookAero);
        if (customised) KartLook.Reset(tv);
        bool wasActive = template.activeSelf;
        template.SetActive(false);              // clone inactive, configure, then enable
        var clone = Instantiate(template);
        template.SetActive(wasActive);
        if (customised) KartLook.Apply(tv, lookBody, lookWheels, lookAero);
        spawned.Add(clone);
        return clone;
    }

    void ClearSpawned()
    {
        foreach (var go in spawned) if (go != null) Destroy(go);
        spawned.Clear();
        foreach (var c in extraCams) if (c != null) Destroy(c.gameObject);
        extraCams.Clear();
        foreach (var hud in FindObjectsByType<RaceHUD>())
            if (hud != mainHud) Destroy(hud.gameObject);
    }

    void SetupCameras(List<VehicleController> humans)
    {
        int n = Mathf.Max(1, humans.Count);
        Rect[] rects = ViewportRects(n);

        for (int i = 0; i < humans.Count; i++)
        {
            Camera cam;
            if (i == 0) cam = mainCam;
            else
            {
                cam = Instantiate(mainCam.gameObject).GetComponent<Camera>();
                cam.name = $"Camera P{i + 1}";
                foreach (var l in cam.GetComponents<AudioListener>()) Destroy(l);
                foreach (var b in cam.GetComponents<MonoBehaviour>())
                    if (b != null && b.GetType().Name == "CinemachineBrain") Destroy(b);
                foreach (Transform child in cam.transform) Destroy(child.gameObject); // old speed streaks
                extraCams.Add(cam);
            }
            cam.rect = rects[i];
            var kc = cam.GetComponent<KartCamera>();
            if (kc == null) kc = cam.gameObject.AddComponent<KartCamera>();
            kc.enabled = true;
            kc.SetTarget(humans[i].transform);

            var id = KartIdentity.For(humans[i]);
            string label = humans.Count > 1 ? $"P{i + 1}" : "";
            if (i == 0 && mainHud != null) mainHud.Bind(humans[i], cam, label, id.color);
            else
            {
                var hudGo = new GameObject($"HUD P{i + 1}");
                var canvas = UIFactory.CreateCanvas("Canvas", 5 + i);
                canvas.transform.SetParent(hudGo.transform, false);
                var hud = hudGo.AddComponent<RaceHUD>();
                hud.Bind(humans[i], cam, label, id.color);
            }
        }

        if (humans.Count == 0 && mainKartCam != null && slotKarts.Count > 0)
        {
            // Spectating (should not happen, but keep a valid view)
            mainCam.rect = new Rect(0, 0, 1, 1);
            mainKartCam.SetTarget(slotKarts[0].transform);
        }
    }

    static Rect[] ViewportRects(int n)
    {
        switch (n)
        {
            case 1: return new[] { new Rect(0, 0, 1, 1) };
            case 2: return new[] { new Rect(0, 0.5f, 1, 0.5f), new Rect(0, 0, 1, 0.5f) };
            default:
                return new[]
                {
                    new Rect(0, 0.5f, 0.5f, 0.5f), new Rect(0.5f, 0.5f, 0.5f, 0.5f),
                    new Rect(0, 0, 0.5f, 0.5f),    new Rect(0.5f, 0, 0.5f, 0.5f)
                };
        }
    }

    /// Roster for offline modes: CPUs first on the grid, humans at the back (Mario Kart style).
    static int CpuCharacter(int i) => CharacterRoster.Count > 0 ? (i * 2 + 1) % CharacterRoster.Count : 0;

    /// CPU colours avoid the colours chosen by humans.
    static byte FreeColor(HashSet<int> used, int start)
    {
        int n = KartIdentity.PlayerColors.Length;
        for (int k = 0; k < n; k++) { int c = (start + k) % n; if (!used.Contains(c)) { used.Add(c); return (byte)c; } }
        return (byte)(start % n);
    }

    List<RosterEntry> OfflineRoster(int humans)
    {
        var list = new List<RosterEntry>();
        var wishes = new List<int>();
        for (int i = 0; i < humans; i++) wishes.Add(humans > 1 && i < joins.Count ? joins[i].team : PlayerProfile.Team);
        int total = Mathf.Clamp(Teams.GridSize(Mathf.Max(TotalRacers, humans), wishes), 1, MaxRacers);
        int cpus = total - humans;
        var used = new HashSet<int>();
        var humanEntries = new List<RosterEntry>();
        for (int i = 0; i < humans; i++)
        {
            bool split = humans > 1 && i < joins.Count;
            int chr = split ? joins[i].character : PlayerProfile.Character;
            int col = split ? joins[i].color : PlayerProfile.ColorIndex;
            ushort look = split ? PlayerProfile.PackKart(joins[i].body, joins[i].wheels) : PlayerProfile.MyLook();
            used.Add(col);
            string nm = humans > 1 ? $"P{i + 1}" : PlayerProfile.Name;
            humanEntries.Add(new RosterEntry { name = nm, isHuman = true, owner = 0, colorIndex = (byte)col, character = (byte)chr, kart = look, team = (sbyte)wishes[i] });
        }
        for (int i = 0; i < cpus; i++)
            list.Add(new RosterEntry { name = CpuNames[i % CpuNames.Length], isHuman = false, owner = 0, colorIndex = FreeColor(used, 4 + i), character = (byte)CpuCharacter(i), kart = CpuKart(i), team = -1 });
        list.AddRange(humanEntries);
        Teams.Finalize(list, System.Environment.TickCount);
        return list;
    }

    /// Online roster: CPUs first on the grid, then humans in join order.
    /// CPU vehicles: a varied but deterministic mix (same on every online machine).
    static ushort CpuKart(int i)
    {
        // Every CPU on a different garage kart, with the kart's own wheels and no bolt-on aero
        return PlayerProfile.PackKart((i * 4 + 1) % KartLook.Bodies.Length, 0, 0);
    }

    public static List<RosterEntry> OnlineRoster(List<NetPlayer> players)
    {
        var list = new List<RosterEntry>();
        var wishes = new List<int>();
        foreach (var p in players) wishes.Add(p.team);
        int total = Mathf.Clamp(Teams.GridSize(Mathf.Max(TotalRacers, players.Count), wishes), 1, MaxRacers);
        int cpus = total - players.Count;
        var used = new HashSet<int>();
        foreach (var p in players) used.Add(p.color);
        for (int i = 0; i < cpus; i++)
            list.Add(new RosterEntry { name = CpuNames[i % CpuNames.Length], isHuman = false, owner = 0, colorIndex = FreeColor(used, 4 + i), character = (byte)CpuCharacter(i), kart = CpuKart(i), team = -1 });
        foreach (var p in players)
            list.Add(new RosterEntry { name = p.name, isHuman = true, owner = p.id, colorIndex = p.color, character = p.character, kart = p.kart, team = (sbyte)p.team });
        Teams.Finalize(list, System.Environment.TickCount);      // the host draws; the result is sent to everyone
        return list;
    }

    // ════════════════════════════════════════════════════════════
    //  Update: menus, lobby joins, pause, menu camera
    // ════════════════════════════════════════════════════════════
    void Update()
    {
        GameVideo.Tick(InMenu || paused);
        if (InMenu) OrbitMenuCamera();

        if (lobbyPanel != null && lobbyPanel.activeSelf) UpdateLobby();
        EnsureMenuFocus();
        UpdateMainShortcuts();
        UpdateGarageInput();
        UpdateControlsTester();
        UpdateOnlineInput();
        bool backPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        foreach (var pad in Gamepad.all) if (pad.buttonEast.wasPressedThisFrame) backPressed = true;
        if (settingsPanel != null && settingsPanel.activeSelf && backPressed) BackFromSubScreen();
        else if (controlsPanel != null && controlsPanel.activeSelf && backPressed) { CloseControls(); return; }

        // Safety net (Nov 2026: once the standings never showed up after a race): the race is over, no
        // podium is playing, no board after 10 s → show it now
        var rmW = RaceManager.Instance;
        if (!InMenu && rmW != null && rmW.state == RaceState.Finished && resultsPanel != null && !resultsPanel.activeSelf
            && !WinnerCinematic.Playing && !TrackIntro.Running && !waitingClassification && !paused)
        {
            resultsWatch += Time.unscaledDeltaTime;
            if (resultsWatch > 10f) { resultsWatch = 0f; Debug.LogWarning("[KW] results board missing after the race: showing it"); cinematicFor = rmW.GoTime; ShowResults(); }
        }
        else resultsWatch = 0f;

        if (!InMenu && resultsPanel != null && !resultsPanel.activeSelf && !WinnerCinematic.Playing)
        {
            bool pausePressed = false, allEnabled = localInputs.Count > 0;
            foreach (var input in localInputs)
            {
                if (input == null) continue;
                if (!input.enabled) { allEnabled = false; continue; }
                if (input.PausePressed) pausePressed = true;
            }
            // After the line the autopilot drives and the player's input handler is off: read the devices
            // directly so Esc / Start still opens the pause menu (and B / Circle closes it)
            if (!allEnabled)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) pausePressed = true;
                foreach (var pad in Gamepad.all) if (pad.startButton.wasPressedThisFrame || (paused && pad.buttonEast.wasPressedThisFrame)) pausePressed = true;
            }
            // B / Circle closes the pause menu
            if (paused) foreach (var input in localInputs) if (input != null && input.enabled && input.BackPressed) pausePressed = true;
            if (pausePressed) TogglePause();
        }
    }

    float focusCheckAt;

    /// A pad / keyboard player must never be left with nothing selected (then the D-pad and arrows do
    /// nothing): if the focus is lost (startup, a click on empty space, a panel switch), put it back on
    /// the screen's default control.
    void EnsureMenuFocus()
    {
        if (Time.unscaledTime < focusCheckAt) return;
        focusCheckAt = Time.unscaledTime + 0.2f;
        var es = EventSystem.current;
        if (es == null) return;
        var cur = es.currentSelectedGameObject;
        if (cur != null && cur.activeInHierarchy) return;
        if (lobbyPanel != null && lobbyPanel.activeSelf) return;             // the join lobby reads raw input
        GameObject target = null;
        if (paused && pausePanel != null && pausePanel.activeSelf) target = FirstButton(pausePanel);
        else if (controlsPanel != null && controlsPanel.activeSelf) target = FirstButton(controlsPanel);
        else if (settingsPanel != null && settingsPanel.activeSelf) target = FirstButton(settingsPanel);
        else if (garagePanel != null && garagePanel.activeSelf)
            target = driverChips.Count > 0 ? driverChips[Mathf.Clamp(PlayerProfile.Character, 0, driverChips.Count - 1)].gameObject : FirstButton(garagePanel);
        else if (onlinePanel != null && onlinePanel.activeSelf) target = FirstButton(onlinePanel);
        else if (resultsPanel != null && resultsPanel.activeSelf) target = FirstButton(resultsPanel);
        else if (mainPanel != null && mainPanel.activeSelf)
        {
            if (raceSetup != 0 && raceButton != null) target = raceButton.gameObject;
            else if (mainMenuBox != null) { var t = mainMenuBox.Find("Solo"); target = t != null ? t.gameObject : null; }
        }
        if (target != null) es.SetSelectedGameObject(target);
    }

    static GameObject FirstButton(GameObject panel)
    {
        foreach (var b in panel.GetComponentsInChildren<Button>())
            if (b.interactable && b.gameObject.activeInHierarchy && b.navigation.mode != Navigation.Mode.None) return b.gameObject;
        return null;
    }

    int pendingShots; float lastShotDelay;

    System.Collections.IEnumerator ShotAndQuit(string path, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        GroundTest();
        yield return new WaitForSecondsRealtime(0.3f);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(path);
        WriteRenderDiagnostics(path + ".txt");
        yield return null;
        if (--pendingShots > 0 || delay < lastShotDelay) yield break;
        yield return new WaitForSecondsRealtime(1.5f);
        Application.Quit();
    }

    // Dev: -kwgt <mat|unlit|nonan|nofog> isolates why a surface renders wrong in builds
    static void GroundTest()
    {
        var args = System.Environment.GetCommandLineArgs();
        string mode = "";
        for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "-kwgt") mode = args[i + 1];
        if (mode == "") return;
        MeshRenderer ground = null, verge = null;
        foreach (var mr in FindObjectsByType<MeshRenderer>())
        {
            if (mr.name == "GRASS_ground" && mr.gameObject.activeInHierarchy) ground = mr;
            if (mr.name == "GRASS_verge_L" && mr.gameObject.activeInHierarchy) verge = mr;
        }
        if (ground == null) return;
        switch (mode)
        {
            case "mat": if (verge != null) ground.sharedMaterial = verge.sharedMaterial; break;
            case "unlit":
                var u = new Material(Shader.Find("Universal Render Pipeline/Unlit")); u.color = Color.magenta; ground.sharedMaterial = u; break;
            case "nonan":
                foreach (var cam in Camera.allCameras)
                {
                    var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                    if (data != null) { data.stopNaN = false; data.renderPostProcessing = false; }
                }
                break;
            case "nofog": RenderSettings.fog = false; break;
        }
    }

    // Dev: what the build is actually rendering (ground, fog, sky, cameras)
    static void WriteRenderDiagnostics(string file)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"fog={RenderSettings.fog} mode={RenderSettings.fogMode} col={RenderSettings.fogColor} dens={RenderSettings.fogDensity} start={RenderSettings.fogStartDistance} end={RenderSettings.fogEndDistance}");
        sb.AppendLine($"ambient={RenderSettings.ambientMode} sky={RenderSettings.ambientSkyColor} skybox={(RenderSettings.skybox != null ? RenderSettings.skybox.shader.name : "null")}");
        var sun = RenderSettings.sun;
        foreach (var l in FindObjectsByType<Light>())
            if (l.type == LightType.Directional) sb.AppendLine($"dir light {l.name} on={l.isActiveAndEnabled} int={l.intensity} col={l.color} fwd={l.transform.forward} mask={l.cullingMask} shadows={l.shadows} sun={(l == sun)}");
        sb.AppendLine($"ambientProbe(0,0)={RenderSettings.ambientProbe[0, 0]:F3} shadowDist={QualitySettings.shadowDistance}");
        foreach (var cam in Camera.allCameras)
            sb.AppendLine($"cam {cam.name} far={cam.farClipPlane} near={cam.nearClipPlane} clear={cam.clearFlags} pos={cam.transform.position} hdr={cam.allowHDR}");
        foreach (var mr in FindObjectsByType<MeshRenderer>())
        {
            if (!mr.name.StartsWith("GRASS")) continue;
            var mf = mr.GetComponent<MeshFilter>(); var m = mf != null ? mf.sharedMesh : null; var mat = mr.sharedMaterial;
            int bad = 0; Vector3 avgN = Vector3.zero; Vector2 uvMax = Vector2.zero;
            if (m != null) { foreach (var n in m.normals) { if (float.IsNaN(n.x) || n.sqrMagnitude < 0.5f) bad++; avgN += n; } foreach (var uv in m.uv) uvMax = Vector2.Max(uvMax, new Vector2(Mathf.Abs(uv.x), Mathf.Abs(uv.y))); }
            sb.AppendLine($"   avgN={(m != null && m.vertexCount > 0 ? avgN / m.vertexCount : Vector3.zero)} uvMax={uvMax} tangents={(m != null ? m.tangents.Length : 0)} recv={mr.receiveShadows}");
            sb.AppendLine($"{mr.transform.parent?.parent?.name}/{mr.name} active={mr.gameObject.activeInHierarchy} en={mr.enabled} visible={mr.isVisible} bounds={mr.bounds.center}/{mr.bounds.size} " +
                $"verts={(m != null ? m.vertexCount : -1)} badN={bad} shader={(mat != null ? mat.shader.name : "null")} supported={(mat != null && mat.shader.isSupported)} passes={(mat != null ? mat.passCount : 0)} " +
                $"kw={(mat != null ? string.Join(",", mat.shaderKeywords) : "")} tex={(mat != null && mat.mainTexture != null ? mat.mainTexture.width : 0)} col={(mat != null ? mat.color : Color.clear)} probes={mr.lightProbeUsage}");
        }
        try { System.IO.File.WriteAllText(file, sb.ToString()); } catch { }
    }

    // Dev: put the local human 30 m before obstacle n (screenshots of the hazards)
    System.Collections.IEnumerator LookAtHazard(int n)
    {
        while (RaceManager.Instance == null || RaceManager.Instance.state != RaceState.Racing) yield return null;
        yield return new WaitForSeconds(1f);
        var list = new List<TrackHazard>(FindObjectsByType<TrackHazard>());
        list.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
        var path = AIWaypointPath.Get();
        if (list.Count == 0 || path == null) yield break;
        var h = list[n % list.Count];
        int hint = -1;
        float d = path.Project(h.GetComponentInChildren<Renderer>().bounds.center, ref hint, out _, out _);
        Vector3 p = path.GetPointAtDistance(d - 30f), t = path.GetTangentAtDistance(d - 30f);
        foreach (var id in KartIdentity.All)
            if (id.IsLocalHuman) { id.Vehicle.PlaceAt(p + Vector3.up * 1.2f, Quaternion.LookRotation(new Vector3(t.x, 0f, t.z))); }
        foreach (var cam in FindObjectsByType<KartCamera>()) cam.Snap();
    }

    /// Test flag -kwpad n: the player stops 14 m before boost pad n (boost pad look checks).
    System.Collections.IEnumerator LookAtPad(int n)
    {
        while (RaceManager.Instance == null || RaceManager.Instance.state != RaceState.Racing) yield return null;
        yield return new WaitForSeconds(1f);
        var list = new List<BoostPad>(FindObjectsByType<BoostPad>());
        list.Sort((x, y) => x.transform.position.x.CompareTo(y.transform.position.x));
        var path = AIWaypointPath.Get();
        if (list.Count == 0 || path == null) yield break;
        var pad = list[n % list.Count];
        int hint = -1;
        float d = path.Project(pad.transform.position, ref hint, out _, out _);
        Vector3 p = path.GetPointAtDistance(d - 14f), t = path.GetTangentAtDistance(d - 14f);
        foreach (var id in KartIdentity.All)
            if (id.IsLocalHuman) { id.Vehicle.PlaceAt(p + Vector3.up * 1.2f, Quaternion.LookRotation(new Vector3(t.x, 0f, t.z))); }
        foreach (var cam in FindObjectsByType<KartCamera>()) cam.Snap();
    }

    /// Test: put the player 25 m before the shortcut entrance (0) or exit (1), looking at it.
    System.Collections.IEnumerator LookAtShortcut(int which)
    {
        while (RaceManager.Instance == null || RaceManager.Instance.state != RaceState.Racing) yield return null;
        yield return new WaitForSeconds(0.5f);
        var track = TrackSelector.Active;
        var path = AIWaypointPath.Get();
        Debug.Log("[KW] shortcut " + (track != null ? track.trackName + " " + track.ShortcutReport : "none"));
        if (track == null || !track.HasShortcut || path == null) yield break;
        Vector3 from = which == 0 ? track.ShortcutStart : track.ShortcutEnd, to = which == 0 ? track.ShortcutEnd : track.ShortcutStart;
        Vector3 dir = to - from; dir.y = 0f; dir.Normalize();
        Vector3 p = from - dir * 14f;
        if (Physics.Raycast(p + Vector3.up * 10f, Vector3.down, out RaycastHit hit, 30f, ~(1 << 6), QueryTriggerInteraction.Ignore)) p = hit.point;
        foreach (var id in KartIdentity.All)
            if (id.IsLocalHuman) { id.Vehicle.PlaceAt(p + Vector3.up * 1.2f, Quaternion.LookRotation(dir)); id.Vehicle.inputLocked = true; }
        foreach (var cam in FindObjectsByType<KartCamera>()) cam.Snap();
    }

    /// Test flag -kwbounce: the local kart drives the saltarina route on its own; the log traces it.
    System.Collections.IEnumerator BounceTest()
    {
        while (RaceManager.Instance == null || RaceManager.Instance.state != RaceState.Racing) yield return null;
        yield return new WaitForSeconds(0.5f);
        var track = TrackSelector.Active;
        Debug.Log("[KW] bounce " + (track != null ? track.trackName + " " + track.BounceReport : "none"));
        if (track == null || !track.HasBounceRoute) yield break;
        Vector3 dir = track.BounceEnd - track.BounceStart; dir.y = 0f; dir.Normalize();
        Vector3 p = track.BounceStart - dir * 16f;
        if (Physics.Raycast(p + Vector3.up * 10f, Vector3.down, out RaycastHit hit, 30f, ~(1 << 6), QueryTriggerInteraction.Ignore)) p = hit.point;
        VehicleController kart = null;
        foreach (var id in KartIdentity.All) if (id.IsLocalHuman) kart = id.Vehicle;
        if (kart == null) yield break;
        var input = kart.GetComponent<KartInputHandler>();
        if (input != null) input.enabled = false;
        kart.PlaceAt(p + Vector3.up * 1.2f, Quaternion.LookRotation(dir));
        foreach (var cam in FindObjectsByType<KartCamera>()) cam.Snap();
        yield return null;
        kart.sphere.linearVelocity = dir * 27f;
        float maxY = -999f, t0 = Time.time;
        while (Time.time - t0 < 5f)
        {
            kart.throttleHeld = true; kart.steerInput = 0f;
            maxY = Mathf.Max(maxY, kart.sphere.position.y);
            yield return new WaitForFixedUpdate();
        }
        Vector3 end = kart.sphere.position;
        Debug.Log($"[KW] bounce trace: rise {maxY - p.y:F1} m, end {Vector3.Distance(end, track.BounceEnd):F1} m from the exit, along {Vector3.Dot(end - p, dir):F0} m, speed {kart.currentSpeedKmh:F0} km/h");
        if (input != null) input.enabled = true;
    }

    System.Collections.IEnumerator WriteJoinCode(string file, bool autostart)
    {
        float t = 0f;
        while (string.IsNullOrEmpty(Session().JoinCode) && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
        try { System.IO.File.WriteAllText(file, string.IsNullOrEmpty(Session().JoinCode) ? "FAILED" : Session().JoinCode); } catch { }
        if (autostart && !string.IsNullOrEmpty(Session().JoinCode)) Invoke(nameof(HostStart), 14f);
    }

    System.Collections.IEnumerator JoinFromFile(string file)
    {
        float t = 0f;
        while (!System.IO.File.Exists(file) && t < 40f) { t += Time.unscaledDeltaTime; yield return null; }
        if (!System.IO.File.Exists(file)) yield break;
        string code = System.IO.File.ReadAllText(file).Trim();
        if (code != "FAILED") Session().JoinRelay(code, PlayerName);
    }

    // Dev: the local human sends quick radio message n a few seconds after GO
    System.Collections.IEnumerator QuickAfterGo(int n)
    {
        while (RaceManager.Instance == null || RaceManager.Instance.state != RaceState.Racing) yield return null;
        yield return new WaitForSeconds(3f);
        foreach (var id in KartIdentity.All) if (id.IsLocalHuman) id.Vehicle.quickChat = n;
    }

    // Dev: the local human asks for a pit stop (soft tyres) right after GO
    /// Test flag -kwwear 0..1: the local human's tyres start this worn (tyre card / pit advice shots).
    System.Collections.IEnumerator WearAfterGo(float wear)
    {
        while (RaceManager.Instance == null || RaceManager.Instance.state != RaceState.Racing) yield return null;
        foreach (var id in KartIdentity.All) if (id.IsLocalHuman) id.Vehicle.tireWear = Mathf.Clamp01(wear);
    }

    System.Collections.IEnumerator PitAfterGo()
    {
        while (RaceManager.Instance == null || RaceManager.Instance.state != RaceState.Racing) yield return null;
        yield return new WaitForSeconds(2f);
        foreach (var id in KartIdentity.All) if (id.IsLocalHuman) PitStop.For(id.Vehicle).Request(TyreCompound.Soft);
    }

    /// -kwpitshot <png>: screenshots of the local kart's pit stop (in the box, during the crew combo), then quit.
    System.Collections.IEnumerator PitShots(string png)
    {
        while (RaceManager.Instance == null || RaceManager.Instance.state != RaceState.Racing) yield return null;
        PitStop pit = null;
        foreach (var id in KartIdentity.All) if (id.IsLocalHuman) pit = PitStop.For(id.Vehicle);
        if (pit == null) yield break;
        pit.Request(TyreCompound.Soft);
        while (pit.phase != PitStop.Phase.Choosing && pit.phase != PitStop.Phase.Stopped) yield return null;
        yield return new WaitForSeconds(1.2f);
        ScreenCapture.CaptureScreenshot(png.Replace(".png", "_box.png"));
        while (pit.phase != PitStop.Phase.Stopped) yield return null;
        yield return new WaitForSeconds(1.05f);
        ScreenCapture.CaptureScreenshot(png.Replace(".png", "_combo.png"));
        while (pit.ComboActive) yield return null;
        yield return new WaitForSeconds(0.3f);
        ScreenCapture.CaptureScreenshot(png.Replace(".png", "_done.png"));
        while (pit.phase == PitStop.Phase.Stopped) yield return null;
        yield return new WaitForSeconds(1.5f);
        ScreenCapture.CaptureScreenshot(png);
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    System.Collections.IEnumerator DriftTelemetryAfterGo(string dir)
    {
        while (RaceManager.Instance.state != RaceState.Racing) yield return null;
        VehicleController player = null;
        foreach (var id in KartIdentity.All) if (id.IsLocalHuman) player = id.Vehicle;
        var tel = KartTelemetry.Run(player, dir, new Vector3(1300f, -0.25f, -60f));
        while (tel != null && !tel.Done) yield return null;
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    System.Collections.IEnumerator QuitWhenFileExists(string path)
    {
        while (!System.IO.File.Exists(path)) yield return new WaitForSecondsRealtime(1f);
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    /// Fills the split-screen lobby with keyboard players (screenshot tests).
    void StartSplitScreenPreviewJoins()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        Join(KartControlScheme.KeyboardWASD, kb, "Keyboard WASD");
        Join(KartControlScheme.KeyboardArrows, kb, "Keyboard Arrows");
    }

    void OrbitMenuCamera()
    {
        if (mainCam == null || RaceManager.Instance == null) return;
        if (mainKartCam != null) mainKartCam.enabled = false;
        mainCam.rect = new Rect(0, 0, 1, 1);
        if (GarageStage.Shown) { GarageStage.Get().PlaceCamera(mainCam, !garageMode); return; }   // the workshop set
        var kart = PreviewKart();
        Vector3 centre;
        if (kart != null) centre = kart.transform.position;
        else RaceManager.Instance.GetGridSlot(2, out centre, out _);
        // Garage: closer turntable the player can spin; elsewhere a slow orbit
        if (garageMode) orbitAngle += garageIdle > 2f ? Time.unscaledDeltaTime * 10f : 0f;
        else orbitAngle += Time.unscaledDeltaTime * 14f;
        float yaw = orbitAngle + (garageMode ? garageYaw : 0f);
        Vector3 offset = Quaternion.Euler(0f, yaw, 0f) * (garageMode ? new Vector3(0f, 1.9f, -5.6f) : new Vector3(0f, 2.4f, -7.6f));
        Vector3 camPos = centre + offset;
        Vector3 right = Vector3.Cross(Vector3.up, (centre - camPos).normalized);
        // Kart sits on the right of the screen (menu cards on the left)
        Vector3 look = garageMode ? centre - Vector3.up * 0.6f - right * 1.5f : centre - Vector3.up * 1.6f - right * 2.6f;
        if (garageMode) { mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, camPos, Time.unscaledDeltaTime * 6f); }
        mainCam.transform.position = Vector3.Lerp(mainCam.transform.position, camPos, Time.unscaledDeltaTime * 3f);
        mainCam.transform.rotation = Quaternion.Slerp(mainCam.transform.rotation, Quaternion.LookRotation(look - mainCam.transform.position), Time.unscaledDeltaTime * 4f);
        if (mainCam.fieldOfView > 55f) mainCam.fieldOfView = Mathf.Lerp(mainCam.fieldOfView, 50f, Time.unscaledDeltaTime * 2f);
    }

    // ── Split-screen join lobby ────────────────────────────────
    void UpdateLobby()
    {
        EventSystem.current?.SetSelectedGameObject(null);   // South/Enter must join, not click buttons
        var kb = Keyboard.current;

        foreach (var pad in Gamepad.all)
        {
            int idx = joins.FindIndex(j => j.device == pad);
            if (idx < 0 && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame) && joins.Count < 4)
                Join(KartControlScheme.Gamepad, pad, PadName(pad));
            else if (idx >= 0 && pad.buttonEast.wasPressedThisFrame) { joins.RemoveAt(idx); RefreshLobby(); }
            else if (idx >= 0 && pad.startButton.wasPressedThisFrame && Time.frameCount > lobbyJoinFrame + 1) StartSplitScreen();
            else if (idx >= 0)
            {
                if (pad.dpad.right.wasPressedThisFrame) CycleJoin(idx, 1, 0);
                if (pad.dpad.left.wasPressedThisFrame)  CycleJoin(idx, -1, 0);
                if (pad.rightShoulder.wasPressedThisFrame) CycleJoinKart(idx, 1, 0);
                if (pad.leftShoulder.wasPressedThisFrame)  CycleJoinKart(idx, -1, 0);
                if (pad.rightTrigger.wasPressedThisFrame)  CycleJoinKart(idx, 0, 1);
                if (pad.leftTrigger.wasPressedThisFrame)   CycleJoinKart(idx, 0, -1);
                if (pad.dpad.up.wasPressedThisFrame)   CycleJoin(idx, 0, 1);
                if (pad.dpad.down.wasPressedThisFrame) CycleJoin(idx, 0, -1);
                if (pad.buttonNorth.wasPressedThisFrame) CycleJoinTeam(idx);
            }
        }

        if (kb != null)
        {
            bool wasd = joins.Exists(j => j.scheme == KartControlScheme.KeyboardWASD);
            bool arrows = joins.Exists(j => j.scheme == KartControlScheme.KeyboardArrows);
            if (!wasd && kb.spaceKey.wasPressedThisFrame && joins.Count < 4) Join(KartControlScheme.KeyboardWASD, kb, "Keyboard WASD");
            if (!arrows && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && joins.Count < 4) Join(KartControlScheme.KeyboardArrows, kb, "Keyboard Arrows");
            int w = joins.FindIndex(j => j.scheme == KartControlScheme.KeyboardWASD);
            if (w >= 0)
            {
                if (kb.dKey.wasPressedThisFrame) CycleJoin(w, 1, 0);
                if (kb.aKey.wasPressedThisFrame) CycleJoin(w, -1, 0);
                if (kb.wKey.wasPressedThisFrame) CycleJoin(w, 0, 1);
                if (kb.sKey.wasPressedThisFrame) CycleJoin(w, 0, -1);
                if (kb.eKey.wasPressedThisFrame) CycleJoinKart(w, 1, 0);
                if (kb.qKey.wasPressedThisFrame) CycleJoinKart(w, -1, 0);
                if (kb.cKey.wasPressedThisFrame) CycleJoinKart(w, 0, 1);
                if (kb.zKey.wasPressedThisFrame) CycleJoinKart(w, 0, -1);
                if (kb.tKey.wasPressedThisFrame) CycleJoinTeam(w);
            }
            int ar = joins.FindIndex(j => j.scheme == KartControlScheme.KeyboardArrows);
            if (ar >= 0)
            {
                if (kb.rightArrowKey.wasPressedThisFrame) CycleJoin(ar, 1, 0);
                if (kb.leftArrowKey.wasPressedThisFrame)  CycleJoin(ar, -1, 0);
                if (kb.upArrowKey.wasPressedThisFrame)    CycleJoin(ar, 0, 1);
                if (kb.downArrowKey.wasPressedThisFrame)  CycleJoin(ar, 0, -1);
                if (kb.pageUpKey.wasPressedThisFrame)     CycleJoinKart(ar, 1, 0);
                if (kb.pageDownKey.wasPressedThisFrame)   CycleJoinKart(ar, -1, 0);
                if (kb.homeKey.wasPressedThisFrame)       CycleJoinKart(ar, 0, 1);
                if (kb.endKey.wasPressedThisFrame)        CycleJoinKart(ar, 0, -1);
                if (kb.slashKey.wasPressedThisFrame)      CycleJoinTeam(ar);
            }
            if (kb.tabKey.wasPressedThisFrame) StartSplitScreen();
            if (kb.escapeKey.wasPressedThisFrame) { joins.Clear(); ShowMain(); }
        }
    }

    void CycleJoin(int idx, int charDelta, int colorDelta)
    {
        var j = joins[idx];
        int n = Mathf.Max(1, CharacterRoster.Count);
        j.character = ((j.character + charDelta) % n + n) % n;
        if (colorDelta != 0)
        {
            for (int k = 0; k < 8; k++)
            {
                j.color = ((j.color + colorDelta) % 8 + 8) % 8;
                int me = idx; int col = j.color;
                if (!joins.Exists(o => joins.IndexOf(o) != me && o.color == col)) break;   // keep colours unique
            }
        }
        joins[idx] = j;
        if (idx == 0 && joins.Count > 0) PreviewOnPlayerKart(j.character, j.color, j.body, j.wheels);
        RefreshLobby();
    }

    void CycleJoinTeam(int idx)
    {
        if (!Teams.HasRoles) return;
        var j = joins[idx];
        for (int k = 1; k <= Teams.Count; k++)
        {
            int t = (j.team + k) % Teams.Count;
            int me = idx;
            if (joins.FindAll(o => joins.IndexOf(o) != me && o.team == t).Count < 2) { j.team = t; break; }   // 2 seats per team
        }
        joins[idx] = j;
        Sfx.Play("RouletteTick", 0.4f);
        RefreshLobby();
    }

    void CycleJoinKart(int idx, int bodyDelta, int wheelDelta)
    {
        var j = joins[idx];
        int nb = KartLook.Bodies.Length, nw = KartLook.WheelSets.Length;
        j.body = ((j.body + bodyDelta) % nb + nb) % nb;
        j.wheels = ((j.wheels + wheelDelta) % nw + nw) % nw;
        joins[idx] = j;
        if (idx == 0) PreviewOnPlayerKart(j.character, j.color, j.body, j.wheels);
        RefreshLobby();
    }

    void Join(KartControlScheme scheme, InputDevice device, string label)
    {
        int i = joins.Count;
        int chr = i == 0 ? PlayerProfile.Character : (PlayerProfile.Character + i) % Mathf.Max(1, CharacterRoster.Count);
        int col = i == 0 ? PlayerProfile.ColorIndex : i;
        while (joins.Exists(o => o.color == col)) col = (col + 1) % 8;
        int team = i < 2 ? PlayerProfile.Team : (PlayerProfile.Team + 1) % Teams.Count;     // P1 + P2 team-mates by default
        joins.Add(new LocalJoin { scheme = scheme, device = device, label = label, character = chr, color = col, team = team,
                                  body = i == 0 ? PlayerProfile.Body : (PlayerProfile.Body + i * 3) % KartLook.Bodies.Length, wheels = i == 0 ? PlayerProfile.Wheels : 0 });
        lobbyJoinFrame = Time.frameCount;
        if (device is Gamepad gp) { gp.SetMotorSpeeds(0.3f, 0.3f); Invoke(nameof(StopAllRumble), 0.2f); }
        RefreshLobby();
    }

    void StopAllRumble() { foreach (var p in Gamepad.all) p.SetMotorSpeeds(0f, 0f); }

    static string PadName(Gamepad pad)
    {
        string n = pad.GetType().Name;
        if (n.Contains("DualSense")) return "DualSense";
        if (n.Contains("DualShock")) return "DualShock";
        if (n.Contains("Switch")) return "Switch Pro";
        if (n.Contains("XInput") || n.Contains("Xbox")) return "Xbox";
        return string.IsNullOrEmpty(pad.displayName) ? "Gamepad" : pad.displayName;
    }

    void RefreshLobby()
    {
        if (lobbySlots == null) return;
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 4; i++)
        {
            if (i < joins.Count)
            {
                var j = joins[i];
                string hex = ColorUtility.ToHtmlStringRGB(KartIdentity.PlayerColors[j.color % 8]);
                var racer = CharacterRoster.Get(j.character);
                string rn = racer != null ? $"{racer.name.ToUpper()}  <size=70%>{KartLook.GetBody(j.body).name} / {KartLook.GetWheels(j.wheels).name}</size>" : "";
                string tm = Teams.HasRoles ? $"   <size=70%><color=#{Teams.Hex(j.team)}><b>{Teams.NameOf(j.team)}</b></color></size>" : "";
                sb.Append($"<color=#{hex}>P{i + 1}  {rn}</color>{tm}   <size=70%><color=#AAAAAA>{j.label}</color></size>\n");
            }
            else sb.Append($"<color=#666677>P{i + 1}   press A / Cross / SPACE / ENTER</color>\n");
        }
        lobbySlots.text = sb.ToString();
    }

    // ════════════════════════════════════════════════════════════
    //  Mode entry points
    // ════════════════════════════════════════════════════════════
    /// Chooses the circuit for a new session: starts a Grand Prix when TRACK = GRAND PRIX.
    int PrepareTrack()
    {
        if (TrackIndex < 0 && TrackSelector.GeneratedCount > 0)
        {
            GrandPrix.Begin();
            return GrandPrix.TrackForRace(0);
        }
        GrandPrix.Stop();
        return Mathf.Max(0, TrackIndex);
    }

    void StartSolo()
    {
        Mode = KartGameMode.Solo;
        joins.Clear();
        BuildRace(OfflineRoster(1), 0, false, Laps, Difficulty, PrepareTrack());
    }

    /// Starts split-screen with keyboard halves + connected gamepads (tests / -kwsplit N).
    public void StartSplitScreenAuto(int players)
    {
        joins.Clear();
        var kb = Keyboard.current;
        if (kb != null) joins.Add(new LocalJoin { scheme = KartControlScheme.KeyboardWASD, device = kb, label = "Keyboard WASD", team = PlayerProfile.Team });
        if (kb != null && joins.Count < players) joins.Add(new LocalJoin { scheme = KartControlScheme.KeyboardArrows, device = kb, label = "Keyboard Arrows", team = PlayerProfile.Team });
        foreach (var pad in Gamepad.all)
            if (joins.Count < players) joins.Add(new LocalJoin { scheme = KartControlScheme.Gamepad, device = pad, label = PadName(pad), team = (PlayerProfile.Team + 1) % Teams.Count });
        StartSplitScreen();
    }

    void StartSplitScreen()
    {
        if (joins.Count == 0) return;
        Mode = KartGameMode.SplitScreen;
        BuildRace(OfflineRoster(joins.Count), 0, false, Laps, Difficulty, PrepareTrack());
    }

    public void Rematch()
    {
        if (Mode == KartGameMode.Online)
        {
            if (KartNetSession.Instance != null && KartNetSession.Instance.IsHost) KartNetSession.Instance.HostRestart();
            return;
        }
        HideAllPanels();
        Time.timeScale = 1f;
        paused = false;
        RaceManager.Instance.RestartRace();
    }

    /// Called by KartNetSession on every peer when the host restarts.
    public void OnNetworkRestart()
    {
        HideAllPanels();
        RaceManager.Instance.RestartRace();
    }

    // ── Grand Prix flow ──
    void NextRace()
    {
        if (!GrandPrix.Active) return;
        int track = GrandPrix.IsLastRace ? GrandPrix.PrepareNextCup() : GrandPrix.TrackForRace(GrandPrix.Race + 1);
        if (GrandPrix.IsLastRace && Mode != KartGameMode.Online) { GrandPrix.Begin(); GoToRace(track, true); return; }  // play the cup again
        if (Mode == KartGameMode.Online)
        {
            if (KartNetSession.Instance != null && KartNetSession.Instance.IsHost) KartNetSession.Instance.HostNextRace(track);
            return;
        }
        GrandPrix.Next();
        GoToRace(track, false);
    }

    /// Called by KartNetSession on every peer when the host moves to the next cup race.
    public void OnNetworkNextRace(int track)
    {
        bool fresh = !GrandPrix.Active || GrandPrix.IsLastRace;
        if (fresh) GrandPrix.Begin(); else GrandPrix.Next();
        GoToRace(track, fresh);
    }

    void GoToRace(int track, bool freshCup)
    {
        HideAllPanels();
        Time.timeScale = 1f;
        paused = false;
        TrackSelector.Apply(track);
        // Cup leader starts at the back of the grid, last place at the front
        RaceManager.Instance.RestartRace(freshCup ? null : (System.Comparison<VehicleController>)((a, b) =>
            GrandPrix.PointsOf(KartIdentity.For(a).displayName).CompareTo(GrandPrix.PointsOf(KartIdentity.For(b).displayName))));
    }

    /// Back to the main menu in place. (Reloading the scene left the game without
    /// a menu: the runtime managers are only bootstrapped once, at startup.)
    public void BackToMenu()
    {
        LeadDraw.Cancel();
        TrackIntro.Cancel();
        WinnerCinematic.Cancel();
        Time.timeScale = 1f;
        paused = false;
        bool wasOnline = Mode == KartGameMode.Online;
        // Network first: no snapshot / event may touch the karts while they are torn down
        try { if (KartNetSession.Instance != null) KartNetSession.Instance.Shutdown(); }
        catch (System.Exception e) { Debug.LogWarning("[KW] leave session: " + e); }
        if (wasOnline) { Mode = KartGameMode.None; Teams.Mode = Teams.Sanitize(PlayerPrefs.GetInt("kw_teams", 0)); }
        GrandPrix.Stop();
        StopAllRumble();
        Weather.Stop();
        var rm = RaceManager.Instance;
        try { if (rm != null) rm.StopRace(); }
        catch (System.Exception e) { Debug.LogWarning("[KW] stop race: " + e); }

        // Remove race clones, split-screen cameras and extra HUDs; keep only the preview kart
        ClearSpawned();
        slotKarts.Clear();
        localInputs.Clear();
        joins.Clear();
        foreach (var v in FindObjectsByType<VehicleController>(FindObjectsInactive.Include))
        {
            var root = v.transform.parent != null ? v.transform.parent.gameObject : v.gameObject;
            if (spawned.Contains(root)) continue;
            root.SetActive(root == playerTemplate);
            v.inputLocked = true;
        }
        if (mainCam != null) mainCam.rect = new Rect(0, 0, 1, 1);
        if (mainHud != null) mainHud.gameObject.SetActive(true);
        if (rm != null) rm.RefreshKarts();

        int preview = TrackIndex < 0 ? GrandPrix.TrackForRace(0) : TrackIndex;
        TrackSelector.Preview(preview);
        ShowMain();
    }

    /// Called by KartNetSession when the connection drops.
    public void OnNetworkLost(string reason)
    {
        if (Mode == KartGameMode.Online && !InMenu)
        {
            // Leave the race cleanly, then offer the way back: the host keeps the slot
            BackToMenu();
            ShowOnline(false);
            SetOnlineStatus($"<color=#FF9A50>Connection lost:</color> {reason}\nPress JOIN with the same code and name to get back into the race - your kart waits at its last checkpoint.");
        }
        else if (onlinePanel != null && onlinePanel.activeSelf)
        {
            SetOnlineStatus(reason);
        }
    }

    public void BeginOnlineRace(List<RosterEntry> roster, ulong myId, int laps, AIDifficulty diff, int track, RejoinState rejoin = null)
    {
        Mode = KartGameMode.Online;
        BuildRace(roster, myId, true, laps, diff, track, rejoin);
    }

    /// Test flag -kwaimtest n: the local player gets item n, aims for 3 s (preview visible), then fires.
    System.Collections.IEnumerator AimTest(int item)
    {
        var rm = RaceManager.Instance;
        while (rm == null || rm.state != RaceState.Racing || rm.RaceClock < 3f) yield return null;
        KartItemHolder h = null;
        foreach (var k in KartItemHolder.All) if (KartIdentity.For(k.Vehicle).IsLocalHuman) h = k;
        if (h == null) yield break;
        h.ClearItem();
        h.currentItem = (ItemType)item; h.charges = 1;
        h.ForceAim = true;
        yield return new WaitForSeconds(3f);
        h.ForceAim = false;
    }

    /// Test flags -kwmenuback s / -kwdrop s: leave to the main menu s seconds into the race
    /// (drop: then join the same LAN host again 3 s later, as a dropped player would).
    System.Collections.IEnumerator MenuBackTest(float seconds, bool rejoin)
    {
        var rm = RaceManager.Instance;
        while (rm == null || rm.state != RaceState.Racing || rm.RaceClock < seconds) { yield return null; rm = RaceManager.Instance; }
        Debug.Log($"[KW] test: back to menu at {rm.RaceClock:0.0}s (rejoin {rejoin})");
        BackToMenu();
        Debug.Log("[KW] test: menu shown OK");
        if (!rejoin) yield break;
        yield return new WaitForSeconds(3f);
        ShowOnline(false);
        Session().JoinLan(LastJoinAddress, PlayerName);
        while (rm.state != RaceState.Racing || InMenu) yield return null;
        yield return new WaitForSeconds(2f);
        foreach (var id in KartIdentity.All)
            if (id != null && id.IsLocalHuman)
                Debug.Log($"[KW] test: rejoined lap {id.Lap.currentLap} next {id.Lap.nextCheckpoint} clock {rm.RaceClock:0.0} pos {id.Vehicle.transform.position}");
    }

    /// Test flag -kwui podium: the winners cinematic 8 s into a solo race (+ -kwchampion: GP final, trophy).
    System.Collections.IEnumerator PodiumTest()
    {
        var rm = RaceManager.Instance;
        while (rm == null || rm.state != RaceState.Racing || rm.RaceClock < 8f) yield return null;
        // -kwchampion: as the last race of a Grand Prix (championship order + the trophy)
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kwchampion") >= 0) { GrandPrix.Active = true; GrandPrix.Race = GrandPrix.Races - 1; }
        WinnerCinematic.Play(rm, ShowResults);
    }

    /// Test flag -kwitem n: the local player gets item n (ItemType) 5 s after GO and uses it.
    /// Test flags -kwitem n (use item n 5 s after GO) / -kwgive n (only hold it: HUD item slot).
    System.Collections.IEnumerator ItemTest(int item, bool use = true)
    {
        var rm = RaceManager.Instance;
        while (rm == null || rm.state != RaceState.Racing || rm.RaceClock < 5f) { yield return null; rm = RaceManager.Instance; }
        foreach (var h in KartItemHolder.All)
            if (KartIdentity.For(h.Vehicle).IsLocalHuman)
            {
                h.ClearItem(); h.currentItem = (ItemType)item; h.charges = 1;
                if (use) h.UseItem();
                Debug.Log($"[KW] test: used {(ItemType)item}");
            }
    }

    bool warpJump; string warpWhat = "";
    System.Collections.IEnumerator WarpAfterGo()
    {
        while (RaceManager.Instance == null || RaceManager.Instance.state != RaceState.Racing) yield return null;
        yield return new WaitForSeconds(0.3f);
        WarpTest();
    }
    /// Test flag -kwwarp trail|jump: drop the local player just before that stretch.
    void WarpTest()
    {
        var track = TrackSelector.Active; var path = AIWaypointPath.Get();
        if (track == null || path == null) return;
        float d = warpWhat == "giant" || warpWhat == "underwater" || warpWhat.StartsWith("hazard") ? track.WarpTo(warpWhat) : track.WarpDistance(warpJump);
        if (d < 0f) { Debug.Log("[KW] warp: no such stretch"); return; }
        foreach (var id in KartIdentity.All)
            if (id != null && id.IsLocalHuman)
            {
                Vector3 p = path.GetPointAtDistance(d) + Vector3.up * 1.2f;
                Vector3 t = path.GetTangentAtDistance(d); t.y = 0f;
                id.Vehicle.PlaceAt(p, Quaternion.LookRotation(t));
            }
    }

    void ForceDuelTest()
    {
        var rm = RaceManager.Instance;
        if (rm == null) return;
        VehicleController me = null;
        foreach (var id in KartIdentity.All) if (id != null && id.IsLocalHuman) me = id.Vehicle;
        if (me == null || rm.Standings.Count < 2) return;
        int p = rm.GetKartPosition(me);
        var rival = rm.Standings[p >= 2 ? p - 2 : 1];
        Rivalry.Ensure().ForceDuel(me, rival);
    }

    void TogglePause()
    {
        paused = !paused;
        if (Mode != KartGameMode.Online) Time.timeScale = paused ? 0f : 1f;
        pausePanel.SetActive(paused);
        if (paused)
        {
            bool online = Mode == KartGameMode.Online;
            bool host = !online || (KartNetSession.Instance != null && KartNetSession.Instance.IsHost);
            if (pauseRestart != null) pauseRestart.SetActive(host);           // online: only the host restarts (for everybody)
            if (pauseNote != null)
                pauseNote.text = online ? "ONLINE: the race keeps going!   B / Circle / Esc = resume" : "B / Circle / Esc = resume";
            MenuUI.AnimateIn(pausePanel.transform.Find("Box"));
            Select(pausePanel);
        }
    }

    // ════════════════════════════════════════════════════════════
    //  UI
    // ════════════════════════════════════════════════════════════
    void BuildUI()
    {
        canvas = UIFactory.CreateCanvas("GameMode Canvas", 50);

        // ── Figma screens (KartGameModeManager.Menu.cs) ──
        BuildMainMenu();
        BuildGarage();
        BuildSettingsScreen();
        BuildControlsScreen();
        RefreshSettingsLabels();
        RefreshRacerLabels();

        // ── Split-screen lobby ──
        lobbyPanel = MakeScreen("Lobby", out var lobbyBox, 1000, 740);
        UIFactory.Text("Title", lobbyBox, "SPLIT-SCREEN", 72, UIFactory.AccentColor).Outlined().Height(100);
        UIFactory.Text("Info", lobbyBox, "Join: A / Cross on a gamepad, SPACE (WASD) or ENTER (arrows).\nLeft/Right: driver   Up/Down: colour   LB/RB (Q/E): kart   LT/RT (Z/C): wheels\nCONSTRUCTORS team: Y / Triangle (T, or / for the arrows player)", 26, new Color(1, 1, 1, 0.8f), TextAlignmentOptions.Center, false).Height(116);
        lobbySlots = UIFactory.Text("Slots", lobbyBox, "", 34, Color.white, TextAlignmentOptions.Left);
        lobbySlots.lineSpacing = 20f;
        lobbySlots.Height(260);
        UIFactory.Text("Start", lobbyBox, "START / TAB to race   |   B leaves   |   ESC back", 26, UIFactory.AccentColor, TextAlignmentOptions.Center, false).Height(50);
        UIFactory.Button("Go", lobbyBox, "START RACE", StartSplitScreen).Height(76);

        BuildOnlineScreen();      // KartGameModeManager.Online.cs

        // ── Pause ──
        pausePanel = MakeScreen("Pause", out var pauseBox, 640, 680);
        UIFactory.Text("Title", pauseBox, "PAUSED", 80, UIFactory.AccentColor).Outlined().Height(120);
        UIFactory.Button("Resume", pauseBox, "RESUME", TogglePause).Height(80);
        var restartBtn = UIFactory.Button("Restart", pauseBox, "RESTART", () => { paused = false; pausePanel.SetActive(false); Rematch(); });
        restartBtn.Height(80);
        pauseRestart = restartBtn.gameObject;
        UIFactory.Button("Controls", pauseBox, "CONTROLS", ShowControls).Height(80);
        UIFactory.Button("Menu", pauseBox, "MAIN MENU", BackToMenu).Height(80);
        pauseNote = UIFactory.Text("Note", pauseBox, "", 22, new Color(1f, 1f, 1f, 0.7f));
        pauseNote.Height(40);

        // ── Results ──
        resultsPanel = MakeScreen("Results", out var resultsBox, 1180, 1030);
        MenuUI.Fixed(UIFactory.Text("Title", resultsBox, "RESULTS", 72, UIFactory.AccentColor).Outlined(), 88);
        standingsBoard = StandingsBoard.Create(resultsBox);
        resultsTable = UIFactory.Text("Table", resultsBox, "", 30, Color.white, TextAlignmentOptions.TopLeft);
        resultsTable.lineSpacing = 8f;
        resultsTable.textWrappingMode = TextWrappingModes.Normal;
        MenuUI.Fixed(resultsTable, 600);
        var resRow = UIFactory.Rect("Buttons", resultsBox); MenuUI.Fixed(resRow, 76);
        UIFactory.HorizontalLayout(resRow.gameObject, 20);
        resultsToggle = UIFactory.Button("Teams", resRow, "CONSTRUCTORS", () => ShowResultsBoard(!boardTeams), 32);
        UIFactory.Button("Rematch", resRow, "REMATCH", Rematch, 32);
        UIFactory.Button("Next", resRow, "NEXT RACE", NextRace, 32);
        UIFactory.Button("Menu", resRow, "MAIN MENU", BackToMenu, 32);

        HideAllPanels();
    }

    GameObject MakeScreen(string name, out Transform box, float width, float height)
    {
        var dim = UIFactory.Panel(name, canvas.transform, new Color(0f, 0f, 0f, 0.45f), false);
        dim.rectTransform.Stretch();
        dim.raycastTarget = true;
        var panel = UIFactory.Panel("Box", dim.transform, UIFactory.PanelColor);
        panel.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));
        UIFactory.VerticalLayout(panel.gameObject, 16, new RectOffset(48, 48, 36, 36));
        var stripe = UIFactory.Panel("Accent", panel.transform, UIFactory.AccentColor, false);
        stripe.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        stripe.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(width, 6f));
        box = panel.transform;
        return dim.gameObject;
    }

    void HideAllPanels()
    {
        foreach (var p in new[] { mainPanel, lobbyPanel, onlinePanel, pausePanel, resultsPanel, settingsPanel, controlsPanel, garagePanel })
            if (p != null) p.SetActive(false);
        GarageStage.HideIfShown();
    }

    void Select(GameObject panel)
    {
        var btn = panel.GetComponentInChildren<Button>();
        if (btn != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(btn.gameObject);
    }

    void ShowMain()
    {
        returnToOnline = false;
        InMenu = true;
        Mode = KartGameMode.None;
        garageMode = false;
        HideAllPanels();
        mainPanel.SetActive(true);
        GarageStage.Get().Show();                     // main menu backdrop: kart + pilot in the workshop
        raceSetup = 1; CloseRaceSetup();              // the race setup card opens from SOLO RACE / SPLIT-SCREEN
        RefreshMainCards();
        PlacePreviewKart();
        PreviewOnPlayerKart(PlayerProfile.Character, PlayerProfile.ColorIndex);
        RefreshSettingsLabels();
        MenuUI.AnimateIn(mainMenuBox);
        Select(mainPanel);
        // Focus SOLO RACE, or the item the player came back from (GARAGE, RACE SETTINGS, ...)
        var solo = mainMenuBox != null ? mainMenuBox.Find(mainReturnFocus ?? "Solo") : null;
        if (solo == null && mainMenuBox != null) solo = mainMenuBox.Find("Solo");
        mainReturnFocus = null;
        if (solo != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(solo.gameObject);
    }

    /// The main menu item to focus when the player comes back to the main menu.
    string mainReturnFocus;
    void RememberMainFocus(string item) { if (mainPanel != null && mainPanel.activeSelf) mainReturnFocus = item; }

    void ShowSettings()
    {
        RememberMainFocus("Settings");
        HideAllPanels();
        settingsPanel.SetActive(true);
        RefreshSettingsLabels();
        var box = settingsPanel.transform.Find("Box");
        MenuUI.AnimateIn(box);
        Select(settingsPanel);
    }

    void ShowControls()
    {
        // From the pause menu the map opens over the race and B goes back to the pause menu
        controlsReturnTo = pausePanel != null && pausePanel.activeSelf ? pausePanel : null;
        RememberMainFocus("Controls");
        if (controlsReturnTo != null) pausePanel.SetActive(false); else HideAllPanels();
        controlsPanel.SetActive(true);
        platformShown = -1;
        RefreshControls();
        controlsPanel.transform.DOKill();
        var cg = controlsPanel.GetComponent<CanvasGroup>(); if (cg == null) cg = controlsPanel.AddComponent<CanvasGroup>();
        cg.alpha = 0f; cg.DOFade(1f, 0.2f).SetUpdate(true);
        Select(controlsPanel);
    }

    void CloseControls()
    {
        controlsPanel.SetActive(false);
        if (controlsReturnTo != null)
        {
            controlsReturnTo.SetActive(true);
            // back on the CONTROLS button the player pressed, not on RESUME
            var btn = controlsReturnTo.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == "Controls");
            if (btn != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(btn.gameObject); else Select(controlsReturnTo);
            controlsReturnTo = null;
        }
        else ShowMain();
    }

    static string ControlsTable()
    {
        string H(string t) => $"<color=#FFD030><b>{t}</b></color>";
        var rows = new (string what, string xbox, string ps, string kb)[]
        {
            ("Accelerate",            "A  or  RT",        "Cross  or  R2",     "W"),
            ("Brake / reverse",       "B  or  LT",        "Circle  or  L2",    "S"),
            ("Steer",                 "Left stick / D-pad","Left stick / D-pad","A / D"),
            ("Drift (hold + steer)",  "RB",               "R1",                "SPACE"),
            ("Use item (+ brake = back)", "LB  or  X",    "L1  or  Square",    "E"),
            ("PIT STOP",              "Y",                "TRIANGLE",          "F"),
            ("Radio: hold to talk",   "D-pad up",         "D-pad up",          "V"),
            ("Quick radio messages",  "Right stick",      "Right stick",       "1 - 4"),
            ("Respawn (drone)",       "View",             "Share / Create",    "R"),
            ("Pause",                 "Menu",             "Options",           "ESC"),
        };
        var sb = new System.Text.StringBuilder();
        sb.Append($"{H("ACTION")}<pos=30%>{H("XBOX")}<pos=52%>{H("PLAYSTATION")}<pos=76%>{H("KEYBOARD")}\n");
        foreach (var r in rows) sb.Append($"{r.what}<pos=30%>{r.xbox}<pos=52%>{r.ps}<pos=76%>{r.kb}\n");
        sb.Append("\n<size=80%><color=#FFFFFFAA>Rocket start: accelerate just before GO.   Split-screen 2nd keyboard player: arrows, R-SHIFT drift, ENTER item, . pit, M radio.\n" +
                  "Switch Pro: A/B are swapped (Nintendo layout) and PIT is X.</color></size>");
        return sb.ToString();
    }

    void StartSoloFromMenu() => StartSolo();

    void ShowLobby()
    {
        RememberMainFocus("Split");
        HideAllPanels();
        joins.Clear();
        lobbyPanel.SetActive(true);
        lobbyJoinFrame = Time.frameCount;
        RefreshLobby();
    }

    public void ShowMessage(string title, string body)
    {
        HideAllPanels();
        resultsPanel.SetActive(true);
        MenuUI.AnimateIn(resultsPanel.transform.Find("Box"));
        resultsTable.text = $"<size=120%><b>{title}</b></size>\n\n{body}";
        boardSerial++;
        if (resultsToggle != null) resultsToggle.gameObject.SetActive(false);
        ResultsLayout(false, 600f);
        Select(resultsPanel);
    }

    bool waitingClassification;
    float resultsWatch;
    float cinematicFor = -1f;
    void ShowResults()
    {
        var rm = RaceManager.Instance;
        if (rm == null) return;
        var net = KartNetSession.Instance;
        if (Mode == KartGameMode.Online && net != null && net.IsActive && !net.IsHost && !rm.HasClassification)
        {
            if (!waitingClassification) StartCoroutine(ResultsWhenClassified());
            return;
        }
        // Winners cinematic first (once per race), then the boards
        if (rm.state == RaceState.Finished && cinematicFor != rm.GoTime && !InMenu)
        {
            cinematicFor = rm.GoTime;
            WinnerCinematic.Play(rm, () => { if (!InMenu) ShowResults(); });
            return;
        }
        if (WinnerCinematic.Playing) return;
        if (GrandPrix.Active) { ShowGrandPrixResults(rm); return; }
        SetResultsTitle("RESULTS");
        var nextBtn = resultsPanel.transform.Find("Box/Buttons/Next");
        if (nextBtn != null) nextBtn.gameObject.SetActive(false);
        var list = rm.Standings;
        var rows = new List<StandingsBoard.Row>();
        for (int i = 0; i < list.Count; i++)
        {
            var k = list[i];
            var lt = rm.GetLap(k);
            bool fastest = RaceTiming.Instance != null && RaceTiming.Instance.FastestKart == k;
            int earned = (i < GrandPrix.Points.Length ? GrandPrix.Points[i] : 0) + (fastest ? 1 : 0);
            int grid = rm.GridPosition.TryGetValue(k, out int g) ? g : i + 1;
            string time = lt != null && lt.finished ? UIFactory.FormatTime(lt.finishTime) : "DNF";
            string best = lt != null ? UIFactory.FormatTime(lt.bestLapTime) : "--";
            var row = BoardRow(k, $"<mspace=0.55em>{time}</mspace>  <size=72%><color=#{(fastest ? "C53BFF" : "FFFFFF88")}>{best}</color></size>");
            row.fastestLap = fastest;
            row.earned = earned; row.prevTotal = 0; row.newTotal = earned;
            row.prevRank = row.newRank = i;
            row.delta = grid - (i + 1);
            rows.Add(row);
        }
        SetBoards(rows, "POINTS", "TOTAL", false);
        var sb = new System.Text.StringBuilder();
        if (!Teams.HasRoles) AppendTeams(sb, list, false);
        AppendAwards(sb, list);
        resultsTable.text = sb.ToString();
        ResultsLayout(true, 0f);
        resultsPanel.SetActive(true);
        MenuUI.AnimateIn(resultsPanel.transform.Find("Box"));
        var rematchBtn = resultsPanel.transform.Find("Box/Buttons/Rematch");
        if (rematchBtn != null) rematchBtn.gameObject.SetActive(Mode != KartGameMode.Online || (KartNetSession.Instance != null && KartNetSession.Instance.IsHost));
        Select(resultsPanel);
    }

    /// Online guests show the host's official classification (waits up to 6 s for it).
    System.Collections.IEnumerator ResultsWhenClassified()
    {
        waitingClassification = true;
        var rm = RaceManager.Instance;
        float until = Time.unscaledTime + 6f;
        while (rm != null && !rm.HasClassification && Time.unscaledTime < until && !InMenu) yield return null;
        waitingClassification = false;
        if (InMenu || rm == null) yield break;
        if (!rm.HasClassification) rm.ApplyClassification(new List<VehicleController>(rm.Standings), null, 0f);
        ShowResults();
    }

    // ── Results: drivers board + constructors board (CONSTRUCTORS mode) ──
    Button resultsToggle;
    List<StandingsBoard.Row> driverBoard, teamBoard;
    string[] driverHeads, teamHeads;
    bool boardTeams;
    int boardSerial;

    void SetBoards(List<StandingsBoard.Row> drivers, string pts, string total, bool cup)
    {
        driverBoard = drivers; driverHeads = new[] { pts, total };
        teamBoard = null;
        if (Teams.HasRoles && RaceManager.Instance != null)
        {
            var res = Constructors.Results(RaceManager.Instance);
            if (cup) Constructors.ScoreCup(res);
            teamBoard = TeamBoardRows(res, cup);
            teamHeads = new[] { cup ? "TEAM PTS" : "POINTS", cup ? "CUP" : "TOTAL" };
        }
        if (resultsToggle != null) resultsToggle.gameObject.SetActive(teamBoard != null);
        ShowResultsBoard(false);
        if (teamBoard != null) StartCoroutine(AutoTeamsBoard(++boardSerial));
    }

    System.Collections.IEnumerator AutoTeamsBoard(int serial)
    {
        yield return new WaitForSecondsRealtime(5.5f);
        if (serial == boardSerial && resultsPanel.activeSelf && !boardTeams) ShowResultsBoard(true);
    }

    void ShowResultsBoard(bool teams)
    {
        if (teams && teamBoard == null) teams = false;
        boardTeams = teams;
        if (teams) standingsBoard.Show(teamBoard, teamHeads[0], teamHeads[1], "CONSTRUCTOR", "LEAD  /  WINGMAN  /  TEAM TIME");
        else if (driverBoard != null) standingsBoard.Show(driverBoard, driverHeads[0], driverHeads[1]);
        if (resultsToggle != null) resultsToggle.transform.Find("Label").GetComponent<TextMeshProUGUI>().text = teams ? "DRIVERS" : "CONSTRUCTORS";
        if (resultsPanel.activeSelf) ResultsLayout(true, 0f);
    }

    static List<StandingsBoard.Row> TeamBoardRows(List<Constructors.TeamResult> res, bool cup)
    {
        var rm = RaceManager.Instance;
        string Pos(VehicleController k) { if (k == null) return "--"; int p = rm.GetKartPosition(k); return p > 0 ? $"{p}{UIFactory.Ordinal(p)}" : "--"; }
        string Nm(VehicleController k) => k != null ? KartIdentity.For(k).displayName.ToUpper() : "--";
        var prev = new List<Constructors.TeamResult>(res); var now = new List<Constructors.TeamResult>(res);
        if (cup)
        {
            prev.Sort((a, b) => (Constructors.CupOf(b.team) - b.points).CompareTo(Constructors.CupOf(a.team) - a.points));
            now.Sort((a, b) => Constructors.CupOf(b.team).CompareTo(Constructors.CupOf(a.team)));
        }
        var rows = new List<StandingsBoard.Row>();
        foreach (var r in res)
        {
            bool mine = false;
            foreach (var k in new[] { r.lead, r.wing }) if (k != null && KartIdentity.For(k).IsLocalHuman) mine = true;
            Color tc = Teams.ColorOf(r.team);
            string time = (r.leadFin && r.wingFin ? "" : "~") + UIFactory.FormatTime(r.teamTime);
            string bonus = r.together ? $"<color=#00E676>TOGETHER +{Constructors.TogetherBonus}</color>" : $"<color=#FFFFFF88>{r.gap:0.0} s APART</color>";
            if (r.leadAhead) bonus += $"  <color=#FFC726>LEAD AHEAD +{Constructors.LeadAheadBonus}</color>";
            if (r.driverPts > 0) bonus += $"  <color=#FFFFFFCC>DRIVERS +{r.driverPts}</color>";
            if (r.fastestLap) bonus += $"  <color=#C53BFF>FASTEST LAP +{Constructors.FastestLapBonus}</color>";
            if (r.fastestStop) bonus += $"  <color=#29C5FF>FASTEST STOP +{Constructors.FastestStopBonus}</color>";
            var row = new StandingsBoard.Row
            {
                name = Teams.NameOf(r.team),
                nameColor = Color.Lerp(tc, Color.white, 0.2f),
                stripe = tc,
                tag = mine ? "YOU" : null,
                info = $"<color=#FFC726>L</color> {Nm(r.lead)} <size=80%>{Pos(r.lead)}</size>   <color=#29C5FF>W</color> {Nm(r.wing)} <size=80%>{Pos(r.wing)}</size>\n<mspace=0.55em>{time}</mspace>  <size=85%>{bonus}</size>",
                tyres = "",
                wideInfo = true,
                earned = r.points,
                prevTotal = cup ? Constructors.CupOf(r.team) - r.points : 0,
                newTotal = cup ? Constructors.CupOf(r.team) : r.points,
                prevRank = cup ? prev.IndexOf(r) : r.pos - 1,
                newRank = cup ? now.IndexOf(r) : r.pos - 1,
                deltaAfterMove = cup,
            };
            row.delta = cup && GrandPrix.Race > 0 ? row.prevRank - row.newRank : 0;
            rows.Add(row);
        }
        return rows;
    }

    /// Tyre strategy of a kart, e.g. "S > M" (1 stop).
    static string TyreSummary(VehicleController k)
    {
        if (PitLane.Current == null) return "";
        var pit = k.GetComponent<PitStop>();
        int stops = pit != null ? pit.StopsMade : 0;
        string now = $"<color=#{Tyres.Hex(k.tyreCompound)}>{Tyres.Get(k.tyreCompound).letter}</color>";
        if (stops == 0) return $"{now} <size=70%>no stop</size>";
        string start = $"<color=#{Tyres.Hex(k.startTyre)}>{Tyres.Get(k.startTyre).letter}</color>";
        return $"{start}>{now} <size=70%>{stops} stop{(stops > 1 ? "s" : "")}</size>";
    }

    /// Team mode: constructors-style totals (race points, or the whole cup).
    static void AppendTeams(System.Text.StringBuilder sb, IReadOnlyList<VehicleController> standings, bool cup)
    {
        if (!TeamsMode) return;
        if (Teams.Pairs) { AppendConstructors(sb, standings, cup); return; }
        var pts = new int[2];
        for (int i = 0; i < standings.Count; i++)
        {
            var id = KartIdentity.For(standings[i]);
            if (id.team < 0) continue;
            pts[id.team % 2] += cup ? GrandPrix.PointsOf(id.displayName)
                                : (i < GrandPrix.Points.Length ? GrandPrix.Points[i] : 0) + (RaceTiming.Instance != null && RaceTiming.Instance.FastestKart == standings[i] ? 1 : 0);
        }
        int lead = pts[0] == pts[1] ? -1 : pts[0] > pts[1] ? 0 : 1;
        string T(int t) => $"<color=#{ColorUtility.ToHtmlStringRGB(KartIdentity.TeamColors[t])}>{KartIdentity.TeamNames[t]} {pts[t]}</color>";
        sb.Append($"\n<b>{T(0)}   vs   {T(1)}</b>   {(lead < 0 ? "DRAW" : KartIdentity.TeamNames[lead] + " WINS")}\n");
    }

    /// Constructors' table (both drivers' points; relay team-mates share the result).
    static void AppendConstructors(System.Text.StringBuilder sb, IReadOnlyList<VehicleController> standings, bool cup)
    {
        var pts = new Dictionary<int, int>();
        if (cup)
        {
            foreach (var id in KartIdentity.All)
                if (id != null && id.team >= 0) { pts.TryGetValue(id.team, out int v); pts[id.team] = v + GrandPrix.PointsOf(id.displayName); }
        }
        else
        {
            for (int i = 0; i < standings.Count; i++)
            {
                var id = KartIdentity.For(standings[i]);
                if (id.team < 0) continue;
                int add = (i < GrandPrix.Points.Length ? GrandPrix.Points[i] : 0) + (RaceTiming.Instance != null && RaceTiming.Instance.FastestKart == standings[i] ? 1 : 0);
                if (RelayRace.Active && RelayRace.MateOf(standings[i]) != null) add *= 2;
                pts.TryGetValue(id.team, out int v); pts[id.team] = v + add;
            }
        }
        var order = new List<KeyValuePair<int, int>>(pts);
        order.Sort((a, b) => b.Value.CompareTo(a.Value));
        sb.Append($"\n<b><color=#FFD030>CONSTRUCTORS{(cup ? " - CUP" : "")}</color></b>\n<size=82%>");
        for (int i = 0; i < order.Count; i++)
        {
            sb.Append($"{i + 1}. <color=#{Teams.Hex(order[i].Key)}><b>{Teams.NameOf(order[i].Key)}</b></color>  {order[i].Value}");
            sb.Append(i % 2 == 1 || i == order.Count - 1 ? "\n" : "<pos=50%>");
        }
        sb.Append("</size>");
    }

    static void AppendAwards(System.Text.StringBuilder sb, IReadOnlyList<VehicleController> standings)
    {
        var timing = RaceTiming.Instance;
        if (timing == null) return;
        var awards = timing.Awards(standings);
        if (awards.Count == 0) return;
        sb.Append("\n<size=78%>");
        foreach (var a in awards) sb.Append(a).Append('\n');
        sb.Append("</size>");
    }

    /// Row card data shared by the race and cup tables.
    StandingsBoard.Row BoardRow(VehicleController k, string info)
    {
        var id = KartIdentity.For(k);
        int locals = 0;
        foreach (var o in KartIdentity.All) if (o != null && o.IsLocalHuman) locals++;
        var row = new StandingsBoard.Row
        {
            name = id.displayName,
            nameColor = id.isHuman ? Color.Lerp(id.color, Color.white, 0.25f) : Color.white,
            stripe = id.team >= 0 && TeamsMode ? (Teams.Pairs ? Teams.ColorOf(id.team) : KartIdentity.TeamColors[id.team % 2]) : id.isHuman ? id.color : new Color(1f, 1f, 1f, 0.2f),
            tag = id.IsLocalHuman ? (locals > 1 && id.localPlayerIndex >= 0 ? $"P{id.localPlayerIndex + 1}" : "YOU") : null,
            info = info,
            tyres = TyreSummary(k),
        };
        var mate = RelayRace.Active ? RelayRace.MateOf(k) : null;
        if (mate != null) row.name += " + " + KartIdentity.For(mate).displayName;
        return row;
    }

    /// Results box: animated standings board + extras text, or a plain message.
    void ResultsLayout(bool board, float textHeight)
    {
        standingsBoard.gameObject.SetActive(board);
        if (board)
        {
            resultsTable.fontSize = 22;
            resultsTable.enableAutoSizing = true; resultsTable.fontSizeMin = 14; resultsTable.fontSizeMax = 22;
            float used = StandingsBoard.HeightFor(Mathf.Max(1, RaceManager.Instance != null ? RaceManager.Instance.Standings.Count : 8));
            MenuUI.Fixed(resultsTable, Mathf.Clamp(1030f - 72f - 48f - 88f - 76f - used, 60f, 400f));
        }
        else
        {
            resultsTable.enableAutoSizing = false;
            resultsTable.fontSize = 30;
            MenuUI.Fixed(resultsTable, textHeight);
        }
    }

    void SetResultsTitle(string t)
    {
        var title = resultsPanel.transform.Find("Box/Title");
        if (title == null) return;
        var tmp = title.GetComponent<TextMeshProUGUI>();
        tmp.text = t;
        tmp.enableAutoSizing = true; tmp.fontSizeMin = 36; tmp.fontSizeMax = 84;
    }

    void ShowGrandPrixResults(RaceManager rm)
    {
        GrandPrix.Score(rm.Standings);
        bool last = GrandPrix.IsLastRace;
        SetResultsTitle(last ? "GRAND PRIX FINAL" : $"RACE {GrandPrix.Race + 1}/{GrandPrix.Races}  -  {TrackSelector.NameOf(TrackSelector.Current).ToUpper()}");

        // Cup table: previous order → points added → new order (animated)
        var entries = new List<(string name, KartIdentity id, VehicleController kart, int racePos, int got, int total)>();
        foreach (var kv in GrandPrix.Total)
        {
            string name = kv.Key;
            int racePos = 99; VehicleController kart = null;
            for (int s = 0; s < rm.Standings.Count; s++) if (KartIdentity.For(rm.Standings[s]).displayName == name) { racePos = s + 1; kart = rm.Standings[s]; }
            KartIdentity id = null;
            foreach (var k in KartIdentity.All) if (k != null && k.displayName == name) id = k;
            if (kart == null && id != null) kart = id.Vehicle;
            GrandPrix.LastRace.TryGetValue(name, out int got);
            entries.Add((name, id, kart, racePos, got, kv.Value));
        }
        var prevOrder = new List<int>(); var newOrder = new List<int>();
        for (int i = 0; i < entries.Count; i++) { prevOrder.Add(i); newOrder.Add(i); }
        prevOrder.Sort((a, b) => { int c = (entries[b].total - entries[b].got).CompareTo(entries[a].total - entries[a].got); return c != 0 ? c : entries[a].racePos.CompareTo(entries[b].racePos); });
        newOrder.Sort((a, b) => { int c = entries[b].total.CompareTo(entries[a].total); return c != 0 ? c : entries[a].racePos.CompareTo(entries[b].racePos); });
        var rows = new List<StandingsBoard.Row>();
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            string race = e.racePos < 99 ? $"RACE <b>{e.racePos}{UIFactory.Ordinal(e.racePos)}</b>" : "RACE --";
            var row = e.kart != null ? BoardRow(e.kart, race) : new StandingsBoard.Row { name = e.name, info = race };
            row.name = e.name;
            row.fastestLap = RaceTiming.Instance != null && e.kart != null && RaceTiming.Instance.FastestKart == e.kart;
            row.earned = e.got; row.prevTotal = e.total - e.got; row.newTotal = e.total;
            row.prevRank = prevOrder.IndexOf(i); row.newRank = newOrder.IndexOf(i);
            row.delta = GrandPrix.Race == 0 ? 0 : row.prevRank - row.newRank;
            row.deltaAfterMove = true;
            if (last && row.newRank < 3) row.info += row.newRank == 0 ? "  <color=#FFC726><b>GOLD</b></color>" : row.newRank == 1 ? "  <color=#D0D8E8><b>SILVER</b></color>" : "  <color=#E08C40><b>BRONZE</b></color>";
            rows.Add(row);
        }
        SetBoards(rows, "RACE PTS", "CUP", true);
        var sb = new System.Text.StringBuilder();
        if (!Teams.HasRoles) AppendTeams(sb, rm.Standings, true);
        AppendAwards(sb, rm.Standings);
        resultsTable.text = sb.ToString();
        ResultsLayout(true, 0f);
        resultsPanel.SetActive(true);
        MenuUI.AnimateIn(resultsPanel.transform.Find("Box"));

        bool canAdvance = Mode != KartGameMode.Online || (KartNetSession.Instance != null && KartNetSession.Instance.IsHost);
        var rematch = resultsPanel.transform.Find("Box/Buttons/Rematch");
        if (rematch != null) rematch.gameObject.SetActive(false);
        var next = resultsPanel.transform.Find("Box/Buttons/Next");
        if (next != null)
        {
            next.gameObject.SetActive(canAdvance);
            next.GetComponentInChildren<TextMeshProUGUI>().text = last ? "NEW CUP" : "NEXT RACE";
        }
        if (last)
        {
            foreach (var idk in KartIdentity.All)
                if (idk.IsLocalHuman) KartVFX.WorldBurst(idk.transform.position + Vector3.up * 3f, 160, true, 10f);
        }
        Select(resultsPanel);
    }

    // ── Racer customisation ──
    VehicleController PreviewKart() => playerTemplate != null ? playerTemplate.GetComponentInChildren<VehicleController>(true) : null;

    void PreviewOnPlayerKart(int chr, int col) => PreviewOnPlayerKart(chr, col, PlayerProfile.Body, PlayerProfile.Wheels);

    void PreviewOnPlayerKart(int chr, int col, int body, int wheels)
    {
        var kart = PreviewKart();
        if (kart == null) return;
        CharacterRoster.Apply(kart, chr, body, wheels, PlayerProfile.Aero);
        int nc = KartIdentity.PlayerColors.Length;
        KartPaint.Apply(kart, KartIdentity.PlayerColors[((col % nc) + nc) % nc]);
        if (kart.kartModel != null) { kart.kartModel.DOComplete(); kart.kartModel.DOPunchScale(Vector3.one * 0.15f, 0.3f, 6, 0.6f); }
        RefreshGarageStage();
    }

    /// Puts the preview kart on the active circuit's pole so the menu camera can show it.
    void PlacePreviewKart()
    {
        var kart = PreviewKart();
        if (kart == null || RaceManager.Instance == null) return;
        RaceManager.Instance.GetGridSlot(0, out var pos, out var rot);
        kart.PlaceAt(pos, rot);
    }

    void CycleRacer(int d)
    {
        int n = Mathf.Max(1, CharacterRoster.Count);
        PlayerProfile.Character = ((PlayerProfile.Character + d) % n + n) % n;
        RefreshRacerLabels();
        PreviewOnPlayerKart(PlayerProfile.Character, PlayerProfile.ColorIndex);
    }

    void CycleBody(int d)
    {
        int n = KartLook.Bodies.Length;
        PlayerProfile.Body = ((PlayerProfile.Body + d) % n + n) % n;
        RefreshRacerLabels();
        PreviewOnPlayerKart(PlayerProfile.Character, PlayerProfile.ColorIndex);
    }

    void CycleWheels(int d)
    {
        int n = KartLook.WheelSets.Length;
        PlayerProfile.Wheels = ((PlayerProfile.Wheels + d) % n + n) % n;
        RefreshRacerLabels();
        PreviewOnPlayerKart(PlayerProfile.Character, PlayerProfile.ColorIndex);
    }

    void CycleColor()
    {
        PlayerProfile.ColorIndex = (PlayerProfile.ColorIndex + 1) % KartIdentity.PlayerColors.Length;
        RefreshRacerLabels();
        PreviewOnPlayerKart(PlayerProfile.Character, PlayerProfile.ColorIndex);
    }

    static string Bar(int v) => $"<color=#FFD030>{new string('|', v * 3)}</color><color=#555566>{new string('|', Mathf.Max(0, 6 - v) * 3)}</color>";

    void RefreshRacerLabels()
    {
        RefreshGarage();
        RefreshMainCards();
        if (tyreInfoLabel != null)
        {
            var spec = Tyres.Get(PlayerProfile.Tyre);
            string what = PlayerProfile.Tyre == TyreCompound.Soft ? "fastest, wears out quickly" : PlayerProfile.Tyre == TyreCompound.Medium ? "balanced pace and life" : "slower, lasts longest";
            tyreInfoLabel.text = $"<color=#{Tyres.Hex(PlayerProfile.Tyre)}>{spec.name}</color>: {what} (~{1f / spec.wearPerLap:0.0} laps in a {Laps}-lap race).";
        }
    }

    // ── Settings (every option steps both ways: < > on the option rows) ──
    static int Step(int i, int d, int n) => ((i + d) % n + n) % n;

    void CycleTeams() => CycleTeams(1);
    void CycleTeams(int d) => SetGameMode(Teams.Mode == TeamMode.Off ? TeamMode.Constructors : TeamMode.Off);
    void CycleQuali() => CycleQuali(1);
    void CycleQuali(int d) { QualifyingSession.Enabled = !QualifyingSession.Enabled; PlayerPrefs.SetInt("kw_quali", QualifyingSession.Enabled ? 1 : 0); RefreshSettingsLabels(); }

    void CycleTyre() => CycleTyre(1);
    void CycleTyre(int d)
    {
        PlayerProfile.Tyre = (TyreCompound)Step((int)PlayerProfile.Tyre, d, 3);
        RefreshSettingsLabels();
    }

    void CycleLaps() => CycleLaps(1);
    void CycleLaps(int d)
    {
        int i = Mathf.Max(0, System.Array.IndexOf(LapOptions, Laps));
        Laps = LapOptions[Step(i, d, LapOptions.Length)];
        Tyres.RaceLaps = Laps;
        PlayerPrefs.SetInt("kw_laps", Laps);
        RefreshSettingsLabels();
    }
    void CycleTrack() => CycleTrack(1);
    void CycleTrack(int d)
    {
        // GRAND PRIX → each circuit → GRAND PRIX ... (the old oval is out of the rotation)
        int n = TrackSelector.GeneratedCount;
        int at = TrackIndex < 0 ? 0 : Mathf.Clamp(TrackIndex, 1, n);
        at = Step(at, d, n + 1);
        TrackIndex = at == 0 ? -1 : at;
        TrackSelector.Preview(TrackIndex < 0 ? GrandPrix.TrackForRace(0) : TrackIndex);
        PlacePreviewKart();
        RefreshSettingsLabels();
    }
    void CycleMusic() => CycleMusic(1);
    void CycleMusic(int d) => VolumeStep(GameAudio.Bus.Music, d);
    TextMeshProUGUI masterLabel, effectsLabel, enginesLabel, fpsLabel, weatherLabel;
    void VolumeStep(GameAudio.Bus bus, int d)
    {
        GameAudio.Cycle(bus, d);
        if (bus == GameAudio.Bus.Effects) Sfx.Play("RouletteTick", 1f);
        RefreshSettingsLabels();
    }
    void CycleRacers() => CycleRacers(1);
    void CycleRacers(int d) { TotalRacers = 2 + Step(TotalRacers - 2, d, MaxRacers - 1); PlayerPrefs.SetInt("kw_racers", TotalRacers); RefreshSettingsLabels(); }
    void CycleDifficulty() => CycleDifficulty(1);
    void CycleDifficulty(int d) { Difficulty = (AIDifficulty)Step((int)Difficulty, d, 4); PlayerPrefs.SetInt("kw_diff", (int)Difficulty); RefreshSettingsLabels(); }

    string TrackName() => TrackIndex < 0 ? $"GRAND PRIX  <size=70%>({GrandPrix.Races} RACES)</size>" : TrackSelector.NameOf(TrackIndex).ToUpper();
    string TeamsValue() => Teams.Mode == TeamMode.Off ? "NORMAL" : "<color=#FFD030>CONSTRUCTORS</color>";

    void RefreshSettingsLabels()
    {
        if (lapsLabel != null)   lapsLabel.text   = $"{Laps} LAPS";
        if (qualiLabel != null)  qualiLabel.text  = QualifyingSession.Enabled ? "<color=#00E676>ON</color>" : "OFF";
        if (vscLabel != null)    vscLabel.text    = SafetyCar.Enabled ? "<color=#FFD11A>VSC ON</color>" : "OFF";
        if (teamsLabel != null)  teamsLabel.text  = TeamsValue();
        if (roleLabel != null)   roleLabel.text   = Teams.HasRoles ? TeamValue(PlayerProfile.Team) : "<color=#FFFFFF66>CONSTRUCTORS ONLY</color>";
        if (garageTeamLabel != null) garageTeamLabel.text = TeamValue(PlayerProfile.Team);
        if (teamsInfoLabel != null) teamsInfoLabel.text = Teams.Explain();
        if (racersLabel != null) racersLabel.text = $"{TotalRacers} KARTS";
        if (diffLabel != null)   diffLabel.text   = Difficulty.ToString().ToUpper();
        if (musicLabel != null)  musicLabel.text  = GameAudio.Label(GameAudio.Bus.Music);
        if (masterLabel != null) masterLabel.text = GameAudio.Label(GameAudio.Bus.Master);
        if (effectsLabel != null) effectsLabel.text = GameAudio.Label(GameAudio.Bus.Effects);
        if (enginesLabel != null) enginesLabel.text = GameAudio.Label(GameAudio.Bus.Engines);
        if (fpsLabel != null) fpsLabel.text = GameVideo.Label;
        if (weatherLabel != null) weatherLabel.text = Weather.SettingLabel;
        if (trackLabel != null)  trackLabel.text  = TrackName();
        if (summaryLabel != null)
            summaryLabel.text = $"{(TrackIndex < 0 ? "GRAND PRIX" : TrackSelector.NameOf(TrackIndex).ToUpper())}   |   {Laps} LAPS   |   {TotalRacers} RACERS   |   {Difficulty.ToString().ToUpper()} CPU   |   QUALIFYING {(QualifyingSession.Enabled ? "ON" : "OFF")}"
                             + $"   |   {Teams.Label()}";
        RefreshMainCards();
        RefreshSettingsInfo();
        if (tyreInfoLabel != null) RefreshRacerLabelsTyreOnly();
        var net = KartNetSession.Instance;
        if (net != null && net.IsActive && net.IsHost && Mode != KartGameMode.Online) net.BroadcastLobby();   // guests see the host's event live
    }

    void RefreshRacerLabelsTyreOnly()
    {
        var spec = Tyres.Get(PlayerProfile.Tyre);
        string what = PlayerProfile.Tyre == TyreCompound.Soft ? "fastest, wears out quickly" : PlayerProfile.Tyre == TyreCompound.Medium ? "balanced pace and life" : "slower, lasts longest";
        tyreInfoLabel.text = $"<color=#{Tyres.Hex(PlayerProfile.Tyre)}>{spec.name}</color>: {what} (~{1f / spec.wearPerLap:0.0} laps in a {Laps}-lap race).";
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ── Online UI hooks ──
    void SavePlayerName()
    {
        if (nameField != null && !string.IsNullOrWhiteSpace(nameField.text)) PlayerProfile.Name = nameField.text;
        PlayerName = PlayerProfile.Name;
    }

    KartNetSession Session()
    {
        if (KartNetSession.Instance == null) new GameObject("KartNetSession").AddComponent<KartNetSession>();
        return KartNetSession.Instance;
    }

    void Host(bool relay)
    {
        SavePlayerName();
        var s = Session();
        if (relay) s.HostRelay(PlayerName); else s.HostLan(PlayerName);
    }

    void Join()
    {
        SavePlayerName();
        string addr = addressField != null ? addressField.text.Trim() : "";
        if (string.IsNullOrEmpty(addr)) { SetOnlineStatus("Enter the host IP (LAN) or a join code."); return; }
        LastJoinAddress = addr;
        var s = Session();
        if (System.Net.IPAddress.TryParse(addr, out _) || addr == "localhost") s.JoinLan(addr == "localhost" ? "127.0.0.1" : addr, PlayerName);
        else s.JoinRelay(addr.ToUpperInvariant(), PlayerName);
    }

    void HostStart()
    {
        var s = KartNetSession.Instance;
        if (s == null || !s.IsHost) { SetOnlineStatus("Only the host can start the race."); return; }
        int track = PrepareTrack();
        s.HostStartRace(Laps, Difficulty, track, GrandPrix.Active);
    }

    public void SetOnlineStatus(string text)
    {
        if (onlineStatus != null) onlineStatus.text = text;
    }

}
