using System.Collections.Generic;
using UnityEngine;

/// CONSTRUCTORS mode rules (Teams.HasRoles). Every team = a LEAD driver (drawn at random,
/// no items, faster FLOW) and a WINGMAN (items, protects the lead).
///
///  • TEAM FINISH: a team is classified by the time of its SECOND car (team-pursuit rule), so the
///    fast car gains nothing by running away. Points by team position (20-15-12-10-8)
///    + TOGETHER bonus (both cars within 3 s at the line) + LEAD AHEAD bonus (the lead beats his wingman).
///    The race waits up to 25 s for the team-mate of every human who finished.
///  • CONVOY: team-mates within 30 m both gain FLOW.
///  • BODYGUARD: a wingman escorting just behind his lead takes the homing shells aimed at the lead.
///  • PAYBACK: when the lead is hit, the wingman's next item box is a homing shell.
///  • Race engineer calls about the gap to the team-mate.
/// Runs on every machine from the same standings (no network messages of its own).
public class Constructors : MonoBehaviour
{
    public static Constructors Instance { get; private set; }

    public const float TogetherWindow = 3f;
    public const float MateWait = 25f;
    public const float ConvoyDistance = 30f;
    public const float EscortDistance = 24f;
    public static readonly int[] TeamPoints = { 20, 15, 12, 10, 8 };
    public const int TogetherBonus = 6, LeadAheadBonus = 3, FastestLapBonus = 3, FastestStopBonus = 2;

    /// Constructors cup (Grand Prix): team → points.
    public static readonly Dictionary<int, int> Cup = new Dictionary<int, int>();
    public static readonly Dictionary<int, int> CupLastRace = new Dictionary<int, int>();
    static int cupScoredRace = -1;

    readonly HashSet<VehicleController> payback = new HashSet<VehicleController>();
    readonly HashSet<VehicleController> convoy = new HashSet<VehicleController>();
    readonly Dictionary<VehicleController, float> convoyAcc = new Dictionary<VehicleController, float>();
    readonly Dictionary<(VehicleController, string), float> nextCall = new Dictionary<(VehicleController, string), float>();
    float tick;
    RaceManager hooked;

    public static Constructors Ensure()
    {
        if (Instance != null) return Instance;
        return new GameObject("Constructors").AddComponent<Constructors>();
    }

