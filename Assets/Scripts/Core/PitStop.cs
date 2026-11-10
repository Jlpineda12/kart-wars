using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// Pit lane of the active circuit, in lap distance after the finish line.
/// The lane runs along the right-hand verge of the start straight.
public class PitLane
{
    public static PitLane Current;      // null on circuits without a pit lane

    public float entry = 26f, box = 78f, exit = 130f;   // metres after the finish line
    public float laneOffset = 11f;                       // metres right of the centre line
    public float speedLimitKmh = 70f;
    public float stopSeconds = 2.2f;

    float Base => RaceManager.Instance != null ? RaceManager.Instance.FinishLineDistance : 0f;
    public float EntryD => Base + entry;
    public float BoxD   => Base + box;
    public float ExitD  => Base + exit;

    /// One box per constructor (Oct 2026): five boxes spread along the lane instead of one shared spot.
    public const int Boxes = 5;
    public const float FirstBox = 50f, BoxSpacing = 11.5f;
    public float BoxDOf(int slot) => Base + FirstBox + (((slot % Boxes) + Boxes) % Boxes) * BoxSpacing;
    public float BoxDOf(VehicleController k) => BoxDOf(BoxSlot(k));

    /// Where kart k parks in its box (same as PitStop.Park): position + facing along the lane.
    public bool BoxPose(VehicleController k, out Vector3 pos, out Quaternion rot) => BoxPose(BoxSlot(k), out pos, out rot);

    public bool BoxPose(int slot, out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero; rot = Quaternion.identity;
        var path = AIWaypointPath.Get();
        if (path == null) return false;
        float d = BoxDOf(slot);
        pos = Point(d, laneOffset);
        Vector3 t = path.GetTangentAtDistance(d); t.y = 0f;
        rot = t.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(t.normalized) : Quaternion.identity;
        return true;
    }

    /// Constructors: the team's box (teams in the race, in id order). Otherwise one box per kart index.
    public static int BoxSlot(VehicleController k)
    {
        var rm = RaceManager.Instance;
        if (k == null || rm == null || rm.karts == null) return 0;
        var id = KartIdentity.For(k);
        if (id.team >= 0)
        {
            var teams = new SortedSet<int>();
            foreach (var o in rm.karts) if (o != null && KartIdentity.For(o).team >= 0) teams.Add(KartIdentity.For(o).team);
            int i = 0; foreach (int t in teams) { if (t == id.team) return i % Boxes; i++; }
            return 0;
        }
        return Mathf.Max(0, System.Array.IndexOf(rm.karts, k)) % Boxes;
    }

    // ── Box markings in team colours (rebuilt for every race: teams change) ──
    static GameObject decor;

    /// Blender pit kit (Resources/Vehicles/Colombia/Props, from Karts_Colombia_Modular_Garage.blend).
    const string Kit = "Vehicles/Colombia/Props/";
    public static readonly string[] CrewModels =
    {
        Kit + "PitCrew_02_Escuderia_CocaSantaFe_Red", Kit + "PitCrew_04_Escuderia_Chiva_Tricolor", Kit + "PitCrew_03_Escuderia_Cafe_Green",
        Kit + "PitCrew_01_Escuderia_Millos_Blue", Kit + "PitCrew_05_Escuderia_ElDorado_Gold", Kit + "PitCrew_06_Escuderia_Chocoramo_Orange",
    };
    public const float CrewFacing = 0f;      // extra yaw if the crew models face another way than +Z

    /// Perfect crew combo: shockwave ring as the kart leaves the box.
    public static void Shockwave(Transform at)
    {
        var g = PropLib.Spawn(Kit + "VFX_Pit_05_Perfect_Exit_Shockwave", null, at.position, Quaternion.LookRotation(at.forward), 2f);
        if (g == null) return;
        foreach (var r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        g.transform.localScale = Vector3.one * 0.6f;
        g.transform.DOScale(3.2f, 0.55f).SetEase(Ease.OutCubic);
        UnityEngine.Object.Destroy(g, 0.6f);
    }

    public static void DecorateBoxes()
    {
        if (decor != null) UnityEngine.Object.Destroy(decor);
        var lane = Current;
        var path = AIWaypointPath.Get();
        var rm = RaceManager.Instance;
        if (lane == null || path == null || rm == null || rm.karts == null) return;
        decor = new GameObject("PitBoxDecor");
        var shown = new HashSet<int>();
        foreach (var k in rm.karts)
        {
            if (k == null) continue;
            int slot = BoxSlot(k);
            if (!shown.Add(slot)) continue;
            var id = KartIdentity.For(k);
            Color c = id.team >= 0 ? Teams.ColorOf(id.team) : new Color(1f, 0.82f, 0.15f);
            string label = id.team >= 0 ? Teams.CodeOf(id.team) : $"BOX {slot + 1}";
            float d = lane.BoxDOf(slot);
            Vector3 p = lane.Point(d, lane.laneOffset);
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, ~(1 << 6), QueryTriggerInteraction.Ignore)) p = hit.point;
            Vector3 t = path.GetTangentAtDistance(d); t.y = 0f; t.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, t);
            var rot = Quaternion.LookRotation(t);

