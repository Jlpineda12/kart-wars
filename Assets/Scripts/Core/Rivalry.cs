using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// Friend-loop layer: makes every hit between players personal.
///  • Hit feed (top centre): "LUIS  ROCKET  PEDRO", only hits that involve a human.
///  • REVENGE: hit the one who hit you last → +2 FLOW on top of the normal +1.
///  • BOUNTY: the race leader wears a crown; hitting the leader → +2 FLOW.
///  • NEW LEADER announcements between humans.
/// Hits are decided on the victim's machine (Weapons.OnHit) and shared online
/// (KartNetSession EvHitFeed) so every screen shows the same feed and the
/// attacker's machine pays out his FLOW.
public class Rivalry : MonoBehaviour
{
    public const byte Hit = 0, Shell = 1, Rocket = 2, Bomb = 3, Banana = 4, Star = 5, Emp = 6;
    static readonly string[] WhatNames = { "HIT", "SHELL", "ROCKET", "BOMB", "BANANA", "STAR", "EMP DRONE" };
    static readonly Color[] WhatColors =
    {
        Color.white, new Color(0.35f, 1f, 0.4f), new Color(1f, 0.35f, 0.25f), new Color(0.8f, 0.8f, 0.9f), new Color(1f, 0.9f, 0.2f), new Color(1f, 0.85f, 0.3f), new Color(0.35f, 0.7f, 1f),
    };

    public static Rivalry Instance { get; private set; }
    /// Network: (victim, attacker, what) after a local hit.
    public static System.Action<VehicleController, VehicleController, byte> SendHit;

    readonly Dictionary<VehicleController, VehicleController> lastHitBy = new Dictionary<VehicleController, VehicleController>();
    readonly List<(string text, float time)> feed = new List<(string, float)>();
    Canvas canvas;
    TextMeshProUGUI feedText;
    Transform crown;
    VehicleController leader;

