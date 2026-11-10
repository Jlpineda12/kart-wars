using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// F1-style team radio.
///  • Push-to-talk voice between online players (microphone → 16 kHz µ-law over
///    the network, played back through a radio filter: band-pass + crunch).
///  • Quick radio messages (4 presets) that every player sees.
///  • Your race engineer talks to you: box box, DRS, fastest lap, final lap...
/// Everything shows in the classic radio box with the driver's name and a waveform.
public class TeamRadio : MonoBehaviour
{
    public static TeamRadio Instance { get; private set; }

    public static readonly string[] QuickMessages =
    {
        "I'M COMING FOR YOU!",
        "NICE MOVE!",
        "SORRY, MY BAD!",
        "GG, WELL RACED!",
    };

    public const int VoiceRate = 16000;
    const int ChunkSamples = 640;            // 40 ms per network packet

    /// Sends one encoded voice chunk (slot, µ-law bytes). Set by KartNetSession.
    public static Action<int, byte[], int> SendVoice;
    /// Sends a quick message (slot, index). Set by KartNetSession.
    public static Action<int, int> SendQuick;
    public static bool FakeMic;              // test flag: a synthetic voice instead of the microphone

    // ── UI ──
    class Box
    {
        public RectTransform rt;
        public Image stripe;
        public TextMeshProUGUI name, text;
        public Image[] bars;
        public float until;
        public Func<float> level;
        public object owner;
    }
    readonly List<Box> boxes = new List<Box>();
    Canvas canvas;

    // ── Voice ──
    AudioClip micClip;
    string micDevice;
    int micPos;
    bool talking;
    float talkLevel;
    readonly List<float> pending = new List<float>();
    readonly Dictionary<int, VoiceStream> streams = new Dictionary<int, VoiceStream>();
    float fakePhase;

    // ── Engineer ──
    float engineerCooldown;
    readonly HashSet<VehicleController> wearWarned = new HashSet<VehicleController>();
    readonly HashSet<VehicleController> paceWarned = new HashSet<VehicleController>();
    readonly Dictionary<VehicleController, int> lastPos = new Dictionary<VehicleController, int>();
    RaceTiming timingHooked;
    readonly List<VehicleController> hookedKarts = new List<VehicleController>();
    readonly HashSet<VehicleController> planGiven = new HashSet<VehicleController>();
    readonly Dictionary<VehicleController, bool> rivalInPit = new Dictionary<VehicleController, bool>();
    readonly Dictionary<string, float> said = new Dictionary<string, float>();
    float gapCheck;

    bool Once(string key, float every)
    {
        if (said.TryGetValue(key, out float t) && Time.time - t < every) return false;
        said[key] = Time.time;
        return true;
    }