            // Painted box: coloured frame on the lane
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", c);
            foreach (var (off, size) in new[] { (Vector3.zero + t * 2.4f, new Vector3(3.1f, 0.03f, 0.25f)), (-t * 2.4f, new Vector3(3.1f, 0.03f, 0.25f)),
                                                 (r * 1.55f, new Vector3(0.25f, 0.03f, 5f)), (-r * 1.55f, new Vector3(0.25f, 0.03f, 5f)) })
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(bar.GetComponent<Collider>());
                bar.transform.SetParent(decor.transform, false);
                bar.transform.SetPositionAndRotation(p + off + Vector3.up * 0.05f, rot);
                bar.transform.localScale = size;
                bar.GetComponent<Renderer>().sharedMaterial = mat;
                bar.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Target ring on the floor (where the kart stops) and the team's station gantry over the pit wall
            var ring = PropLib.Spawn(Kit + "VFX_Pit_04_QTE_Floor_Target_Ring", decor.transform, p + Vector3.up * 0.04f, rot, 2.6f);
            if (ring != null) foreach (var rr in ring.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bool gantry = PropLib.Spawn(Kit + "PitBox_Team_Station_Gantry", decor.transform, p + r * 2.9f, Quaternion.LookRotation(-r), 4.4f) != null;
            // Team board on the pit wall side
            var go = new GameObject("BoxLabel " + label);
            go.transform.SetParent(decor.transform, false);
            go.transform.position = p + r * (gantry ? 2.7f : 2.4f) + Vector3.up * (gantry ? 3.6f : 2.2f);
            go.transform.rotation = Quaternion.LookRotation(r);       // readable from the lane
            var tmp = go.AddComponent<TMPro.TextMeshPro>();
            tmp.text = label;
            tmp.fontSize = 9f;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = c;
            tmp.outlineWidth = 0.25f; tmp.outlineColor = new Color32(10, 10, 20, 255);
            tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(6f, 2f);
            if (KWTheme.Display != null) tmp.font = KWTheme.Display;
        }
    }


    public Vector3 Point(float d, float lateral)
    {
        var path = AIWaypointPath.Get();
        if (path == null) return Vector3.zero;
        Vector3 p = path.GetPointAtDistance(d);
        Vector3 t = path.GetTangentAtDistance(d);
        Vector3 right = Vector3.Cross(Vector3.up, new Vector3(t.x, 0f, t.z).normalized);
        return p + right * lateral;
    }
}

/// F1 pit stop for one kart. The driver asks for it (pit button, or the CPU
/// strategy); on the next pass of the pit entry the crew takes over: speed
/// limiter, into the box, ~2 s stop for fresh tyres, back out to the track.
[DefaultExecutionOrder(-40)]
public class PitStop : MonoBehaviour
{
    public enum Phase { None, Requested, Entering, Choosing, Stopped, Exiting }

    public Phase phase { get; private set; }
    public TyreCompound nextCompound = TyreCompound.Medium;
    public float StopTimeLeft { get; private set; }
    public int StopsMade { get; private set; }
    public bool InPitLane => phase == Phase.Entering || phase == Phase.Choosing || phase == Phase.Stopped || phase == Phase.Exiting;
    /// Tyre window (FIFA-style suggestion): highlighted card, suggestion, auto-confirm timer.
    public int ChoiceIndex { get; private set; }
    public TyreCompound Suggested { get; private set; }
    public float ChoiceTimeLeft { get; private set; }
    public const float ChoiceSeconds = 6f;
    public static bool ForceWindow;
    /// Pit stops are the driver's choice (no mandatory rule, but no set lasts the race): hards need one stop, softs are
    /// faster but need a stop. Kept as a property so the HUD / crew code paths stay in place.
    public static bool Mandatory => false;
    public bool MandatoryPending => Mandatory && StopsMade == 0 && !(RelayRace.Active && RelayRace.MateOf(kart) != null);
    /// The crew called the driver in for the mandatory stop (can't be cancelled).
    public bool Forced { get; private set; }

    public event Action<Phase> OnPhase;

    VehicleController kart;
    int hint = -1;
    float lastDist;

    public static PitStop For(VehicleController v)
    {
        var p = v.GetComponent<PitStop>();
        return p != null ? p : v.gameObject.AddComponent<PitStop>();
    }

    void Awake() => kart = GetComponent<VehicleController>();

    public void ResetPit()
    {
        Release();
        SetPhase(Phase.None);
        StopsMade = 0;
        Forced = false;
        BestStopTime = 0f;
    }

    /// Pit button: ask for a stop / cancel it. The tyres are chosen in the box.
    public void CycleRequest()
    {
        if (InPitLane || PitLane.Current == null) return;
        if (phase == Phase.None) { nextCompound = SuggestedCompound(); SetPhase(Phase.Requested); }
        else if (Forced) { Sfx.Play("Hit", 0.4f); return; }           // mandatory stop: the crew insists
        else SetPhase(Phase.None);
        Sfx.Play("RouletteTick", 0.7f);
    }

    /// Fastest compound that still lasts the remaining laps (else the hardest).
    public TyreCompound SuggestedCompound(int lapsLeftOverride = -1)
    {
        int left = lapsLeftOverride >= 0 ? lapsLeftOverride : LapsLeft();
        for (int c = 0; c < 3; c++)
            if (1f / Tyres.Get((TyreCompound)c).wearPerLap >= left + 0.1f) return (TyreCompound)c;
        return TyreCompound.Hard;
    }

    public int LapsToGo => LapsLeft();

    bool ChoosesOwnTyres()
    {
        var id = KartIdentity.For(kart);
        var input = kart.GetComponent<KartInputHandler>();
        if (id != null && id.IsLocalHuman && ForceWindow) return true;     // test flag
        return id != null && id.IsLocalHuman && !KartGameModeManager.AutopilotHumans && input != null && input.enabled;
    }

    public void Request(TyreCompound compound)
    {
        if (InPitLane || PitLane.Current == null) return;
        nextCompound = compound;
        if (phase == Phase.None) SetPhase(Phase.Requested);
    }

    /// Laps still to drive, with the fraction of the current lap.
    float LapsLeftExact()
    {
        var rm = RaceManager.Instance;
        var lt = rm != null ? rm.GetLap(kart) : null;
        var path = AIWaypointPath.Get();
        if (rm == null || lt == null || path == null) return LapsLeft();
        float into = Mathf.Repeat(lt.DistanceAlongPath - rm.FinishLineDistance, path.TotalLength) / Mathf.Max(1f, path.TotalLength);
        return Mathf.Max(0f, rm.totalLaps - lt.currentLap - into);
    }

    int LapsLeft()
    {
        var rm = RaceManager.Instance;
        var lt = rm != null ? rm.GetLap(kart) : null;
        return rm == null || lt == null ? 1 : Mathf.Max(0, rm.totalLaps - lt.currentLap);
    }

    void SetPhase(Phase p)
    {
        if (phase == p) return;
        phase = p;
        if (p == Phase.Entering) { StackWait = 0f; stackNoted = false; Crew(PitCrew.Mode.Ready); }
        if (p == Phase.None || p == Phase.Exiting) Forced = false;
        if (p != Phase.Choosing && p != Phase.Stopped && kart != null) kart.pitPark = false;
        OnPhase?.Invoke(p);
    }

