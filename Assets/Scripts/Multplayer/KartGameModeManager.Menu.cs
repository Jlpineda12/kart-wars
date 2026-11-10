using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// Front-end screens built from the Figma file "Kart Wars — UI System":
///  01 Main Menu (mode cards over the live 3D kart), 02 Garage (driver / parts / paint /
///  tyres + animated performance bars and a 360° turntable), 03 Race Settings (option rows +
///  info card) and 04 Controls (controller map with live button tester, keyboard tab).
public partial class KartGameModeManager
{
    GameObject garagePanel;
    bool garageMode;
    float garageYaw, garageIdle;
    GameObject controlsReturnTo;

    // Main menu widgets
    TextMeshProUGUI eventCaption, eventName, eventInfo, badgeName, badgeInfo;
    Image badgeStripe, badgeTyreRing;
    TextMeshProUGUI badgeTyreLetter;

    // Garage widgets
    readonly List<Button> driverChips = new List<Button>();
    readonly List<Image> swatchRings = new List<Image>();
    readonly List<Image> tyrePills = new List<Image>();
    TextMeshProUGUI aeroLabel, perfArchetype, garageTeamLabel;
    readonly List<Button> modeTabs = new List<Button>();
    readonly Image[,] statSegs = new Image[5, 10];
    readonly TextMeshProUGUI[] statDelta = new TextMeshProUGUI[5];
    int[] lastStats;

    // Settings info card
    TextMeshProUGUI settingsInfoTitle, settingsInfoValue;
    readonly TextMeshProUGUI[] settingsStatValue = new TextMeshProUGUI[3];

    // ════════════════════════════════════════════════════════════
    //  01 MAIN MENU
    // ════════════════════════════════════════════════════════════
    // Main menu (Oct 30): EA FC / F1 style after the mockup "MENU PRINCIPAL (EA FC 24 STYLE)" — one
    // item per line on the left (no more stacked cards), a HERO event card (circuit map, mode, RACE!)
    // and the player's kart + PEAK pilot in the Taller workshop (GarageStage) on the right.
    Image eventMap;
    readonly List<Button> mainItems = new List<Button>();
    // Race setup card: opens from SOLO RACE (1) or SPLIT-SCREEN (2), closed = 0
    int raceSetup;
    TextMeshProUGUI setupTitle, setupLaps, setupRacers, setupDiff, setupQuali, setupWeather, raceButtonLabel;
    Button raceButton;