    public static TeamRadio Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("TeamRadio");
        return go.AddComponent<TeamRadio>();
    }

    void Awake()
    {
        Instance = this;
        canvas = UIFactory.CreateCanvas("Radio Canvas", 45);
        canvas.transform.SetParent(transform, false);
    }

    // ════════════════════════════════════════════════════════════
    void Update()
    {
        var rm = RaceManager.Instance;
        bool racing = rm != null && rm.state != RaceState.Waiting;

        foreach (var id in KartIdentity.All)
        {
            if (id == null || !id.IsLocalHuman) continue;
            var k = id.Vehicle;
            if (k == null) continue;
            if (k.quickChat > 0 && racing) Say(k, k.quickChat - 1, true);
            k.quickChat = 0;
        }

        UpdateVoice(racing);
        if (racing) UpdateEngineer(rm);
        else { wearWarned.Clear(); paceWarned.Clear(); lastPos.Clear(); planGiven.Clear(); rivalInPit.Clear(); said.Clear(); }

        // Boxes: waveform + fade out
        for (int i = boxes.Count - 1; i >= 0; i--)
        {
            var b = boxes[i];
            float lvl = b.level != null ? b.level() : 0.5f + Mathf.PerlinNoise(Time.time * 9f, i) * 0.5f;
            for (int j = 0; j < b.bars.Length; j++)
            {
                float h = Mathf.Clamp01(lvl * (0.35f + Mathf.PerlinNoise(Time.time * 14f + j * 1.7f, i * 3.1f) * 0.9f));
                b.bars[j].rectTransform.sizeDelta = new Vector2(7f, 6f + h * 40f);
            }
            bool alive = Time.time < b.until || (b.level != null && b.level() > 0.02f);
            if (!alive)
            {
                var rt = b.rt;
                rt.DOKill();
                rt.DOAnchorPosX(700f, 0.25f).SetEase(Ease.InBack).OnComplete(() => Destroy(rt.gameObject));
                boxes.RemoveAt(i);
                Sfx.Play("RadioOff", 0.5f);
            }
        }
        // Stack the boxes (smoothly) under each other
        for (int i = 0; i < boxes.Count; i++)
        {
            var rt = boxes[i].rt;
            float y = Mathf.Lerp(rt.anchoredPosition.y, 150f - i * 145f, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        }
    }

    // ── Public API ─────────────────────────────────────────────
    /// A driver sends a quick message (shown everywhere; sent online when local).
    public void Say(VehicleController kart, int index, bool local)
    {
        index = Mathf.Clamp(index, 0, QuickMessages.Length - 1);
        var id = KartIdentity.For(kart);
        Show(kart, id != null ? id.displayName : "DRIVER", id != null ? id.color : Color.white, QuickMessages[index], 2.8f, null);
        if (local && SendQuick != null && KartNetSession.Instance != null && KartNetSession.Instance.IsActive)
            SendQuick(KartNetSession.Instance.SlotOf(kart), index);
    }

    /// Received from the network.
    public void ReceiveQuick(VehicleController kart, int index)
    {
        if (kart != null) Say(kart, index, false);
    }

    public void Engineer(string text, Color color, bool important = false)
    {
        if (engineerCooldown > Time.time && !important) return;
        engineerCooldown = Time.time + 5f;
        Show(this, "ENGINEER", color, text, 2.6f, null);
    }

    void Show(object owner, string who, Color color, string text, float seconds, Func<float> level)
    {
        // Same speaker: update the existing box
        foreach (var b in boxes)
            if (b.owner == owner)
            {
                b.text.text = string.IsNullOrEmpty(text) ? "" : $"\"{text}\"";
                b.until = Time.time + seconds;
                b.level = level;
                return;
            }
        if (boxes.Count >= 3) { boxes[0].until = 0f; }

        var box = new Box { owner = owner, until = Time.time + seconds, level = level };
        var panel = UIFactory.Panel("RadioBox", canvas.transform, new Color(0.03f, 0.03f, 0.05f, 0.88f));
        // Right-hand side, mid height (the timing tower is on the left)
        box.rt = panel.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(700f, 150f - boxes.Count * 145f), new Vector2(600f, 136f));
        box.stripe = UIFactory.Panel("Stripe", panel.transform, color);
        box.stripe.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(12f, 136f));
        var radio = UIFactory.Text("Radio", panel.transform, "RADIO", 20, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.TopLeft);
        radio.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -10f), new Vector2(120f, 26f));
        box.name = UIFactory.Text("Name", panel.transform, who.ToUpperInvariant(), 34, color, TextAlignmentOptions.TopLeft).Outlined(0.12f);
        box.name.fontStyle = FontStyles.Bold | FontStyles.Italic;
        box.name.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -32f), new Vector2(360f, 42f));
        box.name.enableAutoSizing = true; box.name.fontSizeMin = 18; box.name.fontSizeMax = 34;
        box.name.textWrappingMode = TextWrappingModes.NoWrap; box.name.overflowMode = TextOverflowModes.Ellipsis;
        box.text = UIFactory.Text("Text", panel.transform, string.IsNullOrEmpty(text) ? "" : $"\"{text}\"", 26, Color.white, TextAlignmentOptions.TopLeft, false);
        box.text.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -74f), new Vector2(550f, 56f));
        box.text.textWrappingMode = TextWrappingModes.Normal;
        box.text.enableAutoSizing = true; box.text.fontSizeMin = 14; box.text.fontSizeMax = 26;
        box.text.overflowMode = TextOverflowModes.Ellipsis;
        box.bars = new Image[12];
        for (int j = 0; j < box.bars.Length; j++)
        {
            var bar = UIFactory.Panel("Bar", panel.transform, color);
            bar.rectTransform.Place(new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-190f + j * 13f, -40f), new Vector2(7f, 10f));
            box.bars[j] = bar;
        }
        boxes.Add(box);
        box.rt.DOAnchorPosX(-40f, 0.3f).SetEase(Ease.OutBack);
        Sfx.Play("RadioOn", 0.6f);
    }

    // ════════════════════════════════════════════════════════════
    //  Voice
    // ════════════════════════════════════════════════════════════
    void UpdateVoice(bool racing)
    {
        var net = KartNetSession.Instance;
        bool online = net != null && net.IsActive;
        VehicleController me = null;
        bool ptt = false;
        foreach (var id in KartIdentity.All)
            if (id != null && id.IsLocalHuman && id.Vehicle != null) { if (me == null) me = id.Vehicle; ptt |= id.Vehicle.radioTalkHeld; }
        if (FakeMic && racing && me != null) ptt = Mathf.Repeat(Time.time, 6f) < 2.5f;   // test: talk 2.5 s every 6 s

        bool wantTalk = ptt && me != null && (online || FakeMic);
        if (wantTalk && !talking) StartTalking();
        if (!wantTalk && talking) StopTalking(me);
        if (!talking) { talkLevel = Mathf.MoveTowards(talkLevel, 0f, Time.deltaTime * 4f); return; }

        // Capture
        var samples = ReadMic();
        if (samples != null && samples.Length > 0)
        {
            float sum = 0f;
            foreach (float s in samples) sum += s * s;
            talkLevel = Mathf.Lerp(talkLevel, Mathf.Clamp01(Mathf.Sqrt(sum / samples.Length) * 6f), 0.5f);
            pending.AddRange(samples);
            int slot = online ? net.SlotOf(me) : -1;
            while (pending.Count >= ChunkSamples)
            {
                var bytes = new byte[ChunkSamples];
                for (int i = 0; i < ChunkSamples; i++) bytes[i] = MuLaw.Encode(pending[i]);
                pending.RemoveRange(0, ChunkSamples);
                if (online && SendVoice != null && slot >= 0) SendVoice(slot, bytes, bytes.Length);
                else if (FakeMic) ReceiveVoice(me, 99, bytes, bytes.Length);    // local loopback test
            }
        }
        var myId = KartIdentity.For(me);
        Show("me", (myId != null ? myId.displayName : "YOU") + "  (TALKING)", myId != null ? myId.color : Color.white, "", 0.3f, () => talking ? talkLevel : 0f);
    }

    void StartTalking()
    {
        talking = true;
        pending.Clear();
        if (FakeMic) return;
        if (Microphone.devices.Length == 0) { talking = false; Engineer("NO MICROPHONE FOUND", new Color(1f, 0.4f, 0.3f)); return; }
        if (micClip == null || !Microphone.IsRecording(micDevice))
        {
            micDevice = Microphone.devices[0];
            micClip = Microphone.Start(micDevice, true, 1, VoiceRate);
        }
        micPos = Microphone.GetPosition(micDevice);
    }

    void StopTalking(VehicleController me)
    {
        talking = false;
        pending.Clear();
    }

    float[] ReadMic()
    {
        if (FakeMic)
        {
            // Synthetic "voice": a wobbling buzz with syllable envelope
            int n = Mathf.RoundToInt(Time.deltaTime * VoiceRate);
            var o = new float[n];
            for (int i = 0; i < n; i++)
            {
                fakePhase += 1f / VoiceRate;
                float env = Mathf.Max(0f, Mathf.Sin(fakePhase * 9f));
                o[i] = (Mathf.Sin(fakePhase * 2f * Mathf.PI * (180f + 40f * Mathf.Sin(fakePhase * 3f))) * 0.5f
                       + Mathf.Sin(fakePhase * 2f * Mathf.PI * 900f) * 0.15f) * env * 0.6f;
            }
            return o;
        }
        if (micClip == null) return null;
        int pos = Microphone.GetPosition(micDevice);
        int total = micClip.samples;
        int count = (pos - micPos + total) % total;
        if (count <= 0) return null;
        var buf = new float[count];
        if (micPos + count <= total) micClip.GetData(buf, micPos);
        else
        {
            var a = new float[total - micPos]; var b = new float[count - a.Length];
            micClip.GetData(a, micPos);
            if (b.Length > 0) micClip.GetData(b, 0);
            Array.Copy(a, buf, a.Length); Array.Copy(b, 0, buf, a.Length, b.Length);
        }
        micPos = pos;
        return buf;
    }

    /// A voice chunk from another player (or the loopback test).
    public void ReceiveVoice(VehicleController kart, int slot, byte[] data, int length)
    {
        if (!streams.TryGetValue(slot, out var st) || st == null)
        {
            var go = new GameObject("Voice " + slot);
            go.transform.SetParent(transform, false);
            st = go.AddComponent<VoiceStream>();
            streams[slot] = st;
        }
        st.Push(data, length);
        if (kart != null)
        {
            var id = KartIdentity.For(kart);
            var s = st;
            Show(st, id != null ? id.displayName : "DRIVER", id != null ? id.color : Color.white, "", 0.4f, () => s.Level);
        }
    }

    // ════════════════════════════════════════════════════════════
    //  Race engineer
    // ════════════════════════════════════════════════════════════
    void UpdateEngineer(RaceManager rm)
    {
        var timing = RaceTiming.Instance;
        if (timing != null && timingHooked != timing)
        {
            if (timingHooked != null) { timingHooked.OnFastestLap -= OnFastest; timingHooked.OnDrsOpen -= OnDrs; }
            timing.OnFastestLap += OnFastest; timing.OnDrsOpen += OnDrs;
            timingHooked = timing;
        }

        foreach (var id in KartIdentity.All)
        {
            if (id == null || !id.IsLocalHuman || id.Vehicle == null) continue;
            var k = id.Vehicle;
            if (!hookedKarts.Contains(k))
            {
                hookedKarts.Add(k);
                k.OnStartResult += r => { if (r > 0) Engineer("GREAT START! PUSH PUSH!", new Color(0.4f, 1f, 0.5f)); };
                k.OnCrash += () => Engineer("ARE YOU OK? KEEP IT ON THE ROAD", new Color(1f, 0.45f, 0.35f));
                var lt = id.Lap;
                if (lt != null) lt.OnLapCompleted += (t, lap) =>
                {
                    var r = RaceManager.Instance;
                    if (r == null || t.finished) return;
                    if (StrategyCall(k, r.totalLaps - lap)) return;
                    if (lap == r.totalLaps - 1) Engineer("FINAL LAP. GIVE IT EVERYTHING", new Color(1f, 0.85f, 0.2f));
                };
            }

            // Mid-stint: tell the driver what the worn tyres cost and what a stop would gain
            if (PitLane.Current != null && k.tireWear > 0.45f && k.tireWear < 0.72f && !paceWarned.Contains(k))
            {
                var pit = k.GetComponent<PitStop>();
                var lt = rm.GetLap(k);
                float lapS = lt != null && lt.bestLapTime > 1f ? lt.bestLapTime : 50f;
                if ((pit == null || pit.phase == PitStop.Phase.None) && lt != null && rm.totalLaps - lt.currentLap >= 1)
                {
                    paceWarned.Add(k);
                    float loss = Tyres.LapLoss(k.tyreCompound, k.tireWear, lapS);
                    float gain = Tyres.FreshGain(k.tyreCompound, k.tireWear, TyreCompound.Soft, lapS);
                    Engineer($"TYRES SLOWING YOU DOWN. BOX? {PitKey(k)}", Tyres.Get(k.tyreCompound).color, true);
                }
            }
            if (k.tireWear < 0.2f) paceWarned.Remove(k);
            if (PitLane.Current != null && k.tireWear > 0.72f && !wearWarned.Contains(k))
            {
                var pit = k.GetComponent<PitStop>();
                if (pit == null || pit.phase == PitStop.Phase.None)
                {
                    wearWarned.Add(k);
                    Engineer($"TYRES {Mathf.RoundToInt((1f - k.tireWear) * 100f)}%: BOX SOON. {PitKey(k)}", new Color(1f, 0.6f, 0.2f), true);
                }
            }
            if (k.tireWear < 0.2f) wearWarned.Remove(k);

            // Temperature: cold out of the pits / softs cooking from drift spam
            if (PitLane.Current != null && rm.state == RaceState.Racing)
            {
                int heat = Tyres.HeatState(k.tyreCompound, k.tyreHeat);
                if (heat < 0 && k.tireWear < 0.05f && rm.RaceClock > 5f && Once("cold", 25f))
                    Engineer("COLD TYRES. DRIFT TO WARM THEM", new Color(0.45f, 0.75f, 1f));
                else if (heat > 0 && Once("hot", 30f))
                    Engineer($"TYRES OVERHEATING. FEWER LONG DRIFTS", new Color(1f, 0.4f, 0.25f), true);
            }

            // Race plan right after the start
            if (PitLane.Current != null && rm.state == RaceState.Racing && rm.RaceClock > 2f && !planGiven.Contains(k))
            {
                planGiven.Add(k);
                Engineer(Plan(k, rm.totalLaps), Tyres.Get(k.tyreCompound).color, true);
            }
            StrategyRivals(k, rm);

            int pos = rm.GetKartPosition(k);
            if (lastPos.TryGetValue(k, out int before) && pos == 1 && before > 1 && rm.RaceClock > 6f)
                Engineer("P1! YOU'RE LEADING THE RACE", new Color(1f, 0.85f, 0.2f));
            lastPos[k] = pos;
        }
    }

    // ── Strategy ───────────────────────────────────────────────
    // The engineer gives DATA, the driver makes the call (you are your own strategist).
    static string Plan(VehicleController k, int laps)
    {
        float s = Tyres.Life(TyreCompound.Soft), m = Tyres.Life(TyreCompound.Medium), h = Tyres.Life(TyreCompound.Hard);
        return $"{laps} LAPS. YOU WILL NEED A PIT STOP. WATCH THE TYRE CARD";
    }

    /// At the line: how long the tyres have left vs the race. Returns true when it said something.
    bool StrategyCall(VehicleController k, int lapsLeft)
    {
        if (PitLane.Current == null || lapsLeft <= 0) return false;
        var pit = k.GetComponent<PitStop>();
        if (pit != null && pit.phase != PitStop.Phase.None) return false;
        var spec = Tyres.Get(k.tyreCompound);
        float lifeLaps = (1f - k.tireWear) / Mathf.Max(0.01f, spec.wearPerLap);
        if (lifeLaps + 0.2f < lapsLeft && (k.tireWear > 0.35f || Once("short", 40f)))
        {
            Engineer($"TYRES WON'T LAST. BOX: {PitKey(k)}", new Color(1f, 0.85f, 0.2f), true);
            return true;
        }
        if (k.tireWear > 0.3f && Once("stayout", 30f))
        {
            Engineer($"TYRES MAKE IT TO THE FLAG", new Color(0.6f, 1f, 0.6f));
            return true;
        }
        return false;
    }

    static string PitKey(VehicleController k)
    {
        var input = k.GetComponent<KartInputHandler>();
        return input != null ? input.PitButton : "Y / TRIANGLE";
    }

    /// Rivals: undercut when the kart ahead pits, DRS range, defend.
    void StrategyRivals(VehicleController k, RaceManager rm)
    {
        var list = rm.Standings;
        int me = -1;
        for (int i = 0; i < list.Count; i++) if (list[i] == k) { me = i; break; }
        if (me < 0) return;

        foreach (var other in list)
        {
            if (other == null || other == k) continue;
            var op = other.GetComponent<PitStop>();
            bool inPit = (op != null && op.InPitLane) || other.remoteInPit;
            rivalInPit.TryGetValue(other, out bool was);
            rivalInPit[other] = inPit;
            if (inPit && !was)
            {
                int theirPos = rm.GetKartPosition(other) - 1;
                if (Mathf.Abs(theirPos - me) <= 2)
                    Engineer($"{KartIdentity.For(other).displayName.ToUpperInvariant()} IS PITTING. PUSH NOW!", new Color(1f, 0.6f, 0.2f), true);
            }
        }

        if (Time.time < gapCheck) return;
        gapCheck = Time.time + 2f;
        var timing = RaceTiming.Instance;
        if (timing == null || rm.RaceClock < 10f) return;
        if (me > 0)
        {
            float a = timing.GapTo(k, list[me - 1]);
            if (!float.IsNaN(a) && a < 0.9f && a > 0f && Once("drsrange", 25f))
                Engineer(RaceTiming.DrsEnabled
                    ? $"{KartIdentity.For(list[me - 1]).displayName.ToUpperInvariant()} {a:0.0}s AHEAD. DRS RANGE AT THE LINE"
                    : $"{KartIdentity.For(list[me - 1]).displayName.ToUpperInvariant()} {a:0.0}s AHEAD. USE THE SLIPSTREAM!", new Color(0.3f, 1f, 0.45f));
        }
        if (me < list.Count - 1)
        {
            float b = timing.GapTo(list[me + 1], k);
            if (!float.IsNaN(b) && b < 0.5f && b > 0f && Once("defend", 25f))
                Engineer($"{KartIdentity.For(list[me + 1]).displayName.ToUpperInvariant()} IS RIGHT BEHIND. DEFEND!", new Color(1f, 0.45f, 0.35f));
        }
    }

    void OnFastest(VehicleController k, float t)
    {
        var id = KartIdentity.For(k);
        if (id != null && id.IsLocalHuman) Engineer($"FASTEST LAP! {UIFactory.FormatTime(t)}", new Color(0.75f, 0.45f, 1f));
    }

    void OnDrs(VehicleController k)
    {
        var id = KartIdentity.For(k);
        if (id != null && id.IsLocalHuman) Engineer("DRS ENABLED", new Color(0.3f, 1f, 0.45f));
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (micDevice != null && Microphone.IsRecording(micDevice)) Microphone.End(micDevice);
    }
}