    void Update()
    {
        if (kart == null) return;
        var lane = PitLane.Current;
        var rm = RaceManager.Instance;
        var path = AIWaypointPath.Get();
        GhostInPitLane();

        if (RelayRace.IsBenched(kart))
        {
            // On the pit wall: PIT calls the team-mate in
            if (kart.pitPressed) { kart.pitPressed = false; if (!kart.remoteControlled) RelayRace.Instance.CallIn(kart); }
            return;
        }
        if (kart.pitPressed) { kart.pitPressed = false; if (!kart.remoteControlled) CycleRequest(); }
        if (kart.remoteControlled && lane != null) RemoteCrew(lane);
        if (lane == null || path == null || rm == null || rm.state != RaceState.Racing || kart.remoteControlled)
        {
            if (InPitLane) { Release(); SetPhase(Phase.None); }
            return;
        }

        CpuStrategy();
        MandatoryCheck(rm);
        PunctureCheck(rm);

        float d = path.Project(kart.sphere.position, ref hint, out _, out _);
        float L = path.TotalLength;
        float sinceEntry = Mathf.Repeat(d - lane.EntryD, L);         // 0.. just after the entry
        bool jumped = Mathf.Abs(Mathf.DeltaAngle(lastDist / L * 360f, d / L * 360f)) > 40f; // respawn / teleport
        lastDist = d;

        switch (phase)
        {
            case Phase.Requested:
                // Take the entry when it comes up (finished karts don't pit)
                var lt = rm.GetLap(kart);
                if (lt != null && lt.finished) { SetPhase(Phase.None); break; }
                if (sinceEntry < 12f && !kart.isSpunOut)
                {
                    // One car per team in the pits: with the team-mate in the lane, stay out and box next lap
                    if (MateInPits())
                    {
                        if (!stayOutNoted) { stayOutNoted = true; Note("TEAM-MATE IN THE PITS  -  STAY OUT, BOX NEXT LAP", new Color(1f, 0.7f, 0.2f)); }
                        break;
                    }
                    SetPhase(Phase.Entering);
                }
                else if (sinceEntry >= 12f) stayOutNoted = false;
                break;

            case Phase.Entering:
            {
                if (jumped || sinceEntry > lane.exit - lane.entry + 5f) { Release(); SetPhase(Phase.None); break; }
                float toBox = Mathf.Repeat(lane.BoxDOf(kart) - d + L * 0.5f, L) - L * 0.5f;
                Drive(lane, d, lane.laneOffset, lane.speedLimitKmh * Mathf.Clamp01(0.35f + toBox / 25f));
                // DOUBLE STACK: the team-mate is still in our box → queue behind him
                if (toBox < 13f && toBox > 1.2f && BoxBusy(lane))
                {
                    kart.pitHold = true;
                    StackWait += Time.deltaTime;
                    if (!stackNoted) { stackNoted = true; Note("DOUBLE STACK  -  WAIT FOR YOUR TEAM-MATE", new Color(1f, 0.7f, 0.2f)); }
                    break;
                }
                if (toBox < 1.2f || (toBox < 6f && kart.currentSpeedKmh < 6f))
                {
                    if (ChoosesOwnTyres())
                    {
                        // Human driver: the tyre window opens (suggested card highlighted)
                        Suggested = SuggestedCompound();
                        ChoiceIndex = (int)Suggested;
                        ChoiceTimeLeft = ChoiceSeconds;
                        SetPhase(Phase.Choosing);
                    }
                    else BeginWork();
                }
                break;
            }

            case Phase.Choosing:
            {
                kart.pitOverride = true;
                kart.pitHold = true;
                kart.pitSteer = 0f;
                Park(lane, path);
                var input = kart.GetComponent<KartInputHandler>();
                if (input != null)
                {
                    if (input.MenuLeft && ChoiceIndex > 0) { ChoiceIndex--; Sfx.Play("RouletteTick", 0.8f); }
                    if (input.MenuRight && ChoiceIndex < 2) { ChoiceIndex++; Sfx.Play("RouletteTick", 0.8f); }
                }
                ChoiceTimeLeft -= Time.deltaTime;
                if ((input != null && input.MenuConfirm) || ChoiceTimeLeft <= 0f)
                {
                    nextCompound = (TyreCompound)ChoiceIndex;
                    Sfx.Play("ItemGet", 0.6f);
                    BeginWork();
                }
                break;
            }

            case Phase.Stopped:
            {
                kart.pitOverride = true;
                kart.pitHold = true;
                kart.pitSteer = 0f;
                Park(lane, path);
                StopClock += Time.deltaTime;
                bool human = ChoosesOwnTyres();
                bool throttleNow = HumanThrottle();
                bool throttleDown = throttleNow && !prevThrottle;
                prevThrottle = throttleNow;
                if (!WaitingRelease)
                {
                    if (human && Combo.Count > 0)
                    {
                        // The driver IS the pit crew: the tyres are on only when the combo is landed (no clock)
                        UpdateCombo();
                        if (!ComboComplete) break;
                    }
                    else
                    {
                        StopTimeLeft -= Time.deltaTime;
                        if (StopTimeLeft > 0f) break;
                    }
                    if (RelayRace.Active && RelayRace.Instance.TrySwap(kart, nextCompound))
                    {
                        StopsMade++;
                        Release();
                        SetPhase(Phase.None);
                        break;
                    }
                    // Perfect combo (no break, quick): the tyre blankets were on (warm tyres) and a launch turbo waits at the exit
                    bool perfect = human && ComboPerfect;
                    kart.FitTyres(nextCompound, perfect);       // out of the pits: cold, unless the combo was perfect
                    exitTurbo = perfect;
                    if (human) Note(perfect ? $"PERFECT  {ComboFinishTime:0.00} s" : $"COMBO  {ComboFinishTime:0.00} s",
                                    perfect ? new Color(0.3f, 1f, 0.45f) : new Color(1f, 0.75f, 0.3f));
                    StopsMade++;
                    CrewJump(false);
                    Sfx.Play("ItemGet", 0.8f);
                    if (!human) { LastStopTime = StopClock; NoteBest(); SetPhase(Phase.Exiting); break; }
                    WaitingRelease = true; GreenClock = 0f;          // the light goes green: your reaction
                    break;
                }
                GreenClock += Time.deltaTime;
                if (throttleDown || GreenClock > 1.4f)
                {
                    LastReaction = throttleDown ? GreenClock : 1.4f;
                    LastStopTime = StopClock;
                    NoteBest();
                    WaitingRelease = false;
                    if (LastReaction < 0.3f)
                    {
                        KartMomentum.For(kart)?.Add(2f);
                        Note($"PERFECT RELEASE  {LastStopTime:0.00} s", new Color(0.3f, 1f, 0.45f));
                        Sfx.Play("BoostPad", 0.6f);
                    }
                    else Note($"STOP {LastStopTime:0.00} s  <size=70%>REACTION {LastReaction:0.00}</size>", LastReaction < 0.6f ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.55f, 0.35f));
                    SetPhase(Phase.Exiting);
                }
                break;
            }

            case Phase.Exiting:
            {
                float toExit = Mathf.Repeat(lane.ExitD - d + L * 0.5f, L) - L * 0.5f;
                // Ease back towards the racing lanes over the last 25 m of the lane
                float lat = Mathf.Lerp(roadMerge, lane.laneOffset, Mathf.Clamp01(toExit / 25f));
                Drive(lane, d, lat, lane.speedLimitKmh);
                if (toExit < 0f || jumped)
                {
                    Release(); SetPhase(Phase.None);
                    if (exitTurbo && !jumped) { exitTurbo = false; kart.ApplyExternalBoost(1.35f, 2.2f, 4); Sfx.Play("BoostPad", 0.7f); PitLane.Shockwave(kart.transform); }
                }
                break;
            }
        }
    }

    const float roadMerge = 4f;

    // ── Release mini-game (humans): crew works, the light goes green, you launch ──
    public const float JumpPenalty = 0.8f;
    public bool WaitingRelease { get; private set; }
    public float StopClock { get; private set; }
    public float GreenClock { get; private set; }
    public float LastStopTime { get; private set; }
    /// Quickest stop of this race (constructors FASTEST STOP bonus). Remote karts: from snapshots.
    public float BestStopTime { get; private set; }
    void NoteBest() { if (LastStopTime > 0.1f && (BestStopTime <= 0f || LastStopTime < BestStopTime)) BestStopTime = LastStopTime; }
    public void SetRemoteBestStop(float t) { if (t > 0.1f) BestStopTime = t; }
    public float LastReaction { get; private set; }
    bool prevThrottle;

    void Note(string text, Color c)
    {
        foreach (var hud in FindObjectsByType<RaceHUD>()) if (hud.vehicle == kart) hud.ShowBanner(text, c, 1.8f);
    }

    // ── Pit lane: karts in it don't collide with other karts (the lane is only one kart wide) ──
    static readonly Dictionary<PitStop, bool> ghostState = new Dictionary<PitStop, bool>();
    float ghostCheck;
    Collider myCol;

    bool InLaneNow => InPitLane || kart.remoteInPit;

    void GhostInPitLane()
    {
        ghostCheck -= Time.deltaTime;
        bool now = InLaneNow;
        if (ghostCheck > 0f && ghostState.TryGetValue(this, out bool was) && was == now) return;
        ghostCheck = 0.25f;
        ghostState[this] = now;
        if (myCol == null && kart.sphere != null) myCol = kart.sphere.GetComponent<Collider>();
        if (myCol == null) return;
        foreach (var other in VehicleController.All)
        {
            if (other == null || other == kart || other.sphere == null) continue;
            var oc = other.sphere.GetComponent<Collider>();
            if (oc == null) continue;
            var op = other.GetComponent<PitStop>();
            bool otherIn = op != null ? op.InLaneNow : other.remoteInPit;
            Physics.IgnoreCollision(myCol, oc, now || otherIn);
        }
    }

    void OnDisable() => ghostState.Remove(this);

    bool stayOutNoted;

    /// Constructors: the team-mate is somewhere in the pit lane (ours or a remote kart).
    bool MateInPits()
    {
        if (!Constructors.Active) return false;
        var mate = Constructors.MateOf(kart);
        if (mate == null) return false;
        var mp = mate.GetComponent<PitStop>();
        return (mp != null && !mate.remoteControlled && mp.InPitLane) || (mate.remoteControlled && mate.remoteInPit);
    }

    /// Seconds lost queueing behind the team-mate in this stop (double stack).
    public float StackWait { get; private set; }
    bool stackNoted;

    /// Constructors: the team-mate's car sits in the shared box (stopped there or being serviced).
    bool BoxBusy(PitLane lane)
    {
        if (!Constructors.Active) return false;
        var mate = Constructors.MateOf(kart);
        if (mate == null) return false;
        var mp = mate.GetComponent<PitStop>();
        if (mp != null && !mate.remoteControlled)
            return mp.phase == Phase.Choosing || mp.phase == Phase.Stopped;
        // Remote mate: his pit phase isn't replicated, his position is
        Vector3 box = lane.Point(lane.BoxDOf(kart), lane.laneOffset);
        Vector3 off = mate.transform.position - box; off.y = 0f;
        return off.magnitude < 7f && mate.currentSpeedKmh < 6f;
    }

    /// A puncture: the crew calls the kart in (it limps there at reduced speed).
    void PunctureCheck(RaceManager rm)
    {
        if (!kart.punctured || phase != Phase.None) return;
        var lt = rm.GetLap(kart);
        if (lt == null || lt.finished) return;
        Request(SuggestedCompound());
        Forced = true;
        var id = KartIdentity.For(kart);
        if (id != null && id.IsLocalHuman)
        {
            Note("PUNCTURE!  LIMP BACK TO THE PITS", new Color(1f, 0.3f, 0.25f));
            Sfx.Play("Hit", 0.8f);
            if (TeamRadio.Instance != null)
                TeamRadio.Instance.Engineer("PUNCTURE! WORN TYRES DON'T SURVIVE HITS. BOX THIS LAP, WE'RE READY FOR YOU", new Color(1f, 0.3f, 0.25f), true);
        }
    }

    // ── Pit combo (humans), fighting-game style ──
    // Every stop draws two "moves" (a motion + an attack button, like ↓ → + PUNCH) from a move list.
    // No clock: the tyres go on only when the whole combo is landed, so the stop lasts exactly as long
    // as the driver takes. A wrong input breaks the combo back to the start of the current move.
    // No break and done within PerfectTime = PERFECT: warm tyres + exit turbo.
    public enum ComboKey : byte { Up, Down, Left, Right, Punch, Kick }
    public const float PerfectTime = 3.4f;
    static readonly ComboKey[][] Moves =
    {
        new[] { ComboKey.Down, ComboKey.Right, ComboKey.Punch },               // fireball
        new[] { ComboKey.Down, ComboKey.Left, ComboKey.Kick },                 // spin kick
        new[] { ComboKey.Right, ComboKey.Right, ComboKey.Punch },              // dash punch
        new[] { ComboKey.Left, ComboKey.Left, ComboKey.Kick },                 // back dash kick
        new[] { ComboKey.Left, ComboKey.Right, ComboKey.Punch },               // charge punch
        new[] { ComboKey.Down, ComboKey.Up, ComboKey.Kick },                   // flash kick
        new[] { ComboKey.Right, ComboKey.Down, ComboKey.Right, ComboKey.Punch },// uppercut
        new[] { ComboKey.Down, ComboKey.Down, ComboKey.Kick },                 // sweep
        new[] { ComboKey.Up, ComboKey.Down, ComboKey.Punch },                  // ground pound
        new[] { ComboKey.Left, ComboKey.Down, ComboKey.Right, ComboKey.Kick },  // half circle
    };
    public int ComboSerial { get; private set; }         // +1 per new combo (HUD rebuilds its icons)
    public readonly List<ComboKey> Combo = new List<ComboKey>();
    public readonly List<int> ComboMoveStarts = new List<int>();   // index where each move begins (HUD "+" gaps)
    public int ComboDone { get; private set; }
    public int ComboBreaks { get; private set; }
    public float ComboFlash { get; private set; }        // > 0: the combo just broke (HUD shake / red)
    public float ComboHit { get; private set; }          // > 0: last press was right (HUD punch)
    public float ComboFinishTime { get; private set; }   // stop clock when the last input landed
    public bool ComboActive => phase == Phase.Stopped && !WaitingRelease && Combo.Count > 0 && ComboDone < Combo.Count;
    public bool ComboComplete => Combo.Count > 0 && ComboDone >= Combo.Count;
    public bool ComboPerfect => ComboComplete && ComboBreaks == 0 && ComboFinishTime <= PerfectTime;
    /// Test flag -kwcombobot: lands the combo by itself (soak tests / screenshots).
    public static bool ComboBot;
    float comboBotClock;
    bool exitTurbo;

    void StartCombo()
    {
        Combo.Clear(); ComboMoveStarts.Clear(); ComboSerial++;
        ComboDone = 0; ComboBreaks = 0; ComboFlash = 0f; ComboHit = 0f; exitTurbo = false; comboBotClock = 0f;
        int a = UnityEngine.Random.Range(0, Moves.Length), b;
        do b = UnityEngine.Random.Range(0, Moves.Length); while (b == a);
        foreach (int m in new[] { a, b }) { ComboMoveStarts.Add(Combo.Count); Combo.AddRange(Moves[m]); }
    }

    int CurrentMoveStart()
    {
        int start = 0;
        foreach (int m in ComboMoveStarts) if (m <= ComboDone) start = m;
        return start;
    }

    // The crew holds the kart (VehicleController overwrites throttleHeld in the box), so the green-light
    // release reads the player's own throttle (solo, split-screen and online alike).
    bool HumanThrottle()
    {
        var input = kart.GetComponent<KartInputHandler>();
        return input != null && input.enabled ? input.RawThrottle : kart.throttleHeld;
    }

    void UpdateCombo()
    {
        ComboFlash = Mathf.Max(0f, ComboFlash - Time.deltaTime);
        ComboHit = Mathf.Max(0f, ComboHit - Time.deltaTime);
        if (ComboComplete) return;
        int pressed = -1;
        var input = kart.GetComponent<KartInputHandler>();
        if (ComboBot)
        {
            comboBotClock += Time.deltaTime;
            if (comboBotClock > 0.3f) { comboBotClock = 0f; pressed = (int)Combo[ComboDone]; }
        }
        else if (input != null && input.enabled)
        {
            if (input.MenuUp) pressed = (int)ComboKey.Up;
            else if (input.MenuDown) pressed = (int)ComboKey.Down;
            else if (input.MenuLeft) pressed = (int)ComboKey.Left;
            else if (input.MenuRight) pressed = (int)ComboKey.Right;
            else if (input.PunchPressed) pressed = (int)ComboKey.Punch;
            else if (input.KickPressed) pressed = (int)ComboKey.Kick;
        }
        if (pressed < 0) return;
        if (pressed == (int)Combo[ComboDone])
        {
            ComboDone++;
            ComboHit = 0.18f;
            bool finisher = ComboDone == Combo.Count || ComboMoveStarts.Contains(ComboDone);
            Sfx.Play(finisher ? "Hit" : "RouletteTick", finisher ? 0.55f : 1f);
            if (ComboComplete) { ComboFinishTime = StopClock; Sfx.Play(ComboBreaks == 0 ? "ItemGet" : "RouletteTick", 0.9f); }
        }
        else
        {
            // Combo broken: back to the start of this move
            ComboBreaks++;
            ComboFlash = 0.45f;
            ComboDone = CurrentMoveStart();
            Sfx.Play("Hit", 0.4f);
        }
    }

    void BeginWork()
    {
        stackNoted = false;
        StopClock = 0f; GreenClock = 0f; WaitingRelease = false; prevThrottle = HumanThrottle();
        StopTimeLeft = PitLane.Current != null ? PitLane.Current.stopSeconds : 2.2f;
        if (RelayRace.Active && RelayRace.MateOf(kart) != null) StopTimeLeft += RelayRace.SwapExtraSeconds;
        Combo.Clear(); ComboMoveStarts.Clear();
        if (ChoosesOwnTyres()) StartCombo();          // the driver does the crew's job: no clock, the combo is the stop
        else exitTurbo = false;
        SetPhase(Phase.Stopped);
        CrewJump(true);
    }

    /// Tyres destroyed: the rescue drone dropped the kart in its box. Straight to the tyre change.
    public void ArriveByDrone()
    {
        var path = AIWaypointPath.Get();
        if (path == null || PitLane.Current == null) return;
        hint = -1;
        lastDist = path.Project(kart.sphere.position, ref hint, out _, out _);
        if (ChoosesOwnTyres())
        {
            Suggested = SuggestedCompound();
            ChoiceIndex = (int)Suggested;
            ChoiceTimeLeft = ChoiceSeconds;
            SetPhase(Phase.Choosing);
        }
        else BeginWork();
        Forced = true;
    }

    /// Relay: this driver takes over in the box and leaves with the crew driving.
    public void LaunchFromBox()
    {
        var lane = PitLane.Current;
        var path = AIWaypointPath.Get();
        if (lane == null || path == null) return;
        Vector3 p = lane.Point(lane.BoxDOf(kart), lane.laneOffset);
        if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, ~(1 << 6), QueryTriggerInteraction.Ignore)) p = hit.point;
        Vector3 t = path.GetTangentAtDistance(lane.BoxDOf(kart));
        kart.PlaceAt(p + Vector3.up * 0.9f, Quaternion.LookRotation(new Vector3(t.x, 0f, t.z)));
        hint = -1;
        lastDist = path.Project(kart.sphere.position, ref hint, out _, out _);
        StopsMade++;
        SetPhase(Phase.Exiting);
        Sfx.Play("BoostPad", 0.5f);
    }

    void Drive(PitLane lane, float d, float lateral, float limit)
    {
        Vector3 target = lane.Point(d + 9f, lateral);
        Vector3 to = target - kart.transform.position; to.y = 0f;
        float angle = Vector3.SignedAngle(new Vector3(kart.transform.forward.x, 0f, kart.transform.forward.z), to, Vector3.up);
        kart.pitOverride = true;
        kart.pitHold = false;
        kart.pitSteer = Mathf.Clamp(angle / 22f, -1f, 1f);
        kart.pitSpeedLimitKmh = Mathf.Max(18f, limit);
    }

    /// The kart sits fully inside its painted box: the crew rolls it onto the marks.
    void Park(PitLane lane, AIWaypointPath path)
    {
        float d = lane.BoxDOf(kart);
        kart.pitParkPos = lane.Point(d, lane.laneOffset);
        Vector3 t = path.GetTangentAtDistance(d);
        kart.pitParkYaw = Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg;
        kart.pitPark = true;
    }

    void Release()
    {
        WaitingRelease = false;
        if (kart == null) return;
        kart.pitPark = false;
        kart.pitOverride = false;
        kart.pitHold = false;
        kart.pitSpeedLimitKmh = 0f;
        StopTimeLeft = 0f;
        Crew(PitCrew.Mode.Ready);       // only frees the box crew (they cheered once at the box; they never follow the kart out)
    }

    /// Nobody can skip the mandatory stop: two laps from the end the crew calls you in.
    void MandatoryCheck(RaceManager rm)
    {
        if (!MandatoryPending || phase != Phase.None) return;
        var lt = rm.GetLap(kart);
        if (lt == null || lt.finished || LapsLeft() > 2) return;
        Request(SuggestedCompound());
        Forced = true;
        var id = KartIdentity.For(kart);
        if (id.IsLocalHuman && TeamRadio.Instance != null)
            TeamRadio.Instance.Engineer("MANDATORY PIT STOP: BOX THIS LAP, WE BRING YOU IN", new Color(1f, 0.82f, 0.2f), true);
    }

    // ── CPU strategy ───────────────────────────────────────────
    void CpuStrategy()
    {
        var id = KartIdentity.For(kart);
        if (id == null || (id.isHuman && !KartGameModeManager.AutopilotHumans) || phase != Phase.None) return;
        int left = LapsLeft();
        if (left < 1) return;
        // Box when the tyres go off the cliff, or when they clearly won't reach the flag
        float exact = LapsLeftExact();
        float threshold = exact >= 1.5f ? 0.68f : 0.8f;
        float projected = kart.tireWear + exact * Tyres.Get(kart.tyreCompound).wearPerLap;
        // Look ahead: the pit entry only comes once a lap. If these tyres won't survive until the
        // entry after the next one, box at the next one.
        bool lastChance = false;
        var lane = PitLane.Current; var path = AIWaypointPath.Get(); var rm = RaceManager.Instance;
        var lt = rm != null ? rm.GetLap(kart) : null;
        if (lane != null && path != null && lt != null && exact > 0.6f)
        {
            float L = Mathf.Max(1f, path.TotalLength);
            float toEntry = Mathf.Repeat(lane.EntryD - lt.DistanceAlongPath, L) / L;      // laps until the next entry
            float rate = Tyres.Get(kart.tyreCompound).wearPerLap;
            bool lapAfterNeeded = exact > toEntry + 0.15f;
            lastChance = kart.tireWear >= 0.3f && toEntry < 0.3f && lapAfterNeeded && kart.tireWear + (toEntry + 1f) * rate >= 0.95f
                         && kart.tireWear + exact * rate >= 0.98f;
        }
        // VSC: a cheap stop for anyone with used tyres and a few laps to go
        // (only brings forward a stop these tyres need anyway: they won't reach the flag)
        bool vscStop = SafetyCar.Active && SafetyCar.TimeLeft > 6f && exact > 1f && kart.tireWear >= 0.25f
                       && kart.tireWear + exact * Tyres.Get(kart.tyreCompound).wearPerLap > 0.95f;
        // UNDERCUT: close behind a rival on older tyres → pit first, fresh rubber wins it back
        bool undercut = UndercutCall(rm, lt, exact);
        if (vscStop || undercut || lastChance || kart.tireWear >= threshold || (kart.tireWear >= 0.5f && projected >= 0.98f))
        {
            // New set: the fastest one that lasts the rest of the race
            var next = exact <= Tyres.CpuLife(TyreCompound.Soft) ? TyreCompound.Soft
                     : exact <= Tyres.CpuLife(TyreCompound.Medium) ? TyreCompound.Medium : TyreCompound.Hard;
            Request(next);
        }
    }

    int undercutLap = -1;

    /// CPU undercut: 0.4–3 s behind the kart ahead, own tyres past 42%, lap 2+, at least 4 laps to go,
    /// near the pit entry. Hard / Expert CPUs try it more (decided once per lap).
    bool UndercutCall(RaceManager rm, LapTracker lt, float exact)
    {
        if (rm == null || lt == null || exact < 4f || kart.tireWear < 0.42f || lt.currentLap < 1 || undercutLap == lt.currentLap) return false;
        var lane = PitLane.Current; var path = AIWaypointPath.Get(); var timing = RaceTiming.Instance;
        if (lane == null || path == null || timing == null) return false;
        float L = Mathf.Max(1f, path.TotalLength);
        float toEntry = Mathf.Repeat(lane.EntryD - lt.DistanceAlongPath, L) / L;
        if (toEntry > 0.12f) return false;
        undercutLap = lt.currentLap;
        int i = -1;
        for (int j = 0; j < rm.Standings.Count; j++) if (rm.Standings[j] == kart) { i = j; break; }
        if (i <= 0) return false;
        var ahead = rm.Standings[i - 1];
        if (KartIdentity.SameTeam(ahead, kart)) return false;
        float gap = timing.GapTo(kart, ahead);
        if (float.IsNaN(gap) || gap < 0.4f || gap > 3f) return false;
        var ap = ahead.GetComponent<PitStop>();
        if (ap != null && ap.phase != Phase.None) return false;            // he's boxing anyway
        float chance = KartAIInput.GlobalDifficulty >= AIDifficulty.Hard ? 0.55f : KartAIInput.GlobalDifficulty == AIDifficulty.Normal ? 0.3f : 0.1f;
        return UnityEngine.Random.value < chance;
    }

    // ── Crew: one shared crew per box (Core/PitCrew.cs) ──
    void Crew(PitCrew.Mode mode)
    {
        var c = PitCrew.For(kart);
        if (c != null) c.Set(mode, kart);
    }

    void CrewJump(bool start) => Crew(start ? PitCrew.Mode.Work : PitCrew.Mode.Cheer);

    // Online: another player's kart runs its pit stop on its own machine. Here its box crew follows
    // what we see (snapshot pit flag + parked in the box): READY when it enters the lane, WORK while
    // it stands in the box, CHEER as it drives off. No extra network message.
    bool remoteWasIn, remoteWorking;

    void RemoteCrew(PitLane lane)
    {
        bool inLane = kart.remoteInPit;
        if (inLane && !remoteWasIn) Crew(PitCrew.Mode.Ready);
        float speed = kart.NetVelocity.magnitude * 3.6f;
        if (inLane && lane.BoxPose(kart, out Vector3 bp, out _))
        {
            Vector3 off = kart.transform.position - bp; off.y = 0f;
            bool parked = off.magnitude < 2.5f && speed < 4f;
            if (parked && !remoteWorking) { remoteWorking = true; Crew(PitCrew.Mode.Work); }
            else if (remoteWorking && !parked && speed > 6f) { remoteWorking = false; Crew(PitCrew.Mode.Cheer); }
        }
        else if (!inLane && remoteWorking) { remoteWorking = false; Crew(PitCrew.Mode.Cheer); }
        remoteWasIn = inLane;
    }

}