    void Awake() { Instance = this; }
    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (hooked != null) { hooked.OnKartFinished -= KartFinished; hooked.OnRaceStarted -= ResetRace; }
    }

    public void ResetSession()
    {
        var rm = RaceManager.Instance;
        if (rm != null && hooked != rm)
        {
            if (hooked != null) { hooked.OnKartFinished -= KartFinished; hooked.OnRaceStarted -= ResetRace; }
            rm.OnKartFinished += KartFinished;
            rm.OnRaceStarted += ResetRace;
            hooked = rm;
        }
        ResetRace();
    }

    void ResetRace()
    {
        payback.Clear(); convoy.Clear(); convoyAcc.Clear(); nextCall.Clear(); reviveAcc.Clear(); nextHint.Clear();
        foreach (var b in beacons.Values) if (b != null) Destroy(b.gameObject);
        beacons.Clear();
        StopSpectating();
    }

    // ── After the flag: watch who is still racing (camera + HUD), Y / Triangle or C cycles ──
    // Constructors: the team-mate first. Online (any mode): then the friends still on track.
    readonly Dictionary<VehicleController, VehicleController> watching = new Dictionary<VehicleController, VehicleController>();
    readonly Dictionary<VehicleController, float> autoSwitchAt = new Dictionary<VehicleController, float>();

    /// The kart `home`'s camera shows right now (null = its own).
    public static VehicleController Watched(VehicleController home) =>
        Instance != null && home != null && Instance.watching.TryGetValue(home, out var w) && w != null && w != home ? w : null;
    public static bool IsWatchingMate(VehicleController home) => Watched(home) != null;

    void Spectate(VehicleController home, VehicleController show)
    {
        if (home == null) return;
        if (show == null) show = home;
        foreach (var cam in FindObjectsByType<KartCamera>())
        {
            bool mine = cam.Owner == home || (cam.Owner == null && cam.target == home.transform);
            if (!mine) continue;
            cam.Owner = home; cam.SetTarget(show.transform); cam.Snap();
        }
        foreach (var hud in FindObjectsByType<RaceHUD>())
            if (hud.vehicle == home || hud.HomeKart == home) hud.ShowKart(home, show);
        watching[home] = show;
        autoSwitchAt.Remove(home);
    }

    void StopSpectating()
    {
        if (watching.Count == 0) return;
        foreach (var home in new List<VehicleController>(watching.Keys))
            if (home != null && watching[home] != home) Spectate(home, home);
        watching.Clear(); autoSwitchAt.Clear();
    }

    /// Karts worth watching for `home`, best first: the constructors team-mate, then remote humans
    /// (online friends: own team first, then by race position). Only karts still racing.
    static List<VehicleController> WatchList(VehicleController home, RaceManager rm)
    {
        var list = new List<VehicleController>();
        if (home == null || rm == null || rm.karts == null) return list;
        bool Racing(VehicleController k)
        {
            if (k == null || k == home || !k.gameObject.activeInHierarchy || RelayRace.IsBenched(k)) return false;
            var lt = rm.GetLap(k);
            return lt != null && !lt.finished;
        }
        if (Active) { var m = MateOf(home); if (Racing(m)) list.Add(m); }
        var friends = new List<VehicleController>();
        foreach (var k in rm.Standings)
        {
            if (!Racing(k) || list.Contains(k)) continue;
            var id = KartIdentity.For(k);
            if (id != null && id.isHuman && !id.isLocal) friends.Add(k);
        }
        foreach (var k in friends) if (KartIdentity.SameTeam(k, home)) list.Add(k);
        foreach (var k in friends) if (!list.Contains(k)) list.Add(k);
        return list;
    }

    System.Collections.IEnumerator WatchSoon(VehicleController home)
    {
        yield return new WaitForSeconds(1.8f);           // let the finish celebration play first
        var rm = RaceManager.Instance;
        if (rm == null || home == null || rm.state != RaceState.Racing) yield break;
        var list = WatchList(home, rm);
        if (list.Count == 0) yield break;
        WatchAndAnnounce(home, list[0], list.Count);
    }

    void WatchAndAnnounce(VehicleController home, VehicleController show, int choices)
    {
        Spectate(home, show);
        if (show == home) return;
        bool mate = Active && show == MateOf(home);
        string who = KartIdentity.For(show).displayName.ToUpper();
        string hint = choices > 1 ? "Y / C: NEXT" : "Y / C: SWITCH";
        Color c = mate ? Teams.ColorOf(KartIdentity.For(home).team) : new Color(0.3f, 0.85f, 1f);
        Banner(show, $"WATCHING {who}  -  {hint}", c, 2.4f);
    }

    void UpdateSpectate(RaceManager rm)
    {
        if (watching.Count == 0) return;
        if (rm.state != RaceState.Racing && rm.state != RaceState.Finished) { StopSpectating(); return; }

        // The watched kart crossed the line: move on to the next one still racing
        foreach (var home in new List<VehicleController>(watching.Keys))
        {
            var show = watching[home];
            if (home == null || show == null || show == home || rm.state != RaceState.Racing) continue;
            var lt = rm.GetLap(show);
            if (lt == null || !lt.finished) continue;
            if (!autoSwitchAt.TryGetValue(home, out float at)) { autoSwitchAt[home] = Time.time + 2.5f; continue; }
            if (Time.time < at) continue;
            autoSwitchAt.Remove(home);
            var next = WatchList(home, rm);
            if (next.Count > 0) WatchAndAnnounce(home, next[0], next.Count);
        }

        bool toggle = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.cKey.wasPressedThisFrame;
        foreach (var pad in UnityEngine.InputSystem.Gamepad.all) if (pad.buttonNorth.wasPressedThisFrame) toggle = true;
        if (!toggle) return;
        foreach (var home in new List<VehicleController>(watching.Keys))
        {
            if (home == null) continue;
            // Cycle: own kart -> every kart still racing -> own kart
            var cycle = new List<VehicleController> { home };
            cycle.AddRange(WatchList(home, rm));
            var cur = watching[home];
            if (cur != null && cur != home && !cycle.Contains(cur)) cycle.Insert(1, cur);
            int i = cycle.IndexOf(cur);
            var next = cycle[(i + 1) % cycle.Count];
            WatchAndAnnounce(home, next, cycle.Count - 1);
        }
    }

    public static void ResetCup() { Cup.Clear(); CupLastRace.Clear(); cupScoredRace = -1; }

    // ── Helpers ────────────────────────────────────────────────
    public static bool Active => Teams.HasRoles;

    public static VehicleController MateOf(VehicleController k)
    {
        var rm = RaceManager.Instance;
        if (k == null || rm == null || rm.karts == null) return null;
        var id = KartIdentity.For(k);
        if (id == null || id.team < 0) return null;
        foreach (var o in rm.karts)
            if (o != null && o != k && o.gameObject.activeInHierarchy && KartIdentity.For(o).team == id.team) return o;
        return null;
    }

    public static bool InConvoy(VehicleController k) => Instance != null && Instance.convoy.Contains(k);
    public static bool HasPayback(VehicleController k) => Instance != null && Instance.payback.Contains(k);

    /// The wingman is escorting: right behind his lead.
    public static bool Escorting(VehicleController wing, VehicleController lead)
    {
        if (wing == null || lead == null) return false;
        Vector3 d = wing.transform.position - lead.transform.position;
        return d.magnitude < EscortDistance && Vector3.Dot(lead.transform.forward, d) < 0f;
    }

    /// BODYGUARD: a homing shell aimed at a lead goes for his escorting wingman instead.
    public static VehicleController Bodyguard(VehicleController target, VehicleController owner)
    {
        if (!Active || target == null) return target;
        var tid = KartIdentity.For(target);
        if (tid == null || !tid.IsLead) return target;
        var mate = MateOf(target);
        if (mate == null || mate == owner || KartIdentity.SameTeam(mate, owner)) return target;
        var lt = RaceManager.Instance != null ? RaceManager.Instance.GetLap(mate) : null;
        if (lt != null && lt.finished) return target;
        return Escorting(mate, target) ? mate : target;
    }

    /// ItemBox: the wingman's next box after his lead was hit.
    public static bool TakePayback(VehicleController k)
    {
        if (!Active || Instance == null || k == null) return false;
        return Instance.payback.Remove(k);
    }

    /// Rivalry.Apply (every machine, every hit).
    public static void OnHit(VehicleController victim, VehicleController attacker)
    {
        if (!Active || Instance == null || victim == null) return;
        var vid = KartIdentity.For(victim);
        if (vid == null || !vid.IsLead) return;
        if (attacker == null || attacker == victim || KartIdentity.SameTeam(attacker, victim)) return;
        var mate = MateOf(victim);
        if (mate == null) return;
        var mid = KartIdentity.For(mate);
        if (!mid.isLocal) return;
        Instance.payback.Add(mate);
        if (mid.IsLocalHuman)
        {
            Banner(mate, "PAYBACK READY: NEXT BOX = SHELL", new Color(1f, 0.35f, 0.3f), 1.8f);
            TeamRadio.Ensure().Engineer($"{vid.displayName.ToUpper()} WAS HIT BY {KartIdentity.For(attacker).displayName.ToUpper()}. NEXT ITEM BOX: PAYBACK", Teams.ColorOf(vid.team), true);
        }
    }

    static void Banner(VehicleController k, string text, Color c, float time = 1.6f)
    {
        foreach (var hud in FindObjectsByType<RaceHUD>()) if (hud.vehicle == k) hud.ShowBanner(text, c, time);
    }

    // ── Race end: wait for the team-mates ──────────────────────
    /// True while a human who finished still waits for his team-mate (max MateWait seconds).
    public static bool HoldFinish(RaceManager rm)
    {
        if (!Active || rm == null || rm.karts == null) return false;
        foreach (var k in rm.karts)
        {
            if (k == null) continue;
            var id = KartIdentity.For(k);
            if (!id.isHuman) continue;
            var lt = rm.GetLap(k);
            if (lt == null || !lt.finished) continue;
            var mate = MateOf(k);
            var mlt = mate != null ? rm.GetLap(mate) : null;
            if (mlt == null || mlt.finished) continue;
            if (rm.RaceClock - lt.finishTime < MateWait) return true;
        }
        return false;
    }

    /// Seconds the local finished human still waits for his mate (0 = not waiting).
    public static float WaitLeft(VehicleController k)
    {
        var rm = RaceManager.Instance;
        if (!Active || rm == null || k == null) return 0f;
        var lt = rm.GetLap(k); if (lt == null || !lt.finished) return 0f;
        var mate = MateOf(k); var mlt = mate != null ? rm.GetLap(mate) : null;
        if (mlt == null || mlt.finished) return 0f;
        return Mathf.Max(0f, MateWait - (rm.RaceClock - lt.finishTime));
    }

    void KartFinished(VehicleController k)
    {
        var kid = KartIdentity.For(k);
        if (kid != null && kid.IsLocalHuman) StartCoroutine(WatchSoon(k));     // every mode: online friends too
        if (!Active) return;
        var rm = RaceManager.Instance;
        var mate = MateOf(k);
        var mlt = mate != null ? rm.GetLap(mate) : null;
        if (mlt == null || !mlt.finished) return;            // first car of the team: nothing yet
        var lt = rm.GetLap(k);
        float gap = Mathf.Abs(lt.finishTime - mlt.finishTime);
        var id = KartIdentity.For(k);
        bool leadAhead = id.IsLead ? lt.finishTime <= mlt.finishTime : mlt.finishTime <= lt.finishTime;
        string text = gap <= TogetherWindow ? $"TEAM FINISH  +{TogetherBonus}" + (leadAhead ? $"  LEAD AHEAD +{LeadAheadBonus}" : "")
                                            : $"TEAM IN  {gap:0.0} s APART" + (leadAhead ? $"  LEAD AHEAD +{LeadAheadBonus}" : "");
        Color c = gap <= TogetherWindow ? new Color(0.3f, 1f, 0.5f) : Teams.ColorOf(id.team);
        foreach (var v in new[] { k, mate })
            if (KartIdentity.For(v).IsLocalHuman) Banner(v, text, c, 2.6f);
    }

    // ── In race ────────────────────────────────────────────────
    // ── REVIVE (Nov 2026): a team-mate whose tyres are gone (crawling on the rims) is brought back to
    // ReviveLife of tyre by his mate driving alongside (≤ ReviveRange for ReviveTime). The dead kart's
    // own machine applies it (it owns its tyres); every machine shows it from the same proximity.
    // Second pass: the user never saw it (nothing told you it was there). Now a stranded kart carries an SOS
    // beacon (a light pillar in the team colour, visible from far away) that fills up green while the mate
    // is alongside, and both drivers get told what to do.
    public const float ReviveLife = 0.15f, ReviveRange = 8f, ReviveTime = 1.0f;
    readonly Dictionary<VehicleController, float> reviveAcc = new Dictionary<VehicleController, float>();
    readonly Dictionary<VehicleController, Transform> beacons = new Dictionary<VehicleController, Transform>();
    readonly Dictionary<VehicleController, float> nextHint = new Dictionary<VehicleController, float>();

    Transform Beacon(VehicleController k)
    {
        if (beacons.TryGetValue(k, out var b) && b != null) return b;
        var root = new GameObject("ReviveBeacon").transform;
        root.SetParent(k.transform, false);
        Color team = Teams.ColorOf(KartIdentity.For(k) != null ? KartIdentity.For(k).team : 0);
        var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(pillar.GetComponent<Collider>());
        pillar.name = "Pillar";
        pillar.transform.SetParent(root, false);
        pillar.transform.localPosition = new Vector3(0f, 9f, 0f);
        pillar.transform.localScale = new Vector3(0.9f, 9f, 0.9f);
        var mat = new Material(VFXLib.Additive("light_03")); mat.color = team;
        pillar.GetComponent<Renderer>().sharedMaterial = mat;
        pillar.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var fill = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(fill.GetComponent<Collider>());
        fill.name = "Fill";
        fill.transform.SetParent(root, false);
        var fm = new Material(VFXLib.Additive("light_03")); fm.color = new Color(0.3f, 1f, 0.45f);
        fill.GetComponent<Renderer>().sharedMaterial = fm;
        fill.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var label = new GameObject("SOS").AddComponent<TMPro.TextMeshPro>();
        label.transform.SetParent(root, false);
        label.transform.localPosition = new Vector3(0f, 4.2f, 0f);
        label.text = "SOS"; label.fontSize = 9f; label.alignment = TMPro.TextAlignmentOptions.Center; label.color = Color.white;
        if (KWTheme.Display != null) label.font = KWTheme.Display;
        label.outlineWidth = 0.25f; label.outlineColor = new Color32(0, 0, 0, 255);
        beacons[k] = root;
        return root;
    }

    void ClearBeacon(VehicleController k)
    {
        if (beacons.TryGetValue(k, out var b) && b != null) Destroy(b.gameObject);
        beacons.Remove(k);
    }

    static void HudHint(VehicleController k, string text, Color c, float dur)
    {
        foreach (var hud in FindObjectsByType<RaceHUD>()) if (hud.vehicle == k) hud.ShowBanner(text, c, dur);
    }

    static bool TyresGone(VehicleController k)
    {
        if (k == null || !VehicleController.TyreWearEnabled) return false;
        var id = KartIdentity.For(k);
        return k.tireWear >= (id != null && id.isLocal ? 0.999f : 0.96f);      // remote wear arrives in 1/15 steps
    }

    /// AI: my team-mate is stranded on dead tyres (and where he is), so I can go and revive him.
    public static bool MateNeedsRevive(VehicleController me, out Vector3 at)
    {
        at = Vector3.zero;
        if (!Active) return false;
        var mate = MateOf(me);
        var rm = RaceManager.Instance;
        if (mate == null || !TyresGone(mate) || rm == null || (rm.GetLap(mate) != null && rm.GetLap(mate).finished)) return false;
        at = mate.transform.position;
        return true;
    }

    void UpdateRevive(RaceManager rm)
    {
        foreach (var k in rm.karts)
        {
            if (k == null || !TyresGone(k)) { if (k != null) { reviveAcc.Remove(k); ClearBeacon(k); } continue; }
            var mate = MateOf(k);
            if (mate == null || !mate.gameObject.activeInHierarchy || TyresGone(mate)) { ClearBeacon(k); continue; }
            reviveAcc.TryGetValue(k, out float acc);
            float gap = Vector3.Distance(k.transform.position, mate.transform.position);
            bool close = gap < ReviveRange;
            acc = close ? acc + Time.deltaTime : Mathf.Min(acc, 0f) + (acc < 0f ? Time.deltaTime : 0f);
            // SOS beacon: pulses, fills green while the mate is alongside
            var beacon = Beacon(k);
            float fill01 = Mathf.Clamp01(acc / ReviveTime);
            var fillT = beacon.Find("Fill");
            if (fillT != null) { fillT.localScale = new Vector3(1.05f, Mathf.Max(0.01f, 9f * fill01), 1.05f); fillT.localPosition = new Vector3(0f, 9f * fill01, 0f); }
            var pil = beacon.Find("Pillar");
            if (pil != null) pil.localScale = new Vector3(0.9f + Mathf.Sin(Time.time * 6f) * 0.15f, 9f, 0.9f + Mathf.Sin(Time.time * 6f) * 0.15f);
            // tell both drivers (every 4 s, or as soon as the mate gets close)
            if (!nextHint.TryGetValue(k, out float hintAt) || Time.time > hintAt || (close && acc < Time.deltaTime * 1.5f))
            {
                nextHint[k] = Time.time + 4f;
                var kid = KartIdentity.For(k); var mid = KartIdentity.For(mate);
                string dn = kid != null ? kid.displayName.ToUpper() : "YOUR MATE", mn = mid != null ? mid.displayName.ToUpper() : "YOUR MATE";
                if (kid != null && kid.IsLocalHuman) HudHint(k, $"NO TYRES LEFT!\n<size=55%>{mn} CAN REVIVE YOU  -  {gap:0} M AWAY  -  OR BOX</size>", new Color(1f, 0.55f, 0.2f), 2.2f);
                if (mid != null && mid.IsLocalHuman)
                    HudHint(mate, close ? $"REVIVING {dn}...\n<size=55%>STAY ALONGSIDE</size>" : $"{dn} IS OUT OF TYRES!\n<size=55%>FOLLOW THE SOS BEACON AND DRIVE ALONGSIDE  -  {gap:0} M</size>",
                            close ? new Color(0.3f, 1f, 0.55f) : new Color(1f, 0.8f, 0.2f), 2.2f);
            }
            if (acc >= ReviveTime)
            {
                acc = -4f;                                   // no double revive while they are still side by side
                ClearBeacon(k);
                var id = KartIdentity.For(k);
                if (id != null && id.isLocal) k.tireWear = 1f - ReviveLife;
                KartVFX.WorldBurst(k.transform.position + Vector3.up * 1.2f, 22, true, 6f);
                string mateName = KartIdentity.For(mate) != null ? KartIdentity.For(mate).displayName.ToUpper() : "YOUR MATE";
                string deadName = id != null ? id.displayName.ToUpper() : "YOUR MATE";
                foreach (var hud in FindObjectsByType<RaceHUD>())
                {
                    if (hud.vehicle == k) hud.ShowBanner($"REVIVED BY {mateName}!\n<size=55%>+{ReviveLife * 100f:0}% TYRES  -  BOX SOON</size>", new Color(0.3f, 1f, 0.55f), 2.8f);
                    else if (hud.vehicle == mate) hud.ShowBanner($"YOU REVIVED {deadName}!\n<size=55%>TEAMWORK  -  +{ReviveLife * 100f:0}% TYRES</size>", new Color(0.3f, 1f, 0.55f), 2.4f);
                }
                if ((id != null && id.IsLocalHuman) || (KartIdentity.For(mate) != null && KartIdentity.For(mate).IsLocalHuman)) Sfx.Play("ItemGet", 0.8f);
            }
            reviveAcc[k] = acc;
        }
    }

    void Update()
    {
        var rm = RaceManager.Instance;
        if (rm != null) UpdateSpectate(rm);
        if (!Active) return;
        if (rm == null || rm.state != RaceState.Racing || rm.karts == null) return;
        UpdateRevive(rm);
        tick -= Time.deltaTime;
        bool slow = tick <= 0f;
        if (slow) tick = 0.5f;

        foreach (var k in rm.karts)
        {
            if (k == null || !k.gameObject.activeInHierarchy) continue;
            var id = KartIdentity.For(k);
            if (id.team < 0) continue;
            var mate = MateOf(k);
            var lt = rm.GetLap(k); var mlt = mate != null ? rm.GetLap(mate) : null;
            bool racing = mate != null && lt != null && !lt.finished && mlt != null && !mlt.finished;
            bool near = racing && Vector3.Distance(k.transform.position, mate.transform.position) < ConvoyDistance;

            if (near && !convoy.Contains(k))
            {
                convoy.Add(k);
                if (id.IsLocalHuman && Cooldown(k, "convoy", 20f)) Banner(k, "CONVOY: FLOW UP", Teams.ColorOf(id.team), 1.2f);
            }
            else if (!near) convoy.Remove(k);

            // FLOW for the convoy (owner side only)
            if (near && id.isLocal && !k.remoteControlled)
            {
                convoyAcc.TryGetValue(k, out float acc);
                acc += Time.deltaTime;
                if (acc >= 1f) { acc -= 1f; KartMomentum.For(k)?.Add(0.18f); }
                convoyAcc[k] = acc;
            }

            if (slow && racing && id.IsLocalHuman) EngineerCalls(k, id, mate);
        }
    }

    bool Cooldown(VehicleController k, string what, float seconds)
    {
        var key = (k, what);
        nextCall.TryGetValue(key, out float t);
        if (Time.time < t) return false;
        nextCall[key] = Time.time + seconds;
        return true;
    }

    void EngineerCalls(VehicleController k, KartIdentity id, VehicleController mate)
    {
        var timing = RaceTiming.Instance;
        if (timing == null) return;
        float gap = timing.GapTo(mate, k);          // > 0: the mate is behind me
        if (float.IsNaN(gap) || Mathf.Abs(gap) < 5f) return;
        if (!Cooldown(k, "gap", 28f)) return;
        string mn = KartIdentity.For(mate).displayName.ToUpper();
        Color c = Teams.ColorOf(id.team);
        string msg;
        if (id.IsWingman) msg = gap > 0f ? $"YOUR LEAD {mn} IS {gap:0.0} s BEHIND. WAIT FOR HIM: THE TEAM COUNTS ON THE SECOND CAR"
                                         : $"YOUR LEAD {mn} IS {-gap:0.0} s AHEAD. CLOSE UP AND PROTECT HIM";
        else msg = gap > 0f ? $"WINGMAN {mn} IS {gap:0.0} s BEHIND. NO PROTECTION: THE TEAM TIME IS HIS"
                            : $"WINGMAN {mn} IS {-gap:0.0} s AHEAD OF YOU. GET BACK IN FRONT: LEAD AHEAD +{LeadAheadBonus}";
        TeamRadio.Ensure().Engineer(msg, c);
    }

    // ── Team classification ────────────────────────────────────
    public class TeamResult
    {
        public int team, pos, basePts, driverPts, bonus, points;
        public bool fastestLap, fastestStop;
        public VehicleController lead, wing;
        public float leadTime, wingTime, teamTime, gap;
        public bool leadFin, wingFin, together, leadAhead;
    }

    /// Finish time, or a projection from the gap to the winner for a car still on track.
    static float TimeOf(RaceManager rm, VehicleController k, out bool finished)
    {
        finished = false;
        var lt = rm.GetLap(k);
        if (lt != null && lt.finished) { finished = true; return lt.finishTime; }
        VehicleController winner = rm.FinishOrder.Count > 0 ? rm.FinishOrder[0] : null;
        var wlt = winner != null ? rm.GetLap(winner) : null;
        float gap = RaceTiming.Instance != null && winner != null ? RaceTiming.Instance.GapTo(k, winner) : float.NaN;
        if (wlt != null && !float.IsNaN(gap)) return Mathf.Max(rm.RaceClock, wlt.finishTime + gap) + 5f;
        return rm.RaceClock + 60f;
    }

    public static List<TeamResult> Results(RaceManager rm)
    {
        var list = new List<TeamResult>();
        if (rm == null || rm.karts == null) return list;
        var byTeam = new Dictionary<int, TeamResult>();
        foreach (var k in rm.karts)
        {
            if (k == null || !k.gameObject.activeInHierarchy) continue;
            var id = KartIdentity.For(k);
            if (id.team < 0) continue;
            if (!byTeam.TryGetValue(id.team, out var r)) byTeam[id.team] = r = new TeamResult { team = id.team };
            if (id.IsLead && r.lead == null) r.lead = k; else r.wing = k;
        }
        foreach (var r in byTeam.Values)
        {
            if (r.lead == null) { r.lead = r.wing; r.wing = null; }
            r.leadTime = TimeOf(rm, r.lead, out r.leadFin);
            if (r.wing != null) r.wingTime = TimeOf(rm, r.wing, out r.wingFin); else { r.wingTime = r.leadTime; r.wingFin = r.leadFin; }
            r.teamTime = Mathf.Max(r.leadTime, r.wingTime);
            r.gap = Mathf.Abs(r.leadTime - r.wingTime);
            r.together = r.leadFin && r.wingFin && r.gap <= TogetherWindow;
            r.leadAhead = r.wing != null && r.leadTime <= r.wingTime;
            list.Add(r);
        }
        list.Sort((a, b) =>
        {
            int fa = (a.leadFin ? 1 : 0) + (a.wingFin ? 1 : 0), fb = (b.leadFin ? 1 : 0) + (b.wingFin ? 1 : 0);
            if (fa != fb) return fb.CompareTo(fa);
            return a.teamTime.CompareTo(b.teamTime);
        });
        for (int i = 0; i < list.Count; i++)
        {
            var r = list[i];
            r.pos = i + 1;
            r.basePts = i < TeamPoints.Length ? TeamPoints[i] : 0;
            r.bonus = (r.together ? TogetherBonus : 0) + (r.leadAhead ? LeadAheadBonus : 0);
        }
        // Championship of constructors: the drivers' own race points are added to the team,
        // plus FASTEST LAP and FASTEST PIT STOP bonuses (same data on every machine online)
        int DriverPts(VehicleController k)
        {
            if (k == null) return 0;
            int i = -1; var st = rm.Standings;
            for (int j = 0; j < st.Count; j++) if (st[j] == k) { i = j; break; }
            return i >= 0 && i < GrandPrix.Points.Length ? GrandPrix.Points[i] : 0;
        }
        var fl = RaceTiming.Instance != null ? RaceTiming.Instance.FastestKart : null;
        VehicleController fastStop = null; float bestStop = float.MaxValue;
        foreach (var k in rm.karts)
        {
            if (k == null) continue;
            var ps = k.GetComponent<PitStop>();
            if (ps != null && ps.BestStopTime > 0.1f && ps.BestStopTime < bestStop) { bestStop = ps.BestStopTime; fastStop = k; }
        }
        foreach (var r in list)
        {
            r.driverPts = DriverPts(r.lead) + DriverPts(r.wing);
            r.fastestLap = fl != null && (fl == r.lead || fl == r.wing);
            r.fastestStop = fastStop != null && (fastStop == r.lead || fastStop == r.wing);
            r.bonus += (r.fastestLap ? FastestLapBonus : 0) + (r.fastestStop ? FastestStopBonus : 0);
            r.points = r.basePts + r.driverPts + r.bonus;
        }
        return list;
    }

    /// Adds this race to the constructors cup (once per Grand Prix race).
    public static void ScoreCup(List<TeamResult> results)
    {
        if (!GrandPrix.Active || cupScoredRace == GrandPrix.Race) return;
        cupScoredRace = GrandPrix.Race;
        CupLastRace.Clear();
        foreach (var r in results)
        {
            CupLastRace[r.team] = r.points;
            Cup.TryGetValue(r.team, out int t);
            Cup[r.team] = t + r.points;
        }
    }

    public static int CupOf(int team) => Cup.TryGetValue(team, out int p) ? p : 0;
}
