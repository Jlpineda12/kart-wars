using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// Per-player race HUD, built at runtime (no prefab needed) and fitted to the
/// player's camera viewport so it works in split-screen.
/// Shows: item slot + roulette, lap & time, live position, speed, drift gauge,
/// standings list, wrong-way alert and banners (rocket start, final lap, finish).
public class RaceHUD : MonoBehaviour
{
    [Header("Referencia al Kart")]
    public VehicleController vehicle;

    [Header("Velocidad")]
    public TMP_Text speedText;

    [Header("Temperatura")]
    public TMP_Text tempText;

    [Header("Desgaste de llanta")]
    public Slider wearSlider;

    [Header("Energía de Drift")]
    public Slider driftSlider;
    public Image  driftFillImage;

    [Header("Vueltas")]
    public LapTracker lapTracker;
    public TMP_Text   lapText;

    [Header("Ítem")]
    public KartItemHolder itemHolder;
    public TMP_Text       itemText;

    [Header("Runtime HUD")]
    public bool   autoBuild = true;
    public Camera viewCamera;
    public string playerLabel = "";
    public Color  playerColor = Color.white;

    readonly Color[] driftColors = { Color.white, new Color(0.3f, 0.75f, 1f), new Color(1f, 0.55f, 0.1f), new Color(1f, 0.3f, 1f) };

    Canvas canvas;
    RectTransform container, content, qualiRoot;
    TextMeshProUGUI qualiTimer, qualiStatus, qualiBoard, qualiSpeed, qualiHead;
    float qualiBoardTimer;
    TextMeshProUGUI posNumber, posSuffix, lapLabel, timeLabel, speedNumber, itemLabel, itemCharges;
    ItemPreview3D itemPreview;
    TextMeshProUGUI banner, wrongWay, hint, standingsText, tagText;
    TextMeshProUGUI gapText, tyreLetter, drsText;
    // Pit tyre window (FIFA-style suggestion)
    RectTransform pitWindow;
    TextMeshProUGUI pitWinTitle, pitWinInfo, pitWinFooter;
    readonly RectTransform[] tyreCards = new RectTransform[3];
    readonly Image[] tyreCardBg = new Image[3];
    readonly TextMeshProUGUI[] tyreCardText = new TextMeshProUGUI[3];
    readonly GameObject[] tyreCardBadge = new GameObject[3];
    RaceTiming timingSubscribed;
    MinimapUI minimap;
    TimingTower tower;
    // FLOW meter (KartMomentum)
    readonly Image[] flowSegs = new Image[KartMomentum.MaxLevel];
    TextMeshProUGUI flowLabel, flowPop;
    RectTransform flowRoot;
    float flowPopShown = -99f; int flowShownLevel;
    TextMeshProUGUI pitWallText;
    float myBest;
    /// Relay: the local driver this HUD belongs to (it may be showing the team-mate's car).
    public VehicleController HomeKart { get; private set; }
    RectTransform driftFill, itemBoxRt, posRt;
    Image itemBoxImg, driftFillImg;
    int lastPosition;
    // Juice: speed bar, item lock flash, threat radar, drift tier punch
    Image speedBarFill, itemFlash, itemRing, radarBg;
    RectTransform radarRoot, driftGauge;
    TextMeshProUGUI radarText;
    readonly Image[] radarChevrons = new Image[2];
    bool wasRolling;
    int lastDriftMode;
    Color posFlash; float posFlashTime = -9f;
    bool roleShown;
    float hintTimer = 12f;
    bool built;

    void Start()
    {
        if (vehicle != null && lapTracker == null && vehicle.sphere != null) lapTracker = vehicle.sphere.GetComponent<LapTracker>();
        if (vehicle != null && itemHolder == null) itemHolder = vehicle.GetComponent<KartItemHolder>();
        if (autoBuild && !built) Build();
        Subscribe();
    }

    void OnDestroy()
    {
        if (itemPreview != null) Destroy(itemPreview.gameObject);
        Unsubscribe();
        if (timingSubscribed != null) { timingSubscribed.OnFastestLap -= HandleFastestLap; timingSubscribed.OnDrsOpen -= HandleDrs; }
    }

    /// Used by the game mode manager for split-screen / online players.
    public void Bind(VehicleController v, Camera cam, string label, Color color)
    {
        Unsubscribe();
        vehicle = v;
        viewCamera = cam;
        playerLabel = label;
        playerColor = color;
        lapTracker = v != null && v.sphere != null ? v.sphere.GetComponent<LapTracker>() : null;
        itemHolder = v != null ? v.GetComponent<KartItemHolder>() : null;
        if (tagText != null) { tagText.text = label; tagText.color = color; }
        if (minimap != null) minimap.owner = v;
        if (isActiveAndEnabled && built) Subscribe();
    }

    /// Relay: show the team-mate's car while `home` waits on the pit wall (or our own again).
    public void ShowKart(VehicleController home, VehicleController show)
    {
        HomeKart = home;
        if (show != vehicle) Bind(show, viewCamera, playerLabel, playerColor);
    }

    void Subscribe()
    {
        if (vehicle != null) { vehicle.OnStartResult += HandleStart; vehicle.OnTrick += HandleTrick; vehicle.OnCrash += HandleCrash; vehicle.OnTurboChain += HandleChain; }
        if (lapTracker != null) lapTracker.OnLapCompleted += HandleLap;
        if (RaceManager.Instance != null) RaceManager.Instance.OnKartFinished += HandleFinished;
    }

    void Unsubscribe()
    {
        if (vehicle != null) { vehicle.OnStartResult -= HandleStart; vehicle.OnTrick -= HandleTrick; vehicle.OnCrash -= HandleCrash; vehicle.OnTurboChain -= HandleChain; }
        if (lapTracker != null) lapTracker.OnLapCompleted -= HandleLap;
        if (RaceManager.Instance != null) RaceManager.Instance.OnKartFinished -= HandleFinished;
    }

    void HandleStart(int result)
    {
        if (result > 0) ShowBanner("ROCKET START!", new Color(0.4f, 1f, 0.5f), 1.4f);
        else ShowBanner("TOO EARLY!", new Color(1f, 0.4f, 0.3f), 1.2f);
    }

    void HandleCrash() { ShowBanner("CRASH!", new Color(1f, 0.3f, 0.2f), 1f); Sfx.Play("Hit", 0.8f); }
    void HandleTrick() => ShowBanner("TRICK!", new Color(0.5f, 0.9f, 1f), 0.7f);
    void HandleChain(int n) { ShowBanner($"TURBO CHAIN x{n}", new Color(0.85f, 0.25f, 1f), 0.9f); if (KartIdentity.For(vehicle).IsLocalHuman) Sfx.Play("BoostPad", 0.5f); }

    void HandleLap(LapTracker lt, int lap)
    {
        var rm = RaceManager.Instance;
        if (lap <= 1) myBest = 0f;
        if (tower != null && lt.lastLapTime > 1f) { tower.ShowLap(lap, lt.lastLapTime, myBest); if (myBest <= 0f || lt.lastLapTime < myBest) myBest = lt.lastLapTime; }
        if (rm == null || lt.finished) return;
        if (lap == rm.totalLaps - 1) ShowBanner("FINAL LAP!  ITEM FRENZY", new Color(1f, 0.85f, 0.2f), 2.4f);
        else { ShowBanner($"LAP {lap + 1}", Color.white, 1.2f); Sfx.Play("Lap", 0.6f); }
    }

    void HandleFinished(VehicleController kart)
    {
        if (kart != vehicle || lapTracker == null) return;
        int p = lapTracker.finishPosition;
        ShowBanner($"FINISH!  {p}{UIFactory.Ordinal(p)}", UIFactory.PositionColor(p), 4f);
    }

    // ── Build ──────────────────────────────────────────────────
    public void Build()
    {
        if (built) return;
        built = true;

        canvas = GetComponentInChildren<Canvas>();
        if (canvas == null) canvas = UIFactory.CreateCanvas("HUD Canvas", 10);
        var scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null) UIFactory.ConfigureScaler(scaler);
        if (canvas.transform.parent == null && canvas.gameObject != gameObject) canvas.transform.SetParent(transform, false);

        // The old fixed-position lap label is replaced by the new layout
        if (lapText != null) lapText.gameObject.SetActive(false);