/// The pit crew of ONE box (Oct 30): 5 PEAK mechanics (Resources/Pilots/PEAK_Crew_XX: work shirt in
/// the team colour, hi-vis, tool belt, headset). There is a single crew per box, shared by every kart
/// that uses the box (team-mates, or karts sharing one of the 5 boxes) — it used to be one crew per
/// kart, so two crews stood inside each other ("two pits on top of each other").
///  READY  crouched around the box with the wheel guns, waiting (also between stops)
///  WORK   jack man pumps the jack in front, 4 wheel guns on one knee at the wheels
///  CHEER  as the kart leaves (once, at the box — never at the pit exit), then back to READY
/// Props from Blender (kw_trophy_and_crew_props.py): wheel gun in the right hand, trolley jack in
/// front of the nose with its lever aimed at the jack man's hands every frame.
public class PitCrew : MonoBehaviour
{
    public enum Mode { Ready, Work, Cheer }

    static readonly Dictionary<int, PitCrew> boxes = new Dictionary<int, PitCrew>();
    static PitLane lane;

    readonly PeakPilot[] men = new PeakPilot[5];
    readonly Transform[] hands = new Transform[5];
    readonly Transform[] guns = new Transform[5];
    Transform jack, lever, jackHandL;
    int slot;
    Mode mode = Mode.Ready;
    VehicleController owner;
    Tween back;
    const float Scale = 0.9f;