/// Plays one remote speaker: jitter buffer → streaming clip → radio filters.
public class VoiceStream : MonoBehaviour
{
    readonly float[] ring = new float[TeamRadio.VoiceRate * 2];
    int read, write, buffered;
    bool primed;
    readonly object gate = new object();
    float level, lastPush = -10f;

    public float Level => Time.time - lastPush < 0.25f ? level : 0f;

    void Awake()
    {
        var src = gameObject.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.volume = 1f;
        src.loop = true;
        src.clip = AudioClip.Create("Voice", TeamRadio.VoiceRate, 1, TeamRadio.VoiceRate, true, OnRead);
        src.Play();
        // Radio sound: telephone band + a little crunch
        gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 420f;
        gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3300f;
        gameObject.AddComponent<AudioDistortionFilter>().distortionLevel = 0.35f;
    }

    void OnDestroy()
    {
        // Stop the streaming clip before its reader goes away (audio thread)
        var src = GetComponent<AudioSource>();
        if (src == null) return;
        var clip = src.clip;
        src.Stop(); src.clip = null;
        if (clip != null) Destroy(clip);
    }

    public void Push(byte[] data, int length)
    {
        float sum = 0f;
        lock (gate)
        {
            for (int i = 0; i < length; i++)
            {
                float s = MuLaw.Decode(data[i]);
                sum += s * s;
                ring[write] = s;
                write = (write + 1) % ring.Length;
                if (buffered < ring.Length) buffered++; else read = (read + 1) % ring.Length;
            }
        }
        level = Mathf.Clamp01(Mathf.Sqrt(sum / Mathf.Max(1, length)) * 6f);
        lastPush = Time.time;
    }