        container = UIFactory.Rect("PlayerHUD " + playerLabel, canvas.transform);
        container.SetAsFirstSibling();
        content = UIFactory.Rect("Content", container);
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f);

        // Item slot (top-left)
        itemBoxImg = UIFactory.Panel("ItemSlot", content, UIFactory.PanelColor);
        itemBoxRt = itemBoxImg.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(36, -36), new Vector2(150, 150));
        var ring = UIFactory.Panel("Ring", itemBoxImg.transform, new Color(1f, 1f, 1f, 0.15f));
        ring.rectTransform.Stretch(8f);
        itemRing = ring;
        itemFlash = UIFactory.Panel("Flash", itemBoxImg.transform, new Color(1f, 1f, 1f, 0f));
        itemFlash.rectTransform.Stretch(0f);
        itemLabel = UIFactory.Text("Item", itemBoxImg.transform, "", 30, Color.white).Outlined();
        itemLabel.rectTransform.Stretch(6f);
        itemLabel.textWrappingMode = TextWrappingModes.Normal;
        // 3D cel-shaded item turning inside the slot; the name becomes a small caption at the bottom
        itemPreview = ItemPreview3D.Create(itemBoxImg.rectTransform);
        itemCharges = UIFactory.Text("Charges", itemBoxImg.transform, "", 30, UIFactory.AccentColor, TextAlignmentOptions.BottomRight).Outlined();
        itemCharges.rectTransform.Stretch(10f);

        // Lap + race time
        lapLabel = UIFactory.Text("Lap", content, "LAP 1/3", 56, Color.white, TextAlignmentOptions.TopLeft).Outlined();
        lapLabel.fontStyle = FontStyles.Bold | FontStyles.Italic;
        lapLabel.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(206, -36), new Vector2(360, 70));
        timeLabel = UIFactory.Text("Time", content, "0:00.00", 34, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.TopLeft).Outlined(0.15f);
        timeLabel.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(208, -104), new Vector2(420, 90));

        // Position (top-right)
        posRt = UIFactory.Rect("Position", content).Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -20), new Vector2(300, 180));
        posNumber = UIFactory.Text("Number", posRt, "1", 170, Color.white, TextAlignmentOptions.TopRight).Outlined(0.22f);
        posNumber.fontStyle = FontStyles.Bold | FontStyles.Italic;
        posNumber.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-80, 0), new Vector2(220, 180));
        posSuffix = UIFactory.Text("Suffix", posRt, "st", 64, Color.white, TextAlignmentOptions.TopLeft).Outlined(0.2f);
        posSuffix.fontStyle = FontStyles.Bold | FontStyles.Italic;
        posSuffix.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, -22), new Vector2(80, 80));

        // Timing tower (left): position, name, tyre, gap to the leader
        standingsText = UIFactory.Text("Standings", content, "", 25, Color.white, TextAlignmentOptions.TopLeft, true).Outlined(0.18f);
        standingsText.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(40, 40), new Vector2(440, 380));
        standingsText.lineSpacing = 6f;
        standingsText.gameObject.SetActive(false);
        tower = TimingTower.Create(content);
        pitWallText = UIFactory.Text("PitWall", content, "", 34, new Color(0.45f, 0.9f, 1f), TextAlignmentOptions.Top, true).Outlined(0.2f);
        pitWallText.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0f, -84f), new Vector2(1300f, 140f));

        // Gap to the kart ahead / behind (under the position)
        gapText = UIFactory.Text("Gaps", content, "", 30, Color.white, TextAlignmentOptions.TopRight, false).Outlined(0.18f);
        gapText.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-44, -196), new Vector2(420, 90));

        // Tyres + pit status (bottom-right, above the drift gauge): BuildTyreCard / BuildPitCard
        BuildTyreCard();
        BuildPitCard();
        drsText = UIFactory.Text("DRS", content, "DRS", 40, new Color(0.3f, 1f, 0.45f), TextAlignmentOptions.BottomRight).Outlined(0.2f);
        drsText.fontStyle = FontStyles.Bold | FontStyles.Italic;
        drsText.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-420, 36), new Vector2(140, 56));
        BuildPitWindow();
        BuildPitCombo();

        // Speed + drift gauge (bottom-right)
        speedNumber = UIFactory.Text("Speed", content, "0", 84, Color.white, TextAlignmentOptions.BottomRight).Outlined(0.22f);
        speedNumber.fontStyle = FontStyles.Bold | FontStyles.Italic;
        speedNumber.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-150, 34), new Vector2(300, 100));
        // Horizon-style speed bar under the readout: white → cyan (boost) → magenta (MAX FLOW)
        var speedBar = UIFactory.Panel("SpeedBar", content, new Color(0f, 0f, 0f, 0.45f), false);
        speedBar.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 22), new Vector2(360, 9));
        speedBarFill = UIFactory.Panel("Fill", speedBar.transform, Color.white, false);
        speedBarFill.rectTransform.anchorMin = Vector2.zero; speedBarFill.rectTransform.anchorMax = new Vector2(0f, 1f);
        speedBarFill.rectTransform.offsetMin = Vector2.zero; speedBarFill.rectTransform.offsetMax = Vector2.zero;
        for (int i = 1; i < 12; i++)
        {
            var tick = UIFactory.Panel("Tick", speedBar.transform, new Color(0f, 0f, 0f, 0.55f), false);
            tick.rectTransform.Place(new Vector2(i / 12f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, 9f));
        }
        var kmh = UIFactory.Text("Kmh", content, "km/h", 30, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.BottomLeft).Outlined(0.15f);
        kmh.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 44), new Vector2(105, 40));

        // FLOW meter (left of the speed): 10 segments, +1% top speed each
        flowRoot = UIFactory.Rect("Flow", content).Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-430f, 34f), new Vector2(310f, 76f));
        var flowBg = UIFactory.Panel("Bg", flowRoot, UIFactory.PanelColor);
        flowBg.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(310f, 34f));
        for (int i = 0; i < flowSegs.Length; i++)
        {
            flowSegs[i] = UIFactory.Panel("Seg" + i, flowBg.transform, new Color(1f, 1f, 1f, 0.12f), false);
            flowSegs[i].rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(7f + i * 30f, 0f), new Vector2(26f, 22f));
        }
        flowLabel = UIFactory.Text("Label", flowRoot, "FLOW", 24, Color.white, TextAlignmentOptions.BottomLeft).Outlined(0.18f);
        flowLabel.fontStyle = FontStyles.Bold | FontStyles.Italic;
        flowLabel.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(2f, 36f), new Vector2(300f, 36f));
        flowPop = UIFactory.Text("Pop", flowRoot, "", 30, Color.white, TextAlignmentOptions.BottomRight).Outlined(0.2f);
        flowPop.fontStyle = FontStyles.Bold | FontStyles.Italic;
        flowPop.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(0f, 36f), new Vector2(160f, 40f));

        var gaugeBg = UIFactory.Panel("DriftGauge", content, UIFactory.PanelColor);
        gaugeBg.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 142), new Vector2(300, 22));
        driftGauge = gaugeBg.rectTransform;
        driftFillImg = UIFactory.Panel("Fill", gaugeBg.transform, Color.white);
        driftFill = driftFillImg.rectTransform;
        driftFill.anchorMin = new Vector2(0, 0); driftFill.anchorMax = new Vector2(0, 1);
        driftFill.offsetMin = new Vector2(4, 4); driftFill.offsetMax = new Vector2(-4, -4);
        var gaugeLabel = KWTheme.Caps("Label", content, "DRIFT", 17, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.MidlineRight).Outlined(0.15f);
        gaugeLabel.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-350, 140), new Vector2(90, 26));

        // Centre messages
        banner = UIFactory.Text("Banner", content, "", 96, Color.white).Outlined(0.25f);
        banner.fontStyle = FontStyles.Bold | FontStyles.Italic;
        banner.rectTransform.Place(new Vector2(0.5f, 0.76f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 160));
        wrongWay = UIFactory.Text("WrongWay", content, "WRONG WAY!", 88, new Color(1f, 0.3f, 0.25f)).Outlined(0.25f);
        wrongWay.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 140));
        wrongWay.gameObject.SetActive(false);

        // Incoming threat rear-radar (bottom-centre): rockets / EMP drone locked on this kart
        radarRoot = UIFactory.Rect("ThreatRadar", content).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(640f, 78f));
        radarBg = UIFactory.Panel("Bg", radarRoot, new Color(0.75f, 0.06f, 0.08f, 0.82f));
        radarBg.rectTransform.Stretch();
        radarText = UIFactory.Text("Text", radarRoot, "", 34, Color.white).Outlined(0.2f);
        radarText.fontStyle = FontStyles.Bold | FontStyles.Italic;
        radarText.rectTransform.Stretch(8f);
        for (int i = 0; i < 2; i++)
        {
            radarChevrons[i] = UIFactory.Panel("Chevron" + i, radarRoot, Color.white, false);
            radarChevrons[i].rectTransform.Place(new Vector2(i == 0 ? 0f : 1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(i == 0 ? 40f : -40f, 0f), new Vector2(30f, 30f));
            radarChevrons[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }
        radarRoot.gameObject.SetActive(false);

        BuildQualiHud();

        // Minimap (bottom-left)
        minimap = MinimapUI.Create(content, vehicle, new Vector2(0, 0), new Vector2(36, 78), 290f);

        // Controls hint (bottom-left) and player tag (top-centre)
        hint = UIFactory.Text("Hint", content, "", 24, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.BottomLeft, false).Outlined(0.15f);
        hint.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(40, 28), new Vector2(1200, 40));
        tagText = UIFactory.Text("Tag", content, playerLabel, 40, playerColor, TextAlignmentOptions.Top).Outlined(0.2f);
        tagText.rectTransform.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(300, 60));

        BuildTeamCard();
        Layout();
    }

    // ── Tyre card (Oct 30): compound ring that empties with the wear, big life %, 10-segment bar,
    // and the engineer's numbers in plain words: how long this set lasts vs laps to go, pace lost.
    RectTransform tyreCard;
    Image tyreStripe, tyreLifeRing, tyreStateBg;
    TextMeshProUGUI tyreName, tyreLife, tyreStateText, tyreVerdict, tyrePitKey;
    Image tyrePitKeyBg;
    readonly Image[] wearSegs = new Image[10];

    void BuildTyreCard()
    {
        var card = KWTheme.Card("TyreCard", content, new Color(0.04f, 0.05f, 0.1f, 0.84f));
        tyreCard = card.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 176), new Vector2(420, 140));
        tyreStripe = UIFactory.Panel("Stripe", card.transform, Color.white, false);
        tyreStripe.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(7, 140));
        // compound ring: dim track + radial fill = tyre life
        var track = UIFactory.Panel("RingTrack", card.transform, new Color(1f, 1f, 1f, 0.12f), false);
        track.sprite = KWTheme.Ring;
        track.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -16), new Vector2(92, 92));
        tyreLifeRing = UIFactory.Panel("RingFill", track.transform, Color.white, false);
        tyreLifeRing.sprite = KWTheme.Ring; tyreLifeRing.type = Image.Type.Filled;
        tyreLifeRing.fillMethod = Image.FillMethod.Radial360; tyreLifeRing.fillOrigin = (int)Image.Origin360.Top; tyreLifeRing.fillClockwise = false;
        tyreLifeRing.rectTransform.Stretch(0f);
        tyreLetter = UIFactory.Text("Letter", track.transform, "M", 46, Color.white);
        tyreLetter.font = KWTheme.Display; tyreLetter.rectTransform.Stretch(0f);
        // state chip under the ring (NEW / COLD / HOT / PUNCTURE / WORN)
        tyreStateBg = UIFactory.Panel("State", card.transform, new Color(1f, 1f, 1f, 0.15f));
        tyreStateBg.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 0), new Vector2(16, 12), new Vector2(100, 26));
        tyreStateText = KWTheme.Caps("Text", tyreStateBg.transform, "", 14, Color.white, TextAlignmentOptions.Center);
        tyreStateText.rectTransform.Stretch(0f);
        // name + life
        tyreName = KWTheme.Caps("Name", card.transform, "MEDIUM", 20, Color.white, TextAlignmentOptions.TopLeft);
        tyreName.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(130, -12), new Vector2(170, 28));
        tyreLife = UIFactory.Text("Life", card.transform, "100%", 40, Color.white, TextAlignmentOptions.TopRight);
        tyreLife.font = KWTheme.Display;
        tyreLife.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -6), new Vector2(140, 48));
        // 10-segment life bar
        for (int i = 0; i < wearSegs.Length; i++)
        {
            wearSegs[i] = UIFactory.Panel("Seg" + i, card.transform, new Color(1f, 1f, 1f, 0.12f), false);
            wearSegs[i].rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(130 + i * 27.4f, -56), new Vector2(24, 12));
        }
        // one big verdict instead of three lines of numbers (Oct 30: too much text)
        tyreVerdict = UIFactory.Text("Verdict", card.transform, "", 30, Color.white, TextAlignmentOptions.MidlineLeft);
        tyreVerdict.font = KWTheme.Display;
        tyreVerdict.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(130, -96), new Vector2(200, 44));
        tyreVerdict.enableAutoSizing = true; tyreVerdict.fontSizeMin = 16; tyreVerdict.fontSizeMax = 30;
        tyrePitKey = KWTheme.Caps("PitKey", card.transform, "", 15, Color.white, TextAlignmentOptions.Center);
        tyrePitKey.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -100), new Vector2(76, 36));
        tyrePitKeyBg = UIFactory.Panel("KeyBg", card.transform, new Color(1f, 1f, 1f, 0.14f));
        tyrePitKeyBg.rectTransform.Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -100), new Vector2(76, 36));
        tyrePitKeyBg.transform.SetSiblingIndex(tyrePitKey.transform.GetSiblingIndex());
        tyrePitKey.enableAutoSizing = true; tyrePitKey.fontSizeMin = 9; tyrePitKey.fontSizeMax = 15;
    }

    // ── Pit call card: one clear message (icon block + title + what to do + the button) ──
    enum PitTone { Info, Call, Danger, Go, Vsc }
    RectTransform pitCard;
    Image pitIcon, pitKeyBg;
    TextMeshProUGUI pitIconText, pitTitle, pitSub, pitKeyText;
    string pitCardShown = "";

    void BuildPitCard()
    {
        var card = KWTheme.Card("PitCard", content, new Color(0.04f, 0.05f, 0.1f, 0.9f));
        pitCard = card.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 338), new Vector2(560, 92));
        pitIcon = UIFactory.Panel("Icon", card.transform, KWTheme.Orange, false);
        pitIcon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(104, 92));
        pitIconText = UIFactory.Text("IconText", pitIcon.transform, "PIT", 34, KWTheme.OnAccent);
        pitIconText.font = KWTheme.Display; pitIconText.rectTransform.Stretch(4f);
        pitIconText.enableAutoSizing = true; pitIconText.fontSizeMin = 18; pitIconText.fontSizeMax = 38;
        pitTitle = UIFactory.Text("Title", card.transform, "", 34, Color.white, TextAlignmentOptions.BottomLeft);
        pitTitle.font = KWTheme.Display;
        pitTitle.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(122, 2), new Vector2(300, 42));
        pitTitle.enableAutoSizing = true; pitTitle.fontSizeMin = 20; pitTitle.fontSizeMax = 34;
        pitSub = KWTheme.BodyText("Sub", card.transform, "", 16, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.TopLeft);
        pitSub.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 1), new Vector2(122, 0), new Vector2(300, 40));
        pitSub.enableAutoSizing = true; pitSub.fontSizeMin = 11; pitSub.fontSizeMax = 16;
        pitSub.textWrappingMode = TextWrappingModes.Normal; pitSub.overflowMode = TextOverflowModes.Ellipsis;
        pitKeyBg = UIFactory.Panel("Key", card.transform, new Color(1f, 1f, 1f, 0.12f));
        pitKeyBg.rectTransform.Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(118, 54));
        pitKeyText = KWTheme.Caps("Text", pitKeyBg.transform, "", 15, Color.white, TextAlignmentOptions.Center);
        pitKeyText.rectTransform.Stretch(4f); pitKeyText.enableAutoSizing = true; pitKeyText.fontSizeMin = 10; pitKeyText.fontSizeMax = 15;
        pitCard.gameObject.SetActive(false);
    }

    static Color ToneColor(PitTone t) =>
        t == PitTone.Danger ? new Color(1f, 0.28f, 0.24f) : t == PitTone.Go ? new Color(0.24f, 1f, 0.42f)
        : t == PitTone.Vsc ? KWTheme.Medium : t == PitTone.Call ? KWTheme.Orange : KWTheme.Cyan;

    /// Shows (or hides with title == null) the pit card; slides in when the message changes.
    void SetPitCard(PitTone tone, string icon, string title, string sub, string key)
    {
        if (pitCard == null) return;
        if (string.IsNullOrEmpty(title))
        {
            if (pitCard.gameObject.activeSelf) pitCard.gameObject.SetActive(false);
            pitCardShown = "";
            return;
        }
        Color c = ToneColor(tone);
        string id = tone + title;
        if (id != pitCardShown)
        {
            pitCardShown = id;
            pitCard.gameObject.SetActive(true);
            pitCard.DOKill(true);
            pitCard.anchoredPosition = new Vector2(240f, 338f);
            pitCard.DOAnchorPos(new Vector2(-40f, 338f), 0.28f).SetEase(Ease.OutBack);
        }
        bool urgent = tone == PitTone.Danger || tone == PitTone.Call || tone == PitTone.Go;
        float pulse = urgent ? 0.75f + 0.25f * Mathf.Sin(Time.time * 9f) : 1f;
        pitIcon.color = new Color(c.r * pulse, c.g * pulse, c.b * pulse, 1f);
        pitIconText.text = icon;
        pitTitle.text = title; pitTitle.color = tone == PitTone.Info ? Color.white : c;
        pitSub.text = sub ?? "";
        bool hasKey = !string.IsNullOrEmpty(key);
        pitKeyBg.gameObject.SetActive(hasKey);
        float textW = hasKey ? 300f : 420f;          // the text takes the key's room when there is no button
        pitSub.rectTransform.sizeDelta = new Vector2(textW, 40f);
        pitTitle.rectTransform.sizeDelta = new Vector2(textW, 42f);
        pitKeyText.text = key ?? "";
    }

    // ── Constructors: team card (mate, gap, convoy / escort / payback / waiting) ──
    RectTransform teamCard;
    Image teamStripe, teamRolePill;
    TextMeshProUGUI teamHead, teamRole, teamMate, teamStatus;

    void BuildTeamCard()
    {
        var bg = KWTheme.Card("TeamCard", content, new Color(KWTheme.BgBase.r, KWTheme.BgBase.g, KWTheme.BgBase.b, 0.82f));
        teamCard = bg.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(400f, 118f));   // top centre (radio boxes live on the right)
        teamStripe = UIFactory.Panel("Stripe", bg.transform, Color.white, false);
        teamStripe.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(8f, 118f));
        teamHead = KWTheme.Caps("Head", bg.transform, "", 16, Color.white, TextAlignmentOptions.TopLeft);
        teamHead.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -12f), new Vector2(260f, 24f));
        teamRolePill = UIFactory.Panel("Role", bg.transform, KWTheme.Gold);
        teamRolePill.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -10f), new Vector2(96f, 26f));
        teamRole = KWTheme.Caps("T", teamRolePill.transform, "", 14, KWTheme.OnAccent, TextAlignmentOptions.Center); teamRole.rectTransform.Stretch(0f);
        teamMate = UIFactory.Text("Mate", bg.transform, "", 26, Color.white, TextAlignmentOptions.MidlineLeft);
        teamMate.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -38f), new Vector2(360f, 38f));
        teamMate.enableAutoSizing = true; teamMate.fontSizeMin = 16; teamMate.fontSizeMax = 26;
        teamStatus = KWTheme.Caps("Status", bg.transform, "", 15, KWTheme.TextDim, TextAlignmentOptions.TopLeft);
        teamStatus.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -80f), new Vector2(360f, 26f));
        teamStatus.enableAutoSizing = true; teamStatus.fontSizeMin = 11; teamStatus.fontSizeMax = 15;
        teamCard.gameObject.SetActive(false);
    }

    void UpdateTeamCard(RaceManager rm)
    {
        if (teamCard == null) return;
        var id = vehicle != null ? KartIdentity.For(vehicle) : null;
        bool show = Teams.HasRoles && id != null && id.team >= 0 && rm != null && (rm.state == RaceState.Racing || rm.state == RaceState.Countdown || rm.state == RaceState.Finished);
        var mate = show ? Constructors.MateOf(vehicle) : null;
        if (mate == null) show = false;
        if (teamCard.gameObject.activeSelf != show) teamCard.gameObject.SetActive(show);
        if (!show) return;
        teamCard.anchoredPosition = new Vector2(string.IsNullOrEmpty(playerLabel) ? 0f : 380f, -22f);   // split-screen: beside the P1 tag
        Color tc = Teams.ColorOf(id.team);
        teamStripe.color = tc;
        teamHead.text = $"<color=#{Teams.Hex(id.team)}>{Teams.NameOf(id.team)}</color>";
        teamRole.text = id.IsLead ? "LEAD" : "WINGMAN";
        teamRolePill.color = id.IsLead ? KWTheme.Gold : KWTheme.Cyan;
        var mid = KartIdentity.For(mate);
        float gap = RaceTiming.Instance != null ? RaceTiming.Instance.GapTo(mate, vehicle) : float.NaN;   // > 0: mate behind me
        string g = float.IsNaN(gap) ? "" : gap >= 0f ? $"<color=#FFFFFFAA>+{gap:0.0} s</color>" : $"<color=#FFFFFFAA>-{-gap:0.0} s</color>";
        string mateRole = mid.IsLead ? "<color=#FFC726>L</color>" : "<color=#29C5FF>W</color>";
        teamMate.text = $"{mateRole} {mid.displayName.ToUpper()}  <mspace=0.55em>{g}</mspace>";

        string status; Color sc = KWTheme.TextDim;
        float wait = Constructors.WaitLeft(vehicle);
        var lt = rm.GetLap(vehicle);
        if (wait > 0f) { status = $"WAITING FOR YOUR TEAM-MATE  {wait:0} s"; sc = KWTheme.Gold; }
        else if (lt != null && lt.finished) { status = "TEAM FINISHED"; sc = KWTheme.Up; }
        else if (Constructors.HasPayback(vehicle)) { status = "PAYBACK READY: NEXT BOX = SHELL"; sc = KWTheme.Down; }
        else if (id.IsWingman && Constructors.Escorting(vehicle, mate)) { status = "ESCORTING: YOU TAKE HIS SHELLS"; sc = KWTheme.Cyan; }
        else if (id.IsLead && Constructors.Escorting(mate, vehicle)) { status = "ESCORTED BY YOUR WINGMAN"; sc = KWTheme.Cyan; }
        else if (Constructors.InConvoy(vehicle)) { status = "CONVOY: FLOW UP"; sc = KWTheme.Up; }
        else if (!float.IsNaN(gap) && Mathf.Abs(gap) > 5f) { status = id.IsWingman ? (gap > 0f ? "TOO FAR AHEAD: WAIT FOR YOUR LEAD" : "CLOSE UP TO YOUR LEAD") : (gap > 0f ? "YOUR WINGMAN IS FAR BEHIND" : "GET AHEAD OF YOUR WINGMAN"); sc = KWTheme.Amber; }
        else { status = $"FINISH TOGETHER: +{Constructors.TogetherBonus} PTS"; }
        teamStatus.text = status;
        teamStatus.color = sc;
    }

    void Layout()
    {
        if (container == null) return;
        Rect r = viewCamera != null ? viewCamera.rect : new Rect(0, 0, 1, 1);
        container.anchorMin = r.min;
        container.anchorMax = r.max;
        container.offsetMin = container.offsetMax = Vector2.zero;

        float s = Mathf.Clamp(Mathf.Sqrt(r.width * r.height), 0.5f, 1f);
        Vector2 size = container.rect.size;
        if (size.x < 1f) size = new Vector2(1920f * r.width, 1080f * r.height);
        content.sizeDelta = size / s;
        content.localScale = Vector3.one * s;
        content.anchoredPosition = Vector2.zero;
        if (qualiRoot != null) { qualiRoot.sizeDelta = size / s; qualiRoot.localScale = Vector3.one * s; qualiRoot.anchoredPosition = Vector2.zero; }

        bool split = r.width < 0.99f || r.height < 0.99f;
        if (tagText != null) tagText.gameObject.SetActive(split && !string.IsNullOrEmpty(playerLabel));
        if (standingsText != null) standingsText.gameObject.SetActive(false);
        if (tower != null) tower.SetVisible(r.height > 0.9f);                              // no room in split view
        if (gapText != null) gapText.gameObject.SetActive(r.height > 0.9f || r.width > 0.9f);
    }

    public void ShowBanner(string text, Color color, float duration)
    {
        if (banner == null) return;
        banner.text = text;
        banner.color = color;
        banner.alpha = 1f;
        banner.transform.DOKill();
        banner.DOKill();
        // Slam in (wide and flat → normal), hold, then fade out
        banner.transform.localScale = new Vector3(2.2f, 0.2f, 1f);
        banner.transform.DOScale(1f, 0.24f).SetEase(Ease.OutBack);
        banner.DOFade(0f, 0.4f).SetDelay(duration);
    }

    // ── Update ─────────────────────────────────────────────────
    void LateUpdate()
    {
        if (vehicle == null) return;
        var rm = RaceManager.Instance;

        // Legacy widgets (still supported if wired in the Inspector)
        if (speedText != null) speedText.text = $"{vehicle.currentSpeedKmh:F0} km/h";
        if (tempText != null) tempText.text = $"{vehicle.tireTemperature:F0}°C";
        if (wearSlider != null) wearSlider.value = 1f - vehicle.tireWear;
        if (driftSlider != null) driftSlider.value = vehicle.GetDriftEnergyNormalized();
        if (driftFillImage != null) driftFillImage.color = driftColors[Mathf.Clamp(vehicle.driftMode, 0, 3)];
        if (itemHolder != null && itemText != null) itemText.text = ItemLabel(itemHolder.isRolling ? itemHolder.rouletteDisplay : itemHolder.currentItem);
        if (lapTracker != null && lapText != null && rm != null)
            lapText.text = $" {Mathf.Min(lapTracker.currentLap + 1, rm.totalLaps)}/{rm.totalLaps}";

        if (!built) return;
        Layout();

        bool quali = rm != null && rm.state == RaceState.Qualifying;
        bool gridShown = QualifyingSession.Instance != null && QualifyingSession.Instance.ShowingResults;
        if (qualiRoot != null) qualiRoot.gameObject.SetActive(quali && !gridShown);
        if (quali) UpdateQualiHud();
        bool showRace = rm == null || (rm.state != RaceState.Waiting && !quali);
        content.gameObject.SetActive(showRace);
        if (!showRace) return;

        // Speed
        speedNumber.text = $"<mspace=0.58em>{Mathf.RoundToInt(vehicle.currentSpeedKmh)}</mspace>";
        var flowM = vehicle.GetComponent<KartMomentum>();
        bool maxFlow = flowM != null && flowM.IsMax && !vehicle.remoteControlled;
        Color speedCol = maxFlow ? new Color(1f, 0.3f, 0.95f) : vehicle.isBoosting ? new Color(0.16f, 0.77f, 1f) : Color.white;
        speedNumber.color = vehicle.isBoosting ? new Color(0.5f, 0.9f, 1f) : maxFlow ? new Color(1f, 0.6f, 1f) : Color.white;
        if (speedBarFill != null)
        {
            float frac = Mathf.Clamp01(vehicle.currentSpeedKmh / Mathf.Max(60f, vehicle.topSpeedKmh * 1.45f));
            var fr = speedBarFill.rectTransform;
            fr.anchorMax = new Vector2(Mathf.Lerp(fr.anchorMax.x, frac, Time.deltaTime * 12f), 1f);
            speedBarFill.color = Color.Lerp(speedBarFill.color, speedCol, Time.deltaTime * 10f);
        }

        // Drift gauge
        float drift = vehicle.drifting ? vehicle.GetDriftEnergyNormalized() : Mathf.Clamp01(vehicle.slipstreamCharge01) * 0.3f;
        driftFill.anchorMax = new Vector2(Mathf.Lerp(driftFill.anchorMax.x, drift, Time.deltaTime * 18f), 1f);
        driftFillImg.color = vehicle.drifting ? driftColors[Mathf.Clamp(vehicle.driftMode, 0, 3)] : new Color(0.7f, 0.9f, 1f, 0.6f);
        int dm = vehicle.drifting ? vehicle.driftMode : 0;
        if (dm > lastDriftMode && driftGauge != null)
        {
            driftGauge.DOKill(true);
            driftGauge.DOPunchScale(new Vector3(0.15f, 0.35f, 0f), 0.22f, 6);
        }
        lastDriftMode = dm;

        // Lap + time
        if (lapTracker != null && rm != null)
        {
            int lap = Mathf.Clamp(lapTracker.currentLap + 1, 1, rm.totalLaps);
            lapLabel.text = lapTracker.finished ? "FINISHED" : $"LAP {lap}/{rm.totalLaps}";
            float t = lapTracker.finished ? lapTracker.finishTime : rm.RaceClock;
            timeLabel.text = UIFactory.FormatTime(t) + (lapTracker.bestLapTime > 0f ? $"   <size=70%>BEST {UIFactory.FormatTime(lapTracker.bestLapTime)}</size>" : "")
                           + (GrandPrix.Active ? $"\n<size=70%><color=#FFD030>CUP {GrandPrix.Race + 1}/{GrandPrix.Races}</color>  {GrandPrix.PointsOf(KartIdentity.For(vehicle).displayName)} pts</size>" : "");
            wrongWay.gameObject.SetActive(lapTracker.isGoingWrongWay && Mathf.Repeat(Time.time, 0.6f) < 0.4f);
        }

        // Position
        if (rm != null)
        {
            int pos = lapTracker != null && lapTracker.finished && lapTracker.finishPosition > 0 ? lapTracker.finishPosition : rm.GetKartPosition(vehicle);
            if (pos != lastPosition)
            {
                if (lastPosition != 0)
                {
                    posRt.DOKill(true);
                    posRt.localScale = Vector3.one;
                    posNumber.DOKill(); posSuffix.DOKill();
                    if (pos < lastPosition)
                    {
                        // Gained a place: Mario Kart rank bounce + gold/green flash
                        posRt.DOPunchScale(new Vector3(0.42f, 0.48f, 0f), 0.35f, 7, 0.6f);
                        posFlash = new Color(0.3f, 1f, 0.5f); posFlashTime = Time.time;
                        if (rm.state == RaceState.Racing) Sfx.Play("Overtake", 0.45f);
                    }
                    else
                    {
                        // Lost a place: knocked sideways + red tint
                        posRt.DOPunchAnchorPos(new Vector2(12f, -6f), 0.28f, 14, 0.8f);
                        posFlash = new Color(1f, 0.3f, 0.3f); posFlashTime = Time.time;
                    }
                }
                lastPosition = pos;
            }
            Color pc = UIFactory.PositionColor(pos);
            float flashAge = Time.time - posFlashTime;
            if (flashAge < 0.5f) pc = Color.Lerp(posFlash, pc, flashAge / 0.5f);
            posNumber.text = pos.ToString();
            posSuffix.text = UIFactory.Ordinal(pos);
            posNumber.color = posSuffix.color = pc;

            if (tower != null && tower.gameObject.activeInHierarchy) tower.Tick(rm, vehicle);
            UpdatePitWall(rm);
        }

        UpdateTyresAndTiming(rm);
        UpdateFlow();
        UpdateRadar();
        UpdateTeamCard(rm);
        // Constructors: remind each driver of his role just after GO
        if (rm != null && rm.state == RaceState.Racing)
        {
            var rid = KartIdentity.For(vehicle);
            if (!roleShown && rm.RaceClock > 2.2f && rid != null && Teams.HasRoles && rid.team >= 0 && rid.IsLocalHuman)
            {
                roleShown = true;
                ShowBanner(rid.IsLead ? "LEAD DRIVER: NO ITEMS, FASTER FLOW" : "WINGMAN: ITEMS TO PROTECT YOUR LEAD", rid.IsLead ? new Color(1f, 0.8f, 0.2f) : new Color(0.4f, 0.85f, 1f), 2.4f);
            }
        }
        else roleShown = false;

        // Item slot
        if (itemHolder != null)
        {
            ItemType shown = itemHolder.isRolling ? itemHolder.rouletteDisplay : itemHolder.currentItem;
            var myId = KartIdentity.For(vehicle);
            bool lead = myId != null && myId.IsLead;
            bool model3d = itemPreview != null && !lead && shown != ItemType.None;
            if (itemPreview != null) itemPreview.Show(shown, itemHolder.isRolling, !lead, ItemColor(shown));
            itemLabel.text = lead ? "<size=70%>LEAD\nDRIVER</size>" : model3d ? $"<size=52%>{ItemLabel(shown).Replace("\n", " ").Replace("- ", "")}</size>" : ItemLabel(shown);
            itemLabel.alignment = model3d ? TextAlignmentOptions.Bottom : TextAlignmentOptions.Center;
            itemLabel.color = model3d ? Color.white : ItemColor(shown);      // outlined white reads on the bright backdrop
            itemCharges.text = !itemHolder.isRolling && itemHolder.currentItem == ItemType.TripleMushroom ? $"x{itemHolder.charges}"
                             : !itemHolder.isRolling && KartItemHolder.Aimable(itemHolder.currentItem) && myId != null && myId.IsLocalHuman
                               ? (itemHolder.Aiming ? "<color=#FFD030>AIM</color>" : "<size=60%>HOLD\nAIM</size>") : "";
            bool rolling = itemHolder.isRolling;
            if (rolling)
            {
                // Slot machine: ticking scale + rainbow / gold border
                float t = Mathf.PingPong(Time.time * 8f, 1f);
                itemBoxRt.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 30f) * 0.04f);
                if (itemRing != null) itemRing.color = Color.Lerp(Color.HSVToRGB(Mathf.Repeat(Time.time * 2.5f, 1f), 0.7f, 1f), new Color(1f, 0.78f, 0.15f), t) * new Color(1f, 1f, 1f, 0.55f);
            }
            else if (wasRolling && itemHolder.currentItem != ItemType.None)
            {
                // Locked in: punch + white flash
                itemBoxRt.DOKill(true);
                itemBoxRt.localScale = Vector3.one;
                itemBoxRt.DOPunchScale(Vector3.one * 0.38f, 0.3f, 8, 0.7f);
                if (itemFlash != null) { itemFlash.DOKill(); itemFlash.color = new Color(1f, 1f, 1f, 0.85f); itemFlash.DOFade(0f, 0.25f); }
            }
            if (!rolling && itemRing != null) itemRing.color = shown != ItemType.None ? new Color(ItemColor(shown).r, ItemColor(shown).g, ItemColor(shown).b, 0.25f) : new Color(1f, 1f, 1f, 0.15f);
            wasRolling = rolling;
            itemBoxImg.color = shown != ItemType.None ? new Color(0.12f, 0.14f, 0.24f, 0.9f) : UIFactory.PanelColor;
        }

        // Hint fades out after a while
        if (hintTimer > 0f)
        {
            hintTimer -= Time.deltaTime;
            var input = vehicle.GetComponent<KartInputHandler>();
            hint.text = input != null && input.enabled ? input.ControlHint : "";
            hint.alpha = Mathf.Clamp01(hintTimer / 2f) * 0.8f;
        }
        else hint.text = "";
    }

    /// Rockets homing on this kart / the EMP drone hunting it: pulsing warning, faster when close.
    void UpdateRadar()
    {
        if (radarRoot == null) return;
        Projectile threat = null; float dist = float.MaxValue;
        foreach (var p in Weapons.Active.Values)
        {
            if (p == null || p.target != vehicle) continue;
            if (p.kind != Weapons.Kind.RedShell && p.kind != Weapons.Kind.EmpDrone) continue;
            float d = Vector3.Distance(p.transform.position, vehicle.transform.position);
            if (p.kind == Weapons.Kind.RedShell && d > 110f) continue;
            if (p.kind == Weapons.Kind.EmpDrone) d = Mathf.Min(d, 60f);   // the drone is always shown
            if (d < dist) { dist = d; threat = p; }
        }
        bool show = threat != null && RaceManager.Instance != null && RaceManager.Instance.state == RaceState.Racing;
        if (radarRoot.gameObject.activeSelf != show) radarRoot.gameObject.SetActive(show);
        if (!show) return;
        var emp = threat as EmpDroneProjectile;
        bool locked = emp != null && emp.Locked;
        bool hasTurbo = itemHolder != null && !itemHolder.isRolling && (itemHolder.currentItem == ItemType.Mushroom || itemHolder.currentItem == ItemType.TripleMushroom);
        radarText.text = emp == null ? "!  ROCKET INCOMING  !"
                       : locked ? (hasTurbo ? "EMP LOCKED  -  TURBO NOW TO DODGE!" : $"EMP LOCKED  {emp.LockLeft:0.0}s")
                       : "!  EMP DRONE HUNTING THE LEADER  !";
        float hz = locked ? 14f : Mathf.Lerp(14f, 4f, Mathf.Clamp01(dist / 110f));
        float a = 0.55f + 0.45f * Mathf.Sin(Time.time * hz * Mathf.PI * 2f);
        radarBg.color = emp != null ? new Color(locked ? 0.85f : 0.1f, locked ? 0.08f : 0.35f, locked ? 0.1f : 0.9f, 0.55f + 0.35f * a) : new Color(0.8f, 0.06f, 0.08f, 0.55f + 0.35f * a);
        foreach (var c in radarChevrons) c.color = new Color(1f, 1f, 1f, a);
        radarRoot.localScale = Vector3.one * (1f + 0.04f * a);
    }

    static Color FlowColor(int i)
    {
        // cyan → yellow → orange → magenta as the meter fills
        float t = i / (float)(KartMomentum.MaxLevel - 1);
        return t < 0.4f ? Color.Lerp(new Color(0.3f, 0.9f, 1f), new Color(1f, 0.9f, 0.2f), t / 0.4f)
             : t < 0.75f ? Color.Lerp(new Color(1f, 0.9f, 0.2f), new Color(1f, 0.45f, 0.1f), (t - 0.4f) / 0.35f)
             : Color.Lerp(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.25f, 0.95f), (t - 0.75f) / 0.25f);
    }

    void UpdateFlow()
    {
        if (flowRoot == null) return;
        var m = vehicle.GetComponent<KartMomentum>();
        if (m == null || vehicle.remoteControlled) { flowRoot.gameObject.SetActive(false); return; }   // remote team-mate: his FLOW runs on his machine
        flowRoot.gameObject.SetActive(true);
        float lvl = m.Level;
        int whole = m.WholeLevel;
        for (int i = 0; i < flowSegs.Length; i++)
        {
            Color c = FlowColor(i);
            float fill = Mathf.Clamp01(lvl - i);
            flowSegs[i].color = fill >= 1f ? c : new Color(c.r, c.g, c.b, 0.12f + 0.45f * fill);
        }
        bool max = m.IsMax;
        float pulse = max ? 1f + Mathf.Sin(Time.time * 10f) * 0.06f : 1f;
        flowRoot.localScale = Vector3.one * pulse;
        flowLabel.text = max ? "MAX FLOW  <size=75%>+10% SPEED</size>"
                       : whole > 0 ? $"FLOW {whole}  <size=75%>+{whole}% SPEED</size>" : "FLOW  <size=70%><color=#FFFFFFAA>drive clean to speed up</color></size>";
        flowLabel.color = whole > 0 ? FlowColor(Mathf.Max(0, whole - 1)) : Color.white;

        // Pop: level up / levels lost
        if (whole > flowShownLevel && whole > 0)
        {
            flowPop.text = max ? "MAX!" : $"+{whole}%"; flowPop.color = FlowColor(whole - 1); flowPopShown = Time.time;
            if (KartIdentity.For(vehicle).IsLocalHuman) Sfx.Play("RouletteTick", 0.5f);
            var seg = flowSegs[whole - 1].transform;
            seg.DOKill(true); seg.localScale = Vector3.one;
            seg.DOPunchScale(Vector3.one * 0.35f, 0.2f, 6);
        }
        // MAX FLOW: a cyan-gold wave travels along the segments
        if (max)
            for (int i = 0; i < flowSegs.Length; i++)
                flowSegs[i].color = Color.Lerp(new Color(0.16f, 0.77f, 1f), new Color(1f, 0.78f, 0.15f), 0.5f + 0.5f * Mathf.Sin(Time.time * 9f - i * 0.7f));
        if (m.LastDelta < -0.9f && m.LastDeltaTime > flowPopShown && Time.time - m.LastDeltaTime < 0.1f)
        { flowPop.text = $"-{Mathf.RoundToInt(-m.LastDelta)} FLOW"; flowPop.color = new Color(1f, 0.35f, 0.3f); flowPopShown = Time.time; }
        flowShownLevel = whole;
        float age = Time.time - flowPopShown;
        flowPop.alpha = age < 1.2f ? Mathf.Clamp01(1.4f - age) : 0f;
    }

    /// Relay: this player is on the pit wall while the team-mate drives.
    void UpdatePitWall(RaceManager rm)
    {
        if (pitWallText == null) return;
        // Constructors: finished, watching the team-mate
        // Finished: watching the team-mate or an online friend still racing
        if (!RelayRace.Active && HomeKart != null && HomeKart != vehicle && Constructors.Watched(HomeKart) == vehicle)
        {
            bool mate = Constructors.Active && Constructors.MateOf(HomeKart) == vehicle;
            pitWallText.text = $"{(mate ? "WATCHING YOUR TEAM-MATE" : "WATCHING")}  <color=#FFFFFF>{KartIdentity.For(vehicle).displayName.ToUpper()}</color>\n"
                             + "<size=62%><color=#FFFFFFCC>Y / TRIANGLE / C: next driver / your kart</color></size>";
            return;
        }
        bool wall = RelayRace.Active && HomeKart != null && HomeKart != vehicle && rm.state == RaceState.Racing;
        if (!wall) { pitWallText.text = ""; return; }
        var input = HomeKart.GetComponent<KartInputHandler>();
        string key = input != null ? input.PitButton : "Y / TRIANGLE";
        int left = RelayRace.Instance.StintLeft(vehicle);
        bool callable = KartIdentity.For(vehicle).isLocal;
        pitWallText.text = $"ON THE PIT WALL  -  <color=#FFFFFF>{KartIdentity.For(vehicle).displayName.ToUpper()}</color> IS DRIVING\n"
                         + $"<size=62%><color=#FFFFFFCC>your stint starts in max {left} lap{(left == 1 ? "" : "s")}"
                         + (callable ? $"   -   {key}: call him in" : "   -   hold talk to radio your team-mate") + "</color></size>";
    }

    string BuildStandings(RaceManager rm)
    {
        var sb = new StringBuilder();
        var list = rm.Standings;
        var timing = RaceTiming.Instance;
        bool pits = PitLane.Current != null;
        for (int i = 0; i < list.Count && i < 8; i++)
        {
            var k = list[i];
            if (k == null) continue;
            var id = KartIdentity.For(k);
            string hex = ColorUtility.ToHtmlStringRGB(id.isHuman ? id.color : new Color(0.85f, 0.85f, 0.9f));
            bool me = k == vehicle;
            string name = id.displayName.Length > 9 ? id.displayName.Substring(0, 9) : id.displayName;
            if (me) sb.Append("<b>");
            string teamBar = id.team >= 0 ? $"<color=#{Teams.Hex(id.team)}><b>|</b></color>" : " ";
            sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(UIFactory.PositionColor(i + 1))}>{i + 1}</color> {teamBar}<color=#{hex}>{name}</color>");
            // tyre compound (F1 timing tower)
            if (pits) sb.Append($"<pos=62%><color=#{Tyres.Hex(k.tyreCompound)}>{Tyres.Get(k.tyreCompound).letter}</color>");
            // gap to the leader / PIT
            var pit = k.GetComponent<PitStop>();
            bool inPit = (pit != null && pit.InPitLane) || k.remoteInPit;
            var lt = rm.GetLap(k);
            string gap = "";
            if (inPit) gap = "<color=#FFD030>PIT</color>";
            else if (lt != null && lt.finished) gap = "<color=#9AFFA0>FIN</color>";
            else if (i == 0) gap = "<size=80%>LEADER</size>";
            else if (timing != null)
            {
                int down = timing.LapsDown(k, list[0]);
                float g = timing.GapTo(k, list[0]);
                gap = down > 0 ? $"+{down} LAP" : float.IsNaN(g) ? "" : RaceTiming.FormatGap(Mathf.Max(0f, g));
            }
            if (timing != null && timing.FastestKart == k) gap += " <color=#C070FF>FL</color>";
            sb.Append($"<pos=72%>{gap}");
            if (me) sb.Append("</b>");
            sb.Append('\n');
        }
        return sb.ToString();
    }

    // ── Qualifying HUD ─────────────────────────────────────────
    void BuildQualiHud()
    {
        qualiRoot = UIFactory.Rect("Qualifying", container);
        qualiRoot.anchorMin = qualiRoot.anchorMax = qualiRoot.pivot = new Vector2(0.5f, 0.5f);
        var head = UIFactory.Text("Head", qualiRoot, "QUALIFYING", 30, new Color(0.75f, 0.45f, 1f), TextAlignmentOptions.Top).Outlined(0.15f);
        head.fontStyle = FontStyles.Bold | FontStyles.Italic;
        qualiHead = head;
        head.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(1100f, 40f));
        qualiTimer = UIFactory.Text("Timer", qualiRoot, "", 96, Color.white, TextAlignmentOptions.Top).Outlined(0.22f);
        qualiTimer.fontStyle = FontStyles.Bold | FontStyles.Italic;
        qualiTimer.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(700f, 110f));
        qualiStatus = UIFactory.Text("Status", qualiRoot, "", 34, Color.white, TextAlignmentOptions.Top).Outlined(0.18f);
        qualiStatus.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(900f, 50f));
        qualiBoard = UIFactory.Text("Board", qualiRoot, "", 25, Color.white, TextAlignmentOptions.TopLeft, false).Outlined(0.18f);
        qualiBoard.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 60f), new Vector2(470f, 420f));
        qualiBoard.lineSpacing = 6f;
        qualiSpeed = UIFactory.Text("Speed", qualiRoot, "", 84, Color.white, TextAlignmentOptions.BottomRight).Outlined(0.22f);
        qualiSpeed.fontStyle = FontStyles.Bold | FontStyles.Italic;
        qualiSpeed.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(360f, 100f));
        qualiRoot.gameObject.SetActive(false);
    }

    void UpdateQualiHud()
    {
        var q = QualifyingSession.Instance;
        if (q == null || vehicle == null) return;
        var me = q.LocalEntry(vehicle);
        // where am I: WARM-UP > TIMED LAP > DONE (the current step lit, the others dim)
        if (qualiHead != null && me != null)
        {
            int step = me.status == QualifyingSession.Status.OutLap ? 0 : me.status == QualifyingSession.Status.Flying ? 1 : 2;
            string S(int i, string t) => i == step ? $"<color=#FFFFFF><b>{t}</b></color>" : $"<color=#FFFFFF55>{t}</color>";
            qualiHead.text = $"<color=#C070FF>QUALIFYING</color>   {S(0, "1 WARM-UP")}  <color=#FFFFFF55>-</color>  {S(1, "2 TIMED LAP")}  <color=#FFFFFF55>-</color>  {S(2, "3 GRID")}";
        }
        qualiSpeed.text = $"{Mathf.RoundToInt(vehicle.currentSpeedKmh)}<size=40%> km/h</size>";
        if (me != null)
        {
            switch (me.status)
            {
                case QualifyingSession.Status.OutLap:
                    qualiTimer.text = "-:--.---";
                    qualiStatus.text = q.Elapsed < QualifyingSession.IntroSeconds ? "GET READY..." : "GET UP TO SPEED  -  THE CLOCK STARTS AT THE LINE";
                    qualiStatus.color = Color.white; break;
                case QualifyingSession.Status.Flying:
                    qualiTimer.text = UIFactory.FormatTime(me.time);
                    // Projected lap from the distance covered so far → "on pace for P#"
                    var path = AIWaypointPath.Get(); var rmq = RaceManager.Instance;
                    float frac = path != null && lapTracker != null && rmq != null ? Mathf.Repeat(lapTracker.DistanceAlongPath - rmq.FinishLineDistance, path.TotalLength) / path.TotalLength : 0f;
                    if (frac > 0.12f && frac < 0.98f)
                    {
                        float projected = me.time / frac;
                        int live = 1; foreach (var e in q.entries) if (e != me && QualifyingSession.Ranked(e) < projected) live++;
                        qualiStatus.text = $"ON PACE FOR <color=#FFD030>P{live}</color>";
                    }
                    else qualiStatus.text = "PUSH!";
                    qualiStatus.color = Color.white; break;
                case QualifyingSession.Status.Done:
                    qualiTimer.text = UIFactory.FormatTime(me.time);
                    qualiStatus.text = $"<color=#C070FF>P{q.Position(me)}</color>  -  WAITING FOR THE OTHERS"; break;
                default:
                    qualiTimer.text = "NO TIME";
                    qualiStatus.text = "YOU START AT THE BACK"; break;
            }
        }
        qualiBoardTimer -= Time.unscaledDeltaTime;
        if (qualiBoardTimer > 0f) return;
        qualiBoardTimer = 0.2f;
        var list = new List<QualifyingSession.Entry>(q.entries);
        list.Sort((a, b) => QualifyingSession.Ranked(a).CompareTo(QualifyingSession.Ranked(b)));
        var sb = new StringBuilder("<color=#C070FF><b>LIVE TIMES</b></color>\n");
        for (int i = 0; i < list.Count && i < 10; i++)
        {
            var e = list[i];
            string hex = ColorUtility.ToHtmlStringRGB(e.color);
            string t = e.status switch
            {
                QualifyingSession.Status.Done => UIFactory.FormatTime(e.time),
                QualifyingSession.Status.Simulated => UIFactory.FormatTime(e.time) + " <size=70%><color=#888899>CPU</color></size>",
                QualifyingSession.Status.Flying => $"<i><color=#FFD030>{UIFactory.FormatTime(e.time)}</color></i>",
                QualifyingSession.Status.OutLap => "<color=#AAAAAA>out lap</color>",
                _ => "<color=#FF7060>no time</color>"
            };
            bool mine = me != null && e == me;
            sb.Append($"{(mine ? "<b>" : "")}<color=#{ColorUtility.ToHtmlStringRGB(UIFactory.PositionColor(i + 1))}>{i + 1}</color>  <color=#{hex}>{e.name}</color><pos=55%>{t}{(mine ? "</b>" : "")}\n");
        }
        qualiBoard.text = sb.ToString();
    }

    // ── Pit tyre window ────────────────────────────────────────
    void BuildPitWindow()
    {
        var bg = UIFactory.Panel("PitWindow", content, new Color(0.04f, 0.05f, 0.09f, 0.94f));
        pitWindow = bg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1260f, 560f));
        var stripe = UIFactory.Panel("Stripe", bg.transform, UIFactory.AccentColor);
        stripe.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1260f, 8f));
        pitWinTitle = UIFactory.Text("Title", bg.transform, "PIT STOP  -  CHOOSE YOUR TYRES", 52, Color.white, TextAlignmentOptions.Top).Outlined(0.15f);
        pitWinTitle.fontStyle = FontStyles.Bold | FontStyles.Italic;
        pitWinTitle.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(1200f, 64f));
        pitWinInfo = UIFactory.Text("Info", bg.transform, "", 28, new Color(1f, 1f, 1f, 0.8f), TextAlignmentOptions.Top);
        pitWinInfo.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(1200f, 40f));
        for (int c = 0; c < 3; c++)
        {
            var spec = Tyres.Get((TyreCompound)c);
            var card = UIFactory.Panel("Card" + c, bg.transform, new Color(0.12f, 0.13f, 0.2f, 1f));
            tyreCardBg[c] = card;
            tyreCards[c] = card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((c - 1) * 400f, -30f), new Vector2(370f, 300f));
            var ring = UIFactory.Panel("Ring", card.transform, spec.color);
            ring.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(96f, 96f));
            var hole = UIFactory.Panel("Hole", ring.transform, new Color(0.06f, 0.06f, 0.08f, 1f));
            hole.rectTransform.Stretch(12f);
            var letter = UIFactory.Text("Letter", ring.transform, spec.letter.ToString(), 48, spec.color);
            letter.fontStyle = FontStyles.Bold;
            letter.rectTransform.Stretch();
            tyreCardText[c] = UIFactory.Text("Text", card.transform, "", 26, Color.white, TextAlignmentOptions.Top, false);
            tyreCardText[c].rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(340f, 170f));
            tyreCardText[c].enableAutoSizing = true; tyreCardText[c].fontSizeMin = 16; tyreCardText[c].fontSizeMax = 26;
            var badge = UIFactory.Panel("Suggested", card.transform, UIFactory.AccentColor);
            badge.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(220f, 40f));
            var bt = UIFactory.Text("Label", badge.transform, "SUGGESTED", 24, new Color(0.08f, 0.08f, 0.1f));
            bt.fontStyle = FontStyles.Bold;
            bt.rectTransform.Stretch();
            tyreCardBadge[c] = badge.gameObject;
        }
        pitWinFooter = UIFactory.Text("Footer", bg.transform, "", 26, new Color(1f, 0.85f, 0.2f), TextAlignmentOptions.Bottom, false);
        pitWinFooter.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(1200f, 40f));
        pitWindow.gameObject.SetActive(false);
    }

    void UpdatePitWindow(PitStop pit)
    {
        var q = QualifyingSession.Instance;
        bool start = q != null && q.ChoosingStartTyres && q.StartChoice.ContainsKey(vehicle);
        bool show = start || (pit != null && pit.phase == PitStop.Phase.Choosing);
        if (pitWindow.gameObject.activeSelf != show)
        {
            pitWindow.gameObject.SetActive(show);
            if (show) { pitWindow.localScale = Vector3.one * 0.85f; pitWindow.DOKill(); pitWindow.DOScale(1f, 0.25f).SetEase(Ease.OutBack); }
        }
        if (!show) return;
        pitWinTitle.text = start ? "START TYRES  -  YOUR RACE STRATEGY" : "PIT STOP  -  CHOOSE YOUR TYRES";
        if (start) { UpdateStartTyreWindow(q); return; }

        int lapsLeft = pit.LapsToGo;
        var cur = Tyres.Get(vehicle.tyreCompound);
        pitWinInfo.text = $"{lapsLeft} LAP{(lapsLeft == 1 ? "" : "S")} TO GO";
        for (int c = 0; c < 3; c++)
        {
            var spec = Tyres.Get((TyreCompound)c);
            float life = 1f / spec.wearPerLap;
            bool lasts = life >= lapsLeft + 0.1f;
            int pace = c == 0 ? 3 : c == 1 ? 2 : 1;
            int dur = c == 0 ? 1 : c == 1 ? 2 : 3;
            string Bars(int n) => $"<color=#FFD030>{new string('|', n * 4)}</color><color=#FFFFFF33>{new string('|', (3 - n) * 4)}</color>";
            tyreCardText[c].text = $"<b><size=120%><color=#{Tyres.Hex((TyreCompound)c)}>{spec.name}</color></size></b>\n" +
                                   $"SPEED  {Bars(pace)}\nLASTS  {Bars(dur)}\n" +
                                   (lasts ? "<color=#7CFF7C>TO THE FLAG</color>" : "<color=#FF7060>+1 STOP</color>");
            bool sel = pit.ChoiceIndex == c;
            tyreCardBg[c].color = sel ? new Color(0.22f, 0.24f, 0.38f, 1f) : new Color(0.12f, 0.13f, 0.2f, 1f);
            float target = sel ? 1.08f : 0.94f;
            tyreCards[c].localScale = Vector3.Lerp(tyreCards[c].localScale, Vector3.one * target, Time.unscaledDeltaTime * 14f);
            tyreCardBadge[c].SetActive((int)pit.Suggested == c);
        }
        var input = vehicle.GetComponent<KartInputHandler>();
        string confirm = input != null ? input.ConfirmButton : "A";
        pitWinFooter.text = $"STEER: CHOOSE      {confirm}: CONFIRM      {Mathf.CeilToInt(Mathf.Max(0f, pit.ChoiceTimeLeft))}";
    }

    /// After qualifying: pick the starting set. Shows the team-mate's pick so the team can split strategies.
    void UpdateStartTyreWindow(QualifyingSession q)
    {
        var rm = RaceManager.Instance;
        int laps = rm != null ? rm.totalLaps : 3;
        int pick = q.StartChoice[vehicle];
        string mateLine = "";
        var mate = Teams.On ? Constructors.MateOf(vehicle) : null;
        if (mate != null)
        {
            var mc = q.StartTyreOf(mate);
            mateLine = $"   -   TEAM-MATE {KartIdentity.For(mate).displayName.ToUpper()}: <color=#{Tyres.Hex(mc)}>{Tyres.Get(mc).name}</color>";
        }
        pitWinInfo.text = $"{laps} LAPS   -   NO SET LASTS THE WHOLE RACE{mateLine}";
        for (int c = 0; c < 3; c++)
        {
            var spec = Tyres.Get((TyreCompound)c);
            float life = 1f / spec.wearPerLap;
            int stops = Mathf.Max(0, Mathf.CeilToInt(laps / Mathf.Max(0.5f, life) - 0.05f) - 1);
            int pace = c == 0 ? 3 : c == 1 ? 2 : 1;
            int dur = c == 0 ? 1 : c == 1 ? 2 : 3;
            string Bars(int n) => $"<color=#FFD030>{new string('|', n * 4)}</color><color=#FFFFFF33>{new string('|', (3 - n) * 4)}</color>";
            tyreCardText[c].text = $"<b><size=120%><color=#{Tyres.Hex((TyreCompound)c)}>{spec.name}</color></size></b>\n" +
                                   $"SPEED  {Bars(pace)}\nLASTS  {Bars(dur)}\n" +
                                   $"<color=#FFD030>{stops} STOP{(stops == 1 ? "" : "S")}</color>";
            bool sel = pick == c;
            tyreCardBg[c].color = sel ? new Color(0.22f, 0.24f, 0.38f, 1f) : new Color(0.12f, 0.13f, 0.2f, 1f);
            tyreCards[c].localScale = Vector3.Lerp(tyreCards[c].localScale, Vector3.one * (sel ? 1.08f : 0.94f), Time.unscaledDeltaTime * 14f);
            tyreCardBadge[c].SetActive(mate != null && (int)q.StartTyreOf(mate) == c);
        }
        var input = vehicle.GetComponent<KartInputHandler>();
        string confirm = input != null ? input.ConfirmButton : "A";
        pitWinFooter.text = q.StartConfirmed.Contains(vehicle)
            ? $"<color=#7CFF7C>LOCKED IN</color>      {Mathf.CeilToInt(Mathf.Max(0f, q.StartChoiceLeft))}"
            : $"STEER: CHOOSE      {confirm}: CONFIRM      {Mathf.CeilToInt(Mathf.Max(0f, q.StartChoiceLeft))}";
    }

    // ── Tyres, pit stop, gaps, DRS ─────────────────────────────
    void UpdateTyresAndTiming(RaceManager rm)
    {
        var timing = RaceTiming.Instance;
        if (timing != null && timingSubscribed != timing)
        {
            if (timingSubscribed != null) { timingSubscribed.OnFastestLap -= HandleFastestLap; timingSubscribed.OnDrsOpen -= HandleDrs; }
            timing.OnFastestLap += HandleFastestLap;
            timing.OnDrsOpen += HandleDrs;
            timingSubscribed = timing;
        }

        bool pits = PitLane.Current != null;
        var pit = vehicle.GetComponent<PitStop>();
        var inputH = vehicle.GetComponent<KartInputHandler>();
        string pitKey = inputH != null ? inputH.PitButton : "Y / TRIANGLE";
        bool racing = lapTracker == null || !lapTracker.finished;
        tyreCard.gameObject.SetActive(pits && racing);
        float life = 1f - vehicle.tireWear;
        int toGo = rm != null && lapTracker != null ? Mathf.Max(0, rm.totalLaps - lapTracker.currentLap) : 0;
        if (pits && racing)
        {
            var spec = Tyres.Get(vehicle.tyreCompound);
            Color lifeCol = life > 0.5f ? new Color(0.35f, 1f, 0.45f) : life > 0.25f ? new Color(1f, 0.8f, 0.2f) : new Color(1f, 0.3f, 0.25f);
            tyreStripe.color = spec.color;
            tyreLetter.text = spec.letter.ToString();
            tyreLetter.color = spec.color;
            tyreLifeRing.fillAmount = Mathf.Lerp(tyreLifeRing.fillAmount, Mathf.Max(0.02f, life), Time.deltaTime * 8f);
            tyreLifeRing.color = spec.color;
            tyreName.text = $"{spec.name.ToUpper()} TYRES";
            tyreName.color = spec.color;
            tyreLife.text = $"{Mathf.RoundToInt(life * 100f)}%";
            tyreLife.color = lifeCol;
            float segs = life * wearSegs.Length;
            for (int i = 0; i < wearSegs.Length; i++)
            {
                float f = Mathf.Clamp01(segs - i);
                wearSegs[i].color = f > 0f ? new Color(lifeCol.r, lifeCol.g, lifeCol.b, 0.25f + 0.75f * f) : new Color(1f, 1f, 1f, 0.1f);
            }
            // Engineer numbers in words
            float lapS = rm != null && rm.GetLap(vehicle) != null && rm.GetLap(vehicle).bestLapTime > 1f ? rm.GetLap(vehicle).bestLapTime : 50f;
            float loss = Tyres.LapLoss(vehicle.tyreCompound, vehicle.tireWear, lapS);
            float setLaps = life / Mathf.Max(0.01f, spec.wearPerLap);
            bool makesIt = setLaps + 0.2f >= toGo;
            bool boxNow = setLaps < 0.6f || vehicle.punctured;
            int boxIn = Mathf.Max(1, Mathf.RoundToInt(setLaps));
            if (toGo <= 0) tyreVerdict.text = "";
            else if (makesIt && !vehicle.punctured) tyreVerdict.text = "<color=#3DFF6A>TO THE FLAG</color>";
            else if (boxNow) tyreVerdict.text = $"<color=#FF5040>BOX NOW</color>";
            else tyreVerdict.text = $"<color=#FFB020>BOX IN {boxIn} LAP{(boxIn == 1 ? "" : "S")}</color>";
            bool showKey = toGo > 0 && (!makesIt || vehicle.punctured) && pit != null && pit.phase == PitStop.Phase.None;
            tyrePitKey.text = showKey ? pitKey : "";
            tyrePitKeyBg.enabled = showKey;
            // State chip
            int heat = Tyres.HeatState(vehicle.tyreCompound, vehicle.tyreHeat);
            string st; Color stc;
            if (vehicle.punctured) { st = "PUNCTURE"; stc = new Color(1f, 0.25f, 0.2f); }
            else if (heat < 0) { st = "COLD"; stc = new Color(0.4f, 0.75f, 1f); }
            else if (heat > 0) { st = "HOT"; stc = new Color(1f, 0.4f, 0.2f); }
            else if (life < 0.3f) { st = "WORN"; stc = new Color(1f, 0.3f, 0.25f); }
            else if (loss < 0.15f) { st = "NEW"; stc = new Color(0.35f, 1f, 0.45f); }
            else { st = "OK"; stc = new Color(1f, 1f, 1f, 0.7f); }
            bool flash = vehicle.punctured || heat != 0 || life < 0.3f;
            float k = flash ? 0.55f + 0.45f * Mathf.Sin(Time.time * 8f) : 1f;
            tyreStateBg.color = new Color(stc.r, stc.g, stc.b, 0.28f * k + 0.1f);
            tyreStateText.text = st; tyreStateText.color = stc;
            if (vehicle.punctured || heat != 0)
                tyreLifeRing.color = Color.Lerp(spec.color, vehicle.punctured || heat > 0 ? new Color(1f, 0.25f, 0.15f) : new Color(0.4f, 0.7f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.time * 8f));
        }

        // Pit status / advice: one card, one message
        PitTone tone = PitTone.Info; string icon = "PIT", title = null, sub = null, key = null;
        if (pits && pit != null && racing)
        {
            switch (pit.phase)
            {
                case PitStop.Phase.Requested:
                    if (vehicle.punctured) { tone = PitTone.Danger; icon = "!"; title = "PUNCTURE - LIMP IN"; sub = "Pit this lap"; }
                    else if (pit.Forced) { tone = PitTone.Call; icon = "BOX"; title = "MANDATORY STOP"; sub = "The crew drives you in"; }
                    else { tone = PitTone.Call; icon = "BOX"; title = "BOX BOX - THIS LAP"; sub = "Keep driving to the pit entry"; key = $"{pitKey}\n<size=80%>CANCEL</size>"; }
                    break;
                case PitStop.Phase.Entering:
                    tone = PitTone.Info; icon = "PIT";
                    title = pit.StackWait > 0.05f ? "DOUBLE STACK" : "PIT LANE";
                    sub = pit.StackWait > 0.05f ? "Your team-mate is in the box" : "Limiter on - auto drive";
                    break;
                case PitStop.Phase.Choosing: tone = PitTone.Info; icon = "PIT"; title = "IN THE BOX"; sub = "Pick your new tyres"; break;
                case PitStop.Phase.Stopped:
                    if (pit.WaitingRelease) { tone = PitTone.Go; icon = "GO"; title = "GO GO GO!"; sub = $"Accelerate now  -  stop {pit.StopClock:0.00} s"; key = "ACCELERATE"; }
                    else if (!pit.ComboActive) { tone = PitTone.Danger; icon = "STOP"; title = $"CREW WORKING  {pit.StopClock:0.0} s"; sub = "Accelerate on green"; }
                    break;
                case PitStop.Phase.Exiting:
                    tone = PitTone.Go; icon = Tyres.Get(vehicle.tyreCompound).letter.ToString();
                    title = $"NEW {Tyres.Get(vehicle.tyreCompound).name.ToUpper()}S";
                    sub = "Cold tyres - drift to warm them";
                    break;
                default:
                {
                    float into = 0f;
                    var path = AIWaypointPath.Get();
                    if (path != null && lapTracker != null && rm != null)
                        into = Mathf.Repeat(lapTracker.DistanceAlongPath - rm.FinishLineDistance, path.TotalLength) / path.TotalLength;
                    bool approaching = into > 0.72f;
                    if (SafetyCar.Active)
                    { tone = PitTone.Vsc; icon = "VSC"; title = $"SAFETY CAR  {SafetyCar.TimeLeft:0} s"; sub = $"Max {SafetyCar.LimitKmh:0} km/h - the pit lane is faster now: cheap stop?"; key = $"{pitKey}\n<size=80%>BOX</size>"; }
                    else if (vehicle.tireWear > 0.85f)
                    { tone = PitTone.Danger; icon = "!"; title = "BOX NOW - TYRES GONE"; sub = $"At 0% the kart crawls at {VehicleController.DeadTyreKmh:0} km/h"; key = $"{pitKey}\n<size=80%>BOX</size>"; }
                    else if (vehicle.tireWear > 0.7f)
                    { tone = PitTone.Call; icon = "!"; title = "TYRES WORN"; sub = "Puncture risk"; key = $"{pitKey}\n<size=80%>BOX</size>"; }
                    else if (pit.MandatoryPending && (approaching || rm.RaceClock < 10f))
                    { tone = PitTone.Call; icon = "BOX"; title = "PIT STOP REQUIRED"; sub = "Box at the end of this lap"; key = $"{pitKey}\n<size=80%>BOX</size>"; }
                    else if (approaching && vehicle.tireWear > 0.4f)
                    {
                        float lapS2 = lapTracker != null && lapTracker.bestLapTime > 1f ? lapTracker.bestLapTime : 50f;
                        float gain = Tyres.FreshGain(vehicle.tyreCompound, vehicle.tireWear, TyreCompound.Soft, lapS2);
                        tone = PitTone.Info; icon = "BOX?"; title = "BOX THIS LAP?"; sub = $"New softs would be {gain:0.0} s per lap faster"; key = $"{pitKey}\n<size=80%>BOX</size>";
                    }
                    break;
                }
            }
        }
        SetPitCard(tone, icon, title, sub, key);
        UpdatePitWindow(pit);
        UpdatePitCombo(pit);

        // Gaps to the karts around me
        if (timing != null && rm != null && gapText.gameObject.activeSelf)
        {
            var list = rm.Standings;
            int i = -1;
            for (int j = 0; j < list.Count; j++) if (list[j] == vehicle) { i = j; break; }
            string g = "";
            if (i > 0) { float a = timing.GapTo(vehicle, list[i - 1]); if (!float.IsNaN(a)) g += $"<color=#FF8A70>{KartIdentity.For(list[i - 1]).displayName}  {Mathf.Max(0f, a):0.0}s</color>"; }
            if (i >= 0 && i < list.Count - 1) { float b = timing.GapTo(list[i + 1], vehicle); if (!float.IsNaN(b)) g += $"\n<color=#80E0FF>{KartIdentity.For(list[i + 1]).displayName}  {Mathf.Max(0f, b):0.0}s</color>"; }
            gapText.text = lapTracker != null && lapTracker.finished ? "" : g;
        }

        bool drs = timing != null && timing.DrsOpen(vehicle);
        bool armed = timing != null && timing.DrsArmed(vehicle);
        drsText.gameObject.SetActive(drs || armed);
        drsText.color = drs ? new Color(0.3f, 1f, 0.45f) : new Color(1f, 1f, 1f, 0.45f);
    }

    void HandleFastestLap(VehicleController k, float time)
    {
        if (k == vehicle) ShowBanner($"FASTEST LAP  {UIFactory.FormatTime(time)}", new Color(0.75f, 0.45f, 1f), 1.8f);
    }

    void HandleDrs(VehicleController k)
    {
        if (k == vehicle) { ShowBanner("DRS!", new Color(0.3f, 1f, 0.45f), 0.8f); Sfx.Play("BoostPad", 0.5f); }
    }

    // ── Pit combo, fighting-game style: move notation in the middle of the screen ──
    // ↓ → + A   »   ← ← + X : arrows in dark keys, attack buttons as coloured diamonds (device colours),
    // the current input pulses, landed ones light up, a break shakes the row red. No clock: a stopwatch
    // counts the stop, which only ends when the combo is landed.
    const int ComboSlots = 10;
    RectTransform comboPanel, comboRow;
    readonly RectTransform[] comboIcon = new RectTransform[ComboSlots];
    readonly Image[] comboFace = new Image[ComboSlots], comboGlow = new Image[ComboSlots], comboArrow = new Image[ComboSlots];
    readonly TextMeshProUGUI[] comboLabel = new TextMeshProUGUI[ComboSlots];
    readonly TextMeshProUGUI[] comboPlus = new TextMeshProUGUI[ComboSlots];
    TextMeshProUGUI comboTitle, comboHint, comboClock, comboHits;
    int comboSerial = -1, comboLastDone, comboLastBreaks;
    float comboResultUntil;

    void BuildPitCombo()
    {
        var bg = UIFactory.Panel("PitCombo", content, new Color(0.03f, 0.03f, 0.07f, 0.9f));
        comboPanel = bg.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(1040f, 270f));
        foreach (var (y, h, c) in new[] { (1f, 10f, KWTheme.Gold), (0f, 4f, new Color(1f, 0.3f, 0.2f)) })
        {
            var band = UIFactory.Panel("Band", bg.transform, c);
            band.rectTransform.Place(new Vector2(0.5f, y), new Vector2(0.5f, y), Vector2.zero, new Vector2(1040f, h));
        }
        comboTitle = UIFactory.Text("Title", bg.transform, "PIT COMBO!", 54, KWTheme.Gold, TextAlignmentOptions.TopLeft).Outlined(0.22f);
        comboTitle.fontStyle = FontStyles.Bold | FontStyles.Italic;
        if (KWTheme.Display != null) comboTitle.font = KWTheme.Display;
        comboTitle.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -16f), new Vector2(520f, 70f));
        comboClock = UIFactory.Text("Clock", bg.transform, "", 44, Color.white, TextAlignmentOptions.TopRight).Outlined(0.15f);
        comboClock.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -22f), new Vector2(220f, 56f));
        comboHits = UIFactory.Text("Hits", bg.transform, "", 40, new Color(1f, 0.45f, 0.25f), TextAlignmentOptions.TopRight).Outlined(0.2f);
        comboHits.fontStyle = FontStyles.Bold | FontStyles.Italic;
        comboHits.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-260f, -24f), new Vector2(260f, 56f));
        comboRow = UIFactory.Rect("Row", bg.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(1000f, 120f));
        for (int i = 0; i < ComboSlots; i++)
        {
            var icon = UIFactory.Rect("Input" + i, comboRow).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f));
            comboIcon[i] = icon;
            var glow = UIFactory.Panel("Glow", icon, new Color(1f, 0.8f, 0.2f, 0f), false);
            glow.sprite = KWTheme.Circle;
            glow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(122f, 122f));
            comboGlow[i] = glow;
            var face = UIFactory.Panel("Face", icon, Color.white, false);
            face.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
            comboFace[i] = face;
            var arrow = UIFactory.Panel("Arrow", icon, Color.white, false);
            arrow.sprite = MenuUI.Triangle;
            arrow.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));
            comboArrow[i] = arrow;
            comboLabel[i] = UIFactory.Text("Label", icon, "", 34, KWTheme.OnAccent).Outlined(0f);
            comboLabel[i].fontStyle = FontStyles.Bold;
            comboLabel[i].enableAutoSizing = true; comboLabel[i].fontSizeMin = 14; comboLabel[i].fontSizeMax = 34;
            comboLabel[i].rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 50f));
            comboPlus[i] = UIFactory.Text("Plus", comboRow, "", 46, new Color(1f, 1f, 1f, 0.7f)).Outlined(0.15f);
            comboPlus[i].fontStyle = FontStyles.Bold | FontStyles.Italic;
            comboPlus[i].rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70f, 70f));
        }
        comboHint = UIFactory.Text("Hint", bg.transform, "", 24, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Bottom);
        comboHint.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1000f, 30f));
        comboHint.enableAutoSizing = true; comboHint.fontSizeMin = 14; comboHint.fontSizeMax = 22;
        comboPanel.gameObject.SetActive(false);
    }

    /// Lays out the notation for a new combo: inputs, "+" before each attack button, "»" between moves.
    void LayoutCombo(PitStop pit)
    {
        int n = Mathf.Min(pit.Combo.Count, ComboSlots);
        const float step = 98f, gap = 56f, plusGap = 34f;
        int attacks = 0;
        for (int i = 0; i < n; i++) if (pit.Combo[i] == PitStop.ComboKey.Punch || pit.Combo[i] == PitStop.ComboKey.Kick) attacks++;
        float width = n * step + (pit.ComboMoveStarts.Count - 1) * gap + attacks * plusGap;
        float x = -width * 0.5f + step * 0.5f;
        for (int i = 0; i < ComboSlots; i++)
        {
            bool on = i < n;
            comboIcon[i].gameObject.SetActive(on);
            comboPlus[i].gameObject.SetActive(false);
            if (!on) continue;
            bool attack = pit.Combo[i] == PitStop.ComboKey.Punch || pit.Combo[i] == PitStop.ComboKey.Kick;
            bool newMove = i > 0 && pit.ComboMoveStarts.Contains(i);
            // "+" before the attack button of a move, "»" between two moves
            float extra = newMove ? gap : attack ? plusGap : 0f;
            x += extra;
            if (extra > 0f)
            {
                comboPlus[i].gameObject.SetActive(true);
                comboPlus[i].text = newMove ? "»" : "+";
                comboPlus[i].rectTransform.anchoredPosition = new Vector2(x - (step + extra) * 0.5f, 0f);
            }
            comboIcon[i].anchoredPosition = new Vector2(x, 0f);
            comboIcon[i].localScale = Vector3.one * 0.6f;
            comboIcon[i].DOKill(); comboIcon[i].DOScale(0.9f, 0.25f).SetEase(Ease.OutBack).SetDelay(i * 0.04f);
            x += step;
        }
    }

    void UpdatePitCombo(PitStop pit)
    {
        if (comboPanel == null) return;
        bool active = pit != null && pit.ComboActive;
        bool inCombo = pit != null && pit.phase == PitStop.Phase.Stopped && pit.Combo.Count > 0;
        if (active) comboResultUntil = Time.time + 1.1f;
        bool show = inCombo && (active || Time.time < comboResultUntil);
        if (comboPanel.gameObject.activeSelf != show)
        {
            comboPanel.gameObject.SetActive(show);
            if (show) { comboPanel.localScale = new Vector3(1.3f, 0.2f, 1f); comboPanel.DOKill(); comboPanel.DOScale(1f, 0.25f).SetEase(Ease.OutBack); }
        }
        if (!show) return;
        if (pit.ComboSerial != comboSerial)
        {
            comboSerial = pit.ComboSerial; comboLastDone = 0; comboLastBreaks = 0;
            LayoutCombo(pit);
        }

        var input = vehicle.GetComponent<KartInputHandler>();
        bool ps = input != null && input.PunchButton == "CROSS";
        bool pad = input != null && (input.PunchButton == "A" || ps);
        int n = Mathf.Min(pit.Combo.Count, ComboSlots);
        for (int i = 0; i < n; i++)
        {
            var k = pit.Combo[i];
            bool attack = k == PitStop.ComboKey.Punch || k == PitStop.ComboKey.Kick;
            bool done = i < pit.ComboDone, current = i == pit.ComboDone && active;
            Color face;
            if (attack)
            {
                bool punch = k == PitStop.ComboKey.Punch;
                face = !pad ? KWTheme.Gold : punch ? (ps ? KWTheme.PadX : KWTheme.PadA) : (ps ? new Color(1f, 0.45f, 0.75f) : KWTheme.PadX);
                comboLabel[i].text = input != null ? (punch ? input.PunchButton : input.KickButton) : (punch ? "A" : "X");
                comboFace[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);     // diamond
                comboFace[i].rectTransform.sizeDelta = new Vector2(76f, 76f);
                comboArrow[i].enabled = false;
            }
            else
            {
                face = new Color(0.16f, 0.17f, 0.26f, 1f);
                comboLabel[i].text = "";
                comboFace[i].rectTransform.localRotation = Quaternion.identity;
                comboFace[i].rectTransform.sizeDelta = new Vector2(92f, 92f);
                comboArrow[i].enabled = true;
                comboArrow[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, k == PitStop.ComboKey.Up ? 0f : k == PitStop.ComboKey.Right ? -90f : k == PitStop.ComboKey.Down ? 180f : 90f);
            }
            bool broke = pit.ComboFlash > 0f && current;
            comboFace[i].color = broke ? new Color(0.9f, 0.15f, 0.12f) : done ? Color.Lerp(face, Color.white, 0.25f) : current ? face : face * new Color(0.55f, 0.55f, 0.6f, 1f);
            comboArrow[i].color = done ? KWTheme.Gold : current ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            comboLabel[i].color = attack ? (current || done ? KWTheme.OnAccent : new Color(0.06f, 0.07f, 0.12f, 0.6f)) : Color.white;
            comboLabel[i].rectTransform.localRotation = Quaternion.identity;
            float pulse = current ? 1.05f + 0.07f * Mathf.Sin(Time.time * 12f) : done ? 0.85f : 0.75f;
            comboIcon[i].localScale = Vector3.Lerp(comboIcon[i].localScale, Vector3.one * pulse, Time.deltaTime * 14f);
            comboGlow[i].color = new Color(1f, 0.8f, 0.2f, current ? 0.25f + 0.1f * Mathf.Sin(Time.time * 12f) : 0f);
        }
        // Landed an input: punch it and count the hits; broke the combo: shake the row
        if (pit.ComboDone > comboLastDone && pit.ComboDone > 0)
        {
            var hit = comboIcon[Mathf.Min(pit.ComboDone, n) - 1];
            hit.localScale = Vector3.one * 1.4f;
            comboHits.text = $"{pit.ComboDone} HIT{(pit.ComboDone == 1 ? "" : "S")}!";
            comboHits.rectTransform.DOKill(true); comboHits.rectTransform.localScale = Vector3.one * 1.5f; comboHits.rectTransform.DOScale(1f, 0.2f).SetEase(Ease.OutBack);
        }
        comboLastDone = pit.ComboDone;
        if (pit.ComboBreaks != comboLastBreaks)
        {
            comboLastBreaks = pit.ComboBreaks;
            comboRow.DOKill(true); comboRow.DOShakeAnchorPos(0.35f, new Vector2(30f, 6f), 30, 0f);
            comboHits.text = "";
        }
        float clock = pit.ComboComplete ? pit.ComboFinishTime : pit.StopClock;
        comboClock.text = $"<mspace=0.6em>{clock:0.00}</mspace> s";
        comboClock.color = clock <= PitStop.PerfectTime ? Color.white : new Color(1f, 0.55f, 0.35f);
        if (active)
        {
            comboTitle.text = pit.ComboFlash > 0f ? "<color=#FF4A3A>COMBO BROKEN!</color>" : "PIT COMBO!";
            comboHint.text = $"you only leave the box when the combo is done  -  clean and under {PitStop.PerfectTime:0.0} s = PERFECT (warm tyres + turbo)";
        }
        else
        {
            bool perfect = pit.ComboPerfect;
            comboTitle.text = perfect ? "<color=#3DFF6A>PERFECT!</color>" : "<color=#FFD030>COMBO!</color>";
            comboHint.text = perfect ? "warm tyres + exit turbo" : pit.ComboBreaks > 0 ? $"{pit.ComboBreaks} break{(pit.ComboBreaks == 1 ? "" : "s")}: no turbo" : $"over {PitStop.PerfectTime:0.0} s: no turbo";
        }
    }

    static string ItemLabel(ItemType item) => item switch
    {
        ItemType.Mushroom       => "TURBO",
        ItemType.TripleMushroom => "TRIPLE\nTURBO",
        ItemType.Banana         => "BANANA",
        ItemType.GreenShell     => "GREEN\nSHELL",
        ItemType.RedShell       => "ROCKET",
        ItemType.Bomb           => "BOMB",
        ItemType.Shield         => "SHIELD",
        ItemType.Star           => "STAR",
        ItemType.EmpDrone       => "EMP\nDRONE",
        ItemType.Bullet         => "BULLET",
        ItemType.Lightning      => "LIGHT-\nNING",
        ItemType.Oil            => "OIL",
        _                       => ""
    };

    static Color ItemColor(ItemType item) => item switch
    {
        ItemType.Mushroom       => new Color(1f, 0.45f, 0.35f),
        ItemType.TripleMushroom => new Color(1f, 0.6f, 0.3f),
        ItemType.Banana         => new Color(1f, 0.9f, 0.2f),
        ItemType.GreenShell     => new Color(0.35f, 1f, 0.4f),
        ItemType.RedShell       => new Color(1f, 0.3f, 0.25f),
        ItemType.Bomb           => new Color(0.75f, 0.75f, 0.85f),
        ItemType.Shield         => new Color(0.4f, 0.85f, 1f),
        ItemType.Star           => Color.HSVToRGB(Mathf.Repeat(Time.time * 1.5f, 1f), 0.6f, 1f),
        ItemType.EmpDrone       => new Color(0.35f, 0.7f, 1f),
        ItemType.Bullet         => new Color(1f, 0.55f, 0.2f),
        ItemType.Lightning      => new Color(1f, 0.95f, 0.35f),
        ItemType.Oil            => new Color(0.6f, 0.45f, 0.85f),
        _                       => Color.white
    };
}