    /// The crew of `kart`'s box (spawned the first time it is needed).
    public static PitCrew For(VehicleController kart)
    {
        var l = PitLane.Current;
        if (l == null || kart == null) return null;
        if (l != lane)
        {
            foreach (var c in boxes.Values) if (c != null) Destroy(c.gameObject);
            boxes.Clear();
            lane = l;
        }
        int s = Mathf.Max(0, PitLane.BoxSlot(kart));
        if (boxes.TryGetValue(s, out var crew) && crew != null) return crew;
        crew = new GameObject("PitCrew Box " + s).AddComponent<PitCrew>();
        crew.slot = s;
        crew.Spawn(TeamColor(kart));
        boxes[s] = crew;
        return crew;
    }

    static Color TeamColor(VehicleController kart)
    {
        var id = KartIdentity.For(kart);
        if (id == null) return Color.white;
        if (Teams.HasRoles && id.team >= 0) return Teams.ColorOf(id.team);
        return id.color;
    }

    void Spawn(Color shirt)
    {
        var block = new MaterialPropertyBlock();
        var gunPrefab = Resources.Load<GameObject>("Items/CrewProp_WheelGun");
        for (int i = 0; i < men.Length; i++)
        {
            int who = (slot * 3 + i * 2) % PeakPilot.Keys.Length;
            var prefab = Resources.Load<GameObject>("Pilots/PEAK_Crew_" + PeakPilot.Keys[who]);
            var p = prefab != null ? PeakPilot.SpawnModel(prefab, transform, "CrewReady", who) : null;
            if (p == null) continue;
            p.name = "Mechanic " + i;
            p.transform.localScale = Vector3.one * Scale;
            foreach (var r in p.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                    if (mats[m] != null && mats[m].name.StartsWith("M_PEAK_CrewTop"))
                    {
                        r.GetPropertyBlock(block, m);
                        block.SetColor("_BaseColor", shirt);
                        r.SetPropertyBlock(block, m);
                    }
            }
            // desync the loops a little so five people never move as one
            var a = p.GetComponentInChildren<Animation>();
            if (a != null) foreach (AnimationState st in a) st.speed = 0.92f + 0.16f * ((i * 37 % 10) / 10f);
            men[i] = p;
            hands[i] = Bone(p.transform, "Hand.R");
            if (i == 0) jackHandL = Bone(p.transform, "Hand.L");
            if (i > 0 && gunPrefab != null)
            {
                guns[i] = Instantiate(gunPrefab, transform).transform;
                guns[i].localScale = Vector3.one * Scale;
            }
        }
        var jp = Resources.Load<GameObject>("Items/CrewProp_Jack");
        if (jp != null) { jack = Instantiate(jp, transform).transform; jack.localScale = Vector3.one * Scale; }
        var lp = Resources.Load<GameObject>("Items/CrewProp_JackLever");
        if (lp != null) lever = Instantiate(lp, transform).transform;
        foreach (var r in GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
    }

    static Transform Bone(Transform root, string name)
    {
        string alt = name.Replace('.', '_');
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name || t.name == alt || t.name.EndsWith(":" + name)) return t;
        return null;
    }