    public static Rivalry Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("Rivalry");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<Rivalry>();
        return Instance;
    }

    void OnEnable() { Weapons.OnHit += LocalHit; UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += HideOwnCrown; }
    void OnDisable() { Weapons.OnHit -= LocalHit; UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= HideOwnCrown; }

    Renderer[] crownRenderers;

    /// The leader doesn't see his own crown (it would sit right in front of his camera).
    void HideOwnCrown(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera cam)
    {
        if (crown == null || leader == null) return;
        if (crownRenderers == null) crownRenderers = crown.GetComponentsInChildren<Renderer>(true);
        var kc = cam != null ? cam.GetComponent<KartCamera>() : null;
        bool own = kc != null && kc.target == leader.transform;
        foreach (var r in crownRenderers) if (r != null) r.forceRenderingOff = own;
    }

    void LocalHit(VehicleController victim, VehicleController attacker, byte what)
    {
        Apply(victim, attacker, what);
        SendHit?.Invoke(victim, attacker, what);
    }

    public void ResetRace()
    {
        lastHitBy.Clear();
        feed.Clear();
        leader = null;
        pairs.Clear(); prevPos.Clear();
        duelA = duelB = null;
        if (duelCanvas != null) duelCanvas.gameObject.SetActive(false);
        Refresh();
    }

    /// Runs on every machine for every hit.
    public void Apply(VehicleController victim, VehicleController attacker, byte what)
    {
        if (victim == null) return;
        var rm = RaceManager.Instance;
        if (rm == null || rm.state != RaceState.Racing) return;
        Constructors.OnHit(victim, attacker);
        var vid = KartIdentity.For(victim);
        var aid = attacker != null ? KartIdentity.For(attacker) : null;
        bool self = attacker == null || attacker == victim;

        bool revenge = false, bounty = false;
        if (!self)
        {
            revenge = lastHitBy.TryGetValue(attacker, out var nemesis) && nemesis == victim;
            bounty = rm.GetKartPosition(victim) == 1 && rm.GetKartPosition(attacker) != 1;
            lastHitBy[victim] = attacker;

            // The attacker's machine pays out his FLOW
            if (aid.isLocal && !attacker.remoteControlled)
            {
                KartMomentum.For(attacker).Add(1f + (revenge ? 2f : 0f) + (bounty ? 2f : 0f));
                if (aid.IsLocalHuman)
                {
                    string b = revenge && bounty ? "REVENGE + BOUNTY!" : revenge ? "REVENGE!" : bounty ? "BOUNTY! YOU HIT THE LEADER" : "";
                    if (b != "") Banner(attacker, b, revenge ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.82f, 0.2f));
                }
            }
            if (vid.IsLocalHuman && aid.isHuman) Banner(victim, $"{aid.displayName.ToUpper()} GOT YOU", new Color(1f, 0.5f, 0.4f), 1.2f);
        }

        // Feed: only hits that involve a human (10 CPUs throwing shells would flood it)
        if (!vid.isHuman && (aid == null || !aid.isHuman)) return;
        string w = WhatNames[Mathf.Clamp(what, 0, WhatNames.Length - 1)];
        string wc = ColorUtility.ToHtmlStringRGB(WhatColors[Mathf.Clamp(what, 0, WhatColors.Length - 1)]);
        string line = self || aid == null
            ? $"<color=#{wc}>{w}</color>  {Name(vid)}"
            : $"{Name(aid)}  <color=#{wc}><size=80%>{w}</size></color>  {Name(vid)}" + (revenge ? "  <color=#FF5048><size=75%>REVENGE</size></color>" : bounty ? "  <color=#FFD030><size=75%>BOUNTY</size></color>" : "");
        Push(line);
    }

    static string Name(KartIdentity id)
    {
        Color c = id.team >= 0 && Teams.Pairs ? Teams.ColorOf(id.team) : id.isHuman ? id.color : new Color(0.8f, 0.8f, 0.85f);
        return $"<color=#{ColorUtility.ToHtmlStringRGB(c)}><b>{id.displayName.ToUpper()}</b></color>";
    }

    void Push(string line)
    {
        feed.Add((line, Time.time));
        while (feed.Count > 4) feed.RemoveAt(0);
        Refresh();
    }

    static void Banner(VehicleController k, string text, Color c, float time = 1.6f)
    {
        foreach (var hud in FindObjectsByType<RaceHUD>()) if (hud.vehicle == k) hud.ShowBanner(text, c, time);
    }

    // ── UI: feed + leader crown ────────────────────────────────
    void Build()
    {
        if (canvas != null) return;
        canvas = UIFactory.CreateCanvas("Rivalry Canvas", 12);
        canvas.transform.SetParent(transform, false);
        feedText = UIFactory.Text("Feed", canvas.transform, "", 26, Color.white, TextAlignmentOptions.Top, false).Outlined(0.2f);
        feedText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(900f, 170f));
        feedText.lineSpacing = 4f;
    }

    void Refresh()
    {
        Build();
        var sb = new System.Text.StringBuilder();
        foreach (var f in feed) sb.Append(f.text).Append('\n');
        feedText.text = sb.ToString();
    }

    void Update()
    {
        var rm = RaceManager.Instance;
        bool racing = rm != null && (rm.state == RaceState.Racing || rm.state == RaceState.Countdown);
        if (canvas != null) canvas.gameObject.SetActive(racing && !(KartGameModeManager.Instance != null && KartGameModeManager.Instance.InMenu));

        // Old lines fade out
        if (feed.Count > 0 && Time.time - feed[0].time > 6f) { feed.RemoveAt(0); Refresh(); }

        // Leader crown (everybody computes the same standings)
        VehicleController now = racing && rm.Standings.Count > 0 && rm.state == RaceState.Racing ? rm.Standings[0] : null;
        if (now != leader)
        {
            if (now != null && leader != null && rm.RaceClock > 8f)
            {
                var id = KartIdentity.For(now);
                if (id.isHuman) Push($"{Name(id)} <color=#FFD030><size=80%>TAKES THE LEAD</size></color>");
            }
            leader = now;
        }
        UpdateCrown();
        if (rm != null && rm.state == RaceState.Racing) UpdateDuels(rm);
    }

    // ════════════════════════════════════════════════════════════
    //  DUEL: the same two drivers keep passing each other (and banging wheels)
    // ════════════════════════════════════════════════════════════
    class Pair { public int swaps; public float lastSwap = -99f, lastContact = -99f, cooldownUntil; }
    readonly Dictionary<(VehicleController, VehicleController), Pair> pairs = new Dictionary<(VehicleController, VehicleController), Pair>();
    readonly Dictionary<VehicleController, int> prevPos = new Dictionary<VehicleController, int>();
    VehicleController duelA, duelB;
    float duelEnd;
    public const float DuelWindow = 40f, DuelLength = 25f;

    Pair PairOf(VehicleController a, VehicleController b)
    {
        var key = a.GetHashCode() < b.GetHashCode() ? (a, b) : (b, a);
        if (!pairs.TryGetValue(key, out var p)) pairs[key] = p = new Pair();
        return p;
    }

    void UpdateDuels(RaceManager rm)
    {
        var st = rm.Standings;
        float now = Time.time;
        // Position swaps between neighbours
        for (int i = 0; i + 1 < st.Count; i++)
        {
            var x = st[i]; var y = st[i + 1];
            if (x == null || y == null) continue;
            if (prevPos.TryGetValue(x, out int px) && prevPos.TryGetValue(y, out int py) && px > py)
            {
                var p = PairOf(x, y);
                if (now - p.lastSwap > DuelWindow) p.swaps = 0;
                p.swaps++; p.lastSwap = now;
                TryDuel(p, x, y, rm);
            }
        }
        prevPos.Clear();
        for (int i = 0; i < st.Count; i++) if (st[i] != null) prevPos[st[i]] = i;

        // Wheel-to-wheel contact (humans only: cheap and the only ones who see the screen)
        foreach (var id in KartIdentity.All)
        {
            if (id == null || !id.isHuman) continue;
            var h = id.Vehicle;
            if (h == null || h.sphere == null) continue;
            foreach (var k in VehicleController.All)
            {
                if (k == null || k == h || k.sphere == null || RelayRace.IsBenched(k)) continue;
                if ((k.sphere.position - h.sphere.position).sqrMagnitude > 2.9f * 2.9f) continue;
                var p = PairOf(h, k);
                if (now - p.lastContact > 1f) { p.lastContact = now; TryDuel(p, h, k, rm); }
            }
        }

        // Duel running: decide it
        if (duelA != null && duelB != null)
        {
            var la = rm.GetLap(duelA); var lb = rm.GetLap(duelB);
            bool over = now > duelEnd || (la != null && la.finished) || (lb != null && lb.finished);
            if (over) EndDuel(rm);
        }
    }

    /// Test flag -kwduel: duel between the local player and his nearest rival.
    public void ForceDuel(VehicleController a, VehicleController b)
    {
        var rm = RaceManager.Instance;
        if (rm != null && a != null && b != null && duelA == null) StartDuel(a, b, rm);
    }

    void TryDuel(Pair p, VehicleController a, VehicleController b, RaceManager rm)
    {
        float now = Time.time;
        if (duelA != null || now < p.cooldownUntil || rm.RaceClock < 25f) return;
        var ia = KartIdentity.For(a); var ib = KartIdentity.For(b);
        if (ia == null || ib == null || (!ia.isHuman && !ib.isHuman) || KartIdentity.SameTeam(a, b)) return;
        bool recent = now - p.lastSwap < DuelWindow;
        if (!(recent && (p.swaps >= 4 || (p.swaps >= 3 && now - p.lastContact < 15f)))) return;
        p.cooldownUntil = now + 90f;
        p.swaps = 0;
        StartDuel(a, b, rm);
    }

    void StartDuel(VehicleController a, VehicleController b, RaceManager rm)
    {
        // A = the one ahead now
        if (rm.GetKartPosition(b) < rm.GetKartPosition(a)) { var t = a; a = b; b = t; }
        duelA = a; duelB = b; duelEnd = Time.time + DuelLength;
        Push($"<color=#FF4D4D><b>DUEL</b></color>  {Name(KartIdentity.For(a))}  <size=80%>vs</size>  {Name(KartIdentity.For(b))}");
        ShowDuelScreen(a, b, rm);
        Sfx.Play("Explosion", 0.35f);
        Sfx.Play("ItemGet", 0.8f);
    }

    void EndDuel(RaceManager rm)
    {
        var a = duelA; var b = duelB;
        duelA = duelB = null;
        if (a == null || b == null) return;
        var winner = rm.GetKartPosition(a) <= rm.GetKartPosition(b) ? a : b;
        var loser = winner == a ? b : a;
        var wid = KartIdentity.For(winner); var lid = KartIdentity.For(loser);
        Push($"{Name(wid)} <color=#FFD030><size=80%>WINS THE DUEL vs</size></color> {Name(lid)}");
        if (wid.isLocal && !winner.remoteControlled) KartMomentum.For(winner).Add(2.5f);
        if (wid.IsLocalHuman) Banner(winner, $"DUEL WON vs {lid.displayName.ToUpper()}", new Color(1f, 0.8f, 0.2f), 2f);
        if (lid.IsLocalHuman) Banner(loser, $"DUEL LOST vs {wid.displayName.ToUpper()}", new Color(1f, 0.4f, 0.35f), 1.6f);
    }

    // ── Duel screen (broadcast style band: driver A  DUEL  driver B) ──
    Canvas duelCanvas;
    RectTransform duelBand, cardA, cardB, duelTitleRt;
    TextMeshProUGUI nameA, nameB, subA, subB, duelTitle;
    Image stripeA, stripeB;
    CanvasGroup duelCg;
    Sequence duelSeq;

    void BuildDuel()
    {
        if (duelCanvas != null) return;
        duelCanvas = UIFactory.CreateCanvas("Duel Canvas", 46);
        duelCanvas.transform.SetParent(transform, false);
        duelCg = duelCanvas.gameObject.AddComponent<CanvasGroup>();
        duelCg.blocksRaycasts = false; duelCg.interactable = false;
        var band = UIFactory.Panel("Band", duelCanvas.transform, new Color(0.04f, 0.05f, 0.09f, 0.9f), false);
        duelBand = band.rectTransform.Place(new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2200f, 250f));
        foreach (float y in new[] { 1f, 0f })
        {
            var line = UIFactory.Panel("Line", band.transform, KWTheme.Down, false);
            line.rectTransform.Place(new Vector2(0.5f, y), new Vector2(0.5f, y), Vector2.zero, new Vector2(2200f, 6f));
        }
        cardA = Card(band.transform, -1, out stripeA, out nameA, out subA);
        cardB = Card(band.transform, 1, out stripeB, out nameB, out subB);
        duelTitle = KWTheme.Title("Title", band.transform, "DUEL", 150, Color.white);
        duelTitle.enableVertexGradient = true;
        duelTitle.colorGradient = new VertexGradient(KWTheme.Gold, KWTheme.Gold, KWTheme.Down, KWTheme.Down);
        duelTitle.outlineWidth = 0.18f; duelTitle.outlineColor = new Color32(10, 10, 20, 255);
        duelTitleRt = duelTitle.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(520f, 200f));
        var vs = UIFactory.Text("VS", band.transform, "V S", 30, Color.white);
        vs.characterSpacing = 20f;
        vs.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(200f, 40f));
        duelCanvas.gameObject.SetActive(false);
    }

    RectTransform Card(Transform parent, int side, out Image stripe, out TextMeshProUGUI name, out TextMeshProUGUI sub)
    {
        var card = KWTheme.Card("Driver", parent, new Color(0.07f, 0.09f, 0.16f, 0.95f));
        var rt = card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(side * 600f, 0f), new Vector2(560f, 160f));
        stripe = UIFactory.Panel("Stripe", card.transform, Color.white, false);
        stripe.rectTransform.Place(new Vector2(side < 0 ? 0f : 1f, 0.5f), new Vector2(side < 0 ? 0f : 1f, 0.5f), Vector2.zero, new Vector2(14f, 160f));
        var align = side < 0 ? TextAlignmentOptions.BottomLeft : TextAlignmentOptions.BottomRight;
        name = UIFactory.Text("Name", card.transform, "", 62, Color.white, align);
        name.fontStyle = FontStyles.Bold | FontStyles.Italic;
        name.enableAutoSizing = true; name.fontSizeMin = 30; name.fontSizeMax = 62;
        name.rectTransform.Stretch(0f); name.rectTransform.offsetMin = new Vector2(36f, 70f); name.rectTransform.offsetMax = new Vector2(-36f, -8f);
        sub = KWTheme.Caps("Sub", card.transform, "", 20, KWTheme.TextDim, side < 0 ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.TopRight);
        sub.rectTransform.Stretch(0f); sub.rectTransform.offsetMin = new Vector2(36f, 16f); sub.rectTransform.offsetMax = new Vector2(-36f, -96f);
        return rt;
    }

    void ShowDuelScreen(VehicleController a, VehicleController b, RaceManager rm)
    {
        BuildDuel();
        var ia = KartIdentity.For(a); var ib = KartIdentity.For(b);
        Color ca = ia.team >= 0 && Teams.Pairs ? Teams.ColorOf(ia.team) : ia.color;
        Color cb = ib.team >= 0 && Teams.Pairs ? Teams.ColorOf(ib.team) : ib.color;
        nameA.text = ia.displayName.ToUpper(); nameB.text = ib.displayName.ToUpper();
        subA.text = $"P{rm.GetKartPosition(a)}  -  {(ia.isHuman ? "PLAYER" : "CPU")}";
        subB.text = $"P{rm.GetKartPosition(b)}  -  {(ib.isHuman ? "PLAYER" : "CPU")}";
        stripeA.color = ca; stripeB.color = cb;
        duelCanvas.gameObject.SetActive(true);
        if (duelSeq != null) duelSeq.Kill();
        duelCg.alpha = 1f;
        duelBand.localScale = new Vector3(1f, 0f, 1f);
        cardA.anchoredPosition = new Vector2(-1500f, 0f);
        cardB.anchoredPosition = new Vector2(1500f, 0f);
        duelTitleRt.localScale = Vector3.one * 2.6f;
        duelSeq = DOTween.Sequence();
        duelSeq.Insert(0f, duelBand.DOScaleY(1f, 0.2f).SetEase(Ease.OutBack));
        duelSeq.Insert(0.08f, cardA.DOAnchorPosX(-600f, 0.38f).SetEase(Ease.OutBack));
        duelSeq.Insert(0.08f, cardB.DOAnchorPosX(600f, 0.38f).SetEase(Ease.OutBack));
        duelSeq.Insert(0.12f, duelTitleRt.DOScale(1f, 0.32f).SetEase(Ease.OutBack));
        duelSeq.Insert(0.48f, duelTitleRt.DOPunchScale(Vector3.one * 0.12f, 0.3f, 6));
        duelSeq.Insert(2.7f, duelCg.DOFade(0f, 0.35f));
        duelSeq.OnComplete(() => duelCanvas.gameObject.SetActive(false));
        foreach (var cam in FindObjectsByType<KartCamera>()) cam.Shake(0.25f, 0.3f);
    }

    void UpdateCrown()
    {
        if (crown == null) crown = BuildCrown();
        bool show = leader != null && !RelayRace.IsBenched(leader) && leader.isActiveAndEnabled;
        if (crown.gameObject.activeSelf != show) crown.gameObject.SetActive(show);
        if (!show) return;
        crown.position = leader.transform.position + Vector3.up * 2.4f;
        crown.Rotate(0f, 120f * Time.deltaTime, 0f, Space.World);
    }

    static Transform BuildCrown()
    {
        var root = new GameObject("LeaderCrown").transform;
        root.localScale = Vector3.one * 0.7f;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", new Color(1f, 0.78f, 0.15f));
        if (mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(1f, 0.7f, 0.1f) * 1.6f); }
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.85f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.8f);
        void Part(PrimitiveType t, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var g = GameObject.CreatePrimitive(t);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(root, false);
            g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localRotation = rot;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Part(PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.9f, 0.12f, 0.9f), Quaternion.identity);
        for (int i = 0; i < 5; i++)
        {
            Quaternion q = Quaternion.Euler(0f, i * 72f, 0f);
            Part(PrimitiveType.Cube, q * new Vector3(0f, 0.28f, 0.38f), new Vector3(0.16f, 0.42f, 0.08f), q * Quaternion.Euler(0f, 0f, 45f));
            Part(PrimitiveType.Sphere, q * new Vector3(0f, 0.55f, 0.38f), Vector3.one * 0.13f, Quaternion.identity);
        }
        DontDestroyOnLoad(root.gameObject);
        root.gameObject.SetActive(false);
        return root;
    }
}