    void OnRead(float[] output)
    {
        lock (gate)
        {
            if (!primed && buffered >= TeamRadio.VoiceRate / 8) primed = true;   // ~125 ms jitter buffer
            for (int i = 0; i < output.Length; i++)
            {
                if (primed && buffered > 0)
                {
                    output[i] = ring[read] * 1.6f;
                    read = (read + 1) % ring.Length;
                    buffered--;
                }
                else { output[i] = 0f; primed = false; }
            }
        }
    }
}

/// G.711 µ-law: 8 bits per sample, good enough for radio voice.
public static class MuLaw
{
    const int Bias = 0x84, Clip = 32635;

    public static byte Encode(float f)
    {
        int sample = Mathf.Clamp((int)(f * 32767f), -32768, 32767);
        int sign = (sample >> 8) & 0x80;
        if (sign != 0) sample = -sample;
        if (sample > Clip) sample = Clip;
        sample += Bias;
        int exponent = 7;
        for (int mask = 0x4000; (sample & mask) == 0 && exponent > 0; mask >>= 1) exponent--;
        int mantissa = (sample >> (exponent + 3)) & 0x0F;
        return (byte)~(sign | (exponent << 4) | mantissa);
    }

    public static float Decode(byte b)
    {
        int u = ~b & 0xFF;
        int sign = u & 0x80, exponent = (u >> 4) & 0x07, mantissa = u & 0x0F;
        int sample = ((mantissa << 3) + Bias) << exponent;
        sample -= Bias;
        return (sign != 0 ? -sample : sample) / 32768f;
    }
}
