using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// ONLINE screen (FIFA / F1 style), two views:
///  • CONNECT – profile card, HOST (internet code / LAN) and JOIN (code or IP) cards.
///  • LOBBY   – 10-slot driver grid (team, ready, host / you tags, CPU fill), session code card,
///              event card (the host's settings, live), constructor picker, READY / START.
public partial class KartGameModeManager
{
    GameObject connectView, lobbyView;
    TextMeshProUGUI chipText, profileName2, profileInfo, profileTeam, codeCaption, codeValue, codeHint, driversHead, driversSub;
    TextMeshProUGUI eventValues, teamPickName, teamPickSeats, readyLabel;
    Image chipDot, profileStripe, teamPickBand;
    GameObject teamPickCard;
    Button readyButton, leaveButton, onlineSettingsButton, hostRelayButton;
    class LobbySlot { public Image bg, stripe, teamPill, readyPill; public TextMeshProUGUI num, name, sub, team, ready, tag, teamUpLabel; public CanvasGroup cg; public Button teamUp; }
    readonly List<LobbySlot> lobbySlotsUI = new List<LobbySlot>();
    bool returnToOnline;
    float leaveArmedUntil, onlineRefreshTimer, onlineInputFrom;
    int lastPlayerCount = -1;

    public static LobbySettings CurrentLobbySettings() => new LobbySettings
    {
        mode = (byte)Teams.Mode, laps = (byte)Mathf.Clamp(Laps, 0, 255), diff = (byte)Difficulty,
        racers = (byte)TotalRacers, track = (sbyte)Mathf.Clamp(TrackIndex, -1, 100), quali = QualifyingSession.Enabled,
    };

    void BackFromSubScreen()
    {
        if (returnToOnline) { returnToOnline = false; ShowOnline(false); }
        else ShowMain();
    }