    void BuildMainMenu()
    {
        if (FindAnyObjectByType<KWDeviceWatcher>() == null) new GameObject("KW Device Watcher").AddComponent<KWDeviceWatcher>().transform.SetParent(transform);
        mainPanel = UIFactory.Rect("MainMenu", canvas.transform).Stretch().gameObject;
        Scrim(mainPanel.transform, 1150f);

        // Logo (top left, compact) + session pill (top right)
        var logo = KWTheme.Title("Logo", mainPanel.transform, "KART WARS", 84, Color.white);
        logo.enableVertexGradient = true;
        logo.colorGradient = new VertexGradient(KWTheme.Gold, KWTheme.Gold, KWTheme.GoldDeep, KWTheme.GoldDeep);
        logo.alignment = TextAlignmentOptions.TopLeft;
        logo.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(72f, -34f), new Vector2(700f, 110f));
        var tag = KWTheme.Caps("Tagline", mainPanel.transform, "ARCADE RACING  -  F1 STRATEGY  -  FRIENDS", 15, KWTheme.TextDim, TextAlignmentOptions.TopLeft);
        tag.characterSpacing = 26f;
        tag.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(76f, -136f), new Vector2(700f, 24f));

        var pill = KWTheme.Card("SessionPill", mainPanel.transform, new Color(0.04f, 0.05f, 0.1f, 0.82f));
        pill.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-72f, -40f), new Vector2(820f, 50f));
        var dot = UIFactory.Panel("Dot", pill.transform, KWTheme.Gold, false); dot.sprite = KWTheme.Circle;
        dot.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(26f, 0f), new Vector2(10f, 10f));
        summaryLabel = KWTheme.Caps("Summary", pill.transform, "", 16, Color.white);
        summaryLabel.rectTransform.Stretch(0f); summaryLabel.rectTransform.offsetMin = new Vector2(44f, 0f); summaryLabel.rectTransform.offsetMax = new Vector2(-18f, 0f);
        summaryLabel.enableAutoSizing = true; summaryLabel.fontSizeMin = 11; summaryLabel.fontSizeMax = 16;

        // ── Left: FIFA-style vertical menu ──
        var nav = UIFactory.Rect("PrimaryNav", mainPanel.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -214f), new Vector2(470f, 700f));
        UIFactory.VerticalLayout(nav.gameObject, 8);
        mainMenuBox = nav;
        mainItems.Clear();
        MainItem(nav, "Solo", "SOLO RACE", "1P  VS CPU", () => OpenRaceSetup(1), 78, 40);
        MainItem(nav, "Split", "SPLIT-SCREEN", "2-4P", () => OpenRaceSetup(2), 78, 40);
        MainItem(nav, "Online", "ONLINE / LAN", "UP TO 10", () => ShowOnline(false), 78, 40);
        var gap = UIFactory.Rect("Gap", nav); MenuUI.Fixed(gap, 14);
        MainItem(nav, "Garage", "GARAGE", "DRIVER & KART", ShowGarage, 60, 30);
        MainItem(nav, "Settings", "RACE SETTINGS", "", ShowSettings, 60, 30);
        MainItem(nav, "Controls", "CONTROLS", "", () => ShowControls(), 60, 30);
        MainItem(nav, "Quit", "QUIT GAME", "", Quit, 52, 22);

        // ── Centre: RACE SETUP card (hidden until SOLO RACE / SPLIT-SCREEN is chosen) ──
        var ev = KWTheme.Card("EventCard", mainPanel.transform, new Color(0.05f, 0.06f, 0.12f, 0.92f), KWTheme.Gold);
        ev.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(580f, -214f), new Vector2(600f, 780f));
        var flag = UIFactory.Rect("Flag", ev.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(600f, 10f));
        foreach (var (c, x, w) in new[] { (new Color(1f, 0.82f, 0.05f), 0f, 300f), (new Color(0.05f, 0.2f, 0.62f), 300f, 150f), (new Color(0.85f, 0.08f, 0.15f), 450f, 150f) })
        {
            var st = UIFactory.Panel("Stripe", flag, c, false);
            st.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, 0f), new Vector2(w, 10f));
        }
        setupTitle = KWTheme.Caps("Hero", ev.transform, "SOLO RACE", 15, KWTheme.TextDim, TextAlignmentOptions.TopLeft);
        setupTitle.characterSpacing = 20f;
        setupTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -26f), new Vector2(540f, 22f));
        eventCaption = KWTheme.Caps("Caption", ev.transform, "CIRCUIT", 18, KWTheme.Gold, TextAlignmentOptions.TopLeft);
        eventCaption.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -50f), new Vector2(540f, 26f));
        eventName = UIFactory.Text("Name", ev.transform, "", 46, Color.white, TextAlignmentOptions.TopLeft);
        eventName.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -76f), new Vector2(544f, 62f));
        eventName.enableAutoSizing = true; eventName.fontSizeMin = 24; eventName.fontSizeMax = 46;
        // circuit map
        var mapBox = UIFactory.Panel("MapBox", ev.transform, new Color(0f, 0f, 0f, 0.35f));
        mapBox.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(544f, 150f));
        eventMap = UIFactory.Panel("Map", mapBox.transform, Color.white, false);
        eventMap.rectTransform.Stretch(8f); eventMap.preserveAspect = true; eventMap.enabled = false;
        eventInfo = KWTheme.BodyText("Info", ev.transform, "", 17, KWTheme.TextDim);
        eventInfo.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -304f), new Vector2(544f, 26f));
        var evRow = UIFactory.Rect("Change", ev.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -332f), new Vector2(544f, 36f));
        var evh = evRow.gameObject.AddComponent<HorizontalLayoutGroup>(); evh.spacing = 22; evh.childControlWidth = evh.childControlHeight = true; evh.childForceExpandWidth = evh.childForceExpandHeight = false; evh.childAlignment = TextAnchor.MiddleLeft;
        KWTheme.Prompt(evRow, KWTheme.Act.PrevTab, "PREV CIRCUIT", 30);
        KWTheme.Prompt(evRow, KWTheme.Act.NextTab, "NEXT", 30);
        // race options (same settings as RACE SETTINGS)
        var opts = UIFactory.Rect("Options", ev.transform).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -376f), new Vector2(552f, 262f));
        UIFactory.VerticalLayout(opts.gameObject, 6);
        setupLaps = GarageRow(opts, "LAPS", CycleLaps);
        setupRacers = GarageRow(opts, "RACERS", CycleRacers);
        setupDiff = GarageRow(opts, "CPU DIFFICULTY", CycleDifficulty);
        setupQuali = GarageRow(opts, "QUALIFYING", CycleQuali);
        setupWeather = GarageRow(opts, "WEATHER", d => { Weather.Setting += d; Weather.SaveSetting(); RefreshSettingsLabels(); });
        // NORMAL | CONSTRUCTORS segmented control
        var modes = UIFactory.Rect("GameModes", ev.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -646f), new Vector2(552f, 44f));
        UIFactory.HorizontalLayout(modes.gameObject, 8);
        modeTabs.Clear();
        modeTabs.Add(UIFactory.Button("ModeNormal", modes, "NORMAL", () => SetGameMode(TeamMode.Off), 20));
        modeTabs.Add(UIFactory.Button("ModeConstructors", modes, "CONSTRUCTORS", () => SetGameMode(TeamMode.Constructors), 20));
        foreach (var t in modeTabs) { var tp = t.GetComponent<SelectPop>(); if (tp != null) tp.tintLabel = false; }
        // RACE! / PICK PLAYERS
        var race = UIFactory.Button("Race", ev.transform, "RACE!", () => { if (raceSetup == 2) ShowLobby(); else StartSoloFromMenu(); }, 38);
        ((RectTransform)race.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(552f, 66f));
        var rpop = race.GetComponent<SelectPop>(); rpop.fill = KWTheme.Gold; rpop.fillOn = Color.Lerp(KWTheme.Gold, Color.white, 0.3f); rpop.tintLabel = false; rpop.accent = Color.white;
        race.GetComponent<Image>().color = KWTheme.Gold;
        raceButtonLabel = race.transform.Find("Label").GetComponent<TextMeshProUGUI>(); raceButtonLabel.color = KWTheme.OnAccent; raceButtonLabel.font = KWTheme.Display;
        var rn = race.navigation; rn.mode = Navigation.Mode.Vertical; race.navigation = rn;
        raceButton = race;
        ev.gameObject.SetActive(false);

        // Driver badge (bottom-right, under the kart)
        var badge = KWTheme.Card("DriverBadge", mainPanel.transform, new Color(0.04f, 0.05f, 0.1f, 0.86f));
        badge.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-72f, 100f), new Vector2(620f, 104f));
        badgeStripe = UIFactory.Panel("Stripe", badge.transform, KWTheme.Gold, false);
        badgeStripe.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(8f, 104f));
        badgeName = UIFactory.Text("Name", badge.transform, "", 32, Color.white, TextAlignmentOptions.BottomLeft);
        badgeName.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(30f, 0f), new Vector2(330f, 44f));
        badgeInfo = KWTheme.Caps("Info", badge.transform, "", 16, KWTheme.TextDim, TextAlignmentOptions.TopLeft);
        badgeInfo.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(30f, -2f), new Vector2(380f, 30f));
        badgeInfo.enableAutoSizing = true; badgeInfo.fontSizeMin = 11; badgeInfo.fontSizeMax = 16;
        badgeTyreRing = KWTheme.TyreRing(badge.transform, PlayerProfile.Tyre, 52);
        badgeTyreRing.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-180f, 0f), new Vector2(52f, 52f));
        badgeTyreLetter = badgeTyreRing.transform.Find("Letter").GetComponent<TextMeshProUGUI>();
        var gp = KWTheme.Prompt(badge.transform, KWTheme.Act.Garage, "GARAGE", 32);
        gp.anchorMin = gp.anchorMax = new Vector2(1f, 0.5f); gp.pivot = new Vector2(1f, 0.5f); gp.anchoredPosition = new Vector2(-24f, 0f);

        KWTheme.PromptBar(mainPanel.transform, $"ONLINE PROTOCOL {KartNetSession.ProtocolVersion}",
            (KWTheme.Act.Accept, "SELECT"), (KWTheme.Act.Garage, "GARAGE"), (KWTheme.Act.Settings, "RACE SETTINGS"), (KWTheme.Act.Controls, "CONTROLS"));
    }

    /// EA FC style menu line: big caps title, small dim tag on the right; focus = gold plate, dark text.
    Button MainItem(Transform parent, string name, string title, string tag, System.Action onClick, float height, float size)
    {
        var b = UIFactory.Button(name, parent, title, onClick, size);   // names kept for tests (SoakTest presses "Solo")
        MenuUI.Fixed(b, height);
        var label = b.transform.Find("Label").GetComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.rectTransform.Stretch(0f); label.rectTransform.offsetMin = new Vector2(30f, 0f); label.rectTransform.offsetMax = new Vector2(-140f, 0f);
        label.font = KWTheme.Display;
        var rim = b.transform.Find("Rim"); if (rim != null) rim.gameObject.SetActive(false);
        var bar = UIFactory.Panel("AccentBar", b.transform, new Color(KWTheme.Gold.r, KWTheme.Gold.g, KWTheme.Gold.b, 0f), false);
        bar.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(8f, height));
        if (!string.IsNullOrEmpty(tag))
        {
            var t = KWTheme.Caps("Tag", b.transform, tag, 14, KWTheme.TextDim, TextAlignmentOptions.MidlineRight);
            t.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(130f, 30f));
        }
        var pop = b.GetComponent<SelectPop>();
        pop.fill = new Color(0.04f, 0.05f, 0.1f, name == "Quit" ? 0f : 0.55f);
        pop.fillOn = Color.white;
        pop.accent = KWTheme.OnAccent;      // label goes dark on the white plate
        pop.bar = bar; pop.scale = 1.03f;
        b.GetComponent<Image>().color = pop.fill;
        var nav = b.navigation; nav.mode = Navigation.Mode.Vertical; b.navigation = nav;
        mainItems.Add(b);
        return b;
    }

    /// SOLO RACE / SPLIT-SCREEN: the race setup card slides in next to the list (circuit, laps, racers,
    /// CPU, qualifying, weather, mode) and RACE! starts it (split-screen: PICK PLAYERS → join lobby).
    void OpenRaceSetup(int which)
    {
        raceSetup = which;
        var ev = mainPanel.transform.Find("EventCard") as RectTransform;
        if (ev == null) return;
        bool wasOpen = ev.gameObject.activeSelf;
        ev.gameObject.SetActive(true);
        setupTitle.text = which == 2 ? "SPLIT-SCREEN  -  RACE SETUP" : "SOLO RACE  -  RACE SETUP";
        raceButtonLabel.text = which == 2 ? "PICK PLAYERS" : "RACE!";
        if (!wasOpen)
        {
            ev.DOKill();
            ev.anchoredPosition = new Vector2(520f, -214f);
            ev.DOAnchorPos(new Vector2(580f, -214f), 0.28f).SetEase(Ease.OutCubic).SetUpdate(true);
            var cg = ev.GetComponent<CanvasGroup>();
            if (cg == null) cg = ev.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f; cg.DOFade(1f, 0.22f).SetUpdate(true);
        }
        for (int i = 0; i < mainItems.Count; i++)
        {
            var pop = mainItems[i].GetComponent<SelectPop>();
            bool on = mainItems[i].name == (which == 2 ? "Split" : "Solo");
            pop.fill = on ? new Color(KWTheme.Gold.r, KWTheme.Gold.g, KWTheme.Gold.b, 0.9f) : new Color(0.04f, 0.05f, 0.1f, mainItems[i].name == "Quit" ? 0f : 0.55f);
        }
        RefreshSettingsLabels();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(raceButton.gameObject);
    }

    void CloseRaceSetup()
    {
        if (raceSetup == 0) return;
        string back = raceSetup == 2 ? "Split" : "Solo";
        raceSetup = 0;
        var ev = mainPanel != null ? mainPanel.transform.Find("EventCard") : null;
        if (ev != null) ev.gameObject.SetActive(false);
        foreach (var b in mainItems) b.GetComponent<SelectPop>().fill = new Color(0.04f, 0.05f, 0.1f, b.name == "Quit" ? 0f : 0.55f);
        var item = mainMenuBox != null ? mainMenuBox.Find(back) : null;
        if (item != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(item.gameObject);
    }

    void SyncRaceSetupRows()
    {
        if (setupLaps == null) return;
        setupLaps.text = $"{Laps} LAPS";
        setupRacers.text = $"{TotalRacers} KARTS";
        setupDiff.text = Difficulty.ToString().ToUpper();
        setupQuali.text = QualifyingSession.Enabled ? "<color=#00E676>ON</color>" : "OFF";
        setupWeather.text = Weather.SettingLabel;
    }

    static void Scrim(Transform parent, float width)
    {
        var s = UIFactory.Panel("Scrim", parent, Color.white, false);
        s.sprite = KWTheme.ScrimSprite; s.type = Image.Type.Simple;
        s.rectTransform.anchorMin = new Vector2(0f, 0f); s.rectTransform.anchorMax = new Vector2(0f, 1f); s.rectTransform.pivot = new Vector2(0f, 0.5f);
        s.rectTransform.sizeDelta = new Vector2(width, 0f); s.rectTransform.anchoredPosition = Vector2.zero;
        s.transform.SetAsFirstSibling();
    }

    /// Figma "ModeCard": accent bar + icon block with badge + title / subtitle.
    Button ModeCard(Transform parent, string name, string badgeText, string title, string subtitle, Color accent, System.Action onClick)
    {
        var b = UIFactory.Button(name, parent, title, onClick, 44);   // names kept for tests (SoakTest presses "Solo")
        MenuUI.Fixed(b, 102);
        var img = b.GetComponent<Image>();
        var label = b.transform.Find("Label").GetComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.BottomLeft;
        label.rectTransform.Stretch(0f); label.rectTransform.offsetMin = new Vector2(148f, 44f); label.rectTransform.offsetMax = new Vector2(-16f, -6f);
        var icon = UIFactory.Panel("Icon", b.transform, new Color(accent.r, accent.g, accent.b, 0.16f), false);
        icon.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(116f, 98f));
        var bt = UIFactory.Text("Badge", icon.transform, badgeText, 44, accent);
        bt.rectTransform.Stretch(0f);
        var sub = KWTheme.BodyText("Subtitle", b.transform, subtitle, 17, KWTheme.TextDim, TextAlignmentOptions.TopLeft);
        sub.rectTransform.Stretch(0f); sub.rectTransform.offsetMin = new Vector2(148f, 10f); sub.rectTransform.offsetMax = new Vector2(-16f, -60f);
        var bar = UIFactory.Panel("AccentBar", b.transform, new Color(accent.r, accent.g, accent.b, 0f), false);
        bar.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(8f, 102f));
        var pop = b.GetComponent<SelectPop>();
        pop.bar = bar; pop.accent = accent; pop.tintLabel = false; pop.scale = 1.03f;
        img.color = pop.fill;
        return b;
    }

    void SetGameMode(TeamMode m)
    {
        Teams.Mode = Teams.Sanitize((int)m);
        PlayerPrefs.SetInt("kw_teams", (int)Teams.Mode);
        RefreshSettingsLabels();
    }

    void RefreshModeTabs()
    {
        for (int i = 0; i < modeTabs.Count; i++)
        {
            bool on = (i == 0) == (Teams.Mode == TeamMode.Off);
            var pop = modeTabs[i].GetComponent<SelectPop>();
            Color fill = on ? KWTheme.Gold : new Color(KWTheme.Glass.r, KWTheme.Glass.g, KWTheme.Glass.b, 0.85f);
            if (pop != null) { pop.fill = fill; pop.fillOn = on ? Color.Lerp(KWTheme.Gold, Color.white, 0.25f) : KWTheme.Selected; }
            modeTabs[i].GetComponent<Image>().color = fill;
            var l = modeTabs[i].transform.Find("Label").GetComponent<TextMeshProUGUI>();
            l.color = on ? KWTheme.OnAccent : KWTheme.TextDim;
        }
    }

    void RefreshMainCards()
    {
        RefreshModeTabs();
        if (eventName == null) return;
        int track = TrackIndex < 0 ? GrandPrix.TrackForRace(0) : TrackIndex;
        eventCaption.text = TrackIndex < 0 ? $"GRAND PRIX  -  {GrandPrix.Races} RACES" : "SINGLE RACE";
        eventName.text = TrackIndex < 0 ? "GRAND PRIX CUP" : TrackSelector.NameOf(TrackIndex).ToUpper();
        var circuit = TrackSelector.Track(track);
        var path = circuit == null ? AIWaypointPath.Get() : null;
        var line = circuit != null ? circuit.PreviewPoints() : null;
        float km = circuit != null ? circuit.PreviewLength / 1000f : path != null ? path.TotalLength / 1000f : 0f;
        SyncRaceSetupRows();
        if (eventMap != null)
        {
            var map = line != null ? TrackThumb.For(line, track) : path != null ? TrackThumb.For(path, track) : null;
            eventMap.sprite = map; eventMap.enabled = map != null;
        }
        eventInfo.text = TrackIndex < 0
            ? $"{GrandPrix.Races} circuits drawn at random from {TrackSelector.GeneratedCount}  -  a new cup every time"
            : $"{km:0.0} km  -  {Laps} laps  -  {km * Laps:0} km race";
        var r = CharacterRoster.Get(PlayerProfile.Character);
        Color col = KartIdentity.PlayerColors[Mathf.Abs(PlayerProfile.ColorIndex) % KartIdentity.PlayerColors.Length];
        if (badgeName != null)
        {
            badgeName.text = PlayerProfile.Name.ToUpper();
            badgeInfo.text = $"{(r != null ? r.name.ToUpper() : "KART")}  -  {KartLook.GetBody(PlayerProfile.Body).name}  -  {KartLook.GetWheels(PlayerProfile.Wheels).name} WHEELS"
                           + (Teams.HasRoles ? $"  -  {TeamValue(PlayerProfile.Team)}" : "");
            badgeStripe.color = Teams.HasRoles ? Teams.ColorOf(PlayerProfile.Team) : col;
            var ring = badgeTyreRing.transform.Find("Ring").GetComponent<Image>();
            ring.color = KWTheme.TyreColor(PlayerProfile.Tyre);
            badgeTyreLetter.text = Tyres.Get(PlayerProfile.Tyre).letter.ToString();
        }
    }

    // ════════════════════════════════════════════════════════════
    //  02 GARAGE
    // ════════════════════════════════════════════════════════════
    // Garage (Oct 30): mockup "Preview_Garage_Taller_Con_HUD_Seleccion" — title banner, KART SETUP card
    // on the left, KART PERFORMANCE on the right, kart strip with 3D thumbnails at the bottom, and the
    // Blender workshop (GarageStage) in the middle with the kart + PEAK pilot on the turntable.
    readonly List<Button> kartCards = new List<Button>();
    RectTransform kartStripContent;
    TextMeshProUGUI perfPilot;
    bool garageThumbs;
    float garageOpenedAt;

    void BuildGarage()
    {
        garagePanel = UIFactory.Rect("Garage", canvas.transform).Stretch().gameObject;

        // Title banner (top left)
        var banner = KWTheme.Card("Banner", garagePanel.transform, new Color(0.04f, 0.05f, 0.1f, 0.92f), KWTheme.Gold);
        banner.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -26f), new Vector2(820f, 84f));
        var bannerBar = UIFactory.Panel("Bar", banner.transform, KWTheme.Gold, false);
        bannerBar.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(820f, 6f));
        var bt = KWTheme.Title("Title", banner.transform, "GARAGE  -  PICK YOUR DRIVER & KART", 46, Color.white);
        bt.alignment = TextAlignmentOptions.MidlineLeft; bt.rectTransform.Stretch(0f); bt.rectTransform.offsetMin = new Vector2(30f, 4f);
        bt.enableAutoSizing = true; bt.fontSizeMin = 24; bt.fontSizeMax = 46;

        // READY (top right)
        var ready = UIFactory.Button("Ready", garagePanel.transform, "READY", BackFromSubScreen, 34);
        ((RectTransform)ready.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -30f), new Vector2(300f, 76f));
        var rpop = ready.GetComponent<SelectPop>(); rpop.fill = KWTheme.Gold; rpop.fillOn = KWTheme.GoldDeep; rpop.tintLabel = false; rpop.accent = Color.white;
        ready.GetComponent<Image>().color = KWTheme.Gold;
        var rl = ready.transform.Find("Label").GetComponent<TextMeshProUGUI>(); rl.color = KWTheme.OnAccent; rl.font = KWTheme.Display;

        // ── KART SETUP (left) ──
        var panel = KWTheme.Card("Customiser", garagePanel.transform, new Color(0.05f, 0.06f, 0.12f, 0.9f));
        panel.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -128f), new Vector2(560f, 692f));
        var topBar = UIFactory.Panel("TopBar", panel.transform, KWTheme.Cyan, false);
        topBar.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(560f, 5f));
        topBar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        UIFactory.VerticalLayout(panel.gameObject, 7, new RectOffset(24, 24, 18, 18));
        MenuUI.Fixed(KWTheme.Caps("Head", panel.transform, "KART SETUP", 26, KWTheme.Gold), 34);

        var dh = KWTheme.Caps("DriverHead", panel.transform, "DRIVER  <color=#A7AEC6><size=70%>Q / E  -  X / Y</size></color>", 17, Color.white);
        MenuUI.Fixed(dh, 22);
        var grid = UIFactory.Rect("Drivers", panel.transform); MenuUI.Fixed(grid, 178);
        var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
        gl.cellSize = new Vector2(96f, 86f); gl.spacing = new Vector2(6f, 6f); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 5;
        driverChips.Clear();
        for (int i = 0; i < CharacterRoster.Count; i++)
        {
            int idx = i;
            var r = CharacterRoster.Get(i);
            var chip = UIFactory.Button("Driver " + r.name, grid, r.name.ToUpper(), () => PickDriver(idx), 13);
            var lab = chip.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            lab.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(94f, 20f));
            lab.enableAutoSizing = true; lab.fontSizeMin = 9; lab.fontSizeMax = 13;
            var ring = UIFactory.Panel("Avatar", chip.transform, r.defaultColor, false); ring.sprite = KWTheme.Circle;
            ring.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -5f), new Vector2(60f, 60f));
            var face = UIFactory.Panel("Face", ring.transform, Color.white, false);
            face.rectTransform.Stretch(3f); face.preserveAspect = true;
            face.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            face.sprite = KWTheme.Circle;
            var faceImg = UIFactory.Panel("Shot", face.transform, Color.white, false);
            faceImg.rectTransform.Stretch(0f); faceImg.preserveAspect = true; faceImg.enabled = false;
            driverChips.Add(chip);
        }

        bodyLabel = GarageRow(panel.transform, "CHASSIS", CycleBody);
        wheelsLabel = GarageRow(panel.transform, "WHEELS", CycleWheels);
        aeroLabel = GarageRow(panel.transform, "AERO", CycleAero);
        garageTeamLabel = GarageRow(panel.transform, "CONSTRUCTOR", CycleMyTeam);

        // Paint swatches
        var paintRow = UIFactory.Rect("Paint", panel.transform); MenuUI.Fixed(paintRow, 40);
        var ph = paintRow.gameObject.AddComponent<HorizontalLayoutGroup>(); ph.spacing = 9; ph.childAlignment = TextAnchor.MiddleLeft; ph.childControlWidth = ph.childControlHeight = true; ph.childForceExpandWidth = ph.childForceExpandHeight = false;
        var pl = KWTheme.Caps("L", paintRow, "PAINT", 16, KWTheme.TextDim); pl.gameObject.AddComponent<LayoutElement>().preferredWidth = 120;
        swatchRings.Clear();
        for (int i = 0; i < KartIdentity.PlayerColors.Length; i++)
        {
            int idx = i;
            var sw = UIFactory.Button("Swatch" + i, paintRow, "", () => PickColor(idx), 10);
            var le = sw.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = le.preferredHeight = le.minWidth = le.minHeight = 32;
            var si = sw.GetComponent<Image>(); si.sprite = KWTheme.Circle; si.type = Image.Type.Simple;
            var pop = sw.GetComponent<SelectPop>(); pop.fill = pop.fillOn = KartIdentity.PlayerColors[i]; pop.scale = 1.15f; si.color = pop.fill;
            var rimT = sw.transform.Find("Rim"); if (rimT != null) rimT.gameObject.SetActive(false);
            var ring = UIFactory.Panel("Ring", sw.transform, Color.white, false); ring.sprite = KWTheme.Ring; ring.rectTransform.Stretch(-5f);
            swatchRings.Add(ring);
        }

        // Starting tyre pills
        MenuUI.Fixed(KWTheme.Caps("TyreHead", panel.transform, "START TYRE", 16, KWTheme.TextDim), 20);
        var tyreRow = UIFactory.Rect("Tyres", panel.transform); MenuUI.Fixed(tyreRow, 54);
        var th = tyreRow.gameObject.AddComponent<HorizontalLayoutGroup>(); th.spacing = 8; th.childAlignment = TextAnchor.MiddleLeft; th.childControlWidth = th.childControlHeight = true; th.childForceExpandWidth = true; th.childForceExpandHeight = true;
        tyrePills.Clear();
        for (int i = 0; i < 3; i++)
        {
            var c = (TyreCompound)i;
            var pill = UIFactory.Button("Tyre " + c, tyreRow, "", () => PickTyre(c), 18);
            var ring = KWTheme.TyreRing(pill.transform, c, 36);
            ring.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(36f, 36f));
            var nm = UIFactory.Text("Name", pill.transform, Tyres.Get(c).name.ToUpper(), 16, Color.white, TextAlignmentOptions.BottomLeft);
            nm.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(52f, -2f), new Vector2(110f, 24f));
            var lp = KWTheme.BodyText("Laps", pill.transform, "", 12, KWTheme.TextDim, TextAlignmentOptions.TopLeft);
            lp.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(52f, 0f), new Vector2(110f, 18f));
            lp.name = "Laps";
            tyrePills.Add(pill.GetComponent<Image>());
        }
        tyreInfoLabel = null;

        // Name
        var nameRow = UIFactory.Rect("NameRow", panel.transform); MenuUI.Fixed(nameRow, 46);
        var nh = nameRow.gameObject.AddComponent<HorizontalLayoutGroup>(); nh.spacing = 10; nh.childAlignment = TextAnchor.MiddleLeft; nh.childControlWidth = nh.childControlHeight = true; nh.childForceExpandWidth = false; nh.childForceExpandHeight = true;
        var nl = KWTheme.Caps("L", nameRow, "NAME", 16, KWTheme.TextDim); nl.gameObject.AddComponent<LayoutElement>().preferredWidth = 120;
        profileName = UIFactory.InputField("PlayerName", nameRow, "Your name", PlayerProfile.Name);
        profileName.gameObject.AddComponent<LayoutElement>().preferredWidth = 380;
        profileName.characterLimit = 14;
        profileName.onEndEdit.AddListener(v => { PlayerProfile.Name = v; PlayerName = PlayerProfile.Name; if (nameField != null) nameField.text = PlayerProfile.Name; RefreshMainCards(); });

        // ── KART PERFORMANCE (right) ──
        var perf = KWTheme.Card("Performance", garagePanel.transform, new Color(0.05f, 0.06f, 0.12f, 0.9f));
        perf.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -128f), new Vector2(520f, 430f));
        var pbar = UIFactory.Panel("TopBar", perf.transform, KWTheme.Gold, false);
        pbar.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(520f, 5f));
        var ptitle = KWTheme.Caps("Title", perf.transform, "KART PERFORMANCE", 28, Color.white, TextAlignmentOptions.TopLeft);
        ptitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -20f), new Vector2(470f, 40f));
        perfArchetype = KWTheme.Caps("Archetype", perf.transform, "", 15, KWTheme.Gold, TextAlignmentOptions.TopLeft);
        perfArchetype.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -60f), new Vector2(470f, 24f));
        perfPilot = KWTheme.Caps("Pilot", perf.transform, "", 15, KWTheme.TextDim, TextAlignmentOptions.TopLeft);
        perfPilot.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -86f), new Vector2(470f, 24f));
        string[] statNames = { "SPEED", "ACCEL", "HANDLING", "WEIGHT", "OFF-ROAD" };
        for (int s = 0; s < 5; s++)
        {
            float y = -146f - s * 56f;
            var l = KWTheme.Caps("S" + s, perf.transform, statNames[s], 15, KWTheme.TextDim, TextAlignmentOptions.MidlineLeft);
            l.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(26f, y), new Vector2(130f, 30f));
            for (int i = 0; i < 10; i++)
            {
                var seg = UIFactory.Panel("Seg" + i, perf.transform, KWTheme.Raised, false);
                seg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(160f + i * 28f, y), new Vector2(24f, 16f));
                statSegs[s, i] = seg;
            }
            statDelta[s] = UIFactory.Text("D" + s, perf.transform, "", 22, KWTheme.Up, TextAlignmentOptions.MidlineLeft);
            statDelta[s].rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(448f, y), new Vector2(60f, 30f));
        }

        // ── turntable hint (centre) ──
        var hint = KWTheme.Card("StageHint", garagePanel.transform, new Color(0.04f, 0.05f, 0.1f, 0.85f), KWTheme.Gold);
        hint.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 262f), new Vector2(560f, 46f));
        var hh = hint.gameObject.AddComponent<HorizontalLayoutGroup>(); hh.spacing = 26; hh.childAlignment = TextAnchor.MiddleCenter; hh.childControlWidth = hh.childControlHeight = true; hh.childForceExpandWidth = hh.childForceExpandHeight = false;
        hh.padding = new RectOffset(10, 10, 5, 5);
        KWTheme.Prompt(hint.transform, KWTheme.Act.Rotate, "ROTATE 360", 34);
        KWTheme.Prompt(hint.transform, KWTheme.Act.Rev, "TEST ENGINE", 34);

        // ── KART strip (bottom) ──
        var strip = KWTheme.Card("KartStrip", garagePanel.transform, new Color(0.05f, 0.06f, 0.12f, 0.92f));
        strip.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(1800f, 228f));
        var sbar = UIFactory.Panel("TopBar", strip.transform, KWTheme.Soft, false);
        sbar.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(1800f, 5f));
        var sh = KWTheme.Caps("Head", strip.transform, "PICK YOUR KART  <color=#A7AEC6><size=75%>LB / RB  -  Z / C  -  CLICK</size></color>", 18, KWTheme.Gold, TextAlignmentOptions.TopLeft);
        sh.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -14f), new Vector2(1100f, 28f));
        var view = UIFactory.Rect("View", strip.transform).Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 12f), new Vector2(1764f, 172f));
        view.gameObject.AddComponent<RectMask2D>();
        kartStripContent = UIFactory.Rect("Content", view).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(10f, 166f));
        kartCards.Clear();
        for (int i = 0; i < KartLook.Bodies.Length; i++)
        {
            int idx = i;
            var b = KartLook.GetBody(i);
            var card = UIFactory.Button("Kart " + i, kartStripContent, "", () => PickBody(idx), 14);
            ((RectTransform)card.transform).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f + i * 172f, 0f), new Vector2(162f, 160f));
            var shot = UIFactory.Panel("Shot", card.transform, Color.white, false);
            shot.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(150f, 94f));
            shot.preserveAspect = true; shot.enabled = false;
            var nm = KWTheme.Caps("Name", card.transform, b.name, 14, Color.white, TextAlignmentOptions.Center);
            nm.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(154f, 24f));
            nm.enableAutoSizing = true; nm.fontSizeMin = 9; nm.fontSizeMax = 14;
            var ar = KWTheme.BodyText("Arch", card.transform, b.archetype.ToUpper(), 11, KWTheme.TextDim, TextAlignmentOptions.Center);
            ar.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(154f, 18f));
            card.GetComponent<SelectPop>().scale = 1.06f;
            kartCards.Add(card);
        }
        kartStripContent.sizeDelta = new Vector2(12f + KartLook.Bodies.Length * 172f, 166f);
    }

    /// Compact "TITLE   <  value  >" row for the 560 px setup card (MenuUI.OptionRow needs ~640 px).
    TextMeshProUGUI GarageRow(Transform parent, string title, System.Action<int> change)
    {
        var btn = UIFactory.Button(title, parent, "", () => change(1), 18);
        MenuUI.Fixed(btn, 46);
        var label = btn.transform.Find("Label").GetComponent<TextMeshProUGUI>();
        label.text = title; label.fontSize = 15; label.color = KWTheme.TextDim; label.font = KWTheme.UI;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(150f, 40f));
        var value = UIFactory.Text("Value", btn.transform, "", 21, KWTheme.Gold, TextAlignmentOptions.Center);
        value.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-50f, 0f), new Vector2(250f, 40f));
        value.enableAutoSizing = true; value.fontSizeMin = 12; value.fontSizeMax = 21; value.font = KWTheme.UI;
        foreach (int dir in new[] { -1, 1 })
        {
            int d = dir;
            var arrow = UIFactory.Button(dir < 0 ? "Prev" : "Next", btn.transform, dir < 0 ? "<" : ">", () => change(d), 22);
            ((RectTransform)arrow.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(dir < 0 ? -306f : -8f, 0f), new Vector2(38f, 34f));
            var an = arrow.navigation; an.mode = Navigation.Mode.None; arrow.navigation = an;
            arrow.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);
        }
        var nav = btn.navigation; nav.mode = Navigation.Mode.Vertical; btn.navigation = nav;
        var pop = btn.GetComponent<SelectPop>(); pop.tintLabel = false; pop.scale = 1.02f;
        var input = btn.gameObject.AddComponent<OptionRowInput>();
        input.change = change; input.title = title;
        return value;
    }

    static void Section(Transform parent, string title)
    {
        var t = KWTheme.Caps("Section " + title, parent, title, 16, KWTheme.TextDim);
        MenuUI.Fixed(t, 24);
    }

    void ShowGarage()
    {
        RememberMainFocus("Garage");
        HideAllPanels();
        InMenu = true;
        garageMode = true;
        garageYaw = 0f; garageIdle = 0f; garageOpenedAt = Time.unscaledTime;
        garagePanel.SetActive(true);
        lastStats = null;
        var stage = GarageStage.Get();
        stage.Show();
        RefreshGarageStage();
        FillGarageThumbs();
        RefreshRacerLabels();
        var panel = garagePanel.transform.Find("Customiser");
        MenuUI.AnimateIn(panel);
        var perf = garagePanel.transform.Find("Performance") as RectTransform;
        if (perf != null) { perf.DOKill(); perf.anchoredPosition = new Vector2(560f, -128f); perf.DOAnchorPos(new Vector2(-60f, -128f), 0.35f).SetEase(Ease.OutBack).SetUpdate(true); }
        var strip = garagePanel.transform.Find("KartStrip") as RectTransform;
        if (strip != null) { strip.DOKill(); strip.anchoredPosition = new Vector2(0f, -260f); strip.DOAnchorPos(new Vector2(0f, 20f), 0.4f).SetEase(Ease.OutCubic).SetUpdate(true); }
        ScrollKartStrip(false);
        int chip = Mathf.Clamp(PlayerProfile.Character, 0, driverChips.Count - 1);
        if (driverChips.Count > 0 && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(driverChips[chip].gameObject);
    }

    /// Kart + pilot on the workshop turntable follow the current choices.
    void RefreshGarageStage()
    {
        if (!GarageStage.Shown) return;
        var kart = PreviewKart();
        var stage = GarageStage.Get();
        stage.SetKart(kart);
        float s = kart != null && kart.kartModel != null ? kart.kartModel.lossyScale.x : 1f;
        stage.SetPilot(PlayerProfile.Character, 0.87f * s);
    }

    /// Kart and pilot pictures for the cards (rendered once, the first time the garage opens).
    void FillGarageThumbs()
    {
        if (garageThumbs) return;
        garageThumbs = true;
        for (int i = 0; i < kartCards.Count; i++)
        {
            var b = KartLook.GetBody(i);
            var sp = b.model != null ? GarageStage.Thumbnail(b.model) : null;
            var img = kartCards[i].transform.Find("Shot").GetComponent<Image>();
            if (sp != null) { img.sprite = sp; img.enabled = true; }
        }
        for (int i = 0; i < driverChips.Count; i++)
        {
            var sp = GarageStage.Thumbnail("pilot:" + i, 128, 128);
            var img = driverChips[i].transform.Find("Avatar/Face/Shot").GetComponent<Image>();
            if (sp != null) { img.sprite = sp; img.enabled = true; }
        }
    }

    void ScrollKartStrip(bool animate)
    {
        if (kartStripContent == null) return;
        float viewW = 1764f, card = 172f;
        float target = -(PlayerProfile.Body * card + card * 0.5f - viewW * 0.5f);
        target = Mathf.Clamp(target, Mathf.Min(0f, viewW - kartStripContent.sizeDelta.x), 0f);
        kartStripContent.DOKill();
        if (animate) kartStripContent.DOAnchorPosX(target, 0.3f).SetEase(Ease.OutCubic).SetUpdate(true);
        else kartStripContent.anchoredPosition = new Vector2(target, 0f);
    }

    void PickDriver(int i) { PlayerProfile.Character = i; RefreshRacerLabels(); PreviewOnPlayerKart(PlayerProfile.Character, PlayerProfile.ColorIndex); }
    void PickColor(int i) { PlayerProfile.ColorIndex = i; RefreshRacerLabels(); PreviewOnPlayerKart(PlayerProfile.Character, PlayerProfile.ColorIndex); }
    void PickTyre(TyreCompound c) { PlayerProfile.Tyre = c; RefreshSettingsLabels(); RefreshRacerLabels(); }
    void PickBody(int i) { PlayerProfile.Body = i; RefreshRacerLabels(); PreviewOnPlayerKart(PlayerProfile.Character, PlayerProfile.ColorIndex); ScrollKartStrip(true); }

    void CycleAero(int d)
    {
        int n = KartLook.AeroParts.Length;
        PlayerProfile.Aero = ((PlayerProfile.Aero + d) % n + n) % n;
        RefreshRacerLabels();
        PreviewOnPlayerKart(PlayerProfile.Character, PlayerProfile.ColorIndex);
    }

    /// Garage widgets: selection marks, part names, animated stat bars with +/- deltas.
    void RefreshGarage()
    {
        if (garagePanel == null) return;
        for (int i = 0; i < driverChips.Count; i++)
        {
            var pop = driverChips[i].GetComponent<SelectPop>();
            bool on = i == PlayerProfile.Character;
            pop.fill = on ? new Color(KWTheme.Selected.r, KWTheme.Selected.g, KWTheme.Selected.b, 0.95f) : new Color(KWTheme.Raised.r, KWTheme.Raised.g, KWTheme.Raised.b, 0.9f);
            var rim = driverChips[i].transform.Find("Rim"); if (rim != null && on) rim.GetComponent<Image>().color = KWTheme.Gold;
        }
        for (int i = 0; i < kartCards.Count; i++)
        {
            var pop = kartCards[i].GetComponent<SelectPop>();
            bool on = i == PlayerProfile.Body;
            pop.fill = on ? new Color(0.22f, 0.18f, 0.08f, 0.97f) : new Color(KWTheme.Raised.r, KWTheme.Raised.g, KWTheme.Raised.b, 0.92f);
            pop.fillOn = on ? new Color(0.3f, 0.24f, 0.08f, 1f) : KWTheme.Selected;
            var rim = kartCards[i].transform.Find("Rim"); if (rim != null && on) rim.GetComponent<Image>().color = KWTheme.Gold;
        }
        for (int i = 0; i < swatchRings.Count; i++) swatchRings[i].enabled = i == PlayerProfile.ColorIndex;
        for (int i = 0; i < tyrePills.Count; i++)
        {
            var c = (TyreCompound)i;
            var pop = tyrePills[i].GetComponent<SelectPop>();
            bool on = c == PlayerProfile.Tyre;
            pop.fill = on ? new Color(KWTheme.Selected.r, KWTheme.Selected.g, KWTheme.Selected.b, 0.95f) : UIFactory.ButtonColor;
            pop.accent = KWTheme.TyreColor(c);
            var rim = tyrePills[i].transform.Find("Rim"); if (rim != null) rim.GetComponent<Image>().color = on ? KWTheme.TyreColor(c) : KWTheme.Rim;
            var laps = tyrePills[i].transform.Find("Laps"); if (laps != null) laps.GetComponent<TextMeshProUGUI>().text = $"~{1f / Tyres.Get(c).wearPerLap:0} laps";
        }
        var body = KartLook.GetBody(PlayerProfile.Body);
        if (bodyLabel != null) bodyLabel.text = body.name;
        if (wheelsLabel != null) wheelsLabel.text = KartLook.GetWheels(PlayerProfile.Wheels).name;
        if (aeroLabel != null) aeroLabel.text = KartLook.GetAero(PlayerProfile.Aero).name;
        if (perfArchetype != null) perfArchetype.text = $"{body.name}  -  {body.archetype.ToUpper()}";
        var pilotR = CharacterRoster.Get(PlayerProfile.Character);
        if (perfPilot != null && pilotR != null) perfPilot.text = $"DRIVER  <color=#{KWTheme.HexOf(pilotR.defaultColor)}>{pilotR.name.ToUpper()}</color>  -  {pilotR.archetype.ToUpper()}";

        KartLook.Stats(PlayerProfile.Character, PlayerProfile.Body, PlayerProfile.Wheels, PlayerProfile.Aero, out int sp, out int ac, out int ha, out int we, out int off);
        int[] now = { sp, ac, ha, we, off };
        int[] max = { 6, 6, 6, 6, 4 };
        for (int s = 0; s < 5; s++)
        {
            int fill = Mathf.RoundToInt(now[s] * 10f / max[s]);
            int before = lastStats != null ? Mathf.RoundToInt(lastStats[s] * 10f / max[s]) : fill;
            int d = lastStats != null ? now[s] - lastStats[s] : 0;
            for (int i = 0; i < 10; i++)
            {
                Color c = KWTheme.Raised;
                if (i < fill) c = d > 0 && i >= before ? KWTheme.Up : KWTheme.Gold;
                else if (d < 0 && i < before) c = new Color(KWTheme.Down.r, KWTheme.Down.g, KWTheme.Down.b, 0.75f);
                var seg = statSegs[s, i];
                if (seg == null) continue;
                seg.DOKill();
                if (lastStats == null) seg.color = c;
                else seg.DOColor(c, 0.18f).SetDelay(i * 0.02f).SetUpdate(true);
            }
            if (statDelta[s] != null)
            {
                statDelta[s].text = d > 0 ? $"+{d}" : d < 0 ? d.ToString() : "";
                statDelta[s].color = d > 0 ? KWTheme.Up : KWTheme.Down;
                if (d != 0) { statDelta[s].transform.DOKill(true); statDelta[s].transform.DOPunchScale(Vector3.one * 0.4f, 0.25f, 6).SetUpdate(true); }
            }
        }
        lastStats = now;
    }

    /// Garage: right stick / mouse drag turns the platter, RT / Space revs, LB/RB (Z/C) kart, X/Y (Q/E) driver.
    void UpdateGarageInput()
    {
        if (garagePanel == null || !garagePanel.activeSelf) return;
        float spin = 0f; bool rev = false;
        int drivers = Mathf.Max(1, CharacterRoster.Count), bodies = KartLook.Bodies.Length;
        var g = Gamepad.current;
        // Y opened the garage (not "next driver"); unfocused window = phantom pad input (see the online lobby)
        bool fresh = Time.unscaledTime - garageOpenedAt < 0.5f || (!Application.isFocused && !MenuAudit);
        if (fresh) { GarageStage.Get().Spin(0f, true); return; }
        if (g != null && !fresh)
        {
            spin += g.rightStick.ReadValue().x * 160f;
            rev |= g.rightTrigger.wasPressedThisFrame;
            if (g.leftShoulder.wasPressedThisFrame) PickBody(Step(PlayerProfile.Body, -1, bodies));
            if (g.rightShoulder.wasPressedThisFrame) PickBody(Step(PlayerProfile.Body, 1, bodies));
            if (g.buttonWest.wasPressedThisFrame) PickDriver(Step(PlayerProfile.Character, -1, drivers));
            if (g.buttonNorth.wasPressedThisFrame) PickDriver(Step(PlayerProfile.Character, 1, drivers));
        }
        var m = Mouse.current;
        if (m != null && m.rightButton.isPressed) spin += m.delta.ReadValue().x * 12f;
        var kb = Keyboard.current;
        bool typing = profileName != null && profileName.isFocused;
        if (kb != null && !typing)
        {
            rev |= kb.spaceKey.wasPressedThisFrame;
            if (kb.qKey.wasPressedThisFrame) PickDriver(Step(PlayerProfile.Character, -1, drivers));
            if (kb.eKey.wasPressedThisFrame) PickDriver(Step(PlayerProfile.Character, 1, drivers));
            if (kb.zKey.wasPressedThisFrame) PickBody(Step(PlayerProfile.Body, -1, bodies));
            if (kb.cKey.wasPressedThisFrame) PickBody(Step(PlayerProfile.Body, 1, bodies));
        }
        if (Mathf.Abs(spin) > 1f) { garageYaw += spin * Time.unscaledDeltaTime; garageIdle = 0f; }
        else garageIdle += Time.unscaledDeltaTime;
        GarageStage.Get().Spin(-spin, garageIdle > 2f);
        if (rev)
        {
            var kart = PreviewKart();
            if (kart != null) kart.PreviewRev();
            GarageStage.Get().Rev();
            Sfx.Play("BoostPad", 0.6f);
        }
        bool back = (kb != null && kb.escapeKey.wasPressedThisFrame && !typing);
        if (g != null && g.buttonEast.wasPressedThisFrame) back = true;
        if (back) BackFromSubScreen();
    }

    // ════════════════════════════════════════════════════════════
    //  03 RACE SETTINGS
    // ════════════════════════════════════════════════════════════
    void BuildSettingsScreen()
    {
        settingsPanel = MakeScreen("Settings", out var setBox, 1240f, 1030f);
        var header = UIFactory.Rect("Header", setBox); MenuUI.Fixed(header, 84);
        var title = KWTheme.Title("Title", header, "RACE SETTINGS", 68, KWTheme.Gold);
        title.alignment = TextAlignmentOptions.MidlineLeft; title.rectTransform.Stretch(0f);
        var note = KWTheme.Caps("Note", header, "ONLINE: THE HOST DECIDES FOR EVERYONE", 16, KWTheme.TextDim, TextAlignmentOptions.MidlineRight);
        note.rectTransform.Stretch(0f);

        var bodyRow = UIFactory.Rect("Body", setBox); MenuUI.Fixed(bodyRow, 800);
        var bh = bodyRow.gameObject.AddComponent<HorizontalLayoutGroup>(); bh.spacing = 32; bh.childControlWidth = bh.childControlHeight = true; bh.childForceExpandWidth = false; bh.childForceExpandHeight = true;
        var rows = UIFactory.Rect("Rows", bodyRow);
        rows.gameObject.AddComponent<LayoutElement>().preferredWidth = 620;
        UIFactory.VerticalLayout(rows.gameObject, 2);
        Group(rows, "EVENT");
        trackLabel  = MenuUI.OptionRow("Track", rows, "CIRCUIT", CycleTrack, () => "Single circuit, or GRAND PRIX: 5 circuits drawn at random from the 10 Colombian maps, never the same cup twice (15-12-10-8-6-5-4-3-2-1, +1 for the fastest lap). LB / RB also change it on the main menu.", 44);
        lapsLabel   = MenuUI.OptionRow("Laps", rows, "LAPS", CycleLaps, () => $"Race length. {Laps} laps is about {Mathf.RoundToInt(Laps * 1.05f)} minutes. No set lasts the whole race: hards ~half of it (one stop), softs are faster but need 2-3 stops. You decide when to box.", 44);
        qualiLabel  = MenuUI.OptionRow("Quali", rows, "QUALIFYING", CycleQuali, () => "One flying lap alone on track before every race: the fastest starts on POLE.", 44);
        weatherLabel = MenuUI.OptionRow("Weather", rows, "WEATHER", d => { Weather.Setting += d; Weather.SaveSetting(); RefreshSettingsLabels(); }, () => "RANDOM: every circuit has its own odds (rain in the jungle, snow on the peaks, dust storms in the canyon). Rain, storm and snow mean LESS GRIP. Online the host decides.", 44);
        vscLabel    = MenuUI.OptionRow("Vsc", rows, "SAFETY CAR", CycleVsc, () => $"VIRTUAL SAFETY CAR (races of {SafetyCar.MinLaps}+ laps): after a pile-up or debris everyone is limited to {SafetyCar.LimitKmh:0} km/h for ~20 s. The pit lane is faster than the track then: a CHEAP pit stop, or keep your track position?", 44);
        Group(rows, "GRID");
        racersLabel = MenuUI.OptionRow("Racers", rows, "RACERS", CycleRacers, () => $"2 to {MaxRacers} karts. Free places are CPUs. Online: up to {KartNetSession.MaxPlayers} players.", 44);
        diffLabel   = MenuUI.OptionRow("Difficulty", rows, "CPU DIFFICULTY", CycleDifficulty, () => DifficultyInfo(), 44);
        teamsLabel  = MenuUI.OptionRow("Teams", rows, "GAME MODE", CycleTeams, () => Teams.Explain(), 44);
        roleLabel   = MenuUI.OptionRow("Role", rows, "MY TEAM", CycleMyTeam, () => "CONSTRUCTORS: the team you race for. Two friends on the same team are team-mates; the LEAD driver of every team is drawn by the roulette before the race.", 44);
        Group(rows, "AUDIO & VIDEO");
        masterLabel = MenuUI.OptionRow("Master", rows, "MASTER", d => VolumeStep(GameAudio.Bus.Master, d), () => "Overall volume. Every step is the same change in loudness (decibel scale).", 44);
        musicLabel  = MenuUI.OptionRow("Music", rows, "MUSIC", CycleMusic, () => "Music volume.", 44);
        effectsLabel = MenuUI.OptionRow("Effects", rows, "EFFECTS", d => VolumeStep(GameAudio.Bus.Effects, d), () => "Items, crashes, roulette, pit crew and menu sounds.", 44);
        enginesLabel = MenuUI.OptionRow("Engines", rows, "ENGINES", d => VolumeStep(GameAudio.Bus.Engines, d), () => "Engines and tyre squeal of every kart.", 44);
        fpsLabel = MenuUI.OptionRow("Fps", rows, "FRAME RATE", d => { GameVideo.Mode += d; RefreshSettingsLabels(); }, () => "AUTO keeps every frame the same length (a steady cap that fits your screen): the smoothest race. V-SYNC follows the screen even when the game can't keep up (uneven frames on 120-180 Hz screens). UNLIMITED renders as fast as it can. Menus are always capped at 60.", 44);

        // Info card
        var info = KWTheme.Card("InfoCard", bodyRow, KWTheme.Raised);
        info.gameObject.AddComponent<LayoutElement>().preferredWidth = 492;
        settingsInfoTitle = KWTheme.Caps("Caption", info.transform, "CIRCUIT", 17, KWTheme.Gold, TextAlignmentOptions.TopLeft);
        settingsInfoTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -26f), new Vector2(430f, 26f));
        settingsInfoValue = UIFactory.Text("Value", info.transform, "", 44, Color.white, TextAlignmentOptions.TopLeft);
        settingsInfoValue.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -56f), new Vector2(430f, 60f));
        settingsInfoValue.enableAutoSizing = true; settingsInfoValue.fontSizeMin = 22; settingsInfoValue.fontSizeMax = 44;
        string[] statCaps = { "LENGTH", "RACE", "TIME" };
        for (int i = 0; i < 3; i++)
        {
            var cell = UIFactory.Panel("Stat" + i, info.transform, new Color(KWTheme.BgBase.r, KWTheme.BgBase.g, KWTheme.BgBase.b, 0.8f));
            cell.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f + i * 146f, -134f), new Vector2(136f, 74f));
            var c = KWTheme.Caps("C", cell.transform, statCaps[i], 14, KWTheme.TextDim, TextAlignmentOptions.TopLeft);
            c.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -8f), new Vector2(120f, 22f));
            settingsStatValue[i] = UIFactory.Text("V", cell.transform, "", 26, Color.white, TextAlignmentOptions.TopLeft);
            settingsStatValue[i].rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -32f), new Vector2(120f, 36f));
        }
        settingsInfo = KWTheme.BodyText("Text", info.transform, "", 19, KWTheme.TextDim);
        settingsInfo.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -230f), new Vector2(432f, 380f));
        settingsInfo.lineSpacing = 6f;

        var foot = UIFactory.Rect("Prompts", setBox); MenuUI.Fixed(foot, 40);
        var fh = foot.gameObject.AddComponent<HorizontalLayoutGroup>(); fh.spacing = 32; fh.childAlignment = TextAnchor.MiddleLeft; fh.childControlWidth = fh.childControlHeight = true; fh.childForceExpandWidth = fh.childForceExpandHeight = false;
        KWTheme.Prompt(foot, KWTheme.Act.Accept, "NEXT VALUE");
        KWTheme.Prompt(foot, KWTheme.Act.Adjust, "ADJUST");
        KWTheme.Prompt(foot, KWTheme.Act.Back, "BACK");

        OptionRowInput.OnDescribe += t => { if (settingsInfo != null) settingsInfo.text = t; RefreshSettingsLabels(); };
        OptionRowInput.OnFocusTitle += t => { if (settingsInfoTitle != null) { settingsInfoTitle.text = t; RefreshSettingsInfo(); } };
    }

    TextMeshProUGUI roleLabel, vscLabel;
    void CycleVsc(int d) { SafetyCar.Enabled = !SafetyCar.Enabled; PlayerPrefs.SetInt("kw_vsc", SafetyCar.Enabled ? 1 : 0); RefreshSettingsLabels(); }
    void CycleMyTeam(int d)
    {
        var ns = KartNetSession.Instance;
        var me = ns != null && ns.IsActive ? ns.Me : null;
        if (me != null && d != 0)
        {   // online lobby: step from the seat we really have and skip constructors already full (2 friends)
            int t = me.team % Teams.Count;
            for (int k = 0; k < Teams.Count; k++)
            {
                t = ((t + (d > 0 ? 1 : -1)) % Teams.Count + Teams.Count) % Teams.Count;
                int seats = 0; foreach (var o in ns.Players) if (o.team == t && o.id != me.id) seats++;
                if (seats < 2) break;
            }
            PlayerProfile.Team = t;
        }
        else PlayerProfile.Team = PlayerProfile.Team + d;
        RefreshSettingsLabels(); RefreshRacerLabels();
        KartNetSession.Instance?.SetMyPrefs(PlayerProfile.Team, KartNetSession.Instance.Me != null && KartNetSession.Instance.Me.ready);
    }
    static string TeamValue(int t) => $"<color=#{Teams.Hex(t)}>{Teams.NameOf(t)}</color>";

    static void Group(Transform parent, string t)
    {
        var g = KWTheme.Caps("Group " + t, parent, t, 16, KWTheme.Gold);
        MenuUI.Fixed(g, 26);
    }

    string DifficultyInfo()
    {
        switch (Difficulty)
        {
            case AIDifficulty.Easy: return "EASY: CPUs brake early, rarely drift and forgive mistakes. Good to learn the circuits.";
            case AIDifficulty.Hard: return "HARD: full racing lines (outside - apex - outside), late braking, purple drifts, they defend their position and barely ease off when ahead.";
            case AIDifficulty.Expert: return "EXPERT: alien pace. Perfect lines, latest braking, rocket starts, purple drifts every corner and no mercy when they lead. For the best drivers.";
            default: return "NORMAL: CPUs drift, use items and fight for places with a small catch-up.";
        }
    }

    /// Info card big value + circuit numbers.
    void RefreshSettingsInfo()
    {
        if (settingsInfoValue == null) return;
        string caption = settingsInfoTitle != null ? settingsInfoTitle.text : "CIRCUIT";
        switch (caption)
        {
            case "LAPS": settingsInfoValue.text = $"{Laps} LAPS"; break;
            case "QUALIFYING": settingsInfoValue.text = QualifyingSession.Enabled ? "QUALIFYING ON" : "QUALIFYING OFF"; break;
            case "SAFETY CAR": settingsInfoValue.text = SafetyCar.Enabled ? "VSC ON" : "VSC OFF"; break;
            case "RACERS": settingsInfoValue.text = $"{TotalRacers} KARTS"; break;
            case "CPU DIFFICULTY": settingsInfoValue.text = Difficulty.ToString().ToUpper(); break;
            case "GAME MODE": settingsInfoValue.text = Teams.Label(); break;
            case "MY TEAM": settingsInfoValue.text = TeamValue(PlayerProfile.Team); break;
            case "MUSIC": settingsInfoValue.text = $"MUSIC {GameAudio.Level(GameAudio.Bus.Music) * 10}%"; break;
            case "FRAME RATE": settingsInfoValue.text = GameVideo.Label; break;
            case "WEATHER": settingsInfoValue.text = Weather.SettingLabel; break;
            case "MASTER": settingsInfoValue.text = $"MASTER {GameAudio.Level(GameAudio.Bus.Master) * 10}%"; break;
            case "EFFECTS": settingsInfoValue.text = $"EFFECTS {GameAudio.Level(GameAudio.Bus.Effects) * 10}%"; break;
            case "ENGINES": settingsInfoValue.text = $"ENGINES {GameAudio.Level(GameAudio.Bus.Engines) * 10}%"; break;
            default: settingsInfoValue.text = TrackIndex < 0 ? "GRAND PRIX CUP" : TrackSelector.NameOf(TrackIndex).ToUpper(); break;
        }
        var path = AIWaypointPath.Get();
        float km = path != null ? path.TotalLength / 1000f : 0f;
        settingsStatValue[0].text = $"{km:0.0} KM";
        settingsStatValue[1].text = $"{km * Laps:0} KM";
        settingsStatValue[2].text = $"~{Mathf.RoundToInt(Laps * 1.05f)} MIN";
    }

    // ════════════════════════════════════════════════════════════
    //  04 CONTROLS MAP (+ live tester)
    // ════════════════════════════════════════════════════════════
    class Callout { public Image card, part; public TextMeshProUGUI glyph, action, sub; public System.Func<Gamepad, bool> pressed; public string[] glyphs; public Vector2 target; public bool wasOn; }
    class KeyCap { public Image img; public Key key; public bool wasOn; }
    readonly List<Callout> callouts = new List<Callout>();
    readonly List<KeyCap> keycaps = new List<KeyCap>();
    GameObject padView, keyView;
    Button tabPad, tabKeys;
    readonly List<Button> platformChips = new List<Button>();
    int platformShown = -1;          // -1 = auto (active pad)

    void BuildControlsScreen()
    {
        var dim = UIFactory.Panel("Controls", canvas.transform, new Color(KWTheme.BgBase.r, KWTheme.BgBase.g, KWTheme.BgBase.b, 0.97f), false);
        dim.rectTransform.Stretch(); dim.raycastTarget = true;
        controlsPanel = dim.gameObject;
        var root = dim.transform;
        var title = KWTheme.Title("Title", root, "CONTROLS", 68, KWTheme.Gold);
        title.alignment = TextAlignmentOptions.TopLeft;
        title.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, -40f), new Vector2(600f, 90f));

        var tabs = UIFactory.Rect("Tabs", root).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(96f, -148f), new Vector2(360f, 50f));
        UIFactory.HorizontalLayout(tabs.gameObject, 8);
        tabPad = UIFactory.Button("Gamepad", tabs, "GAMEPAD", () => ShowControlsTab(true), 22);
        tabKeys = UIFactory.Button("Keyboard", tabs, "KEYBOARD", () => ShowControlsTab(false), 22);

        var plat = UIFactory.Rect("Platform", root).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-96f, -150f), new Vector2(470f, 44f));
        UIFactory.HorizontalLayout(plat.gameObject, 8);
        platformChips.Clear();
        string[] pn = { "XBOX", "PLAYSTATION", "SWITCH" };
        for (int i = 0; i < 3; i++) { int idx = i; platformChips.Add(UIFactory.Button("P" + i, plat, pn[i], () => { platformShown = idx; RefreshControls(); }, 17)); }

        // ── Gamepad view ──
        padView = UIFactory.Rect("PadView", root).Stretch().gameObject;
        var pad = UIFactory.Rect("Controller", padView.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(640f, 420f));
        Color shell = KWTheme.Raised, inner = KWTheme.Selected, hole = KWTheme.BgBase;
        Image Part(string n, Vector2 pos, Vector2 size, Color c, bool round = false, float rot = 0f)
        {
            var p = UIFactory.Panel(n, pad, c, !round);
            if (round) p.sprite = KWTheme.Circle;
            p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            p.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot);
            return p;
        }
        var lt = Part("LT", new Vector2(-190f, 168f), new Vector2(96f, 50f), inner);
        var rt = Part("RT", new Vector2(190f, 168f), new Vector2(96f, 50f), inner);
        var lb = Part("LB", new Vector2(-190f, 138f), new Vector2(124f, 32f), inner);
        var rb = Part("RB", new Vector2(190f, 138f), new Vector2(124f, 32f), inner);
        Part("GripL", new Vector2(-205f, -70f), new Vector2(170f, 260f), shell, false, -18f);
        Part("GripR", new Vector2(205f, -70f), new Vector2(170f, 260f), shell, false, 18f);
        Part("Body", new Vector2(0f, 40f), new Vector2(560f, 210f), shell);
        Part("LSHole", new Vector2(-170f, 60f), new Vector2(96f, 96f), hole, true);
        var ls = Part("LS", new Vector2(-170f, 60f), new Vector2(62f, 62f), inner, true);
        Part("RSHole", new Vector2(90f, -40f), new Vector2(86f, 86f), hole, true);
        var rs = Part("RS", new Vector2(90f, -40f), new Vector2(56f, 56f), inner, true);
        var dpadV = Part("DpadV", new Vector2(-90f, -40f), new Vector2(26f, 78f), inner);
        var dpadH = Part("DpadH", new Vector2(-90f, -40f), new Vector2(78f, 26f), inner);
        var view = Part("View", new Vector2(-45f, 70f), new Vector2(34f, 20f), inner);
        var menu = Part("Menu", new Vector2(45f, 70f), new Vector2(34f, 20f), inner);
        var fy = Part("Y", new Vector2(190f, 102f), new Vector2(44f, 44f), KWTheme.PadY, true);
        var fb = Part("B", new Vector2(232f, 60f), new Vector2(44f, 44f), KWTheme.PadB, true);
        var fx = Part("X", new Vector2(148f, 60f), new Vector2(44f, 44f), KWTheme.PadX, true);
        var fa = Part("A", new Vector2(190f, 18f), new Vector2(44f, 44f), KWTheme.PadA, true);
        foreach (var f in new[] { fy, fb, fx, fa }) { var t = UIFactory.Text("L", f.transform, f.name, 20, KWTheme.OnAccent); t.rectTransform.Stretch(0f); }

        callouts.Clear();
        var left = new (string action, string sub, string[] g, Image part, System.Func<Gamepad, bool> p)[]
        {
            ("USE ITEM", "Also X / Square. Brake + item = shoot backwards", new[] { "LB", "L1", "L" }, lb, g => g.leftShoulder.isPressed || g.buttonWest.isPressed),
            ("BRAKE / REVERSE", "Also B / Circle", new[] { "LT", "L2", "ZL" }, lt, g => g.leftTrigger.isPressed || g.buttonEast.isPressed),
            ("STEER", "Into the turn = tight drift, outside = wide", new[] { "LS", "L3", "LS" }, ls, g => g.leftStick.ReadValue().sqrMagnitude > 0.2f || g.dpad.left.isPressed || g.dpad.right.isPressed),
            ("TEAM RADIO", "Hold D-pad up to talk to your team-mate", new[] { "D-UP", "D-UP", "D-UP" }, dpadV, g => g.dpad.up.isPressed),
            ("DRONE RESCUE", "Back on track if you get stuck", new[] { "VIEW", "SHARE", "-" }, view, g => g.selectButton.isPressed),
            ("LOOK BACK", "Hold: click the left stick in", new[] { "LS IN", "L3", "LS IN" }, ls, g => g.leftStickButton.isPressed),
        };
        var right = new (string action, string sub, string[] g, Image part, System.Func<Gamepad, bool> p)[]
        {
            ("ACCELERATE", "Also A / Cross. Gas just before GO = rocket start", new[] { "RT", "R2", "ZR" }, rt, g => g.rightTrigger.isPressed || g.buttonSouth.isPressed),
            ("HOP / DRIFT / TRICK", "Hold + steer: blue > orange > purple turbo", new[] { "RB", "R1", "R" }, rb, g => g.rightShoulder.isPressed),
            ("PIT STOP (BOX)", "Call the crew, pick Soft / Medium / Hard", new[] { "Y", "TRI", "X" }, fy, g => g.buttonNorth.isPressed || g.dpad.down.isPressed),
            ("QUICK RADIO", "Right stick: 4 quick messages", new[] { "RS", "R3", "RS" }, rs, g => g.rightStick.ReadValue().sqrMagnitude > 0.3f),
            ("PAUSE", "B / Circle closes the menu", new[] { "MENU", "OPT", "+" }, menu, g => g.startButton.isPressed),
        };
        for (int side = 0; side < 2; side++)
        {
            var list = side == 0 ? left : right;
            for (int i = 0; i < list.Length; i++)
            {
                var d = list[i];
                var card = KWTheme.Card("Callout " + d.action, padView.transform);
                float x = side == 0 ? 96f : -96f;
                float y = -270f - i * 92f;
                card.rectTransform.Place(new Vector2(side == 0 ? 0f : 1f, 1f), new Vector2(side == 0 ? 0f : 1f, 0.5f), new Vector2(x, y), new Vector2(450f, 78f));
                var disc = UIFactory.Panel("Glyph", card.transform, KWTheme.Selected);
                disc.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(70f, 46f));
                var gt = UIFactory.Text("G", disc.transform, "", 20, Color.white); gt.rectTransform.Stretch(2f);
                var at = UIFactory.Text("Action", card.transform, d.action, 24, Color.white, TextAlignmentOptions.BottomLeft);
                at.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(100f, -2f), new Vector2(340f, 34f));
                var st = KWTheme.BodyText("Sub", card.transform, d.sub, 14, KWTheme.TextDim, TextAlignmentOptions.TopLeft);
                st.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(100f, -2f), new Vector2(340f, 30f));
                // connector line from the card edge to the controller part (screen-centre coordinates)
                Vector2 from = new Vector2(side == 0 ? -960f + 96f + 450f : 960f - 96f - 450f, 540f + y);
                Vector2 to = d.part.rectTransform.anchoredPosition + new Vector2(0f, -10f);
                var line = UIFactory.Panel("Line", padView.transform, KWTheme.Rim, false);
                Vector2 dir = to - from;
                line.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), from, new Vector2(dir.magnitude, 2f));
                line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                line.transform.SetAsFirstSibling();
                callouts.Add(new Callout { card = card, part = d.part, glyph = gt, action = at, sub = st, pressed = d.p, glyphs = d.g });
            }
        }
        var tester = KWTheme.Card("Tester", padView.transform, KWTheme.Glass, KWTheme.Gold);
        tester.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(720f, 50f));
        var tt = KWTheme.Caps("T", tester.transform, "LIVE TEST  -  PRESS ANY BUTTON: ITS CARD LIGHTS UP GOLD", 17, Color.white, TextAlignmentOptions.Center);
        tt.rectTransform.Stretch(0f);

        // ── Keyboard view ──
        keyView = UIFactory.Rect("KeyView", root).Stretch().gameObject;
        keycaps.Clear();
        KeyboardCard(keyView.transform, -470f, "PLAYER 1  -  WASD", new (string, Key, string)[]
        {
            ("W", Key.W, "ACCELERATE"), ("S", Key.S, "BRAKE / REVERSE"), ("A  D", Key.A, "STEER"), ("SPACE", Key.Space, "HOP / DRIFT / TRICK"),
            ("E", Key.E, "USE ITEM"), ("F", Key.F, "PIT STOP"), ("V", Key.V, "TEAM RADIO (HOLD)"), ("1-4", Key.Digit1, "QUICK RADIO"), ("R", Key.R, "DRONE RESCUE"), ("C", Key.C, "LOOK BACK (HOLD)"), ("ESC", Key.Escape, "PAUSE"),
        });
        KeyboardCard(keyView.transform, 470f, "PLAYER 2  -  ARROWS", new (string, Key, string)[]
        {
            ("UP", Key.UpArrow, "ACCELERATE"), ("DOWN", Key.DownArrow, "BRAKE / REVERSE"), ("LEFT RIGHT", Key.LeftArrow, "STEER"), ("R-SHIFT", Key.RightShift, "HOP / DRIFT / TRICK"),
            ("ENTER", Key.Enter, "USE ITEM"), (".", Key.Period, "PIT STOP"), ("M", Key.M, "TEAM RADIO (HOLD)"), ("7-0", Key.Digit7, "QUICK RADIO"), ("BACKSPACE", Key.Backspace, "DRONE RESCUE"), (",", Key.Comma, "LOOK BACK (HOLD)"), ("ESC", Key.Escape, "PAUSE"),
        });

        KWTheme.PromptBar(root, "SWITCH PRO: NINTENDO A / B LAYOUT, PIT = X", (KWTheme.Act.Accept, "SWITCH TAB"), (KWTheme.Act.Back, "BACK"));
        ShowControlsTab(true);
    }

    void KeyboardCard(Transform parent, float x, string title, (string cap, Key key, string action)[] rows)
    {
        var card = KWTheme.Card("Keys " + title, parent);
        card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -20f), new Vector2(860f, 680f));
        var t = UIFactory.Text("Title", card.transform, title, 30, KWTheme.Gold, TextAlignmentOptions.TopLeft);
        t.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -26f), new Vector2(700f, 44f));
        for (int i = 0; i < rows.Length; i++)
        {
            float y = -96f - i * 52f;
            var cap = UIFactory.Panel("Cap", card.transform, KWTheme.Selected);
            float w = Mathf.Max(56f, 22f + rows[i].cap.Length * 15f);
            cap.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(36f, y), new Vector2(w, 42f));
            KWTheme.AddRim(cap.transform, KWTheme.Rim);
            var ct = UIFactory.Text("T", cap.transform, rows[i].cap, 19, Color.white); ct.rectTransform.Stretch(2f);
            var at = UIFactory.Text("A", card.transform, rows[i].action, 22, Color.white, TextAlignmentOptions.MidlineLeft);
            at.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(230f, y), new Vector2(560f, 42f));
            keycaps.Add(new KeyCap { img = cap, key = rows[i].key });
        }
    }

    void ShowControlsTab(bool padTab)
    {
        if (padView == null) return;
        padView.SetActive(padTab);
        keyView.SetActive(!padTab);
        foreach (var (b, on) in new[] { (tabPad, padTab), (tabKeys, !padTab) })
        {
            var pop = b.GetComponent<SelectPop>();
            pop.fill = on ? KWTheme.Gold : UIFactory.ButtonColor;
            pop.fillOn = on ? KWTheme.Gold : new Color(KWTheme.Selected.r, KWTheme.Selected.g, KWTheme.Selected.b, 0.97f);
            b.transform.Find("Label").GetComponent<TextMeshProUGUI>().color = on ? KWTheme.OnAccent : KWTheme.TextDim;
            pop.tintLabel = !on;
        }
        RefreshControls();
    }

    void RefreshControls()
    {
        int fam = platformShown >= 0 ? platformShown : KWTheme.Family == KWTheme.Pad.PlayStation ? 1 : KWTheme.Family == KWTheme.Pad.Switch ? 2 : 0;
        foreach (var c in callouts) c.glyph.text = c.glyphs[fam];
        for (int i = 0; i < platformChips.Count; i++)
        {
            var pop = platformChips[i].GetComponent<SelectPop>();
            pop.fill = i == fam ? KWTheme.Selected : UIFactory.ButtonColor;
            var rim = platformChips[i].transform.Find("Rim"); if (rim != null) rim.GetComponent<Image>().color = i == fam ? KWTheme.Cyan : KWTheme.Rim;
        }
    }

    /// Live tester: whatever is pressed lights its card (and controller part / keycap) gold.
    void UpdateControlsTester()
    {
        if (controlsPanel == null || !controlsPanel.activeSelf) return;
        var g = Gamepad.current;
        if (padView.activeSelf)
            foreach (var c in callouts)
            {
                bool on = g != null && c.pressed(g);
                if (on && !c.wasOn) { c.card.transform.DOKill(true); c.card.transform.DOPunchScale(Vector3.one * 0.06f, 0.2f, 6).SetUpdate(true); }
                c.wasOn = on;
                var rim = c.card.transform.Find("Rim").GetComponent<Image>();
                rim.color = Color.Lerp(rim.color, on ? KWTheme.Gold : KWTheme.Rim, Time.unscaledDeltaTime * 16f);
                c.action.color = on ? KWTheme.Gold : Color.white;
                c.glyph.transform.parent.GetComponent<Image>().color = on ? KWTheme.Gold : KWTheme.Selected;
                c.glyph.color = on ? KWTheme.OnAccent : Color.white;
                c.part.transform.localScale = Vector3.Lerp(c.part.transform.localScale, Vector3.one * (on ? 1.15f : 1f), Time.unscaledDeltaTime * 16f);
                var outline = c.part.GetComponent<Outline>(); if (outline == null) { outline = c.part.gameObject.AddComponent<Outline>(); outline.effectDistance = new Vector2(3f, -3f); }
                outline.effectColor = on ? KWTheme.Gold : new Color(0f, 0f, 0f, 0f);
            }
        var kb = Keyboard.current;
        if (keyView.activeSelf && kb != null)
            foreach (var k in keycaps)
            {
                bool on = kb[k.key].isPressed;
                if (on && !k.wasOn) { k.img.transform.DOKill(true); k.img.transform.DOPunchScale(Vector3.one * 0.15f, 0.2f, 6).SetUpdate(true); }
                k.wasOn = on;
                k.img.color = on ? KWTheme.Gold : KWTheme.Selected;
                k.img.transform.Find("T").GetComponent<TextMeshProUGUI>().color = on ? KWTheme.OnAccent : Color.white;
            }
        // Every pad button is being tested here: tabs switch with the on-screen tabs or TAB
        if (kb != null && kb.tabKey.wasPressedThisFrame) ShowControlsTab(!padView.activeSelf);
    }

    // ════════════════════════════════════════════════════════════
    //  Menu shortcuts (main menu): LB/RB circuit, Y garage, X settings, View controls
    // ════════════════════════════════════════════════════════════
    void UpdateMainShortcuts()
    {
        if (mainPanel == null || !mainPanel.activeSelf) return;
        var g = Gamepad.current; var kb = Keyboard.current;
        int d = 0;
        if (g != null) { if (g.leftShoulder.wasPressedThisFrame) d = -1; if (g.rightShoulder.wasPressedThisFrame) d = 1; }
        if (kb != null) { if (kb.qKey.wasPressedThisFrame) d = -1; if (kb.eKey.wasPressedThisFrame) d = 1; }
        if (d != 0)
        {
            CycleTrack(d);
            var ev = mainPanel.transform.Find("EventCard");
            if (ev != null && ev.gameObject.activeSelf) { ev.DOKill(true); ev.DOPunchScale(new Vector3(0.04f, 0.06f, 0f), 0.25f, 6).SetUpdate(true); }
            Sfx.Play("RouletteTick", 0.4f);
        }
        bool typing = EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null && EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null;
        if (raceSetup != 0 && !typing && ((g != null && g.buttonEast.wasPressedThisFrame) || (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)))) { CloseRaceSetup(); return; }
        if ((g != null && g.buttonNorth.wasPressedThisFrame) || (kb != null && kb.gKey.wasPressedThisFrame)) ShowGarage();
        else if ((g != null && g.buttonWest.wasPressedThisFrame) || (kb != null && kb.tabKey.wasPressedThisFrame)) ShowSettings();
        else if ((g != null && g.selectButton.wasPressedThisFrame) || (kb != null && kb.cKey.wasPressedThisFrame)) ShowControls();
    }
}