    /// kart asks its box crew to do something. A crew busy with another kart ignores READY requests.
    public void Set(Mode m, VehicleController kart)
    {
        if (m == Mode.Ready && owner != null && owner != kart && (mode == Mode.Work || mode == Mode.Cheer)) return;
        owner = m == Mode.Ready ? null : kart;
        if (placed && mode == m) return;
        back?.Kill();
        Place(m, kart);
        if (m == Mode.Cheer) back = DOVirtual.DelayedCall(1.8f, () => { if (this != null) Set(Mode.Ready, null); }, false);
    }

    bool placed;
    Vector3 centre, fwd, right;

    void Place(Mode m, VehicleController kart)
    {
        if (lane == null) return;
        if (!placed)
        {
            if (!lane.BoxPose(slot, out centre, out Quaternion rot)) return;
            fwd = rot * Vector3.forward; right = rot * Vector3.right;
            placed = true;
        }
        Vector3[] spots = { fwd * 2.0f, fwd * 0.72f + right * 1.02f, fwd * 0.72f - right * 1.02f, -fwd * 0.72f + right * 1.02f, -fwd * 0.72f - right * 1.02f };
        string[] work = { "CrewJack", "CrewWork", "CrewWork", "CrewWork", "CrewWork" };
        for (int i = 0; i < men.Length; i++)
        {
            var c = men[i];
            if (c == null) continue;
            Vector3 at = Ground(centre + spots[i]);
            c.transform.position = at;
            Vector3 face = centre - at; face.y = 0f;
            if (m == Mode.Cheer) face = fwd + (at - centre).normalized * 0.4f;     // turn to the lane exit, waving the kart off
            if (m == Mode.Ready && i > 0) face = Vector3.Lerp(face.normalized, -fwd, 0.35f);   // half an eye on the incoming kart
            face.y = 0f;
            if (face.sqrMagnitude > 0.01f)
            {
                var want = Quaternion.LookRotation(face.normalized);
                c.transform.DOKill();
                if (mode == m && m == Mode.Ready) c.transform.rotation = want;
                else c.transform.DORotateQuaternion(want, 0.3f).SetEase(Ease.OutQuad);
            }
            string clip = m == Mode.Ready ? "CrewReady" : m == Mode.Work ? work[i] : "Cheer";
            c.Play(clip, 0.3f);
        }
        if (jack != null)
        {
            jack.position = Ground(centre + fwd * 1.18f);
            jack.rotation = Quaternion.LookRotation(-fwd);         // saddle (Blender -Y = Unity +Z) under the nose, lever pivot towards the jack man
        }
        mode = m;
    }