    static TextMeshProUGUI Cap(Transform p, string text, Vector2 pos, float w, Color c, float size = 17)
    {
        var t = KWTheme.Caps("Caption", p, text, size, c, TextAlignmentOptions.TopLeft);
        t.characterSpacing = 18f;
        t.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(w, 26f));
        return t;
    }

    void BuildOnlineScreen()
    {
        var root = UIFactory.Rect("Online", canvas.transform).Stretch();
        onlinePanel = root.gameObject;
        var shade = UIFactory.Panel("Shade", root, new Color(KWTheme.BgBase.r, KWTheme.BgBase.g, KWTheme.BgBase.b, 0.8f), false);
        shade.rectTransform.Stretch(); shade.raycastTarget = true;

        var title = KWTheme.Title("Title", root, "ONLINE", 80, KWTheme.Gold);
        title.alignment = TextAlignmentOptions.TopLeft;
        title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, -36f), new Vector2(700f, 100f));
        var sub = KWTheme.Caps("Sub", root, "RACE YOUR FRIENDS  -  LAN OR INTERNET  -  UP TO 10 DRIVERS", 18, KWTheme.TextDim, TextAlignmentOptions.TopLeft);
        sub.characterSpacing = 24f;
        sub.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(100f, -134f), new Vector2(1100f, 30f));

        // Connection chip (top-right)
        var chip = KWTheme.Card("Chip", root, new Color(KWTheme.Glass.r, KWTheme.Glass.g, KWTheme.Glass.b, 0.9f));
        chip.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-96f, -52f), new Vector2(560f, 52f));
        chipDot = UIFactory.Panel("Dot", chip.transform, KWTheme.TextDim, false); chipDot.sprite = KWTheme.Circle;
        chipDot.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(28f, 0f), new Vector2(14f, 14f));
        chipText = KWTheme.Caps("Text", chip.transform, "", 17, Color.white);
        chipText.rectTransform.Stretch(0f); chipText.rectTransform.offsetMin = new Vector2(50f, 0f); chipText.rectTransform.offsetMax = new Vector2(-16f, 0f);
        chipText.enableAutoSizing = true; chipText.fontSizeMin = 11; chipText.fontSizeMax = 17;

        BuildConnectView(root);
        BuildLobbyView(root);

        // Status line (both views)
        onlineStatus = KWTheme.BodyText("Status", root, "", 20, Color.white, TextAlignmentOptions.Center);
        onlineStatus.textWrappingMode = TextWrappingModes.Normal;
        onlineStatus.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(1500f, 56f));

        KWTheme.PromptBar(root, $"ONLINE PROTOCOL {KartNetSession.ProtocolVersion}  -  EVERYONE NEEDS THE SAME VERSION",
            (KWTheme.Act.Accept, "SELECT"), (KWTheme.Act.PrevTab, "TEAM"), (KWTheme.Act.NextTab, "TEAM"), (KWTheme.Act.Settings, "RACE SETTINGS (HOST)"), (KWTheme.Act.Back, "BACK / LEAVE"));
    }

    // ── CONNECT ────────────────────────────────────────────────
    void BuildConnectView(Transform root)
    {
        connectView = UIFactory.Rect("Connect", root).Stretch().gameObject;
        var v = connectView.transform;
        const float top = -200f, h = 600f;

        // Profile
        var prof = KWTheme.Card("Profile", v);
        prof.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, top), new Vector2(480f, h));
        profileStripe = UIFactory.Panel("Stripe", prof.transform, KWTheme.Gold, false);
        profileStripe.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(480f, 8f));
        Cap(prof.transform, "YOUR DRIVER", new Vector2(32f, -30f), 400f, KWTheme.Gold);
        profileName2 = UIFactory.Text("Name", prof.transform, "", 46, Color.white, TextAlignmentOptions.TopLeft);
        profileName2.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -62f), new Vector2(420f, 60f));
        profileInfo = KWTheme.BodyText("Info", prof.transform, "", 18, KWTheme.TextDim);
        profileInfo.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -128f), new Vector2(420f, 90f));
        profileInfo.lineSpacing = 8f;
        profileTeam = UIFactory.Text("Team", prof.transform, "", 26, Color.white, TextAlignmentOptions.TopLeft);
        profileTeam.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -232f), new Vector2(420f, 70f));
        profileTeam.textWrappingMode = TextWrappingModes.Normal;
        Cap(prof.transform, "NAME", new Vector2(32f, -326f), 400f, KWTheme.TextDim, 15);
        nameField = UIFactory.InputField("Name", prof.transform, "Your name", PlayerProfile.Name);
        ((RectTransform)nameField.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -354f), new Vector2(416f, 64f));
        nameField.characterLimit = 14;
        nameField.onEndEdit.AddListener(val => { PlayerProfile.Name = val; PlayerName = PlayerProfile.Name; RefreshOnline(); });
        var garage = UIFactory.Button("OnlineGarage", prof.transform, "GARAGE", () => { returnToOnline = true; SavePlayerName(); ShowGarage(); }, 24);
        ((RectTransform)garage.transform).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(32f, 32f), new Vector2(200f, 60f));
        var sets = UIFactory.Button("OnlineSettings", prof.transform, "RACE SETTINGS", () => { returnToOnline = true; ShowSettings(); }, 22);
        ((RectTransform)sets.transform).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(246f, 32f), new Vector2(202f, 60f));

        // Host
        var host = KWTheme.Card("Host", v);
        host.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(604f, top), new Vector2(560f, h));
        var hb = UIFactory.Panel("Band", host.transform, KWTheme.Gold, false);
        hb.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(560f, 8f));
        Cap(host.transform, "HOST A SESSION", new Vector2(32f, -30f), 480f, KWTheme.Gold);
        var hl = UIFactory.Rect("Tiles", host.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -76f), new Vector2(504f, 240f));
        UIFactory.VerticalLayout(hl.gameObject, 16);
        hostRelayButton = ModeCard(hl, "HostRelay", "WWW", "INTERNET", "Friends anywhere join with a code", KWTheme.Gold, () => Host(true));
        ModeCard(hl, "HostLan", "LAN", "SAME WI-FI", "Friends on your network type your IP", KWTheme.Cyan, () => Host(false));
        var hostHelp = KWTheme.BodyText("Help", host.transform,
            "You become the HOST: you pick the circuit, laps, mode and CPUs. When everyone is in, press START RACE.\n\nOnline the host draws the LEAD driver of every constructor: everyone sees the same roulette.", 17, KWTheme.TextDim);
        hostHelp.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -340f), new Vector2(496f, 220f));
        hostHelp.lineSpacing = 6f;

        // Join
        var join = KWTheme.Card("Join", v);
        join.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1192f, top), new Vector2(632f, h));
        var jb = UIFactory.Panel("Band", join.transform, KWTheme.Cyan, false);
        jb.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(632f, 8f));
        Cap(join.transform, "JOIN A SESSION", new Vector2(32f, -30f), 560f, KWTheme.Cyan);
        var jt = KWTheme.Title("Big", join.transform, "ENTER THE CODE", 44, Color.white);
        jt.alignment = TextAlignmentOptions.TopLeft;
        jt.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -62f), new Vector2(568f, 60f));
        addressField = UIFactory.InputField("Address", join.transform, "ABC123  or  192.168.1.20", LastJoinAddress);
        ((RectTransform)addressField.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -140f), new Vector2(568f, 92f));
        var at = addressField.textComponent; if (at != null) { at.fontSize = 44; at.font = KWTheme.Display; at.characterSpacing = 16f; at.alignment = TextAlignmentOptions.Center; }
        var ph = addressField.placeholder as TextMeshProUGUI; if (ph != null) { ph.fontSize = 28; ph.alignment = TextAlignmentOptions.Center; }
        var joinBtn = UIFactory.Button("Join", join.transform, "JOIN", Join, 34);
        ((RectTransform)joinBtn.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -254f), new Vector2(568f, 84f));
        var jpop = joinBtn.GetComponent<SelectPop>(); if (jpop != null) { jpop.accent = KWTheme.Cyan; }
        var jh = KWTheme.BodyText("Help", join.transform,
            "INTERNET: the 6-letter code the host sees on his screen.\nLAN: the host's IP address (same Wi-Fi).\n\nMac and Windows can play together: everyone needs the same game version.", 17, KWTheme.TextDim);
        jh.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -364f), new Vector2(568f, 200f));
        jh.lineSpacing = 6f;
    }

    // ── LOBBY ──────────────────────────────────────────────────
    void BuildLobbyView(Transform root)
    {
        lobbyView = UIFactory.Rect("LobbyView", root).Stretch().gameObject;
        var v = lobbyView.transform;

        driversHead = UIFactory.Text("Head", v, "DRIVERS", 34, Color.white, TextAlignmentOptions.BottomLeft);
        driversHead.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, -178f), new Vector2(700f, 46f));
        driversSub = KWTheme.Caps("Sub", v, "", 15, KWTheme.TextDim, TextAlignmentOptions.BottomRight);
        driversSub.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(650f, -184f), new Vector2(500f, 36f));

        lobbySlotsUI.Clear();
        for (int i = 0; i < KartNetSession.MaxPlayers; i++)
        {
            int col = i % 2, row = i / 2;
            var s = new LobbySlot();
            s.bg = KWTheme.Card("Slot" + i, v, new Color(KWTheme.Glass.r, KWTheme.Glass.g, KWTheme.Glass.b, 0.92f));
            s.bg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f + col * 534f, -236f - row * 100f), new Vector2(520f, 88f));
            s.cg = s.bg.gameObject.AddComponent<CanvasGroup>();
            s.stripe = UIFactory.Panel("Stripe", s.bg.transform, Color.white, false);
            s.stripe.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(8f, 88f));
            s.num = KWTheme.Title("Num", s.bg.transform, (i + 1).ToString("00"), 34, new Color(1f, 1f, 1f, 0.28f));
            s.num.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(56f, 80f));
            s.name = UIFactory.Text("Name", s.bg.transform, "", 28, Color.white, TextAlignmentOptions.BottomLeft);
            s.name.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(88f, 2f), new Vector2(250f, 38f));
            s.name.enableAutoSizing = true; s.name.fontSizeMin = 16; s.name.fontSizeMax = 28;
            s.name.overflowMode = TextOverflowModes.Truncate;
            s.sub = KWTheme.Caps("Sub", s.bg.transform, "", 13, KWTheme.TextDim, TextAlignmentOptions.TopLeft);
            s.sub.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(88f, 0f), new Vector2(250f, 24f));
            s.sub.enableAutoSizing = true; s.sub.fontSizeMin = 10; s.sub.fontSizeMax = 13;
            s.teamPill = UIFactory.Panel("TeamPill", s.bg.transform, Color.white);
            s.teamPill.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-112f, 14f), new Vector2(64f, 26f));
            s.team = KWTheme.Caps("T", s.teamPill.transform, "", 14, KWTheme.OnAccent, TextAlignmentOptions.Center); s.team.rectTransform.Stretch(0f);
            s.readyPill = UIFactory.Panel("ReadyPill", s.bg.transform, KWTheme.Up);
            s.readyPill.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 14f), new Vector2(92f, 26f));
            s.ready = KWTheme.Caps("T", s.readyPill.transform, "", 13, KWTheme.OnAccent, TextAlignmentOptions.Center); s.ready.rectTransform.Stretch(0f);
            s.tag = KWTheme.Caps("Tag", s.bg.transform, "", 13, KWTheme.Gold, TextAlignmentOptions.MidlineRight);
            s.tag.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, -18f), new Vector2(170f, 24f));
            // Constructors: join this friend's team
            int slotIndex = i;
            s.teamUp = UIFactory.Button("TeamUp" + i, s.bg.transform, "TEAM UP", () => TeamUpWith(slotIndex), 14);
            ((RectTransform)s.teamUp.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, -18f), new Vector2(150f, 28f));
            s.teamUpLabel = s.teamUp.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            s.teamUp.gameObject.SetActive(false);
            lobbySlotsUI.Add(s);
        }

        // Session code card
        var code = KWTheme.Card("Session", v);
        code.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-96f, -178f), new Vector2(640f, 178f));
        var cb = UIFactory.Panel("Band", code.transform, KWTheme.Gold, false);
        cb.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(8f, 178f));
        codeCaption = Cap(code.transform, "JOIN CODE", new Vector2(32f, -22f), 560f, KWTheme.Gold);
        codeValue = KWTheme.Title("Code", code.transform, "", 72, Color.white);
        codeValue.alignment = TextAlignmentOptions.TopLeft; codeValue.characterSpacing = 30f;
        codeValue.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -48f), new Vector2(590f, 86f));
        codeValue.enableAutoSizing = true; codeValue.fontSizeMin = 30; codeValue.fontSizeMax = 72;
        codeHint = KWTheme.BodyText("Hint", code.transform, "", 16, KWTheme.TextDim);
        codeHint.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -138f), new Vector2(590f, 30f));

        // Event card
        var ev = KWTheme.Card("Event", v);
        ev.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-96f, -372f), new Vector2(640f, 270f));
        Cap(ev.transform, "EVENT", new Vector2(32f, -22f), 300f, KWTheme.Gold);
        eventValues = UIFactory.Text("Rows", ev.transform, "", 24, Color.white, TextAlignmentOptions.TopLeft);
        eventValues.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -56f), new Vector2(580f, 200f));
        eventValues.lineSpacing = 10f;
        onlineSettingsButton = UIFactory.Button("LobbySettings", ev.transform, "CHANGE", () => { returnToOnline = true; ShowSettings(); }, 18);
        ((RectTransform)onlineSettingsButton.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -14f), new Vector2(140f, 40f));

        // Constructor picker
        var tp = KWTheme.Card("TeamPick", v);
        teamPickCard = tp.gameObject;
        tp.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-96f, -658f), new Vector2(640f, 132f));
        teamPickBand = UIFactory.Panel("Band", tp.transform, Color.white, false);
        teamPickBand.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(8f, 132f));
        Cap(tp.transform, "YOUR CONSTRUCTOR", new Vector2(32f, -20f), 380f, KWTheme.Gold);
        foreach (int d in new[] { -1, 1 })
        {
            int dir = d;
            var arrow = UIFactory.Button(d < 0 ? "TeamPrev" : "TeamNext", tp.transform, d < 0 ? "<" : ">", () => { if (OnlineInputAllowed) CycleMyTeam(dir); }, 30);
            ((RectTransform)arrow.transform).Place(new Vector2(d < 0 ? 0f : 1f, 0f), new Vector2(d < 0 ? 0f : 1f, 0f), new Vector2(d < 0 ? 28f : -28f, 18f), new Vector2(56f, 56f));
        }
        teamPickName = UIFactory.Text("Name", tp.transform, "", 38, Color.white, TextAlignmentOptions.Center);
        teamPickName.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(440f, 60f));
        teamPickSeats = KWTheme.Caps("Seats", tp.transform, "", 14, KWTheme.TextDim, TextAlignmentOptions.TopRight);
        teamPickSeats.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(300f, 24f));

        // READY / START + LEAVE
        readyButton = UIFactory.Button("StartOnline", v, "READY", OnReadyOrStart, 32);
        ((RectTransform)readyButton.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-96f, 160f), new Vector2(420f, 92f));
        readyLabel = readyButton.transform.Find("Label").GetComponent<TextMeshProUGUI>();
        onlineStartButton = readyButton;
        leaveButton = UIFactory.Button("Leave", v, "LEAVE", LeaveOnline, 24);
        ((RectTransform)leaveButton.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-532f, 160f), new Vector2(204f, 92f));
    }

    // ── Actions ────────────────────────────────────────────────
    void ShowOnline(bool asHost)
    {
        RememberMainFocus("Online");
        HideAllPanels();
        InMenu = true;
        returnToOnline = false;
        garageMode = false;
        onlinePanel.SetActive(true);
        onlineInputFrom = Time.unscaledTime + 0.5f;
        if (nameField != null) nameField.text = PlayerProfile.Name;
        lastPlayerCount = -1;
        RefreshOnline();
        var s = KartNetSession.Instance;
        bool lobby = s != null && s.IsActive;
        MenuUI.AnimateIn(lobby ? lobbyView.transform : connectView.transform);
        var sel = lobby ? readyButton : hostRelayButton;
        if (sel != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(sel.gameObject);
    }

    void OnApplicationFocus(bool focus) { if (focus) onlineInputFrom = Time.unscaledTime + 0.5f; }

    /// Buttons only count in the focused window and not right after the screen opened or the window
    /// came back to the front (a pad waking up / another copy of the game sent phantom presses).
    bool OnlineInputAllowed => (Application.isFocused || MenuAudit) && Time.unscaledTime >= onlineInputFrom;

    void OnReadyOrStart()
    {
        var s = KartNetSession.Instance;
        if (s == null || !s.IsActive || !OnlineInputAllowed) return;
        if (s.IsHost) { HostStart(); return; }
        var me = s.Me;
        s.SetMyPrefs(PlayerProfile.Team, me == null || !me.ready);
        Sfx.Play("ItemGet", 0.5f);
    }

    /// Constructors lobby: move to this friend's constructor (2 seats per team).
    void TeamUpWith(int slot)
    {
        var s = KartNetSession.Instance;
        if (s == null || !s.IsActive || !OnlineInputAllowed || slot >= s.Players.Count) return;
        var p = s.Players[slot];
        var me = s.Me;
        if (me == null || p.id == me.id) return;
        int seats = 0; foreach (var o in s.Players) if (o.team == p.team && o.id != me.id) seats++;
        if (seats >= 2) { SetOnlineStatus($"{Teams.Names[p.team % Teams.Count]} is full (2 drivers)."); return; }
        PlayerProfile.Team = p.team;
        s.SetMyPrefs(p.team, me.ready);
        SetOnlineStatus($"You team up with {p.name}: {Teams.Names[p.team % Teams.Count]}.");
        Sfx.Play("ItemGet", 0.6f);
    }

    void LeaveOnline()
    {
        KartNetSession.Instance?.Shutdown();
        Teams.Mode = Teams.Sanitize(PlayerPrefs.GetInt("kw_teams", 0));     // the host's mode was only borrowed
        ShowOnline(false);
        SetOnlineStatus("You left the session.");
    }

    void UpdateOnlineInput()
    {
        if (onlinePanel == null || !onlinePanel.activeSelf) return;
        var s = KartNetSession.Instance;
        bool lobby = s != null && s.IsActive;
        var g = Gamepad.current; var kb = Keyboard.current;
        bool typing = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
                      && EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null;

        onlineRefreshTimer -= Time.unscaledDeltaTime;
        if (onlineRefreshTimer <= 0f) { onlineRefreshTimer = 0.5f; RefreshOnline(); }
        if (!OnlineInputAllowed) return;

        bool back = (g != null && g.buttonEast.wasPressedThisFrame) || (kb != null && kb.escapeKey.wasPressedThisFrame);
        if (back)
        {
            if (!lobby) { ShowMain(); return; }
            if (Time.unscaledTime < leaveArmedUntil) { LeaveOnline(); return; }
            leaveArmedUntil = Time.unscaledTime + 2.5f;
            SetOnlineStatus("<color=#FFAB00>Press B / ESC again to leave the session.</color>");
            return;
        }
        if (!lobby || typing) return;
        int d = 0;
        if (g != null) { if (g.leftShoulder.wasPressedThisFrame) d = -1; if (g.rightShoulder.wasPressedThisFrame) d = 1; }
        if (kb != null) { if (kb.qKey.wasPressedThisFrame) d = -1; if (kb.eKey.wasPressedThisFrame) d = 1; }
        if (d != 0 && Teams.HasRoles)
        {
            CycleMyTeam(d);
            if (teamPickCard != null) { teamPickCard.transform.DOKill(true); teamPickCard.transform.DOPunchScale(new Vector3(0.04f, 0.06f, 0f), 0.25f, 6).SetUpdate(true); }
            Sfx.Play("RouletteTick", 0.4f);
        }
        if (s.IsHost && ((g != null && g.buttonWest.wasPressedThisFrame) || (kb != null && kb.tabKey.wasPressedThisFrame)))
        { returnToOnline = true; ShowSettings(); }
    }

    // ── Refresh ────────────────────────────────────────────────
    public void RefreshOnline()
    {
        if (onlinePanel == null) return;
        var s = KartNetSession.Instance;
        bool lobby = s != null && s.IsActive;
        if (connectView.activeSelf == lobby) connectView.SetActive(!lobby);
        if (lobbyView.activeSelf != lobby) { lobbyView.SetActive(lobby); onlineInputFrom = Time.unscaledTime + 0.5f; if (lobby && onlinePanel.activeSelf) { MenuUI.AnimateIn(lobbyView.transform); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(readyButton.gameObject); } }

        // Chip
        if (!lobby) { chipText.text = "NOT CONNECTED"; chipDot.color = KWTheme.TextDim; }
        else if (s.IsHost) { chipText.text = s.IsRelay ? "HOSTING  -  INTERNET (RELAY)" : $"HOSTING  -  LAN  {s.HostAddress}"; chipDot.color = KWTheme.Up; }
        else { chipText.text = s.Players.Count > 0 ? (s.IsRelay ? $"CONNECTED  -  CODE {s.JoinCode}" : $"CONNECTED  -  {s.HostAddress}") : "CONNECTING ..."; chipDot.color = s.Players.Count > 0 ? KWTheme.Up : KWTheme.Amber; }
        if (lobby) { chipDot.transform.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f)); }

        if (!lobby) { RefreshConnectView(); return; }

        var set = s.IsHost ? CurrentLobbySettings() : s.Settings;
        int racers = Mathf.Max(set.racers, s.Players.Count);
        int humans = s.Players.Count;
        int ready = 0; foreach (var p in s.Players) if (p.ready || p.id == 0) ready++;
        driversHead.text = $"DRIVERS  <color=#FFC726>{humans}</color><size=70%><color=#A7AEC6> / {KartNetSession.MaxPlayers}</color></size>";
        driversSub.text = racers > humans ? $"{racers - humans} CPU{(racers - humans > 1 ? "S" : "")} FILL THE GRID TO {racers} KARTS" : "FULL GRID OF HUMANS";

        for (int i = 0; i < lobbySlotsUI.Count; i++)
        {
            var ui = lobbySlotsUI[i];
            if (i < s.Players.Count)
            {
                var p = s.Players[i];
                bool me = p.id == s.LocalId, host = p.id == 0;
                Color pc = KartIdentity.PlayerColors[p.color % KartIdentity.PlayerColors.Length];
                bool cons = (TeamMode)set.mode != TeamMode.Off;
                ui.cg.alpha = 1f;
                ui.bg.color = me ? Color.Lerp(KWTheme.Glass, KWTheme.Gold, 0.12f) : new Color(KWTheme.Glass.r, KWTheme.Glass.g, KWTheme.Glass.b, 0.92f);
                ui.stripe.color = cons ? Teams.Colors[p.team % Teams.Count] : pc;
                ui.num.color = me ? KWTheme.Gold : new Color(1f, 1f, 1f, 0.35f);
                ui.name.text = p.name.ToUpper();
                PlayerProfile.UnpackKart(p.kart, out int body, out _, out _);
                var r = CharacterRoster.Get(p.character);
                ui.sub.text = $"{(r != null ? r.name.ToUpper() : "DRIVER")}  -  {KartLook.GetBody(body).name}";
                ui.teamPill.gameObject.SetActive(cons);
                if (cons) { ui.teamPill.color = Teams.Colors[p.team % Teams.Count]; ui.team.text = Teams.Codes[p.team % Teams.Count]; }
                ui.readyPill.gameObject.SetActive(true);
                bool rd = p.ready || host;
                ui.readyPill.color = host ? KWTheme.Gold : rd ? KWTheme.Up : new Color(1f, 1f, 1f, 0.12f);
                ui.ready.text = host ? "HOST" : rd ? "READY" : "NOT READY";
                ui.ready.color = rd || host ? KWTheme.OnAccent : KWTheme.TextDim;
                var mine = s.Me;
                bool mate = cons && !me && mine != null && mine.team == p.team;
                ui.tag.text = me ? "YOU" : mate ? "<color=#00E676>TEAM-MATE</color>" : "";
                bool canTeamUp = cons && !me && mine != null && mine.team != p.team;
                ui.teamUp.gameObject.SetActive(canTeamUp);
                if (canTeamUp)
                {
                    int seats = 0; foreach (var o in s.Players) if (o.team == p.team) seats++;
                    ui.teamUpLabel.text = seats >= 2 ? "TEAM FULL" : "TEAM UP";
                    ui.teamUp.interactable = seats < 2;
                }
            }
            else
            {
                bool cpu = i < racers;
                ui.cg.alpha = cpu ? 0.75f : 0.35f;
                ui.bg.color = new Color(KWTheme.Glass.r, KWTheme.Glass.g, KWTheme.Glass.b, cpu ? 0.75f : 0.4f);
                ui.stripe.color = new Color(1f, 1f, 1f, cpu ? 0.18f : 0.06f);
                ui.num.color = new Color(1f, 1f, 1f, 0.2f);
                ui.name.text = cpu ? $"<color=#A7AEC6>{CpuNames[(i - humans) % CpuNames.Length].ToUpper()}</color>" : "<color=#FFFFFF55>OPEN SLOT</color>";
                ui.sub.text = cpu ? "CPU DRIVER" : "WAITING FOR A FRIEND";
                ui.teamPill.gameObject.SetActive(false);
                ui.teamUp.gameObject.SetActive(false);
                ui.readyPill.gameObject.SetActive(cpu);
                if (cpu) { ui.readyPill.color = new Color(1f, 1f, 1f, 0.1f); ui.ready.text = "CPU"; ui.ready.color = KWTheme.TextDim; }
                ui.tag.text = "";
            }
        }
        if (humans != lastPlayerCount && lastPlayerCount >= 0 && humans > lastPlayerCount && humans - 1 < lobbySlotsUI.Count)
        {
            var nr = lobbySlotsUI[humans - 1].bg.transform;
            nr.DOKill(true); nr.DOPunchScale(Vector3.one * 0.06f, 0.35f, 6).SetUpdate(true);
            Sfx.Play("Overtake", 0.5f);
        }
        lastPlayerCount = humans;

        // Session code
        if (s.IsRelay) { codeCaption.text = "JOIN CODE"; codeValue.text = string.IsNullOrEmpty(s.JoinCode) ? "......" : s.JoinCode; codeHint.text = "Friends: ONLINE > JOIN A SESSION and type this code."; }
        else { codeCaption.text = s.IsHost ? "LAN ADDRESS" : "HOST ADDRESS"; codeValue.text = string.IsNullOrEmpty(s.HostAddress) ? "--" : s.HostAddress; codeHint.text = "Same Wi-Fi: friends type this IP in JOIN A SESSION."; }

        // Event
        string trackName = set.track < 0 ? $"GRAND PRIX  <size=75%><color=#A7AEC6>{GrandPrix.Races} RACES</color></size>" : TrackSelector.NameOf(set.track).ToUpper();
        string modeName = (TeamMode)set.mode == TeamMode.Off ? "NORMAL" : "<color=#FFC726>CONSTRUCTORS</color>";
        string R(string k, string val) => $"<color=#A7AEC6><size=72%>{k}</size></color><pos=34%>{val}\n";
        eventValues.text = R("MODE", modeName) + R("CIRCUIT", trackName) + R("LAPS", $"{set.laps}") + R("CPU", ((AIDifficulty)set.diff).ToString().ToUpper())
                         + R("QUALIFYING", set.quali ? "ON" : "OFF");
        onlineSettingsButton.gameObject.SetActive(s.IsHost);

        // Team picker
        bool consMode = (TeamMode)set.mode != TeamMode.Off;
        teamPickCard.SetActive(consMode);
        if (consMode)
        {
            var me = s.Me;
            int t = me != null ? me.team % Teams.Count : PlayerProfile.Team;
            int seats = 0; foreach (var p in s.Players) if (p.team == t) seats++;
            teamPickName.text = $"<color=#{Teams.Hex(t)}>{Teams.Names[t]}</color>";
            teamPickBand.color = Teams.Colors[t];
            string mates = "";
            foreach (var p in s.Players) if (p.team == t && (me == null || p.id != me.id)) mates += (mates == "" ? "" : ", ") + p.name.ToUpper();
            teamPickSeats.text = (mates != "" ? $"<color=#00E676>WITH {mates}</color>  -  " : $"{seats}/2 SEATS  -  ") + "LB / RB";
        }

        // Ready / start
        if (s.IsHost)
        {
            readyLabel.text = humans > 1 ? $"START RACE  <size=60%>{ready}/{humans} READY</size>" : "START RACE";
            var pop = readyButton.GetComponent<SelectPop>(); if (pop != null) pop.accent = KWTheme.Gold;
        }
        else
        {
            var me = s.Me;
            bool rd = me != null && me.ready;
            readyLabel.text = rd ? "<color=#00E676>READY</color>  <size=60%>WAITING FOR HOST</size>" : "READY UP";
        }
    }

    void RefreshConnectView()
    {
        var r = CharacterRoster.Get(PlayerProfile.Character);
        Color col = KartIdentity.PlayerColors[Mathf.Abs(PlayerProfile.ColorIndex) % KartIdentity.PlayerColors.Length];
        profileName2.text = PlayerProfile.Name.ToUpper();
        profileInfo.text = $"{(r != null ? r.name.ToUpper() : "DRIVER")}\n{KartLook.GetBody(PlayerProfile.Body).name}  -  {KartLook.GetWheels(PlayerProfile.Wheels).name} WHEELS";
        profileStripe.color = Teams.HasRoles ? Teams.ColorOf(PlayerProfile.Team) : col;
        profileTeam.text = $"<size=60%><color=#A7AEC6>MODE</color></size>  {Teams.Label()}\n<size=60%><color=#A7AEC6>TEAM</color></size>  <color=#{Teams.Hex(PlayerProfile.Team)}>{Teams.NameOf(PlayerProfile.Team)}</color>";
    }
}