    static Vector3 Ground(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 5f, ~(1 << 6), QueryTriggerInteraction.Ignore)) return hit.point;
        return p;
    }

    void LateUpdate()
    {
        // wheel guns ride in the right hand, pointing where the mechanic faces (at the wheel nut)
        for (int i = 1; i < men.Length; i++)
        {
            if (guns[i] == null || hands[i] == null || men[i] == null) continue;
            Vector3 f = men[i].transform.forward;
            guns[i].rotation = Quaternion.LookRotation(Vector3.Lerp(f, Vector3.down, mode == Mode.Cheer ? 0.6f : 0.12f).normalized, Vector3.up);
            guns[i].position = hands[i].position - guns[i].up * 0.03f;
        }
        // jack lever: from the pivot at the back of the jack to the jack man's hands (lying down while cheering)
        if (lever != null && jack != null)
        {
            Vector3 pivot = jack.TransformPoint(new Vector3(0f, 0.1f, -0.24f));
            Vector3 grip = hands[0] != null && jackHandL != null ? (hands[0].position + jackHandL.position) * 0.5f : pivot + fwd * 0.6f;
            if (mode == Mode.Cheer || hands[0] == null) grip = pivot + fwd * 0.75f + Vector3.up * 0.05f;
            Vector3 d = grip - pivot;
            if (d.sqrMagnitude > 1e-4f)
            {
                lever.position = pivot;
                lever.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                lever.localScale = new Vector3(Scale, Scale, d.magnitude);
            }
        }
    }

    void OnDestroy() => back?.Kill();
}
